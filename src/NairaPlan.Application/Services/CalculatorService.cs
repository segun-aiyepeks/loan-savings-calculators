using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Application.Services;

/// <summary>
/// Coordinates boundary input conversion (Naira decimal to integer kobo) and delegates math to Strategy implementations.
/// </summary>
public sealed class CalculatorService : ICalculatorService
{
    private readonly ICalculatorStrategyResolver _resolver;

    public CalculatorService(ICalculatorStrategyResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        _resolver = resolver;
    }

    public CalculationResult<LoanCalculationSummary> CalculateLoan(LoanCalculationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (input.PrincipalNaira <= 0m)
        {
            return CalculationResult<LoanCalculationSummary>.Failure(
                CalculationFailureKind.Validation,
                "Loan principal must be greater than ₦0.00.");
        }

        if (!MoneyMath.TryNairaToKobo(input.PrincipalNaira, out long principalKobo, out string? error))
        {
            return CalculationResult<LoanCalculationSummary>.Failure(CalculationFailureKind.Validation, error!);
        }

        ILoanCalculatorStrategy? strategy = _resolver.ResolveLoanStrategy(input.Method);
        if (strategy is null)
        {
            return CalculationResult<LoanCalculationSummary>.Failure(
                CalculationFailureKind.Validation,
                $"Loan strategy '{input.Method}' is not registered.");
        }

        var request = new LoanRequest(principalKobo, input.AnnualRatePercent, input.TenorMonths, input.Method);
        DomainRuleResult<LoanCalculationSummary> result = strategy.Calculate(request);
        return CalculationResult<LoanCalculationSummary>.FromDomain(result);
    }

    public CalculationResult<LoanComparisonSummary> CompareLoanMethods(
        decimal principalNaira,
        decimal annualRatePercent,
        int tenorMonths)
    {
        CalculationResult<LoanCalculationSummary> reducingResult = CalculateLoan(
            new LoanCalculationInput(principalNaira, annualRatePercent, tenorMonths, LoanCalculationMethod.ReducingBalance));
        if (!reducingResult.IsSuccess)
        {
            return CalculationResult<LoanComparisonSummary>.Failure(
                reducingResult.FailureKind,
                reducingResult.ErrorMessage!);
        }

        CalculationResult<LoanCalculationSummary> flatResult = CalculateLoan(
            new LoanCalculationInput(principalNaira, annualRatePercent, tenorMonths, LoanCalculationMethod.FlatRate));
        if (!flatResult.IsSuccess)
        {
            return CalculationResult<LoanComparisonSummary>.Failure(
                flatResult.FailureKind,
                flatResult.ErrorMessage!);
        }

        LoanCalculationSummary reducing = reducingResult.Value!;
        LoanCalculationSummary flat = flatResult.Value!;

        return CalculationResult<LoanComparisonSummary>.Success(new LoanComparisonSummary(
            reducing,
            flat,
            flat.MonthlyPaymentKobo - reducing.MonthlyPaymentKobo,
            flat.TotalInterestKobo - reducing.TotalInterestKobo,
            flat.TotalRepaymentKobo - reducing.TotalRepaymentKobo));
    }

    public CalculationResult<SavingsCalculationSummary> CalculateSavings(SavingsCalculationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!MoneyMath.TryNairaToKobo(input.InitialDepositNaira, out long initialKobo, out string? initialError))
        {
            return CalculationResult<SavingsCalculationSummary>.Failure(CalculationFailureKind.Validation, initialError!);
        }

        if (!MoneyMath.TryNairaToKobo(input.MonthlyContributionNaira, out long monthlyKobo, out string? monthlyError))
        {
            return CalculationResult<SavingsCalculationSummary>.Failure(CalculationFailureKind.Validation, monthlyError!);
        }

        long effectiveMonthlyKobo = input.Mode == SavingsMode.FixedDeposit ? 0L : monthlyKobo;
        ISavingsCalculatorStrategy? strategy = _resolver.ResolveSavingsStrategy(input.Mode);
        if (strategy is null)
        {
            return CalculationResult<SavingsCalculationSummary>.Failure(
                CalculationFailureKind.Validation,
                $"Savings strategy '{input.Mode}' is not registered.");
        }

        var request = new SavingsRequest(
            input.Mode,
            input.Compounding,
            input.ApplyWithholdingTax,
            initialKobo,
            effectiveMonthlyKobo,
            input.AnnualRatePercent,
            input.TenorMonths);

        DomainRuleResult<SavingsCalculationSummary> result = strategy.Calculate(request);
        return CalculationResult<SavingsCalculationSummary>.FromDomain(result);
    }
}
