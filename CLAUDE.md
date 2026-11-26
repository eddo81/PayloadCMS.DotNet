# Payload.CMS — C# Port

A C# class library for the Payload CMS REST API. It began as a port of the TypeScript library
`payload-cms-http-client` and is now the canonical implementation (2026-11-14): port priority is
C#, then Dart, then TS, and the old TS port's shape never decides a design question.
Full design spec: `PROJECT_GUIDELINES.md` in this repo (git-ignored, like `LIBRARY.md`,
`PORTING_GUIDE.md` and `TYPESCRIPT_BACKPORT.md`).

## TypeScript Source Location
Local: `C:\Users\Eduardo\Desktop\payload-cms-http-client`
Read TS source files directly with Read/Glob/Grep when a backport needs them — no HTTP needed.
The parity reference is not this port but the official `@payloadcms/sdk` 3.93.0 (`qs-esm` 8.0.1,
since 2026-11-19; 3.67.0 / 7.0.2 before), vendored in the parity harness at
`C:\Users\Eduardo\Desktop\payload-sdk-parity`. The harness CMS runs Payload 3.93.0 too (Next 15.4.11),
since 2026-11-19 (`LIBRARY.md` item 37).

## Project Setup
- Target: .NET 8.0 only (no net6.0 — do not add it back), nullable enabled, implicit usings enabled
- Dependencies: `Microsoft.Extensions.DependencyInjection.Abstractions` (DI extension), `Microsoft.SourceLink.GitHub` (build-time only)
- Solution: `PayloadCMS.DotNet.sln`, main project: `PayloadCMS.DotNet.csproj` (`PackageId: PayloadCMS.DotNet`, `AssemblyName: PayloadCMS.DotNet`), tests: `Tests/Payload.CMS.Tests.csproj`
- Test project: xUnit v3, targets net8.0 only, `OutputType=Exe`

## Core Type Mappings
| TypeScript | C# |
|---|---|
| `Json` / `JsonObject` | public: `Dictionary<string, object?>`; internal: `JsonObject` (`System.Text.Json.Nodes`) |
| `JsonValue` | public: `object?`; internal: `JsonNode?` |
| `JsonArray` | public: `List<object?>`; internal: `JsonArray` |
| `string \| undefined` | `string?` |
| `number` (DTO pagination) | `int` |
| `number` (exp timestamp) | `long` (Unix seconds; an `int` ends in 2038, `LIBRARY.md` item 33) |
| `Date` | `DateTime` |
| `Promise<T>` | `Task<T>` |
| `Record<string, string>` (headers) | `Dictionary<string, string>` |

## Enum Pattern
Enums use `[StringValue("...")]` attribute + `EnumExtensions.ToStringValue()` extension method (via reflection).
`Operator` follows this pattern.
`GetMember` must use `MemberTypes.Field, BindingFlags.Public | BindingFlags.Static` to avoid matching inherited `object` methods when an enum value is named `Equals`.

