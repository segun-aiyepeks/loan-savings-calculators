namespace NairaPlan.Domain.Rules;

/// <summary>
/// Classifies expected Domain rule violations without throwing exceptions.
/// </summary>
public enum DomainFailureKind
{
    None = 0,
    Validation = 1,
    NotFound = 2,
    InvalidState = 3
}

/// <summary>
/// Explicit Domain operation outcome without payload.
/// </summary>
public sealed record DomainRuleResult(
    bool IsSuccess,
    DomainFailureKind FailureKind = DomainFailureKind.None,
    string? ErrorMessage = null)
{
    public static DomainRuleResult Success() => new(true);

    public static DomainRuleResult Failure(DomainFailureKind kind, string message) =>
        new(false, kind, message);
}

/// <summary>
/// Explicit Domain operation outcome carrying a typed value on success.
/// </summary>
public sealed record DomainRuleResult<T>(
    bool IsSuccess,
    T? Value = default,
    DomainFailureKind FailureKind = DomainFailureKind.None,
    string? ErrorMessage = null)
{
    public static DomainRuleResult<T> Success(T value) => new(true, value);

    public static DomainRuleResult<T> Failure(DomainFailureKind kind, string message) =>
        new(false, default, kind, message);
}
