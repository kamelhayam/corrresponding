using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Web.Data;

public class AppUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<AppUser, IdentityRole>
{
    public AppUserClaimsPrincipalFactory(
        UserManager<AppUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> options)
        : base(userManager, roleManager, options) { }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        identity.AddClaim(new Claim("EmpCode", user.EmpCode.ToString()));
        identity.AddClaim(new Claim("FullName", user.FullNameAr ?? string.Empty));
        if (user.DepartmentId.HasValue)
            identity.AddClaim(new Claim("DeptId", user.DepartmentId.Value.ToString()));

        return identity;
    }
}