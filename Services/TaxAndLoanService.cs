using System.Security;
using System.Text;
using MiniShowroom.Models;

namespace MiniShowroom.Services;

public sealed record ProvinceTaxRule(
    string Code,
    string Name,
    string FeeZone,
    decimal RegistrationRate,
    decimal PlateFee,
    string LegalNote);

public sealed record BankLoanPreset(
    string Code,
    string Name,
    decimal DefaultAnnualRate,
    decimal MaxLtvPercent,
    int MaxTermMonths,
    string Note);

public sealed record RollingCostBreakdown(
    decimal ListPrice,
    decimal Discount,
    decimal FinalPrice,
    decimal ExtractedVat,
    decimal TaxBasePrice,
    decimal RegistrationRate,
    decimal RegistrationFee,
    decimal PlateFee,
    decimal InspectionFee,
    decimal RoadFee,
    decimal TndsFee,
    decimal PhysicalInsuranceFee,
    decimal AccessoriesAmount,
    decimal TotalRollingPayable,
    string ProvinceCode,
    string ProvinceName,
    string FeeZone,
    bool IsElectricBev,
    string LegalNote);

public sealed record LoanScheduleRow(
    int Month,
    decimal OpeningBalance,
    decimal PrincipalPayment,
    decimal InterestPayment,
    decimal TotalPayment,
    decimal ClosingBalance);

public sealed record LoanSimulationResult(
    RollingCostBreakdown Rolling,
    decimal DownPaymentPercent,
    decimal DownPaymentAmount,
    decimal LoanAmount,
    decimal InitialCashRequired,
    string BankCode,
    string BankName,
    decimal AnnualInterestRate,
    int TermMonths,
    decimal MonthlyAnnuityPayment,
    decimal FirstMonthReducingPayment,
    decimal LastMonthReducingPayment,
    decimal TotalInterestAnnuity,
    decimal TotalInterestReducing,
    List<LoanScheduleRow> AnnuitySchedule,
    List<LoanScheduleRow> ReducingSchedule);

// Opt-in advisor input: nullable fields distinguish explicit values from legacy defaults.
public sealed class StrictCalculatorInputs
{
    public string? Mode { get; set; }
    public int? ModelId { get; set; }
    public decimal? ListPrice { get; set; }
    public decimal? Discount { get; set; }
    public decimal? AccessoriesAmount { get; set; }
    public string? ProvinceCode { get; set; }
    public string? FuelType { get; set; }
    public string? Segment { get; set; }
    public int? Seats { get; set; }
    public bool? IsCorporate { get; set; }
    public bool? IncludePhysicalInsurance { get; set; }
    public string? DownPaymentMode { get; set; }
    public decimal? DownPaymentPercent { get; set; }
    public decimal? DownPaymentAmount { get; set; }
    public string? BankCode { get; set; }
    public decimal? AnnualInterestRate { get; set; }
    public int? TermMonths { get; set; }
}
public sealed class LoanSimulationRequest
{
    public int? ModelId { get; set; }
    public decimal ListPrice { get; set; }
    public decimal TaxBasePrice { get; set; }
    public decimal Discount { get; set; }
    public decimal AccessoriesAmount { get; set; }
    public string ProvinceCode { get; set; } = "HN";
    public string? FuelType { get; set; }
    public string? Segment { get; set; }
    public int Seats { get; set; } = 5;
    public bool IsCorporate { get; set; }
    public bool IncludePhysicalInsurance { get; set; } = true;
    public decimal? CustomInsuranceAmount { get; set; }
    public string DownPaymentMode { get; set; } = "percent"; // "percent" | "vnd"
    public decimal DownPaymentPercent { get; set; } = 20m;
    public decimal DownPaymentAmount { get; set; }
    public string BankCode { get; set; } = "TCB";
    public decimal? AnnualInterestRate { get; set; }
    public int TermMonths { get; set; } = 60;
    public StrictCalculatorInputs? StrictInputs { get; set; }
}

/// <summary>
/// Động cơ tính thuế/phí lăn bánh ô tô VN 2026 (NĐ 10/2022, NĐ 51/2025 miễn 0% LPTB xe điện BEV, TT 60/2023 biển số)
/// và bảng lịch trả góp theo phương pháp Dư nợ giảm dần &amp; Trả đều hàng tháng (Annuity).
/// </summary>
public static class TaxAndLoanService
{
    public const decimal InspectionFeeDefault = 340_000m;
    public const decimal RoadFeePersonalYear = 1_560_000m;
    public const decimal RoadFeeCorporateYear = 2_160_000m;

