using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NairaPlan.Application;
using NairaPlan.Infrastructure;
using NairaPlan.Infrastructure.Persistence;

namespace NairaPlan.Tests;

public sealed class SqliteTestHarness : IAsyncDisposable
{
    private readonly string _tempDir;
    public ServiceProvider RootProvider { get; }

    private SqliteTestHarness(string tempDir, ServiceProvider rootProvider)
    {
        _tempDir = tempDir;
        RootProvider = rootProvider;
    }

    public static async Task<SqliteTestHarness> CreateAndSeedAsync()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "NairaPlanTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "nairaplan.test.db");

        var services = new ServiceCollection();
        services.AddApplication();
        services.AddInfrastructure($"Data Source={dbPath}");

        ServiceProvider provider = services.BuildServiceProvider();

        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        NairaPlanSeeder seeder = scope.ServiceProvider.GetRequiredService<NairaPlanSeeder>();
        await seeder.SeedAsync();

        return new SqliteTestHarness(tempDir, provider);
    }

    public AsyncServiceScope CreateScope() => RootProvider.CreateAsyncScope();

    public async ValueTask DisposeAsync()
    {
        await RootProvider.DisposeAsync();
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
