using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;

namespace NairaPlan.Domain.Calculators;

/// <summary>
/// Strategy Pattern contract for loan amortization and interest calculation algorithms.
/// </summary>
public interface ILoanCalculatorStrategy
{
    LoanCalculationMethod Method { get; }

    string DisplayName { get; }

    DomainRuleResult<LoanCalculationSummary> Calculate(LoanRequest request);
}
