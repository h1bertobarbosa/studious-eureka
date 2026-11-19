using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Globalization;
using EstoqueVegetal.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace EstoqueVegetal.Features.Tenancy;

public static class TenantTokenValidator
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var subjects = context.Principal!.FindAll(JwtRegisteredClaimNames.Sub).ToArray();
        var tenants = context.Principal.FindAll(TenantContext.ClaimType).ToArray();
        if (subjects.Length != 1 || tenants.Length != 1 ||
            !Guid.TryParse(subjects[0].Value, out var userId) || userId == Guid.Empty ||
            !Guid.TryParse(tenants[0].Value, out var tenantId) || tenantId == Guid.Empty)
        {
            context.Fail("Invalid authentication context.");
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(
            user => user.Id == userId && user.IsActive && user.TenantId == tenantId &&
                    db.Tenants.Any(tenant => tenant.Id == tenantId && tenant.IsActive),
            context.HttpContext.RequestAborted);
        if (user is null ||
            (context.Principal.FindFirstValue("auth_version") ?? "0") != user.AuthVersion.ToString(CultureInfo.InvariantCulture))
        {
            context.Fail("Invalid authentication context.");
            return;
        }

        // Administrative access is derived from the live account, never trusted from JWT claims.
        var identity = (ClaimsIdentity)context.Principal.Identity!;
        foreach (var claim in identity.FindAll("can_manage_users").ToArray()) identity.RemoveClaim(claim);
        if (user.IsAdmin) identity.AddClaim(new Claim("can_manage_users", "true"));
        db.TenantContext.Initialize(tenantId);
    }
}
