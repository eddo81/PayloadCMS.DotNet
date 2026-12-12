using System.Text.Json;
using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Public;

namespace PayloadCMS.DotNet.Internal.Extensions;

/// <summary>
/// Helpers for interpreting the response body carried by a <see cref="PayloadSDKError"/>.
/// </summary>
internal static class PayloadSDKErrorExtensions
{
    /// <summary>
    /// Reads the bulk operation response body this error carries, if it carries one.
    /// </summary>
    /// <param name="error">The error to inspect.</param>
    /// <returns>The parsed response body, or <c>null</c> when it was not a bulk response.</returns>
    internal static JsonObject? AsBulkOperationResult(this PayloadSDKError error)
    {
        if (error.StatusCode != 400 || error.Body == null)
        {
            return null;
        }

        JsonObject? json;

        try
        {
            json = error.Body.ParseJson();
        }
        catch (JsonException)
        {
            return null;
        }

        // A bulk response reports the documents it wrote alongside the ones it could not. Every
        // other rejection Payload sends carries "errors" without "docs".
        if (json == null || !json.ContainsKey("docs") || !json.ContainsKey("errors"))
        {
            return null;
        }

        return json;
    }
}
