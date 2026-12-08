using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NairaPlan.Infrastructure.Persistence;

public sealed class NairaPlanDbContextFactory : IDesignTimeDbContextFactory<NairaPlanDbContext>
{
    public NairaPlanDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<NairaPlanDbContext>();
        optionsBuilder.UseSqlite("Data Source=nairaplan.design.db");
        return new NairaPlanDbContext(optionsBuilder.Options);
    }
}
