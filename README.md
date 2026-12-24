# Payload CMS .NET SDK

A lightweight, type-safe C# SDK for interacting with the [Payload CMS](https://payloadcms.com/) REST API. This library handles HTTP communication, authentication, query construction, and response parsing. Requires .NET 8.0 or later. 

## Features

- Typed methods for collections, globals, auth, and versions
- Fluent query builder with where clauses, joins, sorting, and pagination
- File upload support via multipart form data
- API key and JWT authentication

## Installation

```bash
dotnet add package PayloadCMS.DotNet
```

## Usage

```csharp
using PayloadCMS.DotNet.Public;

var sdk = new PayloadSDK(baseUrl: "http://localhost:3000");
```

### ASP.NET Core DI

```csharp
// Program.cs
using PayloadCMS.DotNet.Public.Extensions;

builder.Services.AddPayloadSDK(baseUrl: "https://cms.example.com");

// Or with SDK configuration, set inline:
builder.Services.AddPayloadSDK(baseUrl: "https://cms.example.com", options: options => options.StrictEncoding = false);

// Or with your own HttpClient (e.g. for a proxy or client certificate):
var handler = new SocketsHttpHandler { UseCookies = false, Proxy = new System.Net.WebProxy("http://proxy:8080") };
var httpClient = new HttpClient(handler);

builder.Services.AddPayloadSDK(baseUrl: "https://cms.example.com", httpClient: httpClient);
```

Inject `PayloadSDK` directly into controllers or services — it is registered as a scoped service. Each HTTP request gets its own `PayloadSDK` instance, and all instances share one `HttpClient` that does not store cookies, which means `SetJwtAuth()`, `SetApiKeyAuth()`, and `ClearAuth()` are safe to call per-request without affecting other concurrent users.

### Constructor

