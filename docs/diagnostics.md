# Diagnostics

Diagnostics have a stable code, a severity and a location (`[Profile] Model.Property`). Any error
stops generation for its profile and fails the run. Codes are constants on `DiagnosticCodes`
(core), `CSharpDiagnosticCodes` (C# emitter) and `AutoMapperDiagnosticCodes` (AutoMapper emitter).

| Code | Severity | Meaning | Fix |
|---|---|---|---|
| `MW0000` | Error | Profile configuration threw (e.g. `x => x.A.B` passed to `Property`, or a method call passed to `MapFrom`) | Fix the profile code |
| `MW0001` | Error | Two models share a contract name | Rename with `Named(...)` |
| `MW0002` | Error | A property type is not a declared model, primitive, enum or collection | Declare the type as a model, or use `MapType`, `ExternalType` or `AsType` |
| `MW0003` | Error | Two properties of a model share a contract name | Rename with `As(...)` or remove one |
| `MW0004` | Error | `After`/`Before` anchor is not a property of the model | Declare the anchor or fix its name |
| `MW0005` | Error | A name is not an identifier | Rename |
| `MW0006` | Info | `IncludeAll()` is in use | Replace with explicit declarations when migration is complete |
| `MW0010` | Warning | A model has no properties | Declare properties or remove the model |
| `MW0011` | Error | Two emitters produce the same file | Use different output directories or file names |
| `MW0012` | Error | An emitter threw | See the message; usually an emitter option |
| `MWCS001` | Error | C#: property named like its class | Rename the property or the model |
| `MWAM001` | Warning | AutoMapper: computed property has no mapping source | Add `MapFrom(...)`, `NotMapped()` or `MapManually()` |
| `MWAM002` | Warning | AutoMapper: `MapManually()` property but hooks are disabled | Enable `Hooks` or map the property another way |
