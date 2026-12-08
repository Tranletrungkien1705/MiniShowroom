using System.Text.Json;

namespace MiniShowroom.Models;

public class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
public interface IOrgOwned { Guid OrgId { get; set; } }

public enum LeadSource { WalkIn = 0, Hotline = 1, Facebook = 2, Website = 3, Referral = 4 }
/// <summary>Giai đoạn phễu bán hàng showroom (giữ tương thích API/test cũ).</summary>
public enum LeadStage { New = 0, Contacted = 1, TestDriven = 2, Quoted = 3, Deposited = 4, Delivered = 5, Lost = 6 }

/// <summary>Máy trạng thái phễu 7 bước chuẩn Enterprise + nhánh đóng Lost/Cancelled.</summary>
public enum ShowroomFunnelStage
{
    WalkIn = 0,
    TestDriveScheduled = 1,
    TestDriveDone = 2,
    Quoted = 3,
    DepositPaid = 4,
    BankLoanApproval = 5,
    HandoverCompleted = 6,
    Lost = 7,
    Cancelled = 8
}

public enum TestDriveStatus { Scheduled = 0, Done = 1, NoShow = 2, Cancelled = 3 }
public enum DealStatus { Quoted = 0, Deposited = 1, Delivered = 2, Cancelled = 3 }
/// <summary>Hình thức thanh toán (theo hồ sơ bán xe: tiền mặt / chuyển khoản / vay trả góp qua ngân hàng).</summary>
public enum PayMethod { Cash = 0, BankTransfer = 1, Installment = 2 }

/// <summary>Mẫu xe trưng bày. Giá niêm yết đã gồm VAT 10% theo chuẩn bán lẻ ô tô VN.</summary>
public class VehicleModel : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Variant { get; set; }
    public decimal ListPrice { get; set; }            // Giá niêm yết (đã gồm VAT 10%)
    public decimal TaxBasePrice { get; set; }         // Giá tính LPTB Bộ Tài chính (0 => dùng ListPrice)
    public decimal CostPrice { get; set; }            // Giá vốn nhập đại lý (tính biên lợi nhuận BI)
    public string? Color { get; set; }
    public int? ModelYear { get; set; }
    public string? FuelType { get; set; }             // Xăng / Dầu / Điện / Hybrid
    public int? Seats { get; set; }
    public string? Segment { get; set; }
    public int WarrantyMonths { get; set; } = 36;
    public bool IsActive { get; set; } = true;
}

/// <summary>Khách hàng tiềm năng (lead) — trung tâm phễu bán hàng.</summary>
public class Lead : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? IdentityNo { get; set; }
    public string? Address { get; set; }
    public string? ProvinceCode { get; set; }         // Mã tỉnh/thành đăng ký xe (HN/HCM/HP/...)
    public LeadSource Source { get; set; }
    public int? ModelId { get; set; }
    public LeadStage Stage { get; set; } = LeadStage.New;
    public ShowroomFunnelStage FunnelStage { get; set; } = ShowroomFunnelStage.WalkIn;
    public string? LostReason { get; set; }           // Bắt buộc khi chuyển Lost/Cancelled
    public string? SalesPerson { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LostAt { get; set; }

    public VehicleModel? Model { get; set; }
    public List<TestDrive> TestDrives { get; set; } = [];
    public List<Deal> Deals { get; set; } = [];
}

public class TestDrive : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public int LeadId { get; set; }
    public int ModelId { get; set; }
    public DateTime ScheduledAt { get; set; } = DateTime.Now.AddDays(1);
    public TestDriveStatus Status { get; set; } = TestDriveStatus.Scheduled;
    public string? DriverLicenseNo { get; set; }
    public string? SalesPerson { get; set; }
    public int? OdoStart { get; set; }
    public int? OdoEnd { get; set; }
    public int? FeedbackScore { get; set; }
    public string? Note { get; set; }

    public Lead Lead { get; set; } = null!;
    public VehicleModel Model { get; set; } = null!;
}

