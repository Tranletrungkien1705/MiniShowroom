namespace MiniShowroom.Data;

public interface ITenantContext { Guid OrgId { get; set; } }

public sealed class TenantContext : ITenantContext
{
    public static readonly Guid DefaultOrgId = new("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    public const string DefaultApiKey = "demo-showroom";
    public const string CookieName = "org_key";
    public Guid OrgId { get; set; } = DefaultOrgId;

    public static bool IsAdmin(System.Security.Claims.ClaimsPrincipal user) =>
        user.Claims.Any(c => (c.Type is "role" or System.Security.Claims.ClaimTypes.Role)
            && (c.Value.Equals("Admin", StringComparison.OrdinalIgnoreCase) || c.Value.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase)));
}
