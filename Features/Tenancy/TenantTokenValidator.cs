using System.IdentityModel.Tokens.Jwt;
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
        var activeMembership = await db.Users.AsNoTracking().AnyAsync(
            user => user.Id == userId && user.IsActive && user.TenantId == tenantId &&
                    db.Tenants.Any(tenant => tenant.Id == tenantId && tenant.IsActive),
            context.HttpContext.RequestAborted);
        if (!activeMembership)
        {
            context.Fail("Invalid authentication context.");
            return;
        }

        db.TenantContext.Initialize(tenantId);
    }
}
