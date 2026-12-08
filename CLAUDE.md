# CLAUDE.md

Modelwright is a standalone, product-agnostic library for modelling DTO / contract types and generating
artifacts from them. Keep it free of any consuming product's names, namespaces, conventions and defaults.

- Build and test: `dotnet test Modelwright.sln`
- Pack locally: `dotnet pack Modelwright.sln -c Release -o artifacts/packages` (see `README.md`, "Packing").
  Raise `VersionPrefix` / `VersionSuffix` in `Directory.Build.props` for every pack a consumer should
  pick up: NuGet caches packages by version.
- Release: push a tag `v<version>`; `.github/workflows/release.yml` publishes to nuget.org (see
  `README.md`, "Releasing"). CI (`ci.yml`) builds and tests on Linux and Windows.

## C# style

New and changed code follows these defaults:

- **Primary constructors.** When a constructor only stores its parameters, declare a primary constructor
  and use the parameters directly instead of copying them to `_field`s
  (`private sealed class Writer(Options options, EmitContext context)`). Keep an explicit field only when
  the value is reassigned or must be validated or transformed first.
- **Collection expressions.** Use `[]` and `[a, b, c]` for arrays, lists and other collection types that
  support them, instead of `new[] { ... }`, `new List<T>()`, `new()` or `Array.Empty<T>()`; no trailing
  comma after the last element. Keep `new()` where a collection expression does not apply
  (e.g. `Dictionary<TKey, TValue>`).
- **No redundant usings.** Add only the `using` directives a file actually needs, and remove those that
  an edit leaves unused.

## Tests

Name test methods `Subject_Scenario_Expected` in PascalCase segments
(e.g. `Emit_WithoutHooks_GeneratesPlainClass`, `Verify_LineEndingDifferences_AreNotChanges`), not as
lower-case sentences joined by underscores.
