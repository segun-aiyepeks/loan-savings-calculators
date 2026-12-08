using Microsoft.Data.Sqlite;
using MudBlazor.Services;
using NairaPlan.Application;
using NairaPlan.Application.Abstractions;
using NairaPlan.Infrastructure;
using NairaPlan.Infrastructure.Persistence;
using NairaPlan.Web.Components;
using NairaPlan.Web.Services;
using NairaPlan.Web.ViewModels;

var builder = WebApplication.CreateBuilder(args);

string rawConnectionString = builder.Configuration.GetConnectionString("NairaPlan")
    ?? "Data Source=../../data/nairaplan.db";

var connectionBuilder = new SqliteConnectionStringBuilder(rawConnectionString);
if (!Path.IsPathRooted(connectionBuilder.DataSource))
{
    connectionBuilder.DataSource = Path.GetFullPath(
        Path.Combine(builder.Environment.ContentRootPath, connectionBuilder.DataSource));
}

string? dbDirectory = Path.GetDirectoryName(connectionBuilder.DataSource);
if (!string.IsNullOrWhiteSpace(dbDirectory))
{
    Directory.CreateDirectory(dbDirectory);
}

string resolvedConnectionString = connectionBuilder.ConnectionString;

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.AddInfrastructure(resolvedConnectionString);
builder.Services.AddApplication();

// ScopedScenarioService opens short-lived AsyncServiceScopes per DB call so circuits stay fresh,
// while each browser tab's NairaPlanWorkspaceViewModel keeps its own isolated calculator inputs.
builder.Services.AddSingleton<ScopedScenarioService>();
builder.Services.AddScoped(sp =>
    new NairaPlanWorkspaceViewModel(
        sp.GetRequiredService<ICalculatorService>(),
        sp.GetRequiredService<ScopedScenarioService>(),
        sp.GetRequiredService<ILogger<NairaPlanWorkspaceViewModel>>()));

var app = builder.Build();

await using (AsyncServiceScope startupScope = app.Services.CreateAsyncScope())
{
    NairaPlanSeeder seeder = startupScope.ServiceProvider.GetRequiredService<NairaPlanSeeder>();
    await seeder.SeedAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
