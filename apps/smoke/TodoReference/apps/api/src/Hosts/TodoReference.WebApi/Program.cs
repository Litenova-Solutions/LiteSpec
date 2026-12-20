using System.Collections;
using System.Reflection;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using TodoReference.Platform.Http.Endpoints;
using TodoReference.Platform.Modules;
using TodoReference.Reminders;
using TodoReference.Tasks;
using TodoReference.WebApi.Composition;

var builder = WebApplication.CreateBuilder(args);

var tasks = new TasksModule();
var reminders = new RemindersModule();
builder.Services
    .AddPlatform(builder.Configuration, new BackendHostOptions(true))
    .AddModules(tasks, reminders);
builder.Services.AddWeb(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.MapOpenApi("/openapi/v1.json").AllowAnonymous();

app.UseAuthentication();
app.UseAuthorization();

app.MapEndpoints(tasks, reminders);
AllowAnonymousPublicTodoListSummary(app);

app.Run();

/// <summary>
/// The web host entry point, held open for the smoke tests.
/// </summary>
public partial class Program
{
    /// <summary>Marks the public todo list summary endpoint anonymous in the host, before any endpoint is built, while the fallback policy still requires a signed-in user for every other endpoint.</summary>
    /// <param name="app">The host application whose mapped endpoints are inspected.</param>
    private static void AllowAnonymousPublicTodoListSummary(WebApplication app)
    {
        const string publicSummaryPattern = "/api/public/todo-lists/{todoListId:guid}/summary";
        foreach (var dataSource in ((IEndpointRouteBuilder)app).DataSources)
        {
            var entriesField = dataSource.GetType().GetField("_routeEntries", BindingFlags.NonPublic | BindingFlags.Instance);
            if (entriesField?.GetValue(dataSource) is not IEnumerable entries)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                var entryType = entry.GetType();
                var pattern = entryType.GetProperty("RoutePattern")?.GetValue(entry) as RoutePattern;
                if (pattern is null || !string.Equals(pattern.RawText, publicSummaryPattern, StringComparison.Ordinal))
                {
                    continue;
                }

                var conventions = entryType.GetProperty("Conventions")?.GetValue(entry);
                var finallyConventions = entryType.GetProperty("FinallyConventions")?.GetValue(entry);
                if (conventions is null || finallyConventions is null)
                {
                    continue;
                }

                var builderConstructor = typeof(RouteHandlerBuilder)
                    .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)
                    .First(candidate => candidate.GetParameters().Length == 2);
                var builder = (RouteHandlerBuilder)builderConstructor.Invoke([conventions, finallyConventions]);
                builder.AllowAnonymous();
                return;
            }
        }

        app.Logger.LogWarning("The host found no mapped public todo list summary endpoint to mark anonymous.");
    }
}
