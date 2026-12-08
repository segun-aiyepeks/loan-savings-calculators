using Microsoft.EntityFrameworkCore;
using NairaPlan.Domain.Entities;

namespace NairaPlan.Infrastructure.Persistence;

public sealed class NairaPlanDbContext : DbContext
{
    public NairaPlanDbContext(DbContextOptions<NairaPlanDbContext> options)
        : base(options)
    {
    }

    public DbSet<SavedScenario> SavedScenarios => Set<SavedScenario>();

    public DbSet<CodeSequence> CodeSequences => Set<CodeSequence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CodeSequence>(entity =>
        {
            entity.ToTable("CodeSequences");
            entity.HasKey(x => x.Key);
            entity.Property(x => x.Key).HasMaxLength(16);
        });

        modelBuilder.Entity<SavedScenario>(entity =>
        {
            entity.ToTable("SavedScenarios");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.ScenarioCode)
                .IsRequired()
                .HasMaxLength(24);
            entity.HasIndex(x => x.ScenarioCode).IsUnique();

            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(SavedScenario.MaxNameLength);

            entity.Property(x => x.Kind)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsRequired();

            entity.Property(x => x.LoanMethod)
                .HasConversion<string>()
                .HasMaxLength(24);

            entity.Property(x => x.SavingsMode)
                .HasConversion<string>()
                .HasMaxLength(24);

            entity.Property(x => x.Compounding)
                .HasConversion<string>()
                .HasMaxLength(24);

            entity.Property(x => x.AnnualRatePercent)
                .HasPrecision(5, 2);

            entity.HasIndex(x => new { x.Kind, x.UpdatedAtUtc });
        });
    }
}
