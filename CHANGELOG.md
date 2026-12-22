# Changelog

All notable changes to Modelwright are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.3.0] - 2026-12-21

### Added

- `Modelwright.Tool`: the `dotnet modelwright write|verify` tool. It builds the project with the profiles, loads it
  with its own dependencies, and runs every `IModelwrightSetup` (new in the core package) it finds; exit codes
  0 (succeeded), 1 (errors or out-of-date files) and 2 (the tool could not run). Documentation: `docs/tool.md`.
- The sample has a `SampleSetup` for the tool.
- Documentation: `docs/extensibility.md`, writing model and type conventions, validators, annotations, emitters
  and serializer dialects.

## [1.2.0] - 2026-12-21

### Added — compatibility

- Contract snapshots: `JobBuilder.Snapshot(directory)` keeps `<Profile>.contract.json` (models, property
  order, types, nullability, required and obsolete flags, enum members) next to the generated files.
- Compatibility policies: `ProfileBuilder.Policy(CompatibilityPolicy.Unrestricted | AdditiveOnly | Strict)`
  checks every run against the committed snapshot before anything is written;
  `AcceptBreakingChange(subject, reason)` accepts an intended change. Diagnostics `MW0020`–`MW0025`.
- `ContractSnapshot`, `ContractSnapshotJson` and `CompatibilityChecker` for use outside the runner.
- Documentation: `docs/compatibility.md`; the sample keeps snapshots (V1 `AdditiveOnly`, V2 `Strict`).
- Documentation: `docs/migration-from-attributes.md`, moving a contract from attribute-based generators to
  profiles without changing the wire contract.

### Added — emitters

- `Modelwright.JsonSchema`: JSON Schema (draft 2020-12) emitter, bundled (`$defs`) or one file per model,
  with property naming, integer or string enums, closed models and custom schemas for external types.
- `Modelwright.TypeScript`: TypeScript emitter (interfaces or type aliases; numeric enums, string enums or
  string unions; one file or one file per type with `import type`).
- `Modelwright.Markdown`: Markdown contract reference (one table per model and enum, linked).
- `ContractSet.Enums`: the enums used by a contract set, with members and values.
- The sample emits JSON Schema, TypeScript and Markdown for V2.

### Added — mapping

- `Modelwright.Mapster`: Mapster `IRegister` emitter (`Map`, `Ignore`, partial-method hooks), the counterpart
  of the AutoMapper emitter.
- Reverse maps: `ReverseMaps` on the AutoMapper and Mapster emitters generates contract → source maps with a
  `Configure{Model}Reverse` hook (AutoMapper: validated with `MemberList.Source`). Properties that cannot be
  written back are skipped.
- `Modelwright.Mapping.MappingPlan`: language-neutral forward and reverse mapping analysis for mapping emitters.

## [1.1.0] - 2026-12-08

### Added

- All packages target .NET 10 and .NET 11 in addition to .NET 8 (`lib/net8.0`, `lib/net10.0`,
  `lib/net11.0`). Building from source needs the .NET 11 SDK (`global.json`).

## [1.0.0] - 2026-12-08

First public release.

### Added — core

- `ModelProfile`, `ProfileBuilder`, `ModelBuilder<T>`, `PropertyBuilder<T>`: fluent, expression-based
  configuration with opt-in exposure, aliases, documentation, required/nullable, type overrides,
  obsolete markers, computed properties, `First`/`After`/`Before` placement, `Remove`, `RemoveModel`,
  profile inheritance, and `IncludeAll()` as a migration aid.
- Intermediate representation: `ContractSet`, `ContractModel`, `ContractProperty`, `TypeRef` hierarchy.
- Type resolution: primitives, nullable value types, enums, declared models (with renames),
  `NamedTypeRef` for types known only by name (e.g. hand-written classes),
  collections, dictionaries, `MapType`, `ExternalType`, custom `ITypeConvention`s.
- Model conventions (`IModelConvention`) and validators (`IContractValidator`) with built-in
  checks for duplicate names, invalid identifiers and empty models; diagnostics `MW0000`–`MW0012`.
- `ModelwrightRunner` with write and verify modes, line-ending-insensitive comparison,
  stale generated-file detection/deletion, and a readable `RunResult` report.
- `Modelwright.CSharp`: C# emitter with Newtonsoft.Json and System.Text.Json dialects, file-scoped or
  block namespaces, partial/sealed classes, keyword or CLR type names, collection and binary styles,
  nullable reference type annotations, XML docs, custom attributes, keyword escaping.

### Added — mapping (AutoMapper)

- Mapping metadata in the builder and the IR: `PropertyBuilder.MapFrom(x => x.A.B)` (member path,
  also gives computed properties a source), `NotMapped()`, `MapManually()`;
  `ContractProperty.Mapping` (`MappingKind`) and `ContractProperty.SourcePath`.
- `Modelwright.AutoMapper`: `AutoMapperProfileEmitter` writes a source-to-contract AutoMapper
  `Profile` (renames and paths as `MapFrom`, `NotMapped` as `Ignore`, same-name members left to the
  naming convention) as a partial class with a `Configure{Model}` partial-method hook per map and
  `ConfigureAdditionalMaps()` for hand-written configuration; diagnostics `MWAM001`, `MWAM002`.

### Added — distribution

- Apache-2.0 license, package metadata (project and repository URLs, release notes), Source Link and
  symbol packages.
- GitHub Actions: CI build and test on Linux and Windows; tag-triggered release to nuget.org (Trusted
  Publishing) and GitHub releases.

[Unreleased]: https://github.com/ullahahsan1983/Modelwright/compare/v1.3.0...HEAD
[1.3.0]: https://github.com/ullahahsan1983/Modelwright/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/ullahahsan1983/Modelwright/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/ullahahsan1983/Modelwright/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/ullahahsan1983/Modelwright/releases/tag/v1.0.0
