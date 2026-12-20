using System.Text.Json;
using AAALogistics.Client.Services;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AAALogistics.Client.Views;

internal partial class HandlingOfficeView : UserControl
{
    private readonly LogisticsApiClient _client;
    private JsonElement _material;
    private JsonElement _location;

    public HandlingOfficeView()
    {
        _client = null!;
        InitializeComponent();
    }

    internal HandlingOfficeView(LogisticsApiClient client)
    {
        _client = client;
        InitializeComponent();
    }

    private async void OnLoadMaterial(object? sender, RoutedEventArgs e)
    {
        if (!Guid.TryParse(MaterialBox.Text?.Trim(), out var id))
        {
            StatusText.Text = "El identificador del material no es válido.";
            return;
        }

        try
        {
            var sheet = await _client.GetJsonAsync<JsonElement>($"/api/v1/internal/materials/{id:D}/handling");
            if (sheet.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                StatusText.Text = "Ese material no tiene ficha.";
                return;
            }

            _material = sheet;
            TempBox.Text = Text(sheet, "tempClass");
            AllergenBox.Text = Text(sheet, "allergenList");
            UnBox.Text = Text(sheet, "unNumber");
            StorageBox.Text = Text(sheet, "storageClass");
            StatusText.Text = "";
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }

    private async void OnSaveMaterial(object? sender, RoutedEventArgs e)
    {
        if (!Guid.TryParse(MaterialBox.Text?.Trim(), out var id))
        {
            StatusText.Text = "El identificador del material no es válido.";
            return;
        }

        try
        {
            if (_material.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            {
                _material = await _client.GetJsonAsync<JsonElement>($"/api/v1/internal/materials/{id:D}/handling");
            }

            await _client.PutJsonAsync<JsonElement>($"/api/v1/internal/materials/{id:D}/handling", new
            {
                tempClass = Empty(TempBox.Text),
                minCelsius = DecimalProp(_material, "minCelsius"),
                maxCelsius = DecimalProp(_material, "maxCelsius"),
                maxMinutesOut = IntProp(_material, "maxMinutesOut"),
                minHumidity = DecimalProp(_material, "minHumidity"),
                maxHumidity = DecimalProp(_material, "maxHumidity"),
                allergens = Empty(AllergenBox.Text),
                catchWeight = BoolProp(_material, "catchWeight"),
                requiresSerial = BoolProp(_material, "requiresSerial"),
                unNumber = Empty(UnBox.Text),
                shippingName = Text(_material, "shippingName"),
                technicalName = Text(_material, "technicalName"),
                adrClass = Text(_material, "adrClass"),
                subsidiaryHazard = Text(_material, "subsidiaryHazard"),
                classificationCode = Text(_material, "classificationCode"),
                labels = Text(_material, "labels"),
                packingGroup = Text(_material, "packingGroup"),
                limitedQuantity = Text(_material, "limitedQuantity"),
                exceptedQuantity = Text(_material, "exceptedQuantity"),
                transportCategory = IntProp(_material, "transportCategory"),
                tunnelCode = Text(_material, "tunnelCode"),
                kemlerNumber = Text(_material, "kemlerNumber"),
                environmentallyHazardous = BoolProp(_material, "environmentallyHazardous"),
                casNumber = Text(_material, "casNumber"),
                ecNumber = Text(_material, "ecNumber"),
                signalWord = Text(_material, "signalWord"),
                hazardStatements = Text(_material, "hazardStatements"),
                precautionaryStatements = Text(_material, "precautionaryStatements"),
                pictograms = Text(_material, "pictograms"),
                storageClass = Empty(StorageBox.Text),
                waterHazardClass = Text(_material, "waterHazardClass"),
                flashPointC = DecimalProp(_material, "flashPointC"),
                physicalState = Text(_material, "physicalState"),
                sdsReference = Text(_material, "sdsReference"),
                sdsRevision = DateProp(_material, "sdsRevision"),
            });
            StatusText.Text = "Ficha guardada.";
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }

    private async void OnSaveLocation(object? sender, RoutedEventArgs e)
    {
        if (!Guid.TryParse(LocationBox.Text?.Trim(), out var id))
        {
            StatusText.Text = "El identificador del hueco no es válido.";
            return;
        }

        try
        {
            if (_location.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            {
                _location = await _client.GetJsonAsync<JsonElement>($"/api/v1/internal/locations/{id:D}/handling");
            }

            decimal? max = decimal.TryParse(ZoneMaxBox.Text, out var number) ? number : DecimalProp(_location, "maxQuantity");
            await _client.PutJsonAsync<JsonElement>($"/api/v1/internal/locations/{id:D}/handling", new
            {
                tempClass = Empty(ZoneTempBox.Text),
                setpointC = DecimalProp(_location, "setpointC"),
                toleranceC = DecimalProp(_location, "toleranceC"),
                maxDwellMinutes = IntProp(_location, "maxDwellMinutes"),
                allergenFree = AllergenFreeBox.IsChecked == true,
                storageClass = Empty(ZoneStorageBox.Text),
                maxQuantity = max,
                allowedConditions = Text(_location, "allowedConditions"),
            });
            StatusText.Text = "Zona guardada.";
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }

    private async void OnSilent(object? sender, RoutedEventArgs e)
    {
        try
        {
            var rows = await _client.ListJsonAsync<JsonElement>("/api/v1/internal/cold-chain/sensors/silent");
            Grid.ItemsSource = rows.Select(row => new OfficeLine("Sonda", Text(row, "deviceId") + " · " + Text(row, "locationId"))).ToList();
            StatusText.Text = "";
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }

    private async void OnExcursions(object? sender, RoutedEventArgs e)
    {
        try
        {
            var rows = await _client.ListJsonAsync<JsonElement>("/api/v1/internal/cold-chain/excursions?openOnly=true");
            Grid.ItemsSource = rows.Select(row => new OfficeLine(
                Text(row, "status"),
                Text(row, "startedUtc") + "  " + Text(row, "minCelsius") + "–" + Text(row, "maxCelsius"))).ToList();
            StatusText.Text = "";
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }

    private static string Text(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) ? value.ToString() : "";

    private static string? Empty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static decimal? DecimalProp(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) && value.TryGetDecimal(out var number) ? number : null;

    private static int? IntProp(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : null;

    private static DateOnly? DateProp(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object
        && row.TryGetProperty(name, out var value)
        && DateOnly.TryParse(value.ToString(), out var date)
            ? date
            : null;

    private static bool BoolProp(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}

internal sealed record OfficeLine(string What, string Detail);
