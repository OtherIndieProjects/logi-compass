namespace AAALogistics.Mobile.Services;

public sealed class StudioAppSettings
{
    private const string KeyServerUrl = "server_url";

    public string ServerUrl
    {
        get => Preferences.Default.Get(KeyServerUrl, "http://127.0.0.1:5088");
        set => Preferences.Default.Set(KeyServerUrl, (value ?? string.Empty).Trim());
    }
}