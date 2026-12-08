using Microsoft.Extensions.DependencyInjection;
using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Application.Services;

namespace NairaPlan.Web.Services;

/// <summary>
/// Per-operation async scope adapter around <see cref="SavedScenarioService"/>.
/// Ensures each database operation gets a short-lived DbContext across Blazor Server circuits.
/// </summary>
public sealed class ScopedScenarioService : ISavedScenarioService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ScopedScenarioService(IServiceScopeFactory scopeFactory)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        _scopeFactory = scopeFactory;
    }

    public async Task<IReadOnlyList<SavedScenarioDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        return await CreateInner(scope).ListAsync(cancellationToken);
    }

    public async Task<CalculationResult<SavedScenarioDto>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        return await CreateInner(scope).GetByIdAsync(id, cancellationToken);
    }

    public async Task<CalculationResult<SavedScenarioDto>> SaveLoanQuoteAsync(
        SaveLoanQuoteInput input,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        return await CreateInner(scope).SaveLoanQuoteAsync(input, cancellationToken);
    }

    public async Task<CalculationResult<SavedScenarioDto>> SaveSavingsQuoteAsync(
        SaveSavingsQuoteInput input,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        return await CreateInner(scope).SaveSavingsQuoteAsync(input, cancellationToken);
    }

    public async Task<CalculationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        return await CreateInner(scope).DeleteAsync(id, cancellationToken);
    }

    public async Task<CalculationResult<SavedQuoteComparisonDto>> CompareQuotesAsync(
        Guid leftId,
        Guid rightId,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        return await CreateInner(scope).CompareQuotesAsync(leftId, rightId, cancellationToken);
    }

    private static SavedScenarioService CreateInner(AsyncServiceScope scope)
    {
        IScenarioRepository repo = scope.ServiceProvider.GetRequiredService<IScenarioRepository>();
        ICalculatorService calc = scope.ServiceProvider.GetRequiredService<ICalculatorService>();
        return new SavedScenarioService(repo, calc);
    }
}
