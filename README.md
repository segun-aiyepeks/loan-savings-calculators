# NairaPlan — Loan and Savings Calculators (Strategy Pattern + Strict MVVM)

A Nigerian retail lending & deposit planning console built in **.NET 10**, **Blazor Interactive Server**, **MudBlazor 9.14.0**, and **strict MVVM** (`CommunityToolkit.Mvvm`) over an **EF Core + SQLite** database (`data/nairaplan.db`), styled with a **Material 3 + iOS Human Interface Guidelines** emerald-and-slate aesthetic (`#0B6E4F` deep emerald primary, `#0F172A` slate ink, `tabular-nums`, zero glow effects, zero glassmorphism).

Relationship managers and customers calculate live amortization schedules for **Reducing Balance** vs. **Flat Rate** loans, compare **Recurring Target Savings** vs. **Fixed Deposits** (with monthly compounding or **At Maturity** payout and optional **10% Withholding Tax**), edit saved quotes (`CALC-xxxx`) in place, and compare competing Loan or Savings offers side by side—with a responsive table-first bottom-sheet workflow on tablets and phones.

---

## Architecture

```mermaid
flowchart LR
    Web["NairaPlan.Web (Home.razor, NairaPlanWorkspaceViewModel, ScopedScenarioService)"] --> App["NairaPlan.Application (CalculatorService, SavedScenarioService, CalculatorStrategyResolver)"]
    Web --> Infra["NairaPlan.Infrastructure (EF Core SQLite, Migrations, EfScenarioRepository, Seeder)"]
    Infra --> App
    App --> Domain["NairaPlan.Domain (MoneyMath, Loan & Savings Strategies, SavedScenario)"]
    CoreTests["NairaPlan.Tests (21 xUnit Domain, Application, SQLite Tests)"] --> Domain
    CoreTests --> App
    CoreTests --> Infra
    WebTests["NairaPlan.Web.Tests (9 xUnit ViewModel & Scope Adapter Tests)"] --> Web
    WebTests --> Infra
```

### Solution Layers

- **`NairaPlan.Domain`** — Pure C# (`net10.0`) with zero external dependencies and zero `double` or `float`. Holds `MoneyMath` (strict `<= 2` decimal validation via `TryNairaToKobo`, `MidpointRounding.AwayFromZero`, iterative `decimal` exponentiation via `PowDecimal`), `LoanRequest` / `LoanScheduleRow` / `LoanCalculationSummary` / `LoanComparisonSummary`, `SavingsRequest` / `SavingsScheduleRow` / `SavingsCalculationSummary`, `ILoanCalculatorStrategy` (`ReducingBalanceLoanStrategy`, `FlatRateLoanStrategy`), `ISavingsCalculatorStrategy` (`RecurringSavingsStrategy`, `FixedDepositSavingsStrategy`), `SavedScenario` (factory & in-place update methods with `CALC-0001` codes), and explicit `DomainRuleResult`.
- **`NairaPlan.Application`** — Use-case orchestration, contracts, and validation: `ICalculatorStrategyResolver` / `CalculatorStrategyResolver`, `ICalculatorService` / `CalculatorService` (`CalculateLoan`, `CompareLoanMethods`, `CalculateSavings`), `ISavedScenarioService` / `SavedScenarioService` (supports `ADR-09` edit-in-place updates and `ADR-10` same-type 2-quote comparisons), `IScenarioRepository`, `CalculationResult<T>`, DTOs (`CalculatorDtos.cs`), and `AddApplication()`.
- **`NairaPlan.Infrastructure`** — Persistence and migrations: `NairaPlanDbContext`, `CodeSequence` (transactional `CALC-0001` sequence generation with rollback protection on validation failures), `EfScenarioRepository` (detaches tracked `Local` entities before queries so cross-circuit edits remain fresh), `NairaPlanSeeder` (runs `MigrateAsync()` and idempotently seeds `CALC-0001`–`CALC-0004` through `ICalculatorService`), `20261208145000_InitialCreate`, and `AddInfrastructure()`.
- **`NairaPlan.Web`** — Blazor Interactive Server frontend (`http://localhost:5280` / `https://localhost:7280`) following **Material 3 + iOS HIG** spacing and touch targets: `NairaPlanWorkspaceViewModel`, `NairaPlanViewTypes`, `MvvmComponentBase<TViewModel>`, `ScopedScenarioService`, `Home.razor`, and `app.css` (desktop 2-column split + `<= 1024px` table-first viewport with a docked bottom parameter bar and expandable bottom sheet).
- **`NairaPlan.Tests` & `NairaPlan.Web.Tests`** — **30 total xUnit tests** (`21` Domain precision/invariant, Application, and SQLite migration/persistence tests + `9` ViewModel and `ScopedScenarioService` tests).

---

## Calculation Strategies & Financial Invariants

| Strategy / Interface | Implementation | Mode / Method | Key Financial Rule |
|---|---|---|---|
| `ILoanCalculatorStrategy` | `ReducingBalanceLoanStrategy` | `ReducingBalance` | Exact `decimal` EMI via `PowDecimal(1 + r, n)`, `0%` rate safe, final-month kobo residual absorption so closing balance hits `₦0.00` |
| `ILoanCalculatorStrategy` | `FlatRateLoanStrategy` | `FlatRate` | Total interest `Principal × AnnualRate × (Tenor / 12)`, equal monthly charges with final-month principal & interest residual absorption to `₦0.00` |
| `ISavingsCalculatorStrategy` | `RecurringSavingsStrategy` | `RecurringTarget` | Monthly deposits added at start of month, monthly compounding, optional `10%` Nigerian WHT rounded `AwayFromZero` per period |
| `ISavingsCalculatorStrategy` | `FixedDepositSavingsStrategy` | `FixedDeposit` | Lump-sum principal (`MonthlyContribution == 0`): supports `Monthly` compounding or `AtMaturity` simple interest with monthly `"Accrued"` tracking rows & final `"Credited at Maturity"` payout (`ADR-08`) |

