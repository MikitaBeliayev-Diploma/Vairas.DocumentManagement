namespace Vairas.DocumentManagement.Integrations;

/// <summary>
/// Base of the typed clients that call another Vairas service: sends JSON with a bearer token and turns every
/// transport failure into <see cref="ServiceUnavailableException"/>, so callers never see HTTP details.
/// </summary>
public abstract class DependencyClient(HttpClient http, IWorkloadTokenProvider tokens)
{
    /// <summary>
    /// Reads a resource. With <paramref name="userToken"/> the call is made as that user instead of as this service.
    /// </summary>
    protected Task<TResponse> GetAsync<TResponse>(
        string baseUrl,
        string path,
        CancellationToken ct,
        string? userToken = null
    )
    {
        return SendAsync<TResponse>(baseUrl, path, null, ct, userToken);
    }

    protected Task<TResponse> PostAsync<TResponse>(string baseUrl, string path, object body, CancellationToken ct)
    {
        return SendAsync<TResponse>(baseUrl, path, body, ct, null);
    }

    /// <summary>Fills the placeholders of a route with identifiers, whatever the culture of the thread.</summary>
    protected static string Route(string format, params object[] identifiers)
    {
        return string.Format(CultureInfo.InvariantCulture, format, identifiers);
    }

    private async Task<TResponse> SendAsync<TResponse>(
        string baseUrl,
        string path,
        object? body,
        CancellationToken ct,
        string? userToken
    )
    {
        try
        {
            using var request = new HttpRequestMessage(
                body is null ? HttpMethod.Get : HttpMethod.Post,
                new Uri(new Uri(baseUrl), path)
            );
            if (body is not null)
            {
                request.Content = JsonContent.Create(body, body.GetType(), options: StoredJson.Options);
            }

            request.Headers.Authorization = new AuthenticationHeaderValue(
                SecurityConstants.BearerScheme,
                userToken ?? await tokens.GetAsync(ct)
            );
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new NotFoundException();
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new ForbiddenException();
            }

            // A rejected user token means the user must sign in again. A rejected workload token is a fault of this
            // service and falls through to "unavailable".
            if (response.StatusCode == HttpStatusCode.Unauthorized && userToken is not null)
            {
                throw new UnauthorizedException(ErrorMessages.SessionInvalid);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new ServiceUnavailableException();
            }

            return await response.Content.ReadFromJsonAsync<TResponse>(StoredJson.Options, ct)
                ?? throw new ServiceUnavailableException();
        }
        catch (Exception e)
            when (e is HttpRequestException or JsonException
                || e is OperationCanceledException && !ct.IsCancellationRequested
            )
        {
            throw new ServiceUnavailableException(ErrorMessages.DependencyUnavailable, e);
        }
    }
}
