using AAALogistics.Mobile.Services;

namespace AAALogistics.Mobile;

public sealed class LoginPage : ContentPage
{
    private readonly StudioAppSettings _settings = new();
    private readonly Entry _server = new();
    private readonly Entry _user = new();
    private readonly Entry _password = new() { IsPassword = true };
    private readonly Label _error = new() { TextColor = Colors.DarkRed };

    public LoginPage()
    {
        _server.Text = _settings.ServerUrl;
        Title = "LogiCompass";
        BackgroundColor = Color.FromArgb("#F4F7FB");
        var enter = new Button
        {
            Text = "Entrar",
            BackgroundColor = Color.FromArgb("#1D4ED8"),
            TextColor = Colors.White,
            FontSize = 18,
            HeightRequest = 52,
            CornerRadius = 10,
        };
        enter.Clicked += OnEnter;
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 24,
                Spacing = 8,
                Children =
                {
                    new Label { Text = "LogiCompass", FontSize = 28, TextColor = Color.FromArgb("#0F2744") },
                    new Label
                    {
                        Text = "Oficina y consulta contra el servidor. Indique la URL del API interno (5088).",
                        TextColor = Colors.Gray,
                    },
                    LabelOf("Servidor"), _server,
                    LabelOf("Usuario"), _user,
                    LabelOf("Contraseña"), _password,
                    enter,
                    _error,
                },
            },
        };
    }

    private async void OnEnter(object? sender, EventArgs e)
    {
        _error.Text = "";
        try
        {
            _settings.ServerUrl = _server.Text ?? "http://127.0.0.1:5088";
            App.Client.Configure(_settings.ServerUrl);
            await App.Client.LoginAsync(_user.Text?.Trim() ?? "", _password.Text ?? "");
            await Navigation.PushAsync(new HomePage());
        }
        catch (Exception ex)
        {
            _error.Text = ex.Message;
        }
    }

    private static Label LabelOf(string text) => new() { Text = text, Margin = new Thickness(0, 8, 0, 0) };
}