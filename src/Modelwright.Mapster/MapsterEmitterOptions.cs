using System;
using System.Collections.Generic;
using Modelwright.Metadata;

namespace Modelwright.Mapster;

/// <summary>Options for <see cref="MapsterRegisterEmitter"/>.</summary>
public sealed class MapsterEmitterOptions
{
    /// <summary>Namespace of the generated class (required).</summary>
    public string Namespace { get; set; } = "";

    /// <summary>Name of the generated <c>IRegister</c> class (required).</summary>
    public string ClassName { get; set; } = "";

    /// <summary>Namespace of the contract model classes the maps target (required).</summary>
    public string DestinationNamespace { get; set; } = "";

    /// <summary>
    /// Generate a <c>partial</c> class with a partial-method hook per map (<c>Configure{Model}</c>) and
    /// <c>ConfigureAdditionalMaps(config)</c>, so hand-written configuration lives in a separate file. Default true.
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

/// <summary>Diagnostic codes reported by the Mapster emitter.</summary>
public static class MapsterDiagnosticCodes
{
    /// <summary>A computed property has no mapping source (use <c>MapFrom</c>, <c>NotMapped</c> or <c>MapManually</c>).</summary>
    public const string NoMappingSource = "MWMS001";

    /// <summary>A property is mapped manually but hooks are disabled, so there is no place for its configuration.</summary>
    public const string ManualMappingWithoutHooks = "MWMS002";
}
