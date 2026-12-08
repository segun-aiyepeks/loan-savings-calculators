using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Domain.Calculators.Strategies;

/// <summary>
/// Flat-rate retail/MFB loan calculation charging interest on original principal,
/// absorbing kobo rounding drift on both principal and interest in the final installment.
/// </summary>
public sealed class FlatRateLoanStrategy : ILoanCalculatorStrategy
{
    public LoanCalculationMethod Method => LoanCalculationMethod.FlatRate;

    public string DisplayName => "Flat Rate";

    public DomainRuleResult<LoanCalculationSummary> Calculate(LoanRequest request)
    {
        DomainRuleResult validation = request.Validate();
        if (!validation.IsSuccess)
        {
            return DomainRuleResult<LoanCalculationSummary>.Failure(validation.FailureKind, validation.ErrorMessage!);
        }

        var schedule = new List<LoanScheduleRow>(request.TenorMonths);
        long expectedTotalInterest = MoneyMath.RoundAwayFromZero(
            request.PrincipalKobo * (request.AnnualInterestRatePercent / 100m) * (request.TenorMonths / 12m));

        long monthlyPrincipal = MoneyMath.RoundAwayFromZero(request.PrincipalKobo / (decimal)request.TenorMonths);
        long monthlyInterest = MoneyMath.RoundAwayFromZero(expectedTotalInterest / (decimal)request.TenorMonths);

        long remaining = request.PrincipalKobo;
        long interestPaidSoFar = 0L;

        for (int period = 1; period <= request.TenorMonths; period++)
        {
            bool isFinal = period == request.TenorMonths;
            long opening = remaining;
            long principalPaid = isFinal ? opening : Math.Min(opening, monthlyPrincipal);
            long interest = isFinal
                ? expectedTotalInterest - interestPaidSoFar
                : Math.Min(expectedTotalInterest - interestPaidSoFar, monthlyInterest);

            long totalPayment = principalPaid + interest;
            long closing = opening - principalPaid;

            schedule.Add(new LoanScheduleRow(period, opening, principalPaid, interest, totalPayment, closing));
            remaining = closing;
            interestPaidSoFar += interest;
        }

        decimal annualizedCostPercent = request.PrincipalKobo == 0L
            ? 0m
            : Math.Round(((interestPaidSoFar / (decimal)request.PrincipalKobo) * (12m / request.TenorMonths)) * 100m, 2, MidpointRounding.AwayFromZero);

        return DomainRuleResult<LoanCalculationSummary>.Success(new LoanCalculationSummary(
            Method,
            request.PrincipalKobo,
            request.AnnualInterestRatePercent,
            request.TenorMonths,
            schedule[0].TotalPaymentKobo,
            interestPaidSoFar,
            request.PrincipalKobo + interestPaidSoFar,
            annualizedCostPercent,
            schedule));
    }
}
