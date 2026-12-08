using Microsoft.EntityFrameworkCore;
using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Domain.Entities;
using NairaPlan.Domain.Enums;

namespace NairaPlan.Infrastructure.Persistence;

/// <summary>
/// Applies EF Core migrations and idempotently seeds realistic Nigerian retail quotes on first launch.
/// </summary>
public sealed class NairaPlanSeeder
{
    private readonly NairaPlanDbContext _dbContext;
    private readonly ICalculatorService _calculatorService;

    public NairaPlanSeeder(NairaPlanDbContext dbContext, ICalculatorService calculatorService)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(calculatorService);

        _dbContext = dbContext;
        _calculatorService = calculatorService;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.MigrateAsync(cancellationToken);

        if (await _dbContext.SavedScenarios.AsNoTracking().AnyAsync(cancellationToken))
        {
            return;
        }

        DateTime baseTime = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

        var l1 = _calculatorService.CalculateLoan(
            new LoanCalculationInput(2_000_000m, 24.00m, 12, LoanCalculationMethod.ReducingBalance)).Value!;
        var l2 = _calculatorService.CalculateLoan(
            new LoanCalculationInput(2_000_000m, 18.00m, 12, LoanCalculationMethod.FlatRate)).Value!;
        var s1 = _calculatorService.CalculateSavings(
            new SavingsCalculationInput(SavingsMode.RecurringTarget, CompoundingFrequency.Monthly, true, 200_000m, 120_000m, 14.00m, 12)).Value!;
        var s2 = _calculatorService.CalculateSavings(
            new SavingsCalculationInput(SavingsMode.FixedDeposit, CompoundingFrequency.AtMaturity, true, 1_500_000m, 0m, 18.50m, 12)).Value!;

        SavedScenario[] seeds =
        [
            SavedScenario.CreateLoan("CALC-0001", "Commercial Salary Loan (24% Reducing)", l1, baseTime.AddMinutes(-40)).Value!,
            SavedScenario.CreateLoan("CALC-0002", "MFB Quick Loan (18% Flat Rate)", l2, baseTime.AddMinutes(-30)).Value!,
            SavedScenario.CreateSavings("CALC-0003", "Annual Rent Target Plan (10% WHT)", s1, baseTime.AddMinutes(-20)).Value!,
            SavedScenario.CreateSavings("CALC-0004", "Fixed Deposit Note (At Maturity)", s2, baseTime.AddMinutes(-10)).Value!
        ];

        await _dbContext.SavedScenarios.AddRangeAsync(seeds, cancellationToken);

        CodeSequence? existingSeq = await _dbContext.CodeSequences
            .FirstOrDefaultAsync(x => x.Key == "CALC", cancellationToken);

        if (existingSeq is null)
        {
            await _dbContext.CodeSequences.AddAsync(new CodeSequence { Key = "CALC", LastNumber = 4 }, cancellationToken);
        }
        else if (existingSeq.LastNumber < 4)
        {
            existingSeq.LastNumber = 4;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
