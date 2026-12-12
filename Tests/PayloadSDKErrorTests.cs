using PayloadCMS.DotNet.Public;
using PayloadCMS.DotNet.Public.Models.Errors;

namespace Payload.CMS.Tests;

public class PayloadSDKErrorTests
{
    // ── body is null or non-JSON ──────────────────────────────────

    [Fact]
    public void Result_WhenBodyIsNull_ReturnsEmptyList()
    {
        var error = new PayloadSDKError(400, body: null);

        Assert.Empty(error.Result);
    }

    [Fact]
    public void Result_WhenBodyIsNotJson_ReturnsEmptyList()
    {
        var error = new PayloadSDKError(400, body: "Internal Server Error");

        Assert.Empty(error.Result);
    }

    [Fact]
    public void Result_WhenBodyHasNoErrorsKey_ReturnsEmptyList()
    {
        var error = new PayloadSDKError(400, body: """{"status":400}""");

        Assert.Empty(error.Result);
    }

    [Fact]
    public void Result_WhenErrorsArrayIsEmpty_ReturnsEmptyList()
    {
        var error = new PayloadSDKError(400, body: """{"errors":[]}""");

        Assert.Empty(error.Result);
    }

    [Fact]
    public void Result_WhenBodyIsJsonNull_ReturnsEmptyList()
    {
        var error = new PayloadSDKError(400, body: "null");

        Assert.Empty(error.Result);
    }

    // ── top-level message without an errors array ─────────────────

    [Fact]
    public void Result_WhenBodyHasOnlyTopLevelMessage_HasOneEntryWithThatMessage()
    {
        // Payload's answer to an unknown collection, global or route.
        var error = new PayloadSDKError(404, body: """{"message":"Route not found \"/api/post\""}""");

        var entry = Assert.Single(error.Result);
        Assert.Equal("Route not found \"/api/post\"", entry.Message);
        Assert.Null(entry.Name);
        Assert.Null(entry.Field);
    }

    [Fact]
    public void Result_TopLevelMessageEntry_JsonHoldsOnlyTheMessage()
    {
        // Other top-level keys stay out of the entry; they are on Body.
        var body = """{"message":"Unknown error","noJobsRemaining":true}""";
        var error = new PayloadSDKError(500, body: body);

        var entry = Assert.Single(error.Result);
        Assert.Equal(new Dictionary<string, object?> { ["message"] = "Unknown error" }, entry.Json);
    }

    [Fact]
    public void Result_WhenErrorsIsNullAndTopLevelMessagePresent_HasOneEntry()
    {
        var error = new PayloadSDKError(400, body: """{"errors":null,"message":"Top level"}""");

        Assert.Equal("Top level", Assert.Single(error.Result).Message);
    }

    [Fact]
    public void Result_WhenErrorsIsNotAnArrayAndTopLevelMessagePresent_HasOneEntry()
    {
        var error = new PayloadSDKError(400, body: """{"errors":{"message":"Nested"},"message":"Top level"}""");

        Assert.Equal("Top level", Assert.Single(error.Result).Message);
    }

    [Fact]
    public void Result_WhenErrorsArrayIsEmpty_IgnoresTopLevelMessage()
    {
        var error = new PayloadSDKError(400, body: """{"errors":[],"message":"Top level"}""");

        Assert.Empty(error.Result);
    }

    [Fact]
    public void Result_WhenErrorsArrayHasEntries_IgnoresTopLevelMessage()
    {
        // A partly-failed bulk write carries both; only errors[] becomes entries.
        var body = """{"docs":[],"errors":[{"id":"a1","message":"Locked"}],"message":"Unable to update 1 out of 1 Posts"}""";
        var error = new PayloadSDKError(400, body: body);

        Assert.Equal("Locked", Assert.Single(error.Result).Message);
    }

    [Fact]
    public void Result_WhenTopLevelMessageIsNotAString_ReturnsEmptyList()
    {
        var error = new PayloadSDKError(400, body: """{"message":5}""");

        Assert.Empty(error.Result);
    }

    // ── base fields ───────────────────────────────────────────────

    [Fact]
    public void Result_PopulatesName()
    {
        var body = """{"errors":[{"name":"ValidationError","message":"The following field is invalid: title"}]}""";
        var error = new PayloadSDKError(400, body: body);

        Assert.Single(error.Result);
        Assert.Equal("ValidationError", error.Result[0].Name);
    }

    [Fact]
    public void Result_PopulatesMessage()
    {
        var body = """{"errors":[{"name":"Forbidden","message":"You are not allowed to perform this action."}]}""";
        var error = new PayloadSDKError(403, body: body);

        Assert.Equal("You are not allowed to perform this action.", error.Result[0].Message);
    }

    [Fact]
    public void Result_PopulatesField_ForMongooseValidationItems()
    {
        var body = """{"errors":[{"message":"Value must be unique","field":"email"}]}""";
        var error = new PayloadSDKError(400, body: body);

        Assert.Equal("email", error.Result[0].Field);
    }

    [Fact]
    public void Result_NullName_WhenNameAbsent()
    {
        var body = """{"errors":[{"message":"Something went wrong"}]}""";
        var error = new PayloadSDKError(400, body: body);

        Assert.Null(error.Result[0].Name);
    }

