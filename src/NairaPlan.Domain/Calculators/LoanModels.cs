using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Domain.Calculators;

/// <summary>
/// Validated domain input parameters for generating a loan amortization schedule.
/// </summary>
public sealed record LoanRequest(
    long PrincipalKobo,
    decimal AnnualInterestRatePercent,
    int TenorMonths,
    LoanCalculationMethod Method)
{
    public const int MinTenorMonths = 1;
    public const int MaxTenorMonths = 360;
    public const decimal MaxLoanAnnualRatePercent = 120m;

    public DomainRuleResult Validate()
    {
        if (PrincipalKobo <= 0L || PrincipalKobo > MoneyMath.MaxAmountKobo)
        {
            return DomainRuleResult.Failure(
                DomainFailureKind.Validation,
                $"Loan principal must be greater than ₦0.00 and at most ₦{MoneyMath.MaxAmountNaira:N0}.");
        }

        if (!MoneyMath.TryValidatePercent(AnnualInterestRatePercent, MaxLoanAnnualRatePercent, out string? rateError))
        {
            return DomainRuleResult.Failure(DomainFailureKind.Validation, rateError!);
        }

        if (TenorMonths < MinTenorMonths || TenorMonths > MaxTenorMonths)
        {
            return DomainRuleResult.Failure(
                DomainFailureKind.Validation,
                $"Loan tenor must be between {MinTenorMonths} and {MaxTenorMonths} months.");
        }

        return DomainRuleResult.Success();
    }
}

public sealed record LoanScheduleRow(
    int Period,
    long OpeningBalanceKobo,
    long PrincipalPaidKobo,
    long InterestPaidKobo,
    long TotalPaymentKobo,
    long ClosingBalanceKobo);

public sealed record LoanCalculationSummary(
    LoanCalculationMethod Method,
    long PrincipalKobo,
    decimal AnnualInterestRatePercent,
    int TenorMonths,
    long MonthlyPaymentKobo,
    long TotalInterestKobo,
    long TotalRepaymentKobo,
    decimal EffectiveAnnualRatePercent,
    IReadOnlyList<LoanScheduleRow> Schedule);

public sealed record LoanComparisonSummary(
    LoanCalculationSummary ReducingBalance,
    LoanCalculationSummary FlatRate,
    long MonthlyPaymentDeltaKobo,
    long TotalInterestSavedKobo,
    long TotalRepaymentDifferenceKobo);
