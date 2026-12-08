using NairaPlan.Application.Abstractions;
using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Enums;

namespace NairaPlan.Application.Services;

/// <summary>
/// Resolves injected loan and savings calculation strategies by enum key.
/// </summary>
public sealed class CalculatorStrategyResolver : ICalculatorStrategyResolver
{
    private readonly IReadOnlyDictionary<LoanCalculationMethod, ILoanCalculatorStrategy> _loanStrategies;
    private readonly IReadOnlyDictionary<SavingsMode, ISavingsCalculatorStrategy> _savingsStrategies;

    public CalculatorStrategyResolver(
        IEnumerable<ILoanCalculatorStrategy> loanStrategies,
        IEnumerable<ISavingsCalculatorStrategy> savingsStrategies)
    {
        ArgumentNullException.ThrowIfNull(loanStrategies);
        ArgumentNullException.ThrowIfNull(savingsStrategies);

        _loanStrategies = loanStrategies.ToDictionary(s => s.Method);
        _savingsStrategies = savingsStrategies.ToDictionary(s => s.Mode);
    }

    public ILoanCalculatorStrategy? ResolveLoanStrategy(LoanCalculationMethod method) =>
        _loanStrategies.GetValueOrDefault(method);

    public ISavingsCalculatorStrategy? ResolveSavingsStrategy(SavingsMode mode) =>
        _savingsStrategies.GetValueOrDefault(mode);

    public IReadOnlyList<ILoanCalculatorStrategy> GetAllLoanStrategies() =>
        _loanStrategies.Values.ToList();

    public IReadOnlyList<ISavingsCalculatorStrategy> GetAllSavingsStrategies() =>
        _savingsStrategies.Values.ToList();
}