```csharp
new PayloadSDK(
    string baseUrl,
    PayloadSDKConfig? config = null,
    System.Net.Http.HttpClient? httpClient = null
)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `baseUrl` | `string` | Payload CMS instance URL. Trailing slashes are stripped automatically. |
| `config` | `PayloadSDKConfig?` | Optional settings that apply to every request an SDK instance makes, omit it to use the defaults. |
| `httpClient` | `HttpClient?` | Optional HTTP client to send requests through. Caller owns the lifetime. Omit it to use a shared client that reuses connections, stores no cookies and has no time limit. |

> **Note:** If you pass your own `HttpClient`, turn cookies off (`UseCookies = false`), otherwise Payload's login cookie authenticates later requests on that client, even after `ClearAuth()`. Create it once and reuse it; a new `HttpClient` per request can exhaust the available sockets.

## Collections

The SDK provides methods for reading, creating, updating, and deleting documents in a collection, including bulk operations.

### Find documents

Retrieves a paginated list of documents.

```csharp
Task<PaginatedDocsDTO> Find(string slug, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Collection slug. |
| `query` | `QueryBuilder?` | Optional query parameters (where, sort, limit, etc.). |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

PaginatedDocsDTO result = await sdk.Find("posts");

// result.Docs        — List<DocumentDTO>
// result.TotalDocs   — 42
// result.TotalPages  — 5
// result.Page        — 1
// result.Limit       — 10
// result.HasNextPage — true
// result.HasPrevPage — false
```

### Find by ID

Retrieves a single document by ID.

```csharp
Task<DocumentDTO> FindById(string slug, string id, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Collection slug. |
| `id` | `string` | Document ID. |
| `query` | `QueryBuilder?` | Optional query parameters. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

DocumentDTO document = await sdk.FindById("posts", "123");

// document.Id        — "123"
// document.Json      — Dictionary<string, object?> with full payload
// document.CreatedAt — DateTime?
// document.UpdatedAt — DateTime?
```

### Count

Returns the total count of documents matching an optional query, as a [`TotalDocsDTO`](#totaldocsdto).

```csharp
Task<TotalDocsDTO> Count(string slug, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Collection slug. |
| `query` | `QueryBuilder?` | Optional query parameters to filter the count. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
TotalDocsDTO result = await sdk.Count("posts");

// result.TotalDocs — 42
```

### Create

Creates a new document. Supports file uploads on upload-enabled collections.

```csharp
Task<DocumentDTO> Create(string slug, Dictionary<string, object?> data, QueryBuilder? query = null, FileUpload? file = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Collection slug. |
| `data` | `Dictionary<string, object?>` | Document data. |
| `query` | `QueryBuilder?` | Optional write-time query parameters — e.g. `Locale()`, `Depth()`, `Limit()` etc. |
| `file` | `FileUpload?` | Optional file to upload (for upload-enabled collections). |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

var data = new Dictionary<string, object?>
{
    ["title"] = "Hello World",
    ["content"] = "My first post.",
};

DocumentDTO document = await sdk.Create("posts", data);

// document.Id   — "abc123"
// document.Json — Dictionary containing id, title, content, etc.
```

#### File Uploads

Represents a file being uploaded to an upload-enabled collection. It is accepted by `Create()`, `UpdateById()`, and the bulk `Update()` through their `file` parameter, and by `Request()` through `RequestConfig.File`.

Supplying a file changes how the request is sent: instead of a JSON body, the SDK sends multipart form data, with the file bytes in a `file` part and the document data in a `_payload` part. Setting `MimeType` applies that content type to the file part. If omitted, `application/octet-stream` is sent. A `MimeType` that is not a valid type, such as `png`, is left off the file part, and Payload works out the type itself.

```csharp
new FileUpload(byte[] Content, string FileName, string? MimeType = null)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `Content` | `byte[]` | The file content. |
| `FileName` | `string` | The filename (including extension). |
| `MimeType` | `string?` | Optional MIME type (e.g. `image/png`). Defaults to `application/octet-stream`. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Upload;

var file = new FileUpload(
    Content: File.ReadAllBytes("photo.png"),
    FileName: "photo.png",
    MimeType: "image/png"
);

var data = new Dictionary<string, object?>
{
    ["alt"] = "My image",
};

DocumentDTO document = await sdk.Create("media", data, file: file);
```

### Update by ID

Updates a single document by ID. Supports file replacement.

```csharp
Task<DocumentDTO> UpdateById(string slug, string id, Dictionary<string, object?> data, QueryBuilder? query = null, FileUpload? file = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Collection slug. |
| `id` | `string` | Document ID. |
| `data` | `Dictionary<string, object?>` | Fields to update. |
| `query` | `QueryBuilder?` | Optional write-time query parameters — e.g. `Draft(true)` to save the edit as a draft version. See [Draft, Trash & Autosave](#draft-trash--autosave). |
| `file` | `FileUpload?` | Optional replacement file. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

var data = new Dictionary<string, object?>
{
    ["title"] = "Updated Title",
};

DocumentDTO document = await sdk.UpdateById("posts", "123", data);
```

### Update

Bulk-updates all documents matching a query. Supports file uploads. If any documents cannot be updated the operation does not throw: `Docs` carries those that were written, `Errors` the rest. When none were written, `Docs` is empty, so check `Errors` rather than relying on an exception.

```csharp
Task<BulkOperationDTO> Update(string slug, Dictionary<string, object?> data, QueryBuilder query, FileUpload? file = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Collection slug. |
| `data` | `Dictionary<string, object?>` | Fields to update on all matching documents. |
| `query` | `QueryBuilder` | Query to select documents to update. |
| `file` | `FileUpload?` | Optional file to upload. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

var query = new QueryBuilder()
    .Where(where => where.Field("id").IsEqualTo("123"));

var data = new Dictionary<string, object?>
{
    ["title"] = "New title",
};

BulkOperationDTO result = await sdk.Update("posts", data, query);

if (result.Errors.Count > 0)
{
    // Some documents were not updated — result.Docs holds the ones that were.
}
```

### Delete by ID

Deletes a single document by ID.

```csharp
Task<DocumentDTO> DeleteById(string slug, string id, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Collection slug. |
| `id` | `string` | Document ID. |
| `query` | `QueryBuilder?` | Optional write-time query parameters — e.g. `Trash(true)` to permanently delete an already soft-deleted document. See [Draft, Trash & Autosave](#draft-trash--autosave). |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

DocumentDTO document = await sdk.DeleteById("posts", "123");
```

### Delete

Bulk-deletes all documents matching a query. As with `Update()`, documents that could not be deleted are reported in `Errors` rather than thrown, even when none were deleted.

```csharp
Task<BulkOperationDTO> Delete(string slug, QueryBuilder query, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Collection slug. |
| `query` | `QueryBuilder` | Query to select documents to delete. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

var query = new QueryBuilder()
    .Where(where => where.Field("_status").IsEqualTo("draft"));

BulkOperationDTO result = await sdk.Delete("posts", query);
```

## Draft, Trash & Autosave

`Draft()`, `Trash()`, and `Autosave()` correspond to optional Payload CMS features. Because these features are configured per collection, the SDK cannot determine whether they are enabled on the collection you're working with.

The three methods are available through PayloadCMS.DotNet.Public.Extensions:

```csharp
using PayloadCMS.DotNet.Public.Extensions;
```

| Method | Parameters | Description |
|--------|-----------|-------------|
| Draft	| bool value	| Selects the draft version on reads and saves changes as a draft on writes.
| Trash	| bool value	| Includes soft-deleted documents in the operation.
| Autosave	| bool value	| Marks a write as an autosave.

> **Note:** These methods depend on the corresponding feature being enabled in Payload CMS. The SDK does not validate the collection configuration, so using a method where the feature is not enabled may have no effect. In particular, Draft(true) on a collection without drafts enabled does not cause an error and may result in a normal write.

### Draft

`Draft()` controls which version of a document is used. It is not a **visibility filter**.

`Draft(false)` (or omitting `Draft()`) uses the latest published version, while `Draft(true)` uses the most recent version, including unpublished changes.

On writes, `Draft(true)` saves the change as a draft without changing the published version. The same option can be used with both reads and writes.

#### Example
```csharp
using PayloadCMS.DotNet.Public.Extensions;
using PayloadCMS.DotNet.Public.Query;

// Save an edit as a draft — the published document is unchanged
var query = new QueryBuilder().Draft(true);

var data = new Dictionary<string, object?>
{
    ["title"] = "Work-in-progress title",
};

await sdk.UpdateById("posts", "123", data, query);
```

```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

// Read the published version
DocumentDTO published = await sdk.FindById("posts", "123");
```

```csharp
using PayloadCMS.DotNet.Public.Extensions;
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

// Read the latest version, including the draft
var query = new QueryBuilder().Draft(true);

DocumentDTO draft = await sdk.FindById("posts", "123", query);
```

```csharp
// Publish the draft
var data = new Dictionary<string, object?>
{
    ["_status"] = "published"
};

await sdk.UpdateById("posts", "123", data);
```

If you need to filter documents by their publication status, use a `where` condition on `_status` rather than `Draft()`.

### Trash

`Trash(true)` includes soft-deleted documents in an operation. It does **not** perform the soft-delete itself. To soft-delete a document, update its `deletedAt` field.

#### Example
```csharp
var data = new Dictionary<string, object?>
{
    ["deletedAt"] = DateTime.UtcNow
};

await sdk.UpdateById("posts", "123", data);
```

Once a document has been soft-deleted, `Trash(true)` is required when retrieving or deleting it.

#### Example
```csharp
using PayloadCMS.DotNet.Public.Extensions;
using PayloadCMS.DotNet.Public.Query;

var query = new QueryBuilder().Trash(true);

await sdk.DeleteById("posts", "123", query);
```

When performing bulk operations (`Update()`, `Delete()`), take care when combining `Trash(true)` with broad `where` conditions: both trashed and non-trashed documents may be included.

### Autosave

`Autosave(true)` marks a write as an autosave. It is only meaningful when Payload's autosave functionality is enabled for the collection.

#### Example
```csharp
using PayloadCMS.DotNet.Public.Extensions;
using PayloadCMS.DotNet.Public.Query;

var query = new QueryBuilder().Autosave(true);

var data = new Dictionary<string, object?>
{
    ["title"] = "Work-in-progress title"
};

await sdk.UpdateById("posts", "123", data, query);
```

## Globals

### Find global

Retrieves a global document.

```csharp
Task<DocumentDTO> FindGlobal(string slug, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

DocumentDTO document = await sdk.FindGlobal("site-settings");

var query = new QueryBuilder().Depth(1).Locale("sv");

DocumentDTO localized = await sdk.FindGlobal("site-settings", query);
```

### Update global

Updates a global document.

```csharp
Task<DocumentDTO> UpdateGlobal(string slug, Dictionary<string, object?> data, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

var data = new Dictionary<string, object?>
{
    ["siteName"] = "My Site",
};

DocumentDTO document = await sdk.UpdateGlobal("site-settings", data);
```

## Authentication

Payload CMS supports several authentication mechanisms, and this library provides the corresponding tools for configuring authentication on outgoing requests. Authentication is set with `SetApiKeyAuth()` or `SetJwtAuth()`, and removed with `ClearAuth()`.

For authentication mechanisms not directly covered by the SDK, use `SetHeaders()` to supply the required headers. To authenticate a single request differently, pass an `Authorization` header to that request (see [Per-request headers](#per-request-headers)).

### API key

Sets an API key credential for all subsequent requests.

```csharp
void SetApiKeyAuth(ApiKeyAuth auth)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `auth` | `ApiKeyAuth` | API key credential, sets the `Authorization` header to `{collectionSlug} API-Key {apiKey}`. |

#### Example
```csharp
using PayloadCMS.DotNet.Public;
using PayloadCMS.DotNet.Public.Config;

var sdk = new PayloadSDK("http://localhost:3000");

// Create an instance of ApiKeyAuth with your API key
var auth = new ApiKeyAuth("users", "your-api-key-here");

// Set the API key on the client
sdk.SetApiKeyAuth(auth);
```

### JWT

Sets a JWT bearer token credential for all subsequent requests.

```csharp
void SetJwtAuth(JwtAuth auth)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `auth` | `JwtAuth` | JWT bearer token credential, sets the `Authorization` header to `Bearer {token}`. |

#### Example
```csharp
using PayloadCMS.DotNet.Public;
using PayloadCMS.DotNet.Public.Config;
using PayloadCMS.DotNet.Public.Models.Auth;

var sdk = new PayloadSDK("http://localhost:3000");

var data = new Dictionary<string, object?>
{
    ["email"] = "user@example.com",
    ["password"] = "secret",
};

// Login to get a token
LoginResultDTO loginResult = await sdk.Login("users", data);

// Create an instance of JwtAuth with the token
var auth = new JwtAuth(loginResult.Token!);

// Set the token on the client
sdk.SetJwtAuth(auth);
```

### Clearing authentication

Clears the current authentication credential. Subsequent requests are sent without authorization headers.

```csharp
void ClearAuth()
```

### Custom headers

Replaces the custom headers included with every request.

```csharp
void SetHeaders(Dictionary<string, string> headers)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `headers` | `Dictionary<string, string>` | Headers to include with every subsequent request. |

An `Authorization` header set here is overridden while a credential is set with `SetJwtAuth()` or `SetApiKeyAuth()`. Header names are matched case-insensitively. Spaces, tabs and line breaks at either end of a value are removed.

### Per-request headers

Every request method takes an optional `headers` argument (for `Request()`, `RequestConfig.Headers`). These headers are sent with that request only: the SDK's custom headers and credential are not changed.

On a header name they share, later sources replace earlier ones, matched case-insensitively:

1. `Accept: application/json` (all methods except `Request()`)
2. Custom headers set with `SetHeaders()`
3. The credential set with `SetJwtAuth()` or `SetApiKeyAuth()`
4. The request's own `headers`

`Content-Type` is always set by the request body and cannot be overridden.

#### Example
```csharp
sdk.SetHeaders(new Dictionary<string, string> { ["X-Tenant"] = "acme" });

// One request for another tenant, as another user; the next request is back to the defaults.
PaginatedDocsDTO result = await sdk.Find("posts", headers: new Dictionary<string, string>
{
    ["X-Tenant"] = "globex",
    ["Authorization"] = $"Bearer {otherUserToken}",
});
```

Because nothing is stored, one `PayloadSDK` instance shared by concurrent work can send different headers or credentials per request.

### Login

Authenticates a user and returns a JWT token.

```csharp
Task<LoginResultDTO> Login(string slug, Dictionary<string, object?> data, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Auth-enabled collection slug. |
| `data` | `Dictionary<string, object?>` | Credentials (e.g. `{ email, password }`). |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Auth;

var data = new Dictionary<string, object?>
{
    ["email"] = "user@example.com",
    ["password"] = "secret",
};

LoginResultDTO result = await sdk.Login("users", data);

// result.Token   — "eyJhbGciOi..."
// result.Exp     — 1700000000
// result.User    — DocumentDTO
// result.Message — "Authentication Passed"
```

### Me

Retrieves the currently authenticated user.

```csharp
Task<MeResultDTO> Me(string slug, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Auth-enabled collection slug. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Auth;

MeResultDTO me = await sdk.Me("users");

// me.User       — DocumentDTO, or null when the request is not authenticated
// me.Token      — "eyJhbGciOi..."
// me.Exp        — 1700000000
// me.Collection — "users"
// me.Strategy   — "local-jwt"
// me.Message    — "Account"
```

### Refresh token

Refreshes the current JWT token.

```csharp
Task<RefreshResultDTO> RefreshToken(string slug, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Auth-enabled collection slug. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Auth;

RefreshResultDTO result = await sdk.RefreshToken("users");

// result.RefreshedToken — "eyJhbGciOi..."
// result.Exp            — 1700003600
// result.User           — DocumentDTO
// result.SetCookie      — true
// result.Strategy       — "local-jwt"
```

### Forgot password

Initiates the forgot-password flow.

```csharp
Task<MessageDTO> ForgotPassword(string slug, Dictionary<string, object?> data, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Auth-enabled collection slug. |
| `data` | `Dictionary<string, object?>` | Credentials (e.g. `{ email }`). |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Auth;

var data = new Dictionary<string, object?>
{
    ["email"] = "user@example.com",
};

MessageDTO result = await sdk.ForgotPassword("users", data);

// result.Message — "Success"
```

### Reset password

Completes a password reset using a reset token.

```csharp
Task<ResetPasswordResultDTO> ResetPassword(string slug, Dictionary<string, object?> data, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Auth-enabled collection slug. |
| `data` | `Dictionary<string, object?>` | Reset data (e.g. `{ token, password }`). |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Auth;

var data = new Dictionary<string, object?>
{
    ["token"] = "reset-token",
    ["password"] = "newPassword123",
};

ResetPasswordResultDTO result = await sdk.ResetPassword("users", data);

// result.User  — DocumentDTO
// result.Token — "eyJhbGciOi..."
```

### Verify email

Verifies a user's email address.

```csharp
Task<MessageDTO> VerifyEmail(string slug, string token, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Auth-enabled collection slug. |
| `token` | `string` | Email verification token. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Auth;

MessageDTO result = await sdk.VerifyEmail("users", "verification-token");

// result.Message — "Account verified successfully."
```

### Logout

Logs out the currently authenticated user.

```csharp
Task<MessageDTO> Logout(string slug, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Auth-enabled collection slug. |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Auth;

MessageDTO result = await sdk.Logout("users");

// result.Message — "Logout successful."
```

### Unlock

Unlocks a user account that has been locked due to failed login attempts.

```csharp
Task<MessageDTO> Unlock(string slug, Dictionary<string, object?> data, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `slug` | `string` | Auth-enabled collection slug. |
| `data` | `Dictionary<string, object?>` | Credentials (e.g. `{ email }`). |
| `headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |
| `cancellationToken` | `CancellationToken` | Optional cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Auth;

var data = new Dictionary<string, object?>
{
    ["email"] = "user@example.com",
};

MessageDTO result = await sdk.Unlock("users", data);

// result.Message — "Success"
```

## Versions

### Find versions

Retrieves a paginated list of versions for a collection.

```csharp
Task<PaginatedDocsDTO> FindVersions(string slug, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

PaginatedDocsDTO result = await sdk.FindVersions("posts");
```

### Find version by ID

Retrieves a single version by ID.

```csharp
Task<DocumentDTO> FindVersionById(string slug, string id, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

#### Example
```csharp
using PayloadCMS.DotNet.Public.Extensions;
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

DocumentDTO document = await sdk.FindVersionById("posts", "version-id");

var query = new QueryBuilder().Trash(true);

DocumentDTO trashed = await sdk.FindVersionById("posts", "version-id", query);
```

### Restore version

Restores a collection document to a specific version.

```csharp
Task<DocumentDTO> RestoreVersion(string slug, string id, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

DocumentDTO document = await sdk.RestoreVersion("posts", "version-id");
```

### Find global versions

Retrieves a paginated list of versions for a global.

```csharp
Task<PaginatedDocsDTO> FindGlobalVersions(string slug, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

PaginatedDocsDTO result = await sdk.FindGlobalVersions("site-settings");
```

### Find global version by ID

Retrieves a single global version by ID.

```csharp
Task<DocumentDTO> FindGlobalVersionById(string slug, string id, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

DocumentDTO document = await sdk.FindGlobalVersionById("site-settings", "version-id");
```

### Restore global version

Restores a global document to a specific version.

```csharp
Task<DocumentDTO> RestoreGlobalVersion(string slug, string id, QueryBuilder? query = null, Dictionary<string, string>? headers = null, CancellationToken cancellationToken = default)
```

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

DocumentDTO document = await sdk.RestoreGlobalVersion("site-settings", "version-id");
```

## Custom Endpoints

The SDK provides dedicated methods for the standard Payload CMS REST API, but custom endpoints can be added. `Request()` provides an escape hatch for calling those endpoints without requiring a dedicated SDK method.

The request is configured through `RequestConfig`, which lets you specify the HTTP method, path, optional request body, query parameters and file. A non-2xx response throws `PayloadSDKError`, like every other method. A successful response is returned unread.

### Request
Sends a request to a custom endpoint and returns the response.

```csharp
Task<HttpResponseMessage> Request(RequestConfig config, CancellationToken cancellationToken = default)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `config` | `RequestConfig` | A record that groups all request options. |
| `cancellationToken` | `CancellationToken` | Cancellation token. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Config;

var requestConfig = new RequestConfig(
  Method: HttpMethod.Post,
  Path: "/api/custom-endpoint",
  Body: new Dictionary<string, object?> { ["key"] = "value" }
);

using HttpResponseMessage response = await sdk.Request(requestConfig);

string body = await response.Content.ReadAsStringAsync();
```

The response body is yours to read: as text, as bytes or a stream, or with the JSON library of your choice.

#### Example: file upload
```csharp
using PayloadCMS.DotNet.Public.Config;
using PayloadCMS.DotNet.Public.Upload;

var file = new FileUpload(
    Content: File.ReadAllBytes("photo.png"),
    FileName: "photo.png",
    MimeType: "image/png"
);

var requestConfig = new RequestConfig(
  Method: HttpMethod.Post,
  Path: "/api/custom-upload",
  Body: new Dictionary<string, object?> { ["alt"] = "A photo" },
  File: file
);

using HttpResponseMessage response = await sdk.Request(requestConfig);
```

### RequestConfig
Describes the request to be sent by `Request()`.

```csharp
new RequestConfig(
    Method: System.Net.Http.HttpMethod method,
    Path: string path,
    Body: Dictionary<string, object?>? body = null,
    Query: QueryBuilder? query = null,
    File: FileUpload? file = null,
    Headers: Dictionary<string, string>? headers = null
)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `Method` | `System.Net.Http.HttpMethod` | HTTP method (e.g. `HttpMethod.Get`, `HttpMethod.Post`). |
| `Path` | `string` | URL path appended to base URL (e.g. `/api/custom-endpoint`). |
| `Body` | `Dictionary<string, object?>?` | Optional JSON request body. |
| `Query` | `QueryBuilder?` | Optional query parameters. |
| `File` | `FileUpload?` | Optional file. When set, the request is sent as multipart, with `Body` as its data. See [File Uploads](#file-uploads). |
| `Headers` | `Dictionary<string, string>?` | Optional headers for this request only. See [Per-request headers](#per-request-headers). |


## Querying

The SDK handles querying through the `QueryBuilder` class. The `QueryBuilder` provides a fluent API for constructing the query parameters used by Payload's REST API. Use it to control pagination and sorting, select or exclude fields, populate relationships, filter documents with where conditions, and configure joins.

A query can combine these options freely, and the same `QueryBuilder` is used across the SDK's read and write operations that accept query parameters. The builder takes care of translating the C# API into Payload's query-string format.

All methods of the `QueryBuilder` return the builder itself, allowing them to be chained together.

```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

var query = new QueryBuilder()
    .Where(where => where.Field("_status").IsEqualTo("published"))
    .Sort("createdAt")
    .Limit(10)
    .Page(2);

PaginatedDocsDTO result = await sdk.Find("posts", query);

// Serializes to: ?limit=10&page=2&sort=createdAt&where%5B_status%5D%5Bequals%5D=published
```

### Limit

Limits the number of documents returned per page.

Use `Limit()` to control the size of each page of results, or together with `Sort()` when you only need a limited set of ordered documents.

```csharp
QueryBuilder Limit(int value)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `value` | `int` | Maximum documents per page. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Query;

// The 5 most recent posts
var query = new QueryBuilder()
    .SortByDescending("createdAt")
    .Limit(5);

// Serializes to: ?limit=5&sort=-createdAt
```

### Page

Selects which page of results to return, based on the current `Limit()`. Pages are 1-based, so `Page(1)` is the first page.

```csharp
QueryBuilder Page(int value)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `value` | `int` | Page number (1-based). |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

// Documents 21–30
var query = new QueryBuilder()
    .Limit(10)
    .Page(3);

PaginatedDocsDTO result = await sdk.Find("posts", query);

// result.Page        — 3
// result.HasNextPage — true / false
// result.TotalPages  — total pages available

// Serializes to: ?limit=10&page=3
```

### Pagination

Toggles pagination for the query. When pagination is disabled, matching documents are returned in a single response rather than split into pages.

An explicit `Limit()` is still respected, allowing you to disable pagination while limiting the number of documents returned. Disabling pagination also avoids the additional count query normally used to calculate pagination totals.

```csharp
QueryBuilder Pagination(bool value)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `value` | `bool` | `false` disables pagination and returns every match. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Query;

// Every published post, in one response
var query = new QueryBuilder()
    .Where(where => where.Field("_status").IsEqualTo("published"))
    .Pagination(false);

// Skip the count query, but still cap the result set
var capped = new QueryBuilder()
    .Pagination(false)
    .Limit(100);

// Serializes to: ?limit=100&pagination=false
```

### Sort

Orders results by a field, ascending. Call it more than once to sort by several fields — the calls
accumulate left to right, so the first is the primary sort.

```csharp
QueryBuilder Sort(string field)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `field` | `string` | Field name to sort by, ascending. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Query;

// Category first, then title within each category
var query = new QueryBuilder()
    .Sort("category")
    .Sort("title");

// Serializes to: ?sort=category%2Ctitle
```

### SortByDescending

Same as `Sort()` but in reverse order. The `-` prefix Payload CMS expects is added for you, and passing a field that already has one is safe.

Mixes freely with `Sort()` for multi-field ordering.

```csharp
QueryBuilder SortByDescending(string field)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `field` | `string` | Field name to sort by, descending. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Query;

// Featured items first, then newest within each group
var query = new QueryBuilder()
    .SortByDescending("featured")
    .SortByDescending("createdAt");

// Serializes to: ?sort=-featured%2C-createdAt
```

### Depth

Controls how deeply relationships are resolved.

At depth `0`, relationship fields contain their document IDs. At depth `1`, related documents are populated; increasing the depth allows relationships within those documents to be populated as well.

Because the shape of a relationship field depends on the requested depth, code consuming the result should account for the corresponding value type.

```csharp
QueryBuilder Depth(int value)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `value` | `int` | Levels of relationships to resolve. `0` returns bare IDs. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

// author comes back as a full user document rather than an id
var query = new QueryBuilder()
    .Depth(1);

DocumentDTO post = await sdk.FindById("posts", "123", query);

// Serializes to: ?depth=1
```

### Select

Use `Select()` to return only the fields that you specify, instead of the complete document. This is the main tool for trimming the size of the response that gets returned by the query.

Field names can use dot notation to reach nested fields. For example, `"group.number"` is expanded into the nested structure Payload CMS expects.

```csharp
QueryBuilder Select(string[] fields)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `fields` | `string[]` | Field names to include. Supports dot notation for nested fields. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Query;

// A lightweight listing — just what the UI renders
var query = new QueryBuilder()
    .Select(new[] { "title", "createdAt" });

// Serializes to: ?select%5Btitle%5D=true&select%5BcreatedAt%5D=true

// Nested fields via dot notation
var nested = new QueryBuilder()
    .Select(new[] { "title", "group.number" });

// Serializes to: ?select%5Btitle%5D=true&select%5Bgroup%5D%5Bnumber%5D=true
```

### Exclude

The inverse of `Select()`, returns all fields *except* those you specify.

Like `Select()`, field names can use dot notation to target nested fields. `Exclude()` can also be combined with `Select()` in the same query.

```csharp
QueryBuilder Exclude(string[] fields)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `fields` | `string[]` | Field names to exclude. Supports dot notation for nested fields. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Query;

// Everything except the heavy content field
var query = new QueryBuilder()
    .Exclude(new[] { "content" });

// Combined with Select
var mixed = new QueryBuilder()
    .Select(new[] { "title", "group.number" })
    .Exclude(new[] { "content" });
```

### Populate

Controls which fields are returned when *related* documents are populated.

For example, you can use `Depth(1)` to populate an author's document and `Populate()` to return only the author's name rather than the complete user document.

The three methods `Depth()`, `Select()` and `Populate()` serve different purposes: `Select()` controls the fields returned by the documents being queried, `Populate()` controls the fields returned by related documents, and `Depth()` controls whether those related documents are populated at all.

`Populate()` requires a depth of at least `1`.

The `collection` parameter is the slug of the target collection, not the name of the relationship field.

If the target collection has a `defaultPopulate` configuration, `Populate()` replaces that configuration rather than merging with it.

```csharp
QueryBuilder Populate(string collection, string[] fields)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `collection` | `string` | Slug of the related collection being populated. |
| `fields` | `string[]` | Field names to return on those related documents. Supports dot notation. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

// Posts with their author resolved, but only the author's name
var query = new QueryBuilder()
    .Depth(1)
    .Populate("users", new[] { "name" });

PaginatedDocsDTO result = await sdk.Find("posts", query);

// Serializes to: ?depth=1&populate%5Busers%5D%5Bname%5D=true
```

### Locale

Requests localized fields in the specified locale.

Use `"all"` to return values for all available locales.

```csharp
QueryBuilder Locale(string value)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `value` | `string` | Locale code (e.g. `"en"`, `"sv"`), or `"all"` for every locale. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Query;

var query = new QueryBuilder()
    .Locale("sv");

// Serializes to: ?locale=sv
```

### FallbackLocale

Controls which locale to use when a field has no value in the requested locale.

Pass a locale code to specify the fallback locale, or `"false"` to disable fallback. Disabling fallback allows missing localized values to remain `null` rather than being supplied from another locale.

```csharp
QueryBuilder FallbackLocale(string value)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `value` | `string` | Locale code to fall back to, or `"false"` to disable fallback entirely. |

#### Example
```csharp
using PayloadCMS.DotNet.Public.Query;

// Swedish only — untranslated fields come back null instead of silently showing English
var query = new QueryBuilder()
    .Locale("sv")
    .FallbackLocale("false");

// Serializes to: ?locale=sv&fallback-locale=false
```

### Where

Filters which documents get returned by the query. The callback receives a builder for describing
the filter: conditions on fields, plus groups where all or at least one must match.

```csharp
QueryBuilder Where(Action<WhereBuilder> callback)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `callback` | `Action<WhereBuilder>` | Receives a builder for describing the filter. |

Calling `Where()` again adds to the same filter.

Inside the callback:

| Method | Parameters | Description |
|--------|-----------|-------------|
| `Field()` | `string field` | Starts a condition on a field; the comparison method called on the result adds it. |
| `And()` | `Action<WhereBuilder> callback` | Adds a group of conditions that must all match. |
| `Or()` | `Action<WhereBuilder> callback` | Adds an alternative; at least one alternative must match. |

#### Field

`Field(name)` names the field; a comparison method called on the result adds the condition and
returns the `WhereBuilder`, so the next `Field()` can follow. Conditions on different fields must
all match. For several comparisons on one field, call `Field()` again with the same name: they are
combined, and if the same comparison is set twice on a field, the last value is used. `Field()` on
its own, with no comparison, adds nothing.

| Parameter | Type | Description |
|-----------|------|-------------|
| `field` | `string` | Field name to filter on. Supports dot notation for nested fields. |

The comparison methods:

| Method | Value | Matches when the field value… |
|--------|-------|-------------------------------|
| `IsEqualTo()` | `object?` | equals the value |
| `IsNotEqualTo()` | `object?` | does not equal the value |
| `IsGreaterThan()` | `object?` | is greater than the value |
| `IsGreaterThanOrEqualTo()` | `object?` | is greater than or equal to the value |
| `IsLessThan()` | `object?` | is less than the value |
| `IsLessThanOrEqualTo()` | `object?` | is less than or equal to the value |
| `IsIn()` | `IReadOnlyList<T>` | is one of the values |
| `IsNotIn()` | `IReadOnlyList<T>` | is none of the values |
| `ContainsAll()` | `IReadOnlyList<T>` | (an array) contains every one of the values |
| `Contains()` | `object?` | contains the given string |
| `IsLike()` | `object?` | contains every word of the given string, in any order, case-insensitive |
| `IsNotLike()` | `object?` | does not match the given pattern |
| `Exists()` | `bool`, default `true` | has a value (`true`) or has none (`false`) |
| `IsWithin()` | `object?` | (a point) lies within the given polygon |
| `Intersects()` | `object?` | (a geometry) intersects the given geometry |
| `IsNear()` | `object?` | (a point) is near the given coordinates |

A value can be a string, number, boolean, date, list or object. It throws if it can't be sent as
JSON, such as `NaN` or an object that references itself, and later changes to it are ignored. The
list methods take any list or array, such as `["a", "b"]` or a `List<int>`; a `string` is not a list
here, so `IsIn("abc")` does not compile.

> **Dates:** `DateTime` and `DateTimeOffset` serialize as UTC ISO 8601 timestamps with millisecond precision (`2026-03-01T12:30:45.000Z`); `DateOnly` as a plain date (`2026-03-01`). A `DateTime` with `Kind.Local` is converted to UTC; with no `Kind`, it is treated as UTC.

```csharp
using PayloadCMS.DotNet.Public.Query;

// Published posts with more than 100 views
var query = new QueryBuilder()
    .Where(where => where
        .Field("_status").IsEqualTo("published")
        .Field("views").IsGreaterThan(100));

// Serializes to: ?where%5B_status%5D%5Bequals%5D=published&where%5Bviews%5D%5Bgreater_than%5D=100
```

```csharp
using PayloadCMS.DotNet.Public.Query;

// A range: two comparisons on one field
var query = new QueryBuilder()
    .Where(where => where
        .Field("views").IsGreaterThan(100)
        .Field("views").IsLessThan(500));

// Serializes to: ?where%5Bviews%5D%5Bgreater_than%5D=100&where%5Bviews%5D%5Bless_than%5D=500
```

**Known limitation**: with the MongoDB adapter, `Exists()` on the `id` field of a collection always returns zero results, regardless of `true` or `false`.

#### And

Adds a group of conditions that must all match. Each call adds one group, and groups can contain
further `And()` and `Or()` groups. It is also the way to apply the same comparison to one field twice:

```csharp
using PayloadCMS.DotNet.Public.Query;

// Published posts whose title contains both "release" and "notes"
var query = new QueryBuilder()
    .Where(where => where
        .Field("_status").IsEqualTo("published")
        .And(group => group.Field("title").IsLike("release"))
        .And(group => group.Field("title").IsLike("notes")));

// Serializes to: ?where%5B_status%5D%5Bequals%5D=published&where%5Band%5D%5B0%5D%5Btitle%5D%5Blike%5D=release&where%5Band%5D%5B1%5D%5Btitle%5D%5Blike%5D=notes
```

#### Or

Adds an alternative; at least one alternative must match. Each call adds one alternative, and every
condition inside the same callback must match for that alternative to match.

```csharp
using PayloadCMS.DotNet.Public.Query;

// Published, and in one of two categories
var query = new QueryBuilder()
    .Where(where => where
        .Field("_status").IsEqualTo("published")
        .Or(alternative => alternative.Field("category").IsEqualTo("news"))
        .Or(alternative => alternative.Field("category").IsEqualTo("blog")));

// Serializes to: ?where%5B_status%5D%5Bequals%5D=published&where%5Bor%5D%5B0%5D%5Bcategory%5D%5Bequals%5D=news&where%5Bor%5D%5B1%5D%5Bcategory%5D%5Bequals%5D=blog
```

```csharp
using PayloadCMS.DotNet.Public.Query;

// Either featured with more than 100 views, or in the "news" category
var query = new QueryBuilder()
    .Where(where => where
        .Or(alternative => alternative
            .Field("featured").IsEqualTo(true)
            .Field("views").IsGreaterThan(100))
        .Or(alternative => alternative.Field("category").IsEqualTo("news")));

// Serializes to: ?where%5Bor%5D%5B0%5D%5Bfeatured%5D%5Bequals%5D=true&where%5Bor%5D%5B0%5D%5Bviews%5D%5Bgreater_than%5D=100&where%5Bor%5D%5B1%5D%5Bcategory%5D%5Bequals%5D=news
```

### Join

Configures the documents returned through a **join field** — the reverse side of a
relationship, such as a post's comments. The join's value is itself a paginated resultset
(`docs`, `hasNextPage`). Without configuration it returns Payload's defaults.

`Join()` lets you page, sort, filter and count that nested set independently of the parent
query, or switch a join field off. Filtering a join narrows the nested documents only — a parent with no matches is still returned with an empty set.

The callback receives a builder whose methods all take an `on` parameter first: the name of the
`join field` on the collection you're querying (`"comments"` on a `posts` document).

```csharp
QueryBuilder Join(Action<JoinBuilder> callback)
```

| Parameter | Type | Description |
|-----------|------|-------------|
| `callback` | `Action<JoinBuilder>` | Receives a builder for configuring join fields. |

Inside the callback:

| Method | Parameters | Description |
|--------|-----------|-------------|
| `Limit()` | `string on, int value` | Maximum joined documents to return. |
| `Page()` | `string on, int value` | Page of joined documents. |
| `Sort()` | `string on, string field` | Sort joined documents ascending. |
| `SortByDescending()` | `string on, string field` | Sort joined documents descending. |
| `Count()` | `string on, bool value = true` | Include a total count of joined documents. |
| `Where()` | `string on, Action<WhereBuilder> callback` | Filter joined documents. The callback works like `Where()` on the query. |
| `Disable()` | `string on` | Omit this join field from the response. |

A call with an empty `on` is ignored, as is a `Sort()` or `SortByDescending()` call with an empty `field`.

#### Example
```csharp
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Query;

// Posts, each with their 5 newest comments mentioning "hello"
var query = new QueryBuilder()
    .Join(join =>
    {
        join
            .Limit("comments", 5)
            .SortByDescending("comments", "createdAt")
            .Where("comments", where => where.Field("content").Contains("hello"));
    });

PaginatedDocsDTO result = await sdk.Find("posts", query);
```

A join field can also be switched off. Disabling names the field and a disabled
field is omitted from the document entirely rather than returned empty:

```csharp
using PayloadCMS.DotNet.Public.Query;

var query = new QueryBuilder()
    .Join(join => join.Disable("comments"));

// Serializes to: ?joins%5Bcomments%5D=false
```

## DTOs

The included DTOs provide a common transport-level representation of Payload CMS REST API responses. They are not intended to be your final domain models. `DocumentDTO` captures the universal fields (`Id`, `CreatedAt`, `UpdatedAt`). Every DTO has a `Json` property, a `Dictionary<string, object?>` holding the whole JSON object it was read from, so a field the typed properties do not cover is still available.

The DTOs can be mapped to richer, strongly typed models in your own application. A convenient way to do this is with a `DocumentDTO` extension method using `System.Text.Json`. Property names are matched case-insensitively by default, while `[JsonPropertyName]` can be used when explicit mappings are needed:

```csharp
using System.Text.Json;
using PayloadCMS.DotNet.Public.Models.Collection;

public static class DocumentDTOExtensions
{
    private static readonly JsonSerializerOptions _options = new() { PropertyNameCaseInsensitive = true };

    public static T As<T>(this DocumentDTO dto) where T : new()
    {
        var json = JsonSerializer.Serialize(dto.Json);
        return JsonSerializer.Deserialize<T>(json, _options) ?? new T();
    }
}
```

Define your domain model — no attributes needed for fields whose names match the CMS field names (case-insensitively), and use `[JsonPropertyName]` only where an explicit mapping is required:

```csharp
using System.Text.Json.Serialization;

public class BlogPost
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Content { get; set; }
    public DateTime? CreatedAt { get; set; }
    [JsonPropertyName("publishedAt")]
    public DateTime? PublishedAt { get; set; }
}
```

Then map from the DTO in a single call:

```csharp
using PayloadCMS.DotNet.Public.Models.Collection;

DocumentDTO dto = await sdk.FindById("posts", "123");
BlogPost post = dto.As<BlogPost>();

// Works the same for paginated results:
PaginatedDocsDTO result = await sdk.Find("posts");
List<BlogPost> posts = result.Docs.Select(doc => doc.As<BlogPost>()).ToList();
```

### DocumentDTO

Returned by single-document operations (`Create()`, `FindById()`, `UpdateById()`, `DeleteById()`, globals, versions).

| Property | Type | Description |
|----------|------|-------------|
| `Id` | `string` | Document ID. |
| `Json` | `Dictionary<string, object?>` | The full raw JSON payload. |
| `CreatedAt` | `DateTime?` | Creation timestamp. |
| `UpdatedAt` | `DateTime?` | Last update timestamp. |

### PaginatedDocsDTO

Returned by paginated read operations (`Find()`, `FindVersions()`, `FindGlobalVersions()`).

| Property | Type | Description |
|----------|------|-------------|
| `Json` | `Dictionary<string, object?>` | The full raw response. |
| `Docs` | `List<DocumentDTO>` | List of documents. |
| `TotalDocs` | `int` | Total matching documents. |
| `TotalPages` | `int` | Total pages. |
| `Page` | `int?` | Current page. |
| `Limit` | `int` | Documents per page. |
| `HasNextPage` | `bool` | Whether a next page exists. |
| `HasPrevPage` | `bool` | Whether a previous page exists. |
| `NextPage` | `int?` | Next page number. |
| `PrevPage` | `int?` | Previous page number. |
| `PagingCounter` | `int` | 1-based position, in the whole result, of the first document on this page. |

### TotalDocsDTO

Returned by `Count()`.

| Property | Type | Description |
|----------|------|-------------|
| `Json` | `Dictionary<string, object?>` | The full raw response. |
| `TotalDocs` | `int` | Total matching documents. |

### BulkOperationDTO

Returned by bulk write operations (`Update()`, `Delete()`). Maps to Payload's `BulkOperationResult` response shape.

| Property | Type | Description |
|----------|------|-------------|
| `Json` | `Dictionary<string, object?>` | The full raw response. |
| `Docs` | `List<DocumentDTO>` | Documents successfully affected by the operation. |
| `Errors` | `List<BulkOperationErrorDTO>` | Per-document errors, if any. Each has `Json` (the raw entry), `Id` and `Message`. |

### Auth DTOs

Each also has `Json`, the full raw response.

| DTO | Returned by | Properties |
|-----|-------------|------------|
| `LoginResultDTO` | `Login()` | `Token`, `Exp`, `User` (DocumentDTO), `Message` |
| `MeResultDTO` | `Me()` | `User`, `Token`, `Exp`, `Collection`, `Strategy`, `Message` |
| `RefreshResultDTO` | `RefreshToken()` | `RefreshedToken`, `Exp`, `User`, `SetCookie`, `Strategy` |
| `ResetPasswordResultDTO` | `ResetPassword()` | `User`, `Token` |
| `MessageDTO` | `ForgotPassword()`, `VerifyEmail()`, `Logout()`, `Unlock()` | `Message` |

### RequestErrorDTO

Found in `PayloadCMS.DotNet.Public.Models.Errors`. Represents one entry in the `errors[]` array from a failed Payload CMS REST API response, or the response's top-level `message` when it has no `errors` array. Payload's error shape is intentionally dynamic — the fields below are modeled when present. The `Json` property gives access to the full raw entry, including the `data` block present on `ValidationError` and `APIError` responses.

| Property | Type | Description |
|----------|------|-------------|
| `Name` | `string?` | The error class name (e.g. `"ValidationError"`, `"QueryError"`). Sourced from `errors[n].name`. |
| `Message` | `string?` | The human-readable error message. Sourced from `errors[n].message`, or the top-level `message`. |
| `Field` | `string?` | The field path associated with the error. Set on Mongoose validation items only. |
| `Json` | `Dictionary<string, object?>` | The full raw JSON for this entry; `{ "message": … }` for an entry made from a top-level `message`. |

See [Error Handling](#error-handling) for usage examples.

## Error Handling

`PayloadSDKError` is thrown when a Payload CMS REST API request fails with a non-2xx status code. The one exception is a bulk `Update()` or `Delete()` whose response reports per-document errors: it returns its result, even when no document was written — see [Update](#update).

Other failures surface as .NET's own exceptions: `OperationCanceledException` when the request is cancelled or the client's timeout elapses, `HttpRequestException` when the server cannot be reached, and `System.Text.Json.JsonException` when a successful response body is not a JSON object. An invalid query value throws as soon as it is passed to `Field()` or `AddCustomParam()` (see [Field](#field)). A slug, id or token that is empty, `.` or `..` throws `ArgumentException`, and no request is sent.

```csharp
public class PayloadSDKError : Exception
{
    public readonly int StatusCode;
    public readonly HttpResponseMessage? Response;
    public readonly string? Body;
    public readonly string? ServerStack;
    public readonly IReadOnlyList<RequestErrorDTO> Result;
}
```

| Property | Type | Description |
|----------|------|-------------|
| `StatusCode` | `int` | HTTP status code. |
| `Response` | `HttpResponseMessage?` | The originating HTTP response. |
| `Message` | `string` | The message of the first entry in `Result`. When `Result` is empty or its first entry has no message: `[PayloadSDKError] Request failed with status: N`. |
| `Body` | `string?` | The raw unparsed response body, if available. |
| `ServerStack` | `string?` | Server-side stack trace. Payload CMS includes this only when its `debug` config option is on. |
| `Result` | `IReadOnlyList<RequestErrorDTO>` | Parsed entries from `errors[]` in the response body. When the body has no `errors` array but a top-level `message` (for example an unknown collection or route), one entry holding that message. Empty when the body has neither, such as a non-JSON body. |

Each entry in `Result` is an [`RequestErrorDTO`](#requesterrordto).

### Basic usage

```csharp
using PayloadCMS.DotNet.Public;
using PayloadCMS.DotNet.Public.Models.Collection;
using PayloadCMS.DotNet.Public.Models.Errors;

try
{
    DocumentDTO document = await sdk.FindById("posts", "nonexistent");
}
catch (PayloadSDKError ex)
{
    Console.WriteLine($"Status: {ex.StatusCode}");

    foreach (RequestErrorDTO entry in ex.Result)
    {
        Console.WriteLine($"{entry.Name ?? "error"}: {entry.Message}");
    }
}
catch (OperationCanceledException)
{
    // Cancelled, or the client's timeout elapsed
}
catch (Exception ex)
{
    // Network failure, or a response body that is not a JSON object
}
```

### Accessing richer error data via Json

Payload's `ValidationError` responses include a `data` block with field-level detail. The library does not model this automatically — define your own types and map from the `Json` escape hatch:

```csharp
public class ValidationFieldError
{
    public string? Message { get; set; }
    public string? Path { get; set; }
}

public class ValidationError
{
    public string? Collection { get; set; }
    public string? Global { get; set; }
    public string? Id { get; set; }
    public string? Message { get; set; }
    public List<ValidationFieldError> FieldErrors { get; set; } = new();

    public static ValidationError? FromJson(Dictionary<string, object?> json)
    {
        if (!json.ContainsKey("name") || json["name"] as string != "ValidationError")
        {
            return null;
        }

        if (!json.ContainsKey("data") || json["data"] is not Dictionary<string, object?> data)
        {
            return null;
        }

        var validationError = new ValidationError
        {
            Collection = data.ContainsKey("collection") ? data["collection"] as string : null,
            Global = data.ContainsKey("global") ? data["global"] as string : null,
            Id = data.ContainsKey("id") ? data["id"]?.ToString() : null,
            Message = json.ContainsKey("message") ? json["message"] as string : null,
        };

        if (data.ContainsKey("errors") && data["errors"] is List<object?> fieldErrors)
        {
            foreach (var item in fieldErrors)
            {
                if (item is not Dictionary<string, object?> fieldJson)
                {
                    continue;
                }

                validationError.FieldErrors.Add(new ValidationFieldError
                {
                    Message = fieldJson.ContainsKey("message") ? fieldJson["message"] as string : null,
                    Path = fieldJson.ContainsKey("path") ? fieldJson["path"] as string : null,
                });
            }
        }

        return validationError;
    }
}
```

Then use it when catching a `PayloadSDKError`:

```csharp
using PayloadCMS.DotNet.Public;
using PayloadCMS.DotNet.Public.Models.Errors;

catch (PayloadSDKError error)
{
    foreach (RequestErrorDTO result in error.Result)
    {
        ValidationError? validationError = ValidationError.FromJson(result.Json);

        if (validationError == null)
        {
            Console.WriteLine($"{result.Name ?? "error"}: {result.Message}");
            continue;
        }

        Console.WriteLine($"Validation failed on '{validationError.Collection ?? validationError.Global}':");

        foreach (ValidationFieldError fieldError in validationError.FieldErrors)
        {
            Console.WriteLine($"  {fieldError.Path}: {fieldError.Message}");
        }
    }
}
```

## Customizing the SDK

Payload CMS can be extended with plugins and custom server-side functionality without requiring changes to this SDK. Because the SDK works against Payload CMS's REST API rather than a fixed schema, most extensions can be used through the existing API.

- **New collections or fields** — use the existing `Find()`, `Create()`, `Update()`, etc. methods. Collection slugs are passed as strings, and `DocumentDTO.Json` exposes fields returned by the API.
- **Custom REST endpoints** — use [`Request()`](#custom-endpoints) for endpoints not covered by the built-in methods.
- **Custom query parameters** — use `AddCustomParam()` for query parameters not represented by `QueryBuilder`.

### AddCustomParam

`AddCustomParam()` registers an arbitrary query-string parameter. This is useful for plugin-specific parameters or custom server configuration.

| Method | Parameters | Description |
|--------|-----------|-------------|
| `AddCustomParam()` | `string key, object? value` | Registers an arbitrary query-string parameter. Accepts a string, number, boolean, date, list or object, like the comparison methods such as `IsEqualTo()`. |

```csharp
using PayloadCMS.DotNet.Public.Extensions;
using PayloadCMS.DotNet.Public.Query;

var query = new QueryBuilder()
    .AddCustomParam("myPluginParam", "value");
```
