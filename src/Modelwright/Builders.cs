using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using Modelwright.Compatibility;
using Modelwright.Conventions;
using Modelwright.Definitions;
using Modelwright.Metadata;
using Modelwright.Validation;

namespace Modelwright;

/// <summary>
/// Describes one contract surface (for example "Public API v2").
/// Derive from it and declare models in <see cref="Configure"/>. Profiles can derive from each
/// other: call <c>base.Configure(profile)</c> and then add, amend, move or remove members.
/// </summary>
public abstract class ModelProfile
{
    /// <summary>Profile name; used in diagnostics and generated-file markers. Defaults to the class name.</summary>
    public virtual string Name => GetType().Name;

    /// <summary>Declares the models of this profile.</summary>
    protected abstract void Configure(ProfileBuilder profile);

    /// <summary>Runs <see cref="Configure"/> and returns the resulting definition.</summary>
    public ProfileDefinition BuildDefinition()
    {
        var builder = new ProfileBuilder(Name);
        Configure(builder);
        return builder.Definition;
    }
}

/// <summary>Fluent configuration of a profile.</summary>
public sealed class ProfileBuilder
{
    internal ProfileBuilder(string name) => Definition = new ProfileDefinition(name);

    /// <summary>The underlying definition (for extensions).</summary>
    public ProfileDefinition Definition { get; }

    /// <summary>Declares (or amends) the model sourced from <typeparamref name="T"/>.</summary>
    public ProfileBuilder Model<T>(Action<ModelBuilder<T>> configure)
    {
        configure(Model<T>());
        return this;
    }

    /// <summary>Declares (or returns the existing) model sourced from <typeparamref name="T"/>.</summary>
    public ModelBuilder<T> Model<T>()
    {
        var model = Definition.FindModel(typeof(T));
        if (model is null)
        {
            model = new ModelDefinition(typeof(T));
            Definition.Models.Add(model);
        }
        return new ModelBuilder<T>(model);
    }

    /// <summary>Removes the model sourced from <typeparamref name="T"/> (e.g. in a derived profile).</summary>
    public ProfileBuilder RemoveModel<T>()
    {
        Definition.Models.RemoveAll(m => m.SourceType == typeof(T));
        return this;
    }

    /// <summary>Resolves <typeparamref name="TSource"/> as if it were <typeparamref name="TTarget"/> (e.g. <c>byte[]</c> → <c>string</c>).</summary>
    public ProfileBuilder MapType<TSource, TTarget>() =>
        AddTypeConvention(new TypeMappingConvention(typeof(TSource), r => r.Resolve(typeof(TTarget))));

    /// <summary>Resolves <typeparamref name="TSource"/> to <paramref name="target"/>.</summary>
    public ProfileBuilder MapType<TSource>(TypeRef target) =>
        AddTypeConvention(new TypeMappingConvention(typeof(TSource), _ => target));

    /// <summary>Allows <typeparamref name="T"/> to be used as-is by the contract.</summary>
    public ProfileBuilder ExternalType<T>() =>
        AddTypeConvention(new TypeMappingConvention(typeof(T), _ => new ExternalTypeRef(typeof(T))));

    /// <summary>Skips members matching <paramref name="exclude"/> when a model uses <c>IncludeAll()</c>.</summary>
    public ProfileBuilder ExcludeFromIncludeAll(Func<Type, PropertyInfo, bool> exclude)
    {
        Definition.IncludeAllExclusions.Add(exclude);
        return this;
    }

    /// <summary>Adds a model convention.</summary>
    public ProfileBuilder AddConvention(IModelConvention convention)
    {
        Definition.ModelConventions.Add(convention);
        return this;
    }

    /// <summary>Adds a type convention (consulted before built-in rules, in registration order).</summary>
    public ProfileBuilder AddTypeConvention(ITypeConvention convention)
    {
        Definition.TypeConventions.Add(convention);
        return this;
    }

    /// <summary>Adds a validator.</summary>
    public ProfileBuilder AddValidator(IContractValidator validator)
    {
        Definition.Validators.Add(validator);
        return this;
    }

    /// <summary>
    /// Sets which changes are allowed against the committed contract snapshot (see <c>JobBuilder.Snapshot</c>).
    /// The default is <see cref="CompatibilityPolicy.Unrestricted"/>.
    /// </summary>
    public ProfileBuilder Policy(CompatibilityPolicy policy)
    {
        Definition.Policy = policy;
        return this;
    }

