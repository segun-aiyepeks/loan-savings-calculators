using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Domain.Calculators.Strategies;

/// <summary>
/// Recurring target savings projection adding monthly contributions at period start
/// and compounding monthly with optional 10% Withholding Tax deduction.
/// </summary>
public sealed class RecurringSavingsStrategy : ISavingsCalculatorStrategy
{
    public SavingsMode Mode => SavingsMode.RecurringTarget;

    public string DisplayName => "Recurring Target Savings";

    public DomainRuleResult<SavingsCalculationSummary> Calculate(SavingsRequest request)
    {
        if (request.Mode != Mode)
        {
            return DomainRuleResult<SavingsCalculationSummary>.Failure(
                DomainFailureKind.InvalidState,
                "RecurringSavingsStrategy only handles RecurringTarget requests.");
        }

        DomainRuleResult validation = request.Validate();
        if (!validation.IsSuccess)
        {
            return DomainRuleResult<SavingsCalculationSummary>.Failure(validation.FailureKind, validation.ErrorMessage!);
        }

        decimal monthlyRate = (request.AnnualInterestRatePercent / 100m) / 12m;
        var rows = new List<SavingsScheduleRow>(request.TenorMonths);

        long balance = request.InitialDepositKobo;
        long totalContributed = request.InitialDepositKobo + (request.MonthlyContributionKobo * request.TenorMonths);
        long totalGross = 0L;
        long totalWht = 0L;

        for (int period = 1; period <= request.TenorMonths; period++)
        {
            long opening = balance;
            long baseAmount = opening + request.MonthlyContributionKobo;
            long gross = MoneyMath.RoundAwayFromZero(baseAmount * monthlyRate);
            long wht = request.ApplyWithholdingTax
                ? MoneyMath.RoundAwayFromZero(gross * MoneyMath.WithholdingTaxRate)
                : 0L;
            long net = gross - wht;
            long closing = opening + request.MonthlyContributionKobo + net;

            totalGross += gross;
            totalWht += wht;
            balance = closing;

            rows.Add(new SavingsScheduleRow(
                period,
                opening,
                request.MonthlyContributionKobo,
                gross,
                wht,
                net,
                closing,
                "Compounded"));
        }

        long totalNet = totalGross - totalWht;

        return DomainRuleResult<SavingsCalculationSummary>.Success(new SavingsCalculationSummary(
            Mode,
            CompoundingFrequency.Monthly,
            request.ApplyWithholdingTax,
            request.InitialDepositKobo,
            request.MonthlyContributionKobo,
            request.AnnualInterestRatePercent,
            request.TenorMonths,
            totalContributed,
            totalGross,
            totalWht,
            totalNet,
            totalContributed + totalNet,
            rows));
    }
}
