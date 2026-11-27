using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Claimwick.Platform.Http;

/// <summary>One verified session: the signed-in employee the shared binder read from the request.</summary>
public sealed record VerifiedSession(Guid EmployeeId)
{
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

        return ValueTask.FromResult<VerifiedSession?>(new VerifiedSession(employeeId));
    }
}