    public static readonly IReadOnlyList<ProvinceTaxRule> Provinces =
    [
        new("HN", "Hà Nội", "Khu vực I", 0.12m, 20_000_000m, "LPTB 12% · Biển số KV I 20tr (TT 60/2023)"),
        new("HCM", "TP. Hồ Chí Minh", "Khu vực I", 0.10m, 20_000_000m, "LPTB 10% · Biển số KV I 20tr (TT 60/2023)"),
        new("HP", "Hải Phòng", "Khu vực II", 0.12m, 1_000_000m, "LPTB 12% · Biển số KV II 1tr"),
        new("QN", "Quảng Ninh", "Khu vực II", 0.12m, 1_000_000m, "LPTB 12% · Biển số KV II 1tr"),
        new("CT", "Cần Thơ", "Khu vực II", 0.12m, 1_000_000m, "LPTB 12% · Biển số KV II 1tr"),
        new("LC", "Lào Cai", "Khu vực II", 0.12m, 1_000_000m, "LPTB 12% · Biển số KV II 1tr"),
        new("CB", "Cao Bằng", "Khu vực II", 0.12m, 1_000_000m, "LPTB 12% · Biển số KV II 1tr"),
        new("LS", "Lạng Sơn", "Khu vực II", 0.12m, 1_000_000m, "LPTB 12% · Biển số KV II 1tr"),
        new("SL", "Sơn La", "Khu vực II", 0.12m, 1_000_000m, "LPTB 12% · Biển số KV II 1tr"),
        new("HT", "Hà Tĩnh", "Khu vực II", 0.11m, 1_000_000m, "LPTB 11% · Biển số KV II 1tr"),
        new("DN", "Đà Nẵng", "Khu vực II", 0.10m, 1_000_000m, "LPTB 10% · Biển số KV II 1tr"),
        new("BN", "Bắc Ninh", "Khu vực II", 0.10m, 1_000_000m, "LPTB 10% · Biển số KV II 1tr"),
        new("BD", "Bình Dương", "Khu vực II", 0.10m, 1_000_000m, "LPTB 10% · Biển số KV II 1tr"),
        new("DNA", "Đồng Nai", "Khu vực II", 0.10m, 1_000_000m, "LPTB 10% · Biển số KV II 1tr"),
        new("KH", "Khánh Hòa", "Khu vực II", 0.10m, 1_000_000m, "LPTB 10% · Biển số KV II 1tr"),
        new("ZONE2_10", "Tỉnh / TP trực thuộc tỉnh khác (KV II)", "Khu vực II", 0.10m, 1_000_000m, "LPTB 10% · Biển số KV II 1tr"),
        new("ZONE3_10", "Tuyến huyện / Thị trấn (KV III - 10%)", "Khu vực III", 0.10m, 200_000m, "LPTB 10% · Biển số KV III 200k"),
        new("ZONE3_12", "Tuyến huyện thuộc tỉnh LPTB 12% (KV III)", "Khu vực III", 0.12m, 200_000m, "LPTB 12% · Biển số KV III 200k")
    ];

    public static readonly IReadOnlyList<BankLoanPreset> Banks =
    [
        new("TCB", "Techcombank Auto", 7.9m, 85m, 96, "Cố định 7.9%/năm năm đầu, vay tối đa 85%"),
        new("VCB", "Vietcombank", 7.5m, 80m, 84, "Ưu đãi 7.5%/năm, giải ngân nhanh đại lý"),
        new("VPB", "VPBank Auto", 8.4m, 85m, 96, "Duyệt hồ sơ 4h, hỗ trợ tới 85% giá xe"),
        new("BIDV", "BIDV", 7.6m, 80m, 84, "Lãi suất ổn định 7.6%/năm"),
        new("VIB", "VIB Auto", 8.1m, 80m, 96, "Phê duyệt siêu tốc trong ngày"),
        new("CUSTOM", "Tùy chỉnh lãi suất", 8.5m, 85m, 96, "Nhập tay lãi suất thỏa thuận")
    ];

