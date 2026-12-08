using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Domain.Enums;
using NairaPlan.Infrastructure.Persistence;

namespace NairaPlan.Tests.Infrastructure;

public sealed class ScenarioPersistenceTests
{
    [Fact]
    public async Task Seeder_AppliesMigrationsIdempotentlyWithFourQuotesAndSequenceAtFour()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAndSeedAsync();

        await using (AsyncServiceScope secondScope = harness.CreateScope())
        {
            NairaPlanSeeder seeder = secondScope.ServiceProvider.GetRequiredService<NairaPlanSeeder>();
            await seeder.SeedAsync();

            NairaPlanDbContext db = secondScope.ServiceProvider.GetRequiredService<NairaPlanDbContext>();
            IEnumerable<string> pending = await db.Database.GetPendingMigrationsAsync();
            Assert.Empty(pending);

            int count = await db.SavedScenarios.CountAsync();
            CodeSequence? seq = await db.CodeSequences.FirstOrDefaultAsync(x => x.Key == "CALC");

            Assert.Equal(4, count);
            Assert.NotNull(seq);
            Assert.Equal(4, seq!.LastNumber);
        }
    }

    [Fact]
    public async Task TransactionalCodeSequence_DoesNotBurnCodeOnValidationFailureAndPersistsAcrossScopes()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAndSeedAsync();
        Guid createdId;

        await using (AsyncServiceScope writeScope = harness.CreateScope())
        {
            ISavedScenarioService service = writeScope.ServiceProvider.GetRequiredService<ISavedScenarioService>();

            CalculationResult<SavedScenarioDto> invalidSave = await service.SaveSavingsQuoteAsync(new SaveSavingsQuoteInput(
                null,
                "   ",
                new SavingsCalculationInput(SavingsMode.FixedDeposit, CompoundingFrequency.AtMaturity, true, 500_000m, 0m, 15m, 6)));

            Assert.False(invalidSave.IsSuccess);
            Assert.Equal(CalculationFailureKind.Validation, invalidSave.FailureKind);

            CalculationResult<SavedScenarioDto> validSave = await service.SaveSavingsQuoteAsync(new SaveSavingsQuoteInput(
                null,
                "6-Month Treasury Bill",
                new SavingsCalculationInput(SavingsMode.FixedDeposit, CompoundingFrequency.AtMaturity, true, 500_000m, 0m, 15m, 6)));

            Assert.True(validSave.IsSuccess);
            Assert.Equal("CALC-0005", validSave.Value!.ScenarioCode);
            createdId = validSave.Value.Id;
        }

        await using (AsyncServiceScope readScope = harness.CreateScope())
        {
            ISavedScenarioService readService = readScope.ServiceProvider.GetRequiredService<ISavedScenarioService>();
            CalculationResult<SavedScenarioDto> loaded = await readService.GetByIdAsync(createdId);

            Assert.True(loaded.IsSuccess);
            Assert.Equal("CALC-0005", loaded.Value!.ScenarioCode);
            Assert.Equal("6-Month Treasury Bill", loaded.Value.Name);

            NairaPlanDbContext db = readScope.ServiceProvider.GetRequiredService<NairaPlanDbContext>();
            CodeSequence seq = await db.CodeSequences.FirstAsync(x => x.Key == "CALC");
            Assert.Equal(5, seq.LastNumber);
        }
    }
}
