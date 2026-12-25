# Payload.CMS — C# Port

A C# class library for the Payload CMS REST API. It began as a port of the TypeScript library
`payload-cms-http-client` and is now the canonical implementation (2026-11-14): port priority is
C#, then Dart, then TS, and the old TS port's shape never decides a design question.

## Documents

| Document | For |
|---|---|
| `porting_docs/` | **The single specification, shared by all ports**: design philosophy (`PROJECT_GUIDELINES.md`), structure and conventions, the wire contract, Payload behaviour, and for each class what every port must do, what was decided, each platform issue with its measured results, and the unit tests, harness cases and probes that check it. Look here before measuring or proposing anything. Its `README.md` has the format |
| `WORKLOG.md` | Roadmap, open items and every closed record with its measurements. Check it before proposing a change: decisions marked "do not re-propose" are recorded there |
| `README.md` | Consumer documentation |
| `.editorconfig` | C# formatting and naming, enforced by the build |

All but `README.md`, `.editorconfig` and this file are internal and git-ignored. A new
test, harness case or finding goes into its class's document in the same change; `node check-porting-docs.mjs`
in the harness folder checks that every test and case is listed.

## TypeScript Source Location
Local: `C:\Users\Eduardo\Desktop\payload-cms-http-client`
Read TS source files directly with Read/Glob/Grep when a backport needs them — no HTTP needed.
The parity reference is not this port but the official `@payloadcms/sdk` 3.97.0 (`qs-esm` 8.0.1,
since 2026-12-25; 3.96.0 from 2026-12-13, 3.93.0 from 2026-11-19, 3.67.0 / 7.0.2 before), vendored in the parity harness at
`C:\Users\Eduardo\Desktop\payload-sdk-parity`. The harness CMS runs Payload 3.97.0 too (Next 15.4.11),
since 2026-12-25 (`WORKLOG.md` items 37, 58 and 78).

## Project Setup
- Target: .NET 10.0 only, the current LTS (since 2026-12-25; .NET 8 and 9 are out of support — do not add an older one back), nullable enabled, implicit usings enabled
- Dependencies: `Microsoft.Extensions.DependencyInjection.Abstractions` (DI extension), `Microsoft.SourceLink.GitHub` (build-time only)
- Solution: `PayloadCMS.DotNet.sln`, main project: `PayloadCMS.DotNet.csproj` (`PackageId: PayloadCMS.DotNet`, `AssemblyName: PayloadCMS.DotNet`), tests: `Tests/Payload.CMS.Tests.csproj`
- Test project: xUnit v3, targets net10.0 only, `OutputType=Exe`

## Code Style
- **`.editorconfig` enforcement** (2026-11-26) — `dotnet build` fails on a missing brace, a
  block-scoped namespace, an expression-bodied member, a private field or property not named
  `_camelCase`, any other member, type or constant not in PascalCase, and a namespace that does not
  match its folder (`Public/Query/` is `PayloadCMS.DotNet.Public.Query`; 2026-12-11); formatting is a warning.
  Switch expressions, ternaries and `or` patterns are only kept out of editor suggestions; the
  rules in `porting_docs/CONVENTIONS.md` rely on review. Files are UTF-8 without a BOM (`.sln` keeps one)
  and LF in git

## Workflow

- **Staleness check after every completed item** (added 2026-11-08). When an item is done (code,
  docs or harness), check every doc for content it made stale before calling it finished:
  `CLAUDE.md`, `WORKLOG.md`, `porting_docs/` and `README.md`. Grep for each fact the item changed (method names and signatures, return types,
  defaults, behaviour, test and harness counts, status lines, roadmap entries) and verify every hit
  against the code or a measurement, not memory. Fix what is wrong; dated records of past work
  (e.g. "181 tests pass" inside an older item) are history and stay as written. Report what was
  checked and what changed.