/// <summary>
/// Thương vụ / hồ sơ bán xe (báo giá → đặt cọc → thẩm định ngân hàng → PDI &amp; giao xe).
/// Giá xe mặc định đã gồm VAT 10% (VatAmount là VAT khấu trừ/tách ra để xuất HĐĐT TT78, không cộng đè 2 lần).
/// </summary>
public class Deal : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public int LeadId { get; set; }
    public int ModelId { get; set; }

    // ── Giá & chiết khấu ──
    public decimal Price { get; set; }                // Giá xe theo báo giá (đã gồm VAT nếu IsPriceVatInclusive = true)
    public decimal Discount { get; set; }             // Chiết khấu
    public decimal DepositAmount { get; set; }        // Tiền đặt cọc
    public bool IsPriceVatInclusive { get; set; } = true;

    // ── Phí lăn bánh (VN 2026) ──
    public string? ProvinceCode { get; set; }         // HN, HCM, HP, QN, CT, DN, ...
    public decimal TaxBasePrice { get; set; }         // Giá tính LPTB
    public decimal VatAmount { get; set; }            // Thuế GTGT (tách từ giá gồm VAT = Price*0.1/1.1 hoặc cộng thêm nếu giá net)
    public decimal RegistrationFee { get; set; }      // Lệ phí trước bạ (12% / 10% / 0% BEV)
    public decimal PlateFee { get; set; }             // Phí cấp biển số (20tr / 1tr / 200k)
    public decimal InsuranceAmount { get; set; }      // Bảo hiểm (TNDS + vật chất)
    public decimal AccessoriesAmount { get; set; }    // Phụ kiện kèm theo

    // ── Thanh toán & Trả góp ──
    public PayMethod PaymentMethod { get; set; } = PayMethod.Cash;
    public string? BankName { get; set; }
    public decimal LoanAmount { get; set; }
    public int LoanTermMonths { get; set; } = 60;
    public decimal AnnualInterestRate { get; set; } = 7.9m;
    public bool BankApproved { get; set; }

    // ── Định danh xe được giao ──
    public string? Vin { get; set; }
    public string? EngineNo { get; set; }
    public string? ChassisNo { get; set; }
    public string? Color { get; set; }
    public string? LicensePlate { get; set; }

    // ── Người mua (chốt trên hợp đồng) ──
    public string? BuyerName { get; set; }
    public string? BuyerIdNo { get; set; }
    public string? BuyerPhone { get; set; }
    public string? BuyerAddress { get; set; }
    public string? SalesPerson { get; set; }

    public DealStatus Status { get; set; } = DealStatus.Quoted;
    public ShowroomFunnelStage FunnelStage { get; set; } = ShowroomFunnelStage.Quoted;
    public string? CancelReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? DepositAt { get; set; }
    public DateTime? ExpectedDelivery { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? EinvoiceNo { get; set; }
    public string? InsurancePolicyCode { get; set; }
    public string? WarrantyStampCode { get; set; }
    public string? LoyaltyInfo { get; set; }

    public Lead Lead { get; set; } = null!;
    public VehicleModel Model { get; set; } = null!;
    public HandoverChecklist? HandoverChecklist { get; set; }

    public decimal FinalPrice => Math.Max(0m, Price - Discount);
    /// <summary>Tổng giá lăn bánh khách phải trả. Không cộng trùng VAT khi giá đã gồm VAT.</summary>
    public decimal TotalPayable => (IsPriceVatInclusive ? FinalPrice : FinalPrice + VatAmount)
        + RegistrationFee + PlateFee + InsuranceAmount + AccessoriesAmount;
    /// <summary>Còn phải thu = tổng lăn bánh − cọc − (vay nếu trả góp).</summary>
    public decimal Remaining => TotalPayable - DepositAmount - (PaymentMethod == PayMethod.Installment ? LoanAmount : 0);
}

public sealed class PdiCheckItem
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string Group { get; set; } = "";
    public bool Checked { get; set; }
    public string? Note { get; set; }
}

