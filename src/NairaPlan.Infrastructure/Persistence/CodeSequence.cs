namespace NairaPlan.Infrastructure.Persistence;

/// <summary>
/// Persistent transactional sequence counter for human-readable scenario codes (e.g. CALC-0001).
/// </summary>
public sealed class CodeSequence
{
    public string Key { get; set; } = string.Empty;

    public int LastNumber { get; set; }
}
