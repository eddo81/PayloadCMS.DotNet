using System.Net;

namespace PayloadCMS.DotNet.Internal.Http;

/// <summary>
/// The transport <see cref="PayloadCMS.DotNet.Public.PayloadSDK"/> sends requests through when no <c>HttpClient</c> is passed.
/// <para>Shared by every <see cref="PayloadCMS.DotNet.Public.PayloadSDK"/> instance in the process: connections are reused, each one is
/// replaced after two minutes so DNS changes are picked up, and no cookies are stored. There is no time limit: a request runs until it
/// completes, fails or is cancelled.</para>
/// </summary>
internal static class DefaultHttpClient
{
    private static readonly HttpClient _httpClient = new(new RedirectHandler
    {
        InnerHandler = new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        },
    })
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    /// <summary>
    /// Returns the shared client.
    /// </summary>
    /// <returns>The <see cref="HttpClient"/> shared by every <see cref="PayloadCMS.DotNet.Public.PayloadSDK"/> instance.</returns>
    internal static HttpClient Get()
    {
        return _httpClient;
    }

    /// <summary>
    /// Follows up to 20 redirects, keeping credentials on the same origin only. Never follows HTTPS to another scheme.
    /// </summary>
    internal sealed class RedirectHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);

            for (var redirectCount = 0; redirectCount < 20; redirectCount++)
            {
                var status = (int)response.StatusCode;
                var location = response.Headers.Location;
                var isRedirect = status == 301 || status == 302 || status == 303 || status == 307 || status == 308;

                if (!isRedirect || location == null)
                {
                    return response;
                }

                var currentUri = request.RequestUri!;
                var nextUri = new Uri(currentUri, location);

                if (currentUri.Scheme == Uri.UriSchemeHttps && nextUri.Scheme != Uri.UriSchemeHttps)
                {
                    return response;
                }

                response.Dispose();

                var isPostMoved = (status == 301 || status == 302) && request.Method == HttpMethod.Post;
                var isSeeOther = status == 303 && request.Method != HttpMethod.Head;

                if (isPostMoved || isSeeOther)
                {
                    request.Method = HttpMethod.Get;
                    request.Content = null;
                }

                if (currentUri.Scheme != nextUri.Scheme || currentUri.Host != nextUri.Host || currentUri.Port != nextUri.Port)
                {
                    request.Headers.Remove("Authorization");
                    request.Headers.Remove("Proxy-Authorization");
                    request.Headers.Remove("Cookie");
                    request.Headers.Remove("Host");
                }

                request.RequestUri = nextUri;
                response = await base.SendAsync(request, cancellationToken);
            }

            return response;
        }
    }
}
