using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Domain.Calculators;

namespace NairaPlan.Application.Abstractions;

/// <summary>
/// Stateless calculator orchestrator executing Domain Loan and Savings strategies.
/// </summary>
public interface ICalculatorService
{
    CalculationResult<LoanCalculationSummary> CalculateLoan(LoanCalculationInput input);

    CalculationResult<LoanComparisonSummary> CompareLoanMethods(decimal principalNaira, decimal annualRatePercent, int tenorMonths);

    CalculationResult<SavingsCalculationSummary> CalculateSavings(SavingsCalculationInput input);
}
