using NairaPlan.Application.Models;
using NairaPlan.Application.Results;

namespace NairaPlan.Application.Abstractions;

/// <summary>
/// Use-case service managing saved quote CRUD and same-type side-by-side quote comparison.
/// </summary>
public interface ISavedScenarioService
{
    Task<IReadOnlyList<SavedScenarioDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<CalculationResult<SavedScenarioDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<CalculationResult<SavedScenarioDto>> SaveLoanQuoteAsync(
        SaveLoanQuoteInput input,
        CancellationToken cancellationToken = default);

    Task<CalculationResult<SavedScenarioDto>> SaveSavingsQuoteAsync(
        SaveSavingsQuoteInput input,
        CancellationToken cancellationToken = default);

    Task<CalculationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<CalculationResult<SavedQuoteComparisonDto>> CompareQuotesAsync(
        Guid leftId,
        Guid rightId,
        CancellationToken cancellationToken = default);
}
