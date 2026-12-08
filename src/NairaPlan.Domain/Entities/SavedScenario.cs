using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;

namespace NairaPlan.Domain.Entities;

/// <summary>
/// Persisted Loan or Savings calculator scenario holding validated parameters and headline kobo snapshots.
/// Schedules are reconstructed deterministically by Domain calculator strategies on load.
/// </summary>
public sealed class SavedScenario
{
    public const int MaxNameLength = 100;

    private SavedScenario()
    {
    }

    public Guid Id { get; private set; }

    public string ScenarioCode { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public SavedScenarioKind Kind { get; private set; }

    public LoanCalculationMethod? LoanMethod { get; private set; }

    public SavingsMode? SavingsMode { get; private set; }

    public CompoundingFrequency? Compounding { get; private set; }

    public bool ApplyWithholdingTax { get; private set; }

    public long PrincipalOrInitialKobo { get; private set; }

    public long MonthlyContributionKobo { get; private set; }

    public decimal AnnualRatePercent { get; private set; }

    public int TenorMonths { get; private set; }

    public long HeadlineAmountKobo { get; private set; }

    public long SecondaryInterestKobo { get; private set; }

    public long FinalAmountKobo { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public static DomainRuleResult<SavedScenario> CreateLoan(
        string scenarioCode,
        string name,
        LoanCalculationSummary summary,
        DateTime utcNow)
    {
        DomainRuleResult headerCheck = ValidateHeader(scenarioCode, name);
        if (!headerCheck.IsSuccess)
        {
            return DomainRuleResult<SavedScenario>.Failure(headerCheck.FailureKind, headerCheck.ErrorMessage!);
        }

        var scenario = new SavedScenario
        {
            Id = Guid.NewGuid(),
            ScenarioCode = scenarioCode.Trim(),
            Name = name.Trim(),
            Kind = SavedScenarioKind.Loan,
            LoanMethod = summary.Method,
            SavingsMode = null,
            Compounding = null,
            ApplyWithholdingTax = false,
            PrincipalOrInitialKobo = summary.PrincipalKobo,
            MonthlyContributionKobo = 0L,
            AnnualRatePercent = summary.AnnualInterestRatePercent,
            TenorMonths = summary.TenorMonths,
            HeadlineAmountKobo = summary.MonthlyPaymentKobo,
            SecondaryInterestKobo = summary.TotalInterestKobo,
            FinalAmountKobo = summary.TotalRepaymentKobo,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };

        return DomainRuleResult<SavedScenario>.Success(scenario);
    }

    public static DomainRuleResult<SavedScenario> CreateSavings(
        string scenarioCode,
        string name,
        SavingsCalculationSummary summary,
        DateTime utcNow)
    {
        DomainRuleResult headerCheck = ValidateHeader(scenarioCode, name);
        if (!headerCheck.IsSuccess)
        {
            return DomainRuleResult<SavedScenario>.Failure(headerCheck.FailureKind, headerCheck.ErrorMessage!);
        }

        long headline = summary.Mode == Enums.SavingsMode.RecurringTarget
            ? summary.MonthlyContributionKobo
            : summary.InitialDepositKobo;

        var scenario = new SavedScenario
        {
            Id = Guid.NewGuid(),
            ScenarioCode = scenarioCode.Trim(),
            Name = name.Trim(),
            Kind = SavedScenarioKind.Savings,
            LoanMethod = null,
            SavingsMode = summary.Mode,
            Compounding = summary.Compounding,
            ApplyWithholdingTax = summary.ApplyWithholdingTax,
            PrincipalOrInitialKobo = summary.InitialDepositKobo,
            MonthlyContributionKobo = summary.MonthlyContributionKobo,
            AnnualRatePercent = summary.AnnualInterestRatePercent,
            TenorMonths = summary.TenorMonths,
            HeadlineAmountKobo = headline,
            SecondaryInterestKobo = summary.TotalNetInterestKobo,
            FinalAmountKobo = summary.FinalBalanceKobo,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };

        return DomainRuleResult<SavedScenario>.Success(scenario);
    }

    public DomainRuleResult UpdateLoan(string name, LoanCalculationSummary summary, DateTime utcNow)
    {
        if (Kind != SavedScenarioKind.Loan)
        {
            return DomainRuleResult.Failure(
                DomainFailureKind.InvalidState,
                $"Quote {ScenarioCode} is a Savings scenario and cannot be overwritten as a Loan.");
        }

        DomainRuleResult nameCheck = ValidateName(name);
        if (!nameCheck.IsSuccess)
        {
            return nameCheck;
        }

        Name = name.Trim();
        LoanMethod = summary.Method;
        PrincipalOrInitialKobo = summary.PrincipalKobo;
        MonthlyContributionKobo = 0L;
        AnnualRatePercent = summary.AnnualInterestRatePercent;
        TenorMonths = summary.TenorMonths;
        HeadlineAmountKobo = summary.MonthlyPaymentKobo;
        SecondaryInterestKobo = summary.TotalInterestKobo;
        FinalAmountKobo = summary.TotalRepaymentKobo;
        UpdatedAtUtc = utcNow;

        return DomainRuleResult.Success();
    }

    public DomainRuleResult UpdateSavings(string name, SavingsCalculationSummary summary, DateTime utcNow)
    {
        if (Kind != SavedScenarioKind.Savings)
        {
            return DomainRuleResult.Failure(
                DomainFailureKind.InvalidState,
                $"Quote {ScenarioCode} is a Loan scenario and cannot be overwritten as Savings.");
        }

        DomainRuleResult nameCheck = ValidateName(name);
        if (!nameCheck.IsSuccess)
        {
            return nameCheck;
        }

        Name = name.Trim();
        SavingsMode = summary.Mode;
        Compounding = summary.Compounding;
        ApplyWithholdingTax = summary.ApplyWithholdingTax;
        PrincipalOrInitialKobo = summary.InitialDepositKobo;
        MonthlyContributionKobo = summary.MonthlyContributionKobo;
        AnnualRatePercent = summary.AnnualInterestRatePercent;
        TenorMonths = summary.TenorMonths;
        HeadlineAmountKobo = summary.Mode == Enums.SavingsMode.RecurringTarget
            ? summary.MonthlyContributionKobo
            : summary.InitialDepositKobo;
        SecondaryInterestKobo = summary.TotalNetInterestKobo;
        FinalAmountKobo = summary.FinalBalanceKobo;
        UpdatedAtUtc = utcNow;

        return DomainRuleResult.Success();
    }

    private static DomainRuleResult ValidateHeader(string scenarioCode, string name)
    {
        if (string.IsNullOrWhiteSpace(scenarioCode) || scenarioCode.Trim().Length > 24)
        {
            return DomainRuleResult.Failure(DomainFailureKind.Validation, "Scenario code must be between 1 and 24 characters.");
        }

        return ValidateName(name);
    }

    private static DomainRuleResult ValidateName(string name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0 || trimmed.Length > MaxNameLength)
        {
            return DomainRuleResult.Failure(
                DomainFailureKind.Validation,
                $"Quote name must be between 1 and {MaxNameLength} characters.");
        }

        return DomainRuleResult.Success();
    }
}
