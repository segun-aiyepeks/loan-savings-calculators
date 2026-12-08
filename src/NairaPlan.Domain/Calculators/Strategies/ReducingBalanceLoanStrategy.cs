using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Domain.Calculators.Strategies;

/// <summary>
/// Standard reducing-balance amortizing loan calculation using exact decimal compounding
/// and final-installment kobo residual absorption so the closing balance always reaches ₦0.00.
/// </summary>
public sealed class ReducingBalanceLoanStrategy : ILoanCalculatorStrategy
{
    public LoanCalculationMethod Method => LoanCalculationMethod.ReducingBalance;

    public string DisplayName => "Reducing Balance (Amortizing)";

    public DomainRuleResult<LoanCalculationSummary> Calculate(LoanRequest request)
    {
        DomainRuleResult validation = request.Validate();
        if (!validation.IsSuccess)
        {
            return DomainRuleResult<LoanCalculationSummary>.Failure(validation.FailureKind, validation.ErrorMessage!);
        }

        var schedule = new List<LoanScheduleRow>(request.TenorMonths);
        decimal monthlyRate = (request.AnnualInterestRatePercent / 100m) / 12m;

        long standardPayment = monthlyRate == 0m
            ? MoneyMath.RoundAwayFromZero(request.PrincipalKobo / (decimal)request.TenorMonths)
            : ComputeReducingEmiKobo(request.PrincipalKobo, monthlyRate, request.TenorMonths);

        long remaining = request.PrincipalKobo;
        long totalInterest = 0L;

        for (int period = 1; period <= request.TenorMonths; period++)
        {
            long opening = remaining;
            long interest = monthlyRate == 0m ? 0L : MoneyMath.RoundAwayFromZero(opening * monthlyRate);
            bool isFinal = period == request.TenorMonths;

            long principalPaid = isFinal
                ? opening
                : Math.Min(opening, Math.Max(0L, standardPayment - interest));

            long totalPayment = principalPaid + interest;
            long closing = opening - principalPaid;

            schedule.Add(new LoanScheduleRow(period, opening, principalPaid, interest, totalPayment, closing));
            remaining = closing;
            totalInterest += interest;
        }

        decimal effectiveAnnualRate = request.AnnualInterestRatePercent == 0m
            ? 0m
            : Math.Round((MoneyMath.PowDecimal(1m + monthlyRate, 12) - 1m) * 100m, 2, MidpointRounding.AwayFromZero);

        return DomainRuleResult<LoanCalculationSummary>.Success(new LoanCalculationSummary(
            Method,
            request.PrincipalKobo,
            request.AnnualInterestRatePercent,
            request.TenorMonths,
            schedule[0].TotalPaymentKobo,
            totalInterest,
            request.PrincipalKobo + totalInterest,
            effectiveAnnualRate,
            schedule));
    }

    private static long ComputeReducingEmiKobo(long principalKobo, decimal monthlyRate, int tenorMonths)
    {
        decimal factor = MoneyMath.PowDecimal(1m + monthlyRate, tenorMonths);
        decimal emi = principalKobo * ((monthlyRate * factor) / (factor - 1m));
        return MoneyMath.RoundAwayFromZero(emi);
    }
}
