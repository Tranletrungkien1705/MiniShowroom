using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MiniShowroom.Data;
using Npgsql;

namespace MiniShowroom.Endpoints;

public static class VinPnlEscrowEndpoints
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> InitLocks = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, bool> InitializedConns = new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static readonly string[] EscrowFlow =
    [
        "PendingDocs",
        "CavetSubmitted",
        "BankApproved",
        "Disbursed"
    ];

    public static void MapVinPnlEscrowEndpoints(this WebApplication app, string connectionString)
    {
        var group = app.MapGroup("/api/v1/vin-pnl")
            .WithTags("VIN Unit P&L & 3-Party Bank Escrow")
            .RequireAuthorization()
            .WithShowroomOrg();

        group.MapGet("/summary", async (CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var units = await LoadUnitsAsync(connectionString, null, null, null, null, ct);
            var escrows = await LoadEscrowsAsync(connectionString, null, null, null, ct);

            var totalNetProfit = units.Sum(u => u.NetUnitProfitVnd);
            var negativeCount = units.Count(u => u.NegativeMarginWarning);
            var floorplanOverdueCount = units.Count(u => u.FloorplanOverdueAlert);
            var totalFloorplanInterest = units.Sum(u => u.FloorplanInterestVnd);
            var totalSellingValue = units.Sum(u => u.SellingPriceVnd);
            var avgMarginPct = totalSellingValue > 0
                ? Math.Round(totalNetProfit / (decimal)totalSellingValue * 100m, 2)
                : 0m;

            var disbursedEscrows = escrows.Where(e => e.EscrowDisbursementStatus == "Disbursed").ToList();
            var totalEscrowDisbursed = disbursedEscrows.Sum(e => e.LoanAmountVnd);
            var totalEscrowPipeline = escrows.Sum(e => e.LoanAmountVnd);
            var totalFiCommission = escrows.Sum(e => e.FiCommissionVnd);
            var readyToDisburseCount = escrows.Count(e => e.EscrowDisbursementStatus != "Disbursed");

            return Results.Ok(new
            {
                totalUnits = units.Count,
                totalNetProfitVnd = totalNetProfit,
                avgNetMarginPct = avgMarginPct,
                negativeMarginCount = negativeCount,
                floorplanOverdueCount,
                totalFloorplanInterestVnd = totalFloorplanInterest,
                totalEscrowDisbursedVnd = totalEscrowDisbursed,
                totalEscrowPipelineVnd = totalEscrowPipeline,
                totalFiCommissionVnd = totalFiCommission,
                escrowTotalCount = escrows.Count,
                escrowDisbursedCount = disbursedEscrows.Count,
                escrowReadyToDisburseCount = readyToDisburseCount
            });
        });

        group.MapGet("/units", async (string? q, bool? onlyRisk, string? model, string? riskType, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var allUnits = await LoadUnitsAsync(connectionString, null, null, null, null, ct);
            var filtered = FilterUnits(allUnits, q, onlyRisk, model, riskType);

            var models = allUnits
                .Select(u => new { code = u.ModelCode, name = u.ModelName })
                .DistinctBy(m => m.code)
                .OrderBy(m => m.name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return Results.Ok(new
            {
                items = filtered,
                total = filtered.Count,
                models
            });
        });

        group.MapPost("/simulate-margin", async (SimulateMarginRequest req, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            if (req is null || (req.VinId is null && string.IsNullOrWhiteSpace(req.Vin)))
            {
                return Results.BadRequest(new { error = "Vui lòng chọn số khung VIN cần mô phỏng lãi/lỗ." });
            }

            if (req.ProposedDiscountVnd < 0 || req.ProposedFreeAccessoriesVnd < 0)
            {
                return Results.BadRequest(new { error = "Giảm giá và phụ kiện tặng kèm không được âm." });
            }

            var units = await LoadUnitsAsync(connectionString, null, null, null, null, ct);
            var unit = req.VinId.HasValue
                ? units.FirstOrDefault(u => u.Id == req.VinId.Value)
                : units.FirstOrDefault(u => u.Vin.Equals(req.Vin?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (unit is null)
            {
                return Results.NotFound(new { error = "Không tìm thấy xe theo số khung VIN yêu cầu." });
            }

            var sellingPrice = req.ProposedSellingPriceVnd.HasValue && req.ProposedSellingPriceVnd.Value > 0
                ? req.ProposedSellingPriceVnd.Value
                : unit.SellingPriceVnd;
            var promoDiscount = req.ProposedDiscountVnd;
            var freeAccessories = req.ProposedFreeAccessoriesVnd;
            var extraDays = Math.Max(0, req.ExtraFloorplanDays ?? 0);
            var totalDays = unit.FloorplanDaysInStock + extraDays;
            var floorplanInterest = ComputeFloorplanInterest(
                unit.FloorplanPrincipalVnd,
                unit.FloorplanAnnualRatePct,
                totalDays,
                unit.FloorplanGraceDays);

            var oemRebate = req.ProposedOemRebateVnd ?? unit.OemRebateVnd;
            var fiKickback = req.ProposedFiKickbackVnd ?? unit.FiInsuranceKickbackVnd;
            var minMarginFloorPct = req.MinMarginFloorPct ?? unit.MinMarginFloorPct;
            var minNetProfitFloorVnd = req.MinNetProfitFloorVnd ?? 12_000_000L;

            var grossMargin = sellingPrice - unit.CifCostVnd - unit.FreightPdiVnd;
            var netProfit = grossMargin
                            - promoDiscount
                            - freeAccessories
                            - floorplanInterest
                            - unit.SalesCommissionVnd
                            + oemRebate
                            + fiKickback;
            var netMarginPct = sellingPrice > 0
                ? Math.Round(netProfit / (decimal)sellingPrice * 100m, 2)
                : 0m;

            var negativeMargin = netProfit < 0;
            var blockedByMarginFloor = negativeMargin || netMarginPct < minMarginFloorPct || netProfit < minNetProfitFloorVnd;
            var floorplanOverdue = totalDays > unit.FloorplanGraceDays;

            string approvalLevel;
            string warningMessage;
            if (negativeMargin)
            {
                approvalLevel = "CHẶN BÁN LỖ · Yêu cầu Giám đốc Showroom duyệt ngoại lệ";
                warningMessage = $"CẢNH BÁO ĐỎ: Phương án bán đang âm {Math.Abs(netProfit):N0} ₫ ({netMarginPct:0.##}%). Hệ thống khóa phê duyệt tự động để chặn bán lỗ!";
            }
            else if (blockedByMarginFloor)
            {
                approvalLevel = "Dưới sàn lợi nhuận · Cần Giám đốc Showroom phê duyệt";
                warningMessage = $"Biên lợi nhuận ròng {netMarginPct:0.##}% ({netProfit:N0} ₫) thấp hơn sàn tối thiểu {minMarginFloorPct:0.##}% ({minNetProfitFloorVnd:N0} ₫).";
            }
            else if (netMarginPct < 3.0m)
            {
                approvalLevel = "Trưởng phòng Kinh doanh phê duyệt";
                warningMessage = "Biên lợi nhuận đạt sàn tối thiểu, cần Trưởng phòng KD xác nhận chiết khấu.";
            }
            else
            {
                approvalLevel = "Tự duyệt TVBH (Đạt biên lợi nhuận chuẩn)";
                warningMessage = "Biên lợi nhuận an toàn, có thể xuất báo giá và chốt hợp đồng ngay.";
            }

            var waterfallSteps = new object[]
            {
                new { key = "sellingPrice", label = "Giá bán thực thu", amountVnd = sellingPrice, type = "base" },
                new { key = "cifCost", label = "Giá vốn nhập kho (CIF)", amountVnd = -unit.CifCostVnd, type = "cost" },
                new { key = "freightPdi", label = "Vận chuyển & PDI", amountVnd = -unit.FreightPdiVnd, type = "cost" },
                new { key = "grossMargin", label = "Lãi gộp trước bán hàng", amountVnd = grossMargin, type = "subtotal" },
                new { key = "floorplanInterest", label = $"Lãi vay Floorplan ({totalDays} ngày / ân hạn {unit.FloorplanGraceDays} ngày)", amountVnd = -floorplanInterest, type = "cost" },
                new { key = "promoDiscount", label = "Giảm giá tiền mặt đề xuất", amountVnd = -promoDiscount, type = "cost" },
                new { key = "freeAccessories", label = "Phụ kiện tặng kèm", amountVnd = -freeAccessories, type = "cost" },
                new { key = "salesCommission", label = "Hoa hồng TVBH", amountVnd = -unit.SalesCommissionVnd, type = "cost" },
                new { key = "oemRebate", label = "Thưởng doanh số hãng (OEM Rebate)", amountVnd = oemRebate, type = "income" },
                new { key = "fiKickback", label = "Hoa hồng F&I & Bảo hiểm", amountVnd = fiKickback, type = "income" },
                new { key = "netUnitProfit", label = "Lãi ròng cuối cùng / VIN", amountVnd = netProfit, type = netProfit < 0 ? "loss" : "profit" }
            };

            return Results.Ok(new
            {
                vinId = unit.Id,
                vin = unit.Vin,
                modelName = unit.ModelName,
                minMarginFloorPct,
                minNetProfitFloorVnd,
                blockedByMarginFloor,
                negativeMarginWarning = negativeMargin,
                floorplanOverdueAlert = floorplanOverdue,
                approvalLevelRequired = approvalLevel,
                warningMessage,
                before = new
                {
                    sellingPriceVnd = unit.SellingPriceVnd,
                    promoDiscountVnd = unit.PromoDiscountVnd,
                    freeAccessoriesVnd = unit.FreeAccessoriesVnd,
                    floorplanDaysInStock = unit.FloorplanDaysInStock,
                    floorplanInterestVnd = unit.FloorplanInterestVnd,
                    grossMarginVnd = unit.GrossMarginVnd,
                    netUnitProfitVnd = unit.NetUnitProfitVnd,
                    netMarginPct = unit.NetMarginPct
                },
                simulated = new
                {
                    sellingPriceVnd = sellingPrice,
                    promoDiscountVnd = promoDiscount,
                    freeAccessoriesVnd = freeAccessories,
                    floorplanDaysInStock = totalDays,
                    floorplanInterestVnd = floorplanInterest,
                    oemRebateVnd = oemRebate,
                    fiInsuranceKickbackVnd = fiKickback,
                    grossMarginVnd = grossMargin,
                    netUnitProfitVnd = netProfit,
                    netMarginPct
                },
                deltaProfitVnd = netProfit - unit.NetUnitProfitVnd,
                waterfallSteps
            });
        });

        group.MapGet("/escrow", async (string? q, string? status, string? bank, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var all = await LoadEscrowsAsync(connectionString, null, null, null, ct);
            var filtered = await LoadEscrowsAsync(connectionString, q, status, bank, ct);
            var auditCounts = await LoadAuditCountsAsync(connectionString, ct);

            var enriched = filtered.Select(d => EnrichEscrowDto(d, auditCounts.GetValueOrDefault(d.Id, 0))).ToList();
            var statusCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["PendingDocs"] = all.Count(x => x.EscrowDisbursementStatus == "PendingDocs"),
                ["CavetSubmitted"] = all.Count(x => x.EscrowDisbursementStatus == "CavetSubmitted"),
                ["BankApproved"] = all.Count(x => x.EscrowDisbursementStatus == "BankApproved"),
                ["Disbursed"] = all.Count(x => x.EscrowDisbursementStatus == "Disbursed")
            };
            var banks = all.Select(x => new { code = x.BankCode, name = x.BankName }).DistinctBy(x => x.code).ToList();

            return Results.Ok(new
            {
                items = enriched,
                total = enriched.Count,
                statusCounts,
                banks
            });
        });

        group.MapGet("/escrow/{id:long}/audit", async (long id, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var deal = await GetEscrowByIdAsync(connectionString, id, ct);
            if (deal is null)
            {
                return Results.NotFound(new { error = "Không tìm thấy hồ sơ vay 3 bên." });
            }

            var entries = await LoadAuditEntriesAsync(connectionString, id, ct);
            return Results.Ok(new
            {
                dealId = deal.Id,
                dealCode = deal.DealCode,
                vin = deal.Vin,
                bankName = deal.BankName,
                customerName = deal.CustomerName,
                entries
            });
        });

        group.MapPost("/escrow/{id:long}/advance-disbursement", async (
            long id,
            AdvanceEscrowRequest? req,
            HttpContext http,
            CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            var deal = await GetEscrowByIdAsync(connectionString, id, ct);
            if (deal is null)
            {
                return Results.NotFound(new { error = "Không tìm thấy hồ sơ vay 3 bên." });
            }

            var currentIdx = Array.IndexOf(EscrowFlow, deal.EscrowDisbursementStatus);
            if (currentIdx < 0) currentIdx = 0;
            if (currentIdx >= EscrowFlow.Length - 1)
            {
                return Results.BadRequest(new { error = $"Hồ sơ {deal.DealCode} đã hoàn tất giải ngân (Disbursed)." });
            }

            var nextStatus = EscrowFlow[currentIdx + 1];
            var actor = ResolveActorName(http, req?.Actor);
            var actorRole = ResolveActorRole(http, req?.ActorRole);
            var beforeSnap = BuildEscrowSnapshot(deal);

            var nextCavet = nextStatus switch
            {
                "CavetSubmitted" => "Đã nộp giấy hẹn gốc",
                "BankApproved" => "Ngân hàng đã giữ cà vẹt gốc",
                "Disbursed" => "Hoàn tất thế chấp CIC",
                _ => deal.CavetAppointmentStatus
            };
            var nextInsurance = req?.InsuranceLinked ?? (nextStatus is "BankApproved" or "Disbursed" ? true : deal.InsuranceLinked);
            var nextGuarantee = !string.IsNullOrWhiteSpace(req?.GuaranteeLetterNo)
                ? req.GuaranteeLetterNo.Trim()
                : (!string.IsNullOrWhiteSpace(deal.GuaranteeLetterNo)
                    ? deal.GuaranteeLetterNo
                    : (nextStatus is "BankApproved" or "Disbursed"
                        ? $"BL-{deal.BankCode}-{DateTime.UtcNow:yyyyMM}-{deal.Id:D3}"
                        : deal.GuaranteeLetterNo));
            var nextNote = !string.IsNullOrWhiteSpace(req?.Note)
                ? req.Note.Trim()
                : $"Chuyển trạng thái giải ngân 3 bên: {StatusLabelVi(deal.EscrowDisbursementStatus)} -> {StatusLabelVi(nextStatus)}";
            var nowUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

            await UpdateEscrowStateAsync(
                connectionString,
                deal.Id,
                nextStatus,
                nextCavet,
                nextInsurance,
                nextGuarantee,
                nextNote,
                actor,
                nowUtc,
                ct);

            var updated = (await GetEscrowByIdAsync(connectionString, deal.Id, ct))!;
            var afterSnap = BuildEscrowSnapshot(updated);
            var actionLabel = $"Chuyển bước: {StatusLabelVi(deal.EscrowDisbursementStatus)} → {StatusLabelVi(nextStatus)}";

            var auditEntry = await InsertAuditEntryAsync(
                connectionString,
                updated.Id,
                actionLabel,
                actor,
                actorRole,
                nextNote,
                beforeSnap,
                afterSnap,
                nowUtc,
                ct);

            var auditCount = (await LoadAuditCountsAsync(connectionString, ct)).GetValueOrDefault(updated.Id, 1);

            return Results.Ok(new
            {
                deal = EnrichEscrowDto(updated, auditCount),
                before = beforeSnap,
                after = afterSnap,
                auditEntry,
                message = $"Đã chuyển hồ sơ {updated.DealCode} ({updated.BankName}) sang trạng thái {StatusLabelVi(nextStatus)}."
            });
        });

        group.MapPost("/escrow/batch-disburse", async (
            BatchDisburseRequest req,
            HttpContext http,
            CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            if (req is null || req.Ids is null || req.Ids.Count == 0)
            {
                return Results.BadRequest(new { error = "Vui lòng chọn ít nhất 1 hồ sơ vay 3 bên để giải ngân." });
            }

            var actor = ResolveActorName(http, req.Actor);
            var actorRole = ResolveActorRole(http, req.ActorRole);
            var nowUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            var updatedDeals = new List<object>();
            var auditEntries = new List<AuditDiffEntryDto>();
            long totalDisbursedVnd = 0;
            int skippedCount = 0;

            foreach (var id in req.Ids.Distinct())
            {
                var deal = await GetEscrowByIdAsync(connectionString, id, ct);
                if (deal is null || deal.EscrowDisbursementStatus == "Disbursed")
                {
                    skippedCount++;
                    continue;
                }

                var beforeSnap = BuildEscrowSnapshot(deal);
                var guarantee = !string.IsNullOrWhiteSpace(deal.GuaranteeLetterNo)
                    ? deal.GuaranteeLetterNo
                    : $"BL-{deal.BankCode}-{DateTime.UtcNow:yyyyMM}-{deal.Id:D3}";
                var note = !string.IsNullOrWhiteSpace(req.Note)
                    ? req.Note.Trim()
                    : $"Giải ngân hàng loạt Escrow 3 bên ({deal.BankName}) từ {StatusLabelVi(deal.EscrowDisbursementStatus)}.";

                await UpdateEscrowStateAsync(
                    connectionString,
                    deal.Id,
                    "Disbursed",
                    "Hoàn tất thế chấp CIC",
                    true,
                    guarantee,
                    note,
                    actor,
                    nowUtc,
                    ct);

                var updated = (await GetEscrowByIdAsync(connectionString, deal.Id, ct))!;
                var afterSnap = BuildEscrowSnapshot(updated);
                var entry = await InsertAuditEntryAsync(
                    connectionString,
                    updated.Id,
                    $"Giải ngân hàng loạt: {StatusLabelVi(deal.EscrowDisbursementStatus)} → Đã giải ngân",
                    actor,
                    actorRole,
                    note,
                    beforeSnap,
                    afterSnap,
                    nowUtc,
                    ct);

                auditEntries.Add(entry);
                totalDisbursedVnd += updated.LoanAmountVnd;
                updatedDeals.Add(EnrichEscrowDto(updated, 1));
            }

            return Results.Ok(new
            {
                updatedCount = updatedDeals.Count,
                skippedCount,
                totalDisbursedVnd,
                updatedDeals,
                auditEntries,
                message = updatedDeals.Count > 0
                    ? $"Đã xác nhận giải ngân hàng loạt {updatedDeals.Count} hồ sơ (Tổng {totalDisbursedVnd:N0} ₫)."
                    : "Không có hồ sơ nào đủ điều kiện chuyển giải ngân mới."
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
                CREATE TABLE IF NOT EXISTS SrVinUnitPnl (
                    Id {idCol},
                    Vin TEXT NOT NULL UNIQUE,
                    ModelCode TEXT NOT NULL,
                    ModelName TEXT NOT NULL,
                    Trim TEXT NOT NULL,
                    ExteriorColor TEXT NOT NULL,
                    BranchName TEXT NOT NULL,
                    AdvisorName TEXT NOT NULL,
                    Status TEXT NOT NULL,
                    SellingPriceVnd BIGINT NOT NULL,
                    CifCostVnd BIGINT NOT NULL,
                    FreightPdiVnd BIGINT NOT NULL,
                    FloorplanPrincipalVnd BIGINT NOT NULL,
                    FloorplanAnnualRatePct DOUBLE PRECISION NOT NULL,
                    FloorplanDaysInStock INTEGER NOT NULL,
                    FloorplanGraceDays INTEGER NOT NULL,
                    FloorplanInterestVnd BIGINT NOT NULL,
                    FreeAccessoriesVnd BIGINT NOT NULL,
                    PromoDiscountVnd BIGINT NOT NULL,
                    SalesCommissionVnd BIGINT NOT NULL,
                    OemRebateVnd BIGINT NOT NULL,
                    FiInsuranceKickbackVnd BIGINT NOT NULL,
                    MinMarginFloorPct DOUBLE PRECISION NOT NULL
                );

                CREATE TABLE IF NOT EXISTS SrBankEscrowDeals (
                    Id {idCol},
                    DealCode TEXT NOT NULL UNIQUE,
                    Vin TEXT NOT NULL,
                    ModelName TEXT NOT NULL,
                    CustomerName TEXT NOT NULL,
                    CustomerPhone TEXT NOT NULL,
                    AdvisorName TEXT NOT NULL,
                    BankCode TEXT NOT NULL,
                    BankName TEXT NOT NULL,
                    VehiclePriceVnd BIGINT NOT NULL,
                    LoanAmountVnd BIGINT NOT NULL,
                    LtvPct DOUBLE PRECISION NOT NULL,
                    CavetAppointmentStatus TEXT NOT NULL,
                    InsuranceLinked INTEGER NOT NULL,
                    InsuranceProvider TEXT NOT NULL,
                    EscrowDisbursementStatus TEXT NOT NULL,
                    FiCommissionVnd BIGINT NOT NULL,
                    EscrowAccountNo TEXT NOT NULL,
                    GuaranteeLetterNo TEXT NOT NULL,
                    UpdatedBy TEXT NOT NULL,
                    UpdatedAtUtc TEXT NOT NULL,
                    Note TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS SrEscrowAuditLogs (
                    Id {idCol},
                    EscrowDealId BIGINT NOT NULL,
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

            await ShowroomOrgScope.EnsureColumnAsync(conn, isPg, "SrVinUnitPnl", ct);
            await ShowroomOrgScope.EnsureColumnAsync(conn, isPg, "SrBankEscrowDeals", ct);

            // Seed SrVinUnitPnl if empty (>= 10 realistic vehicles)
            var unitCount = await ExecuteScalarLongAsync(conn, "SELECT COUNT(*) FROM SrVinUnitPnl", ct);
            if (unitCount == 0)
            {
                await SeedVinUnitsAsync(conn, ct);
            }

            // Seed SrBankEscrowDeals if empty (>= 8 realistic 3-party deals)
            var escrowCount = await ExecuteScalarLongAsync(conn, "SELECT COUNT(*) FROM SrBankEscrowDeals", ct);
            if (escrowCount == 0)
            {
                await SeedEscrowDealsAsync(conn, ct);
            }

            InitializedConns[connStr] = true;
        }
        finally
        {
            gate.Release();
        }
    }

    private static async Task SeedVinUnitsAsync(DbConnection conn, CancellationToken ct)
    {
        var seeds = new[]
        {
            // 1. Healthy Hyundai Tucson (KMH)
            MakeUnitSeed("KMHJC81DBRU204811", "TUC-20S", "Hyundai Tucson 2.0 Đặc biệt", "2.0 Xăng Đặc biệt", "Trắng Ngọc Trai", "SR Cầu Giấy", "Nguyễn Minh Quân", "Reserved",
                919_000_000, 845_000_000, 9_500_000, 760_000_000, 8.8, 22, 30, 12_000_000, 15_000_000, 8_000_000, 14_000_000, 9_500_000, 1.5),
            // 2. Negative Margin + Floorplan Overdue Hyundai Santa Fe (KMH)
            MakeUnitSeed("KMHS381HBRU518902", "SFE-PRE", "Hyundai Santa Fe Prestige", "2.5 Prestige AWD", "Đen Abyss", "SR Cầu Giấy", "Trần Thu Hà", "InStock",
                1_265_000_000, 1_195_000_000, 12_000_000, 1_080_000_000, 9.4, 88, 30, 28_000_000, 52_000_000, 11_000_000, 18_000_000, 8_000_000, 1.5),
            // 3. Healthy Honda CR-V (RLH)
            MakeUnitSeed("RLHRS5850RY103421", "CRV-LAWD", "Honda CR-V L AWD", "1.5 Turbo L AWD", "Xám Titan", "SR Phạm Văn Đồng", "Lê Hoàng Nam", "SoldPendingDelivery",
                1_250_000_000, 1_152_000_000, 11_000_000, 1_020_000_000, 8.9, 19, 30, 14_000_000, 18_000_000, 10_000_000, 16_500_000, 12_000_000, 1.5),
            // 4. Negative Margin + Heavy Promo Honda Civic RS (RLH)
            MakeUnitSeed("RLHFE1670RY008745", "CIV-RS", "Honda Civic RS", "1.5 VTEC Turbo RS", "Đỏ Cá Tính", "SR Phạm Văn Đồng", "Phạm Gia Bảo", "InStock",
                870_000_000, 822_000_000, 8_500_000, 740_000_000, 9.2, 76, 30, 22_000_000, 38_000_000, 8_500_000, 11_000_000, 6_500_000, 1.5),
            // 5. Healthy Toyota Corolla Cross HEV (MHF)
            MakeUnitSeed("MHFAA8AF0R0412908", "CRS-HEV", "Toyota Corolla Cross 1.8HEV", "1.8 Hybrid", "Xanh Nebula", "SR Giải Phóng", "Đỗ Khánh Linh", "Reserved",
                905_000_000, 832_000_000, 9_000_000, 740_000_000, 8.6, 26, 45, 10_000_000, 12_000_000, 7_500_000, 12_500_000, 10_500_000, 1.5),
            // 6. Floorplan Overdue (Positive tight margin) Toyota Fortuner (MHF)
            MakeUnitSeed("MHFJB8GS1R1902344", "FTN-LEG", "Toyota Fortuner Legender", "2.4AT 4x2 Legender", "Đen Ánh Kim", "SR Giải Phóng", "Vũ Quốc Anh", "InStock",
                1_185_000_000, 1_108_000_000, 11_500_000, 980_000_000, 9.3, 67, 45, 18_000_000, 26_000_000, 9_500_000, 14_000_000, 9_000_000, 1.5),
            // 7. Healthy Hyundai Accent (KMH)
            MakeUnitSeed("KMHCT41DBRU882104", "ACC-ATD", "Hyundai Accent 1.5 AT Đặc biệt", "1.5 AT Đặc biệt", "Bạc Ánh Kim", "SR Cầu Giấy", "Nguyễn Minh Quân", "Delivered",
                529_000_000, 480_000_000, 6_000_000, 430_000_000, 8.8, 14, 30, 7_000_000, 9_000_000, 5_000_000, 8_500_000, 6_200_000, 1.5),
            // 8. Negative Margin Floorplan Overdue Toyota Camry (MHF)
            MakeUnitSeed("MHFBB3HK9R0774120", "CAM-25Q", "Toyota Camry 2.5Q", "2.5Q Xăng", "Đen 218", "SR Giải Phóng", "Đỗ Khánh Linh", "InStock",
                1_370_000_000, 1_298_000_000, 12_500_000, 1_180_000_000, 9.5, 95, 45, 25_000_000, 46_000_000, 11_500_000, 16_000_000, 7_500_000, 1.5),
            // 9. Healthy Honda City RS (RLH)
            MakeUnitSeed("RLHGN2680RY319822", "CTY-RS", "Honda City RS Sensing", "1.5 RS CVT", "Trắng Ngà", "SR Phạm Văn Đồng", "Lê Hoàng Nam", "Reserved",
                569_000_000, 518_000_000, 6_500_000, 465_000_000, 8.7, 21, 30, 8_000_000, 10_000_000, 5_500_000, 9_000_000, 7_000_000, 1.5),
            // 10. Floorplan Overdue Hyundai Creta (KMH)
            MakeUnitSeed("KMHPE81ABRU641095", "CRE-CC", "Hyundai Creta Cao cấp", "1.5 Smartstream Cao cấp", "Đỏ Đô", "SR Cầu Giấy", "Trần Thu Hà", "InStock",
                699_000_000, 646_000_000, 7_500_000, 580_000_000, 9.1, 59, 30, 11_000_000, 17_000_000, 6_500_000, 10_500_000, 7_800_000, 1.5),
            // 11. Healthy Toyota Innova Cross HEV (MHF)
            MakeUnitSeed("MHFAC8EM5R0528173", "INV-HEV", "Toyota Innova Cross HEV", "2.0 Hybrid", "Trắng Ngọc Trai", "SR Giải Phóng", "Vũ Quốc Anh", "SoldPendingDelivery",
                990_000_000, 912_000_000, 9_500_000, 820_000_000, 8.6, 18, 45, 9_000_000, 11_000_000, 8_000_000, 13_500_000, 11_500_000, 1.5),
            // 12. Floorplan Overdue Honda HR-V RS (RLH)
            MakeUnitSeed("RLHRV3860RY409112", "HRV-RS", "Honda HR-V RS", "1.5 Turbo RS", "Xám Khói", "SR Phạm Văn Đồng", "Phạm Gia Bảo", "Reserved",
                871_000_000, 808_000_000, 8_500_000, 725_000_000, 9.0, 54, 30, 15_000_000, 18_000_000, 7_500_000, 12_000_000, 8_500_000, 1.5)
        };

        const string sql = """
            INSERT INTO SrVinUnitPnl (
                Vin, ModelCode, ModelName, Trim, ExteriorColor, BranchName, AdvisorName, Status,
                SellingPriceVnd, CifCostVnd, FreightPdiVnd, FloorplanPrincipalVnd, FloorplanAnnualRatePct,
                FloorplanDaysInStock, FloorplanGraceDays, FloorplanInterestVnd, FreeAccessoriesVnd,
                PromoDiscountVnd, SalesCommissionVnd, OemRebateVnd, FiInsuranceKickbackVnd, MinMarginFloorPct
            ) VALUES (
                @Vin, @ModelCode, @ModelName, @Trim, @ExteriorColor, @BranchName, @AdvisorName, @Status,
                @SellingPriceVnd, @CifCostVnd, @FreightPdiVnd, @FloorplanPrincipalVnd, @FloorplanAnnualRatePct,
                @FloorplanDaysInStock, @FloorplanGraceDays, @FloorplanInterestVnd, @FreeAccessoriesVnd,
                @PromoDiscountVnd, @SalesCommissionVnd, @OemRebateVnd, @FiInsuranceKickbackVnd, @MinMarginFloorPct
            );
            """;

        foreach (var s in seeds)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            AddParam(cmd, "@Vin", s.Vin);
            AddParam(cmd, "@ModelCode", s.ModelCode);
            AddParam(cmd, "@ModelName", s.ModelName);
            AddParam(cmd, "@Trim", s.Trim);
            AddParam(cmd, "@ExteriorColor", s.ExteriorColor);
            AddParam(cmd, "@BranchName", s.BranchName);
            AddParam(cmd, "@AdvisorName", s.AdvisorName);
            AddParam(cmd, "@Status", s.Status);
            AddParam(cmd, "@SellingPriceVnd", s.SellingPriceVnd);
            AddParam(cmd, "@CifCostVnd", s.CifCostVnd);
            AddParam(cmd, "@FreightPdiVnd", s.FreightPdiVnd);
            AddParam(cmd, "@FloorplanPrincipalVnd", s.FloorplanPrincipalVnd);
            AddParam(cmd, "@FloorplanAnnualRatePct", s.FloorplanAnnualRatePct);
            AddParam(cmd, "@FloorplanDaysInStock", s.FloorplanDaysInStock);
            AddParam(cmd, "@FloorplanGraceDays", s.FloorplanGraceDays);
            AddParam(cmd, "@FloorplanInterestVnd", s.FloorplanInterestVnd);
            AddParam(cmd, "@FreeAccessoriesVnd", s.FreeAccessoriesVnd);
            AddParam(cmd, "@PromoDiscountVnd", s.PromoDiscountVnd);
            AddParam(cmd, "@SalesCommissionVnd", s.SalesCommissionVnd);
            AddParam(cmd, "@OemRebateVnd", s.OemRebateVnd);
            AddParam(cmd, "@FiInsuranceKickbackVnd", s.FiInsuranceKickbackVnd);
            AddParam(cmd, "@MinMarginFloorPct", s.MinMarginFloorPct);
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task SeedEscrowDealsAsync(DbConnection conn, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var seeds = new[]
        {
            new EscrowSeed("ESC-2026-001", "KMHJC81DBRU204811", "Hyundai Tucson 2.0 Đặc biệt", "Nguyễn Văn Hùng", "0903128899", "Nguyễn Minh Quân",
                "TCB", "Techcombank", 919_000_000, 735_000_000, 80.0, "Chưa nộp hẹn cà vẹt", false, "Bảo Việt", "PendingDocs", 11_025_000,
                "19038899110018", "", "TVBH Minh Quân", now.AddDays(-3).ToString("O"), "Khách vừa ký HĐMB, đang chờ công chứng ủy quyền đăng ký biển số."),
            new EscrowSeed("ESC-2026-002", "RLHRS5850RY103421", "Honda CR-V L AWD", "Trần Thị Lan Anh", "0912556789", "Lê Hoàng Nam",
                "VPB", "VPBank", 1_250_000_000, 937_500_000, 75.0, "Đã nộp giấy hẹn gốc", true, "PVI", "CavetSubmitted", 15_000_000,
                "2689011223344", "BL-VPB-202612-002", "NV F&I Ngọc Ánh", now.AddDays(-2).ToString("O"), "Đã bấm biển 30L-688.29, nộp giấy hẹn cà vẹt gốc sang VPBank chi nhánh Láng Hạ."),
            new EscrowSeed("ESC-2026-003", "MHFAA8AF0R0412908", "Toyota Corolla Cross 1.8HEV", "Phạm Đức Thịnh", "0988771234", "Đỗ Khánh Linh",
                "VIB", "VIB", 905_000_000, 724_000_000, 80.0, "Ngân hàng đã giữ cà vẹt gốc", true, "PTI", "BankApproved", 12_300_000,
                "601704060991122", "BL-VIB-202612-003", "Kế toán trưởng Mai", now.AddDays(-1).ToString("O"), "VIB đã phát hành thông báo cho vay & phong tỏa tài khoản 3 bên, chờ giải ngân."),
            new EscrowSeed("ESC-2026-004", "KMHCT41DBRU882104", "Hyundai Accent 1.5 AT Đặc biệt", "Lê Quang Khải", "0977665544", "Nguyễn Minh Quân",
                "TPB", "TPBank", 529_000_000, 396_750_000, 75.0, "Hoàn tất thế chấp CIC", true, "MIC", "Disbursed", 6_745_000,
                "0388991122001", "BL-TPB-202612-004", "Kế toán trưởng Mai", now.AddHours(-16).ToString("O"), "TPBank đã giải ngân 100% vào TK đại lý, đã giao xe cho khách."),
            new EscrowSeed("ESC-2026-005", "MHFAC8EM5R0528173", "Toyota Innova Cross HEV", "Võ Hoàng Yến", "0934112299", "Vũ Quốc Anh",
                "TCB", "Techcombank", 990_000_000, 742_500_000, 75.0, "Ngân hàng đã giữ cà vẹt gốc", true, "Bảo Việt", "BankApproved", 12_620_000,
                "19038899110052", "BL-TCB-202612-005", "NV F&I Ngọc Ánh", now.AddHours(-12).ToString("O"), "Đã gắn quyền thụ hưởng bảo hiểm vật chất cho Techcombank, sẵn sàng giải ngân."),
            new EscrowSeed("ESC-2026-006", "RLHGN2680RY319822", "Honda City RS Sensing", "Bùi Tiến Dũng", "0966223388", "Lê Hoàng Nam",
                "VPB", "VPBank", 569_000_000, 455_200_000, 80.0, "Đã nộp giấy hẹn gốc", true, "PVI", "CavetSubmitted", 7_738_000,
                "2689011229988", "BL-VPB-202612-006", "NV F&I Ngọc Ánh", now.AddHours(-9).ToString("O"), "Đang chờ hội sở VPBank duyệt chứng từ bảo hiểm thân vỏ 2 năm."),
            new EscrowSeed("ESC-2026-007", "RLHRV3860RY409112", "Honda HR-V RS", "Đặng Minh Tuấn", "0918334455", "Phạm Gia Bảo",
                "VIB", "VIB", 871_000_000, 653_250_000, 75.0, "Chưa nộp hẹn cà vẹt", false, "PTI", "PendingDocs", 10_450_000,
                "601704060883311", "", "TVBH Gia Bảo", now.AddHours(-7).ToString("O"), "Đang thu thập sao kê lương 6 tháng và xác nhận thu nhập bổ sung."),
            new EscrowSeed("ESC-2026-008", "KMHPE81ABRU641095", "Hyundai Creta Cao cấp", "Ngô Thị Thanh Tâm", "0945778899", "Trần Thu Hà",
                "TPB", "TPBank", 699_000_000, 559_200_000, 80.0, "Ngân hàng đã giữ cà vẹt gốc", true, "MIC", "BankApproved", 8_947_000,
                "0388991122088", "BL-TPB-202612-008", "Kế toán trưởng Mai", now.AddHours(-5).ToString("O"), "TPBank xác nhận lịch giải ngân phiên chiều nay."),
            new EscrowSeed("ESC-2026-009", "MHFJB8GS1R1902344", "Toyota Fortuner Legender", "Hoàng Văn Khánh", "0909887766", "Vũ Quốc Anh",
                "TCB", "Techcombank", 1_185_000_000, 829_500_000, 70.0, "Hoàn tất thế chấp CIC", true, "Bảo Việt", "Disbursed", 13_272_000,
                "19038899110099", "BL-TCB-202612-009", "Kế toán trưởng Mai", now.AddDays(-1).ToString("O"), "Đã nhận tiền giải ngân từ Techcombank, đã đối soát công nợ.")
        };

        const string sql = """
            INSERT INTO SrBankEscrowDeals (
                DealCode, Vin, ModelName, CustomerName, CustomerPhone, AdvisorName,
                BankCode, BankName, VehiclePriceVnd, LoanAmountVnd, LtvPct,
                CavetAppointmentStatus, InsuranceLinked, InsuranceProvider, EscrowDisbursementStatus,
                FiCommissionVnd, EscrowAccountNo, GuaranteeLetterNo, UpdatedBy, UpdatedAtUtc, Note
            ) VALUES (
                @DealCode, @Vin, @ModelName, @CustomerName, @CustomerPhone, @AdvisorName,
                @BankCode, @BankName, @VehiclePriceVnd, @LoanAmountVnd, @LtvPct,
                @CavetAppointmentStatus, @InsuranceLinked, @InsuranceProvider, @EscrowDisbursementStatus,
                @FiCommissionVnd, @EscrowAccountNo, @GuaranteeLetterNo, @UpdatedBy, @UpdatedAtUtc, @Note
            );
            """;

        foreach (var s in seeds)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            AddParam(cmd, "@DealCode", s.DealCode);
            AddParam(cmd, "@Vin", s.Vin);
            AddParam(cmd, "@ModelName", s.ModelName);
            AddParam(cmd, "@CustomerName", s.CustomerName);
            AddParam(cmd, "@CustomerPhone", s.CustomerPhone);
            AddParam(cmd, "@AdvisorName", s.AdvisorName);
            AddParam(cmd, "@BankCode", s.BankCode);
            AddParam(cmd, "@BankName", s.BankName);
            AddParam(cmd, "@VehiclePriceVnd", s.VehiclePriceVnd);
            AddParam(cmd, "@LoanAmountVnd", s.LoanAmountVnd);
            AddParam(cmd, "@LtvPct", s.LtvPct);
            AddParam(cmd, "@CavetAppointmentStatus", s.CavetAppointmentStatus);
            AddParam(cmd, "@InsuranceLinked", s.InsuranceLinked ? 1 : 0);
            AddParam(cmd, "@InsuranceProvider", s.InsuranceProvider);
            AddParam(cmd, "@EscrowDisbursementStatus", s.EscrowDisbursementStatus);
            AddParam(cmd, "@FiCommissionVnd", s.FiCommissionVnd);
            AddParam(cmd, "@EscrowAccountNo", s.EscrowAccountNo);
            AddParam(cmd, "@GuaranteeLetterNo", s.GuaranteeLetterNo);
            AddParam(cmd, "@UpdatedBy", s.UpdatedBy);
            AddParam(cmd, "@UpdatedAtUtc", s.UpdatedAtUtc);
            AddParam(cmd, "@Note", s.Note);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        // Seed baseline creation audit records for seeded deals so VinaAuditDiffDrawer has real history
        var insertedDeals = new List<EscrowRow>();
        await using (var q = conn.CreateCommand())
        {
            q.CommandText = "SELECT Id, DealCode, Vin, ModelName, CustomerName, CustomerPhone, AdvisorName, BankCode, BankName, VehiclePriceVnd, LoanAmountVnd, LtvPct, CavetAppointmentStatus, InsuranceLinked, InsuranceProvider, EscrowDisbursementStatus, FiCommissionVnd, EscrowAccountNo, GuaranteeLetterNo, UpdatedBy, UpdatedAtUtc, Note FROM SrBankEscrowDeals ORDER BY Id";
            await using var r = await q.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) insertedDeals.Add(ReadEscrowRow(r));
        }

        foreach (var d in insertedDeals)
        {
            var initialBefore = new Dictionary<string, object?>
            {
                ["escrowDisbursementStatus"] = "PendingDocs",
                ["cavetAppointmentStatus"] = "Chưa nộp hẹn cà vẹt",
                ["insuranceLinked"] = false,
                ["guaranteeLetterNo"] = "",
                ["note"] = "Khởi tạo hồ sơ vay 3 bên từ HĐMB"
            };
            var currentAfter = BuildEscrowSnapshot(d);
            const string auditSql = """
                INSERT INTO SrEscrowAuditLogs (EscrowDealId, ActionLabel, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc)
                VALUES (@EscrowDealId, @ActionLabel, @Actor, @ActorRole, @Note, @BeforeJson, @AfterJson, @CreatedAtUtc);
                """;
            await using var acmd = conn.CreateCommand();
            acmd.CommandText = auditSql;
            AddParam(acmd, "@EscrowDealId", d.Id);
            AddParam(acmd, "@ActionLabel", d.EscrowDisbursementStatus == "PendingDocs" ? "Khởi tạo hồ sơ Escrow 3 bên" : $"Cập nhật mốc {StatusLabelVi(d.EscrowDisbursementStatus)}");
            AddParam(acmd, "@Actor", d.UpdatedBy);
            AddParam(acmd, "@ActorRole", "F&I / Kế toán");
            AddParam(acmd, "@Note", d.Note);
            AddParam(acmd, "@BeforeJson", JsonSerializer.Serialize(initialBefore, JsonOpts));
            AddParam(acmd, "@AfterJson", JsonSerializer.Serialize(currentAfter, JsonOpts));
            AddParam(acmd, "@CreatedAtUtc", d.UpdatedAtUtc);
            await acmd.ExecuteNonQueryAsync(ct);
        }
    }

    // ───────────────────────── Data Access Helpers ─────────────────────────

    private static async Task<List<VinUnitDto>> LoadUnitsAsync(
        string connStr,
        string? q,
        bool? onlyRisk,
        string? model,
        string? riskType,
        CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var rows = new List<VinUnitDto>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Vin, ModelCode, ModelName, Trim, ExteriorColor, BranchName, AdvisorName, Status,
                   SellingPriceVnd, CifCostVnd, FreightPdiVnd, FloorplanPrincipalVnd, FloorplanAnnualRatePct,
                   FloorplanDaysInStock, FloorplanGraceDays, FloorplanInterestVnd, FreeAccessoriesVnd,
                   PromoDiscountVnd, SalesCommissionVnd, OemRebateVnd, FiInsuranceKickbackVnd, MinMarginFloorPct
            FROM SrVinUnitPnl
            WHERE OrgId = @OrgId
            ORDER BY Id ASC
            """;
        AddParam(cmd, "@OrgId", ShowroomOrgScope.Current);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var selling = r.GetInt64(9);
            var cif = r.GetInt64(10);
            var freight = r.GetInt64(11);
            var fpPrincipal = r.GetInt64(12);
            var fpRate = Convert.ToDouble(r.GetValue(13), CultureInfo.InvariantCulture);
            var fpDays = r.GetInt32(14);
            var fpGrace = r.GetInt32(15);
            var fpInterest = r.GetInt64(16);
            var freeAcc = r.GetInt64(17);
            var promo = r.GetInt64(18);
            var salesComm = r.GetInt64(19);
            var oemRebate = r.GetInt64(20);
            var fiKickback = r.GetInt64(21);
            var minFloor = Convert.ToDecimal(r.GetValue(22), CultureInfo.InvariantCulture);

            var grossMargin = selling - cif - freight;
            var netProfit = grossMargin - promo - freeAcc - fpInterest - salesComm + oemRebate + fiKickback;
            var netMarginPct = selling > 0 ? Math.Round(netProfit / (decimal)selling * 100m, 2) : 0m;
            var negWarn = netProfit < 0;
            var fpOverdue = fpDays > fpGrace;

            rows.Add(new VinUnitDto
            {
                Id = r.GetInt64(0),
                Vin = r.GetString(1),
                ModelCode = r.GetString(2),
                ModelName = r.GetString(3),
                Trim = r.GetString(4),
                ExteriorColor = r.GetString(5),
                BranchName = r.GetString(6),
                AdvisorName = r.GetString(7),
                Status = r.GetString(8),
                SellingPriceVnd = selling,
                CifCostVnd = cif,
                FreightPdiVnd = freight,
                FloorplanPrincipalVnd = fpPrincipal,
                FloorplanAnnualRatePct = fpRate,
                FloorplanDaysInStock = fpDays,
                FloorplanGraceDays = fpGrace,
                FloorplanOverdueDays = Math.Max(0, fpDays - fpGrace),
                FloorplanInterestVnd = fpInterest,
                FreeAccessoriesVnd = freeAcc,
                PromoDiscountVnd = promo,
                SalesCommissionVnd = salesComm,
                OemRebateVnd = oemRebate,
                FiInsuranceKickbackVnd = fiKickback,
                MinMarginFloorPct = minFloor,
                GrossMarginVnd = grossMargin,
                NetUnitProfitVnd = netProfit,
                NetMarginPct = netMarginPct,
                NegativeMarginWarning = negWarn,
                FloorplanOverdueAlert = fpOverdue,
                BelowMarginFloor = negWarn || netMarginPct < minFloor
            });
        }

        return FilterUnits(rows, q, onlyRisk, model, riskType);
    }

    private static List<VinUnitDto> FilterUnits(
        List<VinUnitDto> source,
        string? q,
        bool? onlyRisk,
        string? model,
        string? riskType)
    {
        IEnumerable<VinUnitDto> query = source;
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u =>
                u.Vin.Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.ModelName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.ModelCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.AdvisorName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.BranchName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(model))
        {
            var m = model.Trim();
            query = query.Where(u =>
                u.ModelCode.Equals(m, StringComparison.OrdinalIgnoreCase)
                || u.ModelName.Contains(m, StringComparison.OrdinalIgnoreCase));
        }

        if (onlyRisk == true)
        {
            query = query.Where(u => u.NegativeMarginWarning || u.FloorplanOverdueAlert);
        }

        if (!string.IsNullOrWhiteSpace(riskType))
        {
            query = riskType.Trim().ToLowerInvariant() switch
            {
                "negative" => query.Where(u => u.NegativeMarginWarning),
                "floorplan" => query.Where(u => u.FloorplanOverdueAlert),
                "healthy" => query.Where(u => !u.NegativeMarginWarning && !u.FloorplanOverdueAlert),
                _ => query
            };
        }

        return query.ToList();
    }

    private static async Task<List<EscrowRow>> LoadEscrowsAsync(
        string connStr,
        string? q,
        string? status,
        string? bank,
        CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var rows = new List<EscrowRow>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, DealCode, Vin, ModelName, CustomerName, CustomerPhone, AdvisorName,
                   BankCode, BankName, VehiclePriceVnd, LoanAmountVnd, LtvPct,
                   CavetAppointmentStatus, InsuranceLinked, InsuranceProvider, EscrowDisbursementStatus,
                   FiCommissionVnd, EscrowAccountNo, GuaranteeLetterNo, UpdatedBy, UpdatedAtUtc, Note
            FROM SrBankEscrowDeals
            WHERE OrgId = @OrgId
            ORDER BY Id ASC
            """;
        AddParam(cmd, "@OrgId", ShowroomOrgScope.Current);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            rows.Add(ReadEscrowRow(r));
        }

        IEnumerable<EscrowRow> query = rows;
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(d =>
                d.DealCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || d.Vin.Contains(term, StringComparison.OrdinalIgnoreCase)
                || d.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || d.CustomerPhone.Contains(term, StringComparison.OrdinalIgnoreCase)
                || d.ModelName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || d.BankName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = status.Trim();
            query = query.Where(d => d.EscrowDisbursementStatus.Equals(st, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(bank))
        {
            var bk = bank.Trim();
            query = query.Where(d =>
                d.BankCode.Equals(bk, StringComparison.OrdinalIgnoreCase)
                || d.BankName.Contains(bk, StringComparison.OrdinalIgnoreCase));
        }

        return query.ToList();
    }

    private static async Task<EscrowRow?> GetEscrowByIdAsync(string connStr, long id, CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, DealCode, Vin, ModelName, CustomerName, CustomerPhone, AdvisorName,
                   BankCode, BankName, VehiclePriceVnd, LoanAmountVnd, LtvPct,
                   CavetAppointmentStatus, InsuranceLinked, InsuranceProvider, EscrowDisbursementStatus,
                   FiCommissionVnd, EscrowAccountNo, GuaranteeLetterNo, UpdatedBy, UpdatedAtUtc, Note
            FROM SrBankEscrowDeals
            WHERE Id = @Id AND OrgId = @OrgId
            """;
        AddParam(cmd, "@OrgId", ShowroomOrgScope.Current);
        AddParam(cmd, "@Id", id);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? ReadEscrowRow(r) : null;
    }

    private static async Task UpdateEscrowStateAsync(
        string connStr,
        long id,
        string nextStatus,
        string nextCavet,
        bool insuranceLinked,
        string guaranteeLetterNo,
        string note,
        string actor,
        string updatedAtUtc,
        CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE SrBankEscrowDeals
            SET EscrowDisbursementStatus = @Status,
                CavetAppointmentStatus = @Cavet,
                InsuranceLinked = @Insurance,
                GuaranteeLetterNo = @Guarantee,
                Note = @Note,
                UpdatedBy = @Actor,
                UpdatedAtUtc = @UpdatedAtUtc
            WHERE Id = @Id
            """;
        AddParam(cmd, "@Status", nextStatus);
        AddParam(cmd, "@Cavet", nextCavet);
        AddParam(cmd, "@Insurance", insuranceLinked ? 1 : 0);
        AddParam(cmd, "@Guarantee", guaranteeLetterNo);
        AddParam(cmd, "@Note", note);
        AddParam(cmd, "@Actor", actor);
        AddParam(cmd, "@UpdatedAtUtc", updatedAtUtc);
        AddParam(cmd, "@Id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<AuditDiffEntryDto> InsertAuditEntryAsync(
        string connStr,
        long dealId,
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
              INSERT INTO SrEscrowAuditLogs (EscrowDealId, ActionLabel, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc)
              VALUES (@DealId, @ActionLabel, @Actor, @ActorRole, @Note, @BeforeJson, @AfterJson, @CreatedAtUtc)
              RETURNING Id;
              """
            : """
              INSERT INTO SrEscrowAuditLogs (EscrowDealId, ActionLabel, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc)
              VALUES (@DealId, @ActionLabel, @Actor, @ActorRole, @Note, @BeforeJson, @AfterJson, @CreatedAtUtc);
              SELECT last_insert_rowid();
              """;

        AddParam(cmd, "@DealId", dealId);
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
            Id: $"escrow_audit_{auditId}",
            EscrowDealId: dealId,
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
        cmd.CommandText = "SELECT EscrowDealId, COUNT(*) FROM SrEscrowAuditLogs GROUP BY EscrowDealId";
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            dict[r.GetInt64(0)] = Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
        }
        return dict;
    }

    private static async Task<List<AuditDiffEntryDto>> LoadAuditEntriesAsync(string connStr, long dealId, CancellationToken ct)
    {
        var isPg = DbUtil.IsPostgres(connStr);
        await using var conn = OpenConnection(connStr, isPg);
        await conn.OpenAsync(ct);

        var list = new List<AuditDiffEntryDto>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, EscrowDealId, ActionLabel, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc
            FROM SrEscrowAuditLogs
            WHERE EscrowDealId = @DealId
            ORDER BY Id DESC
            """;
        AddParam(cmd, "@DealId", dealId);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var before = DeserializeDict(r.GetString(6));
            var after = DeserializeDict(r.GetString(7));
            list.Add(new AuditDiffEntryDto(
                Id: $"escrow_audit_{r.GetInt64(0)}",
                EscrowDealId: r.GetInt64(1),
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

    // ───────────────────────── Pure Calculation & Mapping Helpers ─────────────────────────

    private static VinUnitSeed MakeUnitSeed(
        string vin, string modelCode, string modelName, string trim, string color,
        string branch, string advisor, string status,
        long sellingPrice, long cifCost, long freightPdi,
        long fpPrincipal, double fpAnnualRatePct, int fpDays, int fpGrace,
        long freeAcc, long promo, long salesComm, long oemRebate, long fiKickback, double minMarginFloorPct)
    {
        var fpInterest = ComputeFloorplanInterest(fpPrincipal, fpAnnualRatePct, fpDays, fpGrace);
        return new VinUnitSeed(
            vin, modelCode, modelName, trim, color, branch, advisor, status,
            sellingPrice, cifCost, freightPdi, fpPrincipal, fpAnnualRatePct,
            fpDays, fpGrace, fpInterest, freeAcc, promo, salesComm, oemRebate, fiKickback, minMarginFloorPct);
    }

    public static long ComputeFloorplanInterest(long principalVnd, double annualRatePct, int daysInStock, int graceDays)
    {
        var chargeableDays = Math.Max(0, daysInStock - graceDays);
        if (chargeableDays == 0 || principalVnd <= 0 || annualRatePct <= 0) return 0L;
        var raw = principalVnd * (decimal)annualRatePct / 100m / 365m * chargeableDays;
        return (long)Math.Round(raw, 0, MidpointRounding.AwayFromZero);
    }

    private static EscrowRow ReadEscrowRow(DbDataReader r) => new(
        Id: r.GetInt64(0),
        DealCode: r.GetString(1),
        Vin: r.GetString(2),
        ModelName: r.GetString(3),
        CustomerName: r.GetString(4),
        CustomerPhone: r.GetString(5),
        AdvisorName: r.GetString(6),
        BankCode: r.GetString(7),
        BankName: r.GetString(8),
        VehiclePriceVnd: r.GetInt64(9),
        LoanAmountVnd: r.GetInt64(10),
        LtvPct: Convert.ToDouble(r.GetValue(11), CultureInfo.InvariantCulture),
        CavetAppointmentStatus: r.GetString(12),
        InsuranceLinked: Convert.ToInt32(r.GetValue(13), CultureInfo.InvariantCulture) != 0,
        InsuranceProvider: r.GetString(14),
        EscrowDisbursementStatus: r.GetString(15),
        FiCommissionVnd: r.GetInt64(16),
        EscrowAccountNo: r.GetString(17),
        GuaranteeLetterNo: r.GetString(18),
        UpdatedBy: r.GetString(19),
        UpdatedAtUtc: r.GetString(20),
        Note: r.GetString(21));

    private static object EnrichEscrowDto(EscrowRow d, int auditCount)
    {
        var idx = Array.IndexOf(EscrowFlow, d.EscrowDisbursementStatus);
        var nextStatus = idx >= 0 && idx < EscrowFlow.Length - 1 ? EscrowFlow[idx + 1] : null;
        return new
        {
            d.Id,
            d.DealCode,
            d.Vin,
            d.ModelName,
            d.CustomerName,
            d.CustomerPhone,
            d.AdvisorName,
            d.BankCode,
            d.BankName,
            d.VehiclePriceVnd,
            d.LoanAmountVnd,
            d.LtvPct,
            d.CavetAppointmentStatus,
            d.InsuranceLinked,
            d.InsuranceProvider,
            d.EscrowDisbursementStatus,
            escrowStatusLabel = StatusLabelVi(d.EscrowDisbursementStatus),
            stepIndex = Math.Max(0, idx),
            nextStatus,
            nextStatusLabel = nextStatus is null ? null : StatusLabelVi(nextStatus),
            canAdvance = nextStatus is not null,
            d.FiCommissionVnd,
            d.EscrowAccountNo,
            d.GuaranteeLetterNo,
            d.UpdatedBy,
            d.UpdatedAtUtc,
            d.Note,
            auditCount
        };
    }

    private static Dictionary<string, object?> BuildEscrowSnapshot(EscrowRow d) => new()
    {
        ["escrowDisbursementStatus"] = d.EscrowDisbursementStatus,
        ["escrowStatusLabel"] = StatusLabelVi(d.EscrowDisbursementStatus),
        ["cavetAppointmentStatus"] = d.CavetAppointmentStatus,
        ["insuranceLinked"] = d.InsuranceLinked,
        ["guaranteeLetterNo"] = d.GuaranteeLetterNo,
        ["loanAmountVnd"] = d.LoanAmountVnd,
        ["fiCommissionVnd"] = d.FiCommissionVnd,
        ["updatedBy"] = d.UpdatedBy,
        ["note"] = d.Note
    };

    private static Dictionary<string, object?> DeserializeDict(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object?>>(json, JsonOpts) ?? new();
        }
        catch
        {
            return new();
        }
    }

    private static string StatusLabelVi(string status) => status switch
    {
        "PendingDocs" => "Chờ hoàn thiện hồ sơ",
        "CavetSubmitted" => "Đã nộp giấy hẹn cà vẹt",
        "BankApproved" => "Ngân hàng đã duyệt giải ngân",
        "Disbursed" => "Đã giải ngân 3 bên",
        _ => status
    };

    private static string ResolveActorName(HttpContext http, string? explicitActor)
    {
        if (!string.IsNullOrWhiteSpace(explicitActor)) return explicitActor.Trim();
        return http.User.Identity?.Name
               ?? http.User.FindFirstValue("name")
               ?? http.User.FindFirstValue("email")
               ?? "Kế toán F&I Showroom";
    }

    private static string ResolveActorRole(HttpContext http, string? explicitRole)
    {
        if (!string.IsNullOrWhiteSpace(explicitRole)) return explicitRole.Trim();
        var roles = http.User.FindAll("role").Select(c => c.Value).ToList();
        return roles.Count > 0 ? string.Join(", ", roles) : "F&I / Kế toán";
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

    // ───────────────────────── Internal Records & DTOs ─────────────────────────

    private sealed record VinUnitSeed(
        string Vin, string ModelCode, string ModelName, string Trim, string ExteriorColor,
        string BranchName, string AdvisorName, string Status,
        long SellingPriceVnd, long CifCostVnd, long FreightPdiVnd,
        long FloorplanPrincipalVnd, double FloorplanAnnualRatePct, int FloorplanDaysInStock, int FloorplanGraceDays,
        long FloorplanInterestVnd, long FreeAccessoriesVnd, long PromoDiscountVnd,
        long SalesCommissionVnd, long OemRebateVnd, long FiInsuranceKickbackVnd, double MinMarginFloorPct);

    private sealed record EscrowSeed(
        string DealCode, string Vin, string ModelName, string CustomerName, string CustomerPhone, string AdvisorName,
        string BankCode, string BankName, long VehiclePriceVnd, long LoanAmountVnd, double LtvPct,
        string CavetAppointmentStatus, bool InsuranceLinked, string InsuranceProvider, string EscrowDisbursementStatus,
        long FiCommissionVnd, string EscrowAccountNo, string GuaranteeLetterNo, string UpdatedBy, string UpdatedAtUtc, string Note);

    private sealed record EscrowRow(
        long Id, string DealCode, string Vin, string ModelName, string CustomerName, string CustomerPhone, string AdvisorName,
        string BankCode, string BankName, long VehiclePriceVnd, long LoanAmountVnd, double LtvPct,
        string CavetAppointmentStatus, bool InsuranceLinked, string InsuranceProvider, string EscrowDisbursementStatus,
        long FiCommissionVnd, string EscrowAccountNo, string GuaranteeLetterNo, string UpdatedBy, string UpdatedAtUtc, string Note);

    public sealed class VinUnitDto
    {
        public long Id { get; set; }
        public string Vin { get; set; } = "";
        public string ModelCode { get; set; } = "";
        public string ModelName { get; set; } = "";
        public string Trim { get; set; } = "";
        public string ExteriorColor { get; set; } = "";
        public string BranchName { get; set; } = "";
        public string AdvisorName { get; set; } = "";
        public string Status { get; set; } = "";
        public long SellingPriceVnd { get; set; }
        public long CifCostVnd { get; set; }
        public long FreightPdiVnd { get; set; }
        public long FloorplanPrincipalVnd { get; set; }
        public double FloorplanAnnualRatePct { get; set; }
        public int FloorplanDaysInStock { get; set; }
        public int FloorplanGraceDays { get; set; }
        public int FloorplanOverdueDays { get; set; }
        public long FloorplanInterestVnd { get; set; }
        public long FreeAccessoriesVnd { get; set; }
        public long PromoDiscountVnd { get; set; }
        public long SalesCommissionVnd { get; set; }
        public long OemRebateVnd { get; set; }
        public long FiInsuranceKickbackVnd { get; set; }
        public decimal MinMarginFloorPct { get; set; }
        public long GrossMarginVnd { get; set; }
        public long NetUnitProfitVnd { get; set; }
        public decimal NetMarginPct { get; set; }
        public bool NegativeMarginWarning { get; set; }
        public bool FloorplanOverdueAlert { get; set; }
        public bool BelowMarginFloor { get; set; }
    }

    public sealed record SimulateMarginRequest(
        long? VinId,
        string? Vin,
        long ProposedDiscountVnd,
        long ProposedFreeAccessoriesVnd,
        long? ProposedSellingPriceVnd = null,
        long? ProposedOemRebateVnd = null,
        long? ProposedFiKickbackVnd = null,
        int? ExtraFloorplanDays = null,
        decimal? MinMarginFloorPct = null,
        long? MinNetProfitFloorVnd = null);

    public sealed record AdvanceEscrowRequest(
        string? Actor = null,
        string? ActorRole = null,
        string? Note = null,
        bool? InsuranceLinked = null,
        string? GuaranteeLetterNo = null);

    public sealed record BatchDisburseRequest(
        List<long> Ids,
        string? Actor = null,
        string? ActorRole = null,
        string? Note = null);

    public sealed record AuditDiffEntryDto(
        string Id,
        long EscrowDealId,
        string ActionLabel,
        string Actor,
        string ActorRole,
        string Timestamp,
        string Note,
        Dictionary<string, object?> Before,
        Dictionary<string, object?> After);
}
