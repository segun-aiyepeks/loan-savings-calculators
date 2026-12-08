using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Application.Services;
using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Calculators.Strategies;
using NairaPlan.Domain.Enums;
using NairaPlan.Web.ViewModels;

namespace NairaPlan.Web.Tests.ViewModels;

public sealed class NairaPlanWorkspaceViewModelTests
{
    private static NairaPlanWorkspaceViewModel CreateViewModel(FakeScenarioService fake)
    {
        var resolver = new CalculatorStrategyResolver(
            [new ReducingBalanceLoanStrategy(), new FlatRateLoanStrategy()],
            [new RecurringSavingsStrategy(), new FixedDepositSavingsStrategy()]);
        var calcService = new CalculatorService(resolver);
        return new NairaPlanWorkspaceViewModel(calcService, fake);
    }

    [Fact]
    public async Task LoadWorkspaceAsync_PopulatesQuotesAndInitialSchedules()
    {
        var fake = new FakeScenarioService();
        fake.Seed();
        var vm = CreateViewModel(fake);

        await vm.LoadWorkspaceAsync();

        Assert.False(vm.IsLoading);
        Assert.Equal(4, vm.SavedQuotes.Count);
        Assert.NotNull(vm.LoanSummary);
        Assert.NotNull(vm.LoanQuickComparison);
        Assert.NotNull(vm.SavingsSummary);
    }

    [Fact]
    public void LoanParameterChanges_UpdateLiveSummaryQuickCompareAndValidation()
    {
        var fake = new FakeScenarioService();
        var vm = CreateViewModel(fake);

        vm.LoanPrincipalNaira = 1_000_000m;
        vm.LoanRatePercent = 18m;
        vm.LoanTenorMonths = 12;
        vm.SetLoanMethodCommand.Execute(LoanCalculationMethod.FlatRate);

        Assert.Null(vm.LoanValidationError);
        Assert.Equal(LoanCalculationMethod.FlatRate, vm.LoanSummary!.Method);
        Assert.Equal(18_000_000L, vm.LoanSummary.TotalInterestKobo);
        Assert.True(vm.LoanQuickComparison!.TotalInterestSavedKobo > 0L);

        vm.LoanPrincipalNaira = 10.123m;
        Assert.Null(vm.LoanSummary);
        Assert.False(string.IsNullOrWhiteSpace(vm.LoanValidationError));
    }

    [Fact]
    public async Task SaveLoanQuoteAsync_CreatesThenUpdatesInPlace_AndClosesMobileSheet()
    {
        var fake = new FakeScenarioService();
        fake.Seed();
        var vm = CreateViewModel(fake);
        await vm.LoadWorkspaceAsync();

        vm.OpenMobileParamsCommand.Execute(null);
        Assert.True(vm.IsMobileParamsOpen);

        vm.LoanQuoteName = "Car Acquisition Facility";
        await vm.SaveLoanQuoteCommand.ExecuteAsync(null);

        Assert.False(vm.IsMobileParamsOpen);
        Assert.Equal("CALC-0005", vm.EditingLoanCode);
        Assert.Equal(5, vm.SavedQuotes.Count);

        Guid? createdId = vm.EditingLoanId;
        vm.LoanRatePercent = 20m;
        vm.LoanQuoteName = "Car Acquisition (Revised)";
        await vm.SaveLoanQuoteCommand.ExecuteAsync(null);

        Assert.Equal(createdId, vm.EditingLoanId);
        Assert.Equal("CALC-0005", vm.EditingLoanCode);
        Assert.Equal(5, vm.SavedQuotes.Count);
        Assert.Equal("Car Acquisition (Revised)", vm.SavedQuotes.First(s => s.Id == createdId).Name);
    }

    [Fact]
    public async Task LoadQuote_PopulatesEditModeAndClosesMobileSheet()
    {
        var fake = new FakeScenarioService();
        fake.Seed();
        var vm = CreateViewModel(fake);
        await vm.LoadWorkspaceAsync();

        SavedScenarioDto fixedDeposit = vm.SavedQuotes.First(q => q.ScenarioCode == "CALC-0004");
        vm.OpenMobileParamsCommand.Execute(null);
        vm.LoadQuoteCommand.Execute(fixedDeposit);

        Assert.False(vm.IsMobileParamsOpen);
        Assert.Equal(NairaPlanTab.SavingsCalculator, vm.ActiveTab);
        Assert.Equal("CALC-0004", vm.EditingSavingsCode);
        Assert.Equal(SavingsMode.FixedDeposit, vm.SelectedSavingsMode);
        Assert.Equal(CompoundingFrequency.AtMaturity, vm.SelectedCompounding);
    }

