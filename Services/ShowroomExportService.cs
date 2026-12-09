using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;

namespace MiniShowroom.Services;

public sealed record ShowroomExportTableRequest(
    string Title,
    string Subtitle,
    List<string> Columns,
    List<List<object?>> Rows,
    string? FileName = null);

public interface IShowroomExportService
{
    Task<byte[]> BuildShowroomWorkbookAsync(CancellationToken ct = default);
    Task<byte[]> BuildShowroomSummaryPdfAsync(CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)?> BuildModelQuotePdfAsync(int modelId, CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)?> BuildDealProposalPdfAsync(int dealId, CancellationToken ct = default);
    Task<byte[]> BuildConversionFunnelWorkbookAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default);
    Task<byte[]> BuildConversionFunnelPdfAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default);
    Task<byte[]> BuildCalculatorQuoteWorkbookAsync(LoanSimulationRequest req, CancellationToken ct = default);
    Task<byte[]> BuildCalculatorQuotePdfAsync(LoanSimulationRequest req, CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)?> BuildMasterWorkbookAsync(string resource, string? q = null, CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)?> BuildMasterPdfAsync(string resource, string? q = null, CancellationToken ct = default);
    Task<byte[]> BuildEnterpriseBiWorkbookAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default);
    Task<byte[]> BuildEnterpriseBiPdfAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default);
    byte[] BuildTableWorkbook(ShowroomExportTableRequest req);
    byte[] BuildTablePdf(ShowroomExportTableRequest req);
}

