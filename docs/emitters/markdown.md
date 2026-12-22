# Markdown emitter (`Modelwright.Markdown`)

Emits a contract reference for API consumers: one table per model (order, JSON name, type, required,
description and obsolete notes) and one per enum (names and values), with links between them.

```csharp
new MarkdownEmitter(o =>
{
    o.Title = "Orders API v2";
    o.PropertyName = JsonNamingPolicy.CamelCase.ConvertName;
});
```

```markdown
## Order

A customer order.

| # | Property | Type | Required | Description |
|---|---|---|---|---|
| 1 | `id` | uuid |  |  |
| 5 | `shippedAt` | date-time (nullable) |  | When the order left the warehouse. |
| 9 | `lines` | array of [Line](#line) |  |  |
```

## Options

| Option | Default | Notes |
|---|---|---|
| `FileName` | `{Profile}.md` | |
| `Title` | profile name | |
| `Introduction` | none | Text below the title |
| `PropertyName` | unchanged | JSON property names |
| `TypeName` | type name | Text for external and named types |
| `Contents` | `true` | Lists models and enums below the title |

Type names are serializer-neutral: `string`, `int32`, `int64`, `decimal`, `boolean`, `uuid`,
`date-time`, `date`, `time`, `duration`, `uri`, `base64`, `any`, `array of T`, `map of K to V`.
The generated marker is written as an HTML comment on the first line.
