using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MiniShowroom.Data;
using Npgsql;
using Serilog;

namespace MiniShowroom.Endpoints;

public static class TradeInAppraisalEndpoints
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> InitLocks = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, bool> InitializedConns = new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static readonly IReadOnlyList<CategorySpec> StandardCategories =
    [
        new("ENGINE_TRANSMISSION", "Động cơ & Hộp số", 1, 35),
        new("CHASSIS_SAFETY", "Khung gầm & An toàn (không đâm đụng/ngập nước)", 2, 35),
        new("EXTERIOR_PAINT", "Ngoại thất & Sơn zin", 3, 25),
        new("INTERIOR_ELECTRICAL", "Nội thất & Điện", 4, 25),
        new("TIRES_BRAKES_SUSPENSION", "Lốp, Phanh & Hệ thống treo", 5, 20),
        new("LEGAL_HISTORY", "Hồ sơ pháp lý & Lịch sử bảo dưỡng", 6, 20)
    ];

    public static void MapTradeInAppraisalEndpoints(this WebApplication app, string connectionString)
    {
        var group = app.MapGroup("/api/v1/trade-in")
            .WithTags("160-Point Used-Car Trade-In Appraisal & Contract Offset")
            .RequireAuthorization()
            .WithShowroomOrg();

        group.MapGet("/summary", async (CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var rows = await LoadAppraisalsAsync(connectionString, null, null, null, ct);

            var totalCount = rows.Count;
            var pendingCount = rows.Count(x => x.Status == "PendingApproval");
            var approvedCount = rows.Count(x => x.Status == "Approved");
            var offsetCount = rows.Count(x => x.Status == "OffsetApplied");
            var rejectedCount = rows.Count(x => x.Status == "Rejected");
            var redFlagCount = rows.Count(x => x.FloodDamage || x.StructuralFrameDamage);

            var qualifiedCount = rows.Count(x => IsQualified135(x.TotalScore, x.FloodDamage, x.StructuralFrameDamage));
            var qualifiedRatePct = totalCount > 0
                ? Math.Round(qualifiedCount / (decimal)totalCount * 100m, 1)
                : 0m;
            var avgScore160 = totalCount > 0
                ? Math.Round(rows.Average(x => (decimal)x.TotalScore), 1)
                : 0m;

            var totalAcquisitionValueVnd = rows
                .Where(x => x.Status is "Approved" or "OffsetApplied")
                .Sum(x => x.ApprovedOfferVnd > 0 ? x.ApprovedOfferVnd : x.RecommendedOfferVnd);
            var totalRecommendedPipelineVnd = rows
                .Where(x => x.Status != "Rejected")
                .Sum(x => x.RecommendedOfferVnd);
            var totalContractOffsetVnd = rows
                .Where(x => x.Status == "OffsetApplied")
                .Sum(x => x.ContractOffsetVnd);

            return Results.Ok(new
            {
                totalAppraisals = totalCount,
                pendingApprovalCount = pendingCount,
                approvedCount,
                offsetAppliedCount = offsetCount,
                rejectedCount,
                redFlagCount,
                totalAcquisitionValueVnd,
                totalRecommendedPipelineVnd,
                totalContractOffsetVnd,
                qualifiedCount,
                qualifiedRatePct,
                avgScore160,
                maxPossibleScore = 160,
                categories = StandardCategories
            });
        });

        group.MapGet("/appraisals", async (string? q, string? status, string? grade, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var all = await LoadAppraisalsAsync(connectionString, null, null, null, ct);
            var filtered = FilterAppraisals(all, q, status, grade);
            var checklistByAppraisal = await LoadAllChecklistItemsAsync(connectionString, ct);
            var auditCounts = await LoadAuditCountsAsync(connectionString, ct);

            var items = filtered
                .Select(a => EnrichAppraisalDto(
                    a,
                    checklistByAppraisal.GetValueOrDefault(a.Id, []),
                    auditCounts.GetValueOrDefault(a.Id, 0)))
                .ToList();

            var statusCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["PendingApproval"] = all.Count(x => x.Status == "PendingApproval"),
                ["Approved"] = all.Count(x => x.Status == "Approved"),
                ["OffsetApplied"] = all.Count(x => x.Status == "OffsetApplied"),
                ["Rejected"] = all.Count(x => x.Status == "Rejected")
            };

            var gradeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["A"] = all.Count(x => x.Grade == "A"),
                ["B"] = all.Count(x => x.Grade == "B"),
                ["C"] = all.Count(x => x.Grade == "C"),
                ["Reject"] = all.Count(x => x.Grade == "Reject")
            };

            return Results.Ok(new
            {
                items,
                total = items.Count,
                statusCounts,
                gradeCounts,
                categories = StandardCategories
            });
        });

        group.MapGet("/appraisals/{id:long}", async (long id, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var row = await GetAppraisalByIdAsync(connectionString, id, ct);
            if (row is null)
            {
                return Results.NotFound(new { error = "Không tìm thấy hồ sơ thẩm định xe cũ." });
            }

            var checklist = await LoadChecklistByAppraisalIdAsync(connectionString, id, ct);
            var auditCounts = await LoadAuditCountsAsync(connectionString, ct);

            return Results.Ok(EnrichAppraisalDto(row, checklist, auditCounts.GetValueOrDefault(id, 0)));
        });

        group.MapPost("/appraisals", async (CreateAppraisalRequest req, HttpContext http, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            if (req is null)
            {
                return Results.BadRequest(new { error = "Dữ liệu hồ sơ thẩm định không hợp lệ." });
            }

            if (string.IsNullOrWhiteSpace(req.ModelName))
            {
                return Results.BadRequest(new { error = "Vui lòng nhập tên dòng xe thẩm định." });
            }

            if (string.IsNullOrWhiteSpace(req.PlateNumber))
            {
                return Results.BadRequest(new { error = "Vui lòng nhập biển số xe cũ." });
            }

            if (req.MarketPriceVnd <= 0)
            {
                return Results.BadRequest(new { error = "Giá thị trường tham chiếu phải lớn hơn 0." });
            }

            if (req.RefurbCostVnd < 0 || req.TargetMarginVnd < 0)
            {
                return Results.BadRequest(new { error = "Chi phí dọn xe và biên lợi nhuận mục tiêu không được âm." });
            }

            var checklist = BuildChecklistFromRequest(req.Categories);
            var totalScore = checklist.Sum(c => c.Score);
            var floodDamage = req.FloodDamage;
            var frameDamage = req.StructuralFrameDamage;
            var (grade, redFlagWarning) = ComputeGradeAndWarning(totalScore, floodDamage, frameDamage);

            var recommendedOffer = Math.Max(0L, req.MarketPriceVnd - req.RefurbCostVnd - req.TargetMarginVnd);
            var initialStatus = (floodDamage || frameDamage || grade == "Reject") ? "Rejected" : "PendingApproval";
            var actor = ResolveActorName(http, req.AppraiserName);
            var actorRole = ResolveActorRole(http, null);
            var nowUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

            var code = await GenerateAppraisalCodeAsync(connectionString, ct);
            var plate = req.PlateNumber.Trim().ToUpperInvariant();
            var vin = string.IsNullOrWhiteSpace(req.Vin)
                ? $"VN{DateTime.UtcNow:yyMMddHHmmss}{Random.Shared.Next(100, 999)}"
                : req.Vin.Trim().ToUpperInvariant();
            var brand = string.IsNullOrWhiteSpace(req.Brand) ? ExtractBrand(req.ModelName) : req.Brand.Trim();
            var modelYear = req.ModelYear is >= 2005 and <= 2027 ? req.ModelYear : DateTime.UtcNow.Year - 3;
            var mileageKm = Math.Max(0, req.MileageKm);
            var color = string.IsNullOrWhiteSpace(req.ExteriorColor) ? "Trắng Ngọc Trai" : req.ExteriorColor.Trim();
            var customerName = string.IsNullOrWhiteSpace(req.CustomerName) ? "Khách đổi xe Showroom" : req.CustomerName.Trim();
            var customerPhone = string.IsNullOrWhiteSpace(req.CustomerPhone) ? "0900000000" : req.CustomerPhone.Trim();
            var branchName = string.IsNullOrWhiteSpace(req.BranchName) ? "SR Cầu Giấy" : req.BranchName.Trim();
            var note = !string.IsNullOrWhiteSpace(req.Note)
                ? req.Note.Trim()
                : (!string.IsNullOrWhiteSpace(redFlagWarning)
                    ? redFlagWarning
                    : $"Hoàn tất giám định 160 hạng mục ({totalScore}/160đ · Hạng {grade}).");

            var newId = await InsertAppraisalAsync(
                connectionString,
                new AppraisalRow(
                    Id: 0,
                    AppraisalCode: code,
                    PlateNumber: plate,
                    Vin: vin,
                    Brand: brand,
                    ModelName: req.ModelName.Trim(),
                    ModelYear: modelYear,
                    MileageKm: mileageKm,
                    ExteriorColor: color,
                    CustomerName: customerName,
                    CustomerPhone: customerPhone,
                    AppraiserName: actor,
                    BranchName: branchName,
                    TotalScore: totalScore,
                    Grade: grade,
                    FloodDamage: floodDamage,
                    StructuralFrameDamage: frameDamage,
                    RedFlagWarning: redFlagWarning,
                    MarketPriceVnd: req.MarketPriceVnd,
                    RefurbCostVnd: req.RefurbCostVnd,
                    TargetMarginVnd: req.TargetMarginVnd,
                    RecommendedOfferVnd: recommendedOffer,
                    ApprovedOfferVnd: 0L,
                    ExecutiveOverride: false,
                    Status: initialStatus,
                    LinkedContractCode: "",
                    NewCarModelName: "",
                    NewCarPriceVnd: 0L,
                    ContractOffsetVnd: 0L,
                    RemainingCashDueVnd: 0L,
                    OffsetAppliedAtUtc: "",
                    UpdatedBy: actor,
                    UpdatedAtUtc: nowUtc,
                    Note: note),
                checklist,
                ct);

            var created = (await GetAppraisalByIdAsync(connectionString, newId, ct))!;
            var createdChecklist = await LoadChecklistByAppraisalIdAsync(connectionString, newId, ct);

            var initialBefore = new Dictionary<string, object?>
            {
                ["status"] = "New",
                ["grade"] = "Chưa chấm",
                ["totalScore"] = 0,
                ["recommendedOfferVnd"] = 0L,
                ["approvedOfferVnd"] = 0L,
                ["floodDamage"] = false,
                ["structuralFrameDamage"] = false
            };
            var afterSnap = BuildAppraisalSnapshot(created);
            var auditEntry = await InsertAuditEntryAsync(
                connectionString,
                created.Id,
                $"Khởi tạo giám định 160 điểm ({created.TotalScore}/160 · Hạng {created.Grade})",
                actor,
                actorRole,
                note,
                initialBefore,
                afterSnap,
                nowUtc,
                ct);

            return Results.Created($"/api/v1/trade-in/appraisals/{created.Id}", new
            {
                appraisal = EnrichAppraisalDto(created, createdChecklist, 1),
                warning = string.IsNullOrWhiteSpace(redFlagWarning) ? null : redFlagWarning,
                auditEntry,
                message = string.IsNullOrWhiteSpace(redFlagWarning)
                    ? $"Đã tạo hồ sơ thẩm định {created.AppraisalCode} ({created.TotalScore}/160đ · Hạng {created.Grade})."
                    : $"Đã ghi nhận {created.AppraisalCode} với CẢNH BÁO ĐỎ (Khóa hạng Reject): {redFlagWarning}"
            });
        });

        group.MapPost("/appraisals/{id:long}/approve-offer", async (
            long id,
            ApproveOfferRequest req,
            HttpContext http,
            CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var row = await GetAppraisalByIdAsync(connectionString, id, ct);
            if (row is null)
            {
                return Results.NotFound(new { error = "Không tìm thấy hồ sơ thẩm định xe cũ." });
            }

            if (row.Status == "OffsetApplied")
            {
                return Results.BadRequest(new
                {
                    code = "ALREADY_OFFSET_APPLIED",
                    error = $"Hồ sơ {row.AppraisalCode} đã cấn trừ vào hợp đồng {row.LinkedContractCode}, không thể duyệt lại giá thu mua."
                });
            }

            if (row.Status == "Approved" && req?.ExecutiveOverride != true)
            {
                return Results.BadRequest(new { code = "ALREADY_APPROVED", error = $"Hồ sơ {row.AppraisalCode} đã duyệt giá {row.ApprovedOfferVnd:N0} ₫." });
            }

            var offerVnd = req?.ApprovedOfferVnd > 0 ? req.ApprovedOfferVnd : row.RecommendedOfferVnd;
            if (offerVnd <= 0)
            {
                return Results.BadRequest(new { error = "Giá thu mua phê duyệt phải lớn hơn 0 VNĐ." });
            }

            var executiveOverride = req?.ExecutiveOverride == true;

            if ((row.FloodDamage || row.StructuralFrameDamage) && !executiveOverride)
            {
                return Results.BadRequest(new
                {
                    code = "RED_FLAG_VEHICLE_BLOCKED",
                    error = $"CHẶN DUYỆT: Xe {row.PlateNumber} bị gắn cờ ĐỎ ({row.RedFlagWarning}). Cần quyền Giám đốc duyệt ngoại lệ để mở khóa."
                });
            }

            if (offerVnd > row.MarketPriceVnd && !executiveOverride)
            {
                return Results.BadRequest(new
                {
                    code = "OFFER_EXCEEDS_MARKET_CEILING",
                    error = $"CHẶN VƯỢT TRẦN THỊ TRƯỜNG: Giá duyệt thu mua ({offerVnd:N0} ₫) vượt giá thị trường tham chiếu ({row.MarketPriceVnd:N0} ₫). Yêu cầu Giám đốc duyệt ngoại lệ!",
                    approvedOfferVnd = offerVnd,
                    marketPriceVnd = row.MarketPriceVnd,
                    excessVnd = offerVnd - row.MarketPriceVnd
                });
            }

            var actor = ResolveActorName(http, req?.Approver);
            var actorRole = ResolveActorRole(http, req?.ApproverRole ?? (executiveOverride ? "Giám đốc Showroom (Override)" : "Quản lý Xe đã qua sử dụng"));
            var nowUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            var beforeSnap = BuildAppraisalSnapshot(row);

            var note = !string.IsNullOrWhiteSpace(req?.Note)
                ? req.Note.Trim()
                : (executiveOverride
                    ? $"Giám đốc duyệt ngoại lệ giá thu mua {offerVnd:N0} ₫{(string.IsNullOrWhiteSpace(req?.OverrideReason) ? "" : $": {req.OverrideReason.Trim()}")}"
                    : $"Phê duyệt giá thu mua {offerVnd:N0} ₫ (Đề xuất: {row.RecommendedOfferVnd:N0} ₫).");

            await UpdateApprovalAsync(connectionString, row.Id, offerVnd, executiveOverride, "Approved", actor, nowUtc, note, ct);

            var updated = (await GetAppraisalByIdAsync(connectionString, row.Id, ct))!;
            var checklist = await LoadChecklistByAppraisalIdAsync(connectionString, row.Id, ct);
            var afterSnap = BuildAppraisalSnapshot(updated);

            var auditEntry = await InsertAuditEntryAsync(
                connectionString,
                updated.Id,
                executiveOverride ? "Duyệt ngoại lệ giá thu mua (Executive Override)" : "Phê duyệt giá thu mua xe cũ",
                actor,
                actorRole,
                note,
                beforeSnap,
                afterSnap,
                nowUtc,
                ct);

            var auditCount = (await LoadAuditCountsAsync(connectionString, ct)).GetValueOrDefault(updated.Id, 1);

            return Results.Ok(new
            {
                appraisal = EnrichAppraisalDto(updated, checklist, auditCount),
                before = beforeSnap,
                after = afterSnap,
                auditEntry,
                message = $"Đã duyệt giá thu mua {updated.AppraisalCode} ({updated.ModelName}) ở mức {offerVnd:N0} ₫."
            });
        });

        group.MapPost("/appraisals/{id:long}/offset-contract", async (
            long id,
            OffsetContractRequest req,
            HttpContext http,
            CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var row = await GetAppraisalByIdAsync(connectionString, id, ct);
            if (row is null)
            {
                return Results.NotFound(new { error = "Không tìm thấy hồ sơ thẩm định xe cũ." });
            }

            if (row.Status == "OffsetApplied")
            {
                return Results.BadRequest(new
                {
                    code = "ALREADY_OFFSET_APPLIED",
                    error = $"Hồ sơ {row.AppraisalCode} đã cấn trừ vào hợp đồng {row.LinkedContractCode}."
                });
            }

            if (row.Status != "Approved" || row.ApprovedOfferVnd <= 0)
            {
                return Results.BadRequest(new
                {
                    code = "APPROVAL_REQUIRED_BEFORE_OFFSET",
                    error = $"Hồ sơ {row.AppraisalCode} chưa được duyệt giá thu mua. Vui lòng duyệt giá trước khi cấn trừ hợp đồng xe mới."
                });
            }

            if (req is null || string.IsNullOrWhiteSpace(req.ContractCode))
            {
                return Results.BadRequest(new { error = "Vui lòng nhập mã hợp đồng xe mới (ví dụ: HDX-2026-0145)." });
            }

            if (req.NewCarPriceVnd <= 0)
            {
                return Results.BadRequest(new { error = "Giá trị hợp đồng xe mới phải lớn hơn 0 VNĐ." });
            }

            var offsetVnd = req.ContractOffsetVnd.HasValue && req.ContractOffsetVnd.Value > 0
                ? req.ContractOffsetVnd.Value
                : row.ApprovedOfferVnd;

            if (offsetVnd > row.ApprovedOfferVnd)
            {
                return Results.BadRequest(new
                {
                    code = "OFFSET_EXCEEDS_APPROVED_OFFER",
                    error = $"Số tiền cấn trừ ({offsetVnd:N0} ₫) không được vượt giá thu mua đã duyệt ({row.ApprovedOfferVnd:N0} ₫)."
                });
            }

            var remainingCashDue = Math.Max(0L, req.NewCarPriceVnd - offsetVnd);
            var contractCode = req.ContractCode.Trim().ToUpperInvariant();
            var newCarModel = string.IsNullOrWhiteSpace(req.NewCarModelName)
                ? "Hyundai Santa Fe Prestige 2026"
                : req.NewCarModelName.Trim();
            var actor = ResolveActorName(http, req.Actor);
            var actorRole = ResolveActorRole(http, req.ActorRole ?? "Kế toán Bán hàng / TVBH");
            var nowUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            var beforeSnap = BuildAppraisalSnapshot(row);

            var note = !string.IsNullOrWhiteSpace(req.Note)
                ? req.Note.Trim()
                : $"Cấn trừ trực tiếp {offsetVnd:N0} ₫ vào hợp đồng xe mới {contractCode} ({newCarModel}). Khách còn phải thanh toán {remainingCashDue:N0} ₫.";

            await UpdateOffsetContractAsync(
                connectionString,
                row.Id,
                contractCode,
                newCarModel,
                req.NewCarPriceVnd,
                offsetVnd,
                remainingCashDue,
                nowUtc,
                actor,
                note,
                ct);

            var updated = (await GetAppraisalByIdAsync(connectionString, row.Id, ct))!;
            var checklist = await LoadChecklistByAppraisalIdAsync(connectionString, row.Id, ct);
            var afterSnap = BuildAppraisalSnapshot(updated);

            var auditEntry = await InsertAuditEntryAsync(
                connectionString,
                updated.Id,
                $"Cấn trừ vào Hợp đồng xe mới {contractCode}",
                actor,
                actorRole,
                note,
                beforeSnap,
                afterSnap,
                nowUtc,
                ct);

            var auditCount = (await LoadAuditCountsAsync(connectionString, ct)).GetValueOrDefault(updated.Id, 1);

            return Results.Ok(new
            {
                appraisal = EnrichAppraisalDto(updated, checklist, auditCount),
                before = beforeSnap,
                after = afterSnap,
                auditEntry,
                message = $"Đã cấn trừ {offsetVnd:N0} ₫ từ {updated.AppraisalCode} vào HĐ {contractCode}. Còn phải thu tiền mặt/vay: {remainingCashDue:N0} ₫."
            });
        });

        group.MapPost("/appraisals/batch-approve", async (
            BatchApproveRequest req,
            HttpContext http,
            CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            if (req is null || req.Ids is null || req.Ids.Count == 0)
            {
                return Results.BadRequest(new { error = "Vui lòng chọn ít nhất 1 hồ sơ thẩm định chờ duyệt." });
            }

            var actor = ResolveActorName(http, req.Actor);
            var actorRole = ResolveActorRole(http, req.ActorRole ?? "Quản lý Xe đã qua sử dụng");
            var nowUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

            var updatedAppraisals = new List<object>();
            var auditEntries = new List<AuditDiffEntryDto>();
            long totalApprovedVnd = 0;
            int skippedCount = 0;

            foreach (var id in req.Ids.Distinct())
            {
                var row = await GetAppraisalByIdAsync(connectionString, id, ct);
                if (row is null
                    || row.Status != "PendingApproval"
                    || row.FloodDamage
                    || row.StructuralFrameDamage
                    || row.Grade == "Reject"
                    || row.RecommendedOfferVnd <= 0
                    || row.RecommendedOfferVnd > row.MarketPriceVnd)
                {
                    skippedCount++;
                    continue;
                }

                var beforeSnap = BuildAppraisalSnapshot(row);
                var note = !string.IsNullOrWhiteSpace(req.Note)
                    ? req.Note.Trim()
                    : $"Duyệt giá thu mua hàng loạt theo giá đề xuất {row.RecommendedOfferVnd:N0} ₫ (Hạng {row.Grade} · {row.TotalScore}/160đ).";

                await UpdateApprovalAsync(connectionString, row.Id, row.RecommendedOfferVnd, false, "Approved", actor, nowUtc, note, ct);

                var updated = (await GetAppraisalByIdAsync(connectionString, row.Id, ct))!;
                var checklist = await LoadChecklistByAppraisalIdAsync(connectionString, row.Id, ct);
                var afterSnap = BuildAppraisalSnapshot(updated);

                var entry = await InsertAuditEntryAsync(
                    connectionString,
                    updated.Id,
                    $"Duyệt giá thu mua hàng loạt ({updated.RecommendedOfferVnd:N0} ₫)",
                    actor,
                    actorRole,
                    note,
                    beforeSnap,
                    afterSnap,
                    nowUtc,
                    ct);

                auditEntries.Add(entry);
                totalApprovedVnd += updated.ApprovedOfferVnd;
                updatedAppraisals.Add(EnrichAppraisalDto(updated, checklist, 2));
            }

            return Results.Ok(new
            {
                updatedCount = updatedAppraisals.Count,
                skippedCount,
                totalApprovedVnd,
                updatedAppraisals,
                auditEntries,
                message = updatedAppraisals.Count > 0
                    ? $"Đã duyệt giá thu mua hàng loạt {updatedAppraisals.Count} hồ sơ (Tổng {totalApprovedVnd:N0} ₫)."
                    : "Không có hồ sơ hợp lệ nào ở trạng thái Chờ duyệt để phê duyệt."
            });
        });

        group.MapGet("/appraisals/{id:long}/audit", async (long id, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var row = await GetAppraisalByIdAsync(connectionString, id, ct);
            if (row is null)
            {
                return Results.NotFound(new { error = "Không tìm thấy hồ sơ thẩm định xe cũ." });
            }

            var entries = await LoadAuditEntriesAsync(connectionString, id, ct);
            return Results.Ok(new
            {
                appraisalId = row.Id,
                appraisalCode = row.AppraisalCode,
                plateNumber = row.PlateNumber,
                vehicleName = $"{row.ModelName} ({row.ModelYear})",
                customerName = row.CustomerName,
                entries
            });
        });
    }

    // ───────────────────────── Schema & Seeding ─────────────────────────

    private static async Task EnsureInitializedAsync(string connStr, CancellationToken ct)
    {
        if (InitializedConns.ContainsKey(connStr)) return;

        var gate = InitLocks.GetOrAdd(connStr, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (InitializedConns.ContainsKey(connStr)) return;

            var isPg = DbUtil.IsPostgres(connStr);
            await using var conn = OpenConnection(connStr, isPg);
            await conn.OpenAsync(ct);

            var idCol = isPg ? "BIGSERIAL PRIMARY KEY" : "INTEGER PRIMARY KEY AUTOINCREMENT";
            var ddl = $"""
                CREATE TABLE IF NOT EXISTS SrTradeInAppraisals (
                    Id {idCol},
                    AppraisalCode TEXT NOT NULL UNIQUE,
                    PlateNumber TEXT NOT NULL,
                    Vin TEXT NOT NULL,
                    Brand TEXT NOT NULL,
                    ModelName TEXT NOT NULL,
                    ModelYear INTEGER NOT NULL,
                    MileageKm INTEGER NOT NULL,
                    ExteriorColor TEXT NOT NULL,
                    CustomerName TEXT NOT NULL,
                    CustomerPhone TEXT NOT NULL,
                    AppraiserName TEXT NOT NULL,
                    BranchName TEXT NOT NULL,
                    TotalScore INTEGER NOT NULL,
                    Grade TEXT NOT NULL,
                    FloodDamage INTEGER NOT NULL,
                    StructuralFrameDamage INTEGER NOT NULL,
                    RedFlagWarning TEXT NOT NULL,
                    MarketPriceVnd BIGINT NOT NULL,
                    RefurbCostVnd BIGINT NOT NULL,
                    TargetMarginVnd BIGINT NOT NULL,
                    RecommendedOfferVnd BIGINT NOT NULL,
                    ApprovedOfferVnd BIGINT NOT NULL,
                    ExecutiveOverride INTEGER NOT NULL,
                    Status TEXT NOT NULL,
                    LinkedContractCode TEXT NOT NULL,
                    NewCarModelName TEXT NOT NULL,
                    NewCarPriceVnd BIGINT NOT NULL,
                    ContractOffsetVnd BIGINT NOT NULL,
                    RemainingCashDueVnd BIGINT NOT NULL,
                    OffsetAppliedAtUtc TEXT NOT NULL,
                    UpdatedBy TEXT NOT NULL,
                    UpdatedAtUtc TEXT NOT NULL,
                    Note TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS SrTradeInChecklistItems (
                    Id {idCol},
                    AppraisalId BIGINT NOT NULL,
                    CategoryCode TEXT NOT NULL,
                    CategoryName TEXT NOT NULL,
                    DisplayOrder INTEGER NOT NULL,
                    MaxPoints INTEGER NOT NULL,
                    Score INTEGER NOT NULL,
                    Findings TEXT NOT NULL,
                    EstimatedRepairVnd BIGINT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS SrTradeInAuditLogs (
                    Id {idCol},
                    AppraisalId BIGINT NOT NULL,
                    ActionLabel TEXT NOT NULL,
                    Actor TEXT NOT NULL,
                    ActorRole TEXT NOT NULL,
                    Note TEXT NOT NULL,
                    BeforeJson TEXT NOT NULL,
                    AfterJson TEXT NOT NULL,
                    CreatedAtUtc TEXT NOT NULL
                );
                """;

            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = ddl;
                await cmd.ExecuteNonQueryAsync(ct);
            }

            await ShowroomOrgScope.EnsureColumnAsync(conn, isPg, "SrTradeInAppraisals", ct);
            ShowroomOrgScope.UseDefault();

            var count = await ExecuteScalarLongAsync(conn, "SELECT COUNT(*) FROM SrTradeInAppraisals", ct);
            if (count == 0)
            {
                await SeedTradeInAppraisalsAsync(conn, isPg, ct);
            }

            InitializedConns[connStr] = true;
        }
        finally
        {
            gate.Release();
        }
    }

    private static async Task SeedTradeInAppraisalsAsync(DbConnection conn, bool isPg, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var seeds = new[]
        {
            // 1. Honda CR-V 2021 — Grade A, PendingApproval
            MakeSeed(
                code: "TD-160-2026-001", plate: "30G-884.12", vin: "RLHRW1850MY019244",
                brand: "Honda", model: "Honda CR-V 1.5L Sensing", year: 2021, mileage: 42_500, color: "Trắng Ngọc Trai",
                customer: "Nguyễn Đức Minh", phone: "0903451289", appraiser: "KTV Trần Quốc Việt", branch: "SR Phạm Văn Đồng",
                scores: [32, 33, 22, 23, 18, 19],
                findings: [
                    "Động cơ 1.5 Turbo khô ráo, hộp số CVT êm, không báo lỗi OBD.",
                    "Keo chỉ zin 100%, khung gầm nguyên bản, không dấu hiệu ngập nước.",
                    "Sơn zin 92%, trầy nhẹ cản trước góc phải.",
                    "Ghế da nguyên bản đẹp, màn hình & Honda Sensing hoạt động chuẩn.",
                    "4 lốp Michelin còn 75%, má phanh trước còn 70%.",
                    "Đủ đăng ký gốc, bảo dưỡng full lịch sử đại lý Honda đến 40.000 km."
                ],
                repairs: [0, 0, 5_500_000, 2_000_000, 4_500_000, 0],
                flood: false, frame: false,
                market: 845_000_000, refurb: 12_000_000, margin: 48_000_000,
                status: "PendingApproval", approvedOffer: 0,
                contractCode: "", newCarModel: "", newCarPrice: 0, offsetVnd: 0,
                updatedBy: "KTV Trần Quốc Việt", updatedAt: now.AddHours(-18),
                note: "Xe 1 chủ từ đầu, chạy gia đình. Đủ điều kiện thu mua chuẩn hãng."),

            // 2. Toyota Corolla Cross 2022 — Grade A, OffsetApplied
            MakeSeed(
                code: "TD-160-2026-002", plate: "51K-219.68", vin: "MR0AA8AF4N0281910",
                brand: "Toyota", model: "Toyota Corolla Cross 1.8V", year: 2022, mileage: 28_000, color: "Xám Ánh Kim",
                customer: "Trần Thị Ngọc Mai", phone: "0912883344", appraiser: "KTV Lê Anh Tuấn", branch: "SR Giải Phóng",
                scores: [33, 34, 23, 23, 18, 19],
                findings: [
                    "Động cơ 1.8V vận hành êm ái, không rò rỉ dầu.",
                    "Khung gầm nguyên zin nhà máy, ốc chân máy chưa chạm.",
                    "Sơn zin 95%, đã phủ ceramic, xước dăm nhẹ tay nắm cửa.",
                    "Nội thất da nâu còn mới 95%, điều hòa 2 vùng làm lạnh nhanh.",
                    "Lốp zin theo xe gai dày 80%, hệ thống treo chắc chắn.",
                    "Hồ sơ pháp lý sạch, còn bảo hiểm thân vỏ 8 tháng, full sổ bảo dưỡng."
                ],
                repairs: [0, 0, 4_000_000, 1_500_000, 2_500_000, 0],
                flood: false, frame: false,
                market: 780_000_000, refurb: 8_000_000, margin: 42_000_000,
                status: "OffsetApplied", approvedOffer: 730_000_000,
                contractCode: "HDX-2026-0118", newCarModel: "Toyota Innova Cross HEV 2026", newCarPrice: 990_000_000, offsetVnd: 730_000_000,
                updatedBy: "Kế toán trưởng Mai", updatedAt: now.AddDays(-2),
                note: "Đã cấn trừ 730 triệu vào HĐ xe mới HDX-2026-0118, khách tất toán chênh lệch 260 triệu."),

            // 3. Mazda CX-5 2020 — Grade C, PendingApproval
            MakeSeed(
                code: "TD-160-2026-003", plate: "30F-712.90", vin: "RN2KF4WLA0045198",
                brand: "Mazda", model: "Mazda CX-5 2.0 Premium", year: 2020, mileage: 58_200, color: "Đỏ Soul Red",
                customer: "Phạm Hoàng Long", phone: "0988112266", appraiser: "KTV Trần Quốc Việt", branch: "SR Cầu Giấy",
                scores: [29, 30, 19, 20, 16, 17],
                findings: [
                    "Động cơ SkyActiv ổn định, cần vệ sinh kim phun và thay bugi định kỳ.",
                    "Khung gầm nguyên bản, gầm sau có vết xước nhẹ do leo vỉa hè.",
                    "Sơn lại cửa sau trái và cản sau, cần đánh bóng đồng màu Soul Red.",
                    "Ghế lái hơi nhăn mép ngoài, loa Bose và HUD hoạt động bình thường.",
                    "2 lốp trước mòn 60%, cần thay mới trước khi trưng bày.",
                    "Đăng kiểm còn hạn, thiếu 1 kỳ bảo dưỡng 45.000 km tại hãng."
                ],
                repairs: [4_500_000, 1_500_000, 7_500_000, 2_500_000, 6_000_000, 0],
                flood: false, frame: false,
                market: 675_000_000, refurb: 22_000_000, margin: 43_000_000,
                status: "PendingApproval", approvedOffer: 0,
                contractCode: "", newCarModel: "", newCarPrice: 0, offsetVnd: 0,
                updatedBy: "KTV Trần Quốc Việt", updatedAt: now.AddHours(-14),
                note: "Cần dọn sơn cản sau + thay cặp lốp trước, chờ Quản lý duyệt giá thu mua."),

            // 4. Hyundai Tucson 2021 — Grade B, Approved (ready for 1-click contract offset!)
            MakeSeed(
                code: "TD-160-2026-004", plate: "30H-509.33", vin: "RLUJC81DBMN034712",
                brand: "Hyundai", model: "Hyundai Tucson 2.0 Đặc biệt", year: 2021, mileage: 46_800, color: "Đen Phantom",
                customer: "Lê Văn Thành", phone: "0977334455", appraiser: "KTV Nguyễn Hải Đăng", branch: "SR Cầu Giấy",
                scores: [31, 32, 21, 22, 17, 18],
                findings: [
                    "Động cơ 2.0 Nu êm, hộp số 6AT sang số mượt.",
                    "Khung gầm không đâm đụng, không ngập nước, keo chỉ capo nguyên bản.",
                    "Sơn zin 88%, trầy xước nhẹ ba-đờ-sốc sau.",
                    "Nội thất sạch, cửa sổ trời Panorama vận hành êm không kẹt.",
                    "Lốp còn 70%, phanh đĩa sau cần láng nhẹ.",
                    "Giấy tờ chính chủ Hà Nội, bảo dưỡng đầy đủ tại Hyundai Cầu Giấy."
                ],
                repairs: [2_000_000, 0, 5_000_000, 3_000_000, 4_000_000, 0],
                flood: false, frame: false,
                market: 760_000_000, refurb: 14_000_000, margin: 46_000_000,
                status: "Approved", approvedOffer: 700_000_000,
                contractCode: "", newCarModel: "", newCarPrice: 0, offsetVnd: 0,
                updatedBy: "QL Xe cũ Hoàng Nam", updatedAt: now.AddHours(-10),
                note: "Đã duyệt giá 700 triệu. Khách đang chọn nâng cấp lên Santa Fe Prestige 2026."),

            // 5. Kia Seltos 2022 — Grade B, PendingApproval
            MakeSeed(
                code: "TD-160-2026-005", plate: "51H-934.25", vin: "RNYEP81A5NC109822",
                brand: "Kia", model: "Kia Seltos 1.4 Turbo Premium", year: 2022, mileage: 31_400, color: "Vàng Nóc Đen",
                customer: "Võ Thị Thanh Hương", phone: "0934998877", appraiser: "KTV Lê Anh Tuấn", branch: "SR Phạm Văn Đồng",
                scores: [31, 31, 21, 21, 17, 18],
                findings: [
                    "Hộp số 7DCT hoạt động bình thường, không giật ở số thấp.",
                    "Khung gầm thẳng, không dấu hiệu thủy kích hay va chạm kết cấu.",
                    "Sơn zin 90%, móp nhẹ tai xe trước bên phụ.",
                    "Màn hình 10.25 inch sắc nét, làm mát ghế trước tốt.",
                    "Lốp Goodyear còn 75%, giảm xóc không chảy dầu.",
                    "Hồ sơ vay cũ đã giải chấp ngân hàng, đủ giấy xóa thế chấp."
                ],
                repairs: [1_500_000, 0, 4_500_000, 2_000_000, 3_000_000, 0],
                flood: false, frame: false,
                market: 615_000_000, refurb: 11_000_000, margin: 39_000_000,
                status: "PendingApproval", approvedOffer: 0,
                contractCode: "", newCarModel: "", newCarPrice: 0, offsetVnd: 0,
                updatedBy: "KTV Lê Anh Tuấn", updatedAt: now.AddHours(-8),
                note: "Xe đẹp, khách muốn đổi lên Hyundai Tucson 2026. Chờ duyệt giá thu mua."),

            // 6. Ford Ranger 2021 — Red Flag StructuralFrameDamage -> Reject
            MakeSeed(
                code: "TD-160-2026-006", plate: "29C-882.14", vin: "MNBLMFF80MW067511",
                brand: "Ford", model: "Ford Ranger Wildtrak 2.0 Bi-Turbo", year: 2021, mileage: 69_500, color: "Cam Sabre",
                customer: "Đặng Quốc Khánh", phone: "0966554433", appraiser: "KTV Nguyễn Hải Đăng", branch: "SR Giải Phóng",
                scores: [28, 12, 18, 19, 14, 15],
                findings: [
                    "Động cơ Bi-Turbo có thấm dầu nhẹ nắp giàn cò.",
                    "CẢNH BÁO ĐỎ: Phát hiện nắn chỉnh dầm dọc đầu xe bên trái và thay két nước do va chạm mạnh.",
                    "Cản trước, nắp capo và tai trái đã thay mới, lệch khe hở đèn pha.",
                    "Nội thất bám bẩn công trình, túi khí vô lăng có dấu hiệu tháo lắp.",
                    "Lốp AT mòn không đều do lệch góc đặt bánh xe, cần chỉnh thước lái.",
                    "Lịch sử bảo hiểm ghi nhận bồi thường tai nạn phần đầu năm 2024."
                ],
                repairs: [12_000_000, 28_000_000, 14_000_000, 6_000_000, 8_000_000, 0],
                flood: false, frame: true,
                market: 710_000_000, refurb: 68_000_000, margin: 52_000_000,
                status: "Rejected", approvedOffer: 0,
                contractCode: "", newCarModel: "", newCarPrice: 0, offsetVnd: 0,
                updatedBy: "KTV Nguyễn Hải Đăng", updatedAt: now.AddHours(-6),
                note: "Tự động khóa hạng Reject do phát hiện đâm đụng khung gầm đầu xe (vi phạm tiêu chuẩn đại lý)."),

            // 7. Mitsubishi Xpander 2022 — Grade B, OffsetApplied
            MakeSeed(
                code: "TD-160-2026-007", plate: "30K-145.67", vin: "MK2LRNC1WNN051822",
                brand: "Mitsubishi", model: "Mitsubishi Xpander Cross AT", year: 2022, mileage: 35_000, color: "Trắng Bạc",
                customer: "Bùi Minh Tuấn", phone: "0918776655", appraiser: "KTV Trần Quốc Việt", branch: "SR Cầu Giấy",
                scores: [31, 32, 22, 21, 17, 19],
                findings: [
                    "Động cơ 1.5 MIVEC bền bỉ, khoang máy sạch nguyên bản.",
                    "Khung gầm nguyên zin, gầm cao không cạ gầm, không ngập nước.",
                    "Sơn zin 91%, trầy nhẹ ốp cua lốp sau phải.",
                    "Nội thất 7 chỗ gọn gàng, điều hòa 2 giàn lạnh sâu.",
                    "4 lốp Bridgestone còn 75%, phanh ABS hoạt động tốt.",
                    "Giấy tờ cá nhân không chạy dịch vụ, đủ 2 chìa khóa thông minh."
                ],
                repairs: [1_000_000, 0, 4_000_000, 2_000_000, 3_000_000, 0],
                flood: false, frame: false,
                market: 585_000_000, refurb: 10_000_000, margin: 35_000_000,
                status: "OffsetApplied", approvedOffer: 540_000_000,
                contractCode: "HDX-2026-0124", newCarModel: "Hyundai Santa Fe Prestige 2026", newCarPrice: 1_265_000_000, offsetVnd: 540_000_000,
                updatedBy: "Kế toán trưởng Mai", updatedAt: now.AddDays(-1),
                note: "Đã cấn trừ 540 triệu vào HĐ HDX-2026-0124. Phần còn lại 725 triệu đang làm hồ sơ vay 3 bên."),

            // 8. VinFast VF8 2023 — Grade A, Approved
            MakeSeed(
                code: "TD-160-2026-008", plate: "30K-668.89", vin: "RLLV8ECO9PH012399",
                brand: "VinFast", model: "VinFast VF8 Eco (Kèm pin)", year: 2023, mileage: 18_600, color: "Xanh Deep Ocean",
                customer: "Hoàng Anh Dũng", phone: "0945112233", appraiser: "KTV Nguyễn Hải Đăng", branch: "SR Phạm Văn Đồng",
                scores: [33, 33, 23, 24, 19, 19],
                findings: [
                    "Mô-tơ điện & pin SOH 97.4%, phần mềm đã cập nhật bản mới nhất.",
                    "Khung gầm pin bảo vệ nguyên vẹn, không móp vỏ pin, không ngập nước.",
                    "Sơn zin 96%, thân vỏ thẳng tắp, dán PPF mặt trước.",
                    "Nội thất da vegan đẹp như mới, màn hình trung tâm 15.6 inch mượt.",
                    "Lốp Pirelli còn 85%, hệ thống phanh tái sinh & treo hoạt động êm.",
                    "Mua đứt pin có hóa đơn VAT đầy đủ, còn bảo hành hãng đến 2033."
                ],
                repairs: [0, 0, 3_500_000, 2_000_000, 3_500_000, 0],
                flood: false, frame: false,
                market: 890_000_000, refurb: 9_000_000, margin: 51_000_000,
                status: "Approved", approvedOffer: 825_000_000,
                contractCode: "", newCarModel: "", newCarPrice: 0, offsetVnd: 0,
                updatedBy: "QL Xe cũ Hoàng Nam", updatedAt: now.AddHours(-4),
                note: "Đã duyệt thu mua 825 triệu (dưới giá đề xuất 5 triệu), sẵn sàng cấn trừ hợp đồng xe mới.")
        };

        foreach (var s in seeds)
        {
            var appraisalId = await InsertAppraisalCoreAsync(conn, isPg, s.Row, s.Checklist, ct);
            var seededRow = s.Row with { Id = appraisalId };

            var beforeInit = new Dictionary<string, object?>
            {
                ["status"] = "PendingApproval",
                ["grade"] = s.Row.Grade,
                ["totalScore"] = s.Row.TotalScore,
                ["recommendedOfferVnd"] = s.Row.RecommendedOfferVnd,
                ["approvedOfferVnd"] = 0L,
                ["linkedContractCode"] = "",
                ["contractOffsetVnd"] = 0L
            };
            var afterNow = BuildAppraisalSnapshot(seededRow);

            const string auditSql = """
                INSERT INTO SrTradeInAuditLogs (AppraisalId, ActionLabel, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc)
                VALUES (@AppraisalId, @ActionLabel, @Actor, @ActorRole, @Note, @BeforeJson, @AfterJson, @CreatedAtUtc);
                """;
            await using var acmd = conn.CreateCommand();
            acmd.CommandText = auditSql;
            AddParam(acmd, "@AppraisalId", appraisalId);
            AddParam(acmd, "@ActionLabel", s.Row.Status switch
            {
                "OffsetApplied" => $"Cấn trừ vào HĐ xe mới {s.Row.LinkedContractCode}",
                "Approved" => "Phê duyệt giá thu mua xe cũ",
                "Rejected" => "Khóa hạng Reject (Cảnh báo đỏ khung gầm/ngập nước)",
                _ => "Hoàn tất giám định 160 hạng mục"
            });
            AddParam(acmd, "@Actor", s.Row.UpdatedBy);
            AddParam(acmd, "@ActorRole", s.Row.Status == "OffsetApplied" ? "Kế toán Bán hàng" : "Thẩm định viên 160 điểm");
            AddParam(acmd, "@Note", s.Row.Note);
            AddParam(acmd, "@BeforeJson", JsonSerializer.Serialize(beforeInit, JsonOpts));
            AddParam(acmd, "@AfterJson", JsonSerializer.Serialize(afterNow, JsonOpts));
            AddParam(acmd, "@CreatedAtUtc", s.Row.UpdatedAtUtc);
            await acmd.ExecuteNonQueryAsync(ct);
        }
    }

    // ───────────────────────── Data Access Helpers ─────────────────────────

    private static async Task<List<AppraisalRow>> LoadAppraisalsAsync(
        string connStr,
        string? q,
        string? status,
        string? grade,
        CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var rows = new List<AppraisalRow>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, AppraisalCode, PlateNumber, Vin, Brand, ModelName, ModelYear, MileageKm, ExteriorColor,
                   CustomerName, CustomerPhone, AppraiserName, BranchName,
                   TotalScore, Grade, FloodDamage, StructuralFrameDamage, RedFlagWarning,
                   MarketPriceVnd, RefurbCostVnd, TargetMarginVnd, RecommendedOfferVnd, ApprovedOfferVnd, ExecutiveOverride,
                   Status, LinkedContractCode, NewCarModelName, NewCarPriceVnd, ContractOffsetVnd, RemainingCashDueVnd, OffsetAppliedAtUtc,
                   UpdatedBy, UpdatedAtUtc, Note
            FROM SrTradeInAppraisals
            WHERE OrgId = @OrgId
            ORDER BY Id DESC
            """;
        AddParam(cmd, "@OrgId", ShowroomOrgScope.Current);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            rows.Add(ReadAppraisalRow(r));
        }

        return FilterAppraisals(rows, q, status, grade);
    }

    private static List<AppraisalRow> FilterAppraisals(
        List<AppraisalRow> source,
        string? q,
        string? status,
        string? grade)
    {
        IEnumerable<AppraisalRow> query = source;
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a =>
                a.AppraisalCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || a.PlateNumber.Contains(term, StringComparison.OrdinalIgnoreCase)
                || a.Vin.Contains(term, StringComparison.OrdinalIgnoreCase)
                || a.Brand.Contains(term, StringComparison.OrdinalIgnoreCase)
                || a.ModelName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || a.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || a.CustomerPhone.Contains(term, StringComparison.OrdinalIgnoreCase)
                || a.LinkedContractCode.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = status.Trim();
            query = query.Where(a => a.Status.Equals(st, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(grade))
        {
            var gr = grade.Trim();
            query = query.Where(a => a.Grade.Equals(gr, StringComparison.OrdinalIgnoreCase));
        }

        return query.ToList();
    }

    private static async Task<AppraisalRow?> GetAppraisalByIdAsync(string connStr, long id, CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, AppraisalCode, PlateNumber, Vin, Brand, ModelName, ModelYear, MileageKm, ExteriorColor,
                   CustomerName, CustomerPhone, AppraiserName, BranchName,
                   TotalScore, Grade, FloodDamage, StructuralFrameDamage, RedFlagWarning,
                   MarketPriceVnd, RefurbCostVnd, TargetMarginVnd, RecommendedOfferVnd, ApprovedOfferVnd, ExecutiveOverride,
                   Status, LinkedContractCode, NewCarModelName, NewCarPriceVnd, ContractOffsetVnd, RemainingCashDueVnd, OffsetAppliedAtUtc,
                   UpdatedBy, UpdatedAtUtc, Note
            FROM SrTradeInAppraisals
            WHERE Id = @Id AND OrgId = @OrgId
            """;
        AddParam(cmd, "@OrgId", ShowroomOrgScope.Current);
        AddParam(cmd, "@Id", id);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? ReadAppraisalRow(r) : null;
    }

    private static async Task<Dictionary<long, List<ChecklistItemRow>>> LoadAllChecklistItemsAsync(string connStr, CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var dict = new Dictionary<long, List<ChecklistItemRow>>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, AppraisalId, CategoryCode, CategoryName, DisplayOrder, MaxPoints, Score, Findings, EstimatedRepairVnd
            FROM SrTradeInChecklistItems
            ORDER BY AppraisalId ASC, DisplayOrder ASC
            """;

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var item = ReadChecklistItem(r);
            if (!dict.TryGetValue(item.AppraisalId, out var list))
            {
                list = [];
                dict[item.AppraisalId] = list;
            }
            list.Add(item);
        }

        return dict;
    }

    private static async Task<List<ChecklistItemRow>> LoadChecklistByAppraisalIdAsync(string connStr, long appraisalId, CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var list = new List<ChecklistItemRow>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, AppraisalId, CategoryCode, CategoryName, DisplayOrder, MaxPoints, Score, Findings, EstimatedRepairVnd
            FROM SrTradeInChecklistItems
            WHERE AppraisalId = @AppraisalId
            ORDER BY DisplayOrder ASC
            """;
        AddParam(cmd, "@AppraisalId", appraisalId);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            list.Add(ReadChecklistItem(r));
        }

        return list;
    }

    private static async Task<long> InsertAppraisalAsync(
        string connStr,
        AppraisalRow row,
        List<ChecklistItemRow> checklist,
        CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);
        return await InsertAppraisalCoreAsync(conn, isPg, row, checklist, ct);
    }

    private static async Task<long> InsertAppraisalCoreAsync(
        DbConnection conn,
        bool isPg,
        AppraisalRow row,
        List<ChecklistItemRow> checklist,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = isPg
            ? """
              INSERT INTO SrTradeInAppraisals (
                  AppraisalCode, PlateNumber, Vin, Brand, ModelName, ModelYear, MileageKm, ExteriorColor,
                  CustomerName, CustomerPhone, AppraiserName, BranchName,
                  TotalScore, Grade, FloodDamage, StructuralFrameDamage, RedFlagWarning,
                  MarketPriceVnd, RefurbCostVnd, TargetMarginVnd, RecommendedOfferVnd, ApprovedOfferVnd, ExecutiveOverride,
                  Status, LinkedContractCode, NewCarModelName, NewCarPriceVnd, ContractOffsetVnd, RemainingCashDueVnd, OffsetAppliedAtUtc,
                  UpdatedBy, UpdatedAtUtc, Note, OrgId
              ) VALUES (
                  @AppraisalCode, @PlateNumber, @Vin, @Brand, @ModelName, @ModelYear, @MileageKm, @ExteriorColor,
                  @CustomerName, @CustomerPhone, @AppraiserName, @BranchName,
                  @TotalScore, @Grade, @FloodDamage, @StructuralFrameDamage, @RedFlagWarning,
                  @MarketPriceVnd, @RefurbCostVnd, @TargetMarginVnd, @RecommendedOfferVnd, @ApprovedOfferVnd, @ExecutiveOverride,
                  @Status, @LinkedContractCode, @NewCarModelName, @NewCarPriceVnd, @ContractOffsetVnd, @RemainingCashDueVnd, @OffsetAppliedAtUtc,
                  @UpdatedBy, @UpdatedAtUtc, @Note, @OrgId
              ) RETURNING Id;
              """
            : """
              INSERT INTO SrTradeInAppraisals (
                  AppraisalCode, PlateNumber, Vin, Brand, ModelName, ModelYear, MileageKm, ExteriorColor,
                  CustomerName, CustomerPhone, AppraiserName, BranchName,
                  TotalScore, Grade, FloodDamage, StructuralFrameDamage, RedFlagWarning,
                  MarketPriceVnd, RefurbCostVnd, TargetMarginVnd, RecommendedOfferVnd, ApprovedOfferVnd, ExecutiveOverride,
                  Status, LinkedContractCode, NewCarModelName, NewCarPriceVnd, ContractOffsetVnd, RemainingCashDueVnd, OffsetAppliedAtUtc,
                  UpdatedBy, UpdatedAtUtc, Note, OrgId
              ) VALUES (
                  @AppraisalCode, @PlateNumber, @Vin, @Brand, @ModelName, @ModelYear, @MileageKm, @ExteriorColor,
                  @CustomerName, @CustomerPhone, @AppraiserName, @BranchName,
                  @TotalScore, @Grade, @FloodDamage, @StructuralFrameDamage, @RedFlagWarning,
                  @MarketPriceVnd, @RefurbCostVnd, @TargetMarginVnd, @RecommendedOfferVnd, @ApprovedOfferVnd, @ExecutiveOverride,
                  @Status, @LinkedContractCode, @NewCarModelName, @NewCarPriceVnd, @ContractOffsetVnd, @RemainingCashDueVnd, @OffsetAppliedAtUtc,
                  @UpdatedBy, @UpdatedAtUtc, @Note, @OrgId
              );
              SELECT last_insert_rowid();
              """;

        AddParam(cmd, "@OrgId", ShowroomOrgScope.Current);
        AddParam(cmd, "@AppraisalCode", row.AppraisalCode);
        AddParam(cmd, "@PlateNumber", row.PlateNumber);
        AddParam(cmd, "@Vin", row.Vin);
        AddParam(cmd, "@Brand", row.Brand);
        AddParam(cmd, "@ModelName", row.ModelName);
        AddParam(cmd, "@ModelYear", row.ModelYear);
        AddParam(cmd, "@MileageKm", row.MileageKm);
        AddParam(cmd, "@ExteriorColor", row.ExteriorColor);
        AddParam(cmd, "@CustomerName", row.CustomerName);
        AddParam(cmd, "@CustomerPhone", row.CustomerPhone);
        AddParam(cmd, "@AppraiserName", row.AppraiserName);
        AddParam(cmd, "@BranchName", row.BranchName);
        AddParam(cmd, "@TotalScore", row.TotalScore);
        AddParam(cmd, "@Grade", row.Grade);
        AddParam(cmd, "@FloodDamage", row.FloodDamage ? 1 : 0);
        AddParam(cmd, "@StructuralFrameDamage", row.StructuralFrameDamage ? 1 : 0);
        AddParam(cmd, "@RedFlagWarning", row.RedFlagWarning);
        AddParam(cmd, "@MarketPriceVnd", row.MarketPriceVnd);
        AddParam(cmd, "@RefurbCostVnd", row.RefurbCostVnd);
        AddParam(cmd, "@TargetMarginVnd", row.TargetMarginVnd);
        AddParam(cmd, "@RecommendedOfferVnd", row.RecommendedOfferVnd);
        AddParam(cmd, "@ApprovedOfferVnd", row.ApprovedOfferVnd);
        AddParam(cmd, "@ExecutiveOverride", row.ExecutiveOverride ? 1 : 0);
        AddParam(cmd, "@Status", row.Status);
        AddParam(cmd, "@LinkedContractCode", row.LinkedContractCode);
        AddParam(cmd, "@NewCarModelName", row.NewCarModelName);
        AddParam(cmd, "@NewCarPriceVnd", row.NewCarPriceVnd);
        AddParam(cmd, "@ContractOffsetVnd", row.ContractOffsetVnd);
        AddParam(cmd, "@RemainingCashDueVnd", row.RemainingCashDueVnd);
        AddParam(cmd, "@OffsetAppliedAtUtc", row.OffsetAppliedAtUtc);
        AddParam(cmd, "@UpdatedBy", row.UpdatedBy);
        AddParam(cmd, "@UpdatedAtUtc", row.UpdatedAtUtc);
        AddParam(cmd, "@Note", row.Note);

        var rawId = await cmd.ExecuteScalarAsync(ct);
        var appraisalId = Convert.ToInt64(rawId ?? 0L, CultureInfo.InvariantCulture);

        const string itemSql = """
            INSERT INTO SrTradeInChecklistItems (
                AppraisalId, CategoryCode, CategoryName, DisplayOrder, MaxPoints, Score, Findings, EstimatedRepairVnd
            ) VALUES (
                @AppraisalId, @CategoryCode, @CategoryName, @DisplayOrder, @MaxPoints, @Score, @Findings, @EstimatedRepairVnd
            );
            """;

        foreach (var item in checklist)
        {
            await using var icmd = conn.CreateCommand();
            icmd.CommandText = itemSql;
            AddParam(icmd, "@AppraisalId", appraisalId);
            AddParam(icmd, "@CategoryCode", item.CategoryCode);
            AddParam(icmd, "@CategoryName", item.CategoryName);
            AddParam(icmd, "@DisplayOrder", item.DisplayOrder);
            AddParam(icmd, "@MaxPoints", item.MaxPoints);
            AddParam(icmd, "@Score", item.Score);
            AddParam(icmd, "@Findings", item.Findings);
            AddParam(icmd, "@EstimatedRepairVnd", item.EstimatedRepairVnd);
            await icmd.ExecuteNonQueryAsync(ct);
        }

        return appraisalId;
    }

    private static async Task UpdateApprovalAsync(
        string connStr,
        long id,
        long approvedOfferVnd,
        bool executiveOverride,
        string status,
        string actor,
        string updatedAtUtc,
        string note,
        CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE SrTradeInAppraisals
            SET ApprovedOfferVnd = @ApprovedOfferVnd,
                ExecutiveOverride = @ExecutiveOverride,
                Status = @Status,
                UpdatedBy = @UpdatedBy,
                UpdatedAtUtc = @UpdatedAtUtc,
                Note = @Note
            WHERE Id = @Id
            """;
        AddParam(cmd, "@ApprovedOfferVnd", approvedOfferVnd);
        AddParam(cmd, "@ExecutiveOverride", executiveOverride ? 1 : 0);
        AddParam(cmd, "@Status", status);
        AddParam(cmd, "@UpdatedBy", actor);
        AddParam(cmd, "@UpdatedAtUtc", updatedAtUtc);
        AddParam(cmd, "@Note", note);
        AddParam(cmd, "@Id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task UpdateOffsetContractAsync(
        string connStr,
        long id,
        string contractCode,
        string newCarModelName,
        long newCarPriceVnd,
        long contractOffsetVnd,
        long remainingCashDueVnd,
        string offsetAppliedAtUtc,
        string actor,
        string note,
        CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE SrTradeInAppraisals
            SET Status = 'OffsetApplied',
                LinkedContractCode = @ContractCode,
                NewCarModelName = @NewCarModelName,
                NewCarPriceVnd = @NewCarPriceVnd,
                ContractOffsetVnd = @ContractOffsetVnd,
                RemainingCashDueVnd = @RemainingCashDueVnd,
                OffsetAppliedAtUtc = @OffsetAppliedAtUtc,
                UpdatedBy = @UpdatedBy,
                UpdatedAtUtc = @UpdatedAtUtc,
                Note = @Note
            WHERE Id = @Id
            """;
        AddParam(cmd, "@ContractCode", contractCode);
        AddParam(cmd, "@NewCarModelName", newCarModelName);
        AddParam(cmd, "@NewCarPriceVnd", newCarPriceVnd);
        AddParam(cmd, "@ContractOffsetVnd", contractOffsetVnd);
        AddParam(cmd, "@RemainingCashDueVnd", remainingCashDueVnd);
        AddParam(cmd, "@OffsetAppliedAtUtc", offsetAppliedAtUtc);
        AddParam(cmd, "@UpdatedBy", actor);
        AddParam(cmd, "@UpdatedAtUtc", offsetAppliedAtUtc);
        AddParam(cmd, "@Note", note);
        AddParam(cmd, "@Id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<AuditDiffEntryDto> InsertAuditEntryAsync(
        string connStr,
        long appraisalId,
        string actionLabel,
        string actor,
        string actorRole,
        string note,
        Dictionary<string, object?> beforeSnap,
        Dictionary<string, object?> afterSnap,
        string createdAtUtc,
        CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var beforeJson = JsonSerializer.Serialize(beforeSnap, JsonOpts);
        var afterJson = JsonSerializer.Serialize(afterSnap, JsonOpts);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = isPg
            ? """
              INSERT INTO SrTradeInAuditLogs (AppraisalId, ActionLabel, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc)
              VALUES (@AppraisalId, @ActionLabel, @Actor, @ActorRole, @Note, @BeforeJson, @AfterJson, @CreatedAtUtc)
              RETURNING Id;
              """
            : """
              INSERT INTO SrTradeInAuditLogs (AppraisalId, ActionLabel, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc)
              VALUES (@AppraisalId, @ActionLabel, @Actor, @ActorRole, @Note, @BeforeJson, @AfterJson, @CreatedAtUtc);
              SELECT last_insert_rowid();
              """;

        AddParam(cmd, "@AppraisalId", appraisalId);
        AddParam(cmd, "@ActionLabel", actionLabel);
        AddParam(cmd, "@Actor", actor);
        AddParam(cmd, "@ActorRole", actorRole);
        AddParam(cmd, "@Note", note);
        AddParam(cmd, "@BeforeJson", beforeJson);
        AddParam(cmd, "@AfterJson", afterJson);
        AddParam(cmd, "@CreatedAtUtc", createdAtUtc);

        var rawId = await cmd.ExecuteScalarAsync(ct);
        var auditId = Convert.ToInt64(rawId ?? 0L, CultureInfo.InvariantCulture);

        return new AuditDiffEntryDto(
            Id: $"tradein_audit_{auditId}",
            AppraisalId: appraisalId,
            ActionLabel: actionLabel,
            Actor: actor,
            ActorRole: actorRole,
            Timestamp: createdAtUtc,
            Note: note,
            Before: beforeSnap,
            After: afterSnap);
    }

    private static async Task<Dictionary<long, int>> LoadAuditCountsAsync(string connStr, CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var dict = new Dictionary<long, int>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT AppraisalId, COUNT(*) FROM SrTradeInAuditLogs GROUP BY AppraisalId";
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            dict[r.GetInt64(0)] = Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
        }
        return dict;
    }

    private static async Task<List<AuditDiffEntryDto>> LoadAuditEntriesAsync(string connStr, long appraisalId, CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var list = new List<AuditDiffEntryDto>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, AppraisalId, ActionLabel, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc
            FROM SrTradeInAuditLogs
            WHERE AppraisalId = @AppraisalId
            ORDER BY Id DESC
            """;
        AddParam(cmd, "@AppraisalId", appraisalId);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var before = DeserializeDict(r.GetString(6));
            var after = DeserializeDict(r.GetString(7));
            list.Add(new AuditDiffEntryDto(
                Id: $"tradein_audit_{r.GetInt64(0)}",
                AppraisalId: r.GetInt64(1),
                ActionLabel: r.GetString(2),
                Actor: r.GetString(3),
                ActorRole: r.GetString(4),
                Timestamp: r.GetString(8),
                Note: r.GetString(5),
                Before: before,
                After: after));
        }

        return list;
    }

    private static async Task<string> GenerateAppraisalCodeAsync(string connStr, CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var nextSeq = await ExecuteScalarLongAsync(conn, "SELECT COUNT(*) FROM SrTradeInAppraisals", ct) + 1;
        return $"TD-160-{DateTime.UtcNow:yyyy}-{nextSeq:D3}-{Random.Shared.Next(10, 99)}";
    }

    // ───────────────────────── Pure Business Rules & Mapping ─────────────────────────

    public static bool IsQualified135(int totalScore, bool floodDamage, bool structuralFrameDamage) =>
        totalScore >= 135 && !floodDamage && !structuralFrameDamage;

    public static (string Grade, string RedFlagWarning) ComputeGradeAndWarning(
        int totalScore,
        bool floodDamage,
        bool structuralFrameDamage)
    {
        if (floodDamage || structuralFrameDamage)
        {
            var reasons = new List<string>();
            if (floodDamage) reasons.Add("xe có dấu hiệu NGẬP NƯỚC / THỦY KÍCH");
            if (structuralFrameDamage) reasons.Add("xe ĐÂM ĐỤNG ẢNH HƯỞNG KHUNG GẦM KẾT CẤU");
            var warning = $"CẢNH BÁO ĐỎ: Phát hiện {string.Join(" và ", reasons)}. Hệ thống tự động khóa phân hạng Reject (không đạt chuẩn thu mua đại lý).";
            return ("Reject", warning);
        }

        if (totalScore >= 145) return ("A", "");
        if (totalScore >= 135) return ("B", "");
        if (totalScore >= 110) return ("C", "");
        return ("Reject", $"Tổng điểm giám định {totalScore}/160 dưới ngưỡng tối thiểu 110 điểm.");
    }

    private static List<ChecklistItemRow> BuildChecklistFromRequest(List<CategoryScoreInput>? inputs)
    {
        var byCode = (inputs ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x.CategoryCode))
            .GroupBy(x => x.CategoryCode.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var result = new List<ChecklistItemRow>(StandardCategories.Count);
        foreach (var spec in StandardCategories)
        {
            if (byCode.TryGetValue(spec.Code, out var inp))
            {
                var clamped = Math.Clamp(inp.Score, 0, spec.MaxPoints);
                result.Add(new ChecklistItemRow(
                    Id: 0,
                    AppraisalId: 0,
                    CategoryCode: spec.Code,
                    CategoryName: spec.Name,
                    DisplayOrder: spec.DisplayOrder,
                    MaxPoints: spec.MaxPoints,
                    Score: clamped,
                    Findings: string.IsNullOrWhiteSpace(inp.Findings) ? "Đạt tiêu chuẩn kiểm tra đại lý." : inp.Findings.Trim(),
                    EstimatedRepairVnd: Math.Max(0L, inp.EstimatedRepairVnd)));
            }
            else
            {
                var defaultScore = (int)Math.Round(spec.MaxPoints * 0.85, MidpointRounding.AwayFromZero);
                result.Add(new ChecklistItemRow(
                    Id: 0,
                    AppraisalId: 0,
                    CategoryCode: spec.Code,
                    CategoryName: spec.Name,
                    DisplayOrder: spec.DisplayOrder,
                    MaxPoints: spec.MaxPoints,
                    Score: defaultScore,
                    Findings: "Kiểm tra đạt chuẩn cơ bản.",
                    EstimatedRepairVnd: 0L));
            }
        }

        return result;
    }

    private static SeedBundle MakeSeed(
        string code, string plate, string vin, string brand, string model, int year, int mileage, string color,
        string customer, string phone, string appraiser, string branch,
        int[] scores, string[] findings, long[] repairs,
        bool flood, bool frame,
        long market, long refurb, long margin,
        string status, long approvedOffer,
        string contractCode, string newCarModel, long newCarPrice, long offsetVnd,
        string updatedBy, DateTime updatedAt, string note)
    {
        var checklist = new List<ChecklistItemRow>(StandardCategories.Count);
        for (var i = 0; i < StandardCategories.Count; i++)
        {
            var spec = StandardCategories[i];
            checklist.Add(new ChecklistItemRow(
                Id: 0,
                AppraisalId: 0,
                CategoryCode: spec.Code,
                CategoryName: spec.Name,
                DisplayOrder: spec.DisplayOrder,
                MaxPoints: spec.MaxPoints,
                Score: Math.Clamp(scores[i], 0, spec.MaxPoints),
                Findings: findings[i],
                EstimatedRepairVnd: repairs[i]));
        }

        var totalScore = checklist.Sum(c => c.Score);
        var (grade, redFlagWarning) = ComputeGradeAndWarning(totalScore, flood, frame);
        var recommended = Math.Max(0L, market - refurb - margin);
        var remaining = status == "OffsetApplied" ? Math.Max(0L, newCarPrice - offsetVnd) : 0L;
        var updatedUtc = updatedAt.ToString("O", CultureInfo.InvariantCulture);

        var row = new AppraisalRow(
            Id: 0,
            AppraisalCode: code,
            PlateNumber: plate,
            Vin: vin,
            Brand: brand,
            ModelName: model,
            ModelYear: year,
            MileageKm: mileage,
            ExteriorColor: color,
            CustomerName: customer,
            CustomerPhone: phone,
            AppraiserName: appraiser,
            BranchName: branch,
            TotalScore: totalScore,
            Grade: grade,
            FloodDamage: flood,
            StructuralFrameDamage: frame,
            RedFlagWarning: redFlagWarning,
            MarketPriceVnd: market,
            RefurbCostVnd: refurb,
            TargetMarginVnd: margin,
            RecommendedOfferVnd: recommended,
            ApprovedOfferVnd: approvedOffer,
            ExecutiveOverride: false,
            Status: status,
            LinkedContractCode: contractCode,
            NewCarModelName: newCarModel,
            NewCarPriceVnd: newCarPrice,
            ContractOffsetVnd: offsetVnd,
            RemainingCashDueVnd: remaining,
            OffsetAppliedAtUtc: status == "OffsetApplied" ? updatedUtc : "",
            UpdatedBy: updatedBy,
            UpdatedAtUtc: updatedUtc,
            Note: note);

        return new SeedBundle(row, checklist);
    }

    private static object EnrichAppraisalDto(AppraisalRow a, List<ChecklistItemRow> checklist, int auditCount)
    {
        var qualified = IsQualified135(a.TotalScore, a.FloodDamage, a.StructuralFrameDamage);
        var hasRedFlag = a.FloodDamage || a.StructuralFrameDamage;
        var priceWaterfall = new object[]
        {
            new { key = "marketPrice", label = "Giá thị trường tham chiếu", amountVnd = a.MarketPriceVnd, type = "base" },
            new { key = "refurbCost", label = "Chi phí dọn xe & làm đẹp dự kiến", amountVnd = -a.RefurbCostVnd, type = "cost" },
            new { key = "targetMargin", label = "Biên lợi nhuận mục tiêu đại lý", amountVnd = -a.TargetMarginVnd, type = "cost" },
            new { key = "recommendedOffer", label = "Giá đề xuất thu mua chuẩn", amountVnd = a.RecommendedOfferVnd, type = "result" }
        };

        return new
        {
            a.Id,
            a.AppraisalCode,
            a.PlateNumber,
            a.Vin,
            a.Brand,
            a.ModelName,
            a.ModelYear,
            a.MileageKm,
            a.ExteriorColor,
            a.CustomerName,
            a.CustomerPhone,
            a.AppraiserName,
            a.BranchName,
            a.TotalScore,
            maxScore = 160,
            scorePct = Math.Round(a.TotalScore / 160m * 100m, 1),
            a.Grade,
            gradeLabel = GradeLabelVi(a.Grade),
            qualified135 = qualified,
            a.FloodDamage,
            a.StructuralFrameDamage,
            hasRedFlag,
            a.RedFlagWarning,
            a.MarketPriceVnd,
            a.RefurbCostVnd,
            a.TargetMarginVnd,
            a.RecommendedOfferVnd,
            a.ApprovedOfferVnd,
            a.ExecutiveOverride,
            a.Status,
            statusLabel = StatusLabelVi(a.Status),
            canApprove = a.Status == "PendingApproval" && !hasRedFlag && a.Grade != "Reject",
            canOffset = a.Status == "Approved" && a.ApprovedOfferVnd > 0,
            a.LinkedContractCode,
            a.NewCarModelName,
            a.NewCarPriceVnd,
            a.ContractOffsetVnd,
            a.RemainingCashDueVnd,
            a.OffsetAppliedAtUtc,
            a.UpdatedBy,
            a.UpdatedAtUtc,
            a.Note,
            auditCount,
            checklistItems = checklist,
            priceWaterfall
        };
    }

    private static Dictionary<string, object?> BuildAppraisalSnapshot(AppraisalRow a) => new()
    {
        ["status"] = a.Status,
        ["statusLabel"] = StatusLabelVi(a.Status),
        ["totalScore"] = a.TotalScore,
        ["grade"] = a.Grade,
        ["floodDamage"] = a.FloodDamage,
        ["structuralFrameDamage"] = a.StructuralFrameDamage,
        ["marketPriceVnd"] = a.MarketPriceVnd,
        ["refurbCostVnd"] = a.RefurbCostVnd,
        ["targetMarginVnd"] = a.TargetMarginVnd,
        ["recommendedOfferVnd"] = a.RecommendedOfferVnd,
        ["approvedOfferVnd"] = a.ApprovedOfferVnd,
        ["executiveOverride"] = a.ExecutiveOverride,
        ["linkedContractCode"] = a.LinkedContractCode,
        ["newCarModelName"] = a.NewCarModelName,
        ["newCarPriceVnd"] = a.NewCarPriceVnd,
        ["contractOffsetVnd"] = a.ContractOffsetVnd,
        ["remainingCashDueVnd"] = a.RemainingCashDueVnd,
        ["updatedBy"] = a.UpdatedBy,
        ["note"] = a.Note
    };

    private static AppraisalRow ReadAppraisalRow(DbDataReader r) => new(
        Id: r.GetInt64(0),
        AppraisalCode: r.GetString(1),
        PlateNumber: r.GetString(2),
        Vin: r.GetString(3),
        Brand: r.GetString(4),
        ModelName: r.GetString(5),
        ModelYear: r.GetInt32(6),
        MileageKm: r.GetInt32(7),
        ExteriorColor: r.GetString(8),
        CustomerName: r.GetString(9),
        CustomerPhone: r.GetString(10),
        AppraiserName: r.GetString(11),
        BranchName: r.GetString(12),
        TotalScore: r.GetInt32(13),
        Grade: r.GetString(14),
        FloodDamage: Convert.ToInt32(r.GetValue(15), CultureInfo.InvariantCulture) != 0,
        StructuralFrameDamage: Convert.ToInt32(r.GetValue(16), CultureInfo.InvariantCulture) != 0,
        RedFlagWarning: r.GetString(17),
        MarketPriceVnd: r.GetInt64(18),
        RefurbCostVnd: r.GetInt64(19),
        TargetMarginVnd: r.GetInt64(20),
        RecommendedOfferVnd: r.GetInt64(21),
        ApprovedOfferVnd: r.GetInt64(22),
        ExecutiveOverride: Convert.ToInt32(r.GetValue(23), CultureInfo.InvariantCulture) != 0,
        Status: r.GetString(24),
        LinkedContractCode: r.GetString(25),
        NewCarModelName: r.GetString(26),
        NewCarPriceVnd: r.GetInt64(27),
        ContractOffsetVnd: r.GetInt64(28),
        RemainingCashDueVnd: r.GetInt64(29),
        OffsetAppliedAtUtc: r.GetString(30),
        UpdatedBy: r.GetString(31),
        UpdatedAtUtc: r.GetString(32),
        Note: r.GetString(33));

    private static ChecklistItemRow ReadChecklistItem(DbDataReader r) => new(
        Id: r.GetInt64(0),
        AppraisalId: r.GetInt64(1),
        CategoryCode: r.GetString(2),
        CategoryName: r.GetString(3),
        DisplayOrder: r.GetInt32(4),
        MaxPoints: r.GetInt32(5),
        Score: r.GetInt32(6),
        Findings: r.GetString(7),
        EstimatedRepairVnd: r.GetInt64(8));

    private static Dictionary<string, object?> DeserializeDict(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object?>>(json, JsonOpts) ?? new();
        }
        catch (JsonException ex)
        {
            Log.Warning(ex, "Không thể phân tích JSON lịch sử kiểm toán Trade-In");
            return new();
        }
    }

    private static string StatusLabelVi(string status) => status switch
    {
        "PendingApproval" => "Chờ duyệt giá thu mua",
        "Approved" => "Đã duyệt giá thu mua",
        "OffsetApplied" => "Đã cấn trừ HĐ xe mới",
        "Rejected" => "Từ chối / Cảnh báo đỏ",
        _ => status
    };

    private static string GradeLabelVi(string grade) => grade switch
    {
        "A" => "Hạng A (Xuất sắc ≥145đ)",
        "B" => "Hạng B (Đạt chuẩn ≥135đ)",
        "C" => "Hạng C (Trung bình ≥110đ)",
        "Reject" => "Từ chối (Không đạt chuẩn)",
        _ => grade
    };

    private static string ExtractBrand(string modelName)
    {
        var first = modelName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.IsNullOrWhiteSpace(first) ? "Khác" : first;
    }

    private static string ResolveActorName(HttpContext http, string? explicitActor)
    {
        if (!string.IsNullOrWhiteSpace(explicitActor)) return explicitActor.Trim();
        return http.User.Identity?.Name
               ?? http.User.FindFirstValue("name")
               ?? http.User.FindFirstValue("email")
               ?? "Quản lý Thu cũ đổi mới";
    }

    private static string ResolveActorRole(HttpContext http, string? explicitRole)
    {
        if (!string.IsNullOrWhiteSpace(explicitRole)) return explicitRole.Trim();
        var roles = http.User.FindAll("role").Select(c => c.Value).ToList();
        return roles.Count > 0 ? string.Join(", ", roles) : "Thẩm định & Thu mua Xe cũ";
    }

    private static DbConnection OpenConnection(string connStr, bool isPg) =>
        isPg ? new NpgsqlConnection(DbUtil.ToNpgsql(connStr)) : new SqliteConnection(connStr);

    private static void AddParam(DbCommand cmd, string name, object? value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }

    private static async Task<long> ExecuteScalarLongAsync(DbConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var res = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt64(res ?? 0L, CultureInfo.InvariantCulture);
    }

    // ───────────────────────── Records & DTOs ─────────────────────────

    public sealed record CategorySpec(string Code, string Name, int DisplayOrder, int MaxPoints);

    private sealed record SeedBundle(AppraisalRow Row, List<ChecklistItemRow> Checklist);

    private sealed record AppraisalRow(
        long Id,
        string AppraisalCode,
        string PlateNumber,
        string Vin,
        string Brand,
        string ModelName,
        int ModelYear,
        int MileageKm,
        string ExteriorColor,
        string CustomerName,
        string CustomerPhone,
        string AppraiserName,
        string BranchName,
        int TotalScore,
        string Grade,
        bool FloodDamage,
        bool StructuralFrameDamage,
        string RedFlagWarning,
        long MarketPriceVnd,
        long RefurbCostVnd,
        long TargetMarginVnd,
        long RecommendedOfferVnd,
        long ApprovedOfferVnd,
        bool ExecutiveOverride,
        string Status,
        string LinkedContractCode,
        string NewCarModelName,
        long NewCarPriceVnd,
        long ContractOffsetVnd,
        long RemainingCashDueVnd,
        string OffsetAppliedAtUtc,
        string UpdatedBy,
        string UpdatedAtUtc,
        string Note);

    public sealed record ChecklistItemRow(
        long Id,
        long AppraisalId,
        string CategoryCode,
        string CategoryName,
        int DisplayOrder,
        int MaxPoints,
        int Score,
        string Findings,
        long EstimatedRepairVnd);

    public sealed record CategoryScoreInput(
        string CategoryCode,
        int Score,
        string? Findings = null,
        long EstimatedRepairVnd = 0);

    public sealed record CreateAppraisalRequest(
        string PlateNumber,
        string ModelName,
        long MarketPriceVnd,
        long RefurbCostVnd,
        long TargetMarginVnd,
        List<CategoryScoreInput>? Categories = null,
        string? Vin = null,
        string? Brand = null,
        int ModelYear = 2022,
        int MileageKm = 35_000,
        string? ExteriorColor = null,
        string? CustomerName = null,
        string? CustomerPhone = null,
        string? AppraiserName = null,
        string? BranchName = null,
        bool FloodDamage = false,
        bool StructuralFrameDamage = false,
        string? Note = null);

    public sealed record ApproveOfferRequest(
        long ApprovedOfferVnd,
        bool ExecutiveOverride = false,
        string? OverrideReason = null,
        string? Approver = null,
        string? ApproverRole = null,
        string? Note = null);

    public sealed record OffsetContractRequest(
        string ContractCode,
        long NewCarPriceVnd,
        string? NewCarModelName = null,
        long? ContractOffsetVnd = null,
        string? Actor = null,
        string? ActorRole = null,
        string? Note = null);

    public sealed record BatchApproveRequest(
        List<long> Ids,
        string? Actor = null,
        string? ActorRole = null,
        string? Note = null);

    public sealed record AuditDiffEntryDto(
        string Id,
        long AppraisalId,
        string ActionLabel,
        string Actor,
        string ActorRole,
        string Timestamp,
        string Note,
        Dictionary<string, object?> Before,
        Dictionary<string, object?> After);
}