    public static ProvinceTaxRule ResolveProvince(string? provinceCodeOrAddress)
    {
        if (string.IsNullOrWhiteSpace(provinceCodeOrAddress))
            return Provinces[0]; // HN default

        var key = provinceCodeOrAddress.Trim();
        var exact = Provinces.FirstOrDefault(p => p.Code.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;

        var norm = key.ToLowerInvariant();
        if (norm.Contains("hà nội") || norm.Contains("ha noi")) return Provinces.First(p => p.Code == "HN");
        if (norm.Contains("hồ chí minh") || norm.Contains("tp.hcm") || norm.Contains("thủ đức") || norm.Contains("hcm"))
            return Provinces.First(p => p.Code == "HCM");
        if (norm.Contains("hải phòng")) return Provinces.First(p => p.Code == "HP");
        if (norm.Contains("quảng ninh") || norm.Contains("hạ long")) return Provinces.First(p => p.Code == "QN");
        if (norm.Contains("cần thơ")) return Provinces.First(p => p.Code == "CT");
        if (norm.Contains("hà tĩnh")) return Provinces.First(p => p.Code == "HT");
        if (norm.Contains("đà nẵng")) return Provinces.First(p => p.Code == "DN");
        if (norm.Contains("bắc ninh")) return Provinces.First(p => p.Code == "BN");
        if (norm.Contains("bình dương")) return Provinces.First(p => p.Code == "BD");
        if (norm.Contains("đồng nai") || norm.Contains("biên hòa")) return Provinces.First(p => p.Code == "DNA");
        if (norm.Contains("nam định") || norm.Contains("huyện")) return Provinces.First(p => p.Code == "ZONE3_10");
        return Provinces.First(p => p.Code == "ZONE2_10");
    }

    public static bool IsElectricBev(string? fuelType) =>
        !string.IsNullOrWhiteSpace(fuelType) &&
        (fuelType.Contains("Điện", StringComparison.OrdinalIgnoreCase)
         || fuelType.Contains("BEV", StringComparison.OrdinalIgnoreCase)
         || fuelType.Equals("EV", StringComparison.OrdinalIgnoreCase));

    public static bool IsPickupOrVan(string? segment) =>
        !string.IsNullOrWhiteSpace(segment) &&
        (segment.Contains("Pickup", StringComparison.OrdinalIgnoreCase)
         || segment.Contains("Bán tải", StringComparison.OrdinalIgnoreCase)
         || segment.Contains("Van", StringComparison.OrdinalIgnoreCase));

    /// <summary>Tách VAT 10% từ giá bán đã gồm VAT: Price * 0.10 / 1.10.</summary>
    public static decimal ExtractVatFromInclusive(decimal vatInclusiveAmount)
        => vatInclusiveAmount <= 0 ? 0m : Math.Round(vatInclusiveAmount * 0.10m / 1.10m, 0, MidpointRounding.AwayFromZero);

    public static RollingCostBreakdown CalculateRollingCost(
        decimal listPrice,
        decimal discount,
        decimal accessoriesAmount,
        string? provinceCodeOrAddress,
        string? fuelType,
        string? segment = null,
        int seats = 5,
        decimal taxBasePrice = 0m,
        bool isCorporate = false,
        bool includePhysicalInsurance = true,
        decimal? customInsuranceAmount = null)
    {
        var rule = ResolveProvince(provinceCodeOrAddress);
        var effectiveList = Math.Max(0m, listPrice);
        var effectiveDiscount = Math.Clamp(discount, 0m, effectiveList);
        var finalPrice = Math.Max(0m, effectiveList - effectiveDiscount);
        var extractedVat = ExtractVatFromInclusive(finalPrice);

        var lptbBase = taxBasePrice > 0 ? taxBasePrice : effectiveList;
        var isEv = IsElectricBev(fuelType);
        decimal regRate;
        string legalNote;

        if (isEv)
        {
            regRate = 0m;
            legalNote = $"Xe điện BEV miễn 0% LPTB (NĐ 51/2025/NĐ-CP) · Biển số {rule.FeeZone} ({rule.PlateFee:N0} đ)";
        }
        else if (IsPickupOrVan(segment))
        {
            regRate = Math.Round(rule.RegistrationRate * 0.60m, 4); // 7.2% hoặc 6.0%
            legalNote = $"Bán tải/Van LPTB {regRate * 100:0.#}% · {rule.LegalNote}";
        }
        else
        {
            regRate = rule.RegistrationRate;
            legalNote = rule.LegalNote;
        }

        var regFee = Math.Round(lptbBase * regRate, 0, MidpointRounding.AwayFromZero);
        var plateFee = rule.PlateFee;
        var inspFee = InspectionFeeDefault;
        var roadFee = isCorporate ? RoadFeeCorporateYear : RoadFeePersonalYear;
        var tndsFee = seats >= 6 ? 873_400m : 480_700m;
        var physicalIns = customInsuranceAmount ?? (includePhysicalInsurance ? Math.Round(effectiveList * 0.014m, 0, MidpointRounding.AwayFromZero) : 0m);
        var totalInsurance = tndsFee + physicalIns + inspFee + roadFee; // gộp chi phí đăng kiểm/đường bộ/BH để khớp trường Deal hoặc hiển thị tách riêng

        var totalRolling = finalPrice + regFee + plateFee + inspFee + roadFee + tndsFee + physicalIns + Math.Max(0m, accessoriesAmount);

        return new RollingCostBreakdown(
            effectiveList, effectiveDiscount, finalPrice, extractedVat, lptbBase,
            regRate, regFee, plateFee, inspFee, roadFee, tndsFee, physicalIns,
            Math.Max(0m, accessoriesAmount), totalRolling,
            rule.Code, rule.Name, rule.FeeZone, isEv, legalNote);
    }

    public static LoanSimulationResult SimulateLoan(LoanSimulationRequest req, VehicleModel? model = null)
    {
        var listPrice = req.ListPrice > 0 ? req.ListPrice : (model?.ListPrice ?? 0m);
        var taxBase = req.TaxBasePrice > 0 ? req.TaxBasePrice : (model?.TaxBasePrice > 0 ? model.TaxBasePrice : listPrice);
        var fuel = !string.IsNullOrWhiteSpace(req.FuelType) ? req.FuelType : model?.FuelType;
        var segment = !string.IsNullOrWhiteSpace(req.Segment) ? req.Segment : model?.Segment;
        var seats = req.Seats > 0 ? req.Seats : (model?.Seats ?? 5);

        var rolling = CalculateRollingCost(
            listPrice, req.Discount, req.AccessoriesAmount, req.ProvinceCode, fuel, segment, seats,
            taxBase, req.IsCorporate, req.IncludePhysicalInsurance, req.CustomInsuranceAmount);

        var bank = Banks.FirstOrDefault(b => b.Code.Equals(req.BankCode, StringComparison.OrdinalIgnoreCase)) ?? Banks[0];
        var annualRate = Math.Clamp(req.AnnualInterestRate ?? bank.DefaultAnnualRate, 0m, 35m);
        var term = Math.Clamp(req.TermMonths <= 0 ? 60 : req.TermMonths, 12, 96);

        decimal downAmount;
        decimal downPct;
        if (string.Equals(req.DownPaymentMode, "vnd", StringComparison.OrdinalIgnoreCase))
        {
            downAmount = Math.Clamp(req.DownPaymentAmount, 0m, rolling.FinalPrice);
            downPct = rolling.FinalPrice > 0 ? Math.Round(downAmount * 100m / rolling.FinalPrice, 2) : 0m;
        }
        else
        {
            downPct = Math.Clamp(req.DownPaymentPercent, 0m, 100m);
            downAmount = Math.Round(rolling.FinalPrice * downPct / 100m, 0, MidpointRounding.AwayFromZero);
        }

        var loanAmount = Math.Max(0m, rolling.FinalPrice - downAmount);
        var feesExcludingVehicle = rolling.TotalRollingPayable - rolling.FinalPrice;
        var initialCashRequired = downAmount + feesExcludingVehicle;

        var monthlyRate = (double)(annualRate / 100m / 12m);
        var reducing = new List<LoanScheduleRow>(term);
        var annuity = new List<LoanScheduleRow>(term);

        // 1. Dư nợ giảm dần
        var basePrincipal = term > 0 ? Math.Round(loanAmount / term, 0, MidpointRounding.AwayFromZero) : 0m;
        var balRed = loanAmount;
        decimal totalIntRed = 0m;
        for (var m = 1; m <= term; m++)
        {
            var opening = balRed;
            var interest = Math.Round(opening * (decimal)monthlyRate, 0, MidpointRounding.AwayFromZero);
            var principal = m == term ? opening : Math.Min(opening, basePrincipal);
            var closing = Math.Max(0m, opening - principal);
            reducing.Add(new LoanScheduleRow(m, opening, principal, interest, principal + interest, closing));
            totalIntRed += interest;
            balRed = closing;
        }

        // 2. Trả đều hàng tháng (Annuity)
        decimal fixedPmt = 0m;
        if (loanAmount > 0)
        {
            if (monthlyRate <= 0) fixedPmt = Math.Round(loanAmount / term, 0, MidpointRounding.AwayFromZero);
            else
            {
                var pmt = (double)loanAmount * (monthlyRate * Math.Pow(1 + monthlyRate, term)) / (Math.Pow(1 + monthlyRate, term) - 1);
                fixedPmt = Math.Round((decimal)pmt, 0, MidpointRounding.AwayFromZero);
            }
        }
        var balAnn = loanAmount;
        decimal totalIntAnn = 0m;
        for (var m = 1; m <= term; m++)
        {
            var opening = balAnn;
            var interest = Math.Round(opening * (decimal)monthlyRate, 0, MidpointRounding.AwayFromZero);
            var principal = m == term ? opening : Math.Min(opening, Math.Max(0m, fixedPmt - interest));
            var totalPay = m == term ? principal + interest : fixedPmt;
            var closing = Math.Max(0m, opening - principal);
            annuity.Add(new LoanScheduleRow(m, opening, principal, interest, totalPay, closing));
            totalIntAnn += interest;
            balAnn = closing;
        }

        return new LoanSimulationResult(
            rolling,
            downPct,
            downAmount,
            loanAmount,
            initialCashRequired,
            bank.Code,
            bank.Name,
            annualRate,
            term,
            fixedPmt,
            reducing.FirstOrDefault()?.TotalPayment ?? 0m,
            reducing.LastOrDefault()?.TotalPayment ?? 0m,
            totalIntAnn,
            totalIntRed,
            annuity,
            reducing);
    }

    /// <summary>Sinh preview XML Hóa đơn điện tử TT78 2.1.0 cho Deal giao xe.</summary>
    public static string BuildDealEinvoiceXml(Deal d, string? einvoiceNo = null)
    {
        var invNo = !string.IsNullOrWhiteSpace(einvoiceNo) ? einvoiceNo : (!string.IsNullOrWhiteSpace(d.EinvoiceNo) ? d.EinvoiceNo : $"HD-{d.Code}");
        var buyerName = SecurityElement.Escape(d.BuyerName ?? d.Lead?.Name ?? "Khách lẻ");
        var buyerAddr = SecurityElement.Escape(d.BuyerAddress ?? d.Lead?.Address ?? "Việt Nam");
        var buyerId = SecurityElement.Escape(d.BuyerIdNo ?? d.Lead?.IdentityNo ?? "");
        var modelName = SecurityElement.Escape(d.Model?.Name ?? "Xe ô tô");
        var desc = SecurityElement.Escape($"Xe ô tô {d.Model?.Name} {d.Model?.Variant ?? ""}, Số khung: {d.ChassisNo ?? "N/A"}, Số máy: {d.EngineNo ?? "N/A"}, VIN: {d.Vin ?? "N/A"}, Màu: {d.Color ?? "N/A"}");

        var vatIncludedAmount = d.FinalPrice;
        var vatAmount = d.VatAmount > 0 ? d.VatAmount : ExtractVatFromInclusive(vatIncludedAmount);
        var netAmount = vatIncludedAmount - vatAmount;
        var amountWords = SecurityElement.Escape(ReadMoneyInVietnamese(vatIncludedAmount));

        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<HDon xmlns:ds=\"http://www.w3.org/2000/09/xmldsig#\">");
        sb.AppendLine("  <DLHDon Id=\"SigningData\">");
        sb.AppendLine("    <TTChung>");
        sb.AppendLine("      <PBan>2.1.0</PBan>");
        sb.AppendLine("      <THDon>Hóa đơn giá trị gia tăng</THDon>");
        sb.AppendLine("      <KHMSHDon>1</KHMSHDon>");
        sb.AppendLine("      <KHHDon>C26TSR</KHHDon>");
        sb.AppendLine($"      <SHDon>{SecurityElement.Escape(invNo)}</SHDon>");
        sb.AppendLine($"      <NLap>{DateTime.Now:yyyy-MM-dd}</NLap>");
        sb.AppendLine("      <DVTTe>VND</DVTTe>");
        sb.AppendLine("      <TGia>1</TGia>");
        sb.AppendLine($"      <HTTToan>{SecurityElement.Escape(d.PaymentMethod == PayMethod.Cash ? "TM" : "CK")}</HTTToan>");
        sb.AppendLine("    </TTChung>");
        sb.AppendLine("    <NDHDon>");
        sb.AppendLine("      <NBan>");
        sb.AppendLine("        <Ten>HỆ THỐNG ĐẠI LÝ Ô TÔ MINISHOWROOM</Ten>");
        sb.AppendLine("        <MST>0109998888</MST>");
        sb.AppendLine("        <DChi>Tổ hợp Showroom 3S, Việt Nam</DChi>");
        sb.AppendLine("      </NBan>");
        sb.AppendLine("      <NMua>");
        sb.AppendLine($"        <Ten>{buyerName}</Ten>");
        sb.AppendLine($"        <CCCDan>{buyerId}</CCCDan>");
        sb.AppendLine($"        <DChi>{buyerAddr}</DChi>");
        sb.AppendLine("      </NMua>");
        sb.AppendLine("      <DSHHDVu>");
        sb.AppendLine("        <HHDVu>");
        sb.AppendLine("          <TChat>1</TChat>");
        sb.AppendLine("          <STT>1</STT>");
        sb.AppendLine($"          <THHDVu>{desc}</THHDVu>");
        sb.AppendLine("          <DVTinh>Chiếc</DVTinh>");
        sb.AppendLine("          <SLuong>1</SLuong>");
        sb.AppendLine($"          <DGia>{netAmount:0}</DGia>");
        sb.AppendLine($"          <ThTien>{netAmount:0}</ThTien>");
        sb.AppendLine("          <TSuat>10%</TSuat>");
        sb.AppendLine($"          <TThue>{vatAmount:0}</TThue>");
        sb.AppendLine("        </HHDVu>");
        sb.AppendLine("      </DSHHDVu>");
        sb.AppendLine("      <TToan>");
        sb.AppendLine($"        <TgTCThue>{netAmount:0}</TgTCThue>");
        sb.AppendLine($"        <TgTThue>{vatAmount:0}</TgTThue>");
        sb.AppendLine($"        <TgTTTBSo>{vatIncludedAmount:0}</TgTTTBSo>");
        sb.AppendLine($"        <TgTTTBChu>{amountWords}</TgTTTBChu>");
        sb.AppendLine("      </TToan>");
        sb.AppendLine("    </NDHDon>");
        sb.AppendLine("  </DLHDon>");
        sb.AppendLine("</HDon>");
        return sb.ToString();
    }

