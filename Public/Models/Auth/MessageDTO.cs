using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;
namespace PayloadCMS.DotNet.Public.Models.Auth;

/// <summary>
/// Represents a simple message response from Payload CMS.
/// <para>Used by <c>forgot-password</c>, <c>verify-email</c>, <c>logout</c>,
/// and <c>unlock</c> endpoints.</para>
/// </summary>
public sealed class MessageDTO
{
    /// <summary>The full raw JSON of the response.</summary>
    public Dictionary<string, object?> Json { get; set; } = new();
    /// <summary>The message returned by the endpoint.</summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// Maps a plain JSON object into a <see cref="MessageDTO"/>.
    /// </summary>
    /// <param name="json">The raw JSON from a Payload CMS endpoint.</param>
    /// <returns>A populated instance.</returns>
    internal static MessageDTO FromJson(JsonObject json)
    {
        var dto = new MessageDTO();

        dto.Json = json.ToDictionary();

        if (json.ContainsKey("message") && json["message"].TryConvertString() is string messageValue)
        {
            dto.Message = messageValue;
        }

        return dto;
    }
}
