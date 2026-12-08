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
        await MigratePostgresAsync(db);
        await MigrateSqliteAutoAsync(db);

        if (!await db.Orgs.AnyAsync(o => o.Id == TenantContext.DefaultOrgId))
        {
            db.Orgs.Add(new Org { Id = TenantContext.DefaultOrgId, Name = "Demo Showroom", ApiKey = TenantContext.DefaultApiKey });
            await db.SaveChangesAsync();
        }

        await SeedRichEnterpriseDataAsync(db);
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
        Add("Models", "ModelYear", "integer"); Add("Models", "FuelType", "text"); Add("Models", "Seats", "integer");
        Add("Models", "Segment", "text"); Add("Models", "WarrantyMonths", "integer NOT NULL DEFAULT 36");
        Add("Models", "TaxBasePrice", "numeric(18,2) NOT NULL DEFAULT 0");
        Add("Models", "CostPrice", "numeric(18,2) NOT NULL DEFAULT 0");

        Add("Leads", "IdentityNo", "text"); Add("Leads", "Address", "text");
        Add("Leads", "ProvinceCode", "text"); Add("Leads", "FunnelStage", "integer NOT NULL DEFAULT 0");
        Add("Leads", "LostReason", "text");

        Add("TestDrives", "DriverLicenseNo", "text"); Add("TestDrives", "SalesPerson", "text");
        Add("TestDrives", "OdoStart", "integer"); Add("TestDrives", "OdoEnd", "integer");
        Add("TestDrives", "FeedbackScore", "integer");

        foreach (var c in new[] { "VatAmount", "RegistrationFee", "PlateFee", "InsuranceAmount", "AccessoriesAmount", "LoanAmount", "TaxBasePrice" })
            Add("Deals", c, "numeric(18,2) NOT NULL DEFAULT 0");
        Add("Deals", "IsPriceVatInclusive", "boolean NOT NULL DEFAULT true");
        Add("Deals", "ProvinceCode", "text");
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

        foreach (var t in new[] { "Models", "Leads", "TestDrives", "Deals", "HandoverChecklists" })
            sql.Add($"SELECT setval(pg_get_serial_sequence('{S}.\"{t}\"', 'Id'), COALESCE((SELECT MAX(\"Id\") FROM {S}.\"{t}\"), 1), true)");

        try
        {
            await db.Database.ExecuteSqlRawAsync(string.Join(";\n", sql));
        }
        catch
        {
            foreach (var s in sql) try { await db.Database.ExecuteSqlRawAsync(s); } catch { }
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

            var delta = new Dictionary<string, (string Col, string Def)[]>
            {
                ["Models"] = [("TaxBasePrice", "TEXT NOT NULL DEFAULT '0'"), ("CostPrice", "TEXT NOT NULL DEFAULT '0'")],
                ["Leads"] = [("ProvinceCode", "TEXT NULL"), ("FunnelStage", "INTEGER NOT NULL DEFAULT 0"), ("LostReason", "TEXT NULL")],
                ["TestDrives"] = [("DriverLicenseNo", "TEXT NULL"), ("SalesPerson", "TEXT NULL"), ("OdoStart", "INTEGER NULL"), ("OdoEnd", "INTEGER NULL"), ("FeedbackScore", "INTEGER NULL")],
                ["Deals"] = [
                    ("IsPriceVatInclusive", "INTEGER NOT NULL DEFAULT 1"),
                    ("ProvinceCode", "TEXT NULL"),
                    ("TaxBasePrice", "TEXT NOT NULL DEFAULT '0'"),
                    ("FunnelStage", "INTEGER NOT NULL DEFAULT 3"),
                    ("CancelReason", "TEXT NULL"),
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
