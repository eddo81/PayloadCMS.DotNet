using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;

namespace PayloadCMS.DotNet.Public.Models.Errors;

/// <summary>
/// Represents a per-document error within a bulk write operation response.
/// <para>Documents that could not be written are reported here, alongside any documents that were.</para>
/// </summary>
public sealed class BulkOperationErrorDTO
{
    /// <summary>The ID of the document that failed.</summary>
    public string Id { get; set; } = "";
    /// <summary>The error message.</summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// Maps a plain JSON object into a <see cref="BulkOperationErrorDTO"/>.
    /// </summary>
    /// <param name="json">The raw JSON of the entry.</param>
    /// <returns>A populated instance.</returns>
    internal static BulkOperationErrorDTO FromJson(JsonObject json)
    {
        var dto = new BulkOperationErrorDTO();

        if (json.ContainsKey("id") && json["id"].TryConvertId() is string idValue)
        {
            dto.Id = idValue;
        }

        if (json.ContainsKey("message") && json["message"].TryConvertString() is string messageValue)
        {
            dto.Message = messageValue;
        }

        return dto;
    }
}
