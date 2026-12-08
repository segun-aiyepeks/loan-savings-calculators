using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Entities;
using NairaPlan.Domain.Enums;
using NairaPlan.Domain.Rules;

namespace NairaPlan.Application.Services;

/// <summary>
/// Application use-case service for persisting, updating in place (ADR-09), deleting,
/// and comparing saved Loan and Savings scenarios (ADR-10).
/// </summary>
public sealed class SavedScenarioService : ISavedScenarioService
{
    private readonly IScenarioRepository _repository;
    private readonly ICalculatorService _calculatorService;

    public SavedScenarioService(IScenarioRepository repository, ICalculatorService calculatorService)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(calculatorService);

        _repository = repository;
        _calculatorService = calculatorService;
    }

    public async Task<IReadOnlyList<SavedScenarioDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SavedScenario> entities = await _repository.ListAsync(cancellationToken);
        return entities.Select(SavedScenarioDto.FromEntity).ToList();
    }

    public async Task<CalculationResult<SavedScenarioDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        SavedScenario? entity = await _repository.GetByIdAsync(id, cancellationToken);
        return entity is null
            ? CalculationResult<SavedScenarioDto>.Failure(CalculationFailureKind.NotFound, "Saved quote not found.")
            : CalculationResult<SavedScenarioDto>.Success(SavedScenarioDto.FromEntity(entity));
    }

    public async Task<CalculationResult<SavedScenarioDto>> SaveLoanQuoteAsync(
        SaveLoanQuoteInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        CalculationResult<LoanCalculationSummary> calc = _calculatorService.CalculateLoan(input.Calculation);
        if (!calc.IsSuccess)
        {
            return CalculationResult<SavedScenarioDto>.Failure(calc.FailureKind, calc.ErrorMessage!);
        }

        DateTime now = DateTime.UtcNow;
        if (input.EditingScenarioId is Guid editId)
        {
            SavedScenario? existing = await _repository.GetByIdAsync(editId, cancellationToken);
            if (existing is null)
            {
                return CalculationResult<SavedScenarioDto>.Failure(
                    CalculationFailureKind.NotFound,
                    "The quote you were editing no longer exists.");
            }

            DomainRuleResult updateResult = existing.UpdateLoan(input.Name, calc.Value!, now);
            if (!updateResult.IsSuccess)
            {
                return CalculationResult<SavedScenarioDto>.Failure(
                    CalculationResult.MapFailureKind(updateResult.FailureKind),
                    updateResult.ErrorMessage!);
            }

            await _repository.UpdateAsync(existing, cancellationToken);
            return CalculationResult<SavedScenarioDto>.Success(SavedScenarioDto.FromEntity(existing));
        }

        DomainRuleResult<SavedScenario> createResult = await _repository.AddWithGeneratedCodeAsync(
            code => SavedScenario.CreateLoan(code, input.Name, calc.Value!, now),
            cancellationToken);

        return createResult.IsSuccess && createResult.Value is not null
            ? CalculationResult<SavedScenarioDto>.Success(SavedScenarioDto.FromEntity(createResult.Value))
            : CalculationResult<SavedScenarioDto>.Failure(
                CalculationResult.MapFailureKind(createResult.FailureKind),
                createResult.ErrorMessage ?? "Could not save loan quote.");
    }

    public async Task<CalculationResult<SavedScenarioDto>> SaveSavingsQuoteAsync(
        SaveSavingsQuoteInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        CalculationResult<SavingsCalculationSummary> calc = _calculatorService.CalculateSavings(input.Calculation);
        if (!calc.IsSuccess)
        {
            return CalculationResult<SavedScenarioDto>.Failure(calc.FailureKind, calc.ErrorMessage!);
        }

        DateTime now = DateTime.UtcNow;
        if (input.EditingScenarioId is Guid editId)
        {
            SavedScenario? existing = await _repository.GetByIdAsync(editId, cancellationToken);
            if (existing is null)
            {
                return CalculationResult<SavedScenarioDto>.Failure(
                    CalculationFailureKind.NotFound,
                    "The quote you were editing no longer exists.");
            }

            DomainRuleResult updateResult = existing.UpdateSavings(input.Name, calc.Value!, now);
            if (!updateResult.IsSuccess)
            {
                return CalculationResult<SavedScenarioDto>.Failure(
                    CalculationResult.MapFailureKind(updateResult.FailureKind),
                    updateResult.ErrorMessage!);
            }

            await _repository.UpdateAsync(existing, cancellationToken);
            return CalculationResult<SavedScenarioDto>.Success(SavedScenarioDto.FromEntity(existing));
        }

        DomainRuleResult<SavedScenario> createResult = await _repository.AddWithGeneratedCodeAsync(
            code => SavedScenario.CreateSavings(code, input.Name, calc.Value!, now),
            cancellationToken);

        return createResult.IsSuccess && createResult.Value is not null
            ? CalculationResult<SavedScenarioDto>.Success(SavedScenarioDto.FromEntity(createResult.Value))
            : CalculationResult<SavedScenarioDto>.Failure(
                CalculationResult.MapFailureKind(createResult.FailureKind),
                createResult.ErrorMessage ?? "Could not save savings quote.");
    }

    public async Task<CalculationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        bool deleted = await _repository.DeleteAsync(id, cancellationToken);
        return deleted
            ? CalculationResult.Success()
            : CalculationResult.Failure(CalculationFailureKind.NotFound, "Saved quote not found.");
    }

    public async Task<CalculationResult<SavedQuoteComparisonDto>> CompareQuotesAsync(
        Guid leftId,
        Guid rightId,
        CancellationToken cancellationToken = default)
    {
        if (leftId == rightId)
        {
            return CalculationResult<SavedQuoteComparisonDto>.Failure(
                CalculationFailureKind.Validation,
                "Pick two distinct saved quotes to compare.");
        }

        SavedScenario? leftEntity = await _repository.GetByIdAsync(leftId, cancellationToken);
        SavedScenario? rightEntity = await _repository.GetByIdAsync(rightId, cancellationToken);
        if (leftEntity is null || rightEntity is null)
        {
            return CalculationResult<SavedQuoteComparisonDto>.Failure(
                CalculationFailureKind.NotFound,
                "One or both selected quotes no longer exist.");
        }

        if (leftEntity.Kind != rightEntity.Kind)
        {
            return CalculationResult<SavedQuoteComparisonDto>.Failure(
                CalculationFailureKind.Validation,
                "Pick two quotes of the same type (2 Loans or 2 Savings) to compare.");
        }

        SavedScenarioDto leftDto = SavedScenarioDto.FromEntity(leftEntity);
        SavedScenarioDto rightDto = SavedScenarioDto.FromEntity(rightEntity);

        if (leftEntity.Kind == SavedScenarioKind.Loan)
        {
            CalculationResult<LoanCalculationSummary> lCalc = _calculatorService.CalculateLoan(new LoanCalculationInput(
                leftEntity.PrincipalOrInitialKobo / 100m,
                leftEntity.AnnualRatePercent,
                leftEntity.TenorMonths,
                leftEntity.LoanMethod ?? LoanCalculationMethod.ReducingBalance));

            CalculationResult<LoanCalculationSummary> rCalc = _calculatorService.CalculateLoan(new LoanCalculationInput(
                rightEntity.PrincipalOrInitialKobo / 100m,
                rightEntity.AnnualRatePercent,
                rightEntity.TenorMonths,
                rightEntity.LoanMethod ?? LoanCalculationMethod.ReducingBalance));

            if (!lCalc.IsSuccess || !rCalc.IsSuccess)
            {
                return CalculationResult<SavedQuoteComparisonDto>.Failure(
                    CalculationFailureKind.InvalidState,
                    lCalc.ErrorMessage ?? rCalc.ErrorMessage ?? "Could not recalculate saved loan quote.");
            }

            return CalculationResult<SavedQuoteComparisonDto>.Success(new SavedQuoteComparisonDto(
                SavedScenarioKind.Loan,
                leftDto,
                rightDto,
                lCalc.Value,
                rCalc.Value,
                null,
                null));
        }

        CalculationResult<SavingsCalculationSummary> slCalc = _calculatorService.CalculateSavings(new SavingsCalculationInput(
            leftEntity.SavingsMode ?? SavingsMode.RecurringTarget,
            leftEntity.Compounding ?? CompoundingFrequency.Monthly,
            leftEntity.ApplyWithholdingTax,
            leftEntity.PrincipalOrInitialKobo / 100m,
            leftEntity.MonthlyContributionKobo / 100m,
            leftEntity.AnnualRatePercent,
            leftEntity.TenorMonths));

        CalculationResult<SavingsCalculationSummary> srCalc = _calculatorService.CalculateSavings(new SavingsCalculationInput(
            rightEntity.SavingsMode ?? SavingsMode.RecurringTarget,
            rightEntity.Compounding ?? CompoundingFrequency.Monthly,
            rightEntity.ApplyWithholdingTax,
            rightEntity.PrincipalOrInitialKobo / 100m,
            rightEntity.MonthlyContributionKobo / 100m,
            rightEntity.AnnualRatePercent,
            rightEntity.TenorMonths));

        if (!slCalc.IsSuccess || !srCalc.IsSuccess)
        {
            return CalculationResult<SavedQuoteComparisonDto>.Failure(
                CalculationFailureKind.InvalidState,
                slCalc.ErrorMessage ?? srCalc.ErrorMessage ?? "Could not recalculate saved savings quote.");
        }

        return CalculationResult<SavedQuoteComparisonDto>.Success(new SavedQuoteComparisonDto(
            SavedScenarioKind.Savings,
            leftDto,
            rightDto,
            null,
            null,
            slCalc.Value,
            srCalc.Value));
    }
}
