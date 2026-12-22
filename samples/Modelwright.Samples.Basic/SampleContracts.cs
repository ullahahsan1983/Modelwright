using Modelwright.CSharp;
using Modelwright.Samples.Basic.Profiles;

namespace Modelwright.Samples.Basic;

/// <summary>Wires profiles to emitters. Shared by Program (write/verify) and the verification test.</summary>
public static class SampleContracts
{
    public static ModelwrightRunner CreateRunner(string sampleDirectory) =>
        new ModelwrightRunner(sampleDirectory)
            .Add(new OrdersV1(), job => job.Emit(CSharp("Sample.Api.V1"), "Generated/V1").Snapshot("Contracts"))
            .Add(new OrdersV2(), job => job.Emit(CSharp("Sample.Api.V2"), "Generated/V2").Snapshot("Contracts"));

    private static CSharpEmitter CSharp(string ns) => new(o =>
    {
        o.Namespace = ns;
        o.Dialect = SerializerDialects.SystemTextJson;
        o.Sealed = true;
    });
}
