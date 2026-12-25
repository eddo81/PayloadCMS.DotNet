using PayloadCMS.DotNet.Internal.Extensions;
using PayloadCMS.DotNet.Public.Query;

namespace PayloadCMS.DotNet.Internal.Http;

/// <summary>
/// Builds request URLs for a Payload CMS instance, such as <c>https://cms.example.com/api/posts/123?depth=1</c>.
/// <para>Start with <see cref="SetCollection"/>, <see cref="SetGlobal"/> or <see cref="SetPath"/>, then chain on the
/// returned <see cref="Endpoint"/>. Each start returns a new endpoint, so one builder can serve concurrent requests.</para>
/// <para>Used internally by <see cref="PayloadCMS.DotNet.Public.PayloadSDK"/>.</para>
/// </summary>
internal class UrlBuilder
{
    private readonly string _baseUrl;
    private readonly QueryStringEncoder _encoder;

    /// <summary>
    /// Creates a new <see cref="UrlBuilder"/>.
    /// </summary>
    /// <param name="baseUrl">The base URL of the Payload CMS instance (e.g. <c>https://cms.example.com</c>).
    /// Trailing slashes are removed; it is not otherwise parsed or validated, as in the official SDK.</param>
    /// <param name="strictEncoding">Percent-encode brackets and commas in query strings; <c>false</c> leaves [, ] and , literal.</param>
    public UrlBuilder(string baseUrl, bool strictEncoding)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _encoder = new QueryStringEncoder(strictEncoding: strictEncoding);
    }

    /// <summary>
    /// Whether any path segment is <c>.</c> or <c>..</c>, which would point the request at another path.
    /// </summary>
    /// <param name="segments">The path segments to check.</param>
    /// <returns><c>true</c> if a segment is <c>.</c> or <c>..</c>.</returns>
    private static bool HasDotSegment(string[] segments)
    {
        return segments.Contains(".") || segments.Contains("..");
    }

    /// <summary>
    /// Starts the URL of a <c>collection</c>.
    /// <para>e.g. <c>posts</c> starts <c>{baseUrl}/api/posts</c>. The slug is percent-encoded.</para>
    /// </summary>
    /// <param name="slug">The <c>collection</c> slug.</param>
    /// <returns>A new <see cref="Endpoint"/> instance.</returns>
    /// <exception cref="ArgumentException">If the slug is null, empty, <c>.</c> or <c>..</c>.</exception>
    public Endpoint SetCollection(string slug)
    {
        return SetPath("/api").AddSegment(slug);
    }

    /// <summary>
    /// Starts the URL of a <c>global</c>.
    /// <para>e.g. <c>header</c> starts <c>{baseUrl}/api/globals/header</c>. The slug is percent-encoded.</para>
    /// </summary>
    /// <param name="slug">The <c>global</c> slug.</param>
    /// <returns>A new <see cref="Endpoint"/> instance.</returns>
    /// <exception cref="ArgumentException">If the slug is null, empty, <c>.</c> or <c>..</c>.</exception>
    public Endpoint SetGlobal(string slug)
    {
        return SetPath("/api/globals").AddSegment(slug);
    }

    /// <summary>
    /// Starts a URL from any path on the Payload CMS instance.
    /// <para>The path is appended to the base URL as written: it is not encoded, and <c>/api</c> is not added.</para>
    /// </summary>
    /// <param name="path">The path to append (e.g. <c>/api/custom-endpoint</c>).</param>
    /// <returns>A new <see cref="Endpoint"/> instance.</returns>
    /// <exception cref="ArgumentException">If a segment of the path is <c>.</c> or <c>..</c>, also when written with <c>%2e</c>.</exception>
    public Endpoint SetPath(string path)
    {
        if (HasDotSegment(path.ToPathSegments()))
        {
            throw new ArgumentException($"'{path}' is not a valid path.");
        }

        return new Endpoint($"{_baseUrl}{path}", _encoder);
    }

    /// <summary>
    /// Builds the URL of a single request from path segments and query parameters.
    /// <para>Created by <see cref="SetCollection"/>, <see cref="SetGlobal"/> and <see cref="SetPath"/>.</para>
    /// </summary>
    internal class Endpoint
    {
        private readonly QueryStringEncoder _encoder;
        private string _url;
        private QueryBuilder? _query;

        /// <summary>
        /// Creates a new <see cref="Endpoint"/>.
        /// </summary>
        /// <param name="url">The URL to append segments to, without a query string.</param>
        /// <param name="encoder">The <see cref="QueryStringEncoder"/> that serializes the query parameters.</param>
        public Endpoint(string url, QueryStringEncoder encoder)
        {
            _url = url;
            _encoder = encoder;
        }

        /// <summary>
        /// Appends one segment to the path.
        /// <para>The value is percent-encoded, so a <c>/</c> inside it does not start another segment.</para>
        /// <para>Segments appear in the order they are added.</para>
        /// </summary>
        /// <param name="value">The segment to append, not yet encoded, such as an ID or <c>"versions"</c>.</param>
        /// <returns>The current <see cref="Endpoint"/> instance.</returns>
        /// <exception cref="ArgumentException">If the value is null, empty, <c>.</c> or <c>..</c>.</exception>
        public Endpoint AddSegment(string value)
        {
            if (string.IsNullOrEmpty(value) || HasDotSegment([value]))
            {
                throw new ArgumentException($"'{value}' is not a valid slug, id or token.");
            }

            _url += $"/{value.PercentEncode()}";

            return this;
        }

        /// <summary>
        /// Sets the query parameters, replacing any set before.
        /// <para>They always follow the path, wherever this is called in the chain.</para>
        /// </summary>
        /// <param name="query">The <see cref="QueryBuilder"/> to serialize, or <c>null</c> for no query string.</param>
        /// <returns>The current <see cref="Endpoint"/> instance.</returns>
        public Endpoint SetQueryParameters(QueryBuilder? query)
        {
            _query = query;

            return this;
        }

        /// <summary>
        /// Builds the final URL from the path and the query parameters.
        /// <para>The query parameters are read when this is called.</para>
        /// </summary>
        /// <returns>The URL, with a query string if any parameters were configured.</returns>
        public string Build()
        {
            if (_query == null)
            {
                return _url;
            }

            var queryString = _encoder.Stringify(_query.Build());

            return $"{_url}{queryString}";
        }
    }
}
