using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NairaPlan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CodeSequences",
                columns: table => new
                {
                    Key = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    LastNumber = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CodeSequences", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "SavedScenarios",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ScenarioCode = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    LoanMethod = table.Column<string>(type: "TEXT", maxLength: 24, nullable: true),
                    SavingsMode = table.Column<string>(type: "TEXT", maxLength: 24, nullable: true),
                    Compounding = table.Column<string>(type: "TEXT", maxLength: 24, nullable: true),
                    ApplyWithholdingTax = table.Column<bool>(type: "INTEGER", nullable: false),
                    PrincipalOrInitialKobo = table.Column<long>(type: "INTEGER", nullable: false),
                    MonthlyContributionKobo = table.Column<long>(type: "INTEGER", nullable: false),
                    AnnualRatePercent = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    TenorMonths = table.Column<int>(type: "INTEGER", nullable: false),
                    HeadlineAmountKobo = table.Column<long>(type: "INTEGER", nullable: false),
                    SecondaryInterestKobo = table.Column<long>(type: "INTEGER", nullable: false),
                    FinalAmountKobo = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedScenarios", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SavedScenarios_Kind_UpdatedAtUtc",
                table: "SavedScenarios",
                columns: new[] { "Kind", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SavedScenarios_ScenarioCode",
                table: "SavedScenarios",
                column: "ScenarioCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CodeSequences");
            migrationBuilder.DropTable(name: "SavedScenarios");
        }
    }
}