    [Fact]
    public void Result_NullField_WhenFieldAbsent()
    {
        var body = """{"errors":[{"name":"Forbidden","message":"No access."}]}""";
        var error = new PayloadSDKError(403, body: body);

        Assert.Null(error.Result[0].Field);
    }

    // ── Json escape hatch ─────────────────────────────────────────

    [Fact]
    public void Result_JsonContainsRawEntry()
    {
        var body = """
            {
              "errors": [{
                "name": "ValidationError",
                "message": "The following field is invalid: title",
                "data": {
                  "collection": "posts",
                  "errors": [{ "message": "Required", "path": "title" }]
                }
              }]
            }
            """;
        var error = new PayloadSDKError(400, body: body);

        Assert.True(error.Result[0].Json.ContainsKey("data"));
    }

    [Fact]
    public void Result_JsonAllowsConsumerToReadDataBlock()
    {
        var body = """
            {
              "errors": [{
                "name": "ValidationError",
                "message": "The following field is invalid: title",
                "data": {
                  "collection": "posts",
                  "errors": [{ "message": "Required", "path": "title" }]
                }
              }]
            }
            """;
        var error = new PayloadSDKError(400, body: body);
        var data = error.Result[0].Json["data"] as Dictionary<string, object?>;

        Assert.NotNull(data);
        Assert.Equal("posts", data["collection"]);
    }

    // ── multiple errors ───────────────────────────────────────────

    [Fact]
    public void Result_MultipleItems_AllPopulated()
    {
        var body = """
            {
              "errors": [
                { "name": "Forbidden", "message": "No access." },
                { "message": "Something went wrong" }
              ]
            }
            """;
        var error = new PayloadSDKError(400, body: body);

        Assert.Equal(2, error.Result.Count);
        Assert.Equal("Forbidden", error.Result[0].Name);
        Assert.Null(error.Result[1].Name);
    }

    [Fact]
    public void Result_SkipsNullItemsInErrorsArray()
    {
        var body = """
            {
              "errors": [
                null,
                { "name": "Forbidden", "message": "No access." }
              ]
            }
            """;
        var error = new PayloadSDKError(400, body: body);

        Assert.Single(error.Result);
        Assert.Equal("Forbidden", error.Result[0].Name);
    }

    // ── Body and ServerStack passthrough ────────────────────────────────

    [Fact]
    public void Body_IsPreservedVerbatim()
    {
        var body = """{"errors":[{"name":"Forbidden","message":"No access."}]}""";
        var error = new PayloadSDKError(403, body: body);

        Assert.Equal(body, error.Body);
    }

    [Fact]
    public void ServerStack_IsNullWhenAbsent()
    {
        var error = new PayloadSDKError(400, body: """{"errors":[]}""");

        Assert.Null(error.ServerStack);
    }

    [Fact]
    public void ServerStack_IsPopulatedFromBody()
    {
        var body = """{"errors":[],"stack":"Error\n    at Object.<anonymous>"}""";
        var error = new PayloadSDKError(400, body: body);

        Assert.Equal("Error\n    at Object.<anonymous>", error.ServerStack);
    }

    // ── StatusCode and Message ────────────────────────────────────

    [Fact]
    public void StatusCode_IsSet()
    {
        var error = new PayloadSDKError(422);

        Assert.Equal(422, error.StatusCode);
    }

    [Fact]
    public void Message_DefaultsToStatusCodeMessage()
    {
        var error = new PayloadSDKError(404);

        Assert.Equal("[PayloadSDKError] Request failed with status: 404", error.Message);
    }

    [Fact]
    public void Message_IsFirstEntryMessage_WhenErrorsArrayHasEntries()
    {
        var body = """{"errors":[{"message":"First"},{"message":"Second"}]}""";
        var error = new PayloadSDKError(400, body: body);

        Assert.Equal("First", error.Message);
    }

    [Fact]
    public void Message_IsTopLevelMessage_WhenBodyHasNoErrorsArray()
    {
        var error = new PayloadSDKError(404, body: """{"message":"Route not found \"/api/post\""}""");

        Assert.Equal("Route not found \"/api/post\"", error.Message);
    }

    [Fact]
    public void Message_IsEmpty_WhenFirstEntryMessageIsEmpty()
    {
        // Only a missing message falls back, not an empty one.
        var error = new PayloadSDKError(400, body: """{"errors":[{"message":""}]}""");

        Assert.Equal("", error.Message);
    }

    [Fact]
    public void Message_FallsBackToStatusCodeMessage_WhenFirstEntryHasNoMessage()
    {
        var body = """{"errors":[{"name":"APIError"},{"message":"Second"}]}""";
        var error = new PayloadSDKError(400, body: body);

        Assert.Equal("[PayloadSDKError] Request failed with status: 400", error.Message);
    }

    [Fact]
    public void Message_FallsBackToStatusCodeMessage_WhenErrorsArrayIsEmpty()
    {
        var error = new PayloadSDKError(400, body: """{"errors":[]}""");

        Assert.Equal("[PayloadSDKError] Request failed with status: 400", error.Message);
    }

    [Fact]
    public void Message_FallsBackToStatusCodeMessage_WhenBodyIsNotJson()
    {
        // An HTML page, e.g. from a wrong base URL.
        var error = new PayloadSDKError(404, body: "<html><body>Not Found</body></html>");

        Assert.Equal("[PayloadSDKError] Request failed with status: 404", error.Message);
    }
}
