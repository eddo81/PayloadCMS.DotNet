using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;
using PayloadCMS.DotNet.Public.Models.Errors;

namespace PayloadCMS.DotNet.Public;

/// <summary>
/// A structured error thrown on failed Payload CMS requests.
/// <para>Captures the HTTP status code, the originating response, the raw response
/// body, and a typed list of error entries parsed from that body.</para>
/// <para>Thrown by <see cref="PayloadSDK"/> on non-2xx responses, except a bulk
/// <c>Update</c> or <c>Delete</c> whose response reports per-document errors — those return their
/// result instead, even when no document was written.</para>
/// </summary>
public class PayloadSDKError : Exception
{
    /// <summary>The HTTP status code returned by the server.</summary>
    public readonly int StatusCode;

    /// <summary>The originating HTTP response, if available.</summary>
    public readonly HttpResponseMessage? Response;

    /// <summary>
    /// The raw unparsed response body, if available.
    /// Use this as an escape hatch to access undocumented or unrecognized top-level fields.
    /// </summary>
    public readonly string? Body;

    /// <summary>
    /// The server-side stack trace, if present.
    /// Payload includes this only when its <c>debug</c> config option is on.
    /// </summary>
    public readonly string? ServerStack;

    /// <summary>
    /// The parsed error entries from <c>errors[]</c> in the response body. When the body has no
    /// <c>errors</c> array but a top-level <c>message</c>, one entry holding that message.
    /// Empty when the body has neither, such as a non-JSON body.
    /// Each entry exposes the common fields, when present
    /// (<see cref="RequestErrorDTO.Name"/>, <see cref="RequestErrorDTO.Message"/>,
    /// <see cref="RequestErrorDTO.Field"/>), plus a <see cref="RequestErrorDTO.Json"/>
    /// escape hatch for richer types such as <c>ValidationError</c>.
    /// </summary>
    public readonly IReadOnlyList<RequestErrorDTO> Result;

    private readonly string _message;

    /// <summary>Initializes a new <see cref="PayloadSDKError"/>.</summary>
    /// <param name="statusCode">The HTTP status code.</param>
    /// <param name="response">The originating HTTP response.</param>
    /// <param name="body">The raw JSON response body string.</param>
    public PayloadSDKError(int statusCode, HttpResponseMessage? response = null, string? body = null)
    {
        StatusCode = statusCode;
        Response = response;
        Body = body;

        JsonObject? json = null;

        if (body != null)
        {
            try
            {
                json = body.ParseJson();
            }
            catch
            {
                // Non-JSON body — leave json null, Result will be empty
            }
        }

        if (json != null && json.ContainsKey("stack") && json["stack"].TryConvertString() is string stackValue)
        {
            ServerStack = stackValue;
        }

        var result = new List<RequestErrorDTO>();

        if (json != null && json.ContainsKey("errors") && json["errors"] is JsonArray errors)
        {
            foreach (var item in errors)
            {
                if (item is not JsonObject error)
                {
                    continue;
                }

                result.Add(RequestErrorDTO.FromJson(error));
            }
        }

        // No errors array, but a top-level message: that message is the one entry.
        if (json != null && json["errors"] is not JsonArray && json["message"].TryConvertString() is string topLevelMessage)
        {
            result.Add(RequestErrorDTO.FromJson(new JsonObject { ["message"] = topLevelMessage }));
        }

        Result = result;
        _message = $"[PayloadSDKError] Request failed with status: {statusCode}";

        if (result.Count > 0 && result[0].Message is string firstMessage)
        {
            _message = firstMessage;
        }
    }

    /// <summary>
    /// The message of the first entry in <see cref="Result"/>. When <see cref="Result"/> is empty or
    /// its first entry has no message: <c>[PayloadSDKError] Request failed with status: N</c>.
    /// </summary>
    public override string Message
    {
        get
        {
            return _message;
        }
    }
}
