using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Enums;

namespace NairaPlan.Application.Abstractions;

/// <summary>
/// Resolves registered loan and savings calculation strategies from DI.
/// </summary>
public interface ICalculatorStrategyResolver
{
    ILoanCalculatorStrategy? ResolveLoanStrategy(LoanCalculationMethod method);

    ISavingsCalculatorStrategy? ResolveSavingsStrategy(SavingsMode mode);

    IReadOnlyList<ILoanCalculatorStrategy> GetAllLoanStrategies();

    IReadOnlyList<ISavingsCalculatorStrategy> GetAllSavingsStrategies();
}
