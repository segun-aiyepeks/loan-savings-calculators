using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Domain.Calculators.Strategies;

/// <summary>
/// Lump-sum Fixed Deposit strategy supporting monthly compounding or At-Maturity simple-interest payout
/// with monthly accrual tracking rows per ADR-08 and optional 10% Withholding Tax.
/// </summary>
public sealed class FixedDepositSavingsStrategy : ISavingsCalculatorStrategy
{
    public SavingsMode Mode => SavingsMode.FixedDeposit;

    public string DisplayName => "Fixed Deposit (Lump Sum)";

    public DomainRuleResult<SavingsCalculationSummary> Calculate(SavingsRequest request)
    {
        if (request.Mode != Mode)
        {
            return DomainRuleResult<SavingsCalculationSummary>.Failure(
                DomainFailureKind.InvalidState,
                "FixedDepositSavingsStrategy only handles FixedDeposit requests.");
        }

        DomainRuleResult validation = request.Validate();
        if (!validation.IsSuccess)
        {
            return DomainRuleResult<SavingsCalculationSummary>.Failure(validation.FailureKind, validation.ErrorMessage!);
        }

        decimal monthlyRate = (request.AnnualInterestRatePercent / 100m) / 12m;
        var rows = new List<SavingsScheduleRow>(request.TenorMonths);

        long balance = request.InitialDepositKobo;
        long totalGross = 0L;
        long totalWht = 0L;

        if (request.Compounding == CompoundingFrequency.AtMaturity)
        {
            long exactTermGross = MoneyMath.RoundAwayFromZero(
                request.InitialDepositKobo * (request.AnnualInterestRatePercent / 100m) * (request.TenorMonths / 12m));

            long cumulativeGross = 0L;
            long cumulativeWht = 0L;

            for (int period = 1; period <= request.TenorMonths; period++)
            {
                bool isFinal = period == request.TenorMonths;
                long gross = isFinal
                    ? exactTermGross - cumulativeGross
                    : MoneyMath.RoundAwayFromZero(request.InitialDepositKobo * monthlyRate);

                long wht = request.ApplyWithholdingTax
                    ? MoneyMath.RoundAwayFromZero(gross * MoneyMath.WithholdingTaxRate)
                    : 0L;
                long net = gross - wht;

                cumulativeGross += gross;
                cumulativeWht += wht;

                long closing = isFinal
                    ? request.InitialDepositKobo + (cumulativeGross - cumulativeWht)
                    : request.InitialDepositKobo;

                rows.Add(new SavingsScheduleRow(
                    period,
                    balance,
                    0L,
                    gross,
                    wht,
                    net,
                    closing,
                    isFinal ? "Credited at Maturity" : "Accrued"));

                balance = closing;
            }

            totalGross = cumulativeGross;
            totalWht = cumulativeWht;
        }
        else
        {
            for (int period = 1; period <= request.TenorMonths; period++)
            {
                long opening = balance;
                long gross = MoneyMath.RoundAwayFromZero(opening * monthlyRate);
                long wht = request.ApplyWithholdingTax
                    ? MoneyMath.RoundAwayFromZero(gross * MoneyMath.WithholdingTaxRate)
                    : 0L;
                long net = gross - wht;
                long closing = opening + net;

                totalGross += gross;
                totalWht += wht;
                balance = closing;

                rows.Add(new SavingsScheduleRow(
                    period,
                    opening,
                    0L,
                    gross,
                    wht,
                    net,
                    closing,
                    "Compounded"));
            }
        }

        long totalNet = totalGross - totalWht;

        return DomainRuleResult<SavingsCalculationSummary>.Success(new SavingsCalculationSummary(
            Mode,
            request.Compounding,
            request.ApplyWithholdingTax,
            request.InitialDepositKobo,
            0L,
            request.AnnualInterestRatePercent,
            request.TenorMonths,
            request.InitialDepositKobo,
            totalGross,
            totalWht,
            totalNet,
            request.InitialDepositKobo + totalNet,
            rows));
    }
}
