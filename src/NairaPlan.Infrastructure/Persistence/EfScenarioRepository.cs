using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NairaPlan.Application.Abstractions;
using NairaPlan.Domain.Entities;
using NairaPlan.Domain.Rules;

namespace NairaPlan.Infrastructure.Persistence;

/// <summary>
/// EF Core + SQLite implementation of <see cref="IScenarioRepository"/>.
/// Clears local ChangeTracker before reads so cross-circuit updates remain fresh.
/// </summary>
public sealed class EfScenarioRepository : IScenarioRepository
{
    private const string ScenarioSequenceKey = "CALC";

    private readonly NairaPlanDbContext _dbContext;

    public EfScenarioRepository(NairaPlanDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<SavedScenario>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.SavedScenarios
            .AsNoTracking()
            .OrderByDescending(s => s.UpdatedAtUtc)
            .ThenByDescending(s => s.ScenarioCode)
            .ToListAsync(cancellationToken);
    }

    public async Task<SavedScenario?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        SavedScenario? tracked = _dbContext.SavedScenarios.Local.FirstOrDefault(s => s.Id == id);
        if (tracked is not null)
        {
            _dbContext.Entry(tracked).State = EntityState.Detached;
        }

        return await _dbContext.SavedScenarios.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<DomainRuleResult<SavedScenario>> AddWithGeneratedCodeAsync(
        Func<string, DomainRuleResult<SavedScenario>> factory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(factory);

        await using IDbContextTransaction transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        CodeSequence? sequence = await _dbContext.CodeSequences
            .FirstOrDefaultAsync(s => s.Key == ScenarioSequenceKey, cancellationToken);

        int nextNumber = (sequence?.LastNumber ?? 0) + 1;
        string code = $"CALC-{nextNumber:0000}";

        DomainRuleResult<SavedScenario> creation = factory(code);
        if (!creation.IsSuccess || creation.Value is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return creation;
        }

        if (sequence is null)
        {
            sequence = new CodeSequence { Key = ScenarioSequenceKey, LastNumber = nextNumber };
            await _dbContext.CodeSequences.AddAsync(sequence, cancellationToken);
        }
        else
        {
            sequence.LastNumber = nextNumber;
        }

        await _dbContext.SavedScenarios.AddAsync(creation.Value, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return creation;
    }

    public async Task UpdateAsync(SavedScenario scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        if (_dbContext.Entry(scenario).State == EntityState.Detached)
        {
            _dbContext.SavedScenarios.Update(scenario);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        SavedScenario? existing = await GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return false;
        }

        _dbContext.SavedScenarios.Remove(existing);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
