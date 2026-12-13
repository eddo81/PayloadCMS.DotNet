using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;
using PayloadCMS.DotNet.Public.Models.Errors;

namespace PayloadCMS.DotNet.Public.Models.Collection;

/// <summary>
/// Represents the result of a bulk write operation (update or delete).
/// Maps to Payload CMS's <c>BulkOperationResult</c> response shape.
/// </summary>
public sealed class BulkOperationDTO
{
    /// <summary>The documents that were successfully affected.</summary>
    public List<DocumentDTO> Docs { get; set; } = new();
    /// <summary>Any per-document errors that occurred during the operation.</summary>
    public List<BulkOperationErrorDTO> Errors { get; set; } = new();
    /// <summary>The message returned by the endpoint.</summary>
    public string Message { get; set; } = "";

    internal static BulkOperationDTO FromJson(JsonObject json)
    {
        var dto = new BulkOperationDTO();

        if (json.ContainsKey("docs") && json["docs"] is JsonArray docList)
        {
            foreach (var item in docList)
            {
                if (item is JsonObject docItem)
                {
                    dto.Docs.Add(DocumentDTO.FromJson(docItem));
                }
            }
        }

        if (json.ContainsKey("errors") && json["errors"] is JsonArray errorList)
        {
            foreach (var item in errorList)
            {
                if (item is JsonObject errorItem)
                {
                    dto.Errors.Add(BulkOperationErrorDTO.FromJson(errorItem));
                }
            }
        }

        if (json.ContainsKey("message") && json["message"].TryConvertString() is string messageValue)
        {
            dto.Message = messageValue;
        }

        return dto;
    }
}
