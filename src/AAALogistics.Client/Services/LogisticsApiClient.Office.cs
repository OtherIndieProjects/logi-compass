namespace AAALogistics.Client.Services;

internal sealed partial class LogisticsApiClient
{
    public Task<T> GetJsonAsync<T>(
        string relativeUrl,
        CancellationToken cancellationToken = default) =>
        GetAsync<T>(relativeUrl, cancellationToken);

    public Task<IReadOnlyList<T>> ListJsonAsync<T>(
        string relativeUrl,
        CancellationToken cancellationToken = default) =>
        GetListAsync<T>(relativeUrl, cancellationToken);

    public Task<T> PutJsonAsync<T>(
        string relativeUrl,
        object? body,
        CancellationToken cancellationToken = default) =>
        PutAsync<T>(relativeUrl, body ?? new { }, cancellationToken);

    public Task<T> PostJsonAsync<T>(
        string relativeUrl,
        object? body,
        CancellationToken cancellationToken = default) =>
        PostAsync<T>(relativeUrl, body, cancellationToken);
}
