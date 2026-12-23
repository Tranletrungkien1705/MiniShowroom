using System.Data.Common;
using MiniShowroom.Data;

namespace MiniShowroom.Endpoints;

/// <summary>Tổ chức của request cho các bảng SQL thô (không qua bộ lọc của EF).</summary>
internal static class ShowroomOrgScope
{
    private static readonly AsyncLocal<string?> Org = new();
    public static readonly string DefaultOrg = TenantContext.DefaultOrgId.ToString();
    public static string Current => Org.Value ?? DefaultOrg;

    public static RouteGroupBuilder WithShowroomOrg(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (ctx, next) =>
        {
            Org.Value = ctx.HttpContext.RequestServices.GetRequiredService<ITenantContext>().OrgId.ToString();
            return await next(ctx);
        });
        return group;
    }

    /// <summary>Dữ liệu mẫu luôn thuộc tổ chức mặc định, dù tổ chức nào mở màn này trước.</summary>
    public static void UseDefault() => Org.Value = null;

    public static async Task EnsureColumnAsync(DbConnection conn, bool isPg, string table, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        if (isPg)
        {
            cmd.CommandText = $"ALTER TABLE {table} ADD COLUMN IF NOT EXISTS OrgId TEXT NOT NULL DEFAULT '{DefaultOrg}'";
        }
        else
        {
            cmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = 'OrgId'";
            if (Convert.ToInt64(await cmd.ExecuteScalarAsync(ct)) > 0) return;
            cmd.CommandText = $"ALTER TABLE {table} ADD COLUMN OrgId TEXT NOT NULL DEFAULT '{DefaultOrg}'";
        }
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
