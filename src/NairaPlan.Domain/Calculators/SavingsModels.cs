using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Domain.Calculators;

/// <summary>
/// Validated domain input parameters for recurring target savings or fixed deposit projections.
/// </summary>
public sealed record SavingsRequest(
    SavingsMode Mode,
    CompoundingFrequency Compounding,
    bool ApplyWithholdingTax,
    long InitialDepositKobo,
    long MonthlyContributionKobo,
    decimal AnnualInterestRatePercent,
    int TenorMonths)
{
    public const int MinTenorMonths = 1;
    public const int MaxTenorMonths = 360;
    public const decimal MaxSavingsAnnualRatePercent = 100m;

    public DomainRuleResult Validate()
    {
        if (InitialDepositKobo < 0L || InitialDepositKobo > MoneyMath.MaxAmountKobo)
        {
            return DomainRuleResult.Failure(
                DomainFailureKind.Validation,
                $"Initial deposit must be between ₦0.00 and ₦{MoneyMath.MaxAmountNaira:N0}.");
        }

        if (MonthlyContributionKobo < 0L || MonthlyContributionKobo > MoneyMath.MaxAmountKobo)
        {
            return DomainRuleResult.Failure(
                DomainFailureKind.Validation,
                $"Monthly contribution must be between ₦0.00 and ₦{MoneyMath.MaxAmountNaira:N0}.");
        }

        if (Mode == SavingsMode.FixedDeposit)
        {
            if (InitialDepositKobo <= 0L)
            {
                return DomainRuleResult.Failure(
                    DomainFailureKind.Validation,
                    "Fixed Deposit requires an initial lump sum greater than ₦0.00.");
            }

            if (MonthlyContributionKobo != 0L)
            {
                return DomainRuleResult.Failure(
                    DomainFailureKind.Validation,
                    "Fixed Deposit accounts do not accept recurring monthly contributions.");
            }
        }
        else
        {
            if (MonthlyContributionKobo <= 0L)
            {
                return DomainRuleResult.Failure(
                    DomainFailureKind.Validation,
                    "Recurring Target savings requires a monthly deposit greater than ₦0.00.");
            }

            if (Compounding == CompoundingFrequency.AtMaturity)
            {
                return DomainRuleResult.Failure(
                    DomainFailureKind.Validation,
                    "Recurring Target savings uses monthly compounding.");
            }
        }

        if (!MoneyMath.TryValidatePercent(AnnualInterestRatePercent, MaxSavingsAnnualRatePercent, out string? rateError))
        {
            return DomainRuleResult.Failure(DomainFailureKind.Validation, rateError!);
        }

        if (TenorMonths < MinTenorMonths || TenorMonths > MaxTenorMonths)
        {
            return DomainRuleResult.Failure(
                DomainFailureKind.Validation,
                $"Savings tenor must be between {MinTenorMonths} and {MaxTenorMonths} months.");
        }

        return DomainRuleResult.Success();
    }
}

public sealed record SavingsScheduleRow(
    int Period,
    long OpeningBalanceKobo,
    long ContributionKobo,
    long GrossInterestKobo,
    long WithholdingTaxKobo,
    long NetInterestKobo,
    long ClosingBalanceKobo,
    string StatusLabel);

public sealed record SavingsCalculationSummary(
    SavingsMode Mode,
    CompoundingFrequency Compounding,
    bool ApplyWithholdingTax,
    long InitialDepositKobo,
    long MonthlyContributionKobo,
    decimal AnnualInterestRatePercent,
    int TenorMonths,
    long TotalPrincipalContributedKobo,
    long TotalGrossInterestKobo,
    long TotalWithholdingTaxKobo,
    long TotalNetInterestKobo,
    long FinalBalanceKobo,
    IReadOnlyList<SavingsScheduleRow> Schedule);
