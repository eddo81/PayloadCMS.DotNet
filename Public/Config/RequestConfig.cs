using PayloadCMS.DotNet.Public.Query;
using PayloadCMS.DotNet.Public.Upload;

namespace PayloadCMS.DotNet.Public.Config;

/// <summary>
/// Options object for <see cref="PayloadCMS.DotNet.Public.PayloadSDK.Request(RequestConfig, CancellationToken)"/>.
/// </summary>
/// <param name="Method">The HTTP method to use.</param>
/// <param name="Path">URL path appended to the base URL (e.g. <c>/api/custom-endpoint</c>). It must not have a <c>.</c> or <c>..</c> segment.</param>
/// <param name="Body">Optional JSON body to send.</param>
/// <param name="Query">Optional <see cref="QueryBuilder"/> for query parameters.</param>
/// <param name="File">Optional <see cref="FileUpload"/>. When set, the request is sent as multipart, with <c>Body</c> as its data.</param>
/// <param name="Headers">Optional headers for this request only. They override the custom headers and the credential on any name they share, matched case-insensitively.</param>
public sealed record RequestConfig(HttpMethod Method, string Path, Dictionary<string, object?>? Body = null, QueryBuilder? Query = null, FileUpload? File = null, Dictionary<string, string>? Headers = null);
