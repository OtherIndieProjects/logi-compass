namespace AAALogistics.Mobile;

public sealed class HomePage : ContentPage
{
    private readonly Label _summary = new() { FontSize = 16 };

    public HomePage()
    {
        Title = "Resumen";
        BackgroundColor = Color.FromArgb("#F4F7FB");
        var refresh = new Button
        {
            Text = "Actualizar",
            BackgroundColor = Color.FromArgb("#0F766E"),
            TextColor = Colors.White,
        };
        refresh.Clicked += async (_, _) => await LoadAsync();
        Content = new VerticalStackLayout
        {
            Padding = 24,
            Spacing = 12,
            Children =
            {
                new Label
                {
                    Text = App.Client.DisplayName,
                    FontSize = 24,
                    TextColor = Color.FromArgb("#0F2744"),
                },
                new Label
                {
                    Text = "Consulta rapida de almacenes y aprobaciones pendientes.",
                    TextColor = Colors.Gray,
                },
                _summary,
                refresh,
            },
        };

        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var warehouses = await App.Client.CountWarehousesAsync();
            var approvals = await App.Client.CountApprovalRequestsAsync();
            _summary.Text = $"Almacenes visibles: {warehouses}\nAprobaciones en cola: {approvals}";
        }
        catch (Exception ex)
        {
            _summary.Text = ex.Message;
        }
    }
}