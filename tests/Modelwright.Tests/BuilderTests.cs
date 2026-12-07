using Modelwright.Diagnostics;
using Modelwright.Tests.Domain;
using Task = Modelwright.Tests.Domain.Task;

namespace Modelwright.Tests;

public class BuilderTests
{
    [Fact]
    public void Properties_follow_declaration_order_and_orders_are_one_based()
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
    public void Declaring_a_member_again_amends_it_without_moving_it()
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
    public void Placement_hints_move_properties()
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
    public void Placement_anchor_can_be_a_contract_name()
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
    public void Missing_placement_anchor_is_an_error()
    {
        var (_, bag) = Contracts.Build(p => p.Model<Order>(m =>
        {
            m.Property(x => x.Id);
            m.Property(x => x.Number).After(x => x.Amount);
        }));

        Assert.Contains(DiagnosticCodes.PlacementAnchorNotFound, bag.Codes());
    }

    [Fact]
    public void Remove_drops_declared_properties()
    {
        var set = Contracts.BuildClean(p => p.Model<Order>(m =>
        {
            m.Properties(x => x.Id, x => x.Number, x => x.Amount);
            m.Remove(x => x.Number);
        }));

        Assert.Equal(new[] { "Id", "Amount" }, set.Model("Order").Names());
    }

    [Fact]
    public void Computed_properties_have_no_source_member()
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
    public void IncludeAll_appends_undeclared_members_base_first_and_honours_exclusions()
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
    public void IncludeAll_uses_the_hiding_member_at_the_base_position()
    {
        var set = Contracts.BuildClean(p => p.Model<Hiding>(m => m.IncludeAll()));

        var model = set.Model("Hiding");
        Assert.Equal(new[] { "Id", "Created", "Extra" }, model.Names());
        Assert.Equal("String", model.Prop("Created").Type.ToString());
    }

    [Fact]
    public void Invalid_member_expression_is_reported_as_configuration_failure()
    {
        var (set, bag) = Contracts.Build(p => p.Model<Order>(m => m.Property(x => x.Number.Length)));

        Assert.Null(set);
        Assert.Contains(DiagnosticCodes.ConfigurationFailed, bag.Codes());
    }

    [Fact]
    public void Derived_profiles_amend_base_configuration()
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
