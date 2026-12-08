using Microsoft.Extensions.DependencyInjection;
using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Enums;

namespace NairaPlan.Tests.Application;

public sealed class CalculatorAndScenarioServicesTests
{
    [Fact]
    public async Task CompareLoanMethods_ShowsReducingBalanceInterestSavings()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAndSeedAsync();
        await using AsyncServiceScope scope = harness.CreateScope();
        ICalculatorService calc = scope.ServiceProvider.GetRequiredService<ICalculatorService>();

        CalculationResult<LoanComparisonSummary> result = calc.CompareLoanMethods(2_000_000m, 24.00m, 12);

        Assert.True(result.IsSuccess);
        LoanComparisonSummary cmp = result.Value!;
        Assert.True(cmp.TotalInterestSavedKobo > 0L);
        Assert.Equal(cmp.FlatRate.TotalInterestKobo - cmp.ReducingBalance.TotalInterestKobo, cmp.TotalInterestSavedKobo);
    }

    [Fact]
    public async Task SaveLoanQuoteAsync_CreatesNewAndOverwritesExistingInPlace()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAndSeedAsync();
        await using AsyncServiceScope scope = harness.CreateScope();
        ISavedScenarioService scenarios = scope.ServiceProvider.GetRequiredService<ISavedScenarioService>();

        CalculationResult<SavedScenarioDto> created = await scenarios.SaveLoanQuoteAsync(new SaveLoanQuoteInput(
            null,
            "SME Working Capital",
            new LoanCalculationInput(5_000_000m, 22m, 18, LoanCalculationMethod.ReducingBalance)));

        Assert.True(created.IsSuccess);
        Assert.Equal("CALC-0005", created.Value!.ScenarioCode);

        CalculationResult<SavedScenarioDto> updated = await scenarios.SaveLoanQuoteAsync(new SaveLoanQuoteInput(
            created.Value.Id,
            "SME Working Capital (Negotiated)",
            new LoanCalculationInput(5_000_000m, 19.5m, 18, LoanCalculationMethod.ReducingBalance)));

        Assert.True(updated.IsSuccess);
        Assert.Equal(created.Value.Id, updated.Value!.Id);
        Assert.Equal("CALC-0005", updated.Value.ScenarioCode);
        Assert.Equal("SME Working Capital (Negotiated)", updated.Value.Name);
        Assert.Equal(19.5m, updated.Value.AnnualRatePercent);
        Assert.True(updated.Value.FinalAmountKobo < created.Value.FinalAmountKobo);
    }

    [Fact]
    public async Task CompareQuotesAsync_SupportsSameTypeAndRejectsMixedLoanVsSavings()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAndSeedAsync();
        await using AsyncServiceScope scope = harness.CreateScope();
        ISavedScenarioService scenarios = scope.ServiceProvider.GetRequiredService<ISavedScenarioService>();

        IReadOnlyList<SavedScenarioDto> list = await scenarios.ListAsync();
        SavedScenarioDto loan1 = list.First(s => s.ScenarioCode == "CALC-0001");
        SavedScenarioDto loan2 = list.First(s => s.ScenarioCode == "CALC-0002");
        SavedScenarioDto sav1 = list.First(s => s.ScenarioCode == "CALC-0003");
        SavedScenarioDto sav2 = list.First(s => s.ScenarioCode == "CALC-0004");

        CalculationResult<SavedQuoteComparisonDto> loanCmp = await scenarios.CompareQuotesAsync(loan1.Id, loan2.Id);
        Assert.True(loanCmp.IsSuccess);
        Assert.Equal(SavedScenarioKind.Loan, loanCmp.Value!.Kind);
        Assert.NotNull(loanCmp.Value.LeftLoan);
        Assert.NotNull(loanCmp.Value.RightLoan);

        CalculationResult<SavedQuoteComparisonDto> savCmp = await scenarios.CompareQuotesAsync(sav1.Id, sav2.Id);
        Assert.True(savCmp.IsSuccess);
        Assert.Equal(SavedScenarioKind.Savings, savCmp.Value!.Kind);
        Assert.NotNull(savCmp.Value.LeftSavings);
        Assert.NotNull(savCmp.Value.RightSavings);

        CalculationResult<SavedQuoteComparisonDto> mixed = await scenarios.CompareQuotesAsync(loan1.Id, sav1.Id);
        Assert.False(mixed.IsSuccess);
        Assert.Equal(CalculationFailureKind.Validation, mixed.FailureKind);

        CalculationResult<SavedQuoteComparisonDto> sameId = await scenarios.CompareQuotesAsync(loan1.Id, loan1.Id);
        Assert.False(sameId.IsSuccess);
        Assert.Equal(CalculationFailureKind.Validation, sameId.FailureKind);
    }

    [Fact]
    public async Task DeleteAsync_RemovesQuoteAndReturnsNotFoundOnRepeat()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAndSeedAsync();
        await using AsyncServiceScope scope = harness.CreateScope();
        ISavedScenarioService scenarios = scope.ServiceProvider.GetRequiredService<ISavedScenarioService>();

        IReadOnlyList<SavedScenarioDto> list = await scenarios.ListAsync();
        Guid targetId = list[0].Id;

        CalculationResult firstDelete = await scenarios.DeleteAsync(targetId);
        Assert.True(firstDelete.IsSuccess);

        CalculationResult secondDelete = await scenarios.DeleteAsync(targetId);
        Assert.False(secondDelete.IsSuccess);
        Assert.Equal(CalculationFailureKind.NotFound, secondDelete.FailureKind);
    }
}
