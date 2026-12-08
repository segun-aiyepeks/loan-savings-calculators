using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NairaPlan.Application;
using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Models;
using NairaPlan.Application.Results;
using NairaPlan.Domain.Enums;
using NairaPlan.Infrastructure;
using NairaPlan.Infrastructure.Persistence;
using NairaPlan.Web.Services;

namespace NairaPlan.Web.Tests.Services;

public sealed class ScopedScenarioServiceTests
{
    [Fact]
    public async Task ScopedScenarioService_UsesFreshDbContextPerCallAndSeesExternalChanges()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "NairaPlanWebTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "nairaplan.webtest.db");

        try
        {
            var services = new ServiceCollection();
            services.AddApplication();
            services.AddInfrastructure($"Data Source={dbPath}");
            services.AddSingleton<ISavedScenarioService, ScopedScenarioService>();

            await using ServiceProvider provider = services.BuildServiceProvider();

            await using (AsyncServiceScope seedScope = provider.CreateAsyncScope())
            {
                await seedScope.ServiceProvider.GetRequiredService<NairaPlanSeeder>().SeedAsync();
            }

            ISavedScenarioService scopedAdapter = provider.GetRequiredService<ISavedScenarioService>();

            CalculationResult<SavedScenarioDto> saved = await scopedAdapter.SaveLoanQuoteAsync(new SaveLoanQuoteInput(
                null,
                "Circuit A Quote",
                new LoanCalculationInput(1_500_000m, 21m, 12, LoanCalculationMethod.ReducingBalance)));

            Assert.True(saved.IsSuccess);
            Assert.Equal("CALC-0005", saved.Value!.ScenarioCode);

            // Mutate via an independent scope simulating another user's browser tab.
            await using (AsyncServiceScope secondTabScope = provider.CreateAsyncScope())
            {
                IScenarioRepository repo = secondTabScope.ServiceProvider.GetRequiredService<IScenarioRepository>();
                await repo.DeleteAsync(saved.Value.Id);
            }

            IReadOnlyList<SavedScenarioDto> listAfterExternalDelete = await scopedAdapter.ListAsync();
            Assert.DoesNotContain(listAfterExternalDelete, q => q.Id == saved.Value.Id);
            Assert.Equal(4, listAfterExternalDelete.Count);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
