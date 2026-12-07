using Modelwright.Diagnostics;
using Modelwright.Tests.Domain;
using Task = Modelwright.Tests.Domain.Task;

namespace Modelwright.Tests;

public class BuilderTests
{
    [Fact]
    public void Build_DeclaredProperties_FollowDeclarationOrderFromOne()
    {
        var set = Contracts.BuildClean(p => p.Model<Order>(m =>
        {
            m.Property(x => x.Number);
            m.Properties(x => x.Amount, x => x.Id);
            m.Property(x => x.Status);
        }));

        var model = set.Model("Order");
        Assert.Equal(new[] { "Number", "Amount", "Id", "Status" }, model.Names());
        Assert.Equal([1, 2, 3, 4], model.Properties.Select(p => p.Order));
    }

    [Fact]
    public void Property_DeclaredAgain_AmendsWithoutMoving()
    {
        var set = Contracts.BuildClean(p =>
        {
            p.Model<Order>(m => m.Properties(x => x.Id, x => x.Number, x => x.Amount));
            p.Model<Order>(m => m.Property(x => x.Id).As("OrderId").Required().Doc("Key"));
        });

        var model = set.Model("Order");
        Assert.Equal(new[] { "OrderId", "Number", "Amount" }, model.Names());
        var id = model.Prop("OrderId");
        Assert.True(id.IsRequired);
        Assert.Equal("Key", id.Documentation);
        Assert.Equal("Id", id.SourceMember!.Name);
    }

    [Fact]
    public void Build_PlacementHints_MoveProperties()
    {
        var set = Contracts.BuildClean(p => p.Model<Order>(m =>
        {
            m.Properties(x => x.Id, x => x.Number, x => x.Amount);
            m.Property(x => x.Status).After(x => x.Id);
            m.Property(x => x.Created).First();
            m.Property(x => x.Priority).Before("Amount");
        }));

        Assert.Equal(new[] { "Created", "Id", "Status", "Number", "Priority", "Amount" }, set.Model("Order").Names());
    }

    [Fact]
    public void Build_PlacementAnchorByContractName_Resolves()
    {
        var set = Contracts.BuildClean(p => p.Model<Order>(m =>
        {
            m.Property(x => x.Id).As("OrderId");
            m.Property(x => x.Number);
            m.Property(x => x.Status).After("OrderId");
        }));

        Assert.Equal(new[] { "OrderId", "Status", "Number" }, set.Model("Order").Names());
    }

    [Fact]
    public void Build_MissingPlacementAnchor_ReportsError()
    {
        var (_, bag) = Contracts.Build(p => p.Model<Order>(m =>
        {
            m.Property(x => x.Id);
            m.Property(x => x.Number).After(x => x.Amount);
        }));

        Assert.Contains(DiagnosticCodes.PlacementAnchorNotFound, bag.Codes());
    }

    [Fact]
    public void Remove_DeclaredProperties_DropsThem()
    {
        var set = Contracts.BuildClean(p => p.Model<Order>(m =>
        {
            m.Properties(x => x.Id, x => x.Number, x => x.Amount);
            m.Remove(x => x.Number);
        }));

        Assert.Equal(new[] { "Id", "Amount" }, set.Model("Order").Names());
    }

    [Fact]
    public void Build_ComputedProperty_HasNoSourceMember()
    {
        var set = Contracts.BuildClean(p => p.Model<Order>(m =>
        {
            m.Property(x => x.Id);
            m.Computed<int>("TaskCount").Doc("count");
        }));

        var prop = set.Model("Order").Prop("TaskCount");
        Assert.True(prop.IsComputed);
        Assert.Equal("Int32", prop.Type.ToString());
    }

    [Fact]
    public void IncludeAll_UndeclaredMembers_AppendsBaseFirstAndHonoursExclusions()
    {
        var (set, bag) = Contracts.Build(p =>
        {
            p.ExcludeFromIncludeAll((_, member) => member.PropertyType == typeof(Guid?));
            p.Model<Task>(m => m.Properties(x => x.Code));
            p.Model<Order>(m =>
            {
                m.Property(x => x.Number);
                m.IncludeAll();
                m.Remove(x => x.Blob);
                m.Remove(x => x.Unmapped);
            });
        });

        Assert.False(bag.HasErrors, string.Join("\n", bag.Items));
        Assert.Contains(DiagnosticCodes.IncludeAllInUse, bag.Codes());
        Assert.Equal(
            new[] { "Number", "Id", "Created", "Status", "Priority", "Amount", "Tasks", "TaskArray", "Labels", "Counters", "TasksByStatus" },
            set!.Model("Order").Names());
    }

    [Fact]
    public void IncludeAll_HidingMember_UsesBasePosition()
    {
        var set = Contracts.BuildClean(p => p.Model<Hiding>(m => m.IncludeAll()));

        var model = set.Model("Hiding");
        Assert.Equal(new[] { "Id", "Created", "Extra" }, model.Names());
        Assert.Equal("String", model.Prop("Created").Type.ToString());
    }

    [Fact]
    public void Build_InvalidMemberExpression_ReportsConfigurationFailure()
    {
        var (set, bag) = Contracts.Build(p => p.Model<Order>(m => m.Property(x => x.Number.Length)));

        Assert.Null(set);
        Assert.Contains(DiagnosticCodes.ConfigurationFailed, bag.Codes());
    }

    [Fact]
    public void Build_DerivedProfile_AmendsBaseConfiguration()
    {
        var set = Contracts.BuildClean(new V2());

        Assert.Equal(new[] { "Id", "Status", "Ref" }, set.Model("Order").Names());
        Assert.Null(set.FindModel("Task"));
    }

    private class V1 : ModelProfile
    {
        protected override void Configure(ProfileBuilder profile)
        {
            profile.Model<Order>(m => m.Properties(x => x.Id, x => x.Number));
            profile.Model<Task>(m => m.Properties(x => x.Code));
        }
    }

    private sealed class V2 : V1
    {
        protected override void Configure(ProfileBuilder profile)
        {
            base.Configure(profile);
            profile.Model<Order>(m =>
            {
                m.Property(x => x.Status).After(x => x.Id);
                m.Property(x => x.Number).As("Ref");
            });
            profile.RemoveModel<Task>();
        }
    }
}
