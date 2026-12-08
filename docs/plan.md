# Modelwright — Design & Documentation Plan

> Status: **1.0.0 released**: core (M1), C# emitter, AutoMapper emitter (part of M4) and distribution
> (M5). Compatibility (M2), further emitters (M3) and the rest of M4 are planned.
>
> Modelwright is a standalone, product-agnostic library for modelling DTO / public contract types with a
> fluent metadata builder and generating artifacts (C# classes, JSON schema, mapping configuration,
> TypeScript, docs) from a single source of truth.
>
> It lives in its own repository and is distributed as NuGet packages.

---

## 1. Problem statement

Contract types (public API models, webhook payloads, message schemas, frontend models) are commonly
derived from domain models. Typical home-grown approaches have recurring problems:

| Problem | Typical cause |
|---|---|
| Domain models polluted with serialization/exposure attributes | Exposure metadata lives on the source type |
| Unreliable property order | Relying on reflection order (`Type.GetProperties()` order is not guaranteed) |
| Accidental exposure | Opt-out models: every new domain property becomes public by default |
| Renames drift from mappings | Alias metadata and mapping configuration are maintained separately |
| No breaking-change protection | Generated output is not compared against a published contract |
| Many one-off generators | No shared pipeline, each output format re-implements type handling |

## 2. Goals and non-goals

**Goals**

- Fluent, compile-time-safe (expression-based) configuration, kept **outside** source types.
- **Opt-in** exposure; deterministic, explicit property order.
- One intermediate representation (IR) feeding pluggable emitters.
- Contract snapshots with compatibility policies (strict, additive-only, …) enforced in CI.
- Generated artifacts are committed, reviewable and diffable (no hidden build-time generation).
- Zero heavy dependencies in the core package; integrations live in satellite packages.

**Non-goals (v1 of the library)**

- Runtime serialization or mapping engine (it generates configuration for existing mappers).
- Roslyn source-generator mode (may be revisited; committed output is the primary model).
- OpenAPI-first (spec → code) generation; Modelwright is code-first.

## 3. Architecture

```
 Profiles (fluent)                     user code: ModelProfile subclasses
       │
       ▼
 ProfileDefinition (mutable)   ◄── model conventions (IModelConvention: naming rules, ...)
       │
       ▼  ContractResolver: ordering/placement, type conventions (ITypeConvention) + built-in type rules
 IR  (ContractSet ─ ContractModel ─ ContractProperty ─ TypeRef)
       │
 Validators ──► diagnostics (duplicates, identifiers, unresolved types; M2: compatibility vs snapshot)
       ▼
 Emitters ───► C# DTO │ JSON schema │ mapping config │ TypeScript │ Markdown │ contract snapshot
       ▼
 Runner ─────► write mode (update files, delete stale) │ verify mode (fail on any difference)
```

### 3.1 Core concepts

| Concept | Responsibility |
|---|---|
| `ModelProfile` | Groups models for one contract surface + version (e.g. "Public API v2"). Supports inheritance (`V3 : V2`). |
| `ModelBuilder<TSource>` | Fluent configuration of one contract model sourced from `TSource`. |
| `PropertyBuilder<TSource>` | Name alias, placement hints, required/nullable, docs, obsolete, type override, annotations. |
| IR (`ContractSet`, `ContractModel`, `ContractProperty`, `TypeRef`) | Immutable description of the contract. Everything downstream consumes only the IR. |
| `ITypeConvention` / `ITypeResolver` | Resolve CLR types to contract types; declared models resolve by contract name (a `Customer` model named `Buyer` is written as `Buyer` wherever it is used). |
| `IModelConvention` | Ordered rules that modify model definitions before resolution. |
| `IContractValidator` | Produces diagnostics (error/warning) with stable codes, e.g. `MW0001`. |
| `IEmitter` | Turns the IR into files (`EmittedFile { Path, Content }`). Emitters never touch the file system. |
| `ModelwrightRunner` | Orchestrates build → conventions → validate → emit → write/verify. Host-agnostic. |

### 3.2 Fluent API (as implemented in M1)

```csharp
public sealed class OrdersV2 : ModelProfile
{
    protected override void Configure(ProfileBuilder profile)
    {
        profile.MapType<byte[], string>();
        // M2: profile.Policy(CompatibilityPolicy.Strict);

        profile.Model<Domain.Order>(m =>
        {
            m.Property(x => x.Id);
            m.Property(x => x.OrderNumber).Required().Doc("Customer order number");
            m.Property(x => x.Lines).As("Items");
            m.Property(x => x.CreatedAt).After(x => x.Id);
            m.Computed<string>("Status").Doc("Derived status");    // no source member
        });

        profile.Model<Domain.Customer>(m => m.Named("Buyer") /* ... */);
    }
}
```

Emitter settings such as the C# namespace belong to the emitter, not the profile: a profile
describes the contract only.

- **Order** = declaration order in the profile. `First()`, `After(x => x.Foo)`, `Before(...)` for
  derived profiles. Emitters render explicit order metadata (serializer dialect specific, see 3.4).
- **Exposure** is opt-in. `IncludeAll()` (with `Remove(...)` and profile-level
  `ExcludeFromIncludeAll`) exists for migrations only and raises an informational diagnostic.

### 3.3 Compatibility policies and snapshots

Each profile writes a contract snapshot (`*.contract.json`, the serialized IR). Verify mode compares
the new IR with the committed snapshot and applies the profile's policy:

