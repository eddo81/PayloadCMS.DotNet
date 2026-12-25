using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PayloadCMS.DotNet.Public;
using PayloadCMS.DotNet.Public.Config;
using PayloadCMS.DotNet.Public.Extensions;
using PayloadCMS.DotNet.Public.Query;
using PayloadCMS.DotNet.Public.Upload;

namespace Payload.CMS.Tests;

/// <summary>
/// Mock HTTP handler that returns a preset response for every request.
/// Captures the last outbound request for assertion.
/// </summary>
internal sealed class MockHandler : HttpMessageHandler
{
    private readonly HttpStatusCode _statusCode;
    private readonly string _responseBody;

    public HttpRequestMessage? LastRequest { get; private set; }

    public MockHandler(HttpStatusCode statusCode, string responseBody)
    {
        _statusCode = statusCode;
        _responseBody = responseBody;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        LastRequest = request;

        var response = new HttpResponseMessage(_statusCode)
        {
            Content = new StringContent(_responseBody, Encoding.UTF8, "application/json"),
        };

        return Task.FromResult(response);
    }
}

/// <summary>
/// Builds a <see cref="PayloadSDK"/> wired to a <see cref="MockHandler"/>.
/// </summary>
internal static class SdkFactory
{
    internal static (PayloadSDK Sdk, MockHandler Handler) Create(HttpStatusCode statusCode, string responseBody, PayloadSDKConfig? config = null)
    {
        var handler = new MockHandler(statusCode, responseBody);
        var httpClient = new HttpClient(handler);
        var sdk = new PayloadSDK("http://localhost:3000", config, httpClient);

        return (sdk, handler);
    }
}

public class PayloadSDKTests
{
    // ── Find ────────────────────────────────────────────────────

    // ── encoding configuration ──────────────────────────────────

    private const string OnePageOfPosts = """
        {
          "docs": [{ "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }],
          "totalDocs": 1, "limit": 10, "totalPages": 1, "page": 1,
          "pagingCounter": 1, "hasPrevPage": false, "hasNextPage": false,
          "prevPage": null, "nextPage": null
        }
        """;

