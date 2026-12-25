using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;
using MiniShowroom.Services;

namespace MiniShowroom.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/media")]
public class MediaController(AppDbContext db, ITenantContext tenant) : ControllerBase
{
    private static readonly HashSet<string> Allowed = ["image/png", "image/jpeg", "image/webp", "image/svg+xml"];
    private static readonly Regex DataUrl = new(@"^data:(?<ct>[\w+./-]+);base64,(?<b64>[A-Za-z0-9+/=\r\n]+)$", RegexOptions.Compiled);
    private const int MaxBase64Chars = 7_000_000; // ~5MB ảnh

    public record UploadReq(string? OwnerType, string? OwnerId, string? FileName, string? DataUrl);

    [HttpPost("upload")]
    [RequestSizeLimit(8_000_000)]
    public async Task<IActionResult> Upload([FromBody] UploadReq r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.DataUrl) || r.DataUrl.Length > MaxBase64Chars + 100)
            return BadRequest(new { error = "Ảnh trống hoặc vượt quá 5MB." });
        var m = DataUrl.Match(r.DataUrl);
        if (!m.Success || !Allowed.Contains(m.Groups["ct"].Value))
            return BadRequest(new { error = "Chỉ hỗ trợ ảnh PNG/JPEG/WebP/SVG dạng data URL base64." });
        var b64 = m.Groups["b64"].Value;
        try { _ = Convert.FromBase64String(b64); } catch (FormatException) { return BadRequest(new { error = "Dữ liệu base64 không hợp lệ." }); }

        var id = Guid.NewGuid().ToString("N");
        db.MediaAssets.Add(new MediaAsset
        {
            Id = id,
            OwnerType = Regex.Replace(r.OwnerType ?? "", @"[^\w-]", "").ToLowerInvariant(),
            OwnerId = Regex.Replace(r.OwnerId ?? "", @"[^\w-]", ""),
            ContentType = m.Groups["ct"].Value,
            Base64Data = b64,
            UpdatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return Ok(new { id, url = "/api/v1/media/" + id });
    }

    [Authorize]
    [HttpGet("/api/v1/media-bundles")]
    public async Task<IActionResult> Bundles(CancellationToken ct) =>
        Ok((await db.MediaBundles.AsNoTracking().ToListAsync(ct))
            .ToDictionary(x => x.ScopeKey, x => System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(x.Json)));

    [Authorize]
    [HttpPut("/api/v1/media-bundles")]
    [RequestSizeLimit(256_000)]
    public async Task<IActionResult> SaveBundle([FromBody] BundleReq r, CancellationToken ct)
    {
        var key = r.ScopeKey?.Trim() ?? "";
        if (key.Length is 0 or > 120) return BadRequest(new { error = "Thiếu hồ sơ gắn ảnh." });
        if (r.Bundle.ValueKind != System.Text.Json.JsonValueKind.Object) return BadRequest(new { error = "Danh sách ảnh không hợp lệ." });
        var row = await db.MediaBundles.FirstOrDefaultAsync(x => x.ScopeKey == key, ct);
        if (row is null) db.MediaBundles.Add(row = new MediaBundle { ScopeKey = key });
        row.Json = r.Bundle.GetRawText();
        row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true });
    }

    public record BundleReq(string? ScopeKey, System.Text.Json.JsonElement Bundle);

    [AllowAnonymous]
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        var a = await db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a == null) return NotFound();
        // sandbox: SVG tải trực tiếp không chạy được script.
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "public, max-age=3600";
        return File(Convert.FromBase64String(a.Base64Data), a.ContentType);
    }

    [Authorize]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        // Bảng ảnh không có cột tổ chức nên không biết ảnh của ai: chỉ tổ chức gốc được xóa.
        if (tenant.OrgId != TenantContext.DefaultOrgId) return StatusCode(StatusCodes.Status403Forbidden, new { error = SessionTenant.HomeMessage });
        if (string.IsNullOrWhiteSpace(id)) return BadRequest(new { error = "Thiếu mã ảnh." });
        var a = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a == null) return NotFound();
        db.MediaAssets.Remove(a);
        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true, id });
    }
}
