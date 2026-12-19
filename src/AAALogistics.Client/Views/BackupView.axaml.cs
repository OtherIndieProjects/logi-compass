using System.Text.Json;
using AAALogistics.Client.Services;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AAALogistics.Client.Views;

internal partial class BackupView : UserControl
{
    private readonly LogisticsApiClient _client;

    public BackupView()
    {
        _client = null!;
        InitializeComponent();
    }

    internal BackupView(LogisticsApiClient client)
    {
        _client = client;
        InitializeComponent();
        _ = LoadAsync();
    }

    private async void OnRefresh(object? sender, RoutedEventArgs e) => await LoadAsync();

    private async void OnCreate(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _client.PostJsonAsync<JsonElement>("/api/v1/internal/backups", null);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            var rows = await _client.ListJsonAsync<BackupRow>("/api/v1/internal/backups");
            Grid.ItemsSource = rows;
            StatusText.Text = rows.Count == 0 ? "No hay copias." : "";
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }
}

internal sealed record BackupRow(Guid Id, string FileName, JsonElement Status, long? SizeBytes, DateTimeOffset StartedUtc)
{
    public string Started => StartedUtc.ToLocalTime().ToString("g");
    public string StatusText => Status.ValueKind == JsonValueKind.String ? Status.GetString() ?? "" : Status.ToString();
}
