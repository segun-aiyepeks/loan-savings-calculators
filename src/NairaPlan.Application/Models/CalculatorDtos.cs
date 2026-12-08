using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Entities;
using NairaPlan.Domain.Enums;

namespace NairaPlan.Application.Models;

public sealed record LoanCalculationInput(
    decimal PrincipalNaira,
    decimal AnnualRatePercent,
    int TenorMonths,
    LoanCalculationMethod Method);

public sealed record SavingsCalculationInput(
    SavingsMode Mode,
    CompoundingFrequency Compounding,
    bool ApplyWithholdingTax,
    decimal InitialDepositNaira,
    decimal MonthlyContributionNaira,
    decimal AnnualRatePercent,
    int TenorMonths);

public sealed record SaveLoanQuoteInput(
    Guid? EditingScenarioId,
    string Name,
    LoanCalculationInput Calculation);

public sealed record SaveSavingsQuoteInput(
    Guid? EditingScenarioId,
    string Name,
    SavingsCalculationInput Calculation);

public sealed record SavedScenarioDto(
    Guid Id,
    string ScenarioCode,
    string Name,
    SavedScenarioKind Kind,
    LoanCalculationMethod? LoanMethod,
    SavingsMode? SavingsMode,
    CompoundingFrequency? Compounding,
    bool ApplyWithholdingTax,
    long PrincipalOrInitialKobo,
    long MonthlyContributionKobo,
    decimal AnnualRatePercent,
    int TenorMonths,
    long HeadlineAmountKobo,
    long SecondaryInterestKobo,
    long FinalAmountKobo,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static SavedScenarioDto FromEntity(SavedScenario entity) => new(
        entity.Id,
        entity.ScenarioCode,
        entity.Name,
        entity.Kind,
        entity.LoanMethod,
        entity.SavingsMode,
        entity.Compounding,
        entity.ApplyWithholdingTax,
        entity.PrincipalOrInitialKobo,
        entity.MonthlyContributionKobo,
        entity.AnnualRatePercent,
        entity.TenorMonths,
        entity.HeadlineAmountKobo,
        entity.SecondaryInterestKobo,
        entity.FinalAmountKobo,
        entity.CreatedAtUtc,
        entity.UpdatedAtUtc);
}

public sealed record SavedQuoteComparisonDto(
    SavedScenarioKind Kind,
    SavedScenarioDto LeftScenario,
    SavedScenarioDto RightScenario,
    LoanCalculationSummary? LeftLoan,
    LoanCalculationSummary? RightLoan,
    SavingsCalculationSummary? LeftSavings,
    SavingsCalculationSummary? RightSavings);
