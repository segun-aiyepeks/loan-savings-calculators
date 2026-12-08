# Architectural & Product Decisions (`Loan and Savings Calculators` — NairaPlan)

This log records all settled architecture, financial calculation, persistence, and UI decisions for Project 05.

---

## ADR-01: EF Core + SQLite Saved Quotes & Side-by-Side Comparison

- **Decision:** Persist named Loan and Savings calculator quotes (`SavedScenario`, `CALC-0001` codes) in SQLite via EF Core (`data/nairaplan.db`), and allow users to reload quotes, delete quotes, or compare two loan structures side by side.
- **Options considered:**
  - *(A — Chosen)* EF Core + SQLite saved scenarios & side-by-side comparison.
  - *(B)* Stateless in-memory calculator only.
  - *(C)* Browser `localStorage` only.
- **Why:** Keeps the full 4-layer architecture (`Domain → Application → Infrastructure → Web`) intact and mirrors real bank/MFB lending portals where relationship managers store and compare customer quotes across sessions.

---

## ADR-02: Dual Nigerian Retail Savings Modes (`RecurringTarget` + `FixedDeposit`) with Optional `10%` WHT

- **Decision:** Support both **Recurring / Target Savings** (monthly deposits compounded monthly) and **Fixed Deposit** (lump-sum deposit compounded monthly or paid out as simple interest at maturity), with an explicit toggle for **10% Nigerian Withholding Tax (WHT)** on interest earned.
- **Options considered:**
  - *(A — Chosen)* Dual modes (`RecurringTarget` + `FixedDeposit`) with optional `10%` WHT.
  - *(B)* Recurring monthly savings only.
  - *(C)* Full `Actual/365` daily accrual calendar + early liquidation penalty engine.
- **Why:** Covers both primary Nigerian retail deposit products cleanly while demonstrating Strategy polymorphism across both calculators without pulling full core-banking date-calendar complexity into Phase 1.

---

## ADR-03: Exact Integer `long` Kobo Rows + `MidpointRounding.AwayFromZero` + Final-Installment Residual Absorption

- **Decision:** Store and compute schedule line amounts in exact integer kobo (`long`, `1 NGN = 100 kobo`) rounded `MidpointRounding.AwayFromZero`, and absorb any `±1–5` kobo cumulative rounding drift on the final loan installment (`Period == TenorMonths`).
- **Options considered:**
  - *(A — Chosen)* Per-row integer kobo (`AwayFromZero`) + final-month residual absorption to `₦0.00`.
  - *(B)* Compute unrounded `decimal` rows and round only when formatting text.
  - *(C)* Banker's rounding (`ToEven`) without final-month absorption.
- **Why:** Guarantees borrower loans terminate at **exact `₦0.00` closing balance** (`Opening - PrincipalPaid == Closing == 0` at maturity) and ensures the sum of displayed schedule columns strictly matches the KPI summary cards with zero floating/display discrepancy.

---

## ADR-04: Pure `decimal` Iterative Compounding (`PowDecimal`, Zero `double` / `float`)

- **Decision:** Implement `(1 + r)^n` compounding for reducing-balance EMI and monthly savings compounding via pure `decimal` iterative multiplication (`MoneyMath.PowDecimal`), banning `double`, `float`, and `Math.Pow`.
- **Why:** Enforces `AGENTS.md` Section 4 (*Money is `decimal`, never `double` or `float`*) and eliminates binary floating-point approximation drift on long tenors (up to `360` months).

---

## ADR-05: Dual Strategy Pattern (`ILoanCalculatorStrategy` & `ISavingsCalculatorStrategy`)

- **Decision:** Model loan math (`FlatRateLoanStrategy`, `ReducingBalanceLoanStrategy`) and savings math (`RecurringSavingsStrategy`, `FixedDepositSavingsStrategy`) behind Strategy interfaces resolved from DI via `CalculatorStrategyResolver`.
- **Why:** Isolates each financial formula, rounding rule, and edge case behind a small cohesive interface so adding a third loan model (e.g., *Moratorium / Balloon*) or savings model requires zero changes to Views or application orchestration.

---

## ADR-06: Material 3 + iOS HIG Fintech Aesthetic (`NairaPlan`)

- **Decision:** Style the MudBlazor + Blazor Server UI using Material 3 components and iOS Human Interface Guidelines with an accessible emerald-and-slate fintech palette (`#0B6E4F` primary, `#0F172A` ink, `#FFFFFF` cards over `#F8FAFC`, `tabular-nums` alignment on all monetary tables), strictly omitting glow shadows and glassmorphism.
- **Why:** High-legibility numeric tables, crisp spacing, and uncluttered inputs keep relationship managers and customers focused on rates, cashflows, and total cost of credit (`Hick's Law`).

---

## ADR-07: Store Quote Inputs + Headline Snapshots; Recompute Schedules Deterministically on Load

- **Decision:** Persist validated input parameters plus headline kobo KPIs (`HeadlineMonthlyOrContributionKobo`, `TotalInterestOrNetInterestKobo`, `FinalAmountKobo`) in `SavedScenarios`, rather than serializing 360 schedule rows per saved quote.
- **Why:** Keeps SQLite lightweight and fast even for 30-year (`360`-month) quotes while preserving fast table search/comparison and deterministic full-schedule reconstruction via Domain calculators.

---

## ADR-08: Monthly Accrual Tracking Rows on `FixedDeposit` (`AtMaturity`)

- **Decision:** In `FixedDeposit` with `AtMaturity` payout, render monthly tracking rows (`Month 1 .. TenorMonths`) displaying simple accrued monthly interest without mid-term compounding, while crediting the net accrued interest to balance on the final maturity row (`Period == TenorMonths`).
- **Options considered:**
  - *(A — Chosen)* Monthly accrual tracking rows (`Month 1..N`) with balance credit at maturity.
  - *(B)* Single summary row at `Period = TenorMonths`.
- **Why:** Keeps schedule structure uniform across all Savings modes, makes the mathematical yield difference vs. `Monthly` compounding immediately clear, and answers mid-tenor accrual questions clearly with an explicit status indicator (*Accrued* vs. *Credited at Maturity*).

---

## ADR-09: Load Saved Quote Enters Edit Mode (Overwrite in Place + "New Quote")

- **Decision:** Loading an existing `SavedScenario` (`CALC-xxxx`) opens it in edit mode so clicking **Update Quote** overwrites that scenario's parameters and headline snapshots in place (updating `UpdatedAtUtc`), while a dedicated **New Quote** action clears edit selection so users can save a fresh quote.
- **Why:** Matches user intent when tweaking an existing customer quote without cluttering the list with duplicates, while still letting users explicitly start a fresh `CALC-xxxx` quote whenever needed.

---

## ADR-10: Same-Type Side-by-Side Comparison on Saved Quotes

- **Decision:** On **Saved Quotes**, allow selecting any **2 Loan quotes** OR any **2 Savings quotes** for side-by-side comparison, while blocking mixed Loan-vs-Savings comparisons with an inline warning.
- **Options considered:**
  - *(A — Chosen)* Same-type 2-quote comparison (`Loan vs. Loan` and `Savings vs. Savings`).
  - *(B)* `Loan vs. Loan` comparison only.
- **Why:** Lets customers compare competing loan offers and competing savings/fixed-deposit offers using one clean comparison card layout without mixing incompatible metrics.
