using Microsoft.Extensions.DependencyInjection;
using NairaPlan.Application.Abstractions;
using NairaPlan.Application.Services;
using NairaPlan.Domain.Calculators;
using NairaPlan.Domain.Calculators.Strategies;

namespace NairaPlan.Application;

/// <summary>
/// Registers Domain Strategy implementations and Application services.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ILoanCalculatorStrategy, ReducingBalanceLoanStrategy>();
        services.AddScoped<ILoanCalculatorStrategy, FlatRateLoanStrategy>();

        services.AddScoped<ISavingsCalculatorStrategy, RecurringSavingsStrategy>();
        services.AddScoped<ISavingsCalculatorStrategy, FixedDepositSavingsStrategy>();

        services.AddScoped<ICalculatorStrategyResolver, CalculatorStrategyResolver>();
        services.AddScoped<ICalculatorService, CalculatorService>();
        services.AddScoped<ISavedScenarioService, SavedScenarioService>();

        return services;
    }
}