| Policy | Allowed | Rejected |
|---|---|---|
| `Strict` | No change unless acknowledged with `.Breaking("reason")` / snapshot update in same change | Any unacknowledged difference |
| `AdditiveOnly` | New properties appended **after** existing ones, new models | Rename, removal, retype, reorder, nullability tightening |
| `Unrestricted` | Anything (internal contracts) | — |

### 3.4 Serializer dialects

Order/name/required metadata is rendered through a dialect so the core has no serializer dependency:
`SerializerDialects.Newtonsoft` (`[JsonProperty(Order = n)]`) and `SerializerDialects.SystemTextJson`
(`[JsonPropertyOrder(n)]`, `[JsonRequired]`). Custom dialects implement `ISerializerDialect`.

### 3.5 Extensibility points

Conventions, type mappings and validators are registered on the `ProfileBuilder` (so they are
inherited by derived profiles); emitters are registered per profile on the runner; dialects are emitter
options. Builders expose their definitions and accept annotations, so extension methods can add
features (e.g. `.CSharpAttribute(...)`). Emitters are pure functions of the IR, which makes them unit-testable with
snapshot tests.

## 4. Package layout

| Package | Contents | Dependencies |
|---|---|---|
| `Modelwright` | Builder, IR, conventions, validators, runner, snapshot/compat | none (BCL only) |
| `Modelwright.CSharp` | C# DTO emitter, Newtonsoft & STJ dialects | `Modelwright` |
| `Modelwright.JsonSchema` | JSON schema emitter from IR | `Modelwright` |
| `Modelwright.TypeScript` | TypeScript interface/enum emitter | `Modelwright` |
| `Modelwright.AutoMapper` ✅ / `Modelwright.Mapster` | Mapping configuration emitters (source text only; no mapper dependency) | `Modelwright` |
| `Modelwright.Testing` (maybe) | Test helpers beyond `RunResult.ThrowIfFailed()` | `Modelwright` |
| `Modelwright.Tool` (later) | `dotnet modelwright write|verify` global/local tool | all of the above |

Target framework: `net8.0`. A `netstandard2.0` build of the core package is under consideration.

### 4.1 Repository layout

```
Modelwright/
  Directory.Build.props      # versioning, packaging, analyzers
  README.md  CHANGELOG.md
  docs/
  src/Modelwright/ ...     # one folder per package
  tests/Modelwright.Tests/
  samples/
```

Rules:

- No references to, or names, namespaces, conventions or defaults of, any consuming product
  (the `IsolationTests` architecture test guards the package boundaries).

## 5. Roadmap

| Milestone | Scope |
|---|---|
| M1 — Core ✅ | Builder, IR, type resolution, conventions, validators, diagnostics catalogue, runner (write/verify, stale files), C# emitter (both dialects), sample, unit + snapshot tests |
| M2 — Compatibility | Contract snapshots, `Strict` / `AdditiveOnly` policies, migration guide |
| M3 — Emitters | JSON schema, TypeScript, Markdown reference |
| M4 — Mapping | AutoMapper emitter ✅ (generated partial profile + partial-method hooks; mapping metadata `MapFrom` / `NotMapped` / `MapManually` in the IR); Mapster emitter; reverse maps |
| M5 — Distribution ✅ | NuGet packages with Source Link and symbols, tag-triggered releases to nuget.org (Trusted Publishing); `Modelwright.Tool` later |
| 1.0 ✅ | First stable release: M1, the AutoMapper emitter of M4 and M5 |
| Later | `PublicApiAnalyzers` baseline, API reference and docs site |

## 6. Documentation plan

### 6.1 Documentation set

| Document | Audience | Content | Milestone |
|---|---|---|---|
| `README.md` | Everyone | Pitch, install, 30-second example, links | M1 |
| `docs/getting-started.md` | New users | First profile, run write/verify, wire into CI | M1 |
| `docs/concepts.md` | Users | Profiles, IR, conventions, validators, emitters, runner | M1 |
| `docs/ordering-and-naming.md` | Users | Order rules, insert hints, aliases, type renames | M1 |
| `docs/compatibility.md` | Users / API owners | Snapshots, policies, acknowledging breaking changes | M2 |
| `docs/diagnostics.md` | Users | Catalogue of `MWxxxx` codes, causes and fixes | M1 |
| `docs/emitters/*.md` | Users | One page per emitter: options, output samples | M1–M4 |
| `docs/extensibility.md` | Advanced users | Writing conventions, validators, emitters, dialects | M3 |
| `docs/migration-from-attributes.md` | Adopters | Bootstrapping profiles from attribute-based generators | M2 |
| `docs/ci-integration.md` | DevOps | Verify mode in pipelines, exit codes, test helper | M1 |
| API reference | Users | Generated from XML doc comments (DocFX) | M5 |
| `CHANGELOG.md` | Everyone | Keep a Changelog format, SemVer | M1 onward |
| `CONTRIBUTING.md`, ADRs (`docs/adr/`) | Contributors | Build, test, release process; design decisions | M5 |
| `samples/` | Users | Runnable minimal + multi-version samples | M1, M3 |

### 6.2 Documentation practices

- XML doc comments are mandatory on all public types/members (`GenerateDocumentationFile` +
  warnings as errors for missing docs in packable projects).
- Code samples in `docs/` mirror the compiled `samples/` projects, whose generated output is verified
  by a test. (Later: extract snippets from samples automatically.)
- Each user-visible change updates `CHANGELOG.md` in the same change.
- Design decisions recorded as short ADRs, starting with: ADR-001 committed output vs source
  generator, ADR-002 opt-in exposure, ADR-003 IR as the only emitter input.

## 7. Open questions

- `netstandard2.0` support for the core package.
