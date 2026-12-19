using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
namespace AAALogistics.Mobile.Services;

public sealed class StudioMobileClient : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http = new();
    private string _base = "http://127.0.0.1:5088";

    public string DisplayName { get; private set; } = "";
    public IReadOnlyList<string> Roles { get; private set; } = [];

    public void Configure(string serverUrl)
    {
        var text = (serverUrl ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            text = "http://127.0.0.1:5088";
        }

        if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            text = "http://" + text;
        }

        _base = text.TrimEnd('/');
        _http.BaseAddress = null;
    }

    public async Task LoginAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        using var response = await _http.PostAsJsonAsync(
            _base + "/api/v1/internal/auth/login",
            new { userName, password },
            Json,
            cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(Extract(body) ?? "No se pudo entrar.");
        }

        using var doc = JsonDocument.Parse(body);
        var token = doc.RootElement.GetProperty("accessToken").GetString() ?? "";
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var me = await _http.GetAsync(_base + "/api/v1/internal/me", cancellationToken);
        me.EnsureSuccessStatusCode();
        using var meDoc = JsonDocument.Parse(await me.Content.ReadAsStringAsync(cancellationToken));
        DisplayName = meDoc.RootElement.TryGetProperty("displayName", out var dn)
            ? dn.GetString() ?? userName
            : userName;
        Roles = ReadStrings(meDoc.RootElement, "roles");
    }

    public async Task<int> CountWarehousesAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync(_base + "/api/v1/internal/warehouses", cancellationToken);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.GetArrayLength() : 0;
    }

    public async Task<int> CountApprovalRequestsAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync(
            _base + "/api/v1/internal/studio/approval-requests",
            cancellationToken);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.GetArrayLength() : 0;
    }

    public void Dispose() => _http.Dispose();

    private static string? Extract(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("detail", out var detail))
            {
                return detail.GetString();
            }

            if (doc.RootElement.TryGetProperty("title", out var title))
            {
                return title.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static IReadOnlyList<string> ReadStrings(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<string>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                list.Add(item.GetString() ?? "");
            }
        }

        return list;
    }
}