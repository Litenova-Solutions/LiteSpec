using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Claimwick.Platform.Http;

/// <summary>One verified session: the signed-in employee and whether the sign-in grants the finance role, read by the shared binder from the request.</summary>
/// <param name="EmployeeId">The signed-in employee.</param>
/// <param name="IsFinance">Whether the verified sign-in carries the finance role.</param>
public sealed record VerifiedSession(Guid EmployeeId, bool IsFinance)
{
    /// <summary>The role the verified sign-in carries for finance staff.</summary>
    public const string FinanceRole = "finance";

    /// <summary>Binds the session from the verified sign-in, answering null when nobody signed in.</summary>
    public static ValueTask<VerifiedSession?> BindAsync(HttpContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        var raw = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(raw, out var employeeId) || employeeId == Guid.Empty)
        {
            return ValueTask.FromResult<VerifiedSession?>(null);
        }

        return ValueTask.FromResult<VerifiedSession?>(new VerifiedSession(employeeId, context.User.IsInRole(FinanceRole)));
    }
}
