using System.IO;
using System.Text.Json;

namespace AAALogistics.Client.Services;

internal sealed class ClientConnectionSettings
{
    private static readonly string PathName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LogiCompass",
        "connection.json");

    public string ServerUrl { get; set; } = LogisticsApiClient.DefaultBaseUrl;

    public static ClientConnectionSettings Load()
    {
        try
        {
            if (File.Exists(PathName))
            {
                var loaded = JsonSerializer.Deserialize<ClientConnectionSettings>(File.ReadAllText(PathName));
                if (loaded is not null && !string.IsNullOrWhiteSpace(loaded.ServerUrl))
                {
                    return loaded;
                }
            }
        }
        catch (IOException)
        {
        }
        catch (JsonException)
        {
        }

        return new ClientConnectionSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        File.WriteAllText(
            PathName,
            JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static string ResolveBaseUrl()
    {
        var fromEnv = Environment.GetEnvironmentVariable("AAA_API_BASE_URL");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return fromEnv.Trim().TrimEnd('/');
        }

        return Load().ServerUrl.Trim().TrimEnd('/');
    }
}