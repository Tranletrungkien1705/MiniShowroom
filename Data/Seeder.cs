using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Models;
using MiniShowroom.Services;

namespace MiniShowroom.Data;

public static class Seeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await VinaCore.Data.VinaEfSchemaHealer.EnsureSchemaAsync(db);
        await MigratePostgresAsync(db);
        await MigrateSqliteAutoAsync(db);

        if (!await db.Orgs.AnyAsync(o => o.Id == TenantContext.DefaultOrgId))
        {
            db.Orgs.Add(new Org { Id = TenantContext.DefaultOrgId, Name = "Demo Showroom", ApiKey = TenantContext.DefaultApiKey });
            await db.SaveChangesAsync();
        }

        await SeedRichEnterpriseDataAsync(db);
        await SeedModelImagesAsync(db);
    }

    /// <summary>Gán ảnh SVG xe mẫu cho xe chưa có ImageUrl (lưu bền trong MediaAssets, idempotent).</summary>
    private static async Task SeedModelImagesAsync(AppDbContext db)
    {
        var colors = new Dictionary<string, string> { ["Trắng"] = "#f1f5f9", ["Đen"] = "#1e293b", ["Bạc"] = "#cbd5e1", ["Đỏ"] = "#dc2626", ["Xanh"] = "#2563eb", ["Xám"] = "#64748b", ["Vàng"] = "#d6b25e" };
        foreach (var m in await db.Models.IgnoreQueryFilters().Where(x => string.IsNullOrEmpty(x.ImageUrl)).ToListAsync())
        {
            var body = colors.FirstOrDefault(kv => (m.Color ?? "").StartsWith(kv.Key)).Value ?? "#0e7490";
            var id = $"seed-car-{m.OrgId:N}-{m.Id}";
            var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 160 96'><rect width='160' height='96' fill='#f8fafc'/><path d='M14 62 L30 40 Q34 34 42 34 L100 34 Q108 34 114 40 L132 56 Q146 58 146 66 L146 70 L14 70 Z' fill='{body}' stroke='#0f172a' stroke-width='2'/><path d='M40 40 L98 40 L112 54 L32 54 Z' fill='#bae6fd' stroke='#0f172a' stroke-width='1.5'/><circle cx='42' cy='72' r='10' fill='#0f172a'/><circle cx='42' cy='72' r='4' fill='#e2e8f0'/><circle cx='116' cy='72' r='10' fill='#0f172a'/><circle cx='116' cy='72' r='4' fill='#e2e8f0'/></svg>";
            if (!await db.MediaAssets.AnyAsync(a => a.Id == id))
                db.MediaAssets.Add(new MediaAsset { Id = id, OwnerType = "showroom_car", OwnerId = m.Id.ToString(), ContentType = "image/svg+xml", Base64Data = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(svg)), UpdatedAtUtc = DateTime.UtcNow });
            m.ImageUrl = "/api/v1/media/" + id;
        }
        await db.SaveChangesAsync();
    }

    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        var orgId = TenantContext.DefaultOrgId;
        var now = DateTime.Now;
        var today = DateTime.Today;

        // 1. Backfill 12 mẫu xe trưng bày (idempotent theo Code)
        var seedModels = new[]
        {
            new VehicleModel { OrgId = orgId, Code = "ACC", Name = "Hyundai Accent", Variant = "1.5 AT Đặc biệt", ListPrice = 569_000_000m, TaxBasePrice = 569_000_000m, CostPrice = 478_000_000m, Color = "Trắng", ModelYear = 2026, FuelType = "Xăng", Seats = 5, Segment = "B-Sedan", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "TUC", Name = "Hyundai Tucson", Variant = "2.0 Xăng đặc biệt", ListPrice = 940_000_000m, TaxBasePrice = 940_000_000m, CostPrice = 795_000_000m, Color = "Đen", ModelYear = 2026, FuelType = "Xăng", Seats = 5, Segment = "C-SUV", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "SANTA", Name = "Hyundai Santa Fe", Variant = "2.5 Xăng cao cấp", ListPrice = 1_365_000_000m, TaxBasePrice = 1_365_000_000m, CostPrice = 1_160_000_000m, Color = "Bạc", ModelYear = 2026, FuelType = "Xăng", Seats = 7, Segment = "D-SUV", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "CRETA", Name = "Hyundai Creta", Variant = "1.5 Đặc biệt", ListPrice = 640_000_000m, TaxBasePrice = 640_000_000m, CostPrice = 540_000_000m, Color = "Đỏ", ModelYear = 2026, FuelType = "Xăng", Seats = 5, Segment = "B-SUV", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "ELANTRA", Name = "Hyundai Elantra", Variant = "1.6 Turbo N-Line", ListPrice = 799_000_000m, TaxBasePrice = 799_000_000m, CostPrice = 678_000_000m, Color = "Xanh Dương", ModelYear = 2026, FuelType = "Xăng", Seats = 5, Segment = "C-Sedan", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "CUSTIN", Name = "Hyundai Custin", Variant = "2.0T Cao cấp", ListPrice = 999_000_000m, TaxBasePrice = 999_000_000m, CostPrice = 845_000_000m, Color = "Xám Kim Loại", ModelYear = 2026, FuelType = "Xăng", Seats = 7, Segment = "MPV", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "PALISADE", Name = "Hyundai Palisade", Variant = "2.2D Exclusive", ListPrice = 1_469_000_000m, TaxBasePrice = 1_469_000_000m, CostPrice = 1_248_000_000m, Color = "Đen Ngọc Trai", ModelYear = 2026, FuelType = "Dầu", Seats = 7, Segment = "E-SUV", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "IONIQ5", Name = "Hyundai IONIQ 5", Variant = "Prestige 72.6kWh", ListPrice = 1_450_000_000m, TaxBasePrice = 1_450_000_000m, CostPrice = 1_230_000_000m, Color = "Xám Titan", ModelYear = 2026, FuelType = "Điện", Seats = 5, Segment = "EV-SUV", WarrantyMonths = 84, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "STARGAZER", Name = "Hyundai Stargazer X", Variant = "1.5 Cao cấp", ListPrice = 599_000_000m, TaxBasePrice = 599_000_000m, CostPrice = 505_000_000m, Color = "Trắng Ngọc", ModelYear = 2026, FuelType = "Xăng", Seats = 7, Segment = "MPV", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "VENUE", Name = "Hyundai Venue", Variant = "1.0 Turbo Đặc biệt", ListPrice = 579_000_000m, TaxBasePrice = 579_000_000m, CostPrice = 486_000_000m, Color = "Vàng Cát", ModelYear = 2026, FuelType = "Xăng", Seats = 5, Segment = "A-SUV", WarrantyMonths = 60, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "I10", Name = "Hyundai Grand i10", Variant = "1.2 AT Sedan", ListPrice = 455_000_000m, TaxBasePrice = 455_000_000m, CostPrice = 382_000_000m, Color = "Đỏ Đô", ModelYear = 2026, FuelType = "Xăng", Seats = 5, Segment = "A-Sedan", WarrantyMonths = 36, IsActive = true },
            new VehicleModel { OrgId = orgId, Code = "TUC-HEV", Name = "Hyundai Tucson Hybrid", Variant = "1.6 Turbo HEV", ListPrice = 1_059_000_000m, TaxBasePrice = 1_059_000_000m, CostPrice = 895_000_000m, Color = "Xanh Rừng", ModelYear = 2026, FuelType = "Hybrid", Seats = 5, Segment = "C-SUV", WarrantyMonths = 60, IsActive = true }
        };
        var existingModels = await db.Models.IgnoreQueryFilters()
            .Where(x => x.OrgId == orgId)
            .ToDictionaryAsync(x => x.Code, StringComparer.OrdinalIgnoreCase);

        foreach (var m in seedModels)
        {
            if (!existingModels.TryGetValue(m.Code, out var cur))
            {
                db.Models.Add(m);
            }
            else
            {
                if (cur.TaxBasePrice <= 0) cur.TaxBasePrice = m.TaxBasePrice;
                if (cur.CostPrice <= 0) cur.CostPrice = m.CostPrice;
            }
        }
        await db.SaveChangesAsync();

        var modelsByCode = await db.Models.IgnoreQueryFilters()
            .Where(m => m.OrgId == orgId)
            .ToDictionaryAsync(m => m.Code, StringComparer.OrdinalIgnoreCase);

        // 2. Backfill 18 Showroom Leads (idempotent theo Code)
        var leadSpecs = new (string Code, string Name, string Phone, string Email, LeadSource Source, string ModelCode, LeadStage Stage, ShowroomFunnelStage Funnel, string Sale, string? IdNo, string Addr, string Prov, string Note, int DaysAgo, string? LostReason)[]
        {
            ("LD-SR-0001", "Nguyễn Văn An", "0901111111", "an.nv@gmail.com", LeadSource.Facebook, "ACC", LeadStage.TestDriven, ShowroomFunnelStage.TestDriveDone, "Sale Hoa", "001090111111", "Cầu Giấy, Hà Nội", "HN", "Lead từ TikTok/Facebook Ads chiến dịch Accent mới", 12, null),
            ("LD-SR-0002", "Trần Thị Bình", "0902222222", "binh.tt@company.vn", LeadSource.Hotline, "TUC", LeadStage.Quoted, ShowroomFunnelStage.Quoted, "Sale Nam", "031092222222", "Lê Chân, Hải Phòng", "HP", "Gọi Hotline hỏi lăn bánh Tucson biển Hải Phòng", 10, null),
            ("LD-SR-0003", "Lê Hoàng Cường", "0903333333", "cuong.lh@bacninh.vn", LeadSource.WalkIn, "SANTA", LeadStage.Deposited, ShowroomFunnelStage.DepositPaid, "Sale Hoa", "027093333333", "TP Bắc Ninh, Bắc Ninh", "BN", "Khách Walk-in showroom xem Santa Fe bản cao cấp", 9, null),
            ("LD-SR-0004", "Phạm Thu Dung", "0904444444", "dung.pt@gmail.com", LeadSource.Website, "CRETA", LeadStage.New, ShowroomFunnelStage.WalkIn, "Sale Nam", "001194444444", "Đống Đa, Hà Nội", "HN", "Đăng ký form Website nhận bảng giá Creta", 1, null),
            ("LD-SR-0005", "Vũ Minh Đức", "0905555555", "duc.vm@tech.vn", LeadSource.Referral, "ACC", LeadStage.Contacted, ShowroomFunnelStage.TestDriveScheduled, "Sale Hoa", "001095555555", "Thanh Xuân, Hà Nội", "HN", "Khách cũ giới thiệu mua thêm xe cho gia đình", 5, null),
            ("LD-SR-0006", "Đỗ Quốc Huy", "0906666666", "huy.dq@gmail.com", LeadSource.WalkIn, "TUC", LeadStage.Delivered, ShowroomFunnelStage.HandoverCompleted, "Sale Nam", "001096666666", "Hoàng Mai, Hà Nội", "HN", "Đã nhận xe Tucson màu Đen giao tại showroom", 18, null),
            ("LD-SR-0007", "Hoàng Ngọc Lan", "0912778899", "lan.hn@vingroup.net", LeadSource.Facebook, "IONIQ5", LeadStage.Delivered, ShowroomFunnelStage.HandoverCompleted, "Sale Tuấn", "001189778899", "Long Biên, Hà Nội", "HN", "Chốt xe điện IONIQ 5 từ livestream TikTok Showroom", 21, null),
            ("LD-SR-0008", "Bùi Tiến Dũng", "0988334455", "dung.bt@logi.vn", LeadSource.Hotline, "PALISADE", LeadStage.Deposited, ShowroomFunnelStage.BankLoanApproval, "Sale Thảo", "022088334455", "Hạ Long, Quảng Ninh", "QN", "Đặt cọc 100tr giữ xe Palisade 7 chỗ màu Đen", 7, null),
            ("LD-SR-0009", "Ngô Thị Mai Hương", "0936554433", "huong.ntm@gmail.com", LeadSource.Website, "CUSTIN", LeadStage.Quoted, ShowroomFunnelStage.Quoted, "Sale Tuấn", "079191554433", "Quận 7, TP.HCM", "HCM", "Gửi báo giá Custin 2.0T trả góp 75% qua Techcombank", 6, null),
            ("LD-SR-0010", "Đặng Xuân Trường", "0977221100", "truong.dx@fpt.vn", LeadSource.WalkIn, "ELANTRA", LeadStage.TestDriven, ShowroomFunnelStage.Quoted, "Sale Thảo", "048095221100", "Hải Châu, Đà Nẵng", "DN", "Đã lái thử Elantra N-Line tại đường thử showroom", 4, null),
            ("LD-SR-0011", "Trịnh Bảo Ngọc", "0909445566", "ngoc.tb@acb.vn", LeadSource.Facebook, "STARGAZER", LeadStage.Deposited, ShowroomFunnelStage.BankLoanApproval, "Sale Hoa", "079193445566", "Thủ Đức, TP.HCM", "HCM", "Quan tâm Stargazer X chạy dịch vụ gia đình, đã cọc", 8, null),
            ("LD-SR-0012", "Phạm Gia Bảo", "0918667788", "bao.pg@gmail.com", LeadSource.Website, "VENUE", LeadStage.Contacted, ShowroomFunnelStage.TestDriveScheduled, "Sale Nam", "074096667788", "Thuận An, Bình Dương", "BD", "Đã gọi tư vấn kích thước Venue và lịch lái thử", 3, null),
            ("LD-SR-0013", "Lý Minh Khôi", "0945998877", "khoi.lm@viettel.vn", LeadSource.Hotline, "TUC-HEV", LeadStage.Quoted, ShowroomFunnelStage.DepositPaid, "Sale Tuấn", "001087998877", "Ba Đình, Hà Nội", "HN", "Hỏi chi phí bảo dưỡng pin Hybrid và ưu đãi thuế", 5, null),
            ("LD-SR-0014", "Nguyễn Thị Thu Thủy", "0907113355", "thuy.ntt@gmail.com", LeadSource.WalkIn, "I10", LeadStage.Delivered, ShowroomFunnelStage.HandoverCompleted, "Sale Thảo", "092194113355", "Ninh Kiều, Cần Thơ", "CT", "Mua trả thẳng Grand i10 Sedan màu Đỏ Đô", 15, null),
            ("LD-SR-0015", "Võ Thành Trung", "0983446688", "trung.vt@gmail.com", LeadSource.Referral, "CRETA", LeadStage.Delivered, ShowroomFunnelStage.HandoverCompleted, "Sale Hoa", "075090446688", "Biên Hòa, Đồng Nai", "DNA", "Nhận xe Creta Đặc biệt kèm gói phụ kiện chính hãng", 16, null),
            ("LD-SR-0016", "Đoàn Hải Yến", "0915882244", "yen.dh@bidv.com.vn", LeadSource.Facebook, "SANTA", LeadStage.TestDriven, ShowroomFunnelStage.TestDriveDone, "Sale Nam", "001192882244", "Nam Từ Liêm, Hà Nội", "HN", "Khách từ TikTok đặt lịch lái thử Santa Fe cuối tuần", 3, null),
            ("LD-SR-0017", "Tạ Quang Minh", "0962331199", "minh.tq@gmail.com", LeadSource.Website, "ELANTRA", LeadStage.Lost, ShowroomFunnelStage.Lost, "Sale Thảo", "036091331199", "TP Nam Định, Nam Định", "ZONE2_10", "Khách chuyển sang mua xe đã qua sử dụng", 14, "Chuyển sang xe lướt phân khúc C để tiết kiệm chi phí"),
            ("LD-SR-0018", "Chu Thị Khánh Linh", "0934770011", "linh.ctk@gmail.com", LeadSource.Hotline, "IONIQ5", LeadStage.New, ShowroomFunnelStage.WalkIn, "Sale Tuấn", "001197770011", "Tây Hồ, Hà Nội", "HN", "Hỏi thời gian giao IONIQ 5 và trụ sạc tại nhà", 0, null)
        };
        var existingLeads = await db.Leads.IgnoreQueryFilters()
            .Where(x => x.OrgId == orgId)
            .ToDictionaryAsync(x => x.Code, StringComparer.OrdinalIgnoreCase);
        foreach (var ls in leadSpecs)
        {
            if (!existingLeads.TryGetValue(ls.Code, out var curLead))
            {
                db.Leads.Add(new Lead
                {
                    OrgId = orgId, Code = ls.Code, Name = ls.Name, Phone = ls.Phone, Email = ls.Email,
                    Source = ls.Source, ModelId = modelsByCode.GetValueOrDefault(ls.ModelCode)?.Id,
                    Stage = ls.Stage, FunnelStage = ls.Funnel, LostReason = ls.LostReason,
                    SalesPerson = ls.Sale, IdentityNo = ls.IdNo, Address = ls.Addr, ProvinceCode = ls.Prov,
                    Note = ls.Note, CreatedAt = now.AddDays(-ls.DaysAgo),
                    LostAt = ls.Stage == LeadStage.Lost ? now.AddDays(-ls.DaysAgo + 4) : null
                });
            }
            else
            {
                if (string.IsNullOrWhiteSpace(curLead.ProvinceCode)) curLead.ProvinceCode = ls.Prov;
                if (curLead.FunnelStage == ShowroomFunnelStage.WalkIn && ls.Funnel != ShowroomFunnelStage.WalkIn) curLead.FunnelStage = ls.Funnel;
                if (string.IsNullOrWhiteSpace(curLead.LostReason) && ls.LostReason != null) curLead.LostReason = ls.LostReason;
            }
        }
        await db.SaveChangesAsync();

        var leadsByCode = await db.Leads.IgnoreQueryFilters()
            .Where(l => l.OrgId == orgId)
            .ToDictionaryAsync(l => l.Code, StringComparer.OrdinalIgnoreCase);

        // 3. Backfill 12 TestDrive bookings (idempotent theo cặp LeadId + ModelId)
        var tdSpecs = new (string LeadCode, string ModelCode, int DayOffset, int Hour, TestDriveStatus Status, string Note, string Sale, string? Lic)[]
        {
            ("LD-SR-0001", "ACC", -8, 9, TestDriveStatus.Done, "Lái thử tuyến Đại lộ Thăng Long, khách ưng cảm giác lái", "Sale Hoa", "012090111222"),
            ("LD-SR-0002", "TUC", -6, 10, TestDriveStatus.Done, "Lái thử bản 2.0 Xăng đặc biệt", "Sale Nam", "031092222333"),
            ("LD-SR-0003", "SANTA", -7, 14, TestDriveStatus.Done, "Lái thử cùng gia đình 6 người", "Sale Hoa", "027093333444"),
            ("LD-SR-0005", "ACC", 1, 9, TestDriveStatus.Scheduled, "Hẹn lái thử sáng mai tại Showroom Cầu Giấy", "Sale Hoa", null),
            ("LD-SR-0007", "IONIQ5", -22, 10, TestDriveStatus.Done, "Trải nghiệm tăng tốc EV và sạc nhanh 350kW", "Sale Tuấn", "001189778999"),
            ("LD-SR-0008", "PALISADE", -9, 15, TestDriveStatus.Done, "Kiểm tra hàng ghế thương gia trước khi cọc", "Sale Thảo", "022088334555"),
            ("LD-SR-0010", "ELANTRA", -3, 11, TestDriveStatus.Done, "Test chế độ Sport Elantra N-Line", "Sale Thảo", "048095221666"),
            ("LD-SR-0011", "STARGAZER", -10, 14, TestDriveStatus.Done, "Thử độ rộng khoang hành lý 7 chỗ", "Sale Hoa", "079193445777"),
            ("LD-SR-0012", "VENUE", 2, 10, TestDriveStatus.Scheduled, "Hẹn lái thử Venue Turbo cuối tuần", "Sale Nam", null),
            ("LD-SR-0013", "TUC-HEV", 3, 15, TestDriveStatus.Scheduled, "Lái thử so sánh Tucson Hybrid vs bản xăng", "Sale Tuấn", null),
            ("LD-SR-0016", "SANTA", -1, 16, TestDriveStatus.Done, "Khách TikTok check-in lái thử buổi chiều", "Sale Nam", "001192882888"),
            ("LD-SR-0017", "ELANTRA", -12, 9, TestDriveStatus.NoShow, "Khách bận đột xuất không đến theo lịch hẹn", "Sale Thảo", null)
        };
        var existingTds = await db.TestDrives.IgnoreQueryFilters()
            .Where(t => t.OrgId == orgId).ToListAsync();
        var existingTdPairs = existingTds.Select(t => (t.LeadId, t.ModelId)).ToHashSet();
        foreach (var ts in tdSpecs)
        {
            if (leadsByCode.TryGetValue(ts.LeadCode, out var lead) && modelsByCode.TryGetValue(ts.ModelCode, out var model))
            {
                if (existingTdPairs.Add((lead.Id, model.Id)))
                {
                    db.TestDrives.Add(new TestDrive
                    {
                        OrgId = orgId, LeadId = lead.Id, ModelId = model.Id,
                        ScheduledAt = today.AddDays(ts.DayOffset).AddHours(ts.Hour),
                        Status = ts.Status, Note = ts.Note, SalesPerson = ts.Sale, DriverLicenseNo = ts.Lic,
                        OdoStart = ts.Status == TestDriveStatus.Done ? 1200 : null,
                        OdoEnd = ts.Status == TestDriveStatus.Done ? 1214 : null,
                        FeedbackScore = ts.Status == TestDriveStatus.Done ? 5 : null
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        // 4. Backfill 12 Showroom Deals (đã fix công thức VN 2026: tách VAT từ ListPrice đã gồm VAT, LPTB 12%/10%/BEV 0%, biển số 20tr/1tr)
        var dealSpecs = new (string Code, string LeadCode, string ModelCode, DealStatus Status, ShowroomFunnelStage Funnel, decimal Discount, decimal Deposit, PayMethod Pay, string? Bank, decimal Loan, string? Vin, string? Eng, string? Chas, string? Color, string? Plate, int DaysAgo, string? CancelReason)[]
        {
            ("DL-SR-001", "LD-SR-0002", "TUC", DealStatus.Quoted, ShowroomFunnelStage.Quoted, 15_000_000m, 0m, PayMethod.Installment, "Techcombank", 600_000_000m, null, null, null, "Đen", null, 8, null),
            ("DL-SR-002", "LD-SR-0003", "SANTA", DealStatus.Deposited, ShowroomFunnelStage.DepositPaid, 25_000_000m, 50_000_000m, PayMethod.BankTransfer, null, 0m, "KMHS3811DRU100201", "G4KN100201", "RLHSF100201", "Bạc", null, 7, null),
            ("DL-SR-003", "LD-SR-0006", "TUC", DealStatus.Delivered, ShowroomFunnelStage.HandoverCompleted, 20_000_000m, 100_000_000m, PayMethod.Cash, null, 0m, "KMHJ3815BPU100302", "G4NA100302", "RLHTU100302", "Đen", "30K-103.02", 16, null),
            ("DL-SR-004", "LD-SR-0007", "IONIQ5", DealStatus.Delivered, ShowroomFunnelStage.HandoverCompleted, 35_000_000m, 150_000_000m, PayMethod.BankTransfer, null, 0m, "KMHKN81AFPU100403", "EV72100403", "RLHIQ100403", "Xám Titan", "30L-104.03", 19, null),
            ("DL-SR-005", "LD-SR-0008", "PALISADE", DealStatus.Deposited, ShowroomFunnelStage.BankLoanApproval, 30_000_000m, 100_000_000m, PayMethod.Installment, "Vietcombank", 900_000_000m, "KMHR3814DRU100504", "D4HB100504", "RLHPL100504", "Đen Ngọc Trai", null, 5, null),
            ("DL-SR-006", "LD-SR-0009", "CUSTIN", DealStatus.Quoted, ShowroomFunnelStage.Quoted, 18_000_000m, 0m, PayMethod.Installment, "VPBank", 700_000_000m, null, null, null, "Xám Kim Loại", null, 4, null),
            ("DL-SR-007", "LD-SR-0010", "ELANTRA", DealStatus.Quoted, ShowroomFunnelStage.Quoted, 12_000_000m, 0m, PayMethod.Cash, null, 0m, null, null, null, "Xanh Dương", null, 2, null),
            ("DL-SR-008", "LD-SR-0011", "STARGAZER", DealStatus.Deposited, ShowroomFunnelStage.BankLoanApproval, 15_000_000m, 30_000_000m, PayMethod.Installment, "BIDV", 400_000_000m, "KMHN1811DRU100807", "G4FL100807", "RLHST100807", "Trắng Ngọc", null, 6, null),
            ("DL-SR-009", "LD-SR-0013", "TUC-HEV", DealStatus.Deposited, ShowroomFunnelStage.DepositPaid, 20_000_000m, 80_000_000m, PayMethod.BankTransfer, null, 0m, "KMHJ4813DRU100908", "G4FT100908", "RLHTH100908", "Xanh Rừng", null, 3, null),
            ("DL-SR-010", "LD-SR-0014", "I10", DealStatus.Delivered, ShowroomFunnelStage.HandoverCompleted, 10_000_000m, 30_000_000m, PayMethod.Cash, null, 0m, "KMHA1411DRU101009", "G4LA101009", "RLHI101009", "Đỏ Đô", "65A-210.09", 14, null),
            ("DL-SR-011", "LD-SR-0015", "CRETA", DealStatus.Delivered, ShowroomFunnelStage.HandoverCompleted, 15_000_000m, 50_000_000m, PayMethod.Installment, "Techcombank", 420_000_000m, "KMHC851DFPU101110", "G4FL101110", "RLHCR101110", "Đỏ", "60K-311.10", 15, null),
            ("DL-SR-012", "LD-SR-0017", "ELANTRA", DealStatus.Cancelled, ShowroomFunnelStage.Cancelled, 10_000_000m, 0m, PayMethod.Cash, null, 0m, null, null, null, "Trắng", null, 11, "Khách chuyển sang xe đã qua sử dụng")
        };

        var existingDeals = await db.Deals.IgnoreQueryFilters()
            .Where(d => d.OrgId == orgId)
            .ToDictionaryAsync(d => d.Code, StringComparer.OrdinalIgnoreCase);

        foreach (var ds in dealSpecs)
        {
            if (!leadsByCode.TryGetValue(ds.LeadCode, out var lead) || !modelsByCode.TryGetValue(ds.ModelCode, out var m)) continue;

            var rolling = TaxAndLoanService.CalculateRollingCost(
                m.ListPrice, ds.Discount, 10_000_000m,
                lead.ProvinceCode ?? lead.Address, m.FuelType, m.Segment, m.Seats ?? 5, m.TaxBasePrice);

            if (!existingDeals.TryGetValue(ds.Code, out var curDeal))
            {
                var deal = new Deal
                {
                    OrgId = orgId, Code = ds.Code, LeadId = lead.Id, ModelId = m.Id,
                    Price = m.ListPrice, Discount = ds.Discount, DepositAmount = ds.Deposit,
                    IsPriceVatInclusive = true,
                    ProvinceCode = rolling.ProvinceCode,
                    TaxBasePrice = rolling.TaxBasePrice,
                    VatAmount = rolling.ExtractedVat,
                    RegistrationFee = rolling.RegistrationFee,
                    PlateFee = rolling.PlateFee,
                    InsuranceAmount = rolling.PhysicalInsuranceFee + rolling.TndsFee + rolling.InspectionFee + rolling.RoadFee,
                    AccessoriesAmount = 10_000_000m,
                    PaymentMethod = ds.Pay, BankName = ds.Bank, LoanAmount = ds.Loan,
                    LoanTermMonths = ds.Pay == PayMethod.Installment ? 60 : 0,
                    AnnualInterestRate = 7.9m,
                    BankApproved = ds.Status == DealStatus.Delivered && ds.Pay == PayMethod.Installment,
                    Vin = ds.Vin, EngineNo = ds.Eng, ChassisNo = ds.Chas, Color = ds.Color ?? m.Color, LicensePlate = ds.Plate,
                    BuyerName = lead.Name, BuyerIdNo = lead.IdentityNo, BuyerPhone = lead.Phone, BuyerAddress = lead.Address, SalesPerson = lead.SalesPerson,
                    Status = ds.Status, FunnelStage = ds.Funnel, CancelReason = ds.CancelReason,
                    CreatedAt = now.AddDays(-ds.DaysAgo),
                    DepositAt = ds.Status >= DealStatus.Deposited && ds.Status != DealStatus.Cancelled ? now.AddDays(-ds.DaysAgo + 1) : null,
                    ExpectedDelivery = today.AddDays(ds.Status == DealStatus.Delivered ? -2 : 5),
                    DeliveredAt = ds.Status == DealStatus.Delivered ? now.AddDays(-2) : null
                };
                if (ds.Status == DealStatus.Delivered)
                {
                    deal.EinvoiceNo = $"TT78-2603-{ds.Code[^3..]}";
                    deal.InsurancePolicyCode = $"HDBH-2603-{ds.Code[^3..]}";
                    deal.WarrantyStampCode = $"QR-BH-{ds.Vin?[^6..]}";
                    deal.LoyaltyInfo = $"MB-{ds.Code[^3..]} +15.000đ (Hạng Vàng)";
                }
                db.Deals.Add(deal);
            }
            else
            {
                // Đồng bộ chuẩn thuế VN 2026 trên các Deal seed sẵn (tránh cộng trùng VAT trên DB cũ)
                curDeal.IsPriceVatInclusive = true;
                curDeal.ProvinceCode ??= rolling.ProvinceCode;
                if (curDeal.TaxBasePrice <= 0) curDeal.TaxBasePrice = rolling.TaxBasePrice;
                curDeal.VatAmount = rolling.ExtractedVat;
                curDeal.RegistrationFee = rolling.RegistrationFee;
                curDeal.PlateFee = rolling.PlateFee;
                if (curDeal.FunnelStage == ShowroomFunnelStage.Quoted && ds.Funnel != ShowroomFunnelStage.Quoted)
                    curDeal.FunnelStage = ds.Funnel;
                if (ds.Status == DealStatus.Delivered && string.IsNullOrWhiteSpace(curDeal.EinvoiceNo))
                    curDeal.EinvoiceNo = $"TT78-2603-{ds.Code[^3..]}";
            }
        }
        await db.SaveChangesAsync();

        // 5. Backfill HandoverChecklists cho các Deal đã cọc / đã giao
        var seededDeals = await db.Deals.IgnoreQueryFilters()
            .Include(d => d.Model).Include(d => d.Lead)
            .Where(d => d.OrgId == orgId && d.Status != DealStatus.Cancelled)
            .ToListAsync();
        var existingChecklists = (await db.HandoverChecklists.IgnoreQueryFilters()
            .Where(h => h.OrgId == orgId).Select(h => h.DealId).ToListAsync()).ToHashSet();

        foreach (var d in seededDeals.Where(x => x.Status is DealStatus.Deposited or DealStatus.Delivered))
        {
            if (!existingChecklists.Add(d.Id)) continue;
            var isDelivered = d.Status == DealStatus.Delivered;
            var items = HandoverChecklist.CreateDefaultPdiItems();
            for (var i = 0; i < items.Count; i++)
            {
                items[i].Checked = isDelivered || i < 8;
                items[i].Note = items[i].Checked ? "Đạt chuẩn showroom 3S" : null;
            }
            var hc = new HandoverChecklist
            {
                OrgId = orgId,
                DealId = d.Id,
                VinVerified = !string.IsNullOrWhiteSpace(d.Vin),
                EngineNoVerified = !string.IsNullOrWhiteSpace(d.EngineNo),
                ChassisNoVerified = !string.IsNullOrWhiteSpace(d.ChassisNo),
                PdiItemsJson = JsonSerializer.Serialize(items),
                PdiPassedCount = items.Count(x => x.Checked),
                PdiTotalCount = items.Count,
                PdiInspector = isDelivered ? "KTV Trưởng Hùng" : "Đang kiểm định",
                PdiCompletedAt = isDelivered ? d.DeliveredAt?.AddHours(-4) : null,
                DepositCleared = d.DepositAmount > 0,
                BankDisbursementCleared = d.PaymentMethod != PayMethod.Installment || isDelivered,
                EinvoiceNo = isDelivered ? (d.EinvoiceNo ?? $"TT78-2603-{d.Code[^3..]}") : null,
                EinvoiceIssued = isDelivered,
                EinvoiceXmlPreview = TaxAndLoanService.BuildDealEinvoiceXml(d),
                AccessoriesVerified = isDelivered,
                AccessoriesNote = "Thảm sàn 6D, dán phim cách nhiệt, camera hành trình",
                CustomerSignOffName = isDelivered ? (d.BuyerName ?? d.Lead?.Name) : null,
                CustomerSignedAt = isDelivered ? d.DeliveredAt : null,
                HandoverNotes = isDelivered ? "Bàn giao xe đủ hồ sơ, khách hàng hài lòng 5/5" : "Đang hoàn thiện PDI & chuẩn bị giao xe",
                UpdatedAt = DateTime.Now
            };
            db.HandoverChecklists.Add(hc);
        }
        await db.SaveChangesAsync();

        await SeedWave2And3DataAsync(db, orgId, modelsByCode, leadsByCode, now, today);
    }

    private static async Task SeedWave2And3DataAsync(
        AppDbContext db,
        Guid orgId,
        Dictionary<string, VehicleModel> modelsByCode,
        Dictionary<string, Lead> leadsByCode,
        DateTime now,
        DateTime today)
    {
        // 6. Chi nhánh Showroom
        if (!await db.ShowroomBranches.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.ShowroomBranches.AddRange(
                new ShowroomBranch { OrgId = orgId, BranchCode = "SR-HN-01", BranchName = "Showroom 3S Cầu Giấy", Region = "Miền Bắc", ProvinceCode = "HN", Address = "Số 16 Phạm Hùng, Nam Từ Liêm, Hà Nội", Phone = "024-3795-8888", ManagerName = "Nguyễn Hoàng Việt", BayCount = 18 },
                new ShowroomBranch { OrgId = orgId, BranchCode = "SR-HN-02", BranchName = "Showroom 3S Long Biên", Region = "Miền Bắc", ProvinceCode = "HN", Address = "Số 5 Nguyễn Văn Linh, Long Biên, Hà Nội", Phone = "024-3650-9999", ManagerName = "Trần Minh Quang", BayCount = 14 },
                new ShowroomBranch { OrgId = orgId, BranchCode = "SR-HP-01", BranchName = "Showroom 3S Hải Phòng", Region = "Miền Bắc", ProvinceCode = "HP", Address = "KĐT Vinhomes Imperia, Hồng Bàng, Hải Phòng", Phone = "0225-388-6688", ManagerName = "Lê Thành Đạt", BayCount = 12 },
                new ShowroomBranch { OrgId = orgId, BranchCode = "SR-DN-01", BranchName = "Showroom 3S Đà Nẵng", Region = "Miền Trung", ProvinceCode = "DN", Address = "Số 180 Nguyễn Hữu Thọ, Hải Châu, Đà Nẵng", Phone = "0236-365-5566", ManagerName = "Phạm Văn Hải", BayCount = 10 },
                new ShowroomBranch { OrgId = orgId, BranchCode = "SR-HCM-01", BranchName = "Showroom 3S Quận 7", Region = "Miền Nam", ProvinceCode = "HCM", Address = "Số 45 Nguyễn Văn Linh, Quận 7, TP.HCM", Phone = "028-5412-7788", ManagerName = "Đoàn Ngọc Tuấn", BayCount = 20 }
            );
            await db.SaveChangesAsync();
        }

        // 7. Tư vấn bán hàng (Sales Consultants)
        if (!await db.SalesConsultants.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.SalesConsultants.AddRange(
                new SalesConsultant { OrgId = orgId, StaffCode = "TVBH-01", FullName = "Sale Hoa", Phone = "0901001001", Email = "hoa.sale@minishowroom.vn", BranchCode = "SR-HN-01", TeamName = "Nhóm Sedan & B-SUV", MonthlyTargetUnits = 6, MaxDiscountLimitPct = 5m, CommissionTier = "Senior" },
                new SalesConsultant { OrgId = orgId, StaffCode = "TVBH-02", FullName = "Sale Nam", Phone = "0901001002", Email = "nam.sale@minishowroom.vn", BranchCode = "SR-HN-01", TeamName = "Nhóm C/D-SUV", MonthlyTargetUnits = 6, MaxDiscountLimitPct = 5m, CommissionTier = "Senior" },
                new SalesConsultant { OrgId = orgId, StaffCode = "TVBH-03", FullName = "Sale Tuấn", Phone = "0901001003", Email = "tuan.sale@minishowroom.vn", BranchCode = "SR-HN-02", TeamName = "Nhóm Xe điện EV", MonthlyTargetUnits = 5, MaxDiscountLimitPct = 6m, CommissionTier = "Lead" },
                new SalesConsultant { OrgId = orgId, StaffCode = "TVBH-04", FullName = "Sale Thảo", Phone = "0901001004", Email = "thao.sale@minishowroom.vn", BranchCode = "SR-HCM-01", TeamName = "Nhóm MPV & E-SUV", MonthlyTargetUnits = 5, MaxDiscountLimitPct = 5m, CommissionTier = "Standard" }
            );
            await db.SaveChangesAsync();
        }

        // 8. Biểu thuế LPTB & Biển số VN 2026
        if (!await db.RegistrationFeeRules.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            foreach (var p in TaxAndLoanService.Provinces.Take(10))
            {
                db.RegistrationFeeRules.Add(new RegistrationFeeRule
                {
                    OrgId = orgId,
                    ProvinceCode = p.Code,
                    ProvinceName = p.Name,
                    FeeZone = p.FeeZone,
                    PassengerLptbPct = Math.Round(p.RegistrationRate * 100m, 1),
                    PickupLptbPct = Math.Round(p.RegistrationRate * 60m, 1),
                    EvLptbPct = 0m,
                    PlateFeeVnd = p.PlateFee,
                    LegalNote = p.LegalNote
                });
            }
            await db.SaveChangesAsync();
        }

        // 9. Ngân hàng đối tác
        if (!await db.BankPartners.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.BankPartners.AddRange(
                new BankPartner { OrgId = orgId, BankCode = "TCB", BankName = "Techcombank Auto", PreferentialRatePct = 7.9m, MaxLtvPct = 85m, MaxTermMonths = 96, SlaApprovalHours = 12, RmContactName = "Nguyễn Thu Hà", RmPhone = "0988111222" },
                new BankPartner { OrgId = orgId, BankCode = "VCB", BankName = "Vietcombank", PreferentialRatePct = 7.5m, MaxLtvPct = 80m, MaxTermMonths = 84, SlaApprovalHours = 24, RmContactName = "Trần Đức Thắng", RmPhone = "0988333444" },
                new BankPartner { OrgId = orgId, BankCode = "VPB", BankName = "VPBank Auto", PreferentialRatePct = 8.4m, MaxLtvPct = 85m, MaxTermMonths = 96, SlaApprovalHours = 4, RmContactName = "Phạm Lan Anh", RmPhone = "0988555666" },
                new BankPartner { OrgId = orgId, BankCode = "BIDV", BankName = "BIDV", PreferentialRatePct = 7.6m, MaxLtvPct = 80m, MaxTermMonths = 84, SlaApprovalHours = 24, RmContactName = "Lê Hoàng Minh", RmPhone = "0988777888" },
                new BankPartner { OrgId = orgId, BankCode = "VIB", BankName = "VIB Auto", PreferentialRatePct = 8.1m, MaxLtvPct = 80m, MaxTermMonths = 96, SlaApprovalHours = 8, RmContactName = "Vũ Gia Khánh", RmPhone = "0988999000" }
            );
            await db.SaveChangesAsync();
        }

        // 10. Gói phụ kiện & Khuyến mãi
        if (!await db.AccessoryPackages.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.AccessoryPackages.AddRange(
                new AccessoryPackage { OrgId = orgId, PackageCode = "PK-3M-CRYSTAL", PackageName = "Gói dán phim cách nhiệt 3M Crystalline toàn xe", Category = "Phim cách nhiệt", CostPrice = 8_500_000m, RetailPrice = 14_500_000m, ApplicableModels = "ALL" },
                new AccessoryPackage { OrgId = orgId, PackageCode = "PK-COMBO-3S", PackageName = "Combo Thảm 6D + Cam hành trình Vietmap + Bậc bước", Category = "Combo 3S", CostPrice = 5_800_000m, RetailPrice = 10_000_000m, ApplicableModels = "ALL" },
                new AccessoryPackage { OrgId = orgId, PackageCode = "PK-EV-WALLBOX", PackageName = "Bộ sạc tại nhà Wallbox 7.4kW + Lắp đặt chuẩn EV", Category = "Sạc xe điện", CostPrice = 12_000_000m, RetailPrice = 19_500_000m, ApplicableModels = "IONIQ5" },
                new AccessoryPackage { OrgId = orgId, PackageCode = "PK-CERAMIC", PackageName = "Phủ Ceramic Pro 9H bảo vệ sơn 3 năm", Category = "Chăm sóc sơn", CostPrice = 6_200_000m, RetailPrice = 11_000_000m, ApplicableModels = "SANTA,PALISADE,TUC" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.PromotionCampaigns.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.PromotionCampaigns.AddRange(
                new PromotionCampaign { OrgId = orgId, PromoCode = "KM-SUV-26", PromoName = "Ưu đãi trước bạ SUV tháng cao điểm", DiscountType = "Amount", DiscountValue = 25_000_000m, ApplicableModelCodes = "TUC,SANTA,PALISADE", TotalBudget = 800_000_000m, RedeemedAmount = 125_000_000m },
                new PromotionCampaign { OrgId = orgId, PromoCode = "KM-EV-GREEN", PromoName = "Tặng sạc Wallbox + Miễn phí sạc 1 năm IONIQ 5", DiscountType = "AccessoryGift", DiscountValue = 35_000_000m, ApplicableModelCodes = "IONIQ5", TotalBudget = 500_000_000m, RedeemedAmount = 70_000_000m },
                new PromotionCampaign { OrgId = orgId, PromoCode = "KM-LOYAL-5", PromoName = "Giảm thêm 2% cho khách hàng nâng đời / giới thiệu", DiscountType = "Percent", DiscountValue = 2m, ApplicableModelCodes = "ALL", TotalBudget = 300_000_000m, RedeemedAmount = 45_000_000m }
            );
            await db.SaveChangesAsync();
        }

        // 11. Reason Codes chuẩn BI Pareto
        if (!await db.ReasonCodes.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.ReasonCodes.AddRange(
                new ReasonCode { OrgId = orgId, Category = "LeadLost", Code = "COMPETITOR", Title = "Chọn hãng xe đối thủ", Description = "Khách chuyển sang Mazda/Kia/Toyota/VinFast" },
                new ReasonCode { OrgId = orgId, Category = "LeadLost", Code = "PRICE_HIGH", Title = "Giá lăn bánh cao hơn kỳ vọng", Description = "Chưa khớp ngân sách hoặc ưu đãi" },
                new ReasonCode { OrgId = orgId, Category = "LeadLost", Code = "USED_CAR", Title = "Chuyển sang mua xe lướt", Description = "Khách ưu tiên xe đã qua sử dụng để tiết kiệm LPTB" },
                new ReasonCode { OrgId = orgId, Category = "DealCancel", Code = "BANK_REJECT", Title = "Không đạt thẩm định tín dụng NH", Description = "Nợ xấu CIC hoặc không chứng minh được thu nhập" },
                new ReasonCode { OrgId = orgId, Category = "DealCancel", Code = "ETA_LATE", Title = "Thời gian chờ giao xe / màu quá lâu", Description = "Kho không sẵn màu nội/ngoại thất đúng hạn" },
                new ReasonCode { OrgId = orgId, Category = "Delay", Code = "PDI_REWORK", Title = "Chờ xử lý kỹ thuật PDI / đăng kiểm", Description = "Phát hiện lỗi thẩm mỹ/linh kiện cần xử lý trước giao" }
            );
            await db.SaveChangesAsync();
        }

        // 12. Kho xe Thực tế (VehicleUnits) — đồng bộ cả xe đã gán vào Deal lẫn xe tồn kho sẵn sàng (0-30, 31-60, 61-90, >90 ngày)
        if (!await db.VehicleUnits.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            var allDeals = await db.Deals.IgnoreQueryFilters().Include(d => d.Model).Where(d => d.OrgId == orgId).ToListAsync();
            foreach (var d in allDeals.Where(x => !string.IsNullOrWhiteSpace(x.Vin) && x.Status != DealStatus.Cancelled))
            {
                db.VehicleUnits.Add(new VehicleUnit
                {
                    OrgId = orgId,
                    Vin = d.Vin!,
                    ChassisNo = d.ChassisNo,
                    EngineNo = d.EngineNo,
                    ModelId = d.ModelId,
                    ModelCode = d.Model?.Code ?? "",
                    ModelName = d.Model?.Name ?? "",
                    BranchCode = "SR-HN-01",
                    WarehouseZone = d.Status == DealStatus.Delivered ? "Đã bàn giao" : "Khu chờ giao PDI",
                    ExteriorColor = d.Color ?? d.Model?.Color ?? "Đen",
                    Status = d.Status == DealStatus.Delivered ? "Delivered" : "Allocated",
                    PdiStatus = d.Status == DealStatus.Delivered ? "Passed" : "InProgress",
                    ArrivalDate = today.AddDays(-Math.Max(15, (int)(now - d.CreatedAt).TotalDays + 14)),
                    CostPrice = d.Model?.CostPrice ?? 0m,
                    DealerInvoicePrice = d.Model?.ListPrice ?? d.Price,
                    ReservedDealId = d.Id,
                    ReservedDealCode = d.Code
                });
            }

            void AddStock(string vin, string eng, string chas, string modelCode, string color, string branch, string zone, int ageDays, string status = "InStock")
            {
                if (!modelsByCode.TryGetValue(modelCode, out var m)) return;
                db.VehicleUnits.Add(new VehicleUnit
                {
                    OrgId = orgId, Vin = vin, EngineNo = eng, ChassisNo = chas,
                    ModelId = m.Id, ModelCode = m.Code, ModelName = m.Name,
                    BranchCode = branch, WarehouseZone = zone, ExteriorColor = color,
                    Status = status, PdiStatus = "Passed", ArrivalDate = today.AddDays(-ageDays),
                    CostPrice = m.CostPrice, DealerInvoicePrice = m.ListPrice
                });
            }

            AddStock("KMHACC26STK10001", "G4FL10001", "RLHAC10001", "ACC", "Trắng", "SR-HN-01", "Bãi A1", 12);
            AddStock("KMHACC26STK10002", "G4FL10002", "RLHAC10002", "ACC", "Đen", "SR-HN-02", "Bãi B2", 28);
            AddStock("KMHTUC26STK10003", "G4NA10003", "RLHTU10003", "TUC", "Đen", "SR-HN-01", "Sảnh trưng bày", 18);
            AddStock("KMHTUC26STK10004", "G4NA10004", "RLHTU10004", "TUC", "Trắng", "SR-HP-01", "Bãi HP-01", 46);
            AddStock("KMHSAN26STK10005", "G4KN10005", "RLHSF10005", "SANTA", "Bạc", "SR-HN-01", "Bãi A2", 37);
            AddStock("KMHCRE26STK10006", "G4FL10006", "RLHCR10006", "CRETA", "Đỏ", "SR-HCM-01", "Bãi Q7-01", 68);
            AddStock("KMHELA26STK10007", "G4FJ10007", "RLHEL10007", "ELANTRA", "Xanh Dương", "SR-DN-01", "Bãi ĐN-01", 74);
            AddStock("KMHCUS26STK10008", "G4KH10008", "RLHCU10008", "CUSTIN", "Xám Kim Loại", "SR-HCM-01", "Sảnh Q7", 21);
            AddStock("KMHPAL26STK10009", "D4HB10009", "RLHPL10009", "PALISADE", "Đen Ngọc Trai", "SR-HN-01", "Bãi VIP", 96);
            AddStock("KMHIQ526STK10010", "EV7210010", "RLHIQ10010", "IONIQ5", "Xám Titan", "SR-HN-02", "Trạm sạc EV", 14);
            AddStock("KMHSTG26STK10011", "G4FL10011", "RLHST10011", "STARGAZER", "Trắng Ngọc", "SR-HCM-01", "Bãi Q7-02", 52, "InTransit");
            AddStock("KMHVEN26STK10012", "G3LC10012", "RLHVN10012", "VENUE", "Vàng Cát", "SR-HN-01", "Bãi A3", 9);
            await db.SaveChangesAsync();
        }

        // 13. Đội xe Lái thử (Demo Vehicles)
        if (!await db.DemoVehicles.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            void AddDemo(string code, string plate, string modelCode, string branch, int odo)
            {
                if (!modelsByCode.TryGetValue(modelCode, out var m)) return;
                db.DemoVehicles.Add(new DemoVehicle
                {
                    OrgId = orgId, VehicleCode = code, PlateNo = plate, ModelId = m.Id, ModelName = m.Name,
                    BranchCode = branch, CurrentOdo = odo, Status = "Available"
                });
            }
            AddDemo("DEMO-ACC-01", "30A-668.01", "ACC", "SR-HN-01", 4200);
            AddDemo("DEMO-TUC-01", "30A-668.02", "TUC", "SR-HN-01", 6150);
            AddDemo("DEMO-SF-01", "30K-889.03", "SANTA", "SR-HN-02", 3400);
            AddDemo("DEMO-EV5-01", "30K-889.05", "IONIQ5", "SR-HN-01", 2150);
            AddDemo("DEMO-CUS-01", "51K-772.09", "CUSTIN", "SR-HCM-01", 5120);
            await db.SaveChangesAsync();
        }

        // 14. Khách hàng Master (CustomerMaster) + Xe cũ Trade-in
        if (!await db.CustomerMasters.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.CustomerMasters.AddRange(
                new CustomerMaster { OrgId = orgId, CustomerCode = "KH-SR-001", CustomerType = "Cá nhân", FullName = "Đỗ Quốc Huy", Phone = "0906666666", Email = "huy.dq@gmail.com", IdentityNo = "001096666666", ProvinceCode = "HN", Address = "Hoàng Mai, Hà Nội", LoyaltyTier = "Vàng", PointsBalance = 18500 },
                new CustomerMaster { OrgId = orgId, CustomerCode = "KH-SR-002", CustomerType = "Doanh nghiệp", FullName = "Hoàng Ngọc Lan", Phone = "0912778899", Email = "lan.hn@vingroup.net", TaxCode = "0108991122", ProvinceCode = "HN", Address = "Long Biên, Hà Nội", LoyaltyTier = "Kim cương", PointsBalance = 42000 },
                new CustomerMaster { OrgId = orgId, CustomerCode = "KH-SR-003", CustomerType = "Cá nhân", FullName = "Lê Hoàng Cường", Phone = "0903333333", IdentityNo = "027093333333", ProvinceCode = "BN", Address = "TP Bắc Ninh, Bắc Ninh", LoyaltyTier = "Bạc", PointsBalance = 5000 },
                new CustomerMaster { OrgId = orgId, CustomerCode = "KH-SR-004", CustomerType = "Cá nhân", FullName = "Bùi Tiến Dũng", Phone = "0988334455", IdentityNo = "022088334455", ProvinceCode = "QN", Address = "Hạ Long, Quảng Ninh", LoyaltyTier = "Vàng", PointsBalance = 12000 }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.TradeInAppraisals.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.TradeInAppraisals.AddRange(
                new TradeInAppraisal { OrgId = orgId, AppraisalNo = "TDIN-2603-01", CustomerName = "Lê Hoàng Cường", CustomerPhone = "0903333333", BrandModel = "Hyundai Kona 2.0 Đặc biệt", ManufactureYear = 2021, PlateNo = "99A-456.78", OdoKm = 48000, ConditionGrade = "A", OfferedPrice = 515_000_000m, ApprovedPrice = 515_000_000m, Status = "Accepted", AppraiserName = "KTV Xe cũ Tuấn", Note = "Xe chính chủ, bảo dưỡng hãng đủ kỳ" },
                new TradeInAppraisal { OrgId = orgId, AppraisalNo = "TDIN-2603-02", CustomerName = "Ngô Thị Mai Hương", CustomerPhone = "0936554433", BrandModel = "Kia Seltos 1.4 Premium", ManufactureYear = 2022, PlateNo = "51H-882.19", OdoKm = 36500, ConditionGrade = "B+", OfferedPrice = 545_000_000m, ApprovedPrice = 540_000_000m, Status = "Offered", AppraiserName = "KTV Xe cũ Minh", Note = "Đổi sang Custin 2.0T" }
            );
            await db.SaveChangesAsync();
        }

        // 15. Báo giá Showroom (ShowroomQuotations) & Phê duyệt CK >5% / >10%
        if (!await db.ShowroomQuotations.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            if (leadsByCode.TryGetValue("LD-SR-0002", out var l2) && modelsByCode.TryGetValue("TUC", out var mTuc))
                db.ShowroomQuotations.Add(new ShowroomQuotation { OrgId = orgId, QuoteNo = "BG-SR-001", LeadId = l2.Id, ModelId = mTuc.Id, CustomerName = l2.Name, CustomerPhone = l2.Phone, BranchCode = "SR-HP-01", SalesPerson = "Sale Nam", ProvinceCode = "HP", VehicleListPrice = mTuc.ListPrice, DiscountAmount = 15_000_000m, AccessoriesAmount = 10_000_000m, RollingEstimateTotal = 1_068_000_000m, DiscountPct = 1.6m, ApprovalTier = "Auto", ApprovalStatus = "SentToCustomer", ValidUntil = today.AddDays(12) });
            if (leadsByCode.TryGetValue("LD-SR-0009", out var l9) && modelsByCode.TryGetValue("CUSTIN", out var mCus))
                db.ShowroomQuotations.Add(new ShowroomQuotation { OrgId = orgId, QuoteNo = "BG-SR-002", LeadId = l9.Id, ModelId = mCus.Id, CustomerName = l9.Name, CustomerPhone = l9.Phone, BranchCode = "SR-HCM-01", SalesPerson = "Sale Tuấn", ProvinceCode = "HCM", VehicleListPrice = mCus.ListPrice, DiscountAmount = 72_000_000m, AccessoriesAmount = 10_000_000m, RollingEstimateTotal = 1_042_000_000m, DiscountPct = 7.21m, ApprovalTier = "Manager", ApprovalStatus = "PendingManager", Note = "Đề xuất chiết khấu 7.21% cạnh tranh MPV đối thủ", ValidUntil = today.AddDays(10) });
            if (leadsByCode.TryGetValue("LD-SR-0010", out var l10) && modelsByCode.TryGetValue("ELANTRA", out var mEla))
                db.ShowroomQuotations.Add(new ShowroomQuotation { OrgId = orgId, QuoteNo = "BG-SR-003", LeadId = l10.Id, ModelId = mEla.Id, CustomerName = l10.Name, CustomerPhone = l10.Phone, BranchCode = "SR-DN-01", SalesPerson = "Sale Thảo", ProvinceCode = "DN", VehicleListPrice = mEla.ListPrice, DiscountAmount = 95_000_000m, AccessoriesAmount = 10_000_000m, RollingEstimateTotal = 795_000_000m, DiscountPct = 11.89m, ApprovalTier = "Director", ApprovalStatus = "PendingDirector", Note = "Chiết khấu đặc biệt >10% xe tồn màu Xanh", ValidUntil = today.AddDays(7) });
            await db.SaveChangesAsync();
        }

        // 16. Phiếu thu (PaymentReceipts) & Hồ sơ Vay (LoanApplications) & Outbox & Audit
        var seededDealsAll = await db.Deals.IgnoreQueryFilters().Include(d => d.Lead).Where(d => d.OrgId == orgId).ToListAsync();
        if (!await db.PaymentReceipts.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            int seq = 1;
            foreach (var d in seededDealsAll.Where(x => x.DepositAmount > 0 && x.Status != DealStatus.Cancelled))
            {
                db.PaymentReceipts.Add(new PaymentReceipt
                {
                    OrgId = orgId,
                    ReceiptNo = $"PT-2603-{seq++:D3}",
                    DealId = d.Id,
                    DealCode = d.Code,
                    CustomerName = d.BuyerName ?? d.Lead?.Name ?? "",
                    ReceiptType = "Deposit",
                    PaymentMethod = d.PaymentMethod == PayMethod.Cash ? "Tiền mặt" : "VietQR",
                    BankRefNo = $"FT2603{seq:D5}",
                    Amount = d.DepositAmount,
                    VerificationStatus = "Verified",
                    VerifiedBy = "Kế toán Minh",
                    VerifiedAt = d.DepositAt ?? now.AddDays(-2),
                    CreatedAt = d.DepositAt ?? now.AddDays(-2)
                });
                if (d.Status == DealStatus.Delivered && d.Remaining > 0)
                {
                    db.PaymentReceipts.Add(new PaymentReceipt
                    {
                        OrgId = orgId,
                        ReceiptNo = $"PT-2603-{seq++:D3}",
                        DealId = d.Id,
                        DealCode = d.Code,
                        CustomerName = d.BuyerName ?? d.Lead?.Name ?? "",
                        ReceiptType = "Counterpart",
                        PaymentMethod = "Chuyển khoản NH",
                        BankRefNo = $"FT2603{seq:D5}",
                        Amount = d.Remaining,
                        VerificationStatus = "Verified",
                        VerifiedBy = "Kế toán Minh",
                        VerifiedAt = d.DeliveredAt ?? now.AddDays(-1),
                        CreatedAt = d.DeliveredAt ?? now.AddDays(-1)
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        if (!await db.LoanApplications.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            int seq = 1;
            foreach (var d in seededDealsAll.Where(x => x.PaymentMethod == PayMethod.Installment && x.LoanAmount > 0))
            {
                var st = d.Status == DealStatus.Delivered
                    ? "Disbursed"
                    : d.Status == DealStatus.Deposited ? "GuaranteeIssued" : "Submitted";
                db.LoanApplications.Add(new LoanApplication
                {
                    OrgId = orgId,
                    LoanNo = $"LN-2603-{seq++:D3}",
                    DealId = d.Id,
                    DealCode = d.Code,
                    CustomerName = d.BuyerName ?? d.Lead?.Name ?? "",
                    BankCode = d.BankName?.Contains("Vietcombank") == true ? "VCB" : d.BankName?.Contains("BIDV") == true ? "BIDV" : d.BankName?.Contains("VPBank") == true ? "VPB" : "TCB",
                    BankName = d.BankName ?? "Techcombank Auto",
                    LoanAmount = d.LoanAmount,
                    LtvPct = d.Price > 0 ? Math.Round(d.LoanAmount * 100m / d.Price, 1) : 75m,
                    TermMonths = d.LoanTermMonths > 0 ? d.LoanTermMonths : 60,
                    InterestRatePct = d.AnnualInterestRate > 0 ? d.AnnualInterestRate : 7.9m,
                    Status = st,
                    GuaranteeNo = st is "GuaranteeIssued" or "Disbursed" ? $"BL-{d.Code}" : null,
                    GuaranteeAmount = st is "GuaranteeIssued" or "Disbursed" ? d.LoanAmount : 0m,
                    DisbursedAt = st == "Disbursed" ? d.DeliveredAt : null,
                    CreatedAt = d.CreatedAt.AddHours(6)
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.IntegrationOutboxes.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            int evSeq = 1;
            foreach (var d in seededDealsAll.Where(x => x.Status == DealStatus.Delivered).Take(2))
            {
                db.IntegrationOutboxes.AddRange(
                    new IntegrationOutbox { OrgId = orgId, EventNo = $"EV-2603-{evSeq++:D3}", DealId = d.Id, DealCode = d.Code, TargetService = "QinvoiceLite", Endpoint = "/api/v1/invoices/xml-tt78", PayloadSummary = $"HĐĐT {d.EinvoiceNo} ({d.FinalPrice:N0} đ)", Status = "Sent", HttpStatus = 200, ResponseSummary = "Đã cấp mã CQT TT78", SentAt = d.DeliveredAt },
                    new IntegrationOutbox { OrgId = orgId, EventNo = $"EV-2603-{evSeq++:D3}", DealId = d.Id, DealCode = d.Code, TargetService = "MiniInsurance", Endpoint = "/api/ext/auto-policy", PayloadSummary = $"HĐBH {d.InsurancePolicyCode} · VIN {d.Vin}", Status = "Sent", HttpStatus = 200, ResponseSummary = "Cấp đơn TNDS thành công", SentAt = d.DeliveredAt },
                    new IntegrationOutbox { OrgId = orgId, EventNo = $"EV-2603-{evSeq++:D3}", DealId = d.Id, DealCode = d.Code, TargetService = "MiniStamp", Endpoint = "/api/ext/vehicle-stamp", PayloadSummary = $"Tem QR {d.WarrantyStampCode}", Status = "Sent", HttpStatus = 200, ResponseSummary = "Kích hoạt tem bảo hành", SentAt = d.DeliveredAt },
                    new IntegrationOutbox { OrgId = orgId, EventNo = $"EV-2603-{evSeq++:D3}", DealId = d.Id, DealCode = d.Code, TargetService = "MiniLoyalty", Endpoint = "/api/ext/auto-earn", PayloadSummary = d.LoyaltyInfo ?? "Tích điểm giao xe", Status = "Sent", HttpStatus = 200, ResponseSummary = "Đã cộng điểm thành viên", SentAt = d.DeliveredAt },
                    new IntegrationOutbox { OrgId = orgId, EventNo = $"EV-2603-{evSeq++:D3}", DealId = d.Id, DealCode = d.Code, TargetService = "MiniNotify", Endpoint = "/api/send", PayloadSummary = $"SMS chúc mừng {d.BuyerPhone}", Status = "Failed", HttpStatus = 504, ResponseSummary = "Timeout cổng SMS nhà mạng — sẵn sàng Retry", RetryCount = 1 }
                );
            }
            await db.SaveChangesAsync();
        }

        if (!await db.AuditLogs.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId))
        {
            db.AuditLogs.AddRange(
                new AuditLog { OrgId = orgId, EntityType = "ShowroomQuotation", EntityCode = "BG-SR-003", Action = "SubmitApproval", FromState = "Draft", ToState = "PendingDirector", Actor = "Sale Thảo", Detail = "Trình Giám đốc duyệt chiết khấu 11.89% (>10%)", CreatedAt = now.AddDays(-2) },
                new AuditLog { OrgId = orgId, EntityType = "Deal", EntityCode = "DL-SR-003", Action = "CompleteHandover", FromState = "Deposited", ToState = "Delivered", Actor = "KTV Trưởng Hùng", Detail = "Hoàn tất PDI 12/12, phát hành HĐĐT TT78 & bàn giao xe Tucson", CreatedAt = now.AddDays(-2) },
                new AuditLog { OrgId = orgId, EntityType = "LoanApplication", EntityCode = "LN-2603-002", Action = "GuaranteeIssued", FromState = "Appraised", ToState = "GuaranteeIssued", Actor = "Vietcombank RM", Detail = "Phát hành thư bảo lãnh giải ngân 900.000.000 đ", CreatedAt = now.AddDays(-1) }
            );
            await db.SaveChangesAsync();
        }
    }

    private static async Task ExecutePgDdlAsync(System.Data.Common.DbConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task MigratePostgresAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var def = TenantContext.DefaultOrgId;
        const string S = "minishowroom";
        var sql = new List<string>
        {
            $"CREATE SCHEMA IF NOT EXISTS {S}",
            $"CREATE TABLE IF NOT EXISTS {S}.\"Orgs\" (\"Id\" uuid PRIMARY KEY, \"Name\" text NOT NULL DEFAULT '', \"ApiKey\" text NOT NULL DEFAULT '', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Orgs_ApiKey\" ON {S}.\"Orgs\" (\"ApiKey\")",
            $"CREATE TABLE IF NOT EXISTS {S}.\"Models\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"Variant\" text NULL, \"ListPrice\" numeric(18,2) NOT NULL DEFAULT 0, \"TaxBasePrice\" numeric(18,2) NOT NULL DEFAULT 0, \"CostPrice\" numeric(18,2) NOT NULL DEFAULT 0, \"Color\" text NULL, \"ModelYear\" integer NULL, \"FuelType\" text NULL, \"Seats\" integer NULL, \"Segment\" text NULL, \"WarrantyMonths\" integer NOT NULL DEFAULT 36, \"IsActive\" boolean NOT NULL DEFAULT true)",
            $"CREATE TABLE IF NOT EXISTS {S}.\"Leads\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Email\" text NULL, \"IdentityNo\" text NULL, \"Address\" text NULL, \"ProvinceCode\" text NULL, \"Source\" integer NOT NULL DEFAULT 0, \"ModelId\" integer NULL REFERENCES {S}.\"Models\"(\"Id\"), \"Stage\" integer NOT NULL DEFAULT 0, \"FunnelStage\" integer NOT NULL DEFAULT 0, \"LostReason\" text NULL, \"SalesPerson\" text NULL, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"LostAt\" timestamp NULL)",
            $"CREATE TABLE IF NOT EXISTS {S}.\"TestDrives\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"LeadId\" integer NOT NULL REFERENCES {S}.\"Leads\"(\"Id\") ON DELETE CASCADE, \"ModelId\" integer NOT NULL REFERENCES {S}.\"Models\"(\"Id\") ON DELETE RESTRICT, \"ScheduledAt\" timestamp NOT NULL DEFAULT now(), \"Status\" integer NOT NULL DEFAULT 0, \"DriverLicenseNo\" text NULL, \"SalesPerson\" text NULL, \"OdoStart\" integer NULL, \"OdoEnd\" integer NULL, \"FeedbackScore\" integer NULL, \"Note\" text NULL)",
            $"CREATE TABLE IF NOT EXISTS {S}.\"Deals\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"Code\" text NOT NULL DEFAULT '', \"LeadId\" integer NOT NULL REFERENCES {S}.\"Leads\"(\"Id\") ON DELETE CASCADE, \"ModelId\" integer NOT NULL REFERENCES {S}.\"Models\"(\"Id\") ON DELETE RESTRICT, \"Price\" numeric(18,2) NOT NULL DEFAULT 0, \"Discount\" numeric(18,2) NOT NULL DEFAULT 0, \"DepositAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"IsPriceVatInclusive\" boolean NOT NULL DEFAULT true, \"ProvinceCode\" text NULL, \"TaxBasePrice\" numeric(18,2) NOT NULL DEFAULT 0, \"VatAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"RegistrationFee\" numeric(18,2) NOT NULL DEFAULT 0, \"PlateFee\" numeric(18,2) NOT NULL DEFAULT 0, \"InsuranceAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"AccessoriesAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"PaymentMethod\" integer NOT NULL DEFAULT 0, \"BankName\" text NULL, \"LoanAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"LoanTermMonths\" integer NOT NULL DEFAULT 60, \"AnnualInterestRate\" numeric(5,2) NOT NULL DEFAULT 7.9, \"BankApproved\" boolean NOT NULL DEFAULT false, \"Vin\" text NULL, \"EngineNo\" text NULL, \"ChassisNo\" text NULL, \"Color\" text NULL, \"LicensePlate\" text NULL, \"BuyerName\" text NULL, \"BuyerIdNo\" text NULL, \"BuyerPhone\" text NULL, \"BuyerAddress\" text NULL, \"SalesPerson\" text NULL, \"Status\" integer NOT NULL DEFAULT 0, \"FunnelStage\" integer NOT NULL DEFAULT 3, \"CancelReason\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"DepositAt\" timestamp NULL, \"ExpectedDelivery\" timestamp NULL, \"DeliveredAt\" timestamp NULL, \"EinvoiceNo\" text NULL, \"InsurancePolicyCode\" text NULL, \"WarrantyStampCode\" text NULL, \"LoyaltyInfo\" text NULL)",
            $"CREATE TABLE IF NOT EXISTS {S}.\"HandoverChecklists\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"DealId\" integer NOT NULL REFERENCES {S}.\"Deals\"(\"Id\") ON DELETE CASCADE, \"VinVerified\" boolean NOT NULL DEFAULT false, \"EngineNoVerified\" boolean NOT NULL DEFAULT false, \"ChassisNoVerified\" boolean NOT NULL DEFAULT false, \"PdiItemsJson\" text NOT NULL DEFAULT '[]', \"PdiPassedCount\" integer NOT NULL DEFAULT 0, \"PdiTotalCount\" integer NOT NULL DEFAULT 12, \"PdiInspector\" text NULL, \"PdiCompletedAt\" timestamp NULL, \"DepositCleared\" boolean NOT NULL DEFAULT false, \"BankDisbursementCleared\" boolean NOT NULL DEFAULT false, \"EinvoiceNo\" text NULL, \"EinvoiceIssued\" boolean NOT NULL DEFAULT false, \"EinvoiceXmlPreview\" text NULL, \"AccessoriesVerified\" boolean NOT NULL DEFAULT false, \"AccessoriesNote\" text NULL, \"CustomerSignOffName\" text NULL, \"CustomerSignedAt\" timestamp NULL, \"HandoverNotes\" text NULL, \"UpdatedAt\" timestamp NOT NULL DEFAULT now())",
            $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_HandoverChecklists_OrgId_DealId\" ON {S}.\"HandoverChecklists\" (\"OrgId\", \"DealId\")"
        };
        foreach (var t in new[] { "Models", "Leads", "TestDrives", "Deals", "HandoverChecklists" })
            sql.Add($"ALTER TABLE {S}.\"{t}\" ADD COLUMN IF NOT EXISTS \"OrgId\" uuid NOT NULL DEFAULT '{def}'");

        void Add(string t, string col, string type) => sql.Add($"ALTER TABLE {S}.\"{t}\" ADD COLUMN IF NOT EXISTS \"{col}\" {type}");
        foreach (var oc in new[] { "TaxCode", "LegalName", "Address", "Network", "LogoUrl" }) Add("Orgs", oc, "text NULL");
        Add("Models", "ModelYear", "integer"); Add("Models", "FuelType", "text"); Add("Models", "Seats", "integer");
        Add("Models", "Segment", "text"); Add("Models", "WarrantyMonths", "integer NOT NULL DEFAULT 36");
        Add("Models", "TaxBasePrice", "numeric(18,2) NOT NULL DEFAULT 0");
        Add("Models", "CostPrice", "numeric(18,2) NOT NULL DEFAULT 0");
        Add("Models", "ImageUrl", "text");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"MediaAssets\" (\"Id\" text PRIMARY KEY, \"OwnerType\" text NOT NULL DEFAULT '', \"OwnerId\" text NOT NULL DEFAULT '', \"ContentType\" text NOT NULL DEFAULT '', \"Base64Data\" text NOT NULL DEFAULT '', \"UpdatedAtUtc\" timestamp NOT NULL DEFAULT now())");

        Add("Leads", "IdentityNo", "text"); Add("Leads", "Address", "text");
        Add("Leads", "ProvinceCode", "text"); Add("Leads", "FunnelStage", "integer NOT NULL DEFAULT 0");
        Add("Leads", "LostReason", "text");

        Add("TestDrives", "DriverLicenseNo", "text"); Add("TestDrives", "DemoVehicleCode", "text");
        Add("TestDrives", "SalesPerson", "text"); Add("TestDrives", "OdoStart", "integer");
        Add("TestDrives", "OdoEnd", "integer"); Add("TestDrives", "FeedbackScore", "integer");

        foreach (var c in new[] { "VatAmount", "RegistrationFee", "PlateFee", "InsuranceAmount", "AccessoriesAmount", "LoanAmount", "TaxBasePrice", "ForfeitFee", "RefundAmount" })
            Add("Deals", c, "numeric(18,2) NOT NULL DEFAULT 0");
        Add("Deals", "IsPriceVatInclusive", "boolean NOT NULL DEFAULT true");
        Add("Deals", "ProvinceCode", "text");
        Add("Deals", "BranchCode", "text");
        Add("Deals", "QuotationNo", "text");
        Add("Deals", "TradeInAppraisalId", "integer");
        Add("Deals", "PaymentMethod", "integer NOT NULL DEFAULT 0");
        Add("Deals", "LoanTermMonths", "integer NOT NULL DEFAULT 60");
        Add("Deals", "AnnualInterestRate", "numeric(5,2) NOT NULL DEFAULT 7.9");
        Add("Deals", "BankApproved", "boolean NOT NULL DEFAULT false");
        Add("Deals", "FunnelStage", "integer NOT NULL DEFAULT 3");
        Add("Deals", "CancelReason", "text");
        Add("Deals", "EinvoiceNo", "text");
        foreach (var c in new[] { "BankName", "Vin", "EngineNo", "ChassisNo", "Color", "LicensePlate", "BuyerName", "BuyerIdNo", "BuyerPhone", "BuyerAddress", "SalesPerson" })
            Add("Deals", c, "text");
        Add("Deals", "ExpectedDelivery", "timestamp");
        Add("Deals", "InsurancePolicyCode", "text");
        Add("Deals", "WarrantyStampCode", "text");
        Add("Deals", "LoyaltyInfo", "text");

        // Wave 2-3 Tables in Postgres
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"ShowroomBranches\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"BranchCode\" text NOT NULL DEFAULT '', \"BranchName\" text NOT NULL DEFAULT '', \"Region\" text NOT NULL DEFAULT '', \"ProvinceCode\" text NOT NULL DEFAULT 'HN', \"Address\" text NULL, \"Phone\" text NULL, \"ManagerName\" text NULL, \"BayCount\" integer NOT NULL DEFAULT 12, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"VehicleUnits\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"Vin\" text NOT NULL DEFAULT '', \"ChassisNo\" text NULL, \"EngineNo\" text NULL, \"ModelId\" integer NOT NULL DEFAULT 0, \"ModelCode\" text NOT NULL DEFAULT '', \"ModelName\" text NOT NULL DEFAULT '', \"BranchCode\" text NOT NULL DEFAULT 'SR-HN-01', \"WarehouseZone\" text NOT NULL DEFAULT '', \"ExteriorColor\" text NOT NULL DEFAULT '', \"InteriorColor\" text NOT NULL DEFAULT 'Đen', \"ProductionYear\" integer NOT NULL DEFAULT 2026, \"Status\" text NOT NULL DEFAULT 'InStock', \"PdiStatus\" text NOT NULL DEFAULT 'Passed', \"ArrivalDate\" timestamp NOT NULL DEFAULT now(), \"CostPrice\" numeric(18,2) NOT NULL DEFAULT 0, \"DealerInvoicePrice\" numeric(18,2) NOT NULL DEFAULT 0, \"ReservedDealId\" integer NULL, \"ReservedDealCode\" text NULL, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"SalesConsultants\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"StaffCode\" text NOT NULL DEFAULT '', \"FullName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Email\" text NULL, \"BranchCode\" text NOT NULL DEFAULT 'SR-HN-01', \"TeamName\" text NOT NULL DEFAULT '', \"MonthlyTargetUnits\" integer NOT NULL DEFAULT 5, \"MaxDiscountLimitPct\" numeric(5,2) NOT NULL DEFAULT 5, \"CommissionTier\" text NOT NULL DEFAULT 'Senior', \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"DemoVehicles\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"VehicleCode\" text NOT NULL DEFAULT '', \"PlateNo\" text NOT NULL DEFAULT '', \"Vin\" text NULL, \"ModelId\" integer NOT NULL DEFAULT 0, \"ModelName\" text NOT NULL DEFAULT '', \"BranchCode\" text NOT NULL DEFAULT 'SR-HN-01', \"CurrentOdo\" integer NOT NULL DEFAULT 0, \"InsuranceExpiry\" timestamp NOT NULL DEFAULT now(), \"Status\" text NOT NULL DEFAULT 'Available', \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"CustomerMasters\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"CustomerCode\" text NOT NULL DEFAULT '', \"CustomerType\" text NOT NULL DEFAULT 'Cá nhân', \"FullName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Email\" text NULL, \"IdentityNo\" text NULL, \"TaxCode\" text NULL, \"ProvinceCode\" text NOT NULL DEFAULT 'HN', \"Address\" text NULL, \"LoyaltyTier\" text NOT NULL DEFAULT 'Bạc', \"PointsBalance\" integer NOT NULL DEFAULT 0, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"RegistrationFeeRules\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"ProvinceCode\" text NOT NULL DEFAULT '', \"ProvinceName\" text NOT NULL DEFAULT '', \"FeeZone\" text NOT NULL DEFAULT '', \"PassengerLptbPct\" numeric(5,2) NOT NULL DEFAULT 12, \"PickupLptbPct\" numeric(5,2) NOT NULL DEFAULT 7.2, \"EvLptbPct\" numeric(5,2) NOT NULL DEFAULT 0, \"PlateFeeVnd\" numeric(18,2) NOT NULL DEFAULT 20000000, \"EffectiveFrom\" timestamp NOT NULL DEFAULT now(), \"LegalNote\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true)");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"AccessoryPackages\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"PackageCode\" text NOT NULL DEFAULT '', \"PackageName\" text NOT NULL DEFAULT '', \"Category\" text NOT NULL DEFAULT '', \"CostPrice\" numeric(18,2) NOT NULL DEFAULT 0, \"RetailPrice\" numeric(18,2) NOT NULL DEFAULT 0, \"Taxable\" boolean NOT NULL DEFAULT true, \"ApplicableModels\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true)");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"PromotionCampaigns\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"PromoCode\" text NOT NULL DEFAULT '', \"PromoName\" text NOT NULL DEFAULT '', \"DiscountType\" text NOT NULL DEFAULT 'Amount', \"DiscountValue\" numeric(18,2) NOT NULL DEFAULT 0, \"ApplicableModelCodes\" text NOT NULL DEFAULT 'ALL', \"TotalBudget\" numeric(18,2) NOT NULL DEFAULT 0, \"RedeemedAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"ValidFrom\" timestamp NOT NULL DEFAULT now(), \"ValidTo\" timestamp NOT NULL DEFAULT now(), \"IsActive\" boolean NOT NULL DEFAULT true)");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"BankPartners\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"BankCode\" text NOT NULL DEFAULT '', \"BankName\" text NOT NULL DEFAULT '', \"PreferentialRatePct\" numeric(5,2) NOT NULL DEFAULT 7.9, \"MaxLtvPct\" numeric(5,2) NOT NULL DEFAULT 85, \"MaxTermMonths\" integer NOT NULL DEFAULT 96, \"SlaApprovalHours\" integer NOT NULL DEFAULT 24, \"RmContactName\" text NULL, \"RmPhone\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true)");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"ReasonCodes\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"Category\" text NOT NULL DEFAULT '', \"Code\" text NOT NULL DEFAULT '', \"Title\" text NOT NULL DEFAULT '', \"Description\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true)");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"TradeInAppraisals\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"AppraisalNo\" text NOT NULL DEFAULT '', \"LeadId\" integer NULL, \"CustomerName\" text NOT NULL DEFAULT '', \"CustomerPhone\" text NOT NULL DEFAULT '', \"BrandModel\" text NOT NULL DEFAULT '', \"ManufactureYear\" integer NOT NULL DEFAULT 2021, \"PlateNo\" text NOT NULL DEFAULT '', \"Vin\" text NULL, \"OdoKm\" integer NOT NULL DEFAULT 0, \"ConditionGrade\" text NOT NULL DEFAULT 'A', \"OfferedPrice\" numeric(18,2) NOT NULL DEFAULT 0, \"ApprovedPrice\" numeric(18,2) NOT NULL DEFAULT 0, \"Status\" text NOT NULL DEFAULT 'Offered', \"AppraiserName\" text NULL, \"LinkedDealId\" integer NULL, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"ShowroomQuotations\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"QuoteNo\" text NOT NULL DEFAULT '', \"LeadId\" integer NOT NULL DEFAULT 0, \"ModelId\" integer NOT NULL DEFAULT 0, \"CustomerName\" text NOT NULL DEFAULT '', \"CustomerPhone\" text NOT NULL DEFAULT '', \"BranchCode\" text NOT NULL DEFAULT 'SR-HN-01', \"SalesPerson\" text NULL, \"ProvinceCode\" text NOT NULL DEFAULT 'HN', \"VehicleListPrice\" numeric(18,2) NOT NULL DEFAULT 0, \"DiscountAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"AccessoriesAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"RollingEstimateTotal\" numeric(18,2) NOT NULL DEFAULT 0, \"DiscountPct\" numeric(6,2) NOT NULL DEFAULT 0, \"ApprovalTier\" text NOT NULL DEFAULT 'Auto', \"ApprovalStatus\" text NOT NULL DEFAULT 'Draft', \"ApprovedBy\" text NULL, \"RejectReason\" text NULL, \"ConvertedDealId\" integer NULL, \"Note\" text NULL, \"ValidUntil\" timestamp NOT NULL DEFAULT now(), \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"PaymentReceipts\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"ReceiptNo\" text NOT NULL DEFAULT '', \"DealId\" integer NOT NULL DEFAULT 0, \"DealCode\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"ReceiptType\" text NOT NULL DEFAULT 'Deposit', \"PaymentMethod\" text NOT NULL DEFAULT 'VietQR', \"BankRefNo\" text NULL, \"Amount\" numeric(18,2) NOT NULL DEFAULT 0, \"VerificationStatus\" text NOT NULL DEFAULT 'Verified', \"VerifiedBy\" text NULL, \"VerifiedAt\" timestamp NULL, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"LoanApplications\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"LoanNo\" text NOT NULL DEFAULT '', \"DealId\" integer NOT NULL DEFAULT 0, \"DealCode\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"BankCode\" text NOT NULL DEFAULT '', \"BankName\" text NOT NULL DEFAULT '', \"LoanAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"LtvPct\" numeric(5,2) NOT NULL DEFAULT 75, \"TermMonths\" integer NOT NULL DEFAULT 60, \"InterestRatePct\" numeric(5,2) NOT NULL DEFAULT 7.9, \"Status\" text NOT NULL DEFAULT 'Submitted', \"GuaranteeNo\" text NULL, \"GuaranteeAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"DisbursedAt\" timestamp NULL, \"RejectReason\" text NULL, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"DealVinHistories\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"DealId\" integer NOT NULL DEFAULT 0, \"DealCode\" text NOT NULL DEFAULT '', \"OldVin\" text NULL, \"NewVin\" text NOT NULL DEFAULT '', \"Reason\" text NOT NULL DEFAULT '', \"ChangedBy\" text NOT NULL DEFAULT '', \"ChangedAt\" timestamp NOT NULL DEFAULT now())");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"IntegrationOutboxes\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"EventNo\" text NOT NULL DEFAULT '', \"DealId\" integer NOT NULL DEFAULT 0, \"DealCode\" text NOT NULL DEFAULT '', \"TargetService\" text NOT NULL DEFAULT '', \"Endpoint\" text NOT NULL DEFAULT '', \"PayloadSummary\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Pending', \"HttpStatus\" integer NULL, \"ResponseSummary\" text NULL, \"RetryCount\" integer NOT NULL DEFAULT 0, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"SentAt\" timestamp NULL)");
        sql.Add($"CREATE TABLE IF NOT EXISTS {S}.\"AuditLogs\" (\"Id\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"EntityType\" text NOT NULL DEFAULT '', \"EntityCode\" text NOT NULL DEFAULT '', \"Action\" text NOT NULL DEFAULT '', \"FromState\" text NULL, \"ToState\" text NULL, \"Actor\" text NOT NULL DEFAULT '', \"Detail\" text NOT NULL DEFAULT '', \"CreatedAt\" timestamp NOT NULL DEFAULT now())");

        foreach (var t in new[] { "Models", "Leads", "TestDrives", "Deals", "HandoverChecklists",
            "ShowroomBranches", "VehicleUnits", "SalesConsultants", "DemoVehicles", "CustomerMasters",
            "RegistrationFeeRules", "AccessoryPackages", "PromotionCampaigns", "BankPartners", "ReasonCodes",
            "TradeInAppraisals", "ShowroomQuotations", "PaymentReceipts", "LoanApplications",
            "DealVinHistories", "IntegrationOutboxes", "AuditLogs" })
            sql.Add($"SELECT setval(pg_get_serial_sequence('{S}.\"{t}\"', 'Id'), COALESCE((SELECT MAX(\"Id\") FROM {S}.\"{t}\"), 1), true)");

        var pgConn = db.Database.GetDbConnection();
        var closePg = pgConn.State != System.Data.ConnectionState.Open;
        if (closePg) await pgConn.OpenAsync();
        try
        {
            foreach (var s in sql)
            {
                try { await ExecutePgDdlAsync(pgConn, s); } catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("[VinaCore] Suppressed error: {0}", ex.Message); }
            }
        }
        finally
        {
            if (closePg) await pgConn.CloseAsync();
        }
    }

    private static async Task MigrateSqliteAutoAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            var def = TenantContext.DefaultOrgId;
            await ExecuteSqliteAsync(conn,
                $"CREATE TABLE IF NOT EXISTS \"HandoverChecklists\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"DealId\" INTEGER NOT NULL, \"VinVerified\" INTEGER NOT NULL DEFAULT 0, \"EngineNoVerified\" INTEGER NOT NULL DEFAULT 0, \"ChassisNoVerified\" INTEGER NOT NULL DEFAULT 0, \"PdiItemsJson\" TEXT NOT NULL DEFAULT '[]', \"PdiPassedCount\" INTEGER NOT NULL DEFAULT 0, \"PdiTotalCount\" INTEGER NOT NULL DEFAULT 12, \"PdiInspector\" TEXT NULL, \"PdiCompletedAt\" TEXT NULL, \"DepositCleared\" INTEGER NOT NULL DEFAULT 0, \"BankDisbursementCleared\" INTEGER NOT NULL DEFAULT 0, \"EinvoiceNo\" TEXT NULL, \"EinvoiceIssued\" INTEGER NOT NULL DEFAULT 0, \"EinvoiceXmlPreview\" TEXT NULL, \"AccessoriesVerified\" INTEGER NOT NULL DEFAULT 0, \"AccessoriesNote\" TEXT NULL, \"CustomerSignOffName\" TEXT NULL, \"CustomerSignedAt\" TEXT NULL, \"HandoverNotes\" TEXT NULL, \"UpdatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn,
                "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_HandoverChecklists_OrgId_DealId\" ON \"HandoverChecklists\" (\"OrgId\", \"DealId\");");

            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"ShowroomBranches\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"BranchCode\" TEXT NOT NULL DEFAULT '', \"BranchName\" TEXT NOT NULL DEFAULT '', \"Region\" TEXT NOT NULL DEFAULT '', \"ProvinceCode\" TEXT NOT NULL DEFAULT 'HN', \"Address\" TEXT NULL, \"Phone\" TEXT NULL, \"ManagerName\" TEXT NULL, \"BayCount\" INTEGER NOT NULL DEFAULT 12, \"IsActive\" INTEGER NOT NULL DEFAULT 1, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"VehicleUnits\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"Vin\" TEXT NOT NULL DEFAULT '', \"ChassisNo\" TEXT NULL, \"EngineNo\" TEXT NULL, \"ModelId\" INTEGER NOT NULL DEFAULT 0, \"ModelCode\" TEXT NOT NULL DEFAULT '', \"ModelName\" TEXT NOT NULL DEFAULT '', \"BranchCode\" TEXT NOT NULL DEFAULT 'SR-HN-01', \"WarehouseZone\" TEXT NOT NULL DEFAULT '', \"ExteriorColor\" TEXT NOT NULL DEFAULT '', \"InteriorColor\" TEXT NOT NULL DEFAULT 'Đen', \"ProductionYear\" INTEGER NOT NULL DEFAULT 2026, \"Status\" TEXT NOT NULL DEFAULT 'InStock', \"PdiStatus\" TEXT NOT NULL DEFAULT 'Passed', \"ArrivalDate\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, \"CostPrice\" TEXT NOT NULL DEFAULT '0', \"DealerInvoicePrice\" TEXT NOT NULL DEFAULT '0', \"ReservedDealId\" INTEGER NULL, \"ReservedDealCode\" TEXT NULL, \"Note\" TEXT NULL, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"SalesConsultants\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"StaffCode\" TEXT NOT NULL DEFAULT '', \"FullName\" TEXT NOT NULL DEFAULT '', \"Phone\" TEXT NOT NULL DEFAULT '', \"Email\" TEXT NULL, \"BranchCode\" TEXT NOT NULL DEFAULT 'SR-HN-01', \"TeamName\" TEXT NOT NULL DEFAULT '', \"MonthlyTargetUnits\" INTEGER NOT NULL DEFAULT 5, \"MaxDiscountLimitPct\" TEXT NOT NULL DEFAULT '5', \"CommissionTier\" TEXT NOT NULL DEFAULT 'Senior', \"IsActive\" INTEGER NOT NULL DEFAULT 1, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"DemoVehicles\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"VehicleCode\" TEXT NOT NULL DEFAULT '', \"PlateNo\" TEXT NOT NULL DEFAULT '', \"Vin\" TEXT NULL, \"ModelId\" INTEGER NOT NULL DEFAULT 0, \"ModelName\" TEXT NOT NULL DEFAULT '', \"BranchCode\" TEXT NOT NULL DEFAULT 'SR-HN-01', \"CurrentOdo\" INTEGER NOT NULL DEFAULT 0, \"InsuranceExpiry\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, \"Status\" TEXT NOT NULL DEFAULT 'Available', \"Note\" TEXT NULL, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"CustomerMasters\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"CustomerCode\" TEXT NOT NULL DEFAULT '', \"CustomerType\" TEXT NOT NULL DEFAULT 'Cá nhân', \"FullName\" TEXT NOT NULL DEFAULT '', \"Phone\" TEXT NOT NULL DEFAULT '', \"Email\" TEXT NULL, \"IdentityNo\" TEXT NULL, \"TaxCode\" TEXT NULL, \"ProvinceCode\" TEXT NOT NULL DEFAULT 'HN', \"Address\" TEXT NULL, \"LoyaltyTier\" TEXT NOT NULL DEFAULT 'Bạc', \"PointsBalance\" INTEGER NOT NULL DEFAULT 0, \"IsActive\" INTEGER NOT NULL DEFAULT 1, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"RegistrationFeeRules\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"ProvinceCode\" TEXT NOT NULL DEFAULT '', \"ProvinceName\" TEXT NOT NULL DEFAULT '', \"FeeZone\" TEXT NOT NULL DEFAULT '', \"PassengerLptbPct\" TEXT NOT NULL DEFAULT '12', \"PickupLptbPct\" TEXT NOT NULL DEFAULT '7.2', \"EvLptbPct\" TEXT NOT NULL DEFAULT '0', \"PlateFeeVnd\" TEXT NOT NULL DEFAULT '20000000', \"EffectiveFrom\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, \"LegalNote\" TEXT NULL, \"IsActive\" INTEGER NOT NULL DEFAULT 1);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"AccessoryPackages\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"PackageCode\" TEXT NOT NULL DEFAULT '', \"PackageName\" TEXT NOT NULL DEFAULT '', \"Category\" TEXT NOT NULL DEFAULT '', \"CostPrice\" TEXT NOT NULL DEFAULT '0', \"RetailPrice\" TEXT NOT NULL DEFAULT '0', \"Taxable\" INTEGER NOT NULL DEFAULT 1, \"ApplicableModels\" TEXT NULL, \"IsActive\" INTEGER NOT NULL DEFAULT 1);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"PromotionCampaigns\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"PromoCode\" TEXT NOT NULL DEFAULT '', \"PromoName\" TEXT NOT NULL DEFAULT '', \"DiscountType\" TEXT NOT NULL DEFAULT 'Amount', \"DiscountValue\" TEXT NOT NULL DEFAULT '0', \"ApplicableModelCodes\" TEXT NOT NULL DEFAULT 'ALL', \"TotalBudget\" TEXT NOT NULL DEFAULT '0', \"RedeemedAmount\" TEXT NOT NULL DEFAULT '0', \"ValidFrom\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, \"ValidTo\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, \"IsActive\" INTEGER NOT NULL DEFAULT 1);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"BankPartners\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"BankCode\" TEXT NOT NULL DEFAULT '', \"BankName\" TEXT NOT NULL DEFAULT '', \"PreferentialRatePct\" TEXT NOT NULL DEFAULT '7.9', \"MaxLtvPct\" TEXT NOT NULL DEFAULT '85', \"MaxTermMonths\" INTEGER NOT NULL DEFAULT 96, \"SlaApprovalHours\" INTEGER NOT NULL DEFAULT 24, \"RmContactName\" TEXT NULL, \"RmPhone\" TEXT NULL, \"IsActive\" INTEGER NOT NULL DEFAULT 1);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"ReasonCodes\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"Category\" TEXT NOT NULL DEFAULT '', \"Code\" TEXT NOT NULL DEFAULT '', \"Title\" TEXT NOT NULL DEFAULT '', \"Description\" TEXT NULL, \"IsActive\" INTEGER NOT NULL DEFAULT 1);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"TradeInAppraisals\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"AppraisalNo\" TEXT NOT NULL DEFAULT '', \"LeadId\" INTEGER NULL, \"CustomerName\" TEXT NOT NULL DEFAULT '', \"CustomerPhone\" TEXT NOT NULL DEFAULT '', \"BrandModel\" TEXT NOT NULL DEFAULT '', \"ManufactureYear\" INTEGER NOT NULL DEFAULT 2021, \"PlateNo\" TEXT NOT NULL DEFAULT '', \"Vin\" TEXT NULL, \"OdoKm\" INTEGER NOT NULL DEFAULT 0, \"ConditionGrade\" TEXT NOT NULL DEFAULT 'A', \"OfferedPrice\" TEXT NOT NULL DEFAULT '0', \"ApprovedPrice\" TEXT NOT NULL DEFAULT '0', \"Status\" TEXT NOT NULL DEFAULT 'Offered', \"AppraiserName\" TEXT NULL, \"LinkedDealId\" INTEGER NULL, \"Note\" TEXT NULL, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"ShowroomQuotations\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"QuoteNo\" TEXT NOT NULL DEFAULT '', \"LeadId\" INTEGER NOT NULL DEFAULT 0, \"ModelId\" INTEGER NOT NULL DEFAULT 0, \"CustomerName\" TEXT NOT NULL DEFAULT '', \"CustomerPhone\" TEXT NOT NULL DEFAULT '', \"BranchCode\" TEXT NOT NULL DEFAULT 'SR-HN-01', \"SalesPerson\" TEXT NULL, \"ProvinceCode\" TEXT NOT NULL DEFAULT 'HN', \"VehicleListPrice\" TEXT NOT NULL DEFAULT '0', \"DiscountAmount\" TEXT NOT NULL DEFAULT '0', \"AccessoriesAmount\" TEXT NOT NULL DEFAULT '0', \"RollingEstimateTotal\" TEXT NOT NULL DEFAULT '0', \"DiscountPct\" TEXT NOT NULL DEFAULT '0', \"ApprovalTier\" TEXT NOT NULL DEFAULT 'Auto', \"ApprovalStatus\" TEXT NOT NULL DEFAULT 'Draft', \"ApprovedBy\" TEXT NULL, \"RejectReason\" TEXT NULL, \"ConvertedDealId\" INTEGER NULL, \"Note\" TEXT NULL, \"ValidUntil\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"PaymentReceipts\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"ReceiptNo\" TEXT NOT NULL DEFAULT '', \"DealId\" INTEGER NOT NULL DEFAULT 0, \"DealCode\" TEXT NOT NULL DEFAULT '', \"CustomerName\" TEXT NOT NULL DEFAULT '', \"ReceiptType\" TEXT NOT NULL DEFAULT 'Deposit', \"PaymentMethod\" TEXT NOT NULL DEFAULT 'VietQR', \"BankRefNo\" TEXT NULL, \"Amount\" TEXT NOT NULL DEFAULT '0', \"VerificationStatus\" TEXT NOT NULL DEFAULT 'Verified', \"VerifiedBy\" TEXT NULL, \"VerifiedAt\" TEXT NULL, \"Note\" TEXT NULL, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"LoanApplications\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"LoanNo\" TEXT NOT NULL DEFAULT '', \"DealId\" INTEGER NOT NULL DEFAULT 0, \"DealCode\" TEXT NOT NULL DEFAULT '', \"CustomerName\" TEXT NOT NULL DEFAULT '', \"BankCode\" TEXT NOT NULL DEFAULT '', \"BankName\" TEXT NOT NULL DEFAULT '', \"LoanAmount\" TEXT NOT NULL DEFAULT '0', \"LtvPct\" TEXT NOT NULL DEFAULT '75', \"TermMonths\" INTEGER NOT NULL DEFAULT 60, \"InterestRatePct\" TEXT NOT NULL DEFAULT '7.9', \"Status\" TEXT NOT NULL DEFAULT 'Submitted', \"GuaranteeNo\" TEXT NULL, \"GuaranteeAmount\" TEXT NOT NULL DEFAULT '0', \"DisbursedAt\" TEXT NULL, \"RejectReason\" TEXT NULL, \"Note\" TEXT NULL, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"DealVinHistories\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"DealId\" INTEGER NOT NULL DEFAULT 0, \"DealCode\" TEXT NOT NULL DEFAULT '', \"OldVin\" TEXT NULL, \"NewVin\" TEXT NOT NULL DEFAULT '', \"Reason\" TEXT NOT NULL DEFAULT '', \"ChangedBy\" TEXT NOT NULL DEFAULT '', \"ChangedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"IntegrationOutboxes\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"EventNo\" TEXT NOT NULL DEFAULT '', \"DealId\" INTEGER NOT NULL DEFAULT 0, \"DealCode\" TEXT NOT NULL DEFAULT '', \"TargetService\" TEXT NOT NULL DEFAULT '', \"Endpoint\" TEXT NOT NULL DEFAULT '', \"PayloadSummary\" TEXT NOT NULL DEFAULT '', \"Status\" TEXT NOT NULL DEFAULT 'Pending', \"HttpStatus\" INTEGER NULL, \"ResponseSummary\" TEXT NULL, \"RetryCount\" INTEGER NOT NULL DEFAULT 0, \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, \"SentAt\" TEXT NULL);");
            await ExecuteSqliteAsync(conn, $"CREATE TABLE IF NOT EXISTS \"AuditLogs\" (\"Id\" INTEGER PRIMARY KEY AUTOINCREMENT, \"OrgId\" TEXT NOT NULL DEFAULT '{def}', \"EntityType\" TEXT NOT NULL DEFAULT '', \"EntityCode\" TEXT NOT NULL DEFAULT '', \"Action\" TEXT NOT NULL DEFAULT '', \"FromState\" TEXT NULL, \"ToState\" TEXT NULL, \"Actor\" TEXT NOT NULL DEFAULT '', \"Detail\" TEXT NOT NULL DEFAULT '', \"CreatedAt\" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);");

            await ExecuteSqliteAsync(conn, "CREATE TABLE IF NOT EXISTS \"MediaAssets\" (\"Id\" TEXT NOT NULL PRIMARY KEY, \"OwnerType\" TEXT NOT NULL DEFAULT '', \"OwnerId\" TEXT NOT NULL DEFAULT '', \"ContentType\" TEXT NOT NULL DEFAULT '', \"Base64Data\" TEXT NOT NULL DEFAULT '', \"UpdatedAtUtc\" TEXT NOT NULL DEFAULT '');");

            var delta = new Dictionary<string, (string Col, string Def)[]>
            {
                ["Models"] = [("TaxBasePrice", "TEXT NOT NULL DEFAULT '0'"), ("CostPrice", "TEXT NOT NULL DEFAULT '0'"), ("ImageUrl", "TEXT NULL")],
                ["Leads"] = [("ProvinceCode", "TEXT NULL"), ("FunnelStage", "INTEGER NOT NULL DEFAULT 0"), ("LostReason", "TEXT NULL")],
                ["TestDrives"] = [("DriverLicenseNo", "TEXT NULL"), ("DemoVehicleCode", "TEXT NULL"), ("SalesPerson", "TEXT NULL"), ("OdoStart", "INTEGER NULL"), ("OdoEnd", "INTEGER NULL"), ("FeedbackScore", "INTEGER NULL")],
                ["Deals"] = [
                    ("IsPriceVatInclusive", "INTEGER NOT NULL DEFAULT 1"),
                    ("ProvinceCode", "TEXT NULL"),
                    ("TaxBasePrice", "TEXT NOT NULL DEFAULT '0'"),
                    ("FunnelStage", "INTEGER NOT NULL DEFAULT 3"),
                    ("CancelReason", "TEXT NULL"),
                    ("BranchCode", "TEXT NULL"),
                    ("QuotationNo", "TEXT NULL"),
                    ("ForfeitFee", "TEXT NOT NULL DEFAULT '0'"),
                    ("RefundAmount", "TEXT NOT NULL DEFAULT '0'"),
                    ("TradeInAppraisalId", "INTEGER NULL"),
                    ("LoanTermMonths", "INTEGER NOT NULL DEFAULT 60"),
                    ("AnnualInterestRate", "TEXT NOT NULL DEFAULT '7.9'"),
                    ("BankApproved", "INTEGER NOT NULL DEFAULT 0"),
                    ("EinvoiceNo", "TEXT NULL")
                ]
            };

            foreach (var (table, cols) in delta)
            {
                var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                await using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = $"PRAGMA table_info(\"{table}\");";
                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync()) existing.Add(reader.GetString(1));
                }
                foreach (var (col, colDef) in cols)
                {
                    if (!existing.Contains(col))
                        await ExecuteSqliteAsync(conn, $"ALTER TABLE \"{table}\" ADD COLUMN \"{col}\" {colDef};");
                }
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    private static async Task ExecuteSqliteAsync(System.Data.Common.DbConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }
}
