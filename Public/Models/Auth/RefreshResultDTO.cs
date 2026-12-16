using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;
using PayloadCMS.DotNet.Public.Models.Collection;

namespace PayloadCMS.DotNet.Public.Models.Auth;

/// <summary>
/// Represents the response from a Payload CMS <c>refresh-token</c> endpoint.
/// </summary>
public sealed class RefreshResultDTO
{
    /// <summary>The full raw JSON of the response.</summary>
    public Dictionary<string, object?> Json { get; set; } = new();
    /// <summary>The new JWT token.</summary>
    public string RefreshedToken { get; set; } = "";
    /// <summary>The token expiration as a Unix timestamp, in seconds.</summary>
    public long Exp { get; set; } = 0;
    /// <summary>The authenticated user document.</summary>
    public DocumentDTO User { get; set; } = new();
    /// <summary>Whether the server also set the token as a cookie.</summary>
    public bool SetCookie { get; set; } = false;
    /// <summary>The authentication strategy in use.</summary>
    public string Strategy { get; set; } = "";

    /// <summary>
    /// Maps a plain JSON object into a <see cref="RefreshResultDTO"/>.
    /// </summary>
    /// <param name="json">The raw JSON from a Payload CMS <c>refresh-token</c> endpoint.</param>
    /// <returns>A populated instance.</returns>
    internal static RefreshResultDTO FromJson(JsonObject json)
    {
        var dto = new RefreshResultDTO();

        dto.Json = json.ToDictionary();

        if (json.ContainsKey("refreshedToken") && json["refreshedToken"].TryConvertString() is string refreshedTokenValue)
        {
            dto.RefreshedToken = refreshedTokenValue;
        }

        if (json.ContainsKey("exp"))
        {
            dto.Exp = json["exp"].TryConvertLong() ?? dto.Exp;
        }

        if (json.ContainsKey("user") && json["user"] is JsonObject userObject)
        {
            dto.User = DocumentDTO.FromJson(userObject);
        }

        if (json.ContainsKey("setCookie") && json["setCookie"].TryConvertBool() is bool setCookieValue)
        {
            dto.SetCookie = setCookieValue;
        }

        if (json.ContainsKey("strategy") && json["strategy"].TryConvertString() is string strategyValue)
        {
            dto.Strategy = strategyValue;
        }

        return dto;
    }
}
