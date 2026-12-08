using Modelwright.Diagnostics;
using Modelwright.Metadata;
using Modelwright.Tests.Domain;
using Task = Modelwright.Tests.Domain.Task;

namespace Modelwright.Tests;

public class TypeResolutionTests
{
    private static ContractModel BuildOrder(Action<ProfileBuilder>? extra = null) =>
        Contracts.BuildClean(p =>
        {
            p.Model<Task>(m => m.Named("Job").Properties(x => x.Code, x => x.Done));
            p.Model<Order>(m => m.Properties(
                x => x.Id, x => x.Status, x => x.Priority, x => x.Amount, x => x.Tasks, x => x.TaskArray,
                x => x.Labels, x => x.Counters, x => x.TasksByStatus, x => x.Blob, x => x.ParentId));
            extra?.Invoke(p);
        }).Model("Order");

    [Fact]
    public void Resolve_BuiltinRules_ResolvePrimitivesEnumsModelsAndCollections()
    {
        var model = BuildOrder();

        Assert.Equal(new PrimitiveTypeRef(PrimitiveKind.Guid), model.Prop("Id").Type);
        Assert.Equal(new EnumTypeRef(typeof(Status)), model.Prop("Status").Type);
        Assert.Equal(new PrimitiveTypeRef(PrimitiveKind.Int32) { IsNullable = true }, model.Prop("Priority").Type);
        Assert.Equal(new PrimitiveTypeRef(PrimitiveKind.Decimal), model.Prop("Amount").Type);
        Assert.Equal(new CollectionTypeRef(new ModelTypeRef("Job")), model.Prop("Tasks").Type);
        Assert.Equal(new CollectionTypeRef(new ModelTypeRef("Job")), model.Prop("TaskArray").Type);
        Assert.Equal(new CollectionTypeRef(new PrimitiveTypeRef(PrimitiveKind.String)), model.Prop("Labels").Type);
        Assert.Equal(new DictionaryTypeRef(new PrimitiveTypeRef(PrimitiveKind.String), new PrimitiveTypeRef(PrimitiveKind.Int32)),
            model.Prop("Counters").Type);
        Assert.Equal(new DictionaryTypeRef(new EnumTypeRef(typeof(Status)), new CollectionTypeRef(new ModelTypeRef("Job"))),
            model.Prop("TasksByStatus").Type);
        Assert.Equal(new PrimitiveTypeRef(PrimitiveKind.Binary), model.Prop("Blob").Type);
    }

    [Fact]
    public void MapType_NullableAndNestedOccurrences_AppliesMapping()
    {
        var model = BuildOrder(p => p.MapType<Guid, string>());

        Assert.Equal(new PrimitiveTypeRef(PrimitiveKind.String), model.Prop("Id").Type);
        Assert.Equal(new PrimitiveTypeRef(PrimitiveKind.String) { IsNullable = true }, model.Prop("ParentId").Type);
    }

    [Fact]
    public void Resolve_PropertyTypeOverride_Wins()
    {
        var set = Contracts.BuildClean(p => p.Model<Order>(m =>
        {
            m.Property(x => x.Blob).AsType<string>();
            m.Property(x => x.Amount).AsType(new PrimitiveTypeRef(PrimitiveKind.Double));
            m.Property(x => x.Number).Nullable();
            m.Property(x => x.Priority).Nullable(false);
        }));

        var model = set.Model("Order");
        Assert.Equal(new PrimitiveTypeRef(PrimitiveKind.String), model.Prop("Blob").Type);
        Assert.Equal(new PrimitiveTypeRef(PrimitiveKind.Double), model.Prop("Amount").Type);
        Assert.True(model.Prop("Number").Type.IsNullable);
        Assert.False(model.Prop("Priority").Type.IsNullable);
    }

    [Fact]
    public void Resolve_UndeclaredComplexType_ReportsErrorNamingType()
    {
        var (_, bag) = Contracts.Build(p => p.Model<Order>(m => m.Properties(x => x.Unmapped, x => x.Tasks)));

        var errors = bag.Items.Where(d => d.Code == DiagnosticCodes.UnresolvedType).ToList();
        Assert.Equal(2, errors.Count);
        Assert.Contains(errors, e => e.Property == "Unmapped" && e.Message.Contains(typeof(Unmapped).FullName!));
        Assert.Contains(errors, e => e.Property == "Tasks" && e.Message.Contains(typeof(Task).FullName!));
    }

    [Fact]
    public void ExternalType_AnyType_PassesThrough()
    {
        var set = Contracts.BuildClean(p =>
        {
            p.ExternalType<Unmapped>();
            p.Model<Order>(m => m.Property(x => x.Unmapped));
        });

        Assert.Equal(new ExternalTypeRef(typeof(Unmapped)), set.Model("Order").Prop("Unmapped").Type);
    }

    [Fact]
    public void Validate_DuplicatesInvalidNamesAndEmptyModels_ReportsErrors()
    {
        var (_, bag) = Contracts.Build(p =>
        {
            p.Model<Order>(m =>
            {
                m.Property(x => x.Id).As("Same");
                m.Property(x => x.Number).As("Same");
                m.Property(x => x.Amount).As("1nvalid");
            });
            p.Model<Task>(m => m.Named("Order"));
            p.Model<Unmapped>(m => m.Named("Empty"));
        });

        Assert.Contains(DiagnosticCodes.DuplicatePropertyName, bag.Codes());
        Assert.Contains(DiagnosticCodes.InvalidIdentifier, bag.Codes());
        Assert.Contains(DiagnosticCodes.DuplicateModelName, bag.Codes());
        Assert.Contains(bag.Items, d => d.Code == DiagnosticCodes.EmptyModel && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Build_CustomConventionsAndValidators_Run()
    {
        var (set, bag) = Contracts.Build(p =>
        {
            p.AddConvention(new Conventions.DelegateModelConvention(m =>
            {
                foreach (var prop in m.Properties.Where(x => x.Name == "Id")) prop.Name = m.Name + "Id";
            }));
            p.AddValidator(new RequireDocs());
            p.Model<Order>(m => m.Properties(x => x.Id, x => x.Number));
        });

        Assert.Equal(new[] { "OrderId", "Number" }, set!.Model("Order").Names());
        Assert.Single(bag.Items, d => d.Code == "CUSTOM01");
    }

    private sealed class RequireDocs : Validation.IContractValidator
    {
        public void Validate(ContractSet contracts, DiagnosticBag diagnostics)
        {
            foreach (var model in contracts.Models.Where(m => m.Documentation is null))
                diagnostics.Warning("CUSTOM01", "Model has no documentation.", model.Name);
        }
    }
}
