using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Enums;
using NairaPlan.Domain.ValueObjects;

namespace NairaPlan.Web.ViewModels;

/// <summary>
/// Strict MVVM ViewModel coordinating NairaPlan Loan & Savings calculators and persisted quote comparison.
/// Holds no DbContext or UI component references.
/// </summary>
public partial class NairaPlanWorkspaceViewModel : ObservableObject
{
    private const string UnexpectedErrorMessage =
        "An unexpected error occurred while updating your quotes. Please try again.";

    private readonly ICalculatorService _calculatorService;
    private readonly ISavedScenarioService _scenarioService;
    private readonly ILogger<NairaPlanWorkspaceViewModel>? _logger;

    public NairaPlanWorkspaceViewModel(
        ICalculatorService calculatorService,
        ISavedScenarioService scenarioService,
        ILogger<NairaPlanWorkspaceViewModel>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(calculatorService);
        ArgumentNullException.ThrowIfNull(scenarioService);

        _calculatorService = calculatorService;
        _scenarioService = scenarioService;
        _logger = logger;

        RecalculateLoan();
        RecalculateSavings();
    }

    [ObservableProperty]
    private NairaPlanTab _activeTab = NairaPlanTab.LoanCalculator;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _feedbackMessage;

    [ObservableProperty]
    private NairaPlanFeedbackSeverity _feedbackSeverity = NairaPlanFeedbackSeverity.Info;

    [ObservableProperty]
    private bool _isMobileParamsOpen;

    // ---------------- Loan Calculator State ----------------

    [ObservableProperty]
    private decimal _loanPrincipalNaira = 2_000_000m;

    [ObservableProperty]
    private decimal _loanRatePercent = 24.00m;

    [ObservableProperty]
    private int _loanTenorMonths = 12;

    [ObservableProperty]
    private LoanCalculationMethod _selectedLoanMethod = LoanCalculationMethod.ReducingBalance;

    [ObservableProperty]
    private bool _showLoanQuickCompare = true;

    [ObservableProperty]
    private string _loanQuoteName = "Commercial Salary Loan Quote";

    [ObservableProperty]
    private Guid? _editingLoanId;

    [ObservableProperty]
    private string? _editingLoanCode;

    [ObservableProperty]
    private LoanCalculationSummary? _loanSummary;

    [ObservableProperty]
    private LoanComparisonSummary? _loanQuickComparison;

    [ObservableProperty]
    private string? _loanValidationError;

    // ---------------- Savings Calculator State ----------------

    [ObservableProperty]
    private SavingsMode _selectedSavingsMode = SavingsMode.RecurringTarget;

    [ObservableProperty]
    private decimal _savingsInitialNaira = 200_000m;

    [ObservableProperty]
    private decimal _savingsMonthlyNaira = 120_000m;

    [ObservableProperty]
    private decimal _savingsRatePercent = 14.00m;

    [ObservableProperty]
    private int _savingsTenorMonths = 12;

    [ObservableProperty]
    private CompoundingFrequency _selectedCompounding = CompoundingFrequency.Monthly;

    [ObservableProperty]
    private bool _applyWithholdingTax = true;

    [ObservableProperty]
    private string _savingsQuoteName = "Target Rent Plan Quote";

    [ObservableProperty]
    private Guid? _editingSavingsId;

    [ObservableProperty]
    private string? _editingSavingsCode;

    [ObservableProperty]
    private SavingsCalculationSummary? _savingsSummary;

    [ObservableProperty]
    private string? _savingsValidationError;

    // ---------------- Saved Quotes & Comparison ----------------

    [ObservableProperty]
    private IReadOnlyList<SavedScenarioDto> _savedQuotes = [];

    [ObservableProperty]
    private string _quoteSearchText = string.Empty;

    [ObservableProperty]
    private NairaPlanQuoteFilter _quoteFilterKind = NairaPlanQuoteFilter.All;

    [ObservableProperty]
    private Guid? _compareLeftId;

    [ObservableProperty]
    private Guid? _compareRightId;

    [ObservableProperty]
    private SavedQuoteComparisonDto? _activeComparison;

    [ObservableProperty]
    private bool _isCompareModalOpen;

