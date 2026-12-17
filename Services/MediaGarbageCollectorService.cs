using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;

namespace MiniShowroom.Services;

/// <summary>
/// Dọn dẹp định kỳ mỗi 24 giờ các bản ghi MediaAssets mồ côi (không bắt đầu bằng "seed-",
/// cũ hơn 24 giờ và không còn được Models.ImageUrl tham chiếu), tối đa 200 bản ghi mỗi chu kỳ.
/// </summary>
public sealed class MediaGarbageCollectorService(
    IServiceScopeFactory scopeFactory,
    ILogger<MediaGarbageCollectorService> logger) : BackgroundService
{
    private const int BatchLimit = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        await RunCleanupCycleAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunCleanupCycleAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException ex) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown
            logger.LogDebug(ex, "MediaGarbageCollector stopped on host cancellation.");
        }
    }

    private async Task RunCleanupCycleAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var cutoff = DateTime.UtcNow.AddHours(-24);

            var referencedUrls = (await db.Models
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(m => m.ImageUrl != null && m.ImageUrl != "")
                    .Select(m => m.ImageUrl!)
                    .Distinct()
                    .ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var candidateIds = await db.MediaAssets
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(m => !m.Id.StartsWith("seed-") && m.UpdatedAtUtc < cutoff)
                .Select(m => m.Id)
                .ToListAsync(ct);

            var orphanIds = candidateIds
                .Where(id => !referencedUrls.Contains($"/api/v1/media/{id}"))
                .Take(BatchLimit)
                .ToList();

            if (orphanIds.Count == 0)
            {
                return;
            }

            var deleted = await db.MediaAssets
                .IgnoreQueryFilters()
                .Where(m => orphanIds.Contains(m.Id))
                .ExecuteDeleteAsync(ct);

            logger.LogInformation("MediaGarbageCollector deleted {DeletedCount} orphaned MediaAssets.", deleted);
        }
        catch (OperationCanceledException ex) when (ct.IsCancellationRequested)
        {
            // Normal shutdown
            logger.LogDebug(ex, "MediaGarbageCollector cleanup cycle cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MediaGarbageCollector cleanup cycle failed.");
        }
    }
}
