using AAALogistics.Client.Services;
using AAALogistics.Contracts;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AAALogistics.Client.Views;

internal partial class ChatView : UserControl
{
    private readonly LogisticsApiClient _client;

    public ChatView()
    {
        _client = null!;
        InitializeComponent();
    }

    internal ChatView(LogisticsApiClient client)
    {
        _client = client;
        InitializeComponent();
        _ = LoadAsync();
    }

    private async void OnRefresh(object? sender, RoutedEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            var channels = await _client.ListJsonAsync<ChatChannelRow>(ApiRoutes.InternalChatChannels);
            var rows = new List<ChatLine>();
            foreach (var channel in channels)
            {
                var messages = await _client.ListJsonAsync<ChatMessageRow>(
                    $"{ApiRoutes.InternalChatChannels}/{channel.Id}/messages?take=20");
                if (messages.Count == 0)
                {
                    rows.Add(new ChatLine(channel.Title, "", "Sin mensajes"));
                    continue;
                }

                rows.AddRange(messages.Select(message => new ChatLine(channel.Title, message.AuthorUserName, message.Body)));
            }

            Grid.ItemsSource = rows;
            StatusText.Text = rows.Count == 0 ? "No hay canales." : "";
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }
}

internal sealed record ChatLine(string Channel, string Author, string Body);

internal sealed record ChatChannelRow(Guid Id, string Kind, string Code, string Title, DateTimeOffset CreatedUtc, DateTimeOffset? LastMessageUtc, int UnreadCount);

internal sealed record ChatMessageRow(Guid Id, Guid ChannelId, Guid AuthorUserId, string AuthorUserName, string Body, DateTimeOffset CreatedUtc, string? ClientApp);
