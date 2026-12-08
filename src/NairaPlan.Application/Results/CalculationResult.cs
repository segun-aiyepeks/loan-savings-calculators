using NairaPlan.Domain.Rules;

namespace NairaPlan.Application.Results;

public enum CalculationFailureKind
{
    None = 0,
    Validation = 1,
    NotFound = 2,
    InvalidState = 3,
    UnexpectedError = 4
}

public sealed record CalculationResult(
    bool IsSuccess,
    CalculationFailureKind FailureKind = CalculationFailureKind.None,
    string? ErrorMessage = null)
{
    public static CalculationResult Success() => new(true);

    public static CalculationResult Failure(CalculationFailureKind kind, string message) =>
        new(false, kind, message);

    public static CalculationResult FromDomain(DomainRuleResult result) =>
        result.IsSuccess
            ? Success()
            : Failure(MapFailureKind(result.FailureKind), result.ErrorMessage ?? "Rule check failed.");

    internal static CalculationFailureKind MapFailureKind(DomainFailureKind kind) => kind switch
    {
        DomainFailureKind.Validation => CalculationFailureKind.Validation,
        DomainFailureKind.NotFound => CalculationFailureKind.NotFound,
        DomainFailureKind.InvalidState => CalculationFailureKind.InvalidState,
        _ => CalculationFailureKind.UnexpectedError
    };
}

public sealed record CalculationResult<T>(
    bool IsSuccess,
    T? Value = default,
    CalculationFailureKind FailureKind = CalculationFailureKind.None,
    string? ErrorMessage = null)
{
    public static CalculationResult<T> Success(T value) => new(true, value);

    public static CalculationResult<T> Failure(CalculationFailureKind kind, string message) =>
        new(false, default, kind, message);

    public static CalculationResult<T> FromDomain(DomainRuleResult<T> result) =>
        result.IsSuccess && result.Value is not null
            ? Success(result.Value)
            : Failure(CalculationResult.MapFailureKind(result.FailureKind), result.ErrorMessage ?? "Rule check failed.");
}