    public string MobileLoanParamsSummary =>
        LoanSummary is null
            ? "Adjust loan inputs"
            : $"{FormatNaira(LoanSummary.PrincipalKobo)} · {LoanRatePercent:0.##}% · {LoanTenorMonths}m · {(SelectedLoanMethod == LoanCalculationMethod.ReducingBalance ? "Reducing" : "Flat")}";

    public string MobileSavingsParamsSummary =>
        SavingsSummary is null
            ? "Adjust savings inputs"
            : $"{(SelectedSavingsMode == SavingsMode.FixedDeposit ? "Fixed Deposit" : "Recurring")} · {(SelectedSavingsMode == SavingsMode.FixedDeposit ? FormatNaira(SavingsSummary.InitialDepositKobo) : FormatNaira(SavingsSummary.MonthlyContributionKobo) + "/mo")} · {SavingsRatePercent:0.##}% · {SavingsTenorMonths}m";

    public IReadOnlyList<SavedScenarioDto> FilteredQuotes
    {
        get
        {
            IEnumerable<SavedScenarioDto> query = SavedQuotes;

            if (QuoteFilterKind == NairaPlanQuoteFilter.Loans)
            {
                query = query.Where(q => q.Kind == SavedScenarioKind.Loan);
            }
            else if (QuoteFilterKind == NairaPlanQuoteFilter.Savings)
            {
                query = query.Where(q => q.Kind == SavedScenarioKind.Savings);
            }

            if (!string.IsNullOrWhiteSpace(QuoteSearchText))
            {
                string term = QuoteSearchText.Trim();
                query = query.Where(q =>
                    q.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    q.ScenarioCode.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return query.ToList();
        }
    }

    public int SelectedCompareCount =>
        (CompareLeftId.HasValue ? 1 : 0) + (CompareRightId.HasValue ? 1 : 0);

    public static string FormatNaira(long kobo) => MoneyMath.FormatNaira(kobo);

    public bool IsSelectedForCompare(Guid id) => CompareLeftId == id || CompareRightId == id;

    public void SelectTab(NairaPlanTab tab)
    {
        ActiveTab = tab;
        IsMobileParamsOpen = false;
    }

    public void DismissFeedback() => FeedbackMessage = null;

    partial void OnLoanPrincipalNairaChanged(decimal value) => RecalculateLoan();
    partial void OnLoanRatePercentChanged(decimal value) => RecalculateLoan();
    partial void OnLoanTenorMonthsChanged(int value) => RecalculateLoan();
    partial void OnSelectedLoanMethodChanged(LoanCalculationMethod value) => RecalculateLoan();

    partial void OnSelectedSavingsModeChanged(SavingsMode value)
    {
        if (value == SavingsMode.RecurringTarget)
        {
            SelectedCompounding = CompoundingFrequency.Monthly;
        }
        else if (SavingsInitialNaira <= 0m)
        {
            SavingsInitialNaira = 1_000_000m;
        }

        RecalculateSavings();
    }

    partial void OnSavingsInitialNairaChanged(decimal value) => RecalculateSavings();
    partial void OnSavingsMonthlyNairaChanged(decimal value) => RecalculateSavings();
    partial void OnSavingsRatePercentChanged(decimal value) => RecalculateSavings();
    partial void OnSavingsTenorMonthsChanged(int value) => RecalculateSavings();
    partial void OnSelectedCompoundingChanged(CompoundingFrequency value) => RecalculateSavings();
    partial void OnApplyWithholdingTaxChanged(bool value) => RecalculateSavings();

    partial void OnQuoteSearchTextChanged(string value) => OnPropertyChanged(nameof(FilteredQuotes));
    partial void OnQuoteFilterKindChanged(NairaPlanQuoteFilter value) => OnPropertyChanged(nameof(FilteredQuotes));

    public async Task LoadWorkspaceAsync(CancellationToken cancellationToken = default)
    {
        IsLoading = true;
        try
        {
            await RefreshSavedQuotesCoreAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to load saved quotes workspace.");
            SetFeedback(UnexpectedErrorMessage, NairaPlanFeedbackSeverity.Error);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void OpenMobileParams() => IsMobileParamsOpen = true;

    [RelayCommand]
    private void CloseMobileParams() => IsMobileParamsOpen = false;

    [RelayCommand]
    private void SetLoanMethod(LoanCalculationMethod method) => SelectedLoanMethod = method;

    [RelayCommand]
    private void SetSavingsMode(SavingsMode mode) => SelectedSavingsMode = mode;

    [RelayCommand]
    private void SetCompoundingMode(CompoundingFrequency mode)
    {
        if (SelectedSavingsMode == SavingsMode.RecurringTarget && mode == CompoundingFrequency.AtMaturity)
        {
            SetFeedback("Recurring Target savings uses monthly compounding.", NairaPlanFeedbackSeverity.Warning);
            SelectedCompounding = CompoundingFrequency.Monthly;
            return;
        }

        SelectedCompounding = mode;
    }

    [RelayCommand]
    private void SetQuoteFilter(NairaPlanQuoteFilter filter) => QuoteFilterKind = filter;

    [RelayCommand]
    private void StartNewLoanQuote()
    {
        EditingLoanId = null;
        EditingLoanCode = null;
        LoanQuoteName = string.Empty;
        SetFeedback("Ready to save a new loan quote.", NairaPlanFeedbackSeverity.Info);
    }

    [RelayCommand]
    private void StartNewSavingsQuote()
    {
        EditingSavingsId = null;
        EditingSavingsCode = null;
        SavingsQuoteName = string.Empty;
        SetFeedback("Ready to save a new savings quote.", NairaPlanFeedbackSeverity.Info);
    }

    [RelayCommand]
    private async Task SaveLoanQuoteAsync()
    {
        if (IsBusy)
        {
            return;
        }

        RecalculateLoan();
        if (!string.IsNullOrWhiteSpace(LoanValidationError) || LoanSummary is null)
        {
            SetFeedback(LoanValidationError ?? "Fix loan input errors before saving.", NairaPlanFeedbackSeverity.Warning);
            return;
        }

        IsBusy = true;
        try
        {
            bool wasUpdate = EditingLoanId.HasValue;
            var input = new SaveLoanQuoteInput(
                EditingLoanId,
                LoanQuoteName,
                new LoanCalculationInput(LoanPrincipalNaira, LoanRatePercent, LoanTenorMonths, SelectedLoanMethod));

            CalculationResult<SavedScenarioDto> result = await _scenarioService.SaveLoanQuoteAsync(input);
            if (!result.IsSuccess || result.Value is null)
            {
                SetFeedback(result.ErrorMessage ?? "Could not save loan quote.", MapSeverity(result.FailureKind));
                return;
            }

            EditingLoanId = result.Value.Id;
            EditingLoanCode = result.Value.ScenarioCode;
            IsMobileParamsOpen = false;
            await RefreshSavedQuotesCoreAsync();

            SetFeedback(
                wasUpdate
                    ? $"Updated {result.Value.ScenarioCode} ({result.Value.Name})."
                    : $"Saved new loan quote {result.Value.ScenarioCode} ({result.Value.Name}).",
                NairaPlanFeedbackSeverity.Info);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Unexpected error saving loan quote.");
            SetFeedback(UnexpectedErrorMessage, NairaPlanFeedbackSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveSavingsQuoteAsync()
    {
        if (IsBusy)
        {
            return;
        }

        RecalculateSavings();
        if (!string.IsNullOrWhiteSpace(SavingsValidationError) || SavingsSummary is null)
        {
            SetFeedback(SavingsValidationError ?? "Fix savings input errors before saving.", NairaPlanFeedbackSeverity.Warning);
            return;
        }

        IsBusy = true;
        try
        {
            bool wasUpdate = EditingSavingsId.HasValue;
            var input = new SaveSavingsQuoteInput(
                EditingSavingsId,
                SavingsQuoteName,
                new SavingsCalculationInput(
                    SelectedSavingsMode,
                    SelectedCompounding,
                    ApplyWithholdingTax,
                    SavingsInitialNaira,
                    SavingsMonthlyNaira,
                    SavingsRatePercent,
                    SavingsTenorMonths));

            CalculationResult<SavedScenarioDto> result = await _scenarioService.SaveSavingsQuoteAsync(input);
            if (!result.IsSuccess || result.Value is null)
            {
                SetFeedback(result.ErrorMessage ?? "Could not save savings quote.", MapSeverity(result.FailureKind));
                return;
            }

            EditingSavingsId = result.Value.Id;
            EditingSavingsCode = result.Value.ScenarioCode;
            IsMobileParamsOpen = false;
            await RefreshSavedQuotesCoreAsync();

            SetFeedback(
                wasUpdate
                    ? $"Updated {result.Value.ScenarioCode} ({result.Value.Name})."
                    : $"Saved new savings quote {result.Value.ScenarioCode} ({result.Value.Name}).",
                NairaPlanFeedbackSeverity.Info);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Unexpected error saving savings quote.");
            SetFeedback(UnexpectedErrorMessage, NairaPlanFeedbackSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void LoadQuote(SavedScenarioDto scenario)
    {
        if (scenario.Kind == SavedScenarioKind.Loan)
        {
            EditingLoanId = scenario.Id;
            EditingLoanCode = scenario.ScenarioCode;
            LoanQuoteName = scenario.Name;
            LoanPrincipalNaira = scenario.PrincipalOrInitialKobo / 100m;
            LoanRatePercent = scenario.AnnualRatePercent;
            LoanTenorMonths = scenario.TenorMonths;
            SelectedLoanMethod = scenario.LoanMethod ?? LoanCalculationMethod.ReducingBalance;
            ActiveTab = NairaPlanTab.LoanCalculator;
            IsMobileParamsOpen = false;
            SetFeedback($"Loaded {scenario.ScenarioCode} for editing.", NairaPlanFeedbackSeverity.Info);
            return;
        }

        EditingSavingsId = scenario.Id;
        EditingSavingsCode = scenario.ScenarioCode;
        SavingsQuoteName = scenario.Name;
        SelectedSavingsMode = scenario.SavingsMode ?? SavingsMode.RecurringTarget;
        SelectedCompounding = scenario.Compounding ?? CompoundingFrequency.Monthly;
        ApplyWithholdingTax = scenario.ApplyWithholdingTax;
        SavingsInitialNaira = scenario.PrincipalOrInitialKobo / 100m;
        SavingsMonthlyNaira = scenario.MonthlyContributionKobo / 100m;
        SavingsRatePercent = scenario.AnnualRatePercent;
        SavingsTenorMonths = scenario.TenorMonths;
        ActiveTab = NairaPlanTab.SavingsCalculator;
        IsMobileParamsOpen = false;
        SetFeedback($"Loaded {scenario.ScenarioCode} for editing.", NairaPlanFeedbackSeverity.Info);
    }

    [RelayCommand]
    private async Task DeleteQuoteAsync(Guid id)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            SavedScenarioDto? existing = SavedQuotes.FirstOrDefault(q => q.Id == id);
            CalculationResult result = await _scenarioService.DeleteAsync(id);
            if (!result.IsSuccess)
            {
                SetFeedback(result.ErrorMessage ?? "Saved quote could not be deleted.", MapSeverity(result.FailureKind));
                return;
            }

            if (EditingLoanId == id)
            {
                EditingLoanId = null;
                EditingLoanCode = null;
            }

            if (EditingSavingsId == id)
            {
                EditingSavingsId = null;
                EditingSavingsCode = null;
            }

            if (CompareLeftId == id)
            {
                CompareLeftId = CompareRightId;
                CompareRightId = null;
            }
            else if (CompareRightId == id)
            {
                CompareRightId = null;
            }

            if (SelectedCompareCount < 2)
            {
                IsCompareModalOpen = false;
                ActiveComparison = null;
            }

            await RefreshSavedQuotesCoreAsync();
            OnPropertyChanged(nameof(SelectedCompareCount));
            SetFeedback(
                existing is not null ? $"Deleted {existing.ScenarioCode} ({existing.Name})." : "Deleted quote.",
                NairaPlanFeedbackSeverity.Info);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Unexpected error deleting quote {QuoteId}.", id);
            SetFeedback(UnexpectedErrorMessage, NairaPlanFeedbackSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ToggleCompareSelection(SavedScenarioDto scenario)
    {
        if (CompareLeftId == scenario.Id)
        {
            CompareLeftId = CompareRightId;
            CompareRightId = null;
            OnPropertyChanged(nameof(SelectedCompareCount));
            return;
        }

        if (CompareRightId == scenario.Id)
        {
            CompareRightId = null;
            OnPropertyChanged(nameof(SelectedCompareCount));
            return;
        }

        if (!CompareLeftId.HasValue)
        {
            CompareLeftId = scenario.Id;
            OnPropertyChanged(nameof(SelectedCompareCount));
            return;
        }

        SavedScenarioDto? first = SavedQuotes.FirstOrDefault(s => s.Id == CompareLeftId.Value);
        if (first is not null && first.Kind != scenario.Kind)
        {
            SetFeedback("Pick two quotes of the same type (2 Loans or 2 Savings) to compare.", NairaPlanFeedbackSeverity.Warning);
            return;
        }

        if (!CompareRightId.HasValue)
        {
            CompareRightId = scenario.Id;
        }
        else
        {
            CompareLeftId = CompareRightId;
            CompareRightId = scenario.Id;
        }

        OnPropertyChanged(nameof(SelectedCompareCount));
    }

    [RelayCommand]
    private async Task OpenCompareModalAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!CompareLeftId.HasValue || !CompareRightId.HasValue)
        {
            SetFeedback("Select 2 saved quotes of the same type to compare.", NairaPlanFeedbackSeverity.Warning);
            return;
        }

        IsBusy = true;
        try
        {
            CalculationResult<SavedQuoteComparisonDto> result =
                await _scenarioService.CompareQuotesAsync(CompareLeftId.Value, CompareRightId.Value);

            if (!result.IsSuccess || result.Value is null)
            {
                SetFeedback(result.ErrorMessage ?? "Could not compare selected quotes.", MapSeverity(result.FailureKind));
                return;
            }

            ActiveComparison = result.Value;
            IsCompareModalOpen = true;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Unexpected error comparing saved quotes.");
            SetFeedback(UnexpectedErrorMessage, NairaPlanFeedbackSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CloseCompareModal()
    {
        IsCompareModalOpen = false;
        ActiveComparison = null;
    }

    [RelayCommand]
    private void ClearCompareSelection()
    {
        CompareLeftId = null;
        CompareRightId = null;
        ActiveComparison = null;
        IsCompareModalOpen = false;
        OnPropertyChanged(nameof(SelectedCompareCount));
    }

    private void RecalculateLoan()
    {
        CalculationResult<LoanCalculationSummary> calc = _calculatorService.CalculateLoan(
            new LoanCalculationInput(LoanPrincipalNaira, LoanRatePercent, LoanTenorMonths, SelectedLoanMethod));

        if (!calc.IsSuccess)
        {
            LoanValidationError = calc.ErrorMessage;
            LoanSummary = null;
            LoanQuickComparison = null;
            OnPropertyChanged(nameof(MobileLoanParamsSummary));
            return;
        }

        LoanValidationError = null;
        LoanSummary = calc.Value;
        CalculationResult<LoanComparisonSummary> cmp = _calculatorService.CompareLoanMethods(
            LoanPrincipalNaira, LoanRatePercent, LoanTenorMonths);
        LoanQuickComparison = cmp.IsSuccess ? cmp.Value : null;
        OnPropertyChanged(nameof(MobileLoanParamsSummary));
    }

    private void RecalculateSavings()
    {
        CalculationResult<SavingsCalculationSummary> calc = _calculatorService.CalculateSavings(
            new SavingsCalculationInput(
                SelectedSavingsMode,
                SelectedCompounding,
                ApplyWithholdingTax,
                SavingsInitialNaira,
                SavingsMonthlyNaira,
                SavingsRatePercent,
                SavingsTenorMonths));

        if (!calc.IsSuccess)
        {
            SavingsValidationError = calc.ErrorMessage;
            SavingsSummary = null;
            OnPropertyChanged(nameof(MobileSavingsParamsSummary));
            return;
        }

        SavingsValidationError = null;
        SavingsSummary = calc.Value;
        OnPropertyChanged(nameof(MobileSavingsParamsSummary));
    }

    private async Task RefreshSavedQuotesCoreAsync(CancellationToken cancellationToken = default)
    {
        SavedQuotes = await _scenarioService.ListAsync(cancellationToken);
        OnPropertyChanged(nameof(FilteredQuotes));
    }

    private void SetFeedback(string message, NairaPlanFeedbackSeverity severity)
    {
        FeedbackMessage = message;
        FeedbackSeverity = severity;
    }

    private static NairaPlanFeedbackSeverity MapSeverity(CalculationFailureKind kind) => kind switch
    {
        CalculationFailureKind.Validation => NairaPlanFeedbackSeverity.Warning,
        CalculationFailureKind.InvalidState => NairaPlanFeedbackSeverity.Warning,
        CalculationFailureKind.NotFound => NairaPlanFeedbackSeverity.Warning,
        _ => NairaPlanFeedbackSeverity.Error
    };
}
