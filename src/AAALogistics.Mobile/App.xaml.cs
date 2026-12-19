using AAALogistics.Mobile.Services;

namespace AAALogistics.Mobile;

public partial class App : Microsoft.Maui.Controls.Application
{
    public static StudioMobileClient Client { get; } = new();

    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new NavigationPage(new LoginPage()));
    }
}