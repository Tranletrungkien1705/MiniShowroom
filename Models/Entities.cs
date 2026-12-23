using System.Text.Json;

namespace MiniShowroom.Models;

public class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string? TaxCode { get; set; }
    public string? LegalName { get; set; }
    public string? Address { get; set; }
    public string? Network { get; set; }
    public string? LogoUrl { get; set; }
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
    public string? ImageUrl { get; set; }             // /api/v1/media/{id} — ảnh trưng bày lưu bền trong DB
}

/// <summary>Ảnh lưu bền trong DB (Base64) — dùng chung cho xe/avatar/logo; phục vụ qua GET /api/v1/media/{id}.</summary>
public class MediaAsset
{
    public string Id { get; set; } = "";
    public string OwnerType { get; set; } = "";
    public string OwnerId { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string Base64Data { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Danh sách ảnh, video, PDF gắn với một hồ sơ (payment:12, handover:5...). Tệp nằm ở kho ảnh, ở đây chỉ giữ đường dẫn.</summary>
public class MediaBundle : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ScopeKey { get; set; } = "";
    public string Json { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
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
    public string? DemoVehicleCode { get; set; }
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
    public string? BranchCode { get; set; }
    public string? QuotationNo { get; set; }
    public decimal ForfeitFee { get; set; }
    public decimal RefundAmount { get; set; }
    public int? TradeInAppraisalId { get; set; }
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
        catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("[VinaCore] Suppressed error: {0}", ex.Message); }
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

// ───────────────────────── Wave 2-3 Master Data Entities ─────────────────────────

public class ShowroomBranch : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string BranchCode { get; set; } = "";
    public string BranchName { get; set; } = "";
    public string Region { get; set; } = "Miền Bắc";
    public string ProvinceCode { get; set; } = "HN";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? ManagerName { get; set; }
    public int BayCount { get; set; } = 12;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class VehicleUnit : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Vin { get; set; } = "";
    public string? ChassisNo { get; set; }
    public string? EngineNo { get; set; }
    public int ModelId { get; set; }
    public string ModelCode { get; set; } = "";
    public string ModelName { get; set; } = "";
    public string BranchCode { get; set; } = "SR-HN-01";
    public string WarehouseZone { get; set; } = "Bãi xe 3S Khu A";
    public string ExteriorColor { get; set; } = "Trắng";
    public string InteriorColor { get; set; } = "Đen";
    public int ProductionYear { get; set; } = 2026;
    /// <summary>InTransit | InStock | Reserved | Allocated | InPDI | ReadyForDelivery | Delivered | Damaged</summary>
    public string Status { get; set; } = "InStock";
    public string PdiStatus { get; set; } = "Passed";
    public DateTime ArrivalDate { get; set; } = DateTime.Today.AddDays(-20);
    public decimal CostPrice { get; set; }
    public decimal DealerInvoicePrice { get; set; }
    public int? ReservedDealId { get; set; }
    public string? ReservedDealCode { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class SalesConsultant : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string StaffCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string BranchCode { get; set; } = "SR-HN-01";
    public string TeamName { get; set; } = "Nhóm SUV & Xe điện";
    public int MonthlyTargetUnits { get; set; } = 5;
    public decimal MaxDiscountLimitPct { get; set; } = 5m;
    public string CommissionTier { get; set; } = "Senior";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class DemoVehicle : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string VehicleCode { get; set; } = "";
    public string PlateNo { get; set; } = "";
    public string? Vin { get; set; }
    public int ModelId { get; set; }
    public string ModelName { get; set; } = "";
    public string BranchCode { get; set; } = "SR-HN-01";
    public int CurrentOdo { get; set; } = 1200;
    public DateTime InsuranceExpiry { get; set; } = DateTime.Today.AddMonths(8);
    /// <summary>Available | Booked | InDrive | Maintenance</summary>
    public string Status { get; set; } = "Available";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class CustomerMaster : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string CustomerCode { get; set; } = "";
    public string CustomerType { get; set; } = "Cá nhân"; // Cá nhân | Doanh nghiệp
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? IdentityNo { get; set; }
    public string? TaxCode { get; set; }
    public string ProvinceCode { get; set; } = "HN";
    public string? Address { get; set; }
    public string LoyaltyTier { get; set; } = "Bạc";
    public int PointsBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class RegistrationFeeRule : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ProvinceCode { get; set; } = "";
    public string ProvinceName { get; set; } = "";
    public string FeeZone { get; set; } = "Khu vực I";
    public decimal PassengerLptbPct { get; set; } = 12m;
    public decimal PickupLptbPct { get; set; } = 7.2m;
    public decimal EvLptbPct { get; set; } = 0m;
    public decimal PlateFeeVnd { get; set; } = 20_000_000m;
    public DateTime EffectiveFrom { get; set; } = new(2025, 3, 1);
    public string? LegalNote { get; set; }
    public bool IsActive { get; set; } = true;
}

public class AccessoryPackage : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PackageCode { get; set; } = "";
    public string PackageName { get; set; } = "";
    public string Category { get; set; } = "Combo 3M";
    public decimal CostPrice { get; set; }
    public decimal RetailPrice { get; set; }
    public bool Taxable { get; set; } = true;
    public string? ApplicableModels { get; set; } = "ALL";
    public bool IsActive { get; set; } = true;
}

public class PromotionCampaign : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PromoCode { get; set; } = "";
    public string PromoName { get; set; } = "";
    public string DiscountType { get; set; } = "Amount"; // Amount | Percent | AccessoryGift
    public decimal DiscountValue { get; set; }
    public string ApplicableModelCodes { get; set; } = "ALL";
    public decimal TotalBudget { get; set; } = 500_000_000m;
    public decimal RedeemedAmount { get; set; }
    public DateTime ValidFrom { get; set; } = DateTime.Today.AddDays(-15);
    public DateTime ValidTo { get; set; } = DateTime.Today.AddDays(45);
    public bool IsActive { get; set; } = true;
}

public class BankPartner : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string BankCode { get; set; } = "";
    public string BankName { get; set; } = "";
    public decimal PreferentialRatePct { get; set; } = 7.9m;
    public decimal MaxLtvPct { get; set; } = 85m;
    public int MaxTermMonths { get; set; } = 96;
    public int SlaApprovalHours { get; set; } = 24;
    public string? RmContactName { get; set; }
    public string? RmPhone { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ReasonCode : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Category { get; set; } = "LeadLost"; // LeadLost | DealCancel | Delay
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class TradeInAppraisal : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string AppraisalNo { get; set; } = "";
    public int? LeadId { get; set; }
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string BrandModel { get; set; } = "";
    public int ManufactureYear { get; set; } = 2021;
    public string PlateNo { get; set; } = "";
    public string? Vin { get; set; }
    public int OdoKm { get; set; }
    public string ConditionGrade { get; set; } = "A"; // A | B | C
    public decimal OfferedPrice { get; set; }
    public decimal ApprovedPrice { get; set; }
    /// <summary>Requested | Inspected | Offered | Accepted | AppliedToDeal | Rejected</summary>
    public string Status { get; set; } = "Offered";
    public string? AppraiserName { get; set; }
    public int? LinkedDealId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

// ───────────────────────── Wave 2-3 Transactions & Governance ─────────────────────────

public class ShowroomQuotation : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string QuoteNo { get; set; } = "";
    public int LeadId { get; set; }
    public int ModelId { get; set; }
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string BranchCode { get; set; } = "SR-HN-01";
    public string? SalesPerson { get; set; }
    public string ProvinceCode { get; set; } = "HN";
    public decimal VehicleListPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal AccessoriesAmount { get; set; }
    public decimal RollingEstimateTotal { get; set; }
    public decimal DiscountPct { get; set; }
    /// <summary>Auto | Manager | Director</summary>
    public string ApprovalTier { get; set; } = "Auto";
    /// <summary>Draft | PendingManager | PendingDirector | Approved | Rejected | SentToCustomer | Accepted | Converted</summary>
    public string ApprovalStatus { get; set; } = "Draft";
    public string? ApprovedBy { get; set; }
    public string? RejectReason { get; set; }
    public int? ConvertedDealId { get; set; }
    public string? Note { get; set; }
    public DateTime ValidUntil { get; set; } = DateTime.Today.AddDays(15);
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class PaymentReceipt : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ReceiptNo { get; set; } = "";
    public int DealId { get; set; }
    public string DealCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    /// <summary>Deposit | Counterpart | BankDisbursement | TradeInOffset | Refund | Forfeit</summary>
    public string ReceiptType { get; set; } = "Deposit";
    public string PaymentMethod { get; set; } = "VietQR";
    public string? BankRefNo { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Pending | Verified | Reversed</summary>
    public string VerificationStatus { get; set; } = "Verified";
    public string? VerifiedBy { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class LoanApplication : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string LoanNo { get; set; } = "";
    public int DealId { get; set; }
    public string DealCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string BankCode { get; set; } = "TCB";
    public string BankName { get; set; } = "Techcombank Auto";
    public decimal LoanAmount { get; set; }
    public decimal LtvPct { get; set; } = 75m;
    public int TermMonths { get; set; } = 60;
    public decimal InterestRatePct { get; set; } = 7.9m;
    /// <summary>CollectingDocs | Submitted | Appraised | GuaranteeIssued | MortgageRegistered | Disbursed | Rejected</summary>
    public string Status { get; set; } = "Submitted";
    public string? GuaranteeNo { get; set; }
    public decimal GuaranteeAmount { get; set; }
    public DateTime? DisbursedAt { get; set; }
    public string? RejectReason { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class DealVinHistory : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public int DealId { get; set; }
    public string DealCode { get; set; } = "";
    public string? OldVin { get; set; }
    public string NewVin { get; set; } = "";
    public string Reason { get; set; } = "";
    public string ChangedBy { get; set; } = "showroom-mgr";
    public DateTime ChangedAt { get; set; } = DateTime.Now;
}

public class IntegrationOutbox : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string EventNo { get; set; } = "";
    public int DealId { get; set; }
    public string DealCode { get; set; } = "";
    public string TargetService { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string PayloadSummary { get; set; } = "";
    /// <summary>Pending | Sent | Failed</summary>
    public string Status { get; set; } = "Pending";
    public int? HttpStatus { get; set; }
    public string? ResponseSummary { get; set; }
    public int RetryCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? SentAt { get; set; }
}

public class AuditLog : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string EntityType { get; set; } = "";
    public string EntityCode { get; set; } = "";
    public string Action { get; set; } = "";
    public string? FromState { get; set; }
    public string? ToState { get; set; }
    public string Actor { get; set; } = "system";
    public string Detail { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