## Port Divergences
- **HttpMethod**: TypeScript and Dart use a custom `HttpMethod` enum (no native type). C# uses `System.Net.Http.HttpMethod` (platform-native). This is a justified platform divergence — `HttpMethod` is NOT exported from the C# package.
- **`RequestConfig`**: Public `sealed record` in `PayloadCMS.DotNet.Config`, used as the options object for `PayloadSDK.Request()`. Mirrors the official SDK's `request({ method, path, json?, args?, file? })`: `RequestConfig(Method, Path, Body?, Query?, File?)`. The public `Request(RequestConfig)` throws `PayloadError` for a non-2xx and returns a successful `HttpResponseMessage` unread, like the official `request()` since 3.71.0 (`LIBRARY.md` item 39; until preview.34 it returned any response, item 27). The private `Request(url, method?, body?)` serves the typed methods: it throws `PayloadError` for a non-2xx and parses the body — no private wrapper record.
- **DTO `FromJson` visibility**: In TypeScript, `fromJson` is a public static method on each DTO class and re-exported from `index.ts` (as is `toJson` on `DocumentDTO` and `TotalDocsDTO`, which nothing calls; C# removed its two `ToJson` methods on 2026-11-15). In C#, `FromJson` is `internal` — the parsed `JsonObject` tree is an implementation detail that consumers should never interact with directly. TypeScript has no `internal` equivalent as a first-class language feature (`@internal` JSDoc exists but requires tooling), so this divergence is not mirrored in the TS source.
- **`PayloadError` human-readable message**: TypeScript (`Error.message`) and C# (`Exception.Message`) both surface a human-readable status-code message via inheritance. Dart's `Exception` is an interface with no `message` field — the Dart port must instead override `toString()` to return the equivalent string. Consumer-facing behaviour is identical across all three ports; only the wiring differs.
- **`PayloadError.ServerStack`**: C# uses `ServerStack` (not `Stack`) because `Exception` has no native `Stack` property to conflict with. TypeScript uses `serverStack` (not `stack`) because `Error.stack` is already occupied by the JS call stack. Both ports use the same name — this is a coordinated cross-language choice, not a divergence.
- **Default transport**: the official SDK takes `fetch?`, defaulting to `globalThis.fetch`. C# takes `HttpClient? httpClient = null`, defaulting to the internal `DefaultHttpClient`: one static `HttpClient` over `SocketsHttpHandler { UseCookies = false, PooledConnectionLifetime = 2 min, AutomaticDecompression = All, AllowAutoRedirect = false }`, wrapped in the nested `DefaultHttpClient.RedirectHandler`, because .NET's own redirect following drops `Authorization` on the same origin and forwards `Cookie` to other origins (`LIBRARY.md` item 28). Node's `fetch` is already a shared, cookie-free transport; .NET's platform default is not, so the library builds the equivalent itself. The SDK never disposes either client. See `LIBRARY.md` item 26 and `PORTING_GUIDE.md` F13.

## Code Style (enforced across all files)
- **Always braces** on `if`, `foreach`, `for` — no bracketless one-liners, ever
- **Descriptive variable names** — no single-character or abbreviated names (`idValue` not `id`, `longValue` not `l`)
- **No switch expressions** — TypeScript has no equivalent; use if/else chains instead
- **No `or` pattern syntax** — use `||` for multi-type checks to match TS structure
- **Block bodies** — methods, constructors, properties, accessors and local functions use `{ }`
  bodies, never `=>`; lambdas are the exception
- **`.editorconfig` enforcement** (2026-11-26) — `dotnet build` fails on a missing brace, a
  block-scoped namespace, an expression-bodied member, a private field or property not named
  `_camelCase`, and any other member, type or constant not in PascalCase; formatting is a warning.
  Switch expressions, ternaries and `or` patterns are only kept out of editor suggestions; the other
  rules here rely on review. Files are UTF-8 without a BOM (`.sln` keeps one) and LF in git
- **Portability** — C# is canonical, so the TS files are no longer the style authority. Code must be expressible in Dart and TS without reinterpretation: no C#-only construct where a plain one does the job, and any step only one language needs is recorded in `PORTING_GUIDE.md`
- **DTO field access** — use `ContainsKey` + direct indexer (`json["field"]`) to mirror TypeScript's `data['field']` direct access; avoid `TryGetValue` which forces an invented `out var` name. Exception: DateTime fields where `TryParse` requires an `out` parameter — use a field-derived name (`createdAtDate`, `updatedAtDate`)
- **Comment/XML doc scope** (2026-07-30) — source comments and XML docs describe consumer-facing
  behavior only. No implementation rationale, decision history, or cross-port comparisons
  ("mirrors TS...") in the library source — that belongs in `PROJECT_GUIDELINES.md`. Same rule for
  `README.md`: public API + usage examples only, no Payload-core internals tutorial (link to
  official docs or `PROJECT_GUIDELINES.md` instead) and no design-rationale content.
- **Builder input guards** (2026-09-13) — use `string.IsNullOrEmpty(x)` as the guard idiom, never
  `x == ""` and never `IsNullOrWhiteSpace` (whitespace is deliberately passed through — the official
  SDK's truthiness test treats `" "` as a real value, and `?sort=%20` is accepted by Payload). Guards
  **no-op silently**; they never throw. Whether a parameter may be guarded at all is decided by this
  rule:

  > A guard is wrong when it replaces a server error with silence. It is right when the server's
  > behaviour is identical to skipping, or when skipping cannot change *which documents* are returned.

  So `Sort`, `SortByDescending`, `Locale`, `FallbackLocale`, `Select`, `Exclude` and `Populate` skip
  empty/null input (skipping them yields default ordering or a wider field set — conservative), while
  `WhereBuilder.Field` is deliberately **not** guarded: skipping a `where` condition removes a filter
  and returns *more documents*, and Payload already answers an empty field path with a diagnosable
  HTTP 400. Do not "complete" the set by adding a `Field` guard. Full reasoning and live measurements: `LIBRARY.md`
  item 13.

## Key Conventions
- Types under `Internal/` are `internal` (contracts, clauses, utils, upload)
- Types under `Public/` are `public` (builders, client, models, config, enums); a few of their members are `internal` (`FromJson`, the builders' `Build()`, `QueryBuilder._customParams`)
- Private fields and properties: underscore prefix (`_field`, `_prefix`)
- Builders return `this` for fluent chaining
- DTOs are **sealed classes** with `{ get; set; }` properties and defaults — matches TS mutable class + field defaults pattern. `internal static FromJson(JsonObject json)` factory colocated on each class — `internal` because the parsed JSON tree is an implementation detail, not part of the public API. Only the public `Json` properties are converted, via `json.ToDictionary()`.
- Field reads in DTOs delegate to the `JsonNode?` extensions `TryConvertInt()`, `TryConvertLong()`, `TryConvertString()` and `TryConvertBool()` (`json["page"].TryConvertInt()`), each `null` when the value is not of that JSON kind; both number reads truncate fractions, and `TryConvertInt()` wraps whole numbers outside the `int` range. `Exp` uses `TryConvertLong()`
- Method parameters are named/optional parameters, not options objects. The two options records are deliberate: `PayloadSDKConfig` (SDK-wide settings) and `RequestConfig` (the `Request()` escape hatch)
- Inline options pattern (TS) → named parameters (C#): `Find(string slug, QueryBuilder? query = null)`

## Workflow

- **Staleness check after every completed item** (added 2026-11-08). When an item is done (code,
  docs or harness), check every doc for content it made stale before calling it finished:
  `CLAUDE.md`, `LIBRARY.md`, `PROJECT_GUIDELINES.md`, `PORTING_GUIDE.md`, `TYPESCRIPT_BACKPORT.md`
  and `README.md`. Grep for each fact the item changed (method names and signatures, return types,
  defaults, behaviour, test and harness counts, status lines, roadmap entries) and verify every hit
  against the code or a measurement, not memory. Fix what is wrong; dated records of past work
  (e.g. "181 tests pass" inside an older item) are history and stay as written. Report what was
  checked and what changed.

## Implementation Status

### Done
- `IAuthCredential`, `IFileUpload` — contracts (`IClause` removed 2026-11-15: unused as a type since `AndClause`/`OrClause` went)
- `ApiKeyAuth`, `JwtAuth` — auth credentials
- `Operator` — enum with StringValue (HttpMethod enum dropped — uses `System.Net.Http.HttpMethod`)
- `StringValueAttribute`, `EnumExtensions` — enum support
- `WhereClause` (one field's operators), `JoinClause`, `SelectClause` — internal clauses, each with a `Build()` returning `JsonObject` (`AndClause`/`OrClause` removed 2026-10-04)
- `FormDataBuilder` — multipart form data builder
- `QueryStringEncoder` — full recursive implementation complete
- `JsonExtensions` (replaced `JsonParser`, 2026-11-14) — extension methods for JSON serialization (`ToJsonString`, `ToJsonContent`), deserialization (`ParseJson` → `JsonObject?`, `ToClr`, `ToDictionary`), value reads (`TryConvertInt`, `TryConvertLong`, `TryConvertString`, `TryConvertBool`), `ToNode`, plus the shared `JsonSerializerOptions` (date and `BigInteger` converters) used for every value sent, in query and body
- `DocumentDTO`, `PaginatedDocsDTO`, `TotalDocsDTO`, `BulkOperationDTO` — collection DTOs (sealed classes)
- `LoginResultDTO`, `MeResultDTO`, `RefreshResultDTO`, `ResetPasswordResultDTO`, `MessageDTO` — auth DTOs (sealed classes)
- `WhereBuilder` — public fluent builder mirroring Payload's `Where` one-to-one: `Field(field, op, value)` (operators share a field, same operator = last write wins), `And(callback)`/`Or(callback)` (one element per call, chained). Entry points `QueryBuilder.Where(callback)` and `JoinBuilder.Where(on, callback)`; no overloads. In `Public/Query/`, namespace `PayloadCMS.DotNet.Query`. See `PROJECT_GUIDELINES.md` §5.2 and `LIBRARY.md` item 11
- `SelectBuilder` — public fluent field-selection builder (delegates to `SelectClause` list, deep-merges results) in `Public/Query/`, namespace `PayloadCMS.DotNet.Query`
- `JoinBuilder` — public fluent join builder (`Disable(on)` per join field) in `Public/Query/`, namespace `PayloadCMS.DotNet.Query`
- `PopulateBuilder` — public fluent populate-mask builder (composes one `SelectBuilder` per collection slug) in `Public/Query/`, namespace `PayloadCMS.DotNet.Query`
- `QueryBuilder` — public fluent facade over `WhereBuilder`, `SelectBuilder`, `JoinBuilder` and `PopulateBuilder` in `Public/Query/`, namespace `PayloadCMS.DotNet.Query`
- `PayloadError` — exception class (extends Exception, has `StatusCode`, `Response`, `Body`, `ServerStack`, `Result`) in `Public/`, namespace `PayloadCMS.DotNet`
- `RequestErrorDTO` — sealed class in `Public/Models/Errors/`, exposes `Name`, `Message`, `Field`, `Json` (base shape only; `data` block accessible via `Json` for consumer-side mapping)
- `FileUpload` — public `IFileUpload` sealed record implementation
- `RequestConfig` — public `sealed record` in `PayloadCMS.DotNet.Config`; options object for `PayloadSDK.Request()`
- `PayloadSDK` — main client (all public methods + private `Request(url, …)`) in namespace `PayloadCMS.DotNet`
- `UrlBuilder` — internal fluent builder of every request URL: `SetCollection(slug)`, `SetGlobal(slug)` or `SetPath(path)` starts a new `Endpoint`, then `AddSegment`, `SetQueryParameters`, `Build`. In `Internal/Utils/`
- `ServiceCollectionExtensions.AddPayloadSDK()` — ASP.NET Core DI extension in `PayloadCMS.DotNet.Extensions`; registers a scoped `PayloadSDK`, passing an optional `httpClient` through (no `IHttpClientFactory`)
- `DefaultHttpClient` — internal static shared client used when no `httpClient` is passed, with the nested `RedirectHandler`, in `Internal/Utils/`
- `QueryBuilderExtensions` — `AddCustomParam`, `Draft`, `Trash`, `Autosave` in `Public/Extensions/`, namespace `PayloadCMS.DotNet.Extensions` (opt-in import, deliberately not members of `QueryBuilder` itself — see CLAUDE.md's "Extensibility" backlog closure and `PROJECT_GUIDELINES.md` §5.8)
- xUnit v3 test suite — 347 tests across `QueryStringEncoder`, `QueryBuilder`, `SelectBuilder`, `JoinBuilder`, `ApiKeyAuth`, `FileUpload`, `PayloadError`, `PayloadSDK`, plus `QueryInvariantTests` and `ResponseInvariantTests`

### PayloadSDK Notes
- A slug, id or token that is null, empty, `.` or `..` throws `ArgumentException` in `UrlBuilder.Endpoint.AddSegment`, before
  anything is sent (`LIBRARY.md` item 48). Whitespace is valid. The "guards never throw" rule covers builder input, not paths
- Namespace: `PayloadCMS.DotNet`; class named `PayloadSDK`
- No `headers` constructor parameter — use `SetHeaders()` after construction
- Constructor `(string baseUrl, PayloadSDKConfig? config = null, HttpClient? httpClient = null)`; an omitted `httpClient` falls back to `DefaultHttpClient.Get()`. The SDK never disposes a client — not the shared one, not a passed one
- Uses `System.Net.Http.HttpMethod` directly (no custom enum alias needed)
- Private `Request(url, HttpMethod? method, HttpContent? body, ct)` serves the typed methods — no wrapper record; callers pass method/body directly. `HttpContent body` typed explicitly where ternary mixes `MultipartFormDataContent` and `StringContent`. The public `Request(RequestConfig)` builds and sends its own request, throws `PayloadError` for a non-2xx and returns a successful `HttpResponseMessage` unread
- JSON body → `data.ToJsonContent()` → `StringContent`; multipart `_payload` → `data.ToJsonString()` (same options)
- File body → `FormDataBuilder.Build(file, data)` → `MultipartFormDataContent`
- `Content-Type` header is skipped when adding to `HttpRequestMessage.Headers` (handled by `HttpContent` automatically)
- JSON parsing via `text.ParseJson()` (returns `JsonObject?`; a repeated key keeps its last value, `PORTING_GUIDE.md` F15) and `node.ToClr()` / `ToDictionary()` for the public `Json` properties (centralized in `Internal/Utils/JsonExtensions.cs`). Private `Request` returns `Task<JsonObject>`
- `doc`/`result` unwrapping pattern: pre-initialize `JsonObject doc = new();`, then `if (json.ContainsKey("doc") && json["doc"] is JsonObject value) { doc = value; }`
- `IAuthCredential` and `IFileUpload` are `internal` (under `Internal/Contracts/`); the public surface exposes the concrete `ApiKeyAuth`, `JwtAuth` and `FileUpload` types
- `CancellationToken cancellationToken = default` on all public async methods, propagated to `SendAsync` and `ReadAsStringAsync`

## QueryStringEncoder Rules (critical for parity)
- **Which values become what** is specified by the portable rule in `PROJECT_GUIDELINES.md` §5.4
  (adopted 2026-11-14, same in every port, `LIBRARY.md` item 31): a value is converted once, at
  entry, by `System.Text.Json` (shared SDK options) into a `JsonNode`, and the SDK works on that tree
  only; whatever STJ can write can be sent, in query and body alike. Query side implemented in
  preview.30 (item 31 stage 2): `Field()`/`AddCustomParam()` call `ToNode()`, so a `NaN`/infinite
  number throws `ArgumentException` and a value that contains itself throws `JsonException` when it
  is passed; the encoder takes a `JsonObject` and has no type checks of its own. Builders' `Build()`
  is internal and returns `JsonObject`
- Nested objects: bracket notation `where[title][equals]=foo`
- Arrays: indexed notation `where[or][0][title]=foo`
- `select`: bracket-object notation `select[title]=true&select[author]=true` (NOT comma-separated)
- `sort`: comma-separated (NOT indexed) `sort=a,-b`
- `null` values: kept, rendered as an empty value `key=` (`LIBRARY.md` item 14 — dropping them removed filters)
- Empty arrays: written as the key plus `[]`, no value (`where[title][in][]`), at any depth, escaped like every
  other key; empty objects emit nothing (`LIBRARY.md` item 38, preview.34 — matches the reference since 3.86.0)
- `bool`: serialized as `"true"` / `"false"` strings
- `DateTime`: ISO 8601 UTC, millisecond precision, always `Z` (`DateSerializer`, item 20)
- Escaping follows `PayloadSDKConfig.StrictEncoding`, **default `true`**: `[`, `]`, `,` are percent-encoded (`%5B`, `%5D`, `%2C`). With `StrictEncoding = false` they are left literal after `Uri.EscapeDataString()`. (`QueryStringEncoder`'s own constructor defaults to strict too, since 2026-11-17; the SDK always passes the config value.)
- `?` prefix added when there are parameters (`_addQueryPrefix`, defaults `true`); no parameters gives an empty string

## JoinBuilder Notes
- `Build()` is internal and returns `JsonObject?` (null if no clauses)
- `Disable(on)` sets `JoinClause.Disabled`, which builds as `{ on: false }` (`joins[on]=false`); no global form — Payload discards `joins=false` (`LIBRARY.md` item 16)
- Get-or-create pattern keyed by collection name (`On` field)

## Auth Flow
`login()` returns result only — does NOT auto-set auth. Consumer calls `SetAuth()` explicitly.

## Response Unwrapping
- `create`, `updateById`, `deleteById`, `restoreGlobalVersion` → unwrap `doc` key
- `updateGlobal` → unwrap `result` key (NOT `doc`)
- `count` → `TotalDocsDTO.FromJson(json).TotalDocs` returns `int`
- All others → full response into appropriate DTO


## Parity Audit Action Plan (2026-07-06)

> Dated record: the nine numbered items below are all done. `@shopnex/payload-sdk` is the package
> name this audit used at the time; the reference the parity harness measures against is the
> official `@payloadcms/sdk` 3.67.0.

Findings from the audit against `@shopnex/payload-sdk` (the official Payload TS SDK) and this
project's own design docs. Ordered by importance. Items marked **shared** exist identically in the
TS source — fix C# first, then log the backport in `TYPESCRIPT_BACKPORT.md` so the ports reconverge.

### 1. [x] Culture-invariant number encoding — C#-only bug
`QueryStringEncoder.SerializePrimitive` falls through to `value.ToString()`, which is
culture-sensitive. On a `sv-SE` machine `3.14` encodes as `3,14` — and because `,` is deliberately
left unescaped, the query value is corrupted. TS `String(3.14)` is always invariant.
**Fix**: `Convert.ToString(value, CultureInfo.InvariantCulture)` for the primitive fallback.

### 2. [x] Parse response body only after the status check — C#-only divergence
Private `Request` in `PayloadSDK.cs` calls `JsonParser.Parse(text)` *before* checking
`IsSuccessStatusCode`; TS parses only after the `ok` check. A non-2xx response with a non-JSON body
(proxy HTML page, plain-text 502) therefore throws a generic wrapped `JsonException` instead of
`PayloadError` with the status code. **Fix**: move the parse below the status check (also removes a
wasted parse — `PayloadError` parses the body itself).

### 3. [x] Numeric document IDs — shared, backport to TS
`DocumentDTO.FromJson` and `BulkOperationErrorDTO.FromJson` only accept `id` when it is a string.
Payload on Postgres/SQLite returns numeric IDs, so `Id` silently stays `""`. The official SDK
sidesteps this via generics; our DTO design must normalize instead.
**Fix**: also accept `int`/`long`/`double` ids and normalize to string (invariant culture).
TS backport: `typeof data['id'] === 'number'` → `String(data['id'])`.

### 4. [x] `_payload` multipart part should be a plain string — C#-only divergence
`FormDataBuilder` uses `JsonContent.Create(data)`, which stamps the form part with
`Content-Type: application/json`. TS appends a plain string, and PROJECT_GUIDELINES §8.10
prescribes `StringContent(JsonSerializer.Serialize(data))`. Some multipart parsers treat typed
parts differently from plain string fields. **Fix**: use plain `StringContent` per the guidelines.
Verify with an upload test against the live CMS afterwards.

### 5. [x] `Draft()` / `Trash()` query params — shared feature gap vs official SDK
The official SDK's `buildSearchParams` supports `draft` (draft/versions workflow) and `trash`
(Payload v3 soft delete). Neither port exposes them, which undercuts the otherwise-complete
versions API. **Fix**: add `Draft(bool value)` and `Trash(bool value)` to `QueryBuilder`,
serialized as `draft=true` / `trash=true`. TS backport: `draft({ value })` / `trash({ value })`.

**PARKED (2026-07-09) — Draft/Trash capability gating, revisit later, do not re-litigate blind:**
Item 5 is functionally done and at parity with the official SDK (top priority per user decision
2026-07-09: parity with `@shopnex/payload-sdk`'s REST flavor is the primary goal). Open design
discomfort, deliberately shelved: `Draft`/`Trash` sit unconditionally on `QueryBuilder` for every
collection, but they're opt-in Payload features (`versions.drafts`, `trash: true` per collection).
Live-verified 2026-07-09: sending `Draft(true)` against a collection with no drafts configured
silently no-ops on reads (identical response with/without the flag) AND, worse, on **writes** —
`?draft=true` PATCH against a non-versioned collection returns 200 and commits straight to the live
document, no error, no signal. A developer using `Draft(true)` specifically to stage a safe
non-public edit would silently publish it instead. This is a materially worse failure mode than
`Populate`/`Join`/`Locale` no-opping (those are visible in the response shape; this isn't).
Considered and rejected for now: client-side capability gating (mirroring which collections have
drafts/trash enabled) — same risk class as the empty-`where` guard rejection above, one level
worse: it requires mirroring *remote schema* the SDK has no way to query, which will drift the
moment a collection's CMS config changes without the client being updated. The official SDK has
the identical blind spot (flat options bag, zero capability checks) — so this is not a parity gap,
it's a structural limitation of any out-of-process REST client. Options on the table when revisited:
(1) doc-only — spell out the silent-live-write danger explicitly (cheapest, no staleness risk);
(2) a documented consumer-side pattern — check `doc.Json.ContainsKey("_status")` after a
`Draft`-flagged write to confirm versioning was actually active, analogous to CmsProject's own
`PayloadErrorExtensions` pattern; (3) an explicit opt-in capability declaration on the SDK — new
public surface, own staleness risk in the opposite direction, doesn't fit the one-builder-per-param
shape. Leaning (1) + (2), not (3), but undecided — loop back after the current lab testing pass.

**UPDATE (2026-07-29) — `trash: true` enabled on `posts`, real mechanics found, `DeleteById` fixed:**
The "opt-in feature" half of the note above is now partially resolved for `Trash` specifically —
`posts` has `trash: true`. Live-verified against Payload's compiled source: soft-delete ("trashing")
is NOT a `Trash(true)` action at all — it's a plain `update()` setting `data.deletedAt`. `Trash(true)`
only lifts a hidden `deletedAt IS NULL` filter that `find`/`update`/`delete` all apply by default;
it's inclusive (matches trashed + normal), not exclusive-to-trash, and adds no restriction of its
own. This exposed a real, separate gap: `DeleteById` had no `QueryBuilder` parameter at all, so a
trashed document couldn't be permanently deleted by ID — the server 404s on a plain `DELETE`
against an already-trashed doc, since the same hidden filter excludes it from being found. Fixed:
`DeleteById` now takes `QueryBuilder? query = null`, same shape as the §11 write methods. See
`TYPESCRIPT_BACKPORT.md` §12. The Draft/Trash capability-gating question above remains open and
unrelated to this fix — this was a concrete missing-parameter bug, not the parked design question.

**RESOLVED (2026-07-30) — capability gating via opt-in import, option (1)+(2) plus a new mechanism
not on the table when parked:** `Draft`/`Trash` (and newly-added `Autosave`, see the extensibility
work logged under the "Extensibility / plugin support primitives" backlog item) are no longer
members of `QueryBuilder` itself. They now live as extension methods in the new
`Public/Extensions/QueryBuilderExtensions.cs`, namespace `PayloadCMS.DotNet.Extensions`, built on a
new general-purpose `AddCustomParam(string key, object? value)` primitive — requiring an explicit
`using PayloadCMS.DotNet.Extensions;` before any of the four become callable at all. This is a
genuinely different option than the three considered in 2026-07-09 (doc-only, consumer-side
`_status` check, explicit capability declaration): it needs no remote-schema knowledge and has no
staleness risk, because it isn't tracking server config at all — it's a deliberate second step on
the *client*, mirroring the deliberate step already required on the *server*. Explicitly a
discoverability nudge, not enforcement (documented as such in `PROJECT_GUIDELINES.md` §5.7/§5.8 and
`README.md`) — nothing stops a determined caller from reaching the same effect another way. Options
(1) and (2) from the 2026-07-09 note are still both in place alongside this (the doc warnings and
the `_status`-check pattern). See `PROJECT_GUIDELINES.md` §5.8 for the full design writeup,
including the plugin-extensibility investigation that led here (five official Payload plugins'
source checked; none add custom query params, but `Draft`/`Trash`/`Autosave` themselves turned out
to be a concrete case for the exact same mechanism).

**FULL RE-AUDIT (2026-07-29)** — the `DeleteById` gap prompted a complete method-by-method,
parameter-by-parameter re-verification against the literal source of `packages/sdk/src` in
`payloadcms/payload` (fetched raw, not summarized), after the user correctly pointed out the
original audit never did this — it checked method existence and response-unwrapping shape, never
a full parameter diff, which is exactly the class of gap that let `DeleteById` through undetected.
Findings:

- **Five more methods had zero query-parameter support at all** (same bug class as `DeleteById`):
  `FindVersionById`, `RestoreVersion`, `FindGlobal`, `FindGlobalVersionById`,
  `RestoreGlobalVersion`. **Fixed 2026-07-29** — all five now take `QueryBuilder? query = null`,
  same pattern as §11/§12. Five new unit tests. See `TYPESCRIPT_BACKPORT.md` §13 for the exact TS
  change table. `FindGlobal` was the most consequential of the five — one of the most-used
  methods, previously unable to express `depth`, `locale`, or `select` at all.
- **`QueryBuilder` was missing two official params** — `pagination?: boolean` and
  `autosave?: boolean`. **`Pagination(bool value)` added 2026-07-29** (see
  `TYPESCRIPT_BACKPORT.md` §15) — verified at the `buildSearchParams.ts` source level that it's
  wired identically to `draft`/`trash`, not Local-API-only despite the docs' REST example only
  showing `limit`/`page`. `autosave` deliberately **not** added — traced the same source and found
  the official SDK's own `buildSearchParams` never reads it at all, so it's inert in the reference
  implementation itself, not just under-documented. **Live-verified 2026-07-29** via the
  `QueryPagination` lab page against 3 real seeded posts: `Pagination(false)` with no limit
  returned all 3 (matching `Count()`); `Pagination(false).Limit(1)` still capped to 1; `TotalDocs`
  stayed accurate in both cases. Both documented behaviors confirmed working exactly as claimed.
- **`disableErrors` has no equivalent** on `findById`/`findVersionById`/`findGlobalVersionById`.
  **Decided 2026-07-30: not implementing — see "Accepted (no action)" below.**

Everything else (`Find`, `FindById`, `Create`, `Delete`/`DeleteById`, `Update`/`UpdateById`,
`Count`, `UpdateGlobal`, all six auth methods) verified to already cover their full official
parameter set. `Logout`/`Unlock` confirmed to genuinely not exist in the official SDK — pre-existing,
documented C#-only additions, not a gap.

### 6. [x] `Populate()` semantics — DONE in C# 2026-07-09 (redesigned per user-approved design)
`Populate(string collection, string[] fields)` — a select mask keyed by collection slug, emitting
`populate[<collection>][<field>]=true`. Implemented as a dedicated **`PopulateBuilder`** in
`Public/Query/` (builder-family symmetry — user review feedback 2026-07-09: every query-param
family gets its own named builder; do not inline builder logic into the `QueryBuilder` facade).
`PopulateBuilder` composes one `SelectBuilder` per collection slug (get-or-create), reusing its
dot-notation expansion and deep merge. Repeated calls merge additively; empty slug is skipped
(JoinBuilder precedent); no exclusion mode (deferred until a real use case). Old comma-list
overload removed outright — it emitted a dead param. Five unit tests pin the wire shape. Live
narrowing verification in the lab (QueryPopulate page) pending the next package bump.
TS backport: §10 in `TYPESCRIPT_BACKPORT.md`. Original finding kept below for reference:
Live-verified: the comma encoding `populate=a,b` is ignored by Payload (response byte-identical to
no populate); object notation `populate[<collection>][<field>]=true` works. Key semantics (never
matched any Payload version — the comma model is Strapi/Mongoose-shaped): `populate` does NOT choose
which relationships resolve (that is `depth`); it is a select mask applied to already-populated
docs, keyed by target collection slug (polymorphic-safe), overriding the collection's
`defaultPopulate`. Introduced in Payload v3.0 alongside `select`. Redesign:
`Populate(string collection, string[] fields)`. Correctness assertion: with `depth>=1`,
`Populate("users", ["name"])` yields author objects containing only `name`+`id`; with `depth=0` it
has no effect. **Sequenced last by user decision (2026-07-06)** — after §11 draft writes and the
empty-where guard — to build a solid mental model first. Backport §10.

### 7. [x] DateTime parse hardening — C#-only minor
`DocumentDTO.FromJson` uses bare `DateTime.TryParse` (culture-sensitive, converts to local time).
**Fix**: parse with `CultureInfo.InvariantCulture` + `DateTimeStyles.RoundtripKind`.

### 8. [x] Doc/spec drift
- Target framework: net8.0 only is correct — docs previously promised net6.0 and have been
  aligned to net8.0+ instead (user decision 2026-07-06).
- This file's Project Setup section references `Payload.CMS.csproj`; actual file is
  `PayloadCMS.DotNet.csproj`.
- PROJECT_GUIDELINES §6.1 (TS repo) lists `updateGlobal` as PATCH; both implementations and
  Payload's REST API use POST. The code is right; fix the table.
- README `RequestErrorDTO` section links to stale `#errorresultdto` anchor.
- Test count drift: keep the count in Implementation Status current.

### 9. [x] Draft writes — shared feature gap (found in integration pass 2026-07-06; C# done)
`Create`/`UpdateById`/`UpdateGlobal` now accept `QueryBuilder? query = null` (placed after `data`,
mirroring bulk `Update`), so `Draft(true)`/`Locale` work on writes. Three unit tests assert
`draft=true` reaches the URL. Source-breaking for positional `file` callers — use `file:` named
argument. TS backport pending — see `TYPESCRIPT_BACKPORT.md` §11 for the exact change table.

**`Draft()` mental model — user-confirmed live 2026-07-30, via SDK Lab B6:** `Draft()` is a
**version selector, not a resultset filter** — it never adds or removes documents from a `Find`.
Unlike `Trash`, there is no hidden default filter on `_status`; whether draft documents appear in
results at all is controlled purely by access control (`Posts.ts` has `read: () => true`, fully
open) or an explicit `where` on `_status`. What `Draft()` actually toggles, per document: `false`/
omitted returns the **last published version**; `true` returns the **most recent version, published
or not**. Confirmed end-to-end by the user directly in the CMS admin: published a post with content
"I am published", unpublished it, edited the draft to "I am NOT published", then queried that same
post by id — `Draft(false)` returned the old published content, `Draft(true)` returned the new draft
content, `_status` differed between the two reads accordingly. For a document that has never been
published (created straight into `_status: draft`), there's no published version to diverge from, so
`Draft(true)`/`Draft(false)` return identical content for it — confirmed via the 10 leftover test
posts (titled "4"–"12") accumulated in `posts` from earlier sessions, all `_status: draft`, all
returned by a plain `Find` with no `Draft()` call at all (12 total docs, 10 draft + 2 published).
Open, not yet actioned: the method name reads as "include drafts" (filter-shaped), which repeatedly
led to the wrong mental model before this session's B6 lab made the version-selector behavior
visible side-by-side. No rename proposed yet — flagging as a documentation/naming discomfort to
revisit, not a decided change.

### Accepted (no action)
- **SDK consumer-ergonomics audit: no SDK changes** (added and closed 2026-07-30, purely
  exploratory per user request). Read all 8 files in CmsProject's `Payload/` folder. Five are
  genuinely app-specific and cannot generalize: `PayloadCookieEvents`/`ClaimsExtensions` (wire
  `RefreshToken`/`SetJwtAuth` into ASP.NET Core's cookie-auth pipeline — the library deliberately
  takes no framework auth dependency), `UserModel` (app-defined `users`-collection schema — this
  *is* the intended "write your own domain model" pattern from the README's DTOs section),
  `PayloadExceptionFilter` and `AddToModelState` (ASP.NET Core MVC-specific types). Two
  (`LastRequestUrlCapture`/`Handler`) are this session's own SDK Lab diagnostics, not standard-
  consumption boilerplate — the underlying need (inspect outgoing requests) is already covered by
  the SDK's "bring your own `HttpClient`" design via the optional `httpClient` parameter on the constructor and `AddPayloadSDK`.
  Three candidates looked promising on the surface (all zero-dependency, all already
  README-documented patterns) but each failed review on its own merits, not on cost:
  - **`DocumentDTO.As<T>()`** — rejected. Real bug report from the user: a relationship field's
    JSON shape depends on `Depth` at query time (bare id string at `Depth(0)`, full nested object
    at `Depth(1)+`), so one fixed C# type cannot represent both — `JsonSerializer.Deserialize<T>`
    throws when they mismatch. Shipping this as blessed official API would encode that footgun as
    a documented pattern for every consumer instead of something one app hit once. A safer
    "shape-union" version (e.g. a `RelationshipValue<T>` with a custom JSON converter) is a real
    idea but a much bigger lift than an ergonomics win justifies — not pursued.
  - **`ValidationError`/`ValidationFieldError`** — rejected. Shipping a modeled type here would
    reverse the library's own stated, documented design stance (README: "Payload's error shape is
    intentionally dynamic... the library does not model this automatically"). Decided the
    principle matters more than removing one common copy-paste block.
  - **`PayloadError.ToDisplayMessage()`** — rejected. Survived the first two cuts (no dependency
    cost, no design-principle conflict) but the user judged, correctly, that a single formatting
    convenience wrapping a two-line LINQ join doesn't clear the bar for permanent public API
    surface on its own.
  Net conclusion: the current split between the SDK and CmsProject's `Payload/` folder is already
  correct. Do not re-propose folding any of the above into the library without new information
  (e.g. a `Depth`-safe relationship-shape design for `As<T>()`, or a second concrete pain point
  that changes the cost/benefit for one of the others).
- **`disableErrors` (on `findById`/`findVersionById`/`findGlobalVersionById`): not implementing**
  (decision 2026-07-30, after full source-level investigation — do not re-propose without new
  information). Traced to the literal source (`packages/sdk/src/collections/findByID.ts`,
  `index.ts`'s `request()`, `utilities/buildSearchParams.ts`): it's real client-side behavior in
  the official SDK, but not what its own doc comment claims — `request()` throws for *any* non-2xx
  status, and `findByID`'s catch is unconditional (`if (options.disableErrors) return null`, no
  status check), so it swallows 401s, 500s, network failures, cancellation, and non-JSON error bodies
  (not a non-JSON 2xx body: `return response.json()` is not awaited) identically to a
  genuine 404. Copying that verbatim would import a footgun; doing it correctly (404-scoped) means
  diverging from the official semantics anyway, which weakens the case for adding it at all. C#
  also already has an idiomatic equivalent with no new surface needed — catch `PayloadError` and
  check `StatusCode == 404` — and TS's clean API here relies on conditional generic return-type
  narrowing (`ApplyDisableErrors<T, TDisableErrors>`) that C# has no equivalent for; replicating it
  would mean either a separate `TryFindById`-style method or a bolted-on bool that forces a
  nullable return (and a null-check) on every caller. Net: real feature, flawed reference
  implementation, no clean C# translation, existing idiom already covers the use case — not worth
  the added surface. See `TYPESCRIPT_BACKPORT.md` §14 for the full source trace.
  Measured 2026-11-26 (3.93.0): `payload-sdk-parity/investigations/disable-errors.mjs`.
- **`Field("id", Operator.Exists, ...)` always returns zero hits — upstream Payload/Mongo-adapter
  limitation, not a client bug** (found 2026-07-30 via the B6 lab). Verified two ways: (1) the raw
  query string our `QueryStringEncoder` produces (`where[id][exists]=true`) is exactly correct —
  confirmed by sending that identical string with plain curl, bypassing the SDK entirely, and
  getting the same 0-hit result for both `true` and `false`; (2) traced the actual cause in
  `@payloadcms/db-mongodb/dist/queries/sanitizeQueryValue.js`. That file has a dedicated `path ===
  '_id'` block that runs *before* the `operator === 'exists'` handling further down; it treats any
  non-comma string value for `_id` as a candidate `ObjectId` and calls
  `Types.ObjectId.isValid(val)` — `"true"`/`"false"` are never valid ObjectId strings, so it returns
  `{ operator, val: undefined }` early, discarding the clause before the `exists`-specific branch
  (which would otherwise build a correct compound `$exists`/`$ne null` query) is ever reached. This
  happens identically regardless of the boolean value, which is exactly the observed symptom — not
  fixable client-side; `exists` on `id`/`_id` is effectively non-functional on the Mongo adapter for
  any REST/SDK client, official or not.
- Custom `Content-Type` set via `SetHeaders()` is dropped in C# (HttpContent owns the header) —
  edge case with no Payload-relevant consequence; the reference sends it only on a request without a
  JSON body (it overwrites it for JSON). Documented divergence.
- `TryConvertInt` truncates `long`/`double` — mirrors loose JS number semantics. Pagination and counts stay `int`; `Exp` became `long` (2026-11-15, `LIBRARY.md` item 33) because a Unix timestamp does not fit after 2038-01-19.
- **Empty-`where` bulk `Update`/`Delete`: no client-side guard** (decision 2026-07-07, after full
  design discussion — do not re-propose). The server 400 ("Missing 'where' query…") is
  authoritative and its message is fully surfaced via `PayloadError.Result`; consumers should
  render that (see CmsProject `PayloadErrorExtensions.ToDisplayMessage()`). A hard-coded guard
  would over-validate if Payload ever relaxes the rule — "Payload behavior always wins" (§2.1).
  This matches the official SDK exactly: its enforcement is TS-types only, zero runtime checks.
  A C# type-level equivalent (bulk-query subtype / type-state builder) was evaluated and rejected
  as class explosion contradicting §2.2 minimalism.

### Backlog
- **Full documentation reconciliation pass, per port** (added 2026-07-09). **C# side DONE
  2026-07-30** — `README.md`, `PROJECT_GUIDELINES.md`, `LIBRARY.md` all reconciled against actual
  source (file tree, DTO reference, implementation status table, test count) plus new content
  distilled from this session's findings (`Draft()` mental model, `id`+`Exists` limitation,
  capability-gating warning, new PROJECT_GUIDELINES §5.7). TS repo's copy and `README.md`
  deliberately deferred — bundled with the eventual TS backport rather than done separately, per
  user decision 2026-07-30 (TS work is on hold until the C# design settles).
- **README scope tightening** (added 2026-07-30, user directive — nearing-completion pass).
  **DONE 2026-07-30.** Rule: `README.md` documents the public API and usage only — no Payload-core
  internals tutorial (link to official docs or `PROJECT_GUIDELINES.md` instead) and no library
  design-rationale ("designer notes"). Five README sections trimmed down to usage-only + a pointer
  to the corresponding `PROJECT_GUIDELINES.md` section (`Draft()`, trashed-document deletion, the
  capability-gating warning, `Populate`, the `id`+`Exists` limitation — the last needed a new home
  added to `PROJECT_GUIDELINES.md` §5.2 first, since it previously existed only in README/
  `CLAUDE.md`). Source comment audit found the scope much smaller than expected — grepped every
  plain `//` comment and every TS/backport/mirrors/parity mention across `Internal/`/`Public/`;
  only two real offenders (`FormDataBuilder.cs`'s "mirrors TS" aside,
  `RequestConfig.cs`'s cross-port XML doc `<para>`), both fixed. Legitimate bug-regression-
  prevention comments (e.g. `QueryStringEncoder.cs`'s invariant-culture/lowercase-bool notes) were
  kept — they explain a subtle runtime requirement, not a design decision with alternatives
  considered. Rule codified going forward in `PROJECT_GUIDELINES.md` §4.1 and this file's Code
  Style section.
- **Extensibility / plugin support primitives** (added 2026-07-30). **DONE 2026-07-30.** Payload
  core has official opt-in plugins (SEO, multi-tenant, ecommerce, search, redirects, etc.) and
  supports fully custom ones. Investigated five official plugins' literal source — every one
  extends the API three ways (new collections, new fields, custom REST endpoints), all three
  already fully served by the SDK's existing `slug`-based methods and `Request()`; none add custom
  query params, so a speculative param-registry mechanism for third parties was rejected. But the
  same mechanism turned out to have a concrete, non-speculative use for the SDK's own
  `Draft`/`Trash` (plus newly-added `Autosave`) — see the capability-gating resolution above and
  `PROJECT_GUIDELINES.md` §5.8 for the full design and investigation writeup. Shipped:
  `QueryBuilder.AddCustomParam(string key, object? value)` plus `Draft`/`Trash`/`Autosave`, all as
  extension methods in the new `Public/Extensions/QueryBuilderExtensions.cs`
  (`PayloadCMS.DotNet.Extensions`), gated behind `QueryBuilder._customParams` being `internal`
  rather than a public instance member — one consistent opt-in-import gate for the whole
  custom-param surface, not a public back door next to a locked door. `PayloadSDK`-side facade
  question resolved as "not needed": `Request()` already covers arbitrary custom endpoints, and no
  plugin's endpoint contract was generic enough to warrant a dedicated primitive beyond it.

### Integration-lab checklist (CmsProject)
Exercises every risky finding: populate on a real relationship field · file upload · document fetch
on the configured DB adapter (numeric IDs) · `where` with a decimal value · request to a non-API
route (error path).