using System.Globalization;

namespace NairaPlan.Domain.ValueObjects;

/// <summary>
/// Exact decimal-to-kobo financial math utilities with zero double or float precision drift.
/// </summary>
public static class MoneyMath
{
    public const decimal MaxAmountNaira = 1_000_000_000m;
    public const long MaxAmountKobo = 100_000_000_000L;
    public const decimal WithholdingTaxRate = 0.10m;
    private static readonly CultureInfo EnNg = CultureInfo.GetCultureInfo("en-NG");

    public static bool TryNairaToKobo(decimal amountNaira, out long kobo, out string? error)
    {
        if (amountNaira < 0m)
        {
            kobo = 0L;
            error = "Amount cannot be negative.";
            return false;
        }

        if (amountNaira > MaxAmountNaira)
        {
            kobo = 0L;
            error = $"Amount cannot exceed ₦{MaxAmountNaira:N0}.";
            return false;
        }

        decimal scaled = amountNaira * 100m;
        if (scaled != decimal.Truncate(scaled))
        {
            kobo = 0L;
            error = "Amounts can have at most 2 decimal places (1 kobo precision).";
            return false;
        }

        kobo = decimal.ToInt64(scaled);
        error = null;
        return true;
    }

    public static bool TryValidatePercent(decimal ratePercent, decimal maxRatePercent, out string? error)
    {
        if (ratePercent < 0m || ratePercent > maxRatePercent)
        {
            error = $"Annual interest rate must be between 0% and {maxRatePercent:0.##}%.";
            return false;
        }

        decimal scaled = ratePercent * 100m;
        if (scaled != decimal.Truncate(scaled))
        {
            error = "Interest rate can have at most 2 decimal places.";
            return false;
        }

        error = null;
        return true;
    }

    public static long RoundAwayFromZero(decimal value) =>
        (long)Math.Round(value, 0, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Computes <paramref name="baseValue"/> raised to <paramref name="exponent"/> using pure decimal multiplication.
    /// </summary>
    public static decimal PowDecimal(decimal baseValue, int exponent)
    {
        if (exponent < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(exponent), "Exponent must be non-negative.");
        }

        decimal result = 1m;
        for (int i = 0; i < exponent; i++)
        {
            result *= baseValue;
        }

        return result;
    }

    public static string FormatNaira(long kobo) =>
        (kobo / 100m).ToString("C2", EnNg).Replace("NGN", "₦");
}
