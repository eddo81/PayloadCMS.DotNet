using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;
namespace PayloadCMS.DotNet.Public.Models.Errors;

/// <summary>
/// Represents one entry in the <c>errors[]</c> array from a failed Payload CMS response, or the
/// response's top-level <c>message</c> when it has no <c>errors</c> array.
/// <para>
/// Payload's error response shape is intentionally dynamic — <c>name</c>, <c>message</c>,
/// and <c>field</c> are modeled when present. The raw <c>Json</c> property gives
/// access to the full entry, including the <c>data</c> block present on <c>ValidationError</c>
/// and <c>APIError</c> responses, which consumers can inspect and map to their own types.
/// </para>
/// </summary>
public sealed class RequestErrorDTO
{
    /// <summary>
    /// The full raw JSON for this entry; <c>{ "message": … }</c> for an entry made from a
    /// top-level <c>message</c>.
    /// </summary>
    public Dictionary<string, object?> Json { get; set; } = new();

    /// <summary>
    /// The error class name from the wire format, if present
    /// (e.g. <c>"ValidationError"</c>, <c>"QueryError"</c>).
    /// Sourced from <c>errors[n].name</c>.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>The human-readable error message. Sourced from <c>errors[n].message</c>, or the top-level <c>message</c>.</summary>
    public string? Message { get; set; }

    /// <summary>
    /// The field path associated with the error, if present.
    /// Sourced from <c>errors[n].field</c> — set on Mongoose validation error items only.
    /// </summary>
    public string? Field { get; set; }

    /// <summary>
    /// Maps a plain JSON object into a <see cref="RequestErrorDTO"/>.
    /// </summary>
    /// <param name="json">The raw JSON of the entry.</param>
    /// <returns>A populated instance.</returns>
    internal static RequestErrorDTO FromJson(JsonObject json)
    {
        var dto = new RequestErrorDTO();

        dto.Json = json.ToDictionary();

        if (json.ContainsKey("name") && json["name"].TryConvertString() is string nameValue)
        {
            dto.Name = nameValue;
        }

        if (json.ContainsKey("message") && json["message"].TryConvertString() is string messageValue)
        {
            dto.Message = messageValue;
        }

        if (json.ContainsKey("field") && json["field"].TryConvertString() is string fieldValue)
        {
            dto.Field = fieldValue;
        }

        return dto;
    }
}
