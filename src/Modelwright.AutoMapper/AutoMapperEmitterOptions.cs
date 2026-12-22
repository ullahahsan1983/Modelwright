using System;
using System.Collections.Generic;
using Modelwright.Metadata;

namespace Modelwright.AutoMapper;

/// <summary>Options for <see cref="AutoMapperProfileEmitter"/>.</summary>
public sealed class AutoMapperEmitterOptions
{
    /// <summary>Namespace of the generated profile class (required).</summary>
    public string Namespace { get; set; } = "";

    /// <summary>Name of the generated profile class (required).</summary>
    public string ClassName { get; set; } = "";

    /// <summary>Namespace of the contract model classes the maps target (required).</summary>
    public string DestinationNamespace { get; set; } = "";

    /// <summary>
    /// Generate a <c>partial</c> class with a partial-method hook per map (<c>Configure{Model}</c>) and
    /// <c>ConfigureAdditionalMaps()</c>, so hand-written configuration lives in a separate file. Default true.
    /// </summary>
    public bool Hooks { get; set; } = true;

    /// <summary>Use a file-scoped namespace (<c>namespace X;</c>). Default true.</summary>
    public bool FileScopedNamespace { get; set; } = true;

    /// <summary>Indentation unit. Default four spaces.</summary>
    public string Indent { get; set; } = "    ";

    /// <summary>Line terminator. Default <c>\n</c> (verification ignores line-ending differences).</summary>
    public string NewLine { get; set; } = "\n";

    /// <summary>
    /// Header lines (without comment markers). Null uses the default <c>&lt;auto-generated&gt;</c> header.
    /// The header must contain the generated marker for stale-file detection; use <c>{marker}</c> as a placeholder.
    /// </summary>
    public IList<string>? Header { get; set; }

    /// <summary>Output file name. Default <c>{ClassName}.g.cs</c>.</summary>
    public string? FileName { get; set; }

    /// <summary>Models to generate maps for. Default all.</summary>
    public Func<ContractModel, bool> Include { get; set; } = _ => true;

    /// <summary>
    /// Models that also get a reverse (contract → source) map, with a <c>Configure{Model}Reverse</c> hook. Default none.
    /// Properties that cannot be written back (computed, mapped from a path, ignored, read-only source member) are
    /// skipped; <c>MapManually()</c> properties are left to the hook.
    /// </summary>
    public Func<ContractModel, bool> ReverseMaps { get; set; } = _ => false;
}