public sealed class ShowroomExportService(
    AppDbContext db,
    IShowroomService showroomSvc,
    IEnterpriseShowroomService entSvc) : IShowroomExportService
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");
    private const string TealHex = "#0F766E";

    public async Task<byte[]> BuildShowroomWorkbookAsync(CancellationToken ct = default)
    {
        var models = await db.Models.AsNoTracking().OrderBy(m => m.Name).ToListAsync(ct);
        var leads = await db.Leads.AsNoTracking().Include(l => l.Model).OrderByDescending(l => l.CreatedAt).ToListAsync(ct);
        var testDrives = await db.TestDrives.AsNoTracking().Include(t => t.Lead).Include(t => t.Model).OrderByDescending(t => t.ScheduledAt).ToListAsync(ct);
        var deals = await db.Deals.AsNoTracking().Include(d => d.Lead).Include(d => d.Model).OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
        var units = await db.VehicleUnits.AsNoTracking().OrderBy(v => v.ModelCode).ToListAsync(ct);
        var loans = await db.LoanApplications.AsNoTracking().OrderByDescending(l => l.Id).ToListAsync(ct);
        var receipts = await db.PaymentReceipts.AsNoTracking().OrderByDescending(p => p.Id).ToListAsync(ct);

        using var wb = new XLWorkbook();

        BuildModelsSheet(wb.Worksheets.Add("BangGiaXe_Models"), models);
        BuildLeadsSheet(wb.Worksheets.Add("KhachHang_Leads"), leads);
        BuildTestDrivesSheet(wb.Worksheets.Add("LichLaiThu_TestDrives"), testDrives);
        BuildDealsSheet(wb.Worksheets.Add("HopDong_Deals"), deals);

        var wsVin = wb.Worksheets.Add("KhoXe_VIN");
        WriteHeaderRow(wsVin, ["VIN", "Mã xe", "Mẫu xe", "Chi nhánh", "Màu", "Khu bãi", "Trạng thái", "PDI", "Ngày nhập", "Giá vốn"]);
        for (int i = 0; i < units.Count; i++)
        {
            var r = i + 2;
            var u = units[i];
            wsVin.Cell(r, 1).Value = u.Vin;
            wsVin.Cell(r, 2).Value = u.ModelCode;
            wsVin.Cell(r, 3).Value = u.ModelName;
            wsVin.Cell(r, 4).Value = u.BranchCode;
            wsVin.Cell(r, 5).Value = u.ExteriorColor;
            wsVin.Cell(r, 6).Value = u.WarehouseZone;
            wsVin.Cell(r, 7).Value = u.Status;
            wsVin.Cell(r, 8).Value = u.PdiStatus;
            wsVin.Cell(r, 9).Value = u.ArrivalDate;
            wsVin.Cell(r, 9).Style.DateFormat.Format = "dd/MM/yyyy";
            SetMoneyCell(wsVin.Cell(r, 10), u.CostPrice);
        }
        SetColumnWidths(wsVin, 20, 12, 22, 12, 14, 18, 16, 12, 14, 18);

        var wsPay = wb.Worksheets.Add("PhieuThu_TT");
        WriteHeaderRow(wsPay, ["Số phiếu", "Deal", "Khách hàng", "Loại thu", "Phương thức", "Số tiền", "Đối soát", "Ngày lập"]);
        for (int i = 0; i < receipts.Count; i++)
        {
            var r = i + 2;
            var p = receipts[i];
            wsPay.Cell(r, 1).Value = p.ReceiptNo;
            wsPay.Cell(r, 2).Value = p.DealCode;
            wsPay.Cell(r, 3).Value = p.CustomerName;
            wsPay.Cell(r, 4).Value = p.ReceiptType;
            wsPay.Cell(r, 5).Value = p.PaymentMethod;
            SetMoneyCell(wsPay.Cell(r, 6), p.Amount);
            wsPay.Cell(r, 7).Value = p.VerificationStatus;
            wsPay.Cell(r, 8).Value = p.CreatedAt;
            wsPay.Cell(r, 8).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
        }
        SetColumnWidths(wsPay, 18, 14, 24, 18, 18, 18, 14, 18);

        var wsLoan = wb.Worksheets.Add("HoSoVay_NganHang");
        WriteHeaderRow(wsLoan, ["Mã HS", "Deal", "Khách hàng", "Ngân hàng", "Số tiền vay", "LTV %", "Kỳ hạn", "Trạng thái", "Số Bảo lãnh"]);
        for (int i = 0; i < loans.Count; i++)
        {
            var r = i + 2;
            var l = loans[i];
            wsLoan.Cell(r, 1).Value = l.LoanNo;
            wsLoan.Cell(r, 2).Value = l.DealCode;
            wsLoan.Cell(r, 3).Value = l.CustomerName;
            wsLoan.Cell(r, 4).Value = l.BankName;
            SetMoneyCell(wsLoan.Cell(r, 5), l.LoanAmount);
            wsLoan.Cell(r, 6).Value = l.LtvPct;
            wsLoan.Cell(r, 7).Value = l.TermMonths;
            wsLoan.Cell(r, 8).Value = l.Status;
            wsLoan.Cell(r, 9).Value = l.GuaranteeNo ?? "";
        }
        SetColumnWidths(wsLoan, 16, 14, 24, 20, 18, 10, 10, 18, 20);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<(byte[] Bytes, string FileName)?> BuildModelQuotePdfAsync(int modelId, CancellationToken ct = default)
    {
        var model = await db.Models.AsNoTracking().FirstOrDefaultAsync(m => m.Id == modelId, ct);
        if (model is null) return null;

        var listPrice = model.ListPrice;
        var hn = TaxAndLoanService.CalculateRollingCost(listPrice, 0, 0, "HN", model.FuelType, model.Segment, model.Seats ?? 5, model.TaxBasePrice, includePhysicalInsurance: false);
        var hcm = TaxAndLoanService.CalculateRollingCost(listPrice, 0, 0, "HCM", model.FuelType, model.Segment, model.Seats ?? 5, model.TaxBasePrice, includePhysicalInsurance: false);
        var prov = TaxAndLoanService.CalculateRollingCost(listPrice, 0, 0, "ZONE2_10", model.FuelType, model.Segment, model.Seats ?? 5, model.TaxBasePrice, includePhysicalInsurance: false);
        var quoteCode = $"BG-{model.Code}-{DateTime.Now:yyyyMMdd}";

        using var pdf = new PdfLayoutWriter(
            "MINISHOWROOM ENTERPRISE · QUẢN TRỊ SHOWROOM 3S",
            "BẢNG BÁO GIÁ LĂN BÁNH XE Ô TÔ VN 2026",
            $"{model.Name} ({model.Variant ?? "Tiêu chuẩn"}) · Bảo hành {model.WarrantyMonths} tháng",
            [$"Số báo giá: {quoteCode}", $"Ngày lập: {DateTime.Now:dd/MM/yyyy}", $"Nhiên liệu: {model.FuelType ?? "—"}"],
            "MiniShowroom Enterprise — Dự toán lăn bánh chuẩn NĐ 10/2022 & NĐ 51/2025/NĐ-CP");

        pdf.AddSectionHeading("1. THÔNG TIN MẪU XE & THÔNG SỐ KỸ THUẬT");
        pdf.AddTwoColumnInfoBoxes(
            "THÔNG SỐ MẪU XE",
            [
                $"Mẫu xe: {model.Name}",
                $"Mã / Phiên bản: {model.Code} · {model.Variant ?? "Tiêu chuẩn"}",
                $"Đời xe / Số chỗ: {model.ModelYear?.ToString() ?? "2026"} · {(model.Seats ?? 5)} chỗ"
            ],
            "ĐƠN GIÁ & CHÍNH SÁCH",
            [
                $"Giá niêm yết (gồm VAT 10%): {FormatVnd(listPrice)}",
                $"Nhiên liệu / Phân khúc: {model.FuelType ?? "—"} · {model.Segment ?? "—"}",
                $"Màu sắc / Bảo hành: {model.Color ?? "Đa dạng"} · {model.WarrantyMonths} tháng"
            ]);

        pdf.AddSectionHeading("2. DỰ TOÁN CHI PHÍ LĂN BÁNH VN 2026 THEO KHU VỰC (ĐVT: VNĐ)");
        var regLabel = hn.IsElectricBev
            ? "Lệ phí trước bạ (0% xe điện BEV theo NĐ 51/2025)"
            : "Lệ phí trước bạ (HN 12% · TP.HCM & Tỉnh 10%)";
        pdf.AddTable(
            ["Khoản mục chi phí", "Hà Nội", "TP.HCM", "Tỉnh KV II"],
            [2.4f, 1.3f, 1.3f, 1.3f],
            [
                ["Giá xe niêm yết (đã gồm VAT 10%)", FormatVnd(listPrice), FormatVnd(listPrice), FormatVnd(listPrice)],
                ["  • Thuế GTGT tách trong giá (10%/1.10)", FormatVnd(hn.ExtractedVat), FormatVnd(hcm.ExtractedVat), FormatVnd(prov.ExtractedVat)],
                [regLabel, FormatVnd(hn.RegistrationFee), FormatVnd(hcm.RegistrationFee), FormatVnd(prov.RegistrationFee)],
                ["Phí cấp biển số đăng ký mới (TT 60/2023)", FormatVnd(hn.PlateFee), FormatVnd(hcm.PlateFee), FormatVnd(prov.PlateFee)],
                ["Phí đăng kiểm lưu hành", FormatVnd(hn.InspectionFee), FormatVnd(hcm.InspectionFee), FormatVnd(prov.InspectionFee)],
                ["Phí bảo trì đường bộ (12 tháng)", FormatVnd(hn.RoadFee), FormatVnd(hcm.RoadFee), FormatVnd(prov.RoadFee)],
                ["Bảo hiểm TNDS bắt buộc (1 năm)", FormatVnd(hn.TndsFee), FormatVnd(hcm.TndsFee), FormatVnd(prov.TndsFee)],
                ["TỔNG CHI PHÍ LĂN BÁNH DỰ KIẾN", FormatVnd(hn.TotalRollingPayable), FormatVnd(hcm.TotalRollingPayable), FormatVnd(prov.TotalRollingPayable)]
            ],
            rightAlign: [false, true, true, true]);

        pdf.AddInfoBox([
            "Ghi chú & Điều kiện áp dụng:",
            "• Giá xe niêm yết đã bao gồm thuế GTGT 10%, không tính chồng VAT hai lần.",
            "• Xe điện chạy pin (BEV) được miễn 0% LPTB theo NĐ 10/2022 & NĐ 51/2025/NĐ-CP.",
            "• Báo giá có hiệu lực 15 ngày kể từ ngày phát hành."
        ]);

        pdf.AddSignatureRow([
            ("XÁC NHẬN CỦA KHÁCH HÀNG", "(Ký và ghi rõ họ tên)", "...................................."),
            ("TƯ VẤN BÁN HÀNG SHOWROOM", "(Ký, ghi rõ họ tên & đóng dấu)", "....................................")
        ]);

        return (pdf.Build(), $"bao-gia-lan-banh-{SanitizeFilePart(model.Code)}.pdf");
    }

    public async Task<(byte[] Bytes, string FileName)?> BuildDealProposalPdfAsync(int dealId, CancellationToken ct = default)
    {
        var deal = await db.Deals.AsNoTracking()
            .Include(d => d.Model)
            .Include(d => d.Lead)
            .FirstOrDefaultAsync(d => d.Id == dealId, ct);

        if (deal is null) return null;

        var customerName = !string.IsNullOrWhiteSpace(deal.BuyerName) ? deal.BuyerName : deal.Lead?.Name ?? "—";
        var customerPhone = !string.IsNullOrWhiteSpace(deal.BuyerPhone) ? deal.BuyerPhone : deal.Lead?.Phone ?? "—";
        var customerIdNo = !string.IsNullOrWhiteSpace(deal.BuyerIdNo) ? deal.BuyerIdNo : deal.Lead?.IdentityNo ?? "—";
        var customerAddress = !string.IsNullOrWhiteSpace(deal.BuyerAddress) ? deal.BuyerAddress : deal.Lead?.Address ?? "—";
        var statusText = Ui.Deal(deal.Status).text;
        var payMethodText = FormatPayMethod(deal.PaymentMethod);

        using var pdf = new PdfLayoutWriter(
            "MINISHOWROOM ENTERPRISE · HỒ SƠ THƯƠNG VỤ BÁN XE",
            "PHIẾU ĐỀ NGHỊ CHỐT DEAL & ĐẶT CỌC",
            $"Mã hồ sơ: {deal.Code} · Khách hàng: {customerName} ({customerPhone})",
            [$"Trạng thái: {statusText}", $"Ngày lập: {deal.CreatedAt:dd/MM/yyyy}", $"Tỉnh ĐK: {deal.ProvinceCode ?? "HN"}"],
            "MiniShowroom Enterprise — Phiếu xác nhận chốt thương vụ & thu cọc");

        pdf.AddSectionHeading("1. THÔNG TIN KHÁCH HÀNG & XE ĐẶT MUA");
        pdf.AddTwoColumnInfoBoxes(
            "BÊN MUA XE",
            [
                $"Họ tên: {customerName}",
                $"Số ĐT / CCCD: {customerPhone} · {customerIdNo}",
                $"Địa chỉ: {customerAddress}"
            ],
            "THÔNG TIN XE & BÀN GIAO",
            [
                $"Mẫu xe: {deal.Model?.Name ?? "—"} ({deal.Model?.Code ?? "—"})",
                $"Màu / VIN: {deal.Color ?? deal.Model?.Color ?? "—"} · {deal.Vin ?? "Chờ phân bổ VIN"}",
                $"TVBH / Hẹn giao: {deal.SalesPerson ?? deal.Lead?.SalesPerson ?? "—"} · {(deal.ExpectedDelivery?.ToString("dd/MM/yyyy") ?? "Thỏa thuận")}"
            ]);

        pdf.AddSectionHeading("2. CHI TIẾT GIÁ TRỊ HỢP ĐỒNG & THANH TOÁN (ĐVT: VNĐ)");
        pdf.AddKeyValueTable([
            (deal.IsPriceVatInclusive ? "Giá xe theo báo giá (đã gồm VAT 10%)" : "Giá xe chưa VAT", FormatVnd(deal.Price), false),
            ("Chiết khấu / Khuyến mãi", deal.Discount > 0 ? $"- {FormatVnd(deal.Discount)}" : FormatVnd(0), false),
            ("Giá xe sau chiết khấu", FormatVnd(deal.FinalPrice), true),
            (deal.IsPriceVatInclusive ? "  • Thuế GTGT đã gồm trong giá (10%/1.10)" : "Thuế GTGT (VAT +10%)", FormatVnd(deal.VatAmount), false),
            ("Lệ phí trước bạ & Biển số", FormatVnd(deal.RegistrationFee + deal.PlateFee), false),
            ("Bảo hiểm & Phụ kiện", FormatVnd(deal.InsuranceAmount + deal.AccessoriesAmount), false),
            ("TỔNG GIÁ TRỊ THANH TOÁN (LĂN BÁNH)", FormatVnd(deal.TotalPayable), true),
            ($"Hình thức: {payMethodText}" + (deal.PaymentMethod == PayMethod.Installment && !string.IsNullOrWhiteSpace(deal.BankName) ? $" ({deal.BankName})" : ""),
                deal.PaymentMethod == PayMethod.Installment ? $"Vay: {FormatVnd(deal.LoanAmount)}" : "Thanh toán trực tiếp", false),
            ("Số tiền đặt cọc giữ xe", FormatVnd(deal.DepositAmount), false),
            ("CÒN LẠI PHẢI THANH TOÁN", FormatVnd(deal.Remaining), true)
        ]);

        pdf.AddInfoBox([
            "Điều khoản xác nhận đặt cọc:",
            "• Bên Mua xác nhận đặt mua xe đúng thông số, màu sắc, giá bán và các khoản phí liệt kê tại mục 1 & 2.",
            "• Tiền đặt cọc được khấu trừ trực tiếp vào tổng giá trị thanh toán khi ký Hợp đồng và bàn giao xe."
        ]);

        pdf.AddSignatureRow([
            ("KHÁCH HÀNG ĐẶT CỌC", "(Ký và ghi rõ họ tên)", customerName),
            ("TƯ VẤN BÁN HÀNG", "(Ký và ghi rõ họ tên)", deal.SalesPerson ?? deal.Lead?.SalesPerson ?? "...................."),
            ("QUẢN LÝ SHOWROOM", "(Ký duyệt & đóng dấu)", "....................")
        ]);

        return (pdf.Build(), $"phieu-chot-deal-{SanitizeFilePart(deal.Code)}.pdf");
    }

    public async Task<byte[]> BuildShowroomSummaryPdfAsync(CancellationToken ct = default)
    {
        var models = await db.Models.AsNoTracking().OrderBy(m => m.Name).ToListAsync(ct);
        var leadsCount = await db.Leads.AsNoTracking().CountAsync(ct);
        var testDrivesCount = await db.TestDrives.AsNoTracking().CountAsync(ct);
        var deals = await db.Deals.AsNoTracking().Include(d => d.Model).Include(d => d.Lead).OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
        var stockCount = await db.VehicleUnits.AsNoTracking().CountAsync(u => u.Status == "InStock", ct);
        var totalDealValue = deals.Where(d => d.Status != DealStatus.Cancelled).Sum(d => d.TotalPayable);

        using var pdf = new PdfLayoutWriter(
            "MINISHOWROOM ENTERPRISE · BÁO CÁO ĐIỀU HÀNH",
            "BÁO CÁO TỔNG HỢP HOẠT ĐỘNG SHOWROOM Ô TÔ",
            $"Mẫu xe: {models.Count} · Khách hàng: {leadsCount} · Lịch lái thử: {testDrivesCount} · Xe sẵn kho VIN: {stockCount}",
            [$"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}", $"Tổng Deal: {deals.Count}"],
            "MiniShowroom Enterprise — Tổng hợp dữ liệu kinh doanh & tồn kho");

        pdf.AddKpiRow([
            ("MẪU XE ĐANG BÁN", models.Count.ToString()),
            ("KHÁCH HÀNG (LEAD)", leadsCount.ToString()),
            ("XE SẴN KHO (VIN)", stockCount.ToString()),
            ("GIÁ TRỊ DEAL HIỆU LỰC", FormatVnd(totalDealValue))
        ]);

        pdf.AddSectionHeading($"1. DANH MỤC MẪU XE KINH DOANH ({models.Count} mẫu)");
        pdf.AddTable(
            ["Mã xe", "Tên mẫu xe & Phiên bản", "Nhiên liệu", "Giá niêm yết (VNĐ)"],
            [1.0f, 2.4f, 1.1f, 1.5f],
            models.Select(m => (IReadOnlyList<string>)[m.Code, $"{m.Name} {m.Variant}".Trim(), m.FuelType ?? "—", FormatVnd(m.ListPrice)]).ToList(),
            rightAlign: [false, false, false, true]);

        pdf.AddSectionHeading($"2. DANH SÁCH THƯƠNG VỤ SHOWROOM ({deals.Count} hồ sơ)");
        pdf.AddTable(
            ["Mã Deal", "Khách hàng", "Mẫu xe", "Trạng thái", "Tổng lăn bánh"],
            [1.1f, 1.6f, 1.4f, 1.1f, 1.3f],
            deals.Select(d => (IReadOnlyList<string>)[
                d.Code,
                !string.IsNullOrWhiteSpace(d.BuyerName) ? d.BuyerName : d.Lead?.Name ?? "—",
                d.Model?.Name ?? "—",
                Ui.Deal(d.Status).text,
                FormatVnd(d.TotalPayable)
            ]).ToList(),
            rightAlign: [false, false, false, false, true]);

        return pdf.Build();
    }

    // ───────────────────────── Conversion Funnel & Enterprise BI ─────────────────────────
    public async Task<byte[]> BuildConversionFunnelWorkbookAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default)
    {
        var report = await showroomSvc.GetConversionFunnelReportAsync(from, to, salesPerson);
        using var wb = new XLWorkbook();

        var ws1 = wb.Worksheets.Add("TongQuan_Funnel");
        WriteHeaderRow(ws1, ["Giai đoạn phễu", "Đang ở bước này", "Lũy kế đạt bước", "Tỷ lệ bước trước (%)", "Tỷ lệ từ đầu phễu (%)"]);
        for (var i = 0; i < report.Stages.Count; i++)
        {
            var r = i + 2;
            var s = report.Stages[i];
            ws1.Cell(r, 1).Value = s.StageName;
            ws1.Cell(r, 2).Value = s.ExactCount;
            ws1.Cell(r, 3).Value = s.ReachedCount;
            ws1.Cell(r, 4).Value = s.ConversionFromPrevPct;
            ws1.Cell(r, 5).Value = s.ConversionFromTopPct;
        }
        var kpiRow = report.Stages.Count + 4;
        ws1.Cell(kpiRow, 1).Value = "Tổng Lead"; ws1.Cell(kpiRow, 2).Value = report.TotalLeads;
        ws1.Cell(kpiRow + 1, 1).Value = "Tỷ lệ chốt WinRate (%)"; ws1.Cell(kpiRow + 1, 2).Value = report.WinRatePct;
        ws1.Cell(kpiRow + 2, 1).Value = "Chu kỳ TB (ngày)"; ws1.Cell(kpiRow + 2, 2).Value = report.AvgCycleDays;
        ws1.Cell(kpiRow + 3, 1).Value = "Doanh thu sau CK (VNĐ)"; SetMoneyCell(ws1.Cell(kpiRow + 3, 2), report.TotalGrossRevenue);
        ws1.Cell(kpiRow + 4, 1).Value = "Rò rỉ chiết khấu (%)"; ws1.Cell(kpiRow + 4, 2).Value = report.DiscountLeakagePct;
        ws1.Cell(kpiRow + 5, 1).Value = "Biên lợi nhuận gộp ước tính (VNĐ)"; SetMoneyCell(ws1.Cell(kpiRow + 5, 2), report.EstimatedGrossMargin);
        SetColumnWidths(ws1, 32, 18, 18, 22, 24);

        var ws2 = wb.Worksheets.Add("NguonLead_ROI");
        WriteHeaderRow(ws2, ["Nguồn Lead", "Số Lead", "Lái thử", "Thương vụ", "Đã giao xe", "Tỷ lệ chốt (%)", "Doanh thu (VNĐ)", "Chiết khấu (VNĐ)", "Giá trị TB Deal"]);
        for (var i = 0; i < report.SourceRoi.Count; i++)
        {
            var r = i + 2;
            var src = report.SourceRoi[i];
            ws2.Cell(r, 1).Value = src.SourceName;
            ws2.Cell(r, 2).Value = src.LeadsCount;
            ws2.Cell(r, 3).Value = src.TestDrivesCount;
            ws2.Cell(r, 4).Value = src.DealsCount;
            ws2.Cell(r, 5).Value = src.DeliveredCount;
            ws2.Cell(r, 6).Value = src.ConversionRatePct;
            SetMoneyCell(ws2.Cell(r, 7), src.TotalRevenue);
            SetMoneyCell(ws2.Cell(r, 8), src.TotalDiscount);
            SetMoneyCell(ws2.Cell(r, 9), src.AvgDealValue);
        }
        SetColumnWidths(ws2, 20, 12, 12, 14, 14, 16, 20, 18, 20);

        var ws3 = wb.Worksheets.Add("DoanhThu_ChietKhau");
        WriteHeaderRow(ws3, ["Mã xe", "Mẫu xe", "Báo giá", "Đã cọc", "Đã giao", "Giá niêm yết", "Chiết khấu", "Tỷ lệ CK (%)", "Doanh thu thuần", "Lãi gộp ước tính"]);
        for (var i = 0; i < report.ModelMetrics.Count; i++)
        {
            var r = i + 2;
            var m = report.ModelMetrics[i];
            ws3.Cell(r, 1).Value = m.ModelCode;
            ws3.Cell(r, 2).Value = m.ModelName;
            ws3.Cell(r, 3).Value = m.UnitsQuoted;
            ws3.Cell(r, 4).Value = m.UnitsDeposited;
            ws3.Cell(r, 5).Value = m.UnitsDelivered;
            SetMoneyCell(ws3.Cell(r, 6), m.ListValue);
            SetMoneyCell(ws3.Cell(r, 7), m.TotalDiscount);
            ws3.Cell(r, 8).Value = m.DiscountLeakagePct;
            SetMoneyCell(ws3.Cell(r, 9), m.NetRevenue);
            SetMoneyCell(ws3.Cell(r, 10), m.EstimatedMargin);
        }
        SetColumnWidths(ws3, 14, 24, 10, 10, 10, 18, 16, 14, 18, 18);

        var ws4 = wb.Worksheets.Add("TienDo_GiaoXe");
        WriteHeaderRow(ws4, ["Mã Deal", "Khách hàng", "Mẫu xe", "VIN", "Trạng thái", "Giai đoạn phễu", "PDI", "Sẵn sàng giao", "Số ngày chờ", "Điều kiện còn thiếu"]);
        for (var i = 0; i < report.DeliveryPipeline.Count; i++)
        {
            var r = i + 2;
            var p = report.DeliveryPipeline[i];
            ws4.Cell(r, 1).Value = p.DealCode;
            ws4.Cell(r, 2).Value = p.CustomerName;
            ws4.Cell(r, 3).Value = p.ModelName;
            ws4.Cell(r, 4).Value = p.Vin ?? "";
            ws4.Cell(r, 5).Value = p.StatusText;
            ws4.Cell(r, 6).Value = p.FunnelText;
            ws4.Cell(r, 7).Value = $"{p.PdiPassedCount}/{p.PdiTotalCount}";
            ws4.Cell(r, 8).Value = p.IsReadyForHandover ? "Đủ điều kiện" : "Chưa đủ";
            ws4.Cell(r, 9).Value = p.DaysInPipeline;
            ws4.Cell(r, 10).Value = string.Join("; ", p.BlockingReasons);
        }
        SetColumnWidths(ws4, 14, 22, 22, 20, 14, 20, 10, 16, 14, 48);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> BuildConversionFunnelPdfAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default)
    {
        var report = await showroomSvc.GetConversionFunnelReportAsync(from, to, salesPerson);
        using var pdf = new PdfLayoutWriter(
            "MINISHOWROOM ENTERPRISE · PHÂN TÍCH PHỄU & BIÊN LỢI NHUẬN",
            "BÁO CÁO BI PHỄU CHUYỂN ĐỔI & HIỆU SUẤT",
            $"Tổng Lead: {report.TotalLeads} · Giao xe: {report.DeliveredCount} · Win Rate: {report.WinRatePct}%",
            [$"Ngày xuất: {report.GeneratedAt:dd/MM/yyyy HH:mm}", $"Chu kỳ TB: {report.AvgCycleDays} ngày"],
            "MiniShowroom Enterprise — Báo cáo BI Phễu Chuyển đổi");

        pdf.AddKpiRow([
            ("WIN RATE / CHỐT", $"{report.WinRatePct}% ({report.DeliveredCount} xe)"),
            ("DOANH THU SAU CK", FormatVnd(report.TotalGrossRevenue)),
            ("RÒ RỈ CHIẾT KHẤU", $"{report.DiscountLeakagePct}%"),
            ("LÃI GỘP ƯỚC TÍNH", $"{FormatVnd(report.EstimatedGrossMargin)} ({report.MarginPct}%)")
        ]);

        pdf.AddSectionHeading("1. PHỄU CHUYỂN ĐỔI 7 GIAI ĐOẠN");
        pdf.AddTable(
            ["Giai đoạn", "Hiện tại", "Lũy kế", "CR bước trước", "CR từ đầu"],
            [2.2f, 1.0f, 1.0f, 1.2f, 1.2f],
            report.Stages.Select(s => (IReadOnlyList<string>)[s.StageName, s.ExactCount.ToString(), s.ReachedCount.ToString(), $"{s.ConversionFromPrevPct}%", $"{s.ConversionFromTopPct}%"]).ToList(),
            rightAlign: [false, true, true, true, true]);

        pdf.AddSectionHeading("2. HIỆU QUẢ NGUỒN LEAD (ROI)");
        pdf.AddTable(
            ["Nguồn", "Lead", "Lái thử", "Giao xe", "Tỷ lệ chốt", "Doanh thu (VNĐ)"],
            [1.6f, 0.8f, 0.8f, 0.8f, 1.0f, 1.6f],
            report.SourceRoi.Select(r => (IReadOnlyList<string>)[r.SourceName, r.LeadsCount.ToString(), r.TestDrivesCount.ToString(), r.DeliveredCount.ToString(), $"{r.ConversionRatePct}%", FormatVnd(r.TotalRevenue)]).ToList(),
            rightAlign: [false, true, true, true, true, true]);

        pdf.AddSectionHeading("3. DOANH THU, CHIẾT KHẤU & LÃI GỘP THEO MẪU XE");
        pdf.AddTable(
            ["Mẫu xe", "BG/Cọc/Giao", "Chiết khấu", "% CK", "Doanh thu thuần", "Lãi gộp"],
            [1.9f, 1.0f, 1.3f, 0.8f, 1.4f, 1.4f],
            report.ModelMetrics.Select(m => (IReadOnlyList<string>)[m.ModelName, $"{m.UnitsQuoted}/{m.UnitsDeposited}/{m.UnitsDelivered}", FormatVnd(m.TotalDiscount), $"{m.DiscountLeakagePct}%", FormatVnd(m.NetRevenue), FormatVnd(m.EstimatedMargin)]).ToList(),
            rightAlign: [false, true, true, true, true, true]);

        return pdf.Build();
    }

    public async Task<byte[]> BuildEnterpriseBiWorkbookAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default)
    {
        var bi = await entSvc.GetEnterpriseBiReportAsync(from, to, salesPerson);
        using var wb = new XLWorkbook();

        var ws1 = wb.Worksheets.Add("1_TongQuan_Funnel");
        WriteHeaderRow(ws1, ["Giai đoạn phễu", "Đang ở bước", "Lũy kế", "CR bước trước (%)", "CR từ đầu (%)"]);
        for (int i = 0; i < bi.BaseFunnel.Stages.Count; i++)
        {
            var s = bi.BaseFunnel.Stages[i];
            ws1.Cell(i + 2, 1).Value = s.StageName; ws1.Cell(i + 2, 2).Value = s.ExactCount;
            ws1.Cell(i + 2, 3).Value = s.ReachedCount; ws1.Cell(i + 2, 4).Value = s.ConversionFromPrevPct; ws1.Cell(i + 2, 5).Value = s.ConversionFromTopPct;
        }
        SetColumnWidths(ws1, 30, 14, 14, 18, 18);

        var ws2 = wb.Worksheets.Add("2_Leaderboard_TVBH");
        WriteHeaderRow(ws2, ["Mã NV", "Họ tên TVBH", "Chi nhánh", "Chỉ tiêu", "Lead", "Lái thử", "Đã giao", "% Hoàn thành", "Doanh thu", "% CK TB"]);
        for (int i = 0; i < bi.ConsultantLeaderboard.Count; i++)
        {
            var r = i + 2;
            var c = bi.ConsultantLeaderboard[i];
            ws2.Cell(r, 1).Value = c.StaffCode; ws2.Cell(r, 2).Value = c.FullName; ws2.Cell(r, 3).Value = c.BranchCode;
            ws2.Cell(r, 4).Value = c.TargetUnits; ws2.Cell(r, 5).Value = c.ActiveLeads; ws2.Cell(r, 6).Value = c.TestDrivesDone;
            ws2.Cell(r, 7).Value = c.DeliveredUnits; ws2.Cell(r, 8).Value = c.AttainmentPct; SetMoneyCell(ws2.Cell(r, 9), c.Revenue); ws2.Cell(r, 10).Value = c.AvgDiscountPct;
        }
        SetColumnWidths(ws2, 12, 22, 14, 10, 10, 10, 10, 14, 18, 12);

        var ws3 = wb.Worksheets.Add("3_TuoiKho_VIN_Aging");
        WriteHeaderRow(ws3, ["Số VIN", "Mã xe", "Mẫu xe", "Chi nhánh", "Màu sắc", "Trạng thái", "Tuổi tồn (ngày)", "Nhóm tuổi", "Giá vốn"]);
        for (int i = 0; i < bi.StockAgingRows.Count; i++)
        {
            var r = i + 2;
            var u = bi.StockAgingRows[i];
            ws3.Cell(r, 1).Value = u.Vin; ws3.Cell(r, 2).Value = u.ModelCode; ws3.Cell(r, 3).Value = u.ModelName;
            ws3.Cell(r, 4).Value = u.BranchCode; ws3.Cell(r, 5).Value = u.ExteriorColor; ws3.Cell(r, 6).Value = u.Status;
            ws3.Cell(r, 7).Value = u.AgeDays; ws3.Cell(r, 8).Value = u.Bucket; SetMoneyCell(ws3.Cell(r, 9), u.CostPrice);
        }
        SetColumnWidths(ws3, 20, 12, 22, 12, 14, 14, 16, 14, 18);

        var ws4 = wb.Worksheets.Add("4_SoCaiThue_LPTB");
        WriteHeaderRow(ws4, ["Mã Deal", "Khách hàng", "Mẫu xe", "Tỉnh ĐK", "Doanh thu chưa VAT", "VAT 10%", "LPTB", "Phí biển số", "Số HĐĐT TT78"]);
        for (int i = 0; i < bi.TaxLedger.Count; i++)
        {
            var r = i + 2;
            var t = bi.TaxLedger[i];
            ws4.Cell(r, 1).Value = t.DealCode; ws4.Cell(r, 2).Value = t.CustomerName; ws4.Cell(r, 3).Value = t.ModelName;
            ws4.Cell(r, 4).Value = t.ProvinceCode; SetMoneyCell(ws4.Cell(r, 5), t.TaxableBase); SetMoneyCell(ws4.Cell(r, 6), t.VatAmount);
            SetMoneyCell(ws4.Cell(r, 7), t.RegistrationFee); SetMoneyCell(ws4.Cell(r, 8), t.PlateFee); ws4.Cell(r, 9).Value = t.EinvoiceNo ?? "";
        }
        SetColumnWidths(ws4, 14, 22, 22, 10, 18, 16, 16, 16, 18);

        var ws5 = wb.Worksheets.Add("5_Pareto_MatKhach_Huy");
        WriteHeaderRow(ws5, ["Phân loại", "Lý do chi tiết", "Số lượng", "Tỷ trọng (%)"]);
        for (int i = 0; i < bi.LostAndCancelPareto.Count; i++)
        {
            var r = i + 2;
            var p = bi.LostAndCancelPareto[i];
            ws5.Cell(r, 1).Value = p.Category; ws5.Cell(r, 2).Value = p.Reason; ws5.Cell(r, 3).Value = p.Count; ws5.Cell(r, 4).Value = p.SharePct;
        }
        SetColumnWidths(ws5, 16, 48, 12, 14);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> BuildEnterpriseBiPdfAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default)
    {
        var bi = await entSvc.GetEnterpriseBiReportAsync(from, to, salesPerson);
        using var pdf = new PdfLayoutWriter(
            "MINISHOWROOM ENTERPRISE BI · 10 GÓC NHÌN QUẢN TRỊ",
            "BÁO CÁO QUẢN TRỊ TOÀN DIỆN SHOWROOM Ô TÔ",
            $"Win Rate: {bi.BaseFunnel.WinRatePct}% · Tuổi kho BQ: {bi.AvgInventoryDays} ngày · Công nợ AR: {FormatVnd(bi.TotalReceivable)}",
            [$"Ngày xuất: {bi.GeneratedAt:dd/MM/yyyy HH:mm}", $"Outbox OK/Fail: {bi.OutboxSentCount}/{bi.OutboxFailedCount}"],
            "MiniShowroom Enterprise BI — 10 góc nhìn tài chính, kho VIN, TVBH & vận hành",
            landscape: true);

        pdf.AddKpiRow([
            ("DOANH THU SAU CK", FormatVnd(bi.BaseFunnel.TotalGrossRevenue)),
            ("GIÁ TRỊ KHO VIN", FormatVnd(bi.TotalInventoryValue)),
            ("ĐÃ GIẢI NGÂN NH", FormatVnd(bi.TotalDisbursedLoans)),
            ("TỔNG THUẾ GTGT + LPTB", FormatVnd(bi.TotalVatLedger + bi.TotalLptbLedger))
        ]);

        pdf.AddSectionHeading("1. BẢNG XẾP HẠNG TƯ VẤN BÁN HÀNG (LEADERBOARD)");
        pdf.AddTable(
            ["Mã NV", "Họ tên TVBH", "Chi nhánh", "Chỉ tiêu", "Lái thử", "Đã giao", "% Đạt", "Doanh thu (VNĐ)"],
            [0.9f, 1.8f, 1.0f, 0.8f, 0.8f, 0.8f, 0.8f, 1.6f],
            bi.ConsultantLeaderboard.Select(c => (IReadOnlyList<string>)[c.StaffCode, c.FullName, c.BranchCode, c.TargetUnits.ToString(), c.TestDrivesDone.ToString(), c.DeliveredUnits.ToString(), $"{c.AttainmentPct}%", FormatVnd(c.Revenue)]).ToList(),
            rightAlign: [false, false, false, true, true, true, true, true]);

        pdf.AddSectionHeading("2. TUỔI TỒN KHO XE THỰC TẾ (VIN AGING BUCKETS)");
        pdf.AddTable(
            ["Nhóm tuổi tồn kho", "Số lượng xe", "Giá trị tồn kho (VNĐ)", "Tỷ trọng (%)"],
            [2.0f, 1.2f, 2.0f, 1.2f],
            bi.AgingBuckets.Select(b => (IReadOnlyList<string>)[b.Bucket, b.UnitsCount.ToString(), FormatVnd(b.InventoryValue), $"{b.SharePct}%"]).ToList(),
            rightAlign: [false, true, true, true]);

        pdf.AddSectionHeading("3. HIỆU SUẤT ĐỘI XE LÁI THỬ (DEMO FLEET UTILIZATION & CSAT)");
        pdf.AddTable(
            ["Mã xe Demo", "Biển số", "Mẫu xe", "Chi nhánh", "ODO (km)", "Lượt đặt", "Hoàn thành", "CSAT TB"],
            [1.1f, 1.1f, 1.8f, 1.0f, 0.9f, 0.8f, 0.9f, 0.8f],
            bi.TestDriveUtilization.Select(d => (IReadOnlyList<string>)[d.VehicleCode, d.PlateNo, d.ModelName, d.BranchCode, d.CurrentOdo.ToString("N0"), d.BookingsCount.ToString(), d.DoneCount.ToString(), $"{d.AvgCsat}/5"]).ToList(),
            rightAlign: [false, false, false, false, true, true, true, true]);

        return pdf.Build();
    }

    // ───────────────────────── Calculator Quote Exports ─────────────────────────
    public async Task<byte[]> BuildCalculatorQuoteWorkbookAsync(LoanSimulationRequest req, CancellationToken ct = default)
    {
        var model = req.ModelId.HasValue ? await db.Models.AsNoTracking().FirstOrDefaultAsync(m => m.Id == req.ModelId.Value, ct) : null;
        var sim = TaxAndLoanService.SimulateLoan(req, model);

        using var wb = new XLWorkbook();
        var ws1 = wb.Worksheets.Add("DuToan_LanBanh");
        WriteHeaderRow(ws1, ["Khoản mục", "Giá trị", "Ghi chú"]);
        var rows = new (string K, decimal V, string N)[]
        {
            ("Giá xe niêm yết (đã gồm VAT)", sim.Rolling.ListPrice, model?.Name ?? "Tùy chọn"),
            ("Chiết khấu", -sim.Rolling.Discount, ""),
            ("Giá xe sau chiết khấu", sim.Rolling.FinalPrice, $"VAT tách ra: {sim.Rolling.ExtractedVat:N0} đ"),
            ($"Lệ phí trước bạ ({sim.Rolling.RegistrationRate * 100:0.#}%)", sim.Rolling.RegistrationFee, sim.Rolling.LegalNote),
            ("Phí cấp biển số", sim.Rolling.PlateFee, sim.Rolling.FeeZone),
            ("Phí đăng kiểm", sim.Rolling.InspectionFee, ""),
            ("Phí đường bộ 12 tháng", sim.Rolling.RoadFee, ""),
            ("Bảo hiểm TNDS", sim.Rolling.TndsFee, ""),
            ("Bảo hiểm vật chất", sim.Rolling.PhysicalInsuranceFee, ""),
            ("Phụ kiện", sim.Rolling.AccessoriesAmount, ""),
            ("TỔNG CHI PHÍ LĂN BÁNH", sim.Rolling.TotalRollingPayable, sim.Rolling.ProvinceName),
            ($"Trả trước tiền xe ({sim.DownPaymentPercent}%)", sim.DownPaymentAmount, ""),
            ("Tổng tiền cần chuẩn bị ban đầu", sim.InitialCashRequired, "Trả trước + toàn bộ phí lăn bánh"),
            ($"Số tiền vay ({sim.BankName}, {sim.TermMonths} tháng, {sim.AnnualInterestRate}%/năm)", sim.LoanAmount, $"Tổng lãi giảm dần: {sim.TotalInterestReducing:N0} đ")
        };
        for (var i = 0; i < rows.Length; i++)
        {
            ws1.Cell(i + 2, 1).Value = rows[i].K;
            SetMoneyCell(ws1.Cell(i + 2, 2), rows[i].V);
            ws1.Cell(i + 2, 3).Value = rows[i].N;
        }
        SetColumnWidths(ws1, 38, 20, 44);

        var ws2 = wb.Worksheets.Add("LichTraNo_DuNoGiamDan");
        WriteHeaderRow(ws2, ["Kỳ", "Dư nợ đầu kỳ", "Trả gốc", "Trả lãi", "Tổng phải trả", "Dư nợ cuối kỳ"]);
        for (var i = 0; i < sim.ReducingSchedule.Count; i++)
        {
            var r = i + 2;
            var row = sim.ReducingSchedule[i];
            ws2.Cell(r, 1).Value = row.Month;
            SetMoneyCell(ws2.Cell(r, 2), row.OpeningBalance);
            SetMoneyCell(ws2.Cell(r, 3), row.PrincipalPayment);
            SetMoneyCell(ws2.Cell(r, 4), row.InterestPayment);
            SetMoneyCell(ws2.Cell(r, 5), row.TotalPayment);
            SetMoneyCell(ws2.Cell(r, 6), row.ClosingBalance);
        }
        SetColumnWidths(ws2, 8, 18, 18, 18, 18, 18);

        var ws3 = wb.Worksheets.Add("LichTraNo_TraDeuAnnuity");
        WriteHeaderRow(ws3, ["Kỳ", "Dư nợ đầu kỳ", "Trả gốc", "Trả lãi", "Tổng phải trả", "Dư nợ cuối kỳ"]);
        for (var i = 0; i < sim.AnnuitySchedule.Count; i++)
        {
            var r = i + 2;
            var row = sim.AnnuitySchedule[i];
            ws3.Cell(r, 1).Value = row.Month;
            SetMoneyCell(ws3.Cell(r, 2), row.OpeningBalance);
            SetMoneyCell(ws3.Cell(r, 3), row.PrincipalPayment);
            SetMoneyCell(ws3.Cell(r, 4), row.InterestPayment);
            SetMoneyCell(ws3.Cell(r, 5), row.TotalPayment);
            SetMoneyCell(ws3.Cell(r, 6), row.ClosingBalance);
        }
        SetColumnWidths(ws3, 8, 18, 18, 18, 18, 18);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> BuildCalculatorQuotePdfAsync(LoanSimulationRequest req, CancellationToken ct = default)
    {
        var model = req.ModelId.HasValue ? await db.Models.AsNoTracking().FirstOrDefaultAsync(m => m.Id == req.ModelId.Value, ct) : null;
        var sim = TaxAndLoanService.SimulateLoan(req, model);
        var modelTitle = model != null ? $"{model.Name} ({model.Variant})" : "Xe tùy chọn";

        using var pdf = new PdfLayoutWriter(
            "MINISHOWROOM ENTERPRISE · CÔNG CỤ DỰ TOÁN LĂN BÁNH",
            "BẢNG TÍNH LĂN BÁNH & TRẢ GÓP NGÂN HÀNG",
            $"{modelTitle} · Tỉnh ĐK: {sim.Rolling.ProvinceName}",
            [$"Ngân hàng: {sim.BankName}", $"Lãi suất: {sim.AnnualInterestRate}%/năm · {sim.TermMonths} tháng"],
            "MiniShowroom Enterprise — Bảng tính trả góp & phí lăn bánh VN 2026");

        pdf.AddSectionHeading("1. CHI TIẾT CHI PHÍ LĂN BÁNH & VỐN ĐỐI ỨNG");
        pdf.AddKeyValueTable([
            ("Giá xe niêm yết (đã gồm VAT 10%)", FormatVnd(sim.Rolling.ListPrice), false),
            ("Chiết khấu", $"- {FormatVnd(sim.Rolling.Discount)}", false),
            ("Giá bán sau CK (VAT tách 10%/1.10)", $"{FormatVnd(sim.Rolling.FinalPrice)} (VAT: {FormatVnd(sim.Rolling.ExtractedVat)})", false),
            ($"Lệ phí trước bạ ({sim.Rolling.RegistrationRate * 100:0.#}%)", FormatVnd(sim.Rolling.RegistrationFee), false),
            ($"Phí cấp biển số ({sim.Rolling.FeeZone})", FormatVnd(sim.Rolling.PlateFee), false),
            ("Đăng kiểm + Đường bộ + TNDS", FormatVnd(sim.Rolling.InspectionFee + sim.Rolling.RoadFee + sim.Rolling.TndsFee), false),
            ("Bảo hiểm vật chất + Phụ kiện", FormatVnd(sim.Rolling.PhysicalInsuranceFee + sim.Rolling.AccessoriesAmount), false),
            ("TỔNG CHI PHÍ LĂN BÁNH", FormatVnd(sim.Rolling.TotalRollingPayable), true),
            ($"Trả trước tiền xe ({sim.DownPaymentPercent}%)", FormatVnd(sim.DownPaymentAmount), false),
            ("Số tiền vay ngân hàng", FormatVnd(sim.LoanAmount), false),
            ("Tổng tiền chuẩn bị ban đầu (Trả trước + Phí ĐK)", FormatVnd(sim.InitialCashRequired), true),
            ("Trả tháng đầu (Giảm dần / Trả đều)", $"{FormatVnd(sim.FirstMonthReducingPayment)} / {FormatVnd(sim.MonthlyAnnuityPayment)}", false)
        ]);

        pdf.AddSectionHeading($"2. LỊCH TRẢ NỢ DƯ NỢ GIẢM DẦN ({sim.TermMonths} KỲ)");
        pdf.AddTable(
            ["Kỳ", "Dư nợ đầu", "Gốc", "Lãi", "Tổng trả", "Dư nợ cuối"],
            [0.5f, 1.4f, 1.2f, 1.2f, 1.3f, 1.4f],
            sim.ReducingSchedule.Select(row => (IReadOnlyList<string>)[
                row.Month.ToString(), FormatVnd(row.OpeningBalance), FormatVnd(row.PrincipalPayment),
                FormatVnd(row.InterestPayment), FormatVnd(row.TotalPayment), FormatVnd(row.ClosingBalance)
            ]).ToList(),
            rightAlign: [false, true, true, true, true, true]);

        return pdf.Build();
    }

    // ───────────────────────── Generic Master Exports (All 11 Wave 2-3 Resources) ─────────────────────────
    public async Task<(byte[] Bytes, string FileName)?> BuildMasterWorkbookAsync(string resource, string? q = null, CancellationToken ct = default)
    {
        var table = await BuildMasterTableDataAsync(resource, q);
        if (table is null) return null;

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(table.Value.SheetName);
        WriteHeaderRow(ws, table.Value.Headers);
        for (int r = 0; r < table.Value.Rows.Count; r++)
        {
            var row = table.Value.Rows[r];
            for (int c = 0; c < table.Value.Headers.Length; c++)
                ws.Cell(r + 2, c + 1).Value = c < row.Length ? row[c] : "";
        }
        SetColumnWidths(ws, table.Value.Weights.Select(w => Math.Max(12, (double)w * 10)).ToArray());

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return (ms.ToArray(), $"MiniShowroom-Master-{SanitizeFilePart(resource)}.xlsx");
    }

    public async Task<(byte[] Bytes, string FileName)?> BuildMasterPdfAsync(string resource, string? q = null, CancellationToken ct = default)
    {
        var table = await BuildMasterTableDataAsync(resource, q);
        if (table is null) return null;

        using var pdf = new PdfLayoutWriter(
            "MINISHOWROOM ENTERPRISE · DANH MỤC MASTER DATA",
            table.Value.Title,
            $"Tổng số bản ghi xuất: {table.Value.Rows.Count}",
            [$"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}", $"Danh mục: {resource}"],
            $"MiniShowroom Enterprise — {table.Value.Title}",
            landscape: true);

        pdf.AddTable(
            table.Value.Headers,
            table.Value.Weights,
            table.Value.Rows.Select(r => (IReadOnlyList<string>)r).ToList());

        return (pdf.Build(), $"MiniShowroom-Master-{SanitizeFilePart(resource)}.pdf");
    }

    private async Task<(string Title, string SheetName, string[] Headers, float[] Weights, List<string[]> Rows)?> BuildMasterTableDataAsync(string resource, string? q)
    {
        switch (resource.Trim().ToLowerInvariant())
        {
            case "branches":
            {
                var data = await entSvc.ListBranchesAsync(q, 1, 100);
                return ("DANH MỤC CHI NHÁNH SHOWROOM", "ChiNhanh_Showroom",
                    ["Mã CN", "Tên Showroom", "Vùng", "Tỉnh", "Quản lý", "Số khoang", "Trạng thái"],
                    [1f, 2f, 1f, 0.7f, 1.4f, 0.8f, 0.9f],
                    data.Items.Select(x => new[] { x.BranchCode, x.BranchName, x.Region, x.ProvinceCode, x.ManagerName ?? "—", x.BayCount.ToString(), x.IsActive ? "Hoạt động" : "Tạm đóng" }).ToList());
            }
            case "vehicles":
            {
                var data = await entSvc.ListVehicleUnitsAsync(q, null, 1, 100);
                return ("KHO XE THỰC TẾ THEO SỐ KHUNG (VIN STOCK)", "KhoXe_VIN",
                    ["VIN", "Mẫu xe", "Chi nhánh", "Màu", "Khu bãi", "Trạng thái", "PDI", "Giá vốn"],
                    [1.7f, 1.8f, 1f, 1.1f, 1.2f, 1.1f, 0.8f, 1.3f],
                    data.Items.Select(x => new[] { x.Vin, x.ModelName, x.BranchCode, x.ExteriorColor, x.WarehouseZone, x.Status, x.PdiStatus, FormatVnd(x.CostPrice) }).ToList());
            }
            case "consultants":
            {
                var data = await entSvc.ListConsultantsAsync(q, 1, 100);
                return ("DANH MỤC TƯ VẤN BÁN HÀNG (TVBH)", "TuVanBanHang",
                    ["Mã NV", "Họ tên", "Chi nhánh", "Nhóm", "Chỉ tiêu", "Max CK%", "Hạng HH"],
                    [0.9f, 1.6f, 1f, 1.5f, 0.8f, 0.8f, 0.9f],
                    data.Items.Select(x => new[] { x.StaffCode, x.FullName, x.BranchCode, x.TeamName, x.MonthlyTargetUnits.ToString(), $"{x.MaxDiscountLimitPct}%", x.CommissionTier }).ToList());
            }
            case "demo-vehicles":
            {
                var data = await entSvc.ListDemoVehiclesAsync(q, 1, 100);
                return ("ĐỘI XE LÁI THỬ (DEMO FLEET)", "XeLaiThu_Demo",
                    ["Mã xe", "Biển số", "Mẫu xe", "Chi nhánh", "ODO (km)", "Hạn BH", "Trạng thái"],
                    [1.1f, 1.1f, 1.8f, 1f, 1f, 1f, 1f],
                    data.Items.Select(x => new[] { x.VehicleCode, x.PlateNo, x.ModelName, x.BranchCode, x.CurrentOdo.ToString("N0"), x.InsuranceExpiry.ToString("dd/MM/yyyy"), x.Status }).ToList());
            }
            case "customers":
            {
                var data = await entSvc.ListCustomersAsync(q, 1, 100);
                return ("DANH MỤC KHÁCH HÀNG SHOWROOM", "KhachHang_Master",
                    ["Mã KH", "Loại", "Họ tên", "SĐT", "Tỉnh", "Hạng thẻ", "Điểm tích lũy"],
                    [1f, 1f, 1.8f, 1.2f, 0.8f, 0.9f, 1f],
                    data.Items.Select(x => new[] { x.CustomerCode, x.CustomerType, x.FullName, x.Phone, x.ProvinceCode, x.LoyaltyTier, x.PointsBalance.ToString("N0") }).ToList());
            }
            case "tax-rules":
            {
                var data = await entSvc.ListTaxRulesAsync(q, 1, 100);
                return ("BIỂU THUẾ TRƯỚC BẠ & BIỂN SỐ VN 2026", "BieuThue_LPTB",
                    ["Mã tỉnh", "Tỉnh / Thành", "Khu vực", "LPTB Du lịch", "LPTB Bán tải", "LPTB EV", "Phí biển số"],
                    [0.9f, 1.8f, 1.1f, 1f, 1f, 0.8f, 1.3f],
                    data.Items.Select(x => new[] { x.ProvinceCode, x.ProvinceName, x.FeeZone, $"{x.PassengerLptbPct}%", $"{x.PickupLptbPct}%", $"{x.EvLptbPct}%", FormatVnd(x.PlateFeeVnd) }).ToList());
            }
            case "accessories":
            {
                var data = await entSvc.ListAccessoriesAsync(q, 1, 100);
                return ("DANH MỤC GÓI PHỤ KIỆN & DỊCH VỤ", "GoiPhuKien",
                    ["Mã gói", "Tên gói phụ kiện", "Phân loại", "Giá vốn", "Giá niêm yết", "Áp dụng"],
                    [1.2f, 2.4f, 1.2f, 1.2f, 1.2f, 1f],
                    data.Items.Select(x => new[] { x.PackageCode, x.PackageName, x.Category, FormatVnd(x.CostPrice), FormatVnd(x.RetailPrice), x.ApplicableModels ?? "ALL" }).ToList());
            }
            case "promotions":
            {
                var data = await entSvc.ListPromotionsAsync(q, 1, 100);
                return ("CHƯƠNG TRÌNH KHUYẾN MÃI & NGÂN SÁCH", "KhuyenMai",
                    ["Mã CTKM", "Tên chương trình", "Loại", "Giá trị", "Ngân sách", "Đã dùng", "Hiệu lực đến"],
                    [1.1f, 2.2f, 1f, 1.2f, 1.2f, 1.2f, 1f],
                    data.Items.Select(x => new[] { x.PromoCode, x.PromoName, x.DiscountType, x.DiscountType == "Percent" ? $"{x.DiscountValue}%" : FormatVnd(x.DiscountValue), FormatVnd(x.TotalBudget), FormatVnd(x.RedeemedAmount), x.ValidTo.ToString("dd/MM/yyyy") }).ToList());
            }
            case "banks":
            {
                var data = await entSvc.ListBanksAsync(q, 1, 100);
                return ("NGÂN HÀNG ĐỐI TÁC & GÓI TÍN DỤNG", "NganHang_DoiTac",
                    ["Mã NH", "Tên ngân hàng", "Lãi ưu đãi", "Max LTV", "Kỳ hạn", "SLA duyệt (h)", "RM Phụ trách"],
                    [0.8f, 1.6f, 0.9f, 0.8f, 0.8f, 0.9f, 1.5f],
                    data.Items.Select(x => new[] { x.BankCode, x.BankName, $"{x.PreferentialRatePct}%", $"{x.MaxLtvPct}%", $"{x.MaxTermMonths}T", $"{x.SlaApprovalHours}h", x.RmContactName ?? "—" }).ToList());
            }
            case "reason-codes":
            {
                var data = await entSvc.ListReasonCodesAsync(q, 1, 100);
                return ("MÃ LÝ DO MẤT KHÁCH / HỦY DEAL CHUẨN", "MaLyDo_Pareto",
                    ["Nhóm", "Mã lý do", "Tiêu đề", "Mô tả chi tiết", "Trạng thái"],
                    [1f, 1.2f, 2f, 2.4f, 0.9f],
                    data.Items.Select(x => new[] { x.Category, x.Code, x.Title, x.Description ?? "—", x.IsActive ? "Hiệu lực" : "Khóa" }).ToList());
            }
            case "trade-ins":
            {
                var data = await entSvc.ListTradeInsAsync(q, 1, 100);
                return ("PHIẾU THẨM ĐỊNH THU ĐỔI XE CŨ (TRADE-IN)", "ThamDinh_XeCu",
                    ["Số phiếu", "Khách hàng", "Xe cũ", "Đời / Biển", "ODO", "Hạng", "Giá duyệt", "Trạng thái"],
                    [1.2f, 1.4f, 1.6f, 1.1f, 0.9f, 0.6f, 1.2f, 1f],
                    data.Items.Select(x => new[] { x.AppraisalNo, x.CustomerName, x.BrandModel, $"{x.ManufactureYear} · {x.PlateNo}", x.OdoKm.ToString("N0"), x.ConditionGrade, FormatVnd(x.ApprovedPrice), x.Status }).ToList());
            }
            default:
                return null;
        }
    }

    // ───────────────────────── Excel Sheet Builders ─────────────────────────
    private static void BuildModelsSheet(IXLWorksheet ws, List<VehicleModel> models)
    {
        var headers = new[] { "Mã xe", "Tên mẫu xe", "Phiên bản", "Đời xe", "Nhiên liệu", "Số chỗ", "Phân khúc", "Màu sắc", "Giá niêm yết (VNĐ)", "Bảo hành (tháng)", "Trạng thái" };
        WriteHeaderRow(ws, headers);
        for (var i = 0; i < models.Count; i++)
        {
            var r = i + 2;
            var m = models[i];
            ws.Cell(r, 1).Value = m.Code;
            ws.Cell(r, 2).Value = m.Name;
            ws.Cell(r, 3).Value = m.Variant ?? "";
            ws.Cell(r, 4).Value = m.ModelYear ?? 0;
            ws.Cell(r, 5).Value = m.FuelType ?? "";
            ws.Cell(r, 6).Value = m.Seats ?? 0;
            ws.Cell(r, 7).Value = m.Segment ?? "";
            ws.Cell(r, 8).Value = m.Color ?? "";
            SetMoneyCell(ws.Cell(r, 9), m.ListPrice);
            ws.Cell(r, 10).Value = m.WarrantyMonths;
            ws.Cell(r, 11).Value = m.IsActive ? "Đang kinh doanh" : "Ngừng bán";
        }
        SetColumnWidths(ws, 14, 24, 22, 10, 14, 10, 14, 16, 20, 18, 18);
    }

    private static void BuildLeadsSheet(IXLWorksheet ws, List<Lead> leads)
    {
        var headers = new[] { "Mã KH", "Họ tên", "SĐT", "Email", "CCCD", "Địa chỉ", "Nguồn", "Xe quan tâm", "Giai đoạn", "Phễu 7 bước", "NV Tư vấn", "Ghi chú", "Ngày tạo" };
        WriteHeaderRow(ws, headers);
        for (var i = 0; i < leads.Count; i++)
        {
            var r = i + 2;
            var l = leads[i];
            ws.Cell(r, 1).Value = l.Code;
            ws.Cell(r, 2).Value = l.Name;
            ws.Cell(r, 3).Value = l.Phone;
            ws.Cell(r, 4).Value = l.Email ?? "";
            ws.Cell(r, 5).Value = l.IdentityNo ?? "";
            ws.Cell(r, 6).Value = l.Address ?? "";
            ws.Cell(r, 7).Value = Ui.Source(l.Source);
            ws.Cell(r, 8).Value = l.Model?.Name ?? "";
            ws.Cell(r, 9).Value = Ui.Stage(l.Stage).text;
            ws.Cell(r, 10).Value = Ui.Funnel(l.FunnelStage).text;
            ws.Cell(r, 11).Value = l.SalesPerson ?? "";
            ws.Cell(r, 12).Value = l.Note ?? "";
            ws.Cell(r, 13).Value = l.CreatedAt;
            ws.Cell(r, 13).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
        }
        SetColumnWidths(ws, 14, 24, 15, 24, 16, 28, 16, 22, 16, 22, 16, 34, 18);
    }

    private static void BuildTestDrivesSheet(IXLWorksheet ws, List<TestDrive> testDrives)
    {
        var headers = new[] { "ID", "Mã KH", "Khách hàng", "SĐT", "Mẫu xe", "Thời gian hẹn", "Trạng thái", "GPLX", "Ghi chú" };
        WriteHeaderRow(ws, headers);
        for (var i = 0; i < testDrives.Count; i++)
        {
            var r = i + 2;
            var td = testDrives[i];
            ws.Cell(r, 1).Value = td.Id;
            ws.Cell(r, 2).Value = td.Lead?.Code ?? "";
            ws.Cell(r, 3).Value = td.Lead?.Name ?? "";
            ws.Cell(r, 4).Value = td.Lead?.Phone ?? "";
            ws.Cell(r, 5).Value = td.Model?.Name ?? "";
            ws.Cell(r, 6).Value = td.ScheduledAt;
            ws.Cell(r, 6).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
            ws.Cell(r, 7).Value = Ui.TD(td.Status).text;
            ws.Cell(r, 8).Value = td.DriverLicenseNo ?? "";
            ws.Cell(r, 9).Value = td.Note ?? "";
        }
        SetColumnWidths(ws, 10, 14, 24, 15, 24, 20, 16, 18, 36);
    }

    private static void BuildDealsSheet(IXLWorksheet ws, List<Deal> deals)
    {
        var headers = new[]
        {
            "Mã Deal", "Trạng thái", "Khách hàng", "SĐT", "Mẫu xe", "Màu xe",
            "Giá xe", "Chiết khấu", "VAT (tách)", "Trước bạ", "Phí biển số", "Bảo hiểm",
            "Phụ kiện", "Tổng lăn bánh", "Đã cọc", "Còn phải thu", "Thanh toán",
            "Ngân hàng", "Số tiền vay", "VIN", "Biển số", "NV Tư vấn",
            "Ngày tạo", "Hẹn giao", "Ngày giao"
        };
        WriteHeaderRow(ws, headers);
        for (var i = 0; i < deals.Count; i++)
        {
            var r = i + 2;
            var d = deals[i];
            ws.Cell(r, 1).Value = d.Code;
            ws.Cell(r, 2).Value = Ui.Deal(d.Status).text;
            ws.Cell(r, 3).Value = !string.IsNullOrWhiteSpace(d.BuyerName) ? d.BuyerName : d.Lead?.Name ?? "";
            ws.Cell(r, 4).Value = !string.IsNullOrWhiteSpace(d.BuyerPhone) ? d.BuyerPhone : d.Lead?.Phone ?? "";
            ws.Cell(r, 5).Value = d.Model?.Name ?? "";
            ws.Cell(r, 6).Value = d.Color ?? "";
            SetMoneyCell(ws.Cell(r, 7), d.Price);
            SetMoneyCell(ws.Cell(r, 8), d.Discount);
            SetMoneyCell(ws.Cell(r, 9), d.VatAmount);
            SetMoneyCell(ws.Cell(r, 10), d.RegistrationFee);
            SetMoneyCell(ws.Cell(r, 11), d.PlateFee);
            SetMoneyCell(ws.Cell(r, 12), d.InsuranceAmount);
            SetMoneyCell(ws.Cell(r, 13), d.AccessoriesAmount);
            SetMoneyCell(ws.Cell(r, 14), d.TotalPayable);
            SetMoneyCell(ws.Cell(r, 15), d.DepositAmount);
            SetMoneyCell(ws.Cell(r, 16), d.Remaining);
            ws.Cell(r, 17).Value = FormatPayMethod(d.PaymentMethod);
            ws.Cell(r, 18).Value = d.BankName ?? "";
            SetMoneyCell(ws.Cell(r, 19), d.LoanAmount);
            ws.Cell(r, 20).Value = d.Vin ?? "";
            ws.Cell(r, 21).Value = d.LicensePlate ?? "";
            ws.Cell(r, 22).Value = d.SalesPerson ?? "";
            ws.Cell(r, 23).Value = d.CreatedAt;
            ws.Cell(r, 23).Style.DateFormat.Format = "dd/MM/yyyy";
            if (d.ExpectedDelivery.HasValue) { ws.Cell(r, 24).Value = d.ExpectedDelivery.Value; ws.Cell(r, 24).Style.DateFormat.Format = "dd/MM/yyyy"; }
            if (d.DeliveredAt.HasValue) { ws.Cell(r, 25).Value = d.DeliveredAt.Value; ws.Cell(r, 25).Style.DateFormat.Format = "dd/MM/yyyy"; }
        }
        SetColumnWidths(ws, 14, 14, 24, 15, 22, 16, 18, 16, 16, 16, 16, 16, 16, 20, 18, 18, 16, 18, 18, 20, 15, 16, 14, 14, 14);
    }

    private static void WriteHeaderRow(IXLWorksheet ws, string[] headers)
    {
        ws.SheetView.FreezeRows(1);
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(TealHex);
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }
        ws.Row(1).Height = 24;
    }

    private static void SetColumnWidths(IXLWorksheet ws, params double[] widths)
    {
        for (var i = 0; i < widths.Length; i++)
            ws.Column(i + 1).Width = widths[i];
    }

    private static void SetMoneyCell(IXLCell cell, decimal amount)
    {
        cell.Value = amount;
        cell.Style.NumberFormat.Format = "#,##0";
    }

    private static string FormatVnd(decimal amount) => $"{amount.ToString("N0", ViCulture)} đ";

    private static string FormatPayMethod(PayMethod m) => m switch
    {
        PayMethod.Cash => "Tiền mặt",
        PayMethod.BankTransfer => "Chuyển khoản",
        PayMethod.Installment => "Trả góp ngân hàng",
        _ => m.ToString()
    };

    private static string SanitizeFilePart(string raw)
    {
        var chars = raw.Trim().Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '-').ToArray();
        return chars.Length > 0 ? new string(chars) : "export";
    }

    public byte[] BuildTableWorkbook(ShowroomExportTableRequest req)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("DuLieu_ManHinh");
        var headers = req.Columns.ToArray();
        WriteHeaderRow(ws, headers);
        var rows = req.Rows ?? [];
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            for (int c = 0; c < headers.Length; c++)
            {
                var raw = c < row.Count ? row[c] : null;
                var cell = ws.Cell(r + 2, c + 1);
                if (raw is JsonElement je)
                {
                    if (je.ValueKind == JsonValueKind.Number && je.TryGetDecimal(out var dec)) SetMoneyCell(cell, dec);
                    else cell.Value = FormatTableCell(raw);
                }
                else if (raw is decimal d) SetMoneyCell(cell, d);
                else if (raw is double dbVal) SetMoneyCell(cell, (decimal)dbVal);
                else if (raw is int iv) cell.Value = iv;
                else if (raw is long lv) cell.Value = lv;
                else cell.Value = FormatTableCell(raw);
            }
        }
        var widths = new double[headers.Length];
        for (int c = 0; c < headers.Length; c++)
        {
            int maxLen = headers[c].Length;
            for (int r = 0; r < Math.Min(rows.Count, 100); r++)
            {
                if (c < rows[r].Count)
                    maxLen = Math.Max(maxLen, FormatTableCell(rows[r][c]).Length);
            }
            widths[c] = Math.Clamp(maxLen + 5, 13, 44);
        }
        SetColumnWidths(ws, widths);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] BuildTablePdf(ShowroomExportTableRequest req)
    {
        var headers = req.Columns;
        var rows = (req.Rows ?? [])
            .Select(r => (IReadOnlyList<string>)Enumerable.Range(0, headers.Count)
                .Select(i => i < r.Count ? FormatTableCell(r[i]) : "")
                .ToList())
            .ToList();

        var weights = new float[headers.Count];
        for (int c = 0; c < headers.Count; c++)
        {
            int maxLen = headers[c].Length;
            for (int r = 0; r < Math.Min(rows.Count, 40); r++)
                maxLen = Math.Max(maxLen, rows[r][c].Length);
            weights[c] = Math.Clamp(maxLen / 6f, 0.7f, 2.8f);
        }

        var upperTitle = (string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO SHOWROOM 3S" : req.Title).ToUpper(ViCulture);
        using var pdf = new PdfLayoutWriter(
            "MINISHOWROOM ENTERPRISE · DỮ LIỆU MÀN HÌNH CHUYÊN BIỆT",
            upperTitle,
            string.IsNullOrWhiteSpace(req.Subtitle) ? $"Tổng số bản ghi: {rows.Count}" : req.Subtitle,
            [$"Số bản ghi: {rows.Count}", $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}"],
            $"MiniShowroom Enterprise — {req.Title}",
            landscape: headers.Count >= 6);

        pdf.AddTable(headers, weights, rows);
        return pdf.Build();
    }

    private static string FormatTableCell(object? raw)
    {
        if (raw is null) return "";
        if (raw is JsonElement je)
        {
            return je.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => "",
                JsonValueKind.String => je.GetString() ?? "",
                JsonValueKind.Number => je.TryGetInt64(out var l)
                    ? l.ToString("N0", ViCulture)
                    : je.TryGetDecimal(out var dec) ? dec.ToString("N0", ViCulture) : je.ToString(),
                JsonValueKind.True => "Có",
                JsonValueKind.False => "Không",
                _ => je.ToString()
            };
        }
        return Convert.ToString(raw, ViCulture) ?? "";
    }
}
