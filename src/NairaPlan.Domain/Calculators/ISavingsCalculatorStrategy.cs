using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;

namespace NairaPlan.Domain.Calculators;

/// <summary>
/// Strategy Pattern contract for retail savings and fixed deposit projection algorithms.
/// </summary>
public interface ISavingsCalculatorStrategy
{
    SavingsMode Mode { get; }

    string DisplayName { get; }

    DomainRuleResult<SavingsCalculationSummary> Calculate(SavingsRequest request);
}
