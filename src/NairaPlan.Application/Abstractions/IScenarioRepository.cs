using NairaPlan.Domain.Entities;
using NairaPlan.Domain.Rules;

namespace NairaPlan.Application.Abstractions;

/// <summary>
/// Persistence abstraction for saved Loan and Savings quotes.
/// </summary>
public interface IScenarioRepository
{
    Task<IReadOnlyList<SavedScenario>> ListAsync(CancellationToken cancellationToken = default);

    Task<SavedScenario?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<DomainRuleResult<SavedScenario>> AddWithGeneratedCodeAsync(
        Func<string, DomainRuleResult<SavedScenario>> factory,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(SavedScenario scenario, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