All monetary inputs allow at most `2` decimal places (`1` kobo granularity), persist in integer `long` kobo (`1 NGN = 100 kobo`), and strictly enforce zero `double` or `float` arithmetic.

---

## Pattern Spotlight

### 1. Dual Strategy Pattern (`ILoanCalculatorStrategy`, `ISavingsCalculatorStrategy`, `CalculatorStrategyResolver`)
- **Problem solved:** Decouples each financial calculation algorithm (*Reducing Balance*, *Flat Rate*, *Recurring Target*, *Fixed Deposit*) from orchestration and UI binding. Adding another product structure (for instance, a moratorium/balloon loan or tiered treasury deposit) means registering one new `ILoanCalculatorStrategy` or `ISavingsCalculatorStrategy` implementation without touching `CalculatorService` or `Home.razor`.
- **Without it:** Keystroke preview calculations, `Flat vs. Reducing` quick comparisons, and saved-quote comparisons would replicate long `switch` blocks across services, ViewModels, and seeders—making rounding fixes or rate bounds fragile and error-prone.

### 2. Per-Operation Scope Adapter (`ScopedScenarioService`) + Transactional Repository (`EfScenarioRepository`)
- **Problem solved:** Each Blazor SignalR circuit isolates the user's active calculator inputs, edit target, and mobile parameter sheet inside `NairaPlanWorkspaceViewModel`, while every SQLite save, update, delete, or comparison opens a short-lived `AsyncServiceScope` in `ScopedScenarioService`. `EfScenarioRepository` clears stale tracked entities before lookups and generates `CALC-xxxx` codes inside a transaction that rolls back cleanly without burning sequence numbers if Domain validation rejects a quote.
- **Without it:** Holding one `DbContext` open for an entire Blazor Server circuit risks stale cached quotes when multiple users edit in parallel, memory retention across idle tabs, or wasted `CALC-xxxx` numbers on failed saves.

### 3. Explicit Result Pattern (`DomainRuleResult`, `CalculationResult<T>`) & Strict MVVM
- **Problem solved:** Validation failures (`> 2` decimals on Naira inputs, `AtMaturity` paired with recurring savings, mixed Loan vs. Savings compare pairs, missing quote deletes) return structured `CalculationFailureKind` errors mapped cleanly to ViewModel banners and sheet validation text without throwing flow-control exceptions. `Home.razor` stays 100% free of math formulas, SQL, or storage code.
- **Without it:** Financial validation and arithmetic would spill into `.razor` code-behind blocks or bubble up unhandled exceptions on routine user input mistakes.

---

## Design Decisions & Invariants

All Architecture Decision Records (`ADR-01` through `ADR-10`) live in:
- [docs/thinking.md](docs/thinking.md)
- [docs/decisions.md](docs/decisions.md)

Key settled rules:
1. **Pure `decimal` + `long` kobo math (`ADR-03`, `ADR-04`):** `PowDecimal` + `MidpointRounding.AwayFromZero` + final-month residual absorption ensure loan schedules reconcile row-by-row and always reach `₦0.00`.
2. **Monthly tracking on `AtMaturity` Fixed Deposits (`ADR-08`):** Shows month-by-month `"Accrued"` simple interest tracking rows before crediting net interest on the final maturity row (`"Credited at Maturity"`).
3. **Overwrite in place + `New Quote` (`ADR-09`):** Loading `CALC-xxxx` enters edit mode so **Update `CALC-xxxx`** overwrites that quote in place while **New Quote** clears selection.
4. **Same-type comparison (`ADR-10`):** Compares any 2 saved Loan quotes or any 2 saved Savings quotes while blocking mixed Loan-vs-Savings selections.

---

## How to Run & Test

```bash
# Run all 30 xUnit tests (Domain invariants, SQLite persistence, Scope Adapter, ViewModels)
dotnet test NairaPlan.sln

# Run the Blazor Interactive Server app (auto-migrates and seeds data/nairaplan.db on first launch)
dotnet run --project src/NairaPlan.Web
```

Local URLs configured in `src/NairaPlan.Web/Properties/launchSettings.json`:
- HTTP: `http://localhost:5280`
- HTTPS: `https://localhost:7280`

---

## Scaling & Commercialization Notes

If graduating this calculator workspace into a bank/MFB origination and wealth advisory channel:
- **Database & Multi-Tenancy:** Replace SQLite with PostgreSQL behind `IScenarioRepository`, partition `SavedScenarios` and `CodeSequence` per branch/relationship manager (`TenantId` / `AdvisorId`), and store immutable policy versions (such as historical WHT tax rates) on each snapshot (`ADR-07` note) if regulatory rates change over time.
- **Channel & Product Extensions:** Add a **Key Facts Statement / PDF Offer Letter** exporter reading `LoanCalculationSummary` or `SavingsCalculationSummary`, credit-scoring / DSR eligibility strategies in `NairaPlan.Domain`, and origination handoff into the core banking loan account creation workflow.
- **Operations:** Containerize with Docker, add `/healthz` readiness checks, and ship structured logs with Serilog and OpenTelemetry.