/// <summary>Biên bản kiểm tra trước giao xe (PDI 12 hạng mục) &amp; điều kiện bàn giao xe.</summary>
public class HandoverChecklist : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public int DealId { get; set; }
    public Deal Deal { get; set; } = null!;

    public bool VinVerified { get; set; }
    public bool EngineNoVerified { get; set; }
    public bool ChassisNoVerified { get; set; }

    public string PdiItemsJson { get; set; } = "[]";
    public int PdiPassedCount { get; set; }
    public int PdiTotalCount { get; set; } = 12;
    public string? PdiInspector { get; set; }
    public DateTime? PdiCompletedAt { get; set; }

    public bool DepositCleared { get; set; }
    public bool BankDisbursementCleared { get; set; }
    public string? EinvoiceNo { get; set; }
    public bool EinvoiceIssued { get; set; }
    public string? EinvoiceXmlPreview { get; set; }

    public bool AccessoriesVerified { get; set; }
    public string? AccessoriesNote { get; set; }
    public string? CustomerSignOffName { get; set; }
    public DateTime? CustomerSignedAt { get; set; }
    public string? HandoverNotes { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public static List<PdiCheckItem> CreateDefaultPdiItems() =>
    [
        new() { Code = "PDI-01", Group = "Ngoại thất", Title = "Kiểm tra sơn thân vỏ, kính, gầm & khe hở lắp ráp" },
        new() { Code = "PDI-02", Group = "Nội thất", Title = "Kiểm tra ghế da, táp-lô, trần xe & dây an toàn" },
        new() { Code = "PDI-03", Group = "Động cơ / Pin", Title = "Kiểm tra khoang động cơ / pin cao áp (BEV) không rò rỉ" },
        new() { Code = "PDI-04", Group = "An toàn", Title = "Kiểm tra hệ thống phanh ABS/ESC, áp suất 4 lốp & lốp dự phòng" },
        new() { Code = "PDI-05", Group = "Điện thân xe", Title = "Kiểm tra đèn chiếu sáng, xi-nhan, gạt mưa & còi" },
        new() { Code = "PDI-06", Group = "Tiện nghi", Title = "Kiểm tra điều hòa, màn hình giải trí, Apple CarPlay & camera 360" },
        new() { Code = "PDI-07", Group = "Dung dịch", Title = "Kiểm tra mức dầu động cơ, nước làm mát, dầu phanh & nước kính" },
        new() { Code = "PDI-08", Group = "An ninh", Title = "Kiểm tra 2 chìa khóa thông minh, cảm biến & khóa cửa" },
        new() { Code = "PDI-09", Group = "Phụ tùng", Title = "Kiểm tra bộ kích lốp, tam giác cảnh báo & sổ bảo hành" },
        new() { Code = "PDI-10", Group = "Thẩm mỹ", Title = "Vệ sinh hoàn thiện khoang máy & nội ngoại thất showroom" },
        new() { Code = "PDI-11", Group = "Đồng hồ", Title = "Xác nhận ODO xuất xưởng (< 50 km) & mức nhiên liệu/pin" },
        new() { Code = "PDI-12", Group = "Vận hành", Title = "Chạy thử nghiệm thu tiếng ồn, độ rung & cân bằng thước lái" }
    ];

    public List<PdiCheckItem> ParsePdiItems()
    {
        try
        {
            var items = JsonSerializer.Deserialize<List<PdiCheckItem>>(string.IsNullOrWhiteSpace(PdiItemsJson) ? "[]" : PdiItemsJson);
            if (items is { Count: > 0 }) return items;
        }
        catch { /* fallback default */ }
        return CreateDefaultPdiItems();
    }

    public List<string> GetBlockingReasons(Deal deal)
    {
        var reasons = new List<string>();
        if (string.IsNullOrWhiteSpace(deal.Vin)) reasons.Add("Chưa gán số VIN cho thương vụ.");
        if (!VinVerified || !EngineNoVerified || !ChassisNoVerified) reasons.Add("Chưa xác minh đủ VIN / Số máy / Số khung.");
        var items = ParsePdiItems();
        if (items.Count < 12 || items.Any(i => !i.Checked)) reasons.Add($"Chưa hoàn thành đủ 12 hạng mục PDI ({items.Count(i => i.Checked)}/{items.Count}).");
        if (!DepositCleared || deal.DepositAmount <= 0) reasons.Add("Chưa xác nhận thu tiền cọc / đối ứng.");
        if (deal.PaymentMethod == PayMethod.Installment && !BankDisbursementCleared) reasons.Add("Chưa xác nhận thư bảo lãnh / giải ngân ngân hàng.");
        if (!EinvoiceIssued || string.IsNullOrWhiteSpace(EinvoiceNo)) reasons.Add("Chưa phát hành Hóa đơn điện tử TT78.");
        if (!AccessoriesVerified) reasons.Add("Chưa kiểm đếm & xác nhận phụ kiện bàn giao.");
        if (string.IsNullOrWhiteSpace(CustomerSignOffName)) reasons.Add("Chưa có tên khách hàng ký biên bản giao nhận.");
        return reasons;
    }
}
