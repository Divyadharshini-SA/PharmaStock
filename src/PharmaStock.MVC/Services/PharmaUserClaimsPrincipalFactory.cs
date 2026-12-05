using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.Shared.Constants;

namespace PharmaStock.MVC.Services;

/// <summary>
/// Embeds the user's linked SupplierId as a claim in the Identity cookie &amp; principal
/// so GatewayBearerTokenHandler and OrderService enforce strict supplier isolation.
/// </summary>
public sealed class PharmaUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
{
    public PharmaUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor)
        : base(userManager, roleManager, optionsAccessor)
    {
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.SupplierId.HasValue)
        {
            identity.AddClaim(new Claim(Roles.SupplierIdClaim, user.SupplierId.Value.ToString()));
        }
        return identity;
    }
}
