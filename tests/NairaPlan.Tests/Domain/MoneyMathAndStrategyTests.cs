using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Calculators.Strategies;
using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Tests.Domain;

public sealed class MoneyMathAndStrategyTests
{
    [Theory]
    [InlineData(0, 0L, true)]
    [InlineData(2450.75, 245_075L, true)]
    [InlineData(10.125, 0L, false)]
    [InlineData(-5, 0L, false)]
    [InlineData(1_000_000_001, 0L, false)]
    public void TryNairaToKobo_EnforcesBoundsAndTwoDecimalPrecision(decimal naira, long expectedKobo, bool expectedOk)
    {
        bool ok = MoneyMath.TryNairaToKobo(naira, out long kobo, out string? error);

        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedKobo, kobo);
        if (expectedOk)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.False(string.IsNullOrWhiteSpace(error));
        }
    }

    [Fact]
    public void ReducingBalanceLoanStrategy_ReconcilesAllRowsAndClosesAtZeroKobo()
    {
        var strategy = new ReducingBalanceLoanStrategy();
        var request = new LoanRequest(200_000_000L, 24.00m, 12, LoanCalculationMethod.ReducingBalance);

        DomainRuleResult<LoanCalculationSummary> result = strategy.Calculate(request);

        Assert.True(result.IsSuccess);
        LoanCalculationSummary summary = result.Value!;
        Assert.Equal(12, summary.Schedule.Count);
        Assert.Equal(0L, summary.Schedule[^1].ClosingBalanceKobo);
        Assert.Equal(request.PrincipalKobo, summary.Schedule.Sum(r => r.PrincipalPaidKobo));
        Assert.Equal(summary.TotalInterestKobo, summary.Schedule.Sum(r => r.InterestPaidKobo));
        Assert.Equal(request.PrincipalKobo + summary.TotalInterestKobo, summary.TotalRepaymentKobo);

        for (int i = 0; i < summary.Schedule.Count; i++)
        {
            LoanScheduleRow row = summary.Schedule[i];
            Assert.Equal(row.PrincipalPaidKobo + row.InterestPaidKobo, row.TotalPaymentKobo);
            Assert.Equal(row.OpeningBalanceKobo - row.PrincipalPaidKobo, row.ClosingBalanceKobo);
            if (i + 1 < summary.Schedule.Count)
            {
                Assert.Equal(row.ClosingBalanceKobo, summary.Schedule[i + 1].OpeningBalanceKobo);
            }
        }
    }

    [Fact]
    public void ReducingBalanceLoanStrategy_Supports360MonthsAndZeroPercentWithoutDrift()
    {
        var strategy = new ReducingBalanceLoanStrategy();

        var longTerm = strategy.Calculate(new LoanRequest(2_500_000_000L, 18.50m, 360, LoanCalculationMethod.ReducingBalance));
        Assert.True(longTerm.IsSuccess);
        Assert.Equal(360, longTerm.Value!.Schedule.Count);
        Assert.Equal(0L, longTerm.Value.Schedule[^1].ClosingBalanceKobo);
        Assert.Equal(2_500_000_000L, longTerm.Value.Schedule.Sum(r => r.PrincipalPaidKobo));

        var zeroPercent = strategy.Calculate(new LoanRequest(10_000L, 0m, 3, LoanCalculationMethod.ReducingBalance));
        Assert.True(zeroPercent.IsSuccess);
        Assert.Equal(0L, zeroPercent.Value!.TotalInterestKobo);
        Assert.Equal(0L, zeroPercent.Value.Schedule[^1].ClosingBalanceKobo);
        Assert.Equal(3_333L, zeroPercent.Value.Schedule[0].PrincipalPaidKobo);
        Assert.Equal(3_334L, zeroPercent.Value.Schedule[^1].PrincipalPaidKobo);
    }

    [Fact]
    public void FlatRateLoanStrategy_ChargesInterestOnOriginalPrincipalAndAbsorbsResiduals()
    {
        var strategy = new FlatRateLoanStrategy();
        var request = new LoanRequest(200_000_000L, 18.00m, 12, LoanCalculationMethod.FlatRate);

        DomainRuleResult<LoanCalculationSummary> result = strategy.Calculate(request);

        Assert.True(result.IsSuccess);
        LoanCalculationSummary summary = result.Value!;
        Assert.Equal(36_000_000L, summary.TotalInterestKobo); // 18% of ₦2,000,000 for 12 months
        Assert.Equal(236_000_000L, summary.TotalRepaymentKobo);
        Assert.Equal(0L, summary.Schedule[^1].ClosingBalanceKobo);
        Assert.Equal(200_000_000L, summary.Schedule.Sum(r => r.PrincipalPaidKobo));
        Assert.Equal(36_000_000L, summary.Schedule.Sum(r => r.InterestPaidKobo));
    }

    [Theory]
    [InlineData(0L, 12, 12, LoanCalculationMethod.ReducingBalance)]
    [InlineData(100_000L, 125, 12, LoanCalculationMethod.FlatRate)]
    [InlineData(100_000L, 15, 0, LoanCalculationMethod.ReducingBalance)]
    [InlineData(100_000L, 15, 361, LoanCalculationMethod.FlatRate)]
    public void LoanStrategy_RejectsOutOfRangeInputs(long principalKobo, decimal rate, int tenor, LoanCalculationMethod method)
    {
        ILoanCalculatorStrategy strategy = method == LoanCalculationMethod.FlatRate
            ? new FlatRateLoanStrategy()
            : new ReducingBalanceLoanStrategy();

        var result = strategy.Calculate(new LoanRequest(principalKobo, rate, tenor, method));

        Assert.False(result.IsSuccess);
        Assert.Equal(DomainFailureKind.Validation, result.FailureKind);
    }

    [Fact]
    public void RecurringSavingsStrategy_CompoundsMonthlyWithAndWithoutWht()
    {
        var strategy = new RecurringSavingsStrategy();

        var taxed = strategy.Calculate(new SavingsRequest(
            SavingsMode.RecurringTarget, CompoundingFrequency.Monthly, true,
            20_000_000L, 12_000_000L, 14.00m, 12));

        var untaxed = strategy.Calculate(new SavingsRequest(
            SavingsMode.RecurringTarget, CompoundingFrequency.Monthly, false,
            20_000_000L, 12_000_000L, 14.00m, 12));

        Assert.True(taxed.IsSuccess);
        Assert.True(untaxed.IsSuccess);

        SavingsCalculationSummary sTax = taxed.Value!;
        Assert.Equal(164_000_000L, sTax.TotalPrincipalContributedKobo);
        Assert.True(sTax.TotalWithholdingTaxKobo > 0L);
        Assert.Equal(sTax.TotalGrossInterestKobo - sTax.TotalWithholdingTaxKobo, sTax.TotalNetInterestKobo);
        Assert.Equal(sTax.TotalPrincipalContributedKobo + sTax.TotalNetInterestKobo, sTax.FinalBalanceKobo);
        Assert.True(untaxed.Value!.FinalBalanceKobo > sTax.FinalBalanceKobo);
        Assert.All(sTax.Schedule, row => Assert.Equal("Compounded", row.StatusLabel));
    }

    [Fact]
    public void FixedDepositSavingsStrategy_AtMaturityTracksMonthlyAndCreditsFinalRow()
    {
        var strategy = new FixedDepositSavingsStrategy();

        var atMaturity = strategy.Calculate(new SavingsRequest(
            SavingsMode.FixedDeposit, CompoundingFrequency.AtMaturity, true,
            150_000_000L, 0L, 18.50m, 12));

        var monthly = strategy.Calculate(new SavingsRequest(
            SavingsMode.FixedDeposit, CompoundingFrequency.Monthly, true,
            150_000_000L, 0L, 18.50m, 12));

        Assert.True(atMaturity.IsSuccess);
        Assert.True(monthly.IsSuccess);

        SavingsCalculationSummary sMat = atMaturity.Value!;
        Assert.Equal(12, sMat.Schedule.Count);
        Assert.Equal("Accrued", sMat.Schedule[0].StatusLabel);
        Assert.Equal(150_000_000L, sMat.Schedule[0].ClosingBalanceKobo);
        Assert.Equal("Credited at Maturity", sMat.Schedule[^1].StatusLabel);
        Assert.Equal(sMat.FinalBalanceKobo, sMat.Schedule[^1].ClosingBalanceKobo);
        Assert.Equal(sMat.TotalPrincipalContributedKobo + sMat.TotalNetInterestKobo, sMat.FinalBalanceKobo);

        // Monthly compounding outperforms simple At-Maturity interest at identical nominal rate.
        Assert.True(monthly.Value!.FinalBalanceKobo > sMat.FinalBalanceKobo);
    }

    [Fact]
    public void SavingsStrategies_RejectInvalidModeOrZeroContribution()
    {
        var recurring = new RecurringSavingsStrategy();
        var fixedDep = new FixedDepositSavingsStrategy();

        var noMonthly = recurring.Calculate(new SavingsRequest(
            SavingsMode.RecurringTarget, CompoundingFrequency.Monthly, false, 100_000L, 0L, 12m, 6));
        Assert.False(noMonthly.IsSuccess);

        var recurringAtMaturity = recurring.Calculate(new SavingsRequest(
            SavingsMode.RecurringTarget, CompoundingFrequency.AtMaturity, false, 100_000L, 50_000L, 12m, 6));
        Assert.False(recurringAtMaturity.IsSuccess);

        var fixedZeroPrincipal = fixedDep.Calculate(new SavingsRequest(
            SavingsMode.FixedDeposit, CompoundingFrequency.Monthly, false, 0L, 0L, 12m, 6));
        Assert.False(fixedZeroPrincipal.IsSuccess);

        var fixedWithMonthly = fixedDep.Calculate(new SavingsRequest(
            SavingsMode.FixedDeposit, CompoundingFrequency.Monthly, false, 1_000_000L, 10_000L, 12m, 6));
        Assert.False(fixedWithMonthly.IsSuccess);
    }
}