    [Fact]
    public async Task CompareQuotes_ComparesSameTypeAndRejectsMixedLoanVsSavings()
    {
        var fake = new FakeScenarioService();
        fake.Seed();
        var vm = CreateViewModel(fake);
        await vm.LoadWorkspaceAsync();

        SavedScenarioDto loan1 = vm.SavedQuotes.First(s => s.ScenarioCode == "CALC-0001");
        SavedScenarioDto loan2 = vm.SavedQuotes.First(s => s.ScenarioCode == "CALC-0002");
        SavedScenarioDto sav1 = vm.SavedQuotes.First(s => s.ScenarioCode == "CALC-0003");

        vm.ToggleCompareSelectionCommand.Execute(loan1);
        vm.ToggleCompareSelectionCommand.Execute(sav1); // Mixed type blocked cleanly

        Assert.Equal(1, vm.SelectedCompareCount);
        Assert.Equal(NairaPlanFeedbackSeverity.Warning, vm.FeedbackSeverity);

        vm.ToggleCompareSelectionCommand.Execute(loan2);
        Assert.Equal(2, vm.SelectedCompareCount);

        await vm.OpenCompareModalCommand.ExecuteAsync(null);
        Assert.True(vm.IsCompareModalOpen);
        Assert.NotNull(vm.ActiveComparison);
        Assert.Equal(SavedScenarioKind.Loan, vm.ActiveComparison!.Kind);
    }

    [Fact]
    public async Task DeleteQuoteAsync_ResetsEditAndCompareSelection()
    {
        var fake = new FakeScenarioService();
        fake.Seed();
        var vm = CreateViewModel(fake);
        await vm.LoadWorkspaceAsync();

        SavedScenarioDto loan1 = vm.SavedQuotes.First(s => s.ScenarioCode == "CALC-0001");
        SavedScenarioDto loan2 = vm.SavedQuotes.First(s => s.ScenarioCode == "CALC-0002");
        vm.LoadQuoteCommand.Execute(loan1);
        vm.ToggleCompareSelectionCommand.Execute(loan1);
        vm.ToggleCompareSelectionCommand.Execute(loan2);

        await vm.DeleteQuoteCommand.ExecuteAsync(loan1.Id);

        Assert.Null(vm.EditingLoanId);
        Assert.Null(vm.EditingLoanCode);
        Assert.Equal(1, vm.SelectedCompareCount);
        Assert.False(vm.IsCompareModalOpen);
        Assert.Equal(3, vm.SavedQuotes.Count);
    }

    [Fact]
    public void MobileParamsSheet_TracksSummariesAndClosesOnTabSwitch()
    {
        var fake = new FakeScenarioService();
        var vm = CreateViewModel(fake);

        Assert.Contains("Reducing", vm.MobileLoanParamsSummary);
        Assert.Contains("Recurring", vm.MobileSavingsParamsSummary);

        vm.OpenMobileParamsCommand.Execute(null);
        Assert.True(vm.IsMobileParamsOpen);

        vm.SelectTab(NairaPlanTab.SavedQuotes);
        Assert.False(vm.IsMobileParamsOpen);
    }