    /// <summary>
    /// Accepts the changes to <paramref name="subject"/> that the policy would reject: <c>Model</c> (the model
    /// and all its properties), <c>Model.Property</c>, <c>Enum</c> or <c>Enum.Member</c>, by contract name.
    /// Remove the acceptance once the snapshot with the change is committed.
    /// </summary>
    public ProfileBuilder AcceptBreakingChange(string subject, string reason)
    {
        if (string.IsNullOrWhiteSpace(subject)) throw new ArgumentException("A subject is required.", nameof(subject));
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A reason is required.", nameof(reason));
        Definition.AcceptedBreakingChanges.Add(new BreakingChangeAcceptance(subject, reason));
        return this;
    }
}

/// <summary>Fluent configuration of one model.</summary>
/// <typeparam name="T">Source type.</typeparam>
public sealed class ModelBuilder<T>
{
    internal ModelBuilder(ModelDefinition definition) => Definition = definition;

    /// <summary>The underlying definition (for extensions).</summary>
    public ModelDefinition Definition { get; }

    /// <summary>Sets the contract name.</summary>
    public ModelBuilder<T> Named(string name)
    {
        Definition.Name = name;
        return this;
    }

    /// <summary>Sets documentation.</summary>
    public ModelBuilder<T> Doc(string documentation)
    {
        Definition.Documentation = documentation;
        return this;
    }

    /// <summary>Attaches free-form metadata for conventions or emitters.</summary>
    public ModelBuilder<T> Annotate(string key, object? value)
    {
        Definition.Annotations[key] = value;
        return this;
    }

    /// <summary>
    /// Exposes a member. New members are appended in declaration order; declaring an existing member
    /// again returns it for amendment without changing its position.
    /// </summary>
    public PropertyBuilder<T> Property<TProperty>(Expression<Func<T, TProperty>> member) =>
        new(Definition, GetOrAdd(MemberExpressions.GetMember(member)));

    /// <summary>Exposes several members in the given order.</summary>
    public ModelBuilder<T> Properties(params Expression<Func<T, object?>>[] members)
    {
        foreach (var member in members) GetOrAdd(MemberExpressions.GetMember(member));
        return this;
    }

    /// <summary>Declares a property without a source member (its value is supplied by mapping).</summary>
    public PropertyBuilder<T> Computed<TProperty>(string name)
    {
        var property = Definition.FindByName(name);
        if (property is null)
        {
            property = new PropertyDefinition(name, typeof(TProperty));
            Definition.Properties.Add(property);
        }
        return new PropertyBuilder<T>(Definition, property);
    }

    /// <summary>Removes a member from the contract (also excludes it from <see cref="IncludeAll"/>).</summary>
    public ModelBuilder<T> Remove<TProperty>(Expression<Func<T, TProperty>> member) =>
        Remove(MemberExpressions.GetMember(member).Name);

    /// <summary>Removes a property by source member or contract name.</summary>
    public ModelBuilder<T> Remove(string name)
    {
        Definition.Properties.RemoveAll(p => p.Matches(name));
        Definition.ExcludedMembers.Add(name);
        return this;
    }

    /// <summary>
    /// Migration aid: appends every public readable member that is not declared or removed,
    /// after the declared ones, base-type members first. Reported as <c>MW0006</c>.
    /// </summary>
    public ModelBuilder<T> IncludeAll()
    {
        Definition.IncludeAll = true;
        return this;
    }

    private PropertyDefinition GetOrAdd(MemberInfo member)
    {
        var property = Definition.FindBySourceMember(member.Name);
        if (property is null)
        {
            property = new PropertyDefinition(member);
            Definition.Properties.Add(property);
        }
        Definition.ExcludedMembers.Remove(member.Name);
        return property;
    }
}

/// <summary>Fluent configuration of one property.</summary>
/// <typeparam name="T">Source type of the owning model.</typeparam>
public sealed class PropertyBuilder<T>
{
    internal PropertyBuilder(ModelDefinition model, PropertyDefinition definition)
    {
        Model = model;
        Definition = definition;
    }

    /// <summary>The owning model definition (for extensions).</summary>
    public ModelDefinition Model { get; }

    /// <summary>The underlying definition (for extensions).</summary>
    public PropertyDefinition Definition { get; }

    /// <summary>Sets the contract name.</summary>
    public PropertyBuilder<T> As(string name)
    {
        Definition.Name = name;
        return this;
    }

    /// <summary>Sets documentation.</summary>
    public PropertyBuilder<T> Doc(string documentation)
    {
        Definition.Documentation = documentation;
        return this;
    }

    /// <summary>Marks the property as required (must be present and non-null).</summary>
    public PropertyBuilder<T> Required(bool required = true)
    {
        Definition.IsRequired = required;
        return this;
    }

    /// <summary>Overrides nullability.</summary>
    public PropertyBuilder<T> Nullable(bool nullable = true)
    {
        Definition.Nullable = nullable;
        return this;
    }

    /// <summary>Resolves the property as if its type were <typeparamref name="TContract"/>.</summary>
    public PropertyBuilder<T> AsType<TContract>()
    {
        Definition.TypeOverride = typeof(TContract);
        Definition.TypeRefOverride = null;
        return this;
    }

    /// <summary>Uses <paramref name="type"/> as the contract type.</summary>
    public PropertyBuilder<T> AsType(TypeRef type)
    {
        Definition.TypeRefOverride = type;
        Definition.TypeOverride = null;
        return this;
    }

    /// <summary>Marks the property obsolete.</summary>
    public PropertyBuilder<T> Obsolete(string? message = null)
    {
        Definition.IsObsolete = true;
        Definition.ObsoleteMessage = message;
        return this;
    }

    /// <summary>
    /// Maps the property from a member path on the source type, e.g. <c>x => x.Customer.Name</c>, instead of
    /// its source member. Used by mapping emitters; gives a computed property its source.
    /// </summary>
    public PropertyBuilder<T> MapFrom<TMember>(Expression<Func<T, TMember>> path)
    {
        Definition.MapFromPath = MemberExpressions.GetPath(path);
        Definition.Mapping = MappingKind.Source;
        return this;
    }

    /// <summary>Leaves the property unmapped: mapping emitters emit an explicit ignore.</summary>
    public PropertyBuilder<T> NotMapped()
    {
        Definition.Mapping = MappingKind.Ignore;
        Definition.MapFromPath = null;
        return this;
    }

    /// <summary>
    /// Declares that hand-written mapping configuration supplies the value (a conversion or a method call):
    /// mapping emitters leave the property alone.
    /// </summary>
    public PropertyBuilder<T> MapManually()
    {
        Definition.Mapping = MappingKind.Manual;
        Definition.MapFromPath = null;
        return this;
    }

    /// <summary>Places the property first.</summary>
    public PropertyBuilder<T> First() => Place(new Placement(PlacementKind.First));

    /// <summary>Places the property immediately after <paramref name="anchor"/>.</summary>
    public PropertyBuilder<T> After<TProperty>(Expression<Func<T, TProperty>> anchor) =>
        After(MemberExpressions.GetMember(anchor).Name);

    /// <summary>Places the property immediately after the property with this source member or contract name.</summary>
    public PropertyBuilder<T> After(string anchor) => Place(new Placement(PlacementKind.After, anchor));

    /// <summary>Places the property immediately before <paramref name="anchor"/>.</summary>
    public PropertyBuilder<T> Before<TProperty>(Expression<Func<T, TProperty>> anchor) =>
        Before(MemberExpressions.GetMember(anchor).Name);

    /// <summary>Places the property immediately before the property with this source member or contract name.</summary>
    public PropertyBuilder<T> Before(string anchor) => Place(new Placement(PlacementKind.Before, anchor));

    /// <summary>Attaches free-form metadata for conventions or emitters.</summary>
    public PropertyBuilder<T> Annotate(string key, object? value)
    {
        Definition.Annotations[key] = value;
        return this;
    }

    private PropertyBuilder<T> Place(Placement placement)
    {
        Definition.Placement = placement;
        return this;
    }
}

internal static class MemberExpressions
{
    public static MemberInfo GetMember(LambdaExpression expression)
    {
        var body = expression.Body;
        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary)
            body = unary.Operand;

        if (body is MemberExpression { Member: PropertyInfo or FieldInfo } member
            && member.Expression == expression.Parameters[0])
        {
            return member.Member;
        }

        throw new ArgumentException(
            $"Expression '{expression}' must be a direct property or field access on the parameter, e.g. x => x.Name.",
            nameof(expression));
    }

    public static IReadOnlyList<MemberInfo> GetPath(LambdaExpression expression)
    {
        var body = expression.Body;
        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary)
            body = unary.Operand;

        var path = new List<MemberInfo>();
        while (body is MemberExpression { Member: PropertyInfo or FieldInfo } member)
        {
            path.Insert(0, member.Member);
            body = member.Expression!;
        }

        if (path.Count == 0 || body != expression.Parameters[0])
        {
            throw new ArgumentException(
                $"Expression '{expression}' must be a property or field path on the parameter, e.g. x => x.Customer.Name.",
                nameof(expression));
        }
        return path;
    }
}
