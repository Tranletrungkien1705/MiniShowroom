using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;

namespace MiniShowroom.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/media")]
public class MediaController(AppDbContext db) : ControllerBase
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
        if (string.IsNullOrWhiteSpace(id)) return BadRequest(new { error = "Thiếu mã ảnh." });
        var a = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a == null) return NotFound();
        db.MediaAssets.Remove(a);
        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true, id });
    }
}
