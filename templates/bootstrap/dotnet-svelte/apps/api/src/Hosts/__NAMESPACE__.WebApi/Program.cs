using LiteBus.Commands;
using LiteBus.Extensions.AspNetCore;
using LiteBus.Extensions.Microsoft.DependencyInjection;
using LiteBus.Messaging;
using LiteBus.Queries;
using LitePersist.LiteBus.Composition;
using LitePersist.LiteBus.Transactions;
using LitePersist.PostgreSql.Composition;
using LitePersist.PostgreSql.Options;
using __NAMESPACE__.Spending;
using __NAMESPACE__.Spending.Options;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=__SCOPE__;Username=postgres;Password=postgres";

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.AddRefusalProblemCatalog(static catalog => SpendingModule.ConfigureSpendingRefusalProblems(catalog));
builder.Services.AddLiteBusExceptionHandler();
builder.Services.AddOpenApi();

builder.Services.AddLitePersistPostgreSql(
    pg =>
    {
        pg.DefaultPool = new PostgresPoolOptions
        {
            ConnectionString = connectionString,
            MaxPoolSize = 32,
        };
    },
    model => SpendingModule.RegisterSpendingPersistence(model));

builder.Services.AddLitePersistLiteBus();

builder.Services.AddSpendingModule(options =>
{
    builder.Configuration.GetSection(SpendingOptions.SectionName).Bind(options);
});

builder.Services.AddLiteBus(bus =>
{
    bus.AddMessaging(static _ => { });
    bus.AddCommands(commands =>
    {
        SpendingModule.RegisterSpendingCommands(commands);
        commands.UseUnitOfWork<LitePersistUnitOfWork>();
    });
    bus.AddQueries(SpendingModule.RegisterSpendingQueries);
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health/ready", static () => TypedResults.Ok(new { status = "ready" }))
    .WithName("ReadinessCheck")
    .WithTags("Health");

app.MapSpendingEndpoints();

app.Run();