    [Fact]
    public async Task UnexpectedServiceException_DisplaysSafeGenericErrorWithoutLeakingInternals()
    {
        var fake = new FakeScenarioService();
        fake.Seed();
        var vm = CreateViewModel(fake);
        await vm.LoadWorkspaceAsync();

        fake.ThrowOnNextCall = new InvalidOperationException("SQLite connection string Data Source=secret.db failed");
        await vm.DeleteQuoteCommand.ExecuteAsync(vm.SavedQuotes[0].Id);

        Assert.False(vm.IsBusy);
        Assert.Equal(NairaPlanFeedbackSeverity.Error, vm.FeedbackSeverity);
        Assert.DoesNotContain("secret.db", vm.FeedbackMessage!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("unexpected error", vm.FeedbackMessage!, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class FakeScenarioService : ISavedScenarioService
    {
        private readonly List<SavedScenarioDto> _items = [];
        private int _nextCode = 5;
        private readonly CalculatorService _calc = new(new CalculatorStrategyResolver(
            [new ReducingBalanceLoanStrategy(), new FlatRateLoanStrategy()],
            [new RecurringSavingsStrategy(), new FixedDepositSavingsStrategy()]));

        public Exception? ThrowOnNextCall { get; set; }

        public void Seed()
        {
            DateTime now = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);
            _items.AddRange([
                new SavedScenarioDto(Guid.NewGuid(), "CALC-0001", "Bank Loan", SavedScenarioKind.Loan, LoanCalculationMethod.ReducingBalance, null, null, false, 200_000_000L, 0L, 24m, 12, 18_911_920L, 26_943_040L, 226_943_040L, now, now),
                new SavedScenarioDto(Guid.NewGuid(), "CALC-0002", "MFB Flat Loan", SavedScenarioKind.Loan, LoanCalculationMethod.FlatRate, null, null, false, 200_000_000L, 0L, 18m, 12, 19_666_667L, 36_000_000L, 236_000_000L, now, now),
                new SavedScenarioDto(Guid.NewGuid(), "CALC-0003", "Rent Savings", SavedScenarioKind.Savings, null, SavingsMode.RecurringTarget, CompoundingFrequency.Monthly, true, 20_000_000L, 12_000_000L, 14m, 12, 12_000_000L, 9_500_000L, 173_500_000L, now, now),
                new SavedScenarioDto(Guid.NewGuid(), "CALC-0004", "Fixed Note", SavedScenarioKind.Savings, null, SavingsMode.FixedDeposit, CompoundingFrequency.AtMaturity, true, 150_000_000L, 0L, 18.5m, 12, 150_000_000L, 24_975_000L, 174_975_000L, now, now)
            ]);
        }

        private void CheckFault()
        {
            if (ThrowOnNextCall is { } ex)
            {
                ThrowOnNextCall = null;
                throw ex;
            }
        }

        public Task<IReadOnlyList<SavedScenarioDto>> ListAsync(CancellationToken cancellationToken = default)
        {
            CheckFault();
            return Task.FromResult<IReadOnlyList<SavedScenarioDto>>(_items.ToList());
        }

        public Task<CalculationResult<SavedScenarioDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            CheckFault();
            SavedScenarioDto? found = _items.FirstOrDefault(x => x.Id == id);
            return Task.FromResult(found is null
                ? CalculationResult<SavedScenarioDto>.Failure(CalculationFailureKind.NotFound, "Not found.")
                : CalculationResult<SavedScenarioDto>.Success(found));
        }

        public Task<CalculationResult<SavedScenarioDto>> SaveLoanQuoteAsync(SaveLoanQuoteInput input, CancellationToken cancellationToken = default)
        {
            CheckFault();
            var calc = _calc.CalculateLoan(input.Calculation);
            if (!calc.IsSuccess)
            {
                return Task.FromResult(CalculationResult<SavedScenarioDto>.Failure(calc.FailureKind, calc.ErrorMessage!));
            }

            if (string.IsNullOrWhiteSpace(input.Name))
            {
                return Task.FromResult(CalculationResult<SavedScenarioDto>.Failure(CalculationFailureKind.Validation, "Name is required."));
            }

            DateTime now = DateTime.UtcNow;
            LoanCalculationSummary s = calc.Value!;

            if (input.EditingScenarioId is Guid id)
            {
                int idx = _items.FindIndex(x => x.Id == id);
                if (idx < 0)
                {
                    return Task.FromResult(CalculationResult<SavedScenarioDto>.Failure(CalculationFailureKind.NotFound, "Missing quote."));
                }

                SavedScenarioDto updated = _items[idx] with
                {
                    Name = input.Name.Trim(),
                    LoanMethod = s.Method,
                    PrincipalOrInitialKobo = s.PrincipalKobo,
                    AnnualRatePercent = s.AnnualInterestRatePercent,
                    TenorMonths = s.TenorMonths,
                    HeadlineAmountKobo = s.MonthlyPaymentKobo,
                    SecondaryInterestKobo = s.TotalInterestKobo,
                    FinalAmountKobo = s.TotalRepaymentKobo,
                    UpdatedAtUtc = now
                };
                _items[idx] = updated;
                return Task.FromResult(CalculationResult<SavedScenarioDto>.Success(updated));
            }

            var created = new SavedScenarioDto(
                Guid.NewGuid(), $"CALC-{_nextCode++:0000}", input.Name.Trim(), SavedScenarioKind.Loan,
                s.Method, null, null, false, s.PrincipalKobo, 0L, s.AnnualInterestRatePercent, s.TenorMonths,
                s.MonthlyPaymentKobo, s.TotalInterestKobo, s.TotalRepaymentKobo, now, now);
            _items.Insert(0, created);
            return Task.FromResult(CalculationResult<SavedScenarioDto>.Success(created));
        }

        public Task<CalculationResult<SavedScenarioDto>> SaveSavingsQuoteAsync(SaveSavingsQuoteInput input, CancellationToken cancellationToken = default)
        {
            CheckFault();
            var calc = _calc.CalculateSavings(input.Calculation);
            if (!calc.IsSuccess)
            {
                return Task.FromResult(CalculationResult<SavedScenarioDto>.Failure(calc.FailureKind, calc.ErrorMessage!));
            }

            DateTime now = DateTime.UtcNow;
            SavingsCalculationSummary s = calc.Value!;
            var created = new SavedScenarioDto(
                Guid.NewGuid(), $"CALC-{_nextCode++:0000}", input.Name.Trim(), SavedScenarioKind.Savings,
                null, s.Mode, s.Compounding, s.ApplyWithholdingTax, s.InitialDepositKobo, s.MonthlyContributionKobo,
                s.AnnualInterestRatePercent, s.TenorMonths,
                s.Mode == SavingsMode.RecurringTarget ? s.MonthlyContributionKobo : s.InitialDepositKobo,
                s.TotalNetInterestKobo, s.FinalBalanceKobo, now, now);
            _items.Insert(0, created);
            return Task.FromResult(CalculationResult<SavedScenarioDto>.Success(created));
        }

        public Task<CalculationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            CheckFault();
            int removed = _items.RemoveAll(x => x.Id == id);
            return Task.FromResult(removed > 0
                ? CalculationResult.Success()
                : CalculationResult.Failure(CalculationFailureKind.NotFound, "Not found."));
        }

        public Task<CalculationResult<SavedQuoteComparisonDto>> CompareQuotesAsync(Guid leftId, Guid rightId, CancellationToken cancellationToken = default)
        {
            CheckFault();
            SavedScenarioDto? l = _items.FirstOrDefault(x => x.Id == leftId);
            SavedScenarioDto? r = _items.FirstOrDefault(x => x.Id == rightId);
            if (l is null || r is null)
            {
                return Task.FromResult(CalculationResult<SavedQuoteComparisonDto>.Failure(CalculationFailureKind.NotFound, "Missing."));
            }

            if (l.Kind != r.Kind)
            {
                return Task.FromResult(CalculationResult<SavedQuoteComparisonDto>.Failure(CalculationFailureKind.Validation, "Same type required."));
            }

            if (l.Kind == SavedScenarioKind.Loan)
            {
                var lc = _calc.CalculateLoan(new LoanCalculationInput(l.PrincipalOrInitialKobo / 100m, l.AnnualRatePercent, l.TenorMonths, l.LoanMethod ?? LoanCalculationMethod.ReducingBalance));
                var rc = _calc.CalculateLoan(new LoanCalculationInput(r.PrincipalOrInitialKobo / 100m, r.AnnualRatePercent, r.TenorMonths, r.LoanMethod ?? LoanCalculationMethod.ReducingBalance));
                return Task.FromResult(CalculationResult<SavedQuoteComparisonDto>.Success(
                    new SavedQuoteComparisonDto(SavedScenarioKind.Loan, l, r, lc.Value, rc.Value, null, null)));
            }

            return Task.FromResult(CalculationResult<SavedQuoteComparisonDto>.Failure(CalculationFailureKind.Validation, "Not implemented in mock."));
        }
    }
}
