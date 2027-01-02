using LiteBus.Commands;
using LiteBus.Extensions.AspNetCore;
using LiteBus.Extensions.Microsoft.DependencyInjection;
using LiteBus.Messaging;
using LiteBus.Queries;
using LitePersist.LiteBus.Composition;
using LitePersist.LiteBus.Transactions;
using LitePersist.PostgreSql.Composition;
using LitePersist.PostgreSql.Options;
using __NAMESPACE__.Ordering;
using __NAMESPACE__.Ordering.Options;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=__SCOPE__;Username=postgres;Password=postgres";

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.AddRefusalProblemCatalog(static catalog => OrderingModule.ConfigureOrderingRefusalProblems(catalog));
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
    model => OrderingModule.RegisterOrderingPersistence(model));

builder.Services.AddLitePersistLiteBus();

builder.Services.AddOrderingModule(options =>
{
    builder.Configuration.GetSection(OrderingOptions.SectionName).Bind(options);
});

builder.Services.AddLiteBus(bus =>
{
    bus.AddMessaging(static _ => { });
    bus.AddCommands(commands =>
    {
        OrderingModule.RegisterOrderingCommands(commands);
        commands.UseUnitOfWork<LitePersistUnitOfWork>();
    });
    bus.AddQueries(OrderingModule.RegisterOrderingQueries);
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

app.MapOrderingEndpoints();

app.Run();
