using PayloadCMS.DotNet.Internal.Contracts;

namespace PayloadCMS.DotNet.Internal.Utils;

/// <summary>
/// The headers a request sends: custom headers and a credential.
/// <para>Header names are matched case-insensitively. <see cref="Build"/> and <see cref="Merge"/> return a new
/// set each time and change nothing, so one instance can serve concurrent requests.</para>
/// <para>Used internally by <see cref="PayloadCMS.DotNet.Public.PayloadSDK"/>.</para>
/// </summary>
internal class RequestHeaders
{
    private Dictionary<string, string> _headers = new();
    private IAuthCredential? _auth = null;

    /// <summary>
    /// Creates a new <see cref="RequestHeaders"/>.
    /// <para>Without an argument it has no custom headers.</para>
    /// </summary>
    /// <param name="headers">Optional custom headers, as set with <see cref="SetHeaders"/>.</param>
    public RequestHeaders(Dictionary<string, string>? headers = null)
    {
        if (headers != null)
        {
            SetHeaders(headers);
        }
    }

    /// <summary>
    /// Sets the custom headers, replacing any set before.
    /// <para>The dictionary is read each time <see cref="Build"/> is called.</para>
    /// </summary>
    /// <param name="headers">The custom headers to set.</param>
    public void SetHeaders(Dictionary<string, string> headers)
    {
        _headers = headers;
    }

    /// <summary>
    /// Sets the credential, replacing any set before.
    /// </summary>
    /// <param name="auth">The credential to set.</param>
    public void SetAuth(IAuthCredential auth)
    {
        _auth = auth;
    }

    /// <summary>
    /// Clears the credential set with <see cref="SetAuth"/>.
    /// </summary>
    public void ClearAuth()
    {
        _auth = null;
    }

    /// <summary>
    /// Builds these headers, then the given ones over them.
    /// <para>The given headers replace these on any name they share. Neither instance is changed.</para>
    /// </summary>
    /// <param name="overrides">The headers to put on top, such as those of a single request.</param>
    /// <returns>A new set of headers, with names matched case-insensitively.</returns>
    public Dictionary<string, string> Merge(RequestHeaders overrides)
    {
        var mergedHeaders = Build();
        var overrideHeaders = overrides.Build();

        foreach (var kvp in overrideHeaders)
        {
            mergedHeaders[kvp.Key] = kvp.Value;
        }

        return mergedHeaders;
    }

    /// <summary>
    /// Builds the headers to send.
    /// <para>The custom headers come first, and the credential replaces their <c>Authorization</c>.
    /// <c>Content-Type</c> is left out: the body sets its own.</para>
    /// </summary>
    /// <returns>A new set of headers, with names matched case-insensitively.</returns>
    public Dictionary<string, string> Build()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var kvp in _headers)
        {
            result[kvp.Key] = kvp.Value;
        }

        if (_auth != null)
        {
            _auth.Apply(result);
        }

        result.Remove("Content-Type");

        return result;
    }
}
