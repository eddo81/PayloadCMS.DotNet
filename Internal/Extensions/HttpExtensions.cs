using System.Net.Http.Headers;

namespace PayloadCMS.DotNet.Internal.Extensions;

/// <summary>
/// Puts headers into a request.
/// <para>Used internally by <see cref="PayloadCMS.DotNet.Public.PayloadSDK"/>.</para>
/// </summary>
internal static class HttpExtensions
{
    /// <summary>
    /// Adds the headers to the request.
    /// <para>Spaces, tabs and line breaks at either end of a value are removed.</para>
    /// </summary>
    /// <param name="request">The request to add the headers to.</param>
    /// <param name="headers">The headers to add.</param>
    internal static void AddHeaders(this HttpRequestMessage request, Dictionary<string, string> headers)
    {
        foreach (var kvp in headers)
        {
            var value = kvp.Value.Trim(' ', '\t', '\r', '\n');

            request.Headers.TryAddWithoutValidation(kvp.Key, value);
        }
    }
}

/// <summary>
/// Puts a file and its data into an upload request.
/// <para>Used internally by <see cref="PayloadCMS.DotNet.Internal.Upload.FormDataBuilder"/>.</para>
/// </summary>
internal static class HttpMultipartExtensions
{
    /// <summary>
    /// Adds a file part to the form.
    /// <para>A MIME type that cannot be read is left off the part. In the file name, a quote becomes <c>%22</c>, a carriage return
    /// <c>%0D</c> and a line feed <c>%0A</c>. Everything else is unchanged.</para>
    /// </summary>
    /// <param name="formData">The form to add the part to.</param>
    /// <param name="content">The file's bytes.</param>
    /// <param name="fileName">The file name as the caller gave it.</param>
    /// <param name="mimeType">The file's MIME type.</param>
    internal static void AddFileContent(this MultipartFormDataContent formData, byte[] content, string fileName, string mimeType)
    {
        var fileContent = new ByteArrayContent(content);

        if (MediaTypeHeaderValue.TryParse(mimeType, out var mediaType))
        {
            fileContent.Headers.ContentType = mediaType;
        }

        var escaped = fileName
            .Replace("\"", "%22")
            .Replace("\r", "%0D")
            .Replace("\n", "%0A");

        formData.Add(name: "file", content: fileContent, fileName: escaped);
    }

    /// <summary>
    /// Adds the document's data to the form, as the part named <c>_payload</c>.
    /// <para>The part is sent as plain text, not marked as JSON.</para>
    /// </summary>
    /// <param name="formData">The form to add the part to.</param>
    /// <param name="json">The document's data, as JSON text.</param>
    internal static void AddDocumentContent(this MultipartFormDataContent formData, string json)
    {
        formData.Add(name: "_payload", content: new StringContent(json));
    }
}

/// <summary>
/// Encodes text for a request's URL, and splits a path into segments.
/// <para>Used internally by <see cref="PayloadCMS.DotNet.Internal.Http.UrlBuilder"/> and
/// <see cref="PayloadCMS.DotNet.Internal.Http.QueryStringEncoder"/>.</para>
/// </summary>
internal static class HttpTextExtensions
{
    /// <summary>
    /// Percent-encodes text for use in a URL.
    /// <para>Everything is encoded except letters, digits, <c>-</c>, <c>.</c>, <c>_</c> and <c>~</c>.</para>
    /// </summary>
    /// <param name="value">The text to encode.</param>
    /// <returns>The encoded text.</returns>
    internal static string PercentEncode(this string value)
    {
        return Uri.EscapeDataString(value);
    }

    /// <summary>
    /// Splits a path into the segments <see cref="HttpClient"/> reads in it.
    /// <para>Whitespace at the end and everything from the first <c>?</c> or <c>#</c> are left out, <c>\</c> separates segments as
    /// <c>/</c> does, and <c>%2e</c> is read as a dot. Nothing else is decoded.</para>
    /// </summary>
    /// <param name="path">The path to split.</param>
    /// <returns>The segments, including empty ones.</returns>
    internal static string[] ToPathSegments(this string path)
    {
        var pathname = path.TrimEnd().Split('?', '#')[0];

        return pathname.Replace("%2e", ".", StringComparison.OrdinalIgnoreCase).Split('/', '\\');
    }
}
