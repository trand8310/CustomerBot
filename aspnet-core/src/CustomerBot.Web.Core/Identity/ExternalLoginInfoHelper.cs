using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;

namespace CustomerBot.Identity
{
    public static class ExternalLoginInfoHelper
    {
        public static string GetDisplayNameFromClaims(IEnumerable<Claim> claims)
        {
            var name = claims.FirstOrDefault(claim => claim.Type == ClaimTypes.Name)?.Value?.Trim();
            if (!string.IsNullOrEmpty(name)) return name;

            // Some providers only supply separate name claims.
            return string.Join(" ", claims.Where(claim => claim.Type == ClaimTypes.GivenName || claim.Type == ClaimTypes.Surname)
                .OrderBy(claim => claim.Type == ClaimTypes.Surname)
                .Select(claim => claim.Value.Trim()).Where(value => value.Length > 0).Distinct());
        }
    }
}
