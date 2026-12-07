using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Modelwright.Diagnostics;
using Modelwright.Metadata;

namespace Modelwright.Validation;

/// <summary>Validates a resolved contract set.</summary>
public interface IContractValidator
{
    /// <summary>Reports problems with <paramref name="contracts"/> to <paramref name="diagnostics"/>.</summary>
    void Validate(ContractSet contracts, DiagnosticBag diagnostics);
}

/// <summary>Validators that always run.</summary>
public static class BuiltInValidators
{
    /// <summary>All built-in validators.</summary>
    public static IReadOnlyList<IContractValidator> All { get; } =
    [
        new UniqueNamesValidator(),
        new IdentifierValidator(),
        new EmptyModelValidator()
    ];
}

/// <summary>Model names unique per set; property names unique per model.</summary>
public sealed class UniqueNamesValidator : IContractValidator
{
    /// <inheritdoc />
    public void Validate(ContractSet contracts, DiagnosticBag diagnostics)
    {
        foreach (var group in contracts.Models.GroupBy(m => m.Name).Where(g => g.Count() > 1))
        {
            diagnostics.Error(DiagnosticCodes.DuplicateModelName,
                $"Model name '{group.Key}' is used by {string.Join(", ", group.Select(m => m.SourceType.Name))}.",
                group.Key);
        }

        foreach (var model in contracts.Models)
        {
            foreach (var group in model.Properties.GroupBy(p => p.Name).Where(g => g.Count() > 1))
            {
                diagnostics.Error(DiagnosticCodes.DuplicatePropertyName,
                    $"Property name '{group.Key}' is declared {group.Count()} times.", model.Name, group.Key);
            }
        }
    }
}

/// <summary>Names must be identifiers (letters, digits, underscore; not starting with a digit).</summary>
public sealed class IdentifierValidator : IContractValidator
{
    private static readonly Regex Identifier = new("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

    /// <inheritdoc />
    public void Validate(ContractSet contracts, DiagnosticBag diagnostics)
    {
        foreach (var model in contracts.Models)
        {
            if (!Identifier.IsMatch(model.Name))
                diagnostics.Error(DiagnosticCodes.InvalidIdentifier, $"'{model.Name}' is not a valid model name.", model.Name);

            foreach (var property in model.Properties.Where(p => !Identifier.IsMatch(p.Name)))
                diagnostics.Error(DiagnosticCodes.InvalidIdentifier, $"'{property.Name}' is not a valid property name.", model.Name, property.Name);
        }
    }
}

/// <summary>Warns about models without properties.</summary>
public sealed class EmptyModelValidator : IContractValidator
{
    /// <inheritdoc />
    public void Validate(ContractSet contracts, DiagnosticBag diagnostics)
    {
        foreach (var model in contracts.Models.Where(m => m.Properties.Count == 0))
            diagnostics.Warning(DiagnosticCodes.EmptyModel, "Model has no properties.", model.Name);
    }
}
