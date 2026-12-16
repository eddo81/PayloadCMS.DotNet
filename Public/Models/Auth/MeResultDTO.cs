using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;
using PayloadCMS.DotNet.Public.Models.Collection;

namespace PayloadCMS.DotNet.Public.Models.Auth;

/// <summary>
/// Represents the response from a Payload CMS <c>me</c> endpoint.
/// </summary>
public sealed class MeResultDTO
{
    /// <summary>The full raw JSON of the response.</summary>
    public Dictionary<string, object?> Json { get; set; } = new();
    /// <summary>The authenticated user, or <c>null</c> when the request is not authenticated.</summary>
    public DocumentDTO? User { get; set; } = null;
    /// <summary>The active JWT token.</summary>
    public string Token { get; set; } = "";
    /// <summary>The token expiration as a Unix timestamp, in seconds.</summary>
    public long Exp { get; set; } = 0;
    /// <summary>The collection the user belongs to.</summary>
    public string Collection { get; set; } = "";
    /// <summary>The authentication strategy in use.</summary>
    public string Strategy { get; set; } = "";
    /// <summary>The message returned by the endpoint.</summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// Maps a plain JSON object into a <see cref="MeResultDTO"/>.
    /// </summary>
    /// <param name="json">The raw JSON from a Payload CMS <c>me</c> endpoint.</param>
    /// <returns>A populated instance.</returns>
    internal static MeResultDTO FromJson(JsonObject json)
    {
        var dto = new MeResultDTO();

        dto.Json = json.ToDictionary();

        if (json.ContainsKey("user") && json["user"] is JsonObject userObject)
        {
            dto.User = DocumentDTO.FromJson(userObject);
        }

        if (json.ContainsKey("token") && json["token"].TryConvertString() is string tokenValue)
        {
            dto.Token = tokenValue;
        }

        if (json.ContainsKey("exp"))
        {
            dto.Exp = json["exp"].TryConvertLong() ?? dto.Exp;
        }

        if (json.ContainsKey("collection") && json["collection"].TryConvertString() is string collectionValue)
        {
            dto.Collection = collectionValue;
        }

        if (json.ContainsKey("strategy") && json["strategy"].TryConvertString() is string strategyValue)
        {
            dto.Strategy = strategyValue;
        }

        if (json.ContainsKey("message") && json["message"].TryConvertString() is string messageValue)
        {
            dto.Message = messageValue;
        }

        return dto;
    }
}
