# Project 05 — Loan and Savings Calculators (`NairaPlan`)

> **Phase 1 · Step 0 (Design & Rules — No Code)**
> Brand: **NairaPlan** (Nigerian Retail Lending & Wealth Planning Console)
> Stack: `.NET 10` · Blazor Interactive Server · MudBlazor · Strict MVVM (`CommunityToolkit.Mvvm`) · EF Core + SQLite · xUnit

---

## 1. Domain Context & Goal

Nigerian banks, microfinance banks (MFBs), and digital lenders quote loans using two fundamentally different interest conventions:
1. **Flat Rate** (common on microfinance / quick consumer loans): charges interest against the **original principal** every month even though the borrower is repaying principal monthly.
2. **Reducing Balance (Amortizing)** (commercial banks / mortgages / salary loans): charges interest only on the **remaining unpaid principal** balance each period, with equal monthly EMI installments.

On the deposit side, savers and treasury desks evaluate two common retail products:
1. **Recurring / Target Savings**: monthly deposits compounded monthly (e.g., Target / Piggy / Esusu savings plans).
2. **Fixed Deposit (Lump Sum)**: one upfront principal held for `N` months, compounding monthly or paying simple interest at maturity, with optional **10% Withholding Tax (WHT)** on interest earned.

**NairaPlan** lets relationship managers and customers calculate exact schedules down to the **kobo (`long`)**, compare **Flat vs. Reducing-Balance** loans side by side, and save/reload named quotes in SQLite (`data/nairaplan.db`).

---

## 2. Entities & Value Objects

### Core Domain Models
- **`LoanRequest`** *(value object / input)*
  - `PrincipalKobo` (`long`): total borrowed amount in kobo (`1 NGN = 100 kobo`)
  - `AnnualInterestRatePercent` (`decimal`): e.g., `24.00m` (`24% p.a.`)
  - `TenorMonths` (`int`): `1..360` months
  - `Method` (`LoanCalculationMethod`): `FlatRate` | `ReducingBalance`
- **`LoanScheduleRow`** *(immutable period breakdown)*
  - `Period` (`int`, `1..TenorMonths`)
  - `OpeningBalanceKobo` (`long`)
  - `PrincipalPaidKobo` (`long`)
  - `InterestPaidKobo` (`long`)
  - `TotalPaymentKobo` (`long`)
  - `ClosingBalanceKobo` (`long`)
- **`LoanCalculationSummary`**
  - `Method`, `PrincipalKobo`, `AnnualInterestRatePercent`, `TenorMonths`
  - `MonthlyPaymentKobo` (`long` — standard recurring monthly installment; final month may differ by residual kobo absorption)
  - `TotalInterestKobo` (`long`)
  - `TotalRepaymentKobo` (`long`)
  - `EffectiveAnnualRatePercent` (`decimal` — effective/APR comparison figure)
  - `Schedule` (`IReadOnlyList<LoanScheduleRow>`)
- **`LoanComparisonResult`**
  - `FlatSummary` (`LoanCalculationSummary`) vs. `ReducingSummary` (`LoanCalculationSummary`)
  - `MonthlyPaymentDifferenceKobo` (`long`)
  - `TotalInterestSavedKobo` (`long`)
  - `TotalRepaymentDifferenceKobo` (`long`)
- **`SavingsRequest`** *(value object / input)*
  - `Mode` (`SavingsMode`): `RecurringTarget` | `FixedDeposit`
  - `InitialDepositKobo` (`long`)
  - `MonthlyContributionKobo` (`long` — must be `> 0` for `RecurringTarget`, `0` for `FixedDeposit`)
  - `AnnualInterestRatePercent` (`decimal`)
  - `TenorMonths` (`int`: `1..360`)
  - `Compounding` (`CompoundingFrequency`): `Monthly` (available in both modes) | `AtMaturity` (supported for `FixedDeposit`)
  - `ApplyWithholdingTax` (`bool` — `10%` WHT deducted from interest earned when enabled)
- **`SavingsScheduleRow`**
  - `Period` (`int`)
  - `OpeningBalanceKobo` (`long`)
  - `ContributionKobo` (`long`)
  - `GrossInterestKobo` (`long`)
  - `WithholdingTaxKobo` (`long`)
  - `NetInterestKobo` (`long`)
  - `ClosingBalanceKobo` (`long`)
- **`SavingsCalculationSummary`**
  - `Mode`, `Compounding`, `ApplyWithholdingTax`
  - `TotalPrincipalContributedKobo` (`long`)
  - `TotalGrossInterestKobo` (`long`)
  - `TotalWithholdingTaxKobo` (`long`)
  - `TotalNetInterestKobo` (`long`)
  - `FinalBalanceKobo` (`long`)
  - `Schedule` (`IReadOnlyList<SavingsScheduleRow>`)
- **`SavedScenario`** *(persisted entity in SQLite)*
  - `Id` (`Guid`)
  - `ScenarioCode` (`string`, immutable auto-generated `CALC-0001`-style via transactional `CodeSequence`)
  - `Name` (`string`, `1..100` chars)
  - `ScenarioKind` (`SavedScenarioKind`: `Loan` | `Savings`)
  - Parameter columns (`LoanMethod` / `SavingsMode` / `Compounding` / `ApplyWithholdingTax` / `PrincipalOrInitialKobo` / `MonthlyContributionKobo` / `AnnualRatePercent` / `TenorMonths`)
  - Summary snapshot columns (`HeadlineMonthlyOrContributionKobo`, `TotalInterestOrNetInterestKobo`, `FinalAmountKobo`)
  - `CreatedAtUtc` (`DateTime`)
  - `UpdatedAtUtc` (`DateTime`)
- **`MoneyMath`** *(pure static value helper)*
  - `TryNairaToKobo(decimal amountNaira, out long kobo, out string? error)`: rejects `> 2` decimal places (`1` kobo granularity) without silent truncation
  - `FormatNaira(long kobo)`: formats `₦#,##0.00`
  - `PowDecimal(decimal baseValue, int exponent)`: iterative exact `decimal` exponentiation (zero `double`/`float` or `Math.Pow`)

---

## 3. Exact Algorithms & Invariants (Must Always Be True)

### Monetary & Precision Invariants
1. **Zero `double` / `float` anywhere:** Every rate, multiplier, compounding factor `(1 + r)^n`, kobo conversion, and display figure uses `decimal` or `long`.
2. **Rounding rule:** Per-period monetary amounts round to exact integer `long` kobo using `MidpointRounding.AwayFromZero`.

### Loan Calculation Invariants (`FlatRate` & `ReducingBalance`)
3. **Zero-interest safety (`AnnualRate == 0m`):** Both strategies handle `0%` without division-by-zero (`TotalInterestKobo == 0`, equal `Principal / Tenor` installments, residual kobo absorbed in period `TenorMonths`).
4. **Reducing Balance EMI (`r = (AnnualRate / 100m) / 12m`):**
   - Exact `decimal` discount factor `pow = PowDecimal(1m + r, n)`.
   - Unrounded EMI multiplier: `P * (r * pow) / (pow - 1m)`, rounded once (`AwayFromZero`) to `monthlyEmiKobo`.
   - For periods `1 .. n - 1`: `Interest = RoundAwayFromZero(Opening * r)`, `PrincipalPaid = monthlyEmiKobo - Interest` (clamped if needed so `ClosingBalance >= 0`).
5. **Flat Rate:**
   - Total flat interest: `TotalInterestKobo = RoundAwayFromZero(PrincipalKobo * (AnnualRate / 100m) * (TenorMonths / 12m))`.
   - Monthly principal: `RoundAwayFromZero(PrincipalKobo / (decimal)TenorMonths)`; monthly interest: `RoundAwayFromZero(TotalInterestKobo / (decimal)TenorMonths)`.
6. **Final-Installment Residual Absorption (Mandatory on ALL loans):**
   - On period `TenorMonths`: `PrincipalPaid = OpeningBalance` (and on `FlatRate`, `InterestPaid = TotalInterestKobo - sum(priorInterestPaid)`), so:
     - `Sum(row.PrincipalPaidKobo) == request.PrincipalKobo`
     - `row.OpeningBalanceKobo - row.PrincipalPaidKobo == row.ClosingBalanceKobo` for **every** row
     - `row[k+1].OpeningBalanceKobo == row[k].ClosingBalanceKobo`
     - `Schedule[^1].ClosingBalanceKobo == 0L`
     - `TotalInterestKobo == Sum(row.InterestPaidKobo)` and `TotalRepaymentKobo == PrincipalKobo + TotalInterestKobo`

### Savings Calculation Invariants (`RecurringTarget` & `FixedDeposit`)
7. **Recurring / Target Savings (`Monthly` deposit timing):**
   - Each period `1 .. TenorMonths`: monthly contribution is deposited at period start (`InterestBase = OpeningBalance + Contribution`), `GrossInterest = RoundAwayFromZero(InterestBase * monthlyRate)`.
   - When `ApplyWithholdingTax == true`: `WHT = RoundAwayFromZero(GrossInterest * 0.10m)`, `NetInterest = GrossInterest - WHT`.
   - `ClosingBalance = OpeningBalance + Contribution + NetInterest`.
8. **Fixed Deposit (`InitialDepositKobo > 0`, `MonthlyContributionKobo == 0`):**
   - `Monthly` compounding compounds monthly into balance each period.
   - `AtMaturity` simple-interest payout shows monthly accrual tracking rows (`Month 1 .. TenorMonths`) without intra-tenor compounding (`GrossInterest = RoundAwayFromZero(InitialDeposit * monthlyRate)` per month), crediting total net interest to the account balance on the final maturity row (`Month N`).
9. **Savings Reconciliation Invariant:**
   - `FinalBalanceKobo == TotalPrincipalContributedKobo + TotalGrossInterestKobo - TotalWithholdingTaxKobo`
   - `TotalNetInterestKobo == TotalGrossInterestKobo - TotalWithholdingTaxKobo`
   - Every row satisfies `OpeningBalance + Contribution + NetInterest == ClosingBalance`.

### Persistence Invariants
10. **Saved Scenarios:** Saving persists validated input parameters + `CALC-xxxx` code + kobo headline snapshots in SQLite inside a transaction. Loading a saved scenario enters edit mode (`Update Quote` overwrites in place; **New Quote** clears edit mode to create a new quote) and recomputes the full schedule deterministically via Domain strategies.

---

## 4. Validation Boundaries & Failure Modes

| Field | Valid Range / Rule | Expected Failure Code |
|---|---|---|
| Loan `Principal` | `> ₦0.00` and `<= ₦1,000,000,000.00`, `<= 2` decimal places | `Validation` |
| Loan `AnnualRate` | `0.00% .. 120.00%`, `<= 2` decimal places | `Validation` |
| `TenorMonths` (Loan & Savings) | `1 .. 360` months | `Validation` |
| Savings `InitialDeposit` | `>= ₦0.00` (`RecurringTarget`), `> ₦0.00` (`FixedDeposit`), `<= ₦1,000,000,000.00`, `<= 2` decimals | `Validation` |
| Savings `MonthlyContribution` | `> ₦0.00` (`RecurringTarget`), `₦0.00` (`FixedDeposit`), `<= ₦1,000,000,000.00`, `<= 2` decimals | `Validation` |
| Savings `AnnualRate` | `0.00% .. 100.00%`, `<= 2` decimal places | `Validation` |
| Savings `AtMaturity` compounding | Allowed only for `FixedDeposit` (`RecurringTarget` uses `Monthly`) | `Validation` |
| `SavedScenario.Name` | Required, trimmed `1 .. 100` chars | `Validation` |
| Load / Delete missing scenario | Id not found in SQLite | `NotFound` |
| Unexpected DB / I/O fault | Logged cleanly, generic safe banner message | `UnexpectedError` |

All Domain/Application operations return explicit `DomainRuleResult` or `CalculationResult<T>` (`IsSuccess`, `FailureKind`, `ErrorMessage`) instead of throwing exceptions for expected validation errors.

---

## 5. UI Screens & Visual System (Material 3 + iOS HIG — `NairaPlan`)

- **Palette & Typography:**
  - Deep Emerald primary `#0B6E4F` (soft tint `#E6F4EF`), Slate Ink `#0F172A`, Secondary `#475569`, Canvas `#F8FAFC`, Solid White Cards `#FFFFFF`, Borders `#E2E8F0`.
  - Clean sans typography with `font-variant-numeric: tabular-nums` across all currency/rate columns so digits stay vertically aligned.
  - Strictly **zero glow (`box-shadow: none`)** and **zero glassmorphism (`backdrop-filter: none`)**.
- **Top Navigation Tabs:**
  1. **Loan Calculator**: Inputs card (Principal `₦`, Annual Rate `%`, Tenor Months, Strategy selector `Reducing Balance` / `Flat Rate`, Quote Name + Save button), live KPI summary cards (`Monthly Payment`, `Total Interest`, `Total Repayment`, `Effective Annual Rate`), **"Compare Flat vs. Reducing"** side-by-side banner/toggle highlighting exact Naira interest saved, and full scrollable amortization table (`Period`, `Opening`, `Principal`, `Interest`, `Total Payment`, `Closing Balance`).
  2. **Savings Calculator**: Inputs card (Mode toggle `Recurring Target` / `Fixed Deposit`, Initial Deposit `₦`, Monthly Deposit `₦` [hidden/locked at `₦0` in Fixed Deposit mode], Annual Rate `%`, Tenor Months, Compounding `Monthly` / `At Maturity` [Fixed Deposit], `Apply 10% WHT` switch, Quote Name + Save button), live KPI cards (`Maturity Value`, `Total Contributed`, `Net Interest`, `WHT Deducted`), and scrollable period growth table.
  3. **Saved Quotes (`N`)**: Search/filter saved scenarios (`CALC-xxxx`), view input summary + headline kobo figures, **Load / Edit** (`Update CALC-xxxx` in place or click **New Quote**), **Delete**, and pick any **2 Loan quotes** OR any **2 Savings quotes** (`ADR-10`) to compare side-by-side.

---

## 6. Architecture & Pattern Plan

```text
NairaPlan.Domain         -> Entities, Value Objects (MoneyMath), Loan & Savings Strategies, DomainRuleResult
NairaPlan.Application    -> Services (LoanCalculatorService, SavingsCalculatorService, SavedScenarioService), Strategy Resolvers, Repository Interfaces
NairaPlan.Infrastructure -> EF Core SQLite (NairaPlanDbContext, CodeSequence, EfScenarioRepository, Seeder, InitialCreate)
NairaPlan.Web            -> Blazor Server Views (Home.razor, app.css), FinancialWorkspaceViewModel, FormStates, Scoped Services
NairaPlan.Tests          -> Domain math/strategy invariants + Application + SQLite persistence integration tests
NairaPlan.Web.Tests      -> Strict MVVM ViewModel + Scoped service adapter tests
```

- **Primary Spotlight Pattern — Strategy Pattern:** `ILoanCalculatorStrategy` (`FlatRateLoanStrategy`, `ReducingBalanceLoanStrategy`) and `ISavingsCalculatorStrategy` (`RecurringSavingsStrategy`, `FixedDepositSavingsStrategy`) resolved dynamically from DI without `switch`/`if-else` branching inside orchestration or Views.
- **Supporting Patterns:** Per-operation `AsyncServiceScope` adapter (`ScopedScenarioService`) + `EfScenarioRepository`, Explicit Result Pattern (`CalculationResult<T>`), Strict MVVM (`CommunityToolkit.Mvvm`).
