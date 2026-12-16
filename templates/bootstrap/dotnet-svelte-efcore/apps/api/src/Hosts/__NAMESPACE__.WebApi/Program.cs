using __NAMESPACE__.Health;
using __NAMESPACE__.Platform.Http;
using __NAMESPACE__.Platform.Modules;
using __NAMESPACE__.Platform.Persistence;
using __NAMESPACE__.WebApi.Composition;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

HostTelemetry.UseW3cTraceContext();

var builder = WebApplication.CreateBuilder(args);
builder.AddTelemetry("__SCOPE__-api");

var health = new HealthModule();
builder.Services
    .AddPlatform(builder.Configuration, new BackendHostOptions(builder.Environment.IsDevelopment()))
    .AddModules(health);
builder.Services.AddWeb(builder.Configuration);
#if DEBUG
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddDevelopmentSignIn();
}
#else
// A release build registers authentication with no scheme: the fallback
// policy then refuses every caller until the product adds its own sign-in
// scheme. No development shortcut compiles into this build.
builder.Services.AddAuthentication();
#endif

var app = builder.Build();

if (args.Contains("--migrate"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var context = scope.ServiceProvider.GetRequiredService<__NAMESPACE__DbContext>();
    await context.Database.MigrateAsync();
    return;
}

app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.UseCors(WebApiComposition.DevCorsPolicy);
    app.MapOpenApi("/openapi/v1.json").AllowAnonymous();
}

app.UseAuthentication();
app.UseAuthorization();

#if DEBUG
if (app.Environment.IsDevelopment())
{
    app.MapDevelopmentSignIn();
}
#endif

app.MapHealth();
app.MapEndpoints(health);

app.Run();

/// <summary>
/// The web host entry point, held open for the book and the checks.
/// </summary>
public partial class Program;