    public static string ReadMoneyInVietnamese(decimal amount)
    {
        var n = (long)Math.Round(Math.Abs(amount), 0, MidpointRounding.AwayFromZero);
        if (n == 0) return "Không đồng";

        string[] digits = ["không", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín"];
        string[] units = ["", "nghìn", "triệu", "tỷ", "nghìn tỷ", "triệu tỷ"];

        string ReadTriple(int triple, bool showZeroHundred)
        {
            var h = triple / 100;
            var t = (triple % 100) / 10;
            var u = triple % 10;
            var parts = new List<string>();
            if (h > 0 || showZeroHundred)
            {
                parts.Add($"{digits[h]} trăm");
                if (t == 0 && u > 0) parts.Add("lẻ");
            }
            if (t > 1)
            {
                parts.Add($"{digits[t]} mươi");
                if (u == 1) parts.Add("mốt");
                else if (u == 5) parts.Add("lăm");
                else if (u > 0) parts.Add(digits[u]);
            }
            else if (t == 1)
            {
                parts.Add("mười");
                if (u == 5) parts.Add("lăm");
                else if (u > 0) parts.Add(digits[u]);
            }
            else if (u > 0)
            {
                parts.Add(digits[u]);
            }
            return string.Join(" ", parts);
        }

        var groups = new List<int>();
        while (n > 0) { groups.Add((int)(n % 1000)); n /= 1000; }

        var res = new List<string>();
        for (var i = groups.Count - 1; i >= 0; i--)
        {
            var g = groups[i];
            if (g == 0) continue;
            var showZero = i < groups.Count - 1;
            var text = ReadTriple(g, showZero);
            if (!string.IsNullOrEmpty(units[i])) text += " " + units[i];
            res.Add(text);
        }

        var joined = string.Join(" ", res).Trim();
        return char.ToUpper(joined[0]) + joined[1..] + " đồng";
    }
}
