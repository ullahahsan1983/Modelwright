namespace Modelwright.AutoMapper;

/// <summary>Diagnostic codes reported by the AutoMapper emitter.</summary>
public static class AutoMapperDiagnosticCodes
{
    /// <summary>A computed property has no mapping source (use <c>MapFrom</c>, <c>NotMapped</c> or <c>MapManually</c>).</summary>
    public const string NoMappingSource = "MWAM001";

    /// <summary>A property is mapped manually but hooks are disabled, so there is no place for its configuration.</summary>
    public const string ManualMappingWithoutHooks = "MWAM002";
}
