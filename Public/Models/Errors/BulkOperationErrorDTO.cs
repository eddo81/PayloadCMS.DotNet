using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;

namespace PayloadCMS.DotNet.Public.Models.Errors;

/// <summary>
/// Represents a per-document error within a bulk write operation response.
/// <para>Documents that could not be written are reported here, alongside any documents that were.</para>
/// </summary>
public sealed class BulkOperationErrorDTO
{
    /// <summary>The full raw JSON for this entry.</summary>
    public Dictionary<string, object?> Json { get; set; } = new();
    /// <summary>The ID of the document that failed.</summary>
    public string Id { get; set; } = "";
    /// <summary>The error message.</summary>
    public string Message { get; set; } = "";

    internal static BulkOperationErrorDTO FromJson(JsonObject json)
    {
        var dto = new BulkOperationErrorDTO();

        dto.Json = json.ToDictionary();

        if (json.ContainsKey("id") && json["id"].TryConvertString() is string idValue)
        {
            dto.Id = idValue;
        }

        if (json.ContainsKey("id") && json["id"]?.GetValueKind() == JsonValueKind.Number)
        {
            // Postgres/SQLite adapters return numeric ids — normalize to string.
            dto.Id = Convert.ToString(json["id"].ToPlainValue(), CultureInfo.InvariantCulture)!;
        }

        if (json.ContainsKey("message") && json["message"].TryConvertString() is string messageValue)
        {
            dto.Message = messageValue;
        }

        return dto;
    }
}
