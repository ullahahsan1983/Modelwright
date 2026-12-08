using Modelwright.Diagnostics;
using Modelwright.Metadata;

namespace Modelwright.Tests;

/// <summary>Profile configured inline by a delegate.</summary>
public sealed class InlineProfile(Action<ProfileBuilder> configure, string name = "Test") : ModelProfile
{
    public override string Name => name;

    protected override void Configure(ProfileBuilder profile) => configure(profile);
}

public static class Contracts
{
    public static (ContractSet? Set, DiagnosticBag Diagnostics) Build(Action<ProfileBuilder> configure) =>
        Build(new InlineProfile(configure));

    public static (ContractSet? Set, DiagnosticBag Diagnostics) Build(ModelProfile profile)
    {
        var bag = new DiagnosticBag(profile.Name);
        var set = ModelwrightRunner.Build(profile, bag);
        return (set, bag);
    }

    public static ContractSet BuildClean(Action<ProfileBuilder> configure) => BuildClean(new InlineProfile(configure));

    public static ContractSet BuildClean(ModelProfile profile)
    {
        var (set, bag) = Build(profile);
        Assert.False(bag.HasErrors, string.Join(Environment.NewLine, bag.Items));
        return set!;
    }

    public static string[] Names(this ContractModel model) => model.Properties.Select(p => p.Name).ToArray();

    public static ContractModel Model(this ContractSet set, string name) =>
        set.FindModel(name) ?? throw new InvalidOperationException($"Model {name} not found");

    public static ContractProperty Prop(this ContractModel model, string name) =>
        model.Properties.Single(p => p.Name == name);

    public static IEnumerable<string> Codes(this DiagnosticBag bag) => bag.Items.Select(d => d.Code);
}
