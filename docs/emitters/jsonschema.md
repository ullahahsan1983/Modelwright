# JSON Schema emitter (`Modelwright.JsonSchema`)

Emits [JSON Schema draft 2020-12](https://json-schema.org/draft/2020-12/schema) for the models of a profile.

```csharp
new JsonSchemaEmitter(o =>
{
    o.RootModel = "Order";                                       // optional: what the root schema validates
    o.PropertyName = JsonNamingPolicy.CamelCase.ConvertName;     // match the serializer's naming
});
```

## Layouts

| `Layout` | Files | References |
|---|---|---|
| `Bundled` (default) | `{Profile}.schema.json` (`FileName`) with every model and enum under `$defs` | `#/$defs/Customer` |
| `FilePerModel` | `{Model}.schema.json` (`ModelFileName`) | `Customer.schema.json` (relative); enums are inlined |

Every file carries the generated marker as `$comment`, so stale files are detected and deleted like other
generated files. With `BaseUri` set, each file gets `$id` = base URI + file name.

## Options

| Option | Default | Notes |
|---|---|---|
| `Layout`, `FileName`, `ModelFileName` | `Bundled`, `{Profile}.schema.json`, `{Model}.schema.json` | See above |
| `RootModel` | none | Bundled only; unknown name is error `MWJS002` |
| `BaseUri` | none | Writes `$id` |
| `PropertyName` | unchanged | JSON property names, e.g. `JsonNamingPolicy.CamelCase.ConvertName` |
| `EnumStyle` | `Integer` | `String` writes member names (`EnumMemberName` renames them) |
| `ClosedModels` | `false` | `true` writes `"additionalProperties": false` |
| `Documentation` | `true` | `description` from `Doc(...)` |
| `TypeSchema` | none | Schema for external and named types; without it they accept any value (`MWJS001`) |

## Type mapping

| Contract type | Schema |
|---|---|
| `Boolean` | `{"type": "boolean"}` |
| Integer kinds | `{"type": "integer"}` |
| `Single`, `Double`, `Decimal` | `{"type": "number"}` |
| `String`, `TimeSpan` | `{"type": "string"}` |
| `Char` | string with `minLength`/`maxLength` 1 |
| `Guid`, `DateTime`/`DateTimeOffset`, `DateOnly`, `TimeOnly`, `Uri` | string with `format` `uuid`, `date-time`, `date`, `time`, `uri` |
| `Binary` | `{"type": "string", "contentEncoding": "base64"}` |
| `Object` | `{}` (any value) |
| Model | `$ref` |
| Enum | `$ref` to `{"type": "integer" \| "string", "enum": [...]}`; `[Flags]` enums get no `enum` list |
| Collection | `{"type": "array", "items": ...}` |
| Dictionary | `{"type": "object", "additionalProperties": ...}` |

Nullable simple types widen `type` (`["integer", "null"]`); nullable references, enums and models become
`{"anyOf": [..., {"type": "null"}]}`. `Required()` properties are listed in `required`, obsolete ones get
`"deprecated": true`.
