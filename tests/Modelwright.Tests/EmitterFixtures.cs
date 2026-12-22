using Modelwright.Diagnostics;
using Modelwright.Emit;
using Modelwright.Tests.Domain;

namespace Modelwright.Tests;

/// <summary>A profile covering every kind of type, shared by the emitter tests.</summary>
public static class EmitterFixtures
{
    public static void Orders(ProfileBuilder p)
    {
        p.ExternalType<Unmapped>();
        p.Model<Order>(m =>
        {
            m.Doc("An order.");
            m.Property(x => x.Id).Required();
            m.Property(x => x.Number).As("OrderNumber").Doc("Customer | reference.");
            m.Property(x => x.Status);
            m.Properties(x => x.Priority, x => x.Amount, x => x.Labels, x => x.Tasks, x => x.Counters, x => x.TasksByStatus, x => x.Blob);
            m.Property(x => x.Unmapped).Obsolete("Use Details.");
        });
        p.Model<Domain.Task>(m => m.Named("WorkItem").Properties(x => x.Code, x => x.Done));
    }

    public static void Ledger(ProfileBuilder p) => p.Model<Ledger>(m =>
    {
        m.Property(x => x.Id);
        m.Property(x => x.Owner).As("Holder");
        m.Property(x => x.Balance).MapManually();
        m.Property(x => x.Display);
        m.Computed<string>("DetailsValue").MapFrom(x => x.Details.Value);
        m.Computed<string>("Owner").NotMapped();
    });

    public static (IReadOnlyDictionary<string, string> Files, DiagnosticBag Diagnostics) Emit(IEmitter emitter, Action<ProfileBuilder>? configure = null)
    {
        var set = Contracts.BuildClean(new InlineProfile(configure ?? Orders, "Orders"));
        var bag = new DiagnosticBag("Orders");
        var files = emitter.Emit(new EmitContext(set, bag)).ToDictionary(f => f.RelativePath, f => f.Content);
        return (files, bag);
    }
}