    [Fact]
    public async Task Find_WithDefaultConfig_PercentEncodesBrackets()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, OnePageOfPosts);

        var query = new QueryBuilder().Where(where => where.Field("title").IsEqualTo("foo"));
        await sdk.Find("posts", query);

        // The default is strict encoding, which is what qs-esm produces and what a Payload
        // developer sees in the official documentation.
        Assert.Contains("where%5Btitle%5D%5Bequals%5D=foo", handler.LastRequest!.RequestUri!.OriginalString);
    }

    [Fact]
    public async Task Find_WithStrictEncodingDisabled_LeavesBracketsLiteral()
    {
        var config = new PayloadSDKConfig { StrictEncoding = false };
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, OnePageOfPosts, config);

        var query = new QueryBuilder().Where(where => where.Field("title").IsEqualTo("foo"));
        await sdk.Find("posts", query);

        Assert.Contains("where[title][equals]=foo", handler.LastRequest!.RequestUri!.OriginalString);
    }

    [Fact]
    public async Task AddPayloadSDK_OptionsDelegate_IsApplied()
    {
        var handler = new MockHandler(HttpStatusCode.OK, OnePageOfPosts);
        var services = new ServiceCollection();
        services.AddPayloadSDK("http://localhost:3000", options => options.StrictEncoding = false, new HttpClient(handler));

        // The registered factory ignores the provider, so no container is needed.
        var sdk = (PayloadSDK)services.Single().ImplementationFactory!(null!);
        var query = new QueryBuilder().Where(where => where.Field("title").IsEqualTo("foo"));
        await sdk.Find("posts", query);

        Assert.Contains("where[title][equals]=foo", handler.LastRequest!.RequestUri!.OriginalString);
    }

    [Fact]
    public async Task Find_ReturnsPaginatedDocsDTO()
    {
        const string json = """
            {
              "docs": [{ "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }],
              "totalDocs": 1, "limit": 10, "totalPages": 1, "page": 1,
              "pagingCounter": 1, "hasPrevPage": false, "hasNextPage": false,
              "prevPage": null, "nextPage": null
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.Find("posts");

        Assert.Equal(1, result.TotalDocs);
        Assert.Single(result.Docs);
        Assert.Equal("abc123", result.Docs[0].Id);
        Assert.Equal(HttpMethod.Get, handler.LastRequest!.Method);
        Assert.Contains("/api/posts", handler.LastRequest.RequestUri!.ToString());
    }

    // ── FindById ────────────────────────────────────────────────

    [Fact]
    public async Task FindById_ReturnsDocumentDTO()
    {
        const string json = """
            { "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.FindById("posts", "abc123");

        Assert.Equal("abc123", result.Id);
        Assert.Equal(HttpMethod.Get, handler.LastRequest!.Method);
        Assert.Contains("/api/posts/abc123", handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task FindById_NumericId_IsNormalizedToString()
    {
        // Postgres/SQLite adapters return numeric ids instead of Mongo-style strings.
        const string json = """
            { "id": 42, "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.FindById("posts", "42");

        Assert.Equal("42", result.Id);
    }

    // ── Create ──────────────────────────────────────────────────

    [Fact]
    public async Task Create_PostsJsonBodyAndReturnsDocumentDTO()
    {
        const string json = """
            { "doc": { "id": "new1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, json);

        var data = new Dictionary<string, object?> { ["title"] = "Hello" };
        var result = await sdk.Create("posts", data);

        Assert.Equal("new1", result.Id);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("/api/posts", handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task Create_WithDraftQuery_AppendsDraftParamToUrl()
    {
        // Draft writes: saving a draft requires ?draft=true on the POST (Payload v3 drafts).
        const string json = """
            { "doc": { "id": "new1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, json);

        var data = new Dictionary<string, object?> { ["title"] = "Hello" };
        var query = new QueryBuilder().Draft(true);
        await sdk.Create("posts", data, query);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("draft=true", handler.LastRequest.RequestUri!.Query);
    }

    private const string CreatedDocJson = """
        { "doc": { "id": "new1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
        """;

    [Fact]
    public async Task Create_WithUnspecifiedDateTimeInBody_SendsUtcInstantEndingInZ()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, CreatedDocJson);
        var data = new Dictionary<string, object?>
        {
            ["publishedAt"] = new DateTime(2026, 3, 15, 10, 30, 0, DateTimeKind.Unspecified),
        };

        await sdk.Create("posts", data);

        var sent = await handler.LastRequest!.Content!.ReadAsStringAsync();
        Assert.Equal("""{"publishedAt":"2026-03-15T10:30:00.000Z"}""", sent);
    }

    [Fact]
    public async Task Create_WithDateTimeOffsetInBody_SendsTheSameInstantInUtc()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, CreatedDocJson);
        var data = new Dictionary<string, object?>
        {
            ["publishedAt"] = new DateTimeOffset(2026, 3, 15, 12, 30, 0, TimeSpan.FromHours(2)),
        };

        await sdk.Create("posts", data);

        var sent = await handler.LastRequest!.Content!.ReadAsStringAsync();
        Assert.Equal("""{"publishedAt":"2026-03-15T10:30:00.000Z"}""", sent);
    }

    [Fact]
    public async Task Create_WithBigIntegerInBody_SendsItsDigits()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, CreatedDocJson);
        var data = new Dictionary<string, object?>
        {
            ["views"] = BigInteger.Parse("12345678901234567890", CultureInfo.InvariantCulture),
        };

        await sdk.Create("posts", data);

        var sent = await handler.LastRequest!.Content!.ReadAsStringAsync();
        Assert.Equal("""{"views":12345678901234567890}""", sent);
    }

    [Fact]
    public async Task Create_WithNaNInBody_ThrowsBeforeSending()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, CreatedDocJson);
        var data = new Dictionary<string, object?> { ["views"] = double.NaN };

        await Assert.ThrowsAsync<ArgumentException>(() => sdk.Create("posts", data));

        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task Create_WithFileAndUnspecifiedDateTime_SendsUtcInstantInPayloadPart()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, CreatedDocJson);
        var data = new Dictionary<string, object?>
        {
            ["takenAt"] = new DateTime(2026, 3, 15, 10, 30, 0, DateTimeKind.Unspecified),
        };
        var file = new PayloadCMS.DotNet.Public.Upload.FileUpload(new byte[] { 1, 2, 3 }, "photo.png", "image/png");

        await sdk.Create("media", data, file: file);

        var multipart = Assert.IsType<MultipartFormDataContent>(handler.LastRequest!.Content);
        string? payloadText = null;

        foreach (var part in multipart)
        {
            if (part.Headers.ContentDisposition!.Name!.Trim('"') == "_payload")
            {
                payloadText = await part.ReadAsStringAsync();
            }
        }

        Assert.Equal("""{"takenAt":"2026-03-15T10:30:00.000Z"}""", payloadText);
    }

    [Fact]
    public async Task Create_WithFile_SendsMultipartWithPlainStringPayloadPart()
    {
        const string json = """
            { "doc": { "id": "new1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, json);

        var data = new Dictionary<string, object?> { ["alt"] = "My image" };
        var file = new PayloadCMS.DotNet.Public.Upload.FileUpload(new byte[] { 1, 2, 3 }, "photo.png", "image/png");
        await sdk.Create("media", data, file: file);

        var multipart = Assert.IsType<MultipartFormDataContent>(handler.LastRequest!.Content);
        HttpContent? filePart = null;
        HttpContent? payloadPart = null;

        foreach (var part in multipart)
        {
            if (part.Headers.ContentDisposition!.Name!.Trim('"') == "file")
            {
                filePart = part;
            }

            if (part.Headers.ContentDisposition!.Name!.Trim('"') == "_payload")
            {
                payloadPart = part;
            }
        }

        Assert.NotNull(filePart);
        Assert.Equal("image/png", filePart!.Headers.ContentType!.MediaType);

        // _payload must be a plain string field (TS: formData.append('_payload', JSON.stringify(data))),
        // NOT an application/json part — some multipart parsers treat typed parts as files.
        Assert.NotNull(payloadPart);
        Assert.NotEqual("application/json", payloadPart!.Headers.ContentType?.MediaType);
        var payloadText = await payloadPart.ReadAsStringAsync();
        Assert.Contains("My image", payloadText);
    }

    [Fact]
    public async Task Create_WithFileAndNoMimeType_DeclaresOctetStreamOnTheFilePart()
    {
        const string json = """
            { "doc": { "id": "new1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, json);

        var data = new Dictionary<string, object?> { ["alt"] = "My image" };
        var file = new PayloadCMS.DotNet.Public.Upload.FileUpload(new byte[] { 1, 2, 3 }, "photo.png");
        await sdk.Create("media", data, file: file);

        var multipart = Assert.IsType<MultipartFormDataContent>(handler.LastRequest!.Content);
        HttpContent? filePart = null;

        foreach (var part in multipart)
        {
            if (part.Headers.ContentDisposition!.Name!.Trim('"') == "file")
            {
                filePart = part;
            }
        }

        // A part with no Content-Type is read as text/plain by the server, which is then stored as
        // the document's mimeType. The file part must always declare something.
        Assert.NotNull(filePart);
        Assert.NotNull(filePart!.Headers.ContentType);
        Assert.Equal("application/octet-stream", filePart.Headers.ContentType!.MediaType);
    }

    [Theory]
    [InlineData("text/plain; charset=utf-8", "text/plain; charset=utf-8")]
    [InlineData("image/png; foo=bar", "image/png; foo=bar")]
    [InlineData(" image/png ", "image/png")]
    public async Task Create_WithFile_SendsTheMimeTypeWithItsParameters(string mimeType, string expected)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, """{ "doc": { "id": "new1" } }""");
        var file = new PayloadCMS.DotNet.Public.Upload.FileUpload(new byte[] { 1, 2, 3 }, "a.txt", mimeType);

        await sdk.Create("media", new Dictionary<string, object?>(), file: file);

        var multipart = Assert.IsType<MultipartFormDataContent>(handler.LastRequest!.Content);
        var filePart = multipart.Single(part => part.Headers.ContentDisposition!.Name!.Trim('"') == "file");

        Assert.Equal(expected, filePart.Headers.ContentType!.ToString());
    }

    [Theory]
    [InlineData("png")]
    [InlineData("image/\u00e5")]
    [InlineData("image/png\r\nX-Evil: 1")]
    public async Task Create_WithAMimeTypeThatCannotBeRead_SendsTheFilePartWithoutOne(string mimeType)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, """{ "doc": { "id": "new1" } }""");
        var file = new PayloadCMS.DotNet.Public.Upload.FileUpload(new byte[] { 1, 2, 3 }, "a.png", mimeType);

        await sdk.Create("media", new Dictionary<string, object?>(), file: file);

        var multipart = Assert.IsType<MultipartFormDataContent>(handler.LastRequest!.Content);
        var filePart = multipart.Single(part => part.Headers.ContentDisposition!.Name!.Trim('"') == "file");

        Assert.Null(filePart.Headers.ContentType);
        Assert.False(filePart.Headers.Contains("X-Evil"));
    }

    [Theory]
    [InlineData("a\"b.png", "a%22b.png")]
    [InlineData("\"a\"", "%22a%22")]
    [InlineData("a\rb.png", "a%0Db.png")]
    [InlineData("a\nb.png", "a%0Ab.png")]
    [InlineData("a%22b.png", "a%22b.png")]
    public async Task Create_WithFile_EscapesQuotesAndLineBreaksInTheFileName(string fileName, string expected)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, """{ "doc": { "id": "new1" } }""");
        var file = new PayloadCMS.DotNet.Public.Upload.FileUpload(new byte[] { 1, 2, 3 }, fileName);

        await sdk.Create("media", new Dictionary<string, object?>(), file: file);

        var multipart = Assert.IsType<MultipartFormDataContent>(handler.LastRequest!.Content);
        var filePart = multipart.Single(part => part.Headers.ContentDisposition!.Name!.Trim('"') == "file");

        Assert.Equal(expected, filePart.Headers.ContentDisposition!.FileName!.Trim('"'));
    }

    [Fact]
    public async Task Create_WithData1000LevelsDeep_SendsIt()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, """{ "doc": { "id": "new1" } }""");
        object deep = new List<object?>();

        for (var level = 2; level < 1000; level++)
        {
            deep = new List<object?> { deep };
        }

        await sdk.Create("posts", new Dictionary<string, object?> { ["x"] = deep });

        var body = await handler.LastRequest!.Content!.ReadAsStringAsync();

        Assert.Contains(new string('[', 999), body);
    }

    [Theory]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    public async Task FindById_WithAResponseNestedDeep_ReadsItUpTo1000Levels(int levels, bool reads)
    {
        var json = "{ \"id\": \"abc123\", \"x\": " + new string('[', levels - 1) + new string(']', levels - 1) + " }";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.OK, json);

        var exception = await Record.ExceptionAsync(() => sdk.FindById("posts", "abc123"));

        Assert.Equal(reads ? null : typeof(JsonException), exception?.GetType());
    }

    [Fact]
    public async Task Find_WithAWhereValue1000LevelsDeep_SendsIt()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, OnePageOfPosts);
        object deep = new List<object?>();

        for (var level = 2; level < 1000; level++)
        {
            deep = new List<object?> { deep };
        }

        await sdk.Find("posts", new QueryBuilder().Where(where => where.Field("x").IsEqualTo(deep)));

        Assert.NotNull(handler.LastRequest);
    }

    // ── UpdateById ──────────────────────────────────────────────

    [Fact]
    public async Task UpdateById_PatchesDocumentAndReturnsDTO()
    {
        const string json = """
            { "doc": { "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var data = new Dictionary<string, object?> { ["title"] = "Updated" };
        var result = await sdk.UpdateById("posts", "abc123", data);

        Assert.Equal("abc123", result.Id);
        Assert.Equal(HttpMethod.Patch, handler.LastRequest!.Method);
        Assert.Contains("/api/posts/abc123", handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task UpdateById_WithDraftQuery_AppendsDraftParamToUrl()
    {
        const string json = """
            { "doc": { "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var data = new Dictionary<string, object?> { ["title"] = "Draft edit" };
        var query = new QueryBuilder().Draft(true);
        await sdk.UpdateById("posts", "abc123", data, query);

        Assert.Equal(HttpMethod.Patch, handler.LastRequest!.Method);
        Assert.Contains("/api/posts/abc123", handler.LastRequest.RequestUri!.ToString());
        Assert.Contains("draft=true", handler.LastRequest.RequestUri!.Query);
    }

    // ── DeleteById ──────────────────────────────────────────────

    [Fact]
    public async Task DeleteById_DeletesDocumentAndReturnsDTO()
    {
        const string json = """
            { "doc": { "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.DeleteById("posts", "abc123");

        Assert.Equal("abc123", result.Id);
        Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);
        Assert.Contains("/api/posts/abc123", handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task DeleteById_WithTrashQuery_AppendsTrashParamToUrl()
    {
        // Permanently deleting an already soft-deleted document requires trash=true —
        // without it, the server can't even find a trashed document by ID (404).
        const string json = """
            { "doc": { "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var query = new QueryBuilder().Trash(true);
        await sdk.DeleteById("posts", "abc123", query);

        Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);
        Assert.Contains("/api/posts/abc123", handler.LastRequest.RequestUri!.ToString());
        Assert.Contains("trash=true", handler.LastRequest.RequestUri!.Query);
    }

    // ── Update (bulk) ───────────────────────────────────────────

    [Fact]
    public async Task Update_PatchesAndReturnsBulkOperationDTO()
    {
        const string json = """
            {
              "docs": [{ "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }],
              "errors": []
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var data = new Dictionary<string, object?> { ["published"] = false };
        var query = new QueryBuilder().Where(where => where.Field("title").IsEqualTo("Hello"));
        var result = await sdk.Update("posts", data, query);

        Assert.Single(result.Docs);
        Assert.Empty(result.Errors);
        Assert.Equal(HttpMethod.Patch, handler.LastRequest!.Method);
    }

    // A partially-failing bulk operation is answered with 400, not 200 — the body shape below is
    // the one Payload actually sends, captured from a live instance.
    private const string PartialBulkFailure = """
        {
          "docs": [
            { "id": "ok1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" },
            { "id": "ok2", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
          ],
          "errors": [
            { "id": "bad1", "message": "The following field is invalid: Parity Bulk Guard" }
          ],
          "message": "Something went wrong."
        }
        """;

    [Fact]
    public async Task Update_WhenSomeDocumentsFail_ReturnsTheResultInsteadOfThrowing()
    {
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.BadRequest, PartialBulkFailure);

        var data = new Dictionary<string, object?> { ["published"] = false };
        var query = new QueryBuilder().Where(where => where.Field("title").IsEqualTo("Hello"));
        var result = await sdk.Update("posts", data, query);

        // The documents that did update are the part a caller needs in order to recover.
        Assert.Equal(2, result.Docs.Count);
        Assert.Single(result.Errors);
        Assert.Equal("bad1", result.Errors[0].Id);
    }

    [Fact]
    public async Task Delete_WhenSomeDocumentsFail_ReturnsTheResultInsteadOfThrowing()
    {
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.BadRequest, PartialBulkFailure);

        var query = new QueryBuilder().Where(where => where.Field("title").IsEqualTo("Hello"));
        var result = await sdk.Delete("posts", query);

        Assert.Equal(2, result.Docs.Count);
        Assert.Single(result.Errors);
    }

    [Fact]
    public async Task Update_WithAnOrdinaryBadRequest_StillThrows()
    {
        // No "docs" key, so this is a rejected request rather than a partial result.
        const string json = """{ "errors": [{ "message": "Missing 'where' query." }] }""";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.BadRequest, json);

        var data = new Dictionary<string, object?> { ["published"] = false };
        var query = new QueryBuilder();

        var error = await Assert.ThrowsAsync<PayloadSDKError>(() => sdk.Update("posts", data, query));

        Assert.Equal(400, error.StatusCode);
    }

    [Fact]
    public async Task Update_WithANonJsonBadRequest_StillThrows()
    {
        // A proxy or gateway can answer with HTML. Inspecting the body must not turn this into a
        // parse failure or a silent success.
        const string html = "<html><body>400 Bad Request</body></html>";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.BadRequest, html);

        var data = new Dictionary<string, object?> { ["published"] = false };
        var query = new QueryBuilder();

        var error = await Assert.ThrowsAsync<PayloadSDKError>(() => sdk.Update("posts", data, query));

        Assert.Equal(400, error.StatusCode);
    }

    // ── Delete (bulk) ───────────────────────────────────────────

    [Fact]
    public async Task Delete_DeletesAndReturnsBulkOperationDTO()
    {
        const string json = """
            {
              "docs": [{ "id": "abc123", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }],
              "errors": []
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var query = new QueryBuilder().Where(where => where.Field("title").Contains("Test"));
        var result = await sdk.Delete("posts", query);

        Assert.Single(result.Docs);
        Assert.Empty(result.Errors);
        Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);
    }

    // ── Count ───────────────────────────────────────────────────

    [Fact]
    public async Task Count_ReturnsTotalDocs()
    {
        const string json = """{ "totalDocs": 42 }""";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.Count("posts");

        Assert.Equal(42, result.TotalDocs);
    }

    // ── FindGlobal ──────────────────────────────────────────────

    [Fact]
    public async Task FindGlobal_ReturnsDocumentDTO()
    {
        const string json = """
            { "id": "g1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.FindGlobal("site-settings");

        Assert.Equal("g1", result.Id);
        Assert.Contains("/api/globals/site-settings", handler.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task FindGlobal_WithQuery_AppendsParamsToUrl()
    {
        const string json = """
            { "id": "g1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var query = new QueryBuilder().Depth(1).Locale("sv");
        await sdk.FindGlobal("site-settings", query);

        Assert.Contains("depth=1", handler.LastRequest!.RequestUri!.Query);
        Assert.Contains("locale=sv", handler.LastRequest.RequestUri!.Query);
    }

    // ── UpdateGlobal ────────────────────────────────────────────

    [Fact]
    public async Task UpdateGlobal_PostsAndReturnsDocumentDTO()
    {
        const string json = """
            { "result": { "id": "g1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var data = new Dictionary<string, object?> { ["siteName"] = "Test" };
        var result = await sdk.UpdateGlobal("site-settings", data);

        Assert.Equal("g1", result.Id);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("/api/globals/site-settings", handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task UpdateGlobal_WithDraftQuery_AppendsDraftParamToUrl()
    {
        const string json = """
            { "result": { "id": "g1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var data = new Dictionary<string, object?> { ["siteName"] = "Draft name" };
        var query = new QueryBuilder().Draft(true);
        await sdk.UpdateGlobal("site-settings", data, query);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("draft=true", handler.LastRequest.RequestUri!.Query);
    }

    // ── FindVersions ────────────────────────────────────────────

    [Fact]
    public async Task FindVersions_ReturnsPaginatedDocsDTO()
    {
        const string json = """
            {
              "docs": [{ "id": "v1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }],
              "totalDocs": 1, "limit": 10, "totalPages": 1, "page": 1,
              "pagingCounter": 1, "hasPrevPage": false, "hasNextPage": false,
              "prevPage": null, "nextPage": null
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.FindVersions("posts");

        Assert.Single(result.Docs);
        Assert.Contains("/api/posts/versions", handler.LastRequest!.RequestUri!.ToString());
    }

    // ── FindVersionById ─────────────────────────────────────────

    [Fact]
    public async Task FindVersionById_ReturnsDocumentDTO()
    {
        const string json = """
            { "id": "v1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.FindVersionById("posts", "v1");

        Assert.Equal("v1", result.Id);
        Assert.Contains("/api/posts/versions/v1", handler.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task FindVersionById_WithTrashQuery_AppendsTrashParamToUrl()
    {
        const string json = """
            { "id": "v1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var query = new QueryBuilder().Trash(true);
        await sdk.FindVersionById("posts", "v1", query);

        Assert.Contains("trash=true", handler.LastRequest!.RequestUri!.Query);
    }

    // ── RestoreVersion ──────────────────────────────────────────

    [Fact]
    public async Task RestoreVersion_PostsAndReturnsDocumentDTO()
    {
        const string json = """
            { "id": "v1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.RestoreVersion("posts", "v1");

        Assert.Equal("v1", result.Id);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("/api/posts/versions/v1", handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task RestoreVersion_WithLocaleQuery_AppendsParamToUrl()
    {
        const string json = """
            { "id": "v1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var query = new QueryBuilder().Locale("sv");
        await sdk.RestoreVersion("posts", "v1", query);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("locale=sv", handler.LastRequest.RequestUri!.Query);
    }

    // ── FindGlobalVersions ──────────────────────────────────────

    [Fact]
    public async Task FindGlobalVersions_ReturnsPaginatedDocsDTO()
    {
        const string json = """
            {
              "docs": [{ "id": "gv1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }],
              "totalDocs": 1, "limit": 10, "totalPages": 1, "page": 1,
              "pagingCounter": 1, "hasPrevPage": false, "hasNextPage": false,
              "prevPage": null, "nextPage": null
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.FindGlobalVersions("site-settings");

        Assert.Single(result.Docs);
        Assert.Contains("/api/globals/site-settings/versions", handler.LastRequest!.RequestUri!.ToString());
    }

    // ── FindGlobalVersionById ───────────────────────────────────

    [Fact]
    public async Task FindGlobalVersionById_ReturnsDocumentDTO()
    {
        const string json = """
            { "id": "gv1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.FindGlobalVersionById("site-settings", "gv1");

        Assert.Equal("gv1", result.Id);
        Assert.Contains("/api/globals/site-settings/versions/gv1", handler.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task FindGlobalVersionById_WithDepthQuery_AppendsParamToUrl()
    {
        const string json = """
            { "id": "gv1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var query = new QueryBuilder().Depth(2);
        await sdk.FindGlobalVersionById("site-settings", "gv1", query);

        Assert.Contains("depth=2", handler.LastRequest!.RequestUri!.Query);
    }

    // ── RestoreGlobalVersion ────────────────────────────────────

    [Fact]
    public async Task RestoreGlobalVersion_PostsAndReturnsDocumentDTO()
    {
        const string json = """
            { "doc": { "id": "gv1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.RestoreGlobalVersion("site-settings", "gv1");

        Assert.Equal("gv1", result.Id);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("/api/globals/site-settings/versions/gv1", handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task RestoreGlobalVersion_WithLocaleQuery_AppendsParamToUrl()
    {
        const string json = """
            { "doc": { "id": "gv1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var query = new QueryBuilder().Locale("sv");
        await sdk.RestoreGlobalVersion("site-settings", "gv1", query);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("locale=sv", handler.LastRequest.RequestUri!.Query);
    }

    // ── Login ───────────────────────────────────────────────────

    [Fact]
    public async Task Login_ReturnsLoginResultDTO()
    {
        const string json = """
            {
              "message": "Auth Passed",
              "token": "tok123",
              "exp": 1700000000,
              "user": { "id": "u1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var credentials = new Dictionary<string, object?> { ["email"] = "a@b.com", ["password"] = "pass" };
        var result = await sdk.Login("users", credentials);

        Assert.Equal("tok123", result.Token);
        Assert.Equal(1700000000, result.Exp);
        Assert.Equal("u1", result.User.Id);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("/api/users/login", handler.LastRequest.RequestUri!.ToString());
    }

    // ── Me ──────────────────────────────────────────────────────

    [Fact]
    public async Task Me_ReturnsMeResultDTO()
    {
        const string json = """
            {
              "user": { "id": "u1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" },
              "collection": "users",
              "token": "tok123",
              "exp": 1700000000
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.Me("users");

        Assert.NotNull(result.User);
        Assert.Equal("u1", result.User.Id);
        Assert.Equal("users", result.Collection);
        Assert.Contains("/api/users/me", handler.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task Me_WhenNotAuthenticated_ReturnsNullUser()
    {
        const string json = """
            { "user": null, "message": "Account" }
            """;
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.Me("users");

        Assert.Null(result.User);
    }

    // ── RefreshToken ────────────────────────────────────────────

    [Fact]
    public async Task RefreshToken_ReturnsRefreshResultDTO()
    {
        const string json = """
            {
              "message": "Token refresh successful",
              "refreshedToken": "newtok",
              "exp": 1700000999,
              "user": { "id": "u1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.RefreshToken("users");

        Assert.Equal("newtok", result.RefreshedToken);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("/api/users/refresh-token", handler.LastRequest.RequestUri!.ToString());
    }

    // ── ForgotPassword ──────────────────────────────────────────

    [Fact]
    public async Task ForgotPassword_ReturnsMessageDTO()
    {
        const string json = """{ "message": "Success" }""";
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var data = new Dictionary<string, object?> { ["email"] = "a@b.com" };
        var result = await sdk.ForgotPassword("users", data);

        Assert.Equal("Success", result.Message);
        Assert.Contains("/api/users/forgot-password", handler.LastRequest!.RequestUri!.ToString());
    }

    // ── ResetPassword ───────────────────────────────────────────

    [Fact]
    public async Task ResetPassword_ReturnsResetPasswordResultDTO()
    {
        const string json = """
            {
              "token": "tok999",
              "user": { "id": "u1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" }
            }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var data = new Dictionary<string, object?> { ["token"] = "reset-tok", ["password"] = "newpass" };
        var result = await sdk.ResetPassword("users", data);

        Assert.Equal("u1", result.User.Id);
        Assert.Contains("/api/users/reset-password", handler.LastRequest!.RequestUri!.ToString());
    }

    // ── Logout ──────────────────────────────────────────────────

    [Fact]
    public async Task Logout_ReturnsMessageDTO()
    {
        const string json = """{ "message": "You have been logged out successfully." }""";
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var result = await sdk.Logout("users");

        Assert.Equal("You have been logged out successfully.", result.Message);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Contains("/api/users/logout", handler.LastRequest.RequestUri!.ToString());
    }

    // ── Unlock ──────────────────────────────────────────────────

    [Fact]
    public async Task Unlock_ReturnsMessageDTO()
    {
        const string json = """{ "message": "Success" }""";
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var data = new Dictionary<string, object?> { ["email"] = "a@b.com" };
        var result = await sdk.Unlock("users", data);

        Assert.Equal("Success", result.Message);
        Assert.Contains("/api/users/unlock", handler.LastRequest!.RequestUri!.ToString());
    }

    // ── Every method ────────────────────────────────────────────

    private static readonly QueryBuilder _query = new QueryBuilder().Depth(1);
    private static readonly Dictionary<string, object?> _data = new() { ["title"] = "T" };
    private static readonly Dictionary<string, string> _headers = new() { ["X-Tenant"] = "acme" };
    private static readonly FileUpload _photo = new(new byte[] { 1, 2, 3 }, "photo.png", "image/png");

    private static readonly Dictionary<string, Func<PayloadSDK, CancellationToken, Task>> _calls = new()
    {
        ["Find"] = (sdk, token) => sdk.Find("posts", _query, headers: _headers, cancellationToken: token),
        ["FindById"] = (sdk, token) => sdk.FindById("posts", "1", _query, headers: _headers, cancellationToken: token),
        ["Create"] = (sdk, token) => sdk.Create("posts", _data, _query, headers: _headers, cancellationToken: token),
        ["Delete"] = (sdk, token) => sdk.Delete("posts", _query, headers: _headers, cancellationToken: token),
        ["DeleteById"] = (sdk, token) => sdk.DeleteById("posts", "1", _query, headers: _headers, cancellationToken: token),
        ["Update"] = (sdk, token) => sdk.Update("posts", _data, _query, headers: _headers, cancellationToken: token),
        ["UpdateById"] = (sdk, token) => sdk.UpdateById("posts", "1", _data, _query, headers: _headers, cancellationToken: token),
        ["Count"] = (sdk, token) => sdk.Count("posts", _query, headers: _headers, cancellationToken: token),
        ["FindGlobal"] = (sdk, token) => sdk.FindGlobal("header", _query, headers: _headers, cancellationToken: token),
        ["UpdateGlobal"] = (sdk, token) => sdk.UpdateGlobal("header", _data, _query, headers: _headers, cancellationToken: token),
        ["FindVersions"] = (sdk, token) => sdk.FindVersions("posts", _query, headers: _headers, cancellationToken: token),
        ["FindVersionById"] = (sdk, token) => sdk.FindVersionById("posts", "1", _query, headers: _headers, cancellationToken: token),
        ["RestoreVersion"] = (sdk, token) => sdk.RestoreVersion("posts", "1", _query, headers: _headers, cancellationToken: token),
        ["FindGlobalVersions"] = (sdk, token) => sdk.FindGlobalVersions("header", _query, headers: _headers, cancellationToken: token),
        ["FindGlobalVersionById"] = (sdk, token) => sdk.FindGlobalVersionById("header", "1", _query, headers: _headers, cancellationToken: token),
        ["RestoreGlobalVersion"] = (sdk, token) => sdk.RestoreGlobalVersion("header", "1", _query, headers: _headers, cancellationToken: token),
        ["Login"] = (sdk, token) => sdk.Login("users", _data, headers: _headers, cancellationToken: token),
        ["Me"] = (sdk, token) => sdk.Me("users", headers: _headers, cancellationToken: token),
        ["RefreshToken"] = (sdk, token) => sdk.RefreshToken("users", headers: _headers, cancellationToken: token),
        ["ForgotPassword"] = (sdk, token) => sdk.ForgotPassword("users", _data, headers: _headers, cancellationToken: token),
        ["ResetPassword"] = (sdk, token) => sdk.ResetPassword("users", _data, headers: _headers, cancellationToken: token),
        ["VerifyEmail"] = (sdk, token) => sdk.VerifyEmail("users", "abc", headers: _headers, cancellationToken: token),
        ["Logout"] = (sdk, token) => sdk.Logout("users", headers: _headers, cancellationToken: token),
        ["Unlock"] = (sdk, token) => sdk.Unlock("users", _data, headers: _headers, cancellationToken: token),
        ["Request"] = (sdk, token) => sdk.Request(new RequestConfig(HttpMethod.Put, "/api/custom", _data, _query, Headers: _headers), token),
    };

    [Theory]
    [InlineData("Find", "GET", "/api/posts?depth=1", false)]
    [InlineData("FindById", "GET", "/api/posts/1?depth=1", false)]
    [InlineData("Create", "POST", "/api/posts?depth=1", true)]
    [InlineData("Delete", "DELETE", "/api/posts?depth=1", false)]
    [InlineData("DeleteById", "DELETE", "/api/posts/1?depth=1", false)]
    [InlineData("Update", "PATCH", "/api/posts?depth=1", true)]
    [InlineData("UpdateById", "PATCH", "/api/posts/1?depth=1", true)]
    [InlineData("Count", "GET", "/api/posts/count?depth=1", false)]
    [InlineData("FindGlobal", "GET", "/api/globals/header?depth=1", false)]
    [InlineData("UpdateGlobal", "POST", "/api/globals/header?depth=1", true)]
    [InlineData("FindVersions", "GET", "/api/posts/versions?depth=1", false)]
    [InlineData("FindVersionById", "GET", "/api/posts/versions/1?depth=1", false)]
    [InlineData("RestoreVersion", "POST", "/api/posts/versions/1?depth=1", false)]
    [InlineData("FindGlobalVersions", "GET", "/api/globals/header/versions?depth=1", false)]
    [InlineData("FindGlobalVersionById", "GET", "/api/globals/header/versions/1?depth=1", false)]
    [InlineData("RestoreGlobalVersion", "POST", "/api/globals/header/versions/1?depth=1", false)]
    [InlineData("Login", "POST", "/api/users/login", true)]
    [InlineData("Me", "GET", "/api/users/me", false)]
    [InlineData("RefreshToken", "POST", "/api/users/refresh-token", false)]
    [InlineData("ForgotPassword", "POST", "/api/users/forgot-password", true)]
    [InlineData("ResetPassword", "POST", "/api/users/reset-password", true)]
    [InlineData("VerifyEmail", "POST", "/api/users/verify/abc", false)]
    [InlineData("Logout", "POST", "/api/users/logout", false)]
    [InlineData("Unlock", "POST", "/api/users/unlock", true)]
    [InlineData("Request", "PUT", "/api/custom?depth=1", true)]
    public async Task EveryMethod_SendsAllItsArguments(string name, string method, string path, bool sendsData)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await _calls[name](sdk, CancellationToken.None);

        var request = handler.LastRequest!;
        Assert.Equal(method, request.Method.Method);
        Assert.Equal($"http://localhost:3000{path}", request.RequestUri!.AbsoluteUri);
        Assert.Equal("acme", HeaderValue(request, "X-Tenant"));
        Assert.Equal(sendsData, request.Content != null);

        if (sendsData)
        {
            Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
            Assert.Equal("""{"title":"T"}""", await request.Content.ReadAsStringAsync());
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _calls[name](sdk, new CancellationToken(canceled: true)));
    }

    private static readonly Dictionary<string, Func<PayloadSDK, Task>> _uploads = new()
    {
        ["Create"] = sdk => sdk.Create("media", _data, file: _photo),
        ["Update"] = sdk => sdk.Update("media", _data, _query, _photo),
        ["UpdateById"] = sdk => sdk.UpdateById("media", "1", _data, file: _photo),
        ["Request"] = sdk => sdk.Request(new RequestConfig(HttpMethod.Post, "/api/media", _data, File: _photo)),
        ["Request without a body"] = sdk => sdk.Request(new RequestConfig(HttpMethod.Post, "/api/media", File: _photo)),
    };

    [Theory]
    [InlineData("Create", """{"title":"T"}""")]
    [InlineData("Update", """{"title":"T"}""")]
    [InlineData("UpdateById", """{"title":"T"}""")]
    [InlineData("Request", """{"title":"T"}""")]
    [InlineData("Request without a body", "{}")]
    public async Task EveryUpload_SendsItsDataAndFile(string name, string expectedData)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await _uploads[name](sdk);

        var multipart = Assert.IsType<MultipartFormDataContent>(handler.LastRequest!.Content);
        var parts = multipart.ToDictionary(part => part.Headers.ContentDisposition!.Name!.Trim('"'));

        Assert.Equal(expectedData, await parts["_payload"].ReadAsStringAsync());
        Assert.Equal("photo.png", parts["file"].Headers.ContentDisposition!.FileName!.Trim('"'));
        Assert.Equal(new byte[] { 1, 2, 3 }, await parts["file"].ReadAsByteArrayAsync());
    }

    // ── Request escape hatch ────────────────────────────────────

    [Fact]
    public async Task Request_Get_ReturnsResponseAsReceived()
    {
        const string json = """{ "docs": [] }""";
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var config = new RequestConfig(HttpMethod.Get, "/api/posts");
        var response = await sdk.Request(config);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(json, await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpMethod.Get, handler.LastRequest!.Method);
    }

    [Fact]
    public async Task Request_NonSuccessStatus_ThrowsPayloadSDKError()
    {
        const string json = """{ "errors": [{ "message": "Not Found" }] }""";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.NotFound, json);

        var exception = await Assert.ThrowsAsync<PayloadSDKError>(
            () => sdk.Request(new RequestConfig(HttpMethod.Get, "/api/missing")));

        Assert.Equal(404, exception.StatusCode);
        Assert.Equal(json, exception.Body);
        Assert.Equal("Not Found", Assert.Single(exception.Result).Message);
        Assert.Equal(HttpStatusCode.NotFound, exception.Response!.StatusCode);
    }

    [Fact]
    public async Task Request_NonSuccessStatusWithNonJsonBody_ThrowsPayloadSDKError()
    {
        const string html = "<html><body>404</body></html>";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.NotFound, html);

        var exception = await Assert.ThrowsAsync<PayloadSDKError>(
            () => sdk.Request(new RequestConfig(HttpMethod.Get, "/no-such-route")));

        Assert.Equal(404, exception.StatusCode);
        Assert.Equal(html, exception.Body);
        Assert.Empty(exception.Result);
    }

    [Fact]
    public async Task Request_NonSuccessStatus_LeavesTheBodyReadableOnTheResponse()
    {
        const string json = """{ "errors": [{ "message": "Forbidden" }] }""";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.Forbidden, json);

        var exception = await Assert.ThrowsAsync<PayloadSDKError>(
            () => sdk.Request(new RequestConfig(HttpMethod.Get, "/api/posts")));

        Assert.Equal(json, await exception.Response!.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Request_SuccessStatus_ReturnsTheResponseUnread()
    {
        const string json = """{ "doc": {} }""";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.Created, json);

        var response = await sdk.Request(new RequestConfig(HttpMethod.Post, "/api/posts", new Dictionary<string, object?>()));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(json, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Request_WithoutBodyOrFile_SendsNoContent()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await sdk.Request(new RequestConfig(HttpMethod.Get, "/api/posts"));

        Assert.Null(handler.LastRequest!.Content);
    }

    [Fact]
    public async Task Request_WithFile_SendsMultipart()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.Created, "{}");

        var file = new FileUpload(new byte[] { 1, 2, 3 }, "photo.png", "image/png");
        var body = new Dictionary<string, object?> { ["alt"] = "A photo" };
        await sdk.Request(new RequestConfig(HttpMethod.Post, "/api/media", body, File: file));

        Assert.IsType<MultipartFormDataContent>(handler.LastRequest!.Content);
        var sent = await handler.LastRequest.Content!.ReadAsStringAsync();
        Assert.Contains("name=_payload", sent);
        Assert.Contains("A photo", sent);
    }

    [Fact]
    public async Task Request_Post_WithBody_SendsJson()
    {
        const string json = """{ "doc": { "id": "x1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" } }""";
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var requestBody = new Dictionary<string, object?> { ["title"] = "Hello" };
        var config = new RequestConfig(HttpMethod.Post, "/api/posts", requestBody);
        await sdk.Request(config);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        var responseBody = await handler.LastRequest.Content!.ReadAsStringAsync();
        Assert.Contains("Hello", responseBody);
    }

    [Fact]
    public async Task Request_WithQuery_AppendsQueryString()
    {
        const string json = """{ "docs": [] }""";
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        var query = new QueryBuilder().Where(where => where.Field("title").IsEqualTo("Test"));
        var config = new RequestConfig(HttpMethod.Get, "/api/posts", null, query);
        await sdk.Request(config);

        Assert.Contains("where", handler.LastRequest!.RequestUri!.Query);
    }

    // ── PayloadSDKError ────────────────────────────────────────────

    [Fact]
    public async Task Find_NonOkResponse_ThrowsPayloadSDKError()
    {
        const string json = """{ "errors": [{ "message": "Not found" }] }""";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.NotFound, json);

        var exception = await Assert.ThrowsAsync<PayloadSDKError>(() => sdk.Find("posts"));

        Assert.Equal(404, exception.StatusCode);
        Assert.NotEmpty(exception.Result);
    }

    [Fact]
    public async Task Find_NonOkResponseWithNonJsonBody_ThrowsPayloadSDKError()
    {
        // A proxy or gateway can answer with an HTML error page. The status check must
        // run before JSON parsing so this still surfaces as PayloadSDKError, not JsonException.
        const string html = "<html><body>502 Bad Gateway</body></html>";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.BadGateway, html);

        var exception = await Assert.ThrowsAsync<PayloadSDKError>(() => sdk.Find("posts"));

        Assert.Equal(502, exception.StatusCode);
        Assert.Equal(html, exception.Body);
        Assert.Empty(exception.Result);
    }

    [Fact]
    public async Task Login_Unauthorized_ThrowsPayloadSDKError()
    {
        const string json = """{ "errors": [{ "message": "Email or password is incorrect." }] }""";
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.Unauthorized, json);

        var credentials = new Dictionary<string, object?> { ["email"] = "a@b.com", ["password"] = "wrong" };
        var exception = await Assert.ThrowsAsync<PayloadSDKError>(() => sdk.Login("users", credentials));

        Assert.Equal(401, exception.StatusCode);
    }

    [Theory]
    [InlineData(500, "", null)]
    [InlineData(304, "\u00e5", "\u00e5")]
    public async Task ErrorBody_IsKept_AndAnEmptyOneIsNull(int status, string body, string? expected)
    {
        var (sdk, _) = SdkFactory.Create((HttpStatusCode)status, body);

        var findError = await Assert.ThrowsAsync<PayloadSDKError>(() => sdk.Find("posts"));
        var requestError = await Assert.ThrowsAsync<PayloadSDKError>(() => sdk.Request(new RequestConfig(HttpMethod.Get, "/api/custom")));

        Assert.Equal(status, findError.StatusCode);
        Assert.Equal(expected, findError.Body);
        Assert.Equal(status, requestError.StatusCode);
        Assert.Equal(expected, requestError.Body);
    }

    // ── Auth credential lifecycle ───────────────────────────────

    [Fact]
    public async Task SetJwtAuth_AddsAuthorizationHeader()
    {
        const string json = """
            { "user": { "id": "u1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" },
              "collection": "users", "token": "t", "exp": 0 }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        sdk.SetJwtAuth(new JwtAuth("tok123"));
        await sdk.Me("users");

        Assert.True(handler.LastRequest!.Headers.Contains("Authorization"));
        Assert.Contains("tok123", handler.LastRequest.Headers.GetValues("Authorization").First());
    }

    [Fact]
    public async Task SetApiKeyAuth_AddsApiKeyHeader()
    {
        const string json = """
            { "user": { "id": "u1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" },
              "collection": "users", "token": "", "exp": 0 }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        sdk.SetApiKeyAuth(new ApiKeyAuth("users", "key-abc"));
        await sdk.Me("users");

        Assert.True(handler.LastRequest!.Headers.Contains("Authorization"));
        var authHeader = handler.LastRequest.Headers.GetValues("Authorization").First();
        Assert.Contains("users", authHeader);
        Assert.Contains("key-abc", authHeader);
    }

    [Fact]
    public async Task ClearAuth_RemovesAuthorizationHeader()
    {
        const string json = """
            { "user": { "id": "u1", "createdAt": "2024-01-01T00:00:00Z", "updatedAt": "2024-01-01T00:00:00Z" },
              "collection": "users", "token": "", "exp": 0 }
            """;
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, json);

        sdk.SetJwtAuth(new JwtAuth("tok123"));
        sdk.ClearAuth();
        await sdk.Me("users");

        Assert.False(handler.LastRequest!.Headers.Contains("Authorization"));
    }

    // ── Custom and per-request headers ──────────────────────────

    private const string AnonymousMe = """
        { "user": null, "collection": "users", "token": "", "exp": 0 }
        """;

    private static string? HeaderValue(HttpRequestMessage request, string name)
    {
        string? value = null;

        if (request.Headers.TryGetValues(name, out var values))
        {
            value = string.Join(" | ", values);
        }

        return value;
    }

    [Theory]
    [InlineData("abc\n")]
    [InlineData("abc\r\n")]
    [InlineData("  abc\t")]
    public async Task HeaderValue_WithSpacesOrLineBreaksAtTheEnds_IsTrimmed(string value)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, AnonymousMe);

        sdk.SetJwtAuth(new JwtAuth(value));
        await sdk.Me("users", headers: new() { ["X-Tenant"] = value });

        Assert.Equal("Bearer abc", HeaderValue(handler.LastRequest!, "Authorization"));
        Assert.Equal("abc", HeaderValue(handler.LastRequest!, "X-Tenant"));
    }

    [Fact]
    public async Task SetHeaders_SentWithEveryRequest()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, AnonymousMe);

        sdk.SetHeaders(new() { ["X-Tenant"] = "acme" });
        await sdk.Me("users");
        Assert.Equal("acme", HeaderValue(handler.LastRequest!, "X-Tenant"));

        await sdk.Me("users");
        Assert.Equal("acme", HeaderValue(handler.LastRequest!, "X-Tenant"));
    }

    [Fact]
    public async Task PerRequestHeaders_OverrideCustomHeaders_ForThatRequestOnly()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, AnonymousMe);

        sdk.SetHeaders(new() { ["X-A"] = "base", ["X-B"] = "base" });
        await sdk.Me("users", headers: new() { ["X-B"] = "call", ["X-C"] = "call" });

        Assert.Equal("base", HeaderValue(handler.LastRequest!, "X-A"));
        Assert.Equal("call", HeaderValue(handler.LastRequest!, "X-B"));
        Assert.Equal("call", HeaderValue(handler.LastRequest!, "X-C"));

        await sdk.Me("users");

        Assert.Equal("base", HeaderValue(handler.LastRequest!, "X-B"));
        Assert.Null(HeaderValue(handler.LastRequest!, "X-C"));
    }

    [Fact]
    public async Task PerRequestHeaders_MatchNamesCaseInsensitively()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, AnonymousMe);

        sdk.SetHeaders(new() { ["X-B"] = "base" });
        await sdk.Me("users", headers: new() { ["x-b"] = "call" });

        Assert.Equal("call", HeaderValue(handler.LastRequest!, "X-B"));
    }

    [Fact]
    public async Task Credential_OverridesCustomAuthorization_WhateverItsCase()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, AnonymousMe);

        sdk.SetHeaders(new() { ["authorization"] = "Bearer custom" });
        sdk.SetJwtAuth(new JwtAuth("tok123"));
        await sdk.Me("users");

        Assert.Equal("Bearer tok123", HeaderValue(handler.LastRequest!, "Authorization"));
    }

    [Fact]
    public async Task PerRequestAuthorization_OverridesCredential_ForThatRequestOnly()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, AnonymousMe);

        sdk.SetJwtAuth(new JwtAuth("tok123"));
        await sdk.Me("users", headers: new() { ["Authorization"] = "Bearer other" });
        Assert.Equal("Bearer other", HeaderValue(handler.LastRequest!, "Authorization"));

        await sdk.Me("users");
        Assert.Equal("Bearer tok123", HeaderValue(handler.LastRequest!, "Authorization"));
    }

    [Fact]
    public async Task PerRequestAccept_OverridesDefault()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, AnonymousMe);

        await sdk.Me("users");
        Assert.Equal("application/json", HeaderValue(handler.LastRequest!, "Accept"));

        await sdk.Me("users", headers: new() { ["accept"] = "application/json; charset=utf-8" });
        Assert.Equal("application/json; charset=utf-8", HeaderValue(handler.LastRequest!, "Accept"));
    }

    [Fact]
    public async Task CustomAccept_OverridesDefault()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, AnonymousMe);

        sdk.SetHeaders(new() { ["accept"] = "application/json; charset=utf-8" });
        await sdk.Me("users");

        Assert.Equal("application/json; charset=utf-8", HeaderValue(handler.LastRequest!, "Accept"));
    }

    [Fact]
    public async Task CustomContentType_DoesNotReplaceTheBodyType()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, """{ "doc": { "id": "1" } }""");

        sdk.SetHeaders(new() { ["Content-Type"] = "text/plain" });
        await sdk.Create("posts", new() { ["title"] = "x" });

        Assert.Equal("application/json", handler.LastRequest!.Content!.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task RequestConfig_SendsNoDefaultAccept()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await sdk.Request(new RequestConfig(HttpMethod.Get, "/api/custom"));

        Assert.Null(HeaderValue(handler.LastRequest!, "Accept"));
    }

    [Fact]
    public async Task PerRequestContentType_DoesNotReplaceTheBodyType()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, """{ "doc": { "id": "1" } }""");

        await sdk.Create("posts", new() { ["title"] = "x" }, headers: new() { ["Content-Type"] = "text/plain" });

        Assert.Equal("application/json", handler.LastRequest!.Content!.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task RequestConfigHeaders_OverrideCustomHeadersAndCredential()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        sdk.SetHeaders(new() { ["X-A"] = "base" });
        sdk.SetJwtAuth(new JwtAuth("tok123"));
        await sdk.Request(new RequestConfig(HttpMethod.Get, "/api/custom", Headers: new() { ["x-a"] = "call", ["Authorization"] = "Bearer other" }));

        Assert.Equal("call", HeaderValue(handler.LastRequest!, "X-A"));
        Assert.Equal("Bearer other", HeaderValue(handler.LastRequest!, "Authorization"));
    }

    // ── CancellationToken propagation ───────────────────────────

    [Fact]
    public async Task Find_WithCancelledToken_ThrowsOperationCanceledException()
    {
        var handler = new MockHandler(HttpStatusCode.OK, "{}");
        var httpClient = new HttpClient(handler);
        var sdk = new PayloadSDK("http://localhost:3000", httpClient: httpClient);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => sdk.Find("posts", cancellationToken: cts.Token));
    }

    // ── Response body ───────────────────────────────────────────

    [Theory]
    [InlineData("[1,2]")]
    [InlineData("42")]
    [InlineData("null")]
    [InlineData("")]
    public async Task Find_WithNonObjectBody_ThrowsJsonException(string responseBody)
    {
        var (sdk, _) = SdkFactory.Create(HttpStatusCode.OK, responseBody);

        await Assert.ThrowsAsync<JsonException>(() => sdk.Find("posts"));
    }

    // ── Query values ────────────────────────────────────────────

    [Fact]
    public async Task Find_WithTimeSpanWhereValue_SendsItsSerializedText()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");
        var query = new QueryBuilder()
            .Where(where => where.Field("duration").IsEqualTo(TimeSpan.FromMinutes(90)));

        await sdk.Find("posts", query);

        Assert.Contains("where%5Bduration%5D%5Bequals%5D=01%3A30%3A00", handler.LastRequest!.RequestUri!.OriginalString);
    }

    // ── Path segments ───────────────────────────────────────────

    [Theory]
    [InlineData("", "abc123")]
    [InlineData(".", "abc123")]
    [InlineData("..", "abc123")]
    [InlineData("posts", "")]
    [InlineData("posts", ".")]
    [InlineData("posts", "..")]
    [InlineData("posts", null)]
    public async Task InvalidPathSegment_ThrowsBeforeSending(string slug, string? id)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await Assert.ThrowsAsync<ArgumentException>(() => sdk.DeleteById(slug, id!));

        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task InvalidGlobalSlug_ThrowsBeforeSending()
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await Assert.ThrowsAsync<ArgumentException>(() => sdk.UpdateGlobal("..", new Dictionary<string, object?>()));

        Assert.Null(handler.LastRequest);
    }

    [Theory]
    [InlineData(" ", "%20")]
    [InlineData("...", "...")]
    [InlineData("../users", "..%2Fusers")]
    [InlineData("!'()*", "%21%27%28%29%2A")]
    public async Task ValidPathSegment_IsEscaped(string id, string expected)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await sdk.DeleteById("posts", id);

        Assert.Equal($"/api/posts/{expected}", handler.LastRequest!.RequestUri!.AbsolutePath);
    }

    [Theory]
    [InlineData("/api/posts/../users")]
    [InlineData("/api/posts/./1")]
    [InlineData("/api/..")]
    [InlineData("..")]
    [InlineData("/api/%2e%2E/users")]
    [InlineData("/api/.%2e/users")]
    [InlineData("/api\\..\\users")]
    [InlineData("/api/..?depth=1")]
    [InlineData("/api/..#top")]
    [InlineData("/api/.. ")]
    [InlineData("/api/..\t\r\n")]
    public async Task Request_PathWithDotSegment_ThrowsBeforeSending(string path)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await Assert.ThrowsAsync<ArgumentException>(() => sdk.Request(new RequestConfig(HttpMethod.Get, path)));

        Assert.Null(handler.LastRequest);
    }

    [Theory]
    [InlineData("/api/files/..name")]
    [InlineData("/api/files/...")]
    [InlineData("/api/files/v1.2/a.png")]
    [InlineData("/api/files/%252e%252e")]
    [InlineData("/api/files/a%2F..%2Fb")]
    [InlineData("/api/files?next=/../users")]
    [InlineData("/api/files#/../users")]
    [InlineData("/api//files/")]
    public async Task Request_PathWithOtherDots_IsSentAsWritten(string path)
    {
        var (sdk, handler) = SdkFactory.Create(HttpStatusCode.OK, "{}");

        await sdk.Request(new RequestConfig(HttpMethod.Get, path));

        Assert.EndsWith(path, handler.LastRequest!.RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("http://localhost:3000/")]
    [InlineData("http://localhost:3000///")]
    public async Task BaseUrl_TrailingSlashes_AreTrimmed(string baseUrl)
    {
        var handler = new MockHandler(HttpStatusCode.OK, "{}");
        var sdk = new PayloadSDK(baseUrl, httpClient: new HttpClient(handler));

        await sdk.Find("posts");

        Assert.Equal("http://localhost:3000/api/posts", handler.LastRequest!.RequestUri!.AbsoluteUri);
    }

    // ── Redirects ───────────────────────────────────────────────

    [Fact]
    public void DefaultClient_HasNoTimeLimit()
    {
        Assert.Equal(Timeout.InfiniteTimeSpan, DefaultHttpClient.Get().Timeout);
    }

    [Fact]
    public async Task DefaultClient_KeepsTheCredentialOnASameOriginRedirect()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        listener.Start();

        var sdk = new PayloadSDK($"http://{listener.LocalEndpoint}");
        sdk.SetJwtAuth(new JwtAuth("token"));
        var call = sdk.Me("users", cancellationToken: timeout.Token);

        var received = "";

        foreach (var head in new[] { "308 Redirect\r\nLocation: /moved", "200 OK" })
        {
            using var connection = await listener.AcceptTcpClientAsync(timeout.Token);
            var buffer = new byte[8192];
            var count = await connection.GetStream().ReadAsync(buffer, timeout.Token);
            received = Encoding.ASCII.GetString(buffer, 0, count);

            var response = $"HTTP/1.1 {head}\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{{}}";
            await connection.GetStream().WriteAsync(Encoding.ASCII.GetBytes(response), timeout.Token);
        }

        await call;

        Assert.Contains("Authorization: Bearer token", received);
    }

    [Theory]
    [InlineData(301, "POST", "GET")]
    [InlineData(302, "POST", "GET")]
    [InlineData(302, "PATCH", "PATCH")]
    [InlineData(303, "DELETE", "GET")]
    [InlineData(303, "HEAD", "HEAD")]
    [InlineData(307, "POST", "POST")]
    [InlineData(308, "PATCH", "PATCH")]
    public async Task Redirect_FollowsWithTheMethodAndBodyOfItsStatus(int status, string method, string expected)
    {
        var inner = new RedirectingHandler(status, "/moved");
        var request = new HttpRequestMessage(new HttpMethod(method), "https://cms.test/api") { Content = new StringContent("{}") };
        using var cancellation = new CancellationTokenSource();

        await inner.Follow(request, cancellation.Token);

        Assert.Equal(expected, request.Method.Method);
        Assert.Equal(method == expected, request.Content != null);
        Assert.Equal(cancellation.Token, inner.LastToken);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => inner.First!.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("https://cms.test/api", "/moved", true)]
    [InlineData("https://cms.test/api", "https://CMS.TEST:443/moved", true)]
    [InlineData("https://cms.test/api", "https://other.test/moved", false)]
    [InlineData("https://cms.test/api", "https://cms.test:8443/moved", false)]
    [InlineData("http://cms.test:8080/api", "https://cms.test:8080/moved", false)]
    public async Task Redirect_KeepsCredentialsOnlyOnTheSameOrigin(string from, string location, bool kept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, from);
        var names = new[] { "authorization", "proxy-authorization", "cookie", "host" };

        foreach (var name in names)
        {
            request.Headers.TryAddWithoutValidation(name, "cms.test");
        }

        await new RedirectingHandler(308, location).Follow(request);

        Assert.Equal("/moved", request.RequestUri!.AbsolutePath);

        foreach (var name in names)
        {
            Assert.Equal(kept, request.Headers.Contains(name));
        }
    }

    [Theory]
    [InlineData(300, "/moved")]
    [InlineData(304, "/moved")]
    [InlineData(302, null)]
    [InlineData(307, "http://cms.test/moved")]
    [InlineData(307, "ws://cms.test/moved")]
    public async Task Redirect_ThatIsNotFollowed_IsReturnedUnread(int status, string? location)
    {
        var inner = new RedirectingHandler(status, location);

        var response = await inner.Follow(new HttpRequestMessage(HttpMethod.Get, "https://cms.test/api"));

        Assert.Equal(1, inner.Count);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("redirect", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(20, 200)]
    [InlineData(21, 302)]
    public async Task Redirect_IsFollowedUpToTwentyTimes(int redirects, int expectedStatus)
    {
        var inner = new RedirectingHandler(302, "/moved", redirects);

        var response = await inner.Follow(new HttpRequestMessage(HttpMethod.Get, "https://cms.test/api"));

        Assert.Equal(21, inner.Count);
        Assert.Equal(expectedStatus, (int)response.StatusCode);
    }

    private sealed class RedirectingHandler(int status, string? location, int redirects = 1) : HttpMessageHandler
    {
        public int Count { get; private set; }
        public CancellationToken LastToken { get; private set; }
        public HttpResponseMessage? First { get; private set; }

        public Task<HttpResponseMessage> Follow(HttpRequestMessage request, CancellationToken cancellationToken = default)
        {
            var handler = new DefaultHttpClient.RedirectHandler { InnerHandler = this };

            return new HttpMessageInvoker(handler).SendAsync(request, cancellationToken);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            LastToken = cancellationToken;
            var response = new HttpResponseMessage(HttpStatusCode.OK);

            if (Count <= redirects)
            {
                response = new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("redirect") };
                response.Headers.TryAddWithoutValidation("Location", location);
            }

            First ??= response;

            return Task.FromResult(response);
        }
    }
}
