using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MiniShowroom.Services;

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
}

public sealed class ShowroomExportService(AppDbContext db, IShowroomService showroomSvc) : IShowroomExportService
{
    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");
    private const string TealHex = "#0F766E";
    private const string TealLightHex = "#F0FDFA";
    private const string BorderHex = "#CBD5E1";
    private const string MutedHex = "#64748B";

    static ShowroomExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> BuildShowroomWorkbookAsync(CancellationToken ct = default)
    {
        var models = await db.Models.AsNoTracking().OrderBy(m => m.Name).ToListAsync(ct);
        var leads = await db.Leads.AsNoTracking().Include(l => l.Model).OrderByDescending(l => l.CreatedAt).ToListAsync(ct);
        var testDrives = await db.TestDrives.AsNoTracking().Include(t => t.Lead).Include(t => t.Model).OrderByDescending(t => t.ScheduledAt).ToListAsync(ct);
        var deals = await db.Deals.AsNoTracking().Include(d => d.Lead).Include(d => d.Model).OrderByDescending(d => d.CreatedAt).ToListAsync(ct);

        using var wb = new XLWorkbook();

        BuildModelsSheet(wb.Worksheets.Add("BangGiaXe_Models"), models);
        BuildLeadsSheet(wb.Worksheets.Add("KhachHang_Leads"), leads);
        BuildTestDrivesSheet(wb.Worksheets.Add("LichLaiThu_TestDrives"), testDrives);
        BuildDealsSheet(wb.Worksheets.Add("HopDong_Deals"), deals);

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

        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9.5f).FontColor("#1E293B"));

                page.Header().Element(c => ComposeDocumentHeader(
                    c,
                    "MINISHOWROOM — BẢNG BÁO GIÁ LĂN BÁNH XE",
                    $"Số báo giá: {quoteCode}  |  Ngày lập: {DateTime.Now:dd/MM/yyyy}"));

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Text("1. THÔNG TIN MẪU XE & THÔNG SỐ KỸ THUẬT").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.2f);
                            cols.RelativeColumn(1.8f);
                            cols.RelativeColumn(1.2f);
                            cols.RelativeColumn(1.8f);
                        });

                        AddSpecRow(t, "Mẫu xe", model.Name, "Mã xe", model.Code);
                        AddSpecRow(t, "Phiên bản", model.Variant ?? "Tiêu chuẩn", "Đời xe", model.ModelYear?.ToString() ?? "—");
                        AddSpecRow(t, "Nhiên liệu", model.FuelType ?? "—", "Số chỗ ngồi", model.Seats.HasValue ? $"{model.Seats} chỗ" : "—");
                        AddSpecRow(t, "Phân khúc", model.Segment ?? "—", "Màu sắc", model.Color ?? "Đa dạng");
                        AddSpecRow(t, "Bảo hành", $"{model.WarrantyMonths} tháng", "Giá niêm yết (gồm VAT)", FormatVnd(listPrice), highlightRight: true);
                    });

                    col.Item().PaddingTop(4).Text("2. DỰ TOÁN CHI PHÍ LĂN BÁNH VN 2026 THEO KHU VỰC (ĐVT: VNĐ)").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(2.4f);
                            cols.RelativeColumn(1.4f);
                            cols.RelativeColumn(1.4f);
                            cols.RelativeColumn(1.4f);
                        });

                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Khoản mục chi phí");
                            HeaderCell(h.Cell(), "Hà Nội", right: true);
                            HeaderCell(h.Cell(), "TP.HCM", right: true);
                            HeaderCell(h.Cell(), "Tỉnh KV II", right: true);
                        });

                        AddQuoteCostRow(t, "Giá xe niêm yết (đã gồm VAT 10%)", FormatVnd(listPrice), FormatVnd(listPrice), FormatVnd(listPrice));
                        AddQuoteCostRow(t, "  • Trong đó thuế GTGT (10%/1.10)", FormatVnd(hn.ExtractedVat), FormatVnd(hcm.ExtractedVat), FormatVnd(prov.ExtractedVat));
                        var regLabel = hn.IsElectricBev
                            ? "Lệ phí trước bạ (0% xe điện BEV theo NĐ 51/2025)"
                            : "Lệ phí trước bạ (HN 12% · TP.HCM & Tỉnh 10%)";
                        AddQuoteCostRow(t, regLabel, FormatVnd(hn.RegistrationFee), FormatVnd(hcm.RegistrationFee), FormatVnd(prov.RegistrationFee));
                        AddQuoteCostRow(t, "Phí cấp biển số đăng ký mới (TT 60/2023)", FormatVnd(hn.PlateFee), FormatVnd(hcm.PlateFee), FormatVnd(prov.PlateFee));
                        AddQuoteCostRow(t, "Phí đăng kiểm lưu hành", FormatVnd(hn.InspectionFee), FormatVnd(hcm.InspectionFee), FormatVnd(prov.InspectionFee));
                        AddQuoteCostRow(t, "Phí bảo trì đường bộ (12 tháng)", FormatVnd(hn.RoadFee), FormatVnd(hcm.RoadFee), FormatVnd(prov.RoadFee));
                        AddQuoteCostRow(t, "Bảo hiểm TNDS bắt buộc (1 năm)", FormatVnd(hn.TndsFee), FormatVnd(hcm.TndsFee), FormatVnd(prov.TndsFee));

                        TotalCell(t.Cell(), "TỔNG CHI PHÍ LĂN BÁNH DỰ KIẾN");
                        TotalCell(t.Cell(), FormatVnd(hn.TotalRollingPayable), right: true);
                        TotalCell(t.Cell(), FormatVnd(hcm.TotalRollingPayable), right: true);
                        TotalCell(t.Cell(), FormatVnd(prov.TotalRollingPayable), right: true);
                    });

                    col.Item().Background(TealLightHex).Border(0.75f).BorderColor(TealHex).Padding(10).Column(note =>
                    {
                        note.Spacing(3);
                        note.Item().Text("Ghi chú & Điều kiện áp dụng:").Bold().FontColor(TealHex);
                        note.Item().Text("• Giá xe niêm yết đã bao gồm thuế GTGT 10%, không tính chồng VAT.");
                        note.Item().Text("• Xe điện chạy pin (BEV) được miễn 0% LPTB theo NĐ 10/2022 & NĐ 51/2025/NĐ-CP.");
                        note.Item().Text("• Báo giá có hiệu lực trong vòng 15 ngày kể từ ngày phát hành.");
                    });

                    col.Item().PaddingTop(14).Row(r =>
                    {
                        r.RelativeItem().AlignCenter().Column(s =>
                        {
                            s.Item().AlignCenter().Text("XÁC NHẬN CỦA KHÁCH HÀNG").Bold();
                            s.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").FontSize(8.5f).FontColor(MutedHex);
                            s.Item().Height(52);
                            s.Item().AlignCenter().Text("..............................................").FontColor(MutedHex);
                        });
                        r.RelativeItem().AlignCenter().Column(s =>
                        {
                            s.Item().AlignCenter().Text("TƯ VẤN BÁN HÀNG").Bold();
                            s.Item().AlignCenter().Text("(Ký, ghi rõ họ tên & đóng dấu Showroom)").FontSize(8.5f).FontColor(MutedHex);
                            s.Item().Height(52);
                            s.Item().AlignCenter().Text("..............................................").FontColor(MutedHex);
                        });
                    });
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();

        var safeCode = SanitizeFilePart(model.Code);
        return (bytes, $"bao-gia-lan-banh-{safeCode}.pdf");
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

        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9.5f).FontColor("#1E293B"));

                page.Header().Element(c => ComposeDocumentHeader(
                    c,
                    "MINISHOWROOM — PHIẾU ĐỀ NGHỊ CHỐT DEAL & ĐẶT CỌC",
                    $"Mã hồ sơ: {deal.Code}  |  Trạng thái: {statusText}  |  Ngày lập: {deal.CreatedAt:dd/MM/yyyy}"));

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Text("1. THÔNG TIN KHÁCH HÀNG & XE ĐẶT MUA").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.2f);
                            cols.RelativeColumn(1.8f);
                            cols.RelativeColumn(1.2f);
                            cols.RelativeColumn(1.8f);
                        });

                        AddSpecRow(t, "Khách hàng", customerName, "Số điện thoại", customerPhone);
                        AddSpecRow(t, "CCCD / CMND", customerIdNo, "Địa chỉ", customerAddress);
                        AddSpecRow(t, "Mẫu xe", deal.Model?.Name ?? "—", "Phiên bản", deal.Model?.Variant ?? "Tiêu chuẩn");
                        AddSpecRow(t, "Mã xe / Màu", $"{deal.Model?.Code ?? "—"} · {deal.Color ?? deal.Model?.Color ?? "—"}", "Tư vấn bán hàng", deal.SalesPerson ?? deal.Lead?.SalesPerson ?? "—");
                        AddSpecRow(t, "Số VIN", deal.Vin ?? "Chờ gán xe", "Số khung / máy", $"{deal.ChassisNo ?? "—"} / {deal.EngineNo ?? "—"}");
                        AddSpecRow(t, "Ngày hẹn giao", deal.ExpectedDelivery?.ToString("dd/MM/yyyy") ?? "Theo thỏa thuận", "Biển số", deal.LicensePlate ?? "Chưa đăng ký");
                    });

                    col.Item().PaddingTop(4).Text("2. CHI TIẾT GIÁ TRỊ HỢP ĐỒNG & THANH TOÁN (ĐVT: VNĐ)").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(3f);
                            cols.RelativeColumn(1.5f);
                        });

                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Hạng mục tài chính");
                            HeaderCell(h.Cell(), "Số tiền (VNĐ)", right: true);
                        });

                        AddDealMoneyRow(t, deal.IsPriceVatInclusive ? "Giá xe theo báo giá (đã gồm VAT 10%)" : "Giá xe chưa VAT", FormatVnd(deal.Price));
                        AddDealMoneyRow(t, "Chiết khấu / Khuyến mãi", deal.Discount > 0 ? $"- {FormatVnd(deal.Discount)}" : FormatVnd(0));
                        AddDealMoneyRow(t, "Giá xe sau chiết khấu", FormatVnd(deal.FinalPrice), bold: true);
                        AddDealMoneyRow(t, deal.IsPriceVatInclusive ? "  • Thuế GTGT đã bao gồm trong giá xe (10%/1.10)" : "Thuế GTGT (VAT +10%)", FormatVnd(deal.VatAmount));
                        AddDealMoneyRow(t, "Lệ phí trước bạ", FormatVnd(deal.RegistrationFee));
                        AddDealMoneyRow(t, "Phí cấp biển số", FormatVnd(deal.PlateFee));
                        AddDealMoneyRow(t, "Bảo hiểm & phí lưu hành", FormatVnd(deal.InsuranceAmount));
                        AddDealMoneyRow(t, "Phụ kiện & dịch vụ kèm theo", FormatVnd(deal.AccessoriesAmount));

                        TotalCell(t.Cell(), "TỔNG GIÁ TRỊ THANH TOÁN (LĂN BÁNH)");
                        TotalCell(t.Cell(), FormatVnd(deal.TotalPayable), right: true);

                        AddDealMoneyRow(t, $"Hình thức thanh toán: {payMethodText}" +
                            (deal.PaymentMethod == PayMethod.Installment && !string.IsNullOrWhiteSpace(deal.BankName) ? $" ({deal.BankName})" : ""),
                            deal.PaymentMethod == PayMethod.Installment ? $"Vay: {FormatVnd(deal.LoanAmount)}" : "Thanh toán trực tiếp");
                        AddDealMoneyRow(t, "Số tiền đặt cọc giữ xe", FormatVnd(deal.DepositAmount), bold: true);
                        AddDealMoneyRow(t, "Số tiền còn lại phải thanh toán", FormatVnd(deal.Remaining), bold: true, highlight: true);
                    });

                    col.Item().Background(TealLightHex).Border(0.75f).BorderColor(TealHex).Padding(10).Column(note =>
                    {
                        note.Spacing(3);
                        note.Item().Text("Điều khoản xác nhận đặt cọc:").Bold().FontColor(TealHex);
                        note.Item().Text("• Bên Mua xác nhận đặt mua xe đúng thông số, màu sắc, giá bán và các khoản phí liệt kê tại mục 1 & 2.");
                        note.Item().Text("• Tiền đặt cọc được khấu trừ trực tiếp vào tổng giá trị thanh toán khi ký Hợp đồng mua bán chính thức và nhận xe.");
                        note.Item().Text("• Mọi thay đổi về phụ kiện hoặc phương thức thanh toán cần được hai bên xác nhận bằng văn bản.");
                    });

                    col.Item().PaddingTop(14).Row(r =>
                    {
                        r.RelativeItem().AlignCenter().Column(s =>
                        {
                            s.Item().AlignCenter().Text("KHÁCH HÀNG ĐẶT CỌC").Bold();
                            s.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").FontSize(8.5f).FontColor(MutedHex);
                            s.Item().Height(50);
                            s.Item().AlignCenter().Text(customerName).FontSize(8.5f);
                        });
                        r.RelativeItem().AlignCenter().Column(s =>
                        {
                            s.Item().AlignCenter().Text("TƯ VẤN BÁN HÀNG").Bold();
                            s.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").FontSize(8.5f).FontColor(MutedHex);
                            s.Item().Height(50);
                            s.Item().AlignCenter().Text(deal.SalesPerson ?? deal.Lead?.SalesPerson ?? "........................").FontSize(8.5f);
                        });
                        r.RelativeItem().AlignCenter().Column(s =>
                        {
                            s.Item().AlignCenter().Text("QUẢN LÝ SHOWROOM").Bold();
                            s.Item().AlignCenter().Text("(Ký duyệt & đóng dấu)").FontSize(8.5f).FontColor(MutedHex);
                            s.Item().Height(50);
                            s.Item().AlignCenter().Text("........................").FontSize(8.5f).FontColor(MutedHex);
                        });
                    });
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();

        var safeCode = SanitizeFilePart(deal.Code);
        return (bytes, $"phieu-chot-deal-{safeCode}.pdf");
    }

    public async Task<byte[]> BuildShowroomSummaryPdfAsync(CancellationToken ct = default)
    {
        var models = await db.Models.AsNoTracking().OrderBy(m => m.Name).ToListAsync(ct);
        var leadsCount = await db.Leads.AsNoTracking().CountAsync(ct);
        var testDrivesCount = await db.TestDrives.AsNoTracking().CountAsync(ct);
        var deals = await db.Deals.AsNoTracking().Include(d => d.Model).Include(d => d.Lead).OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
        var totalDealValue = deals.Where(d => d.Status != DealStatus.Cancelled).Sum(d => d.TotalPayable);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9.5f).FontColor("#1E293B"));

                page.Header().Element(c => ComposeDocumentHeader(
                    c,
                    "MINISHOWROOM — BÁO CÁO TỔNG HỢP SHOWROOM Ô TÔ",
                    $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}  |  Mẫu xe: {models.Count}  |  Khách hàng: {leadsCount}  |  Lịch lái thử: {testDrivesCount}"));

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Text($"1. DANH MỤC MẪU XE ĐANG KINH DOANH ({models.Count} mẫu)").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.0f);
                            cols.RelativeColumn(2.2f);
                            cols.RelativeColumn(1.2f);
                            cols.RelativeColumn(1.4f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Mã xe");
                            HeaderCell(h.Cell(), "Tên mẫu xe");
                            HeaderCell(h.Cell(), "Nhiên liệu");
                            HeaderCell(h.Cell(), "Giá niêm yết", right: true);
                        });

                        if (models.Count == 0)
                        {
                            t.Cell().ColumnSpan(4).Border(0.5f).BorderColor(BorderHex).Padding(6).Text("Chưa có dữ liệu mẫu xe.").FontColor(MutedHex);
                        }
                        else
                        {
                            foreach (var m in models)
                            {
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(m.Code).Bold();
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text($"{m.Name} {m.Variant}".Trim());
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(m.FuelType ?? "—");
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(FormatVnd(m.ListPrice));
                            }
                        }
                    });

                    col.Item().PaddingTop(4).Text($"2. TOÀN BỘ THƯƠNG VỤ ({deals.Count} hồ sơ · Tổng giá trị hiệu lực: {FormatVnd(totalDealValue)})").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.1f);
                            cols.RelativeColumn(1.6f);
                            cols.RelativeColumn(1.4f);
                            cols.RelativeColumn(1.1f);
                            cols.RelativeColumn(1.3f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Mã Deal");
                            HeaderCell(h.Cell(), "Khách hàng");
                            HeaderCell(h.Cell(), "Mẫu xe");
                            HeaderCell(h.Cell(), "Trạng thái");
                            HeaderCell(h.Cell(), "Giá chốt", right: true);
                        });

                        if (deals.Count == 0)
                        {
                            t.Cell().ColumnSpan(5).Border(0.5f).BorderColor(BorderHex).Padding(6).Text("Chưa có thương vụ nào.").FontColor(MutedHex);
                        }
                        else
                        {
                            foreach (var d in deals)
                            {
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(d.Code).Bold();
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(!string.IsNullOrWhiteSpace(d.BuyerName) ? d.BuyerName : d.Lead?.Name ?? "—");
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(d.Model?.Name ?? "—");
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(Ui.Deal(d.Status).text);
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(FormatVnd(d.TotalPayable));
                            }
                        }
                    });
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();
    }

    // ───────────────────────── Conversion Funnel BI Exports ─────────────────────────
    public async Task<byte[]> BuildConversionFunnelWorkbookAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null, CancellationToken ct = default)
    {
        var report = await showroomSvc.GetConversionFunnelReportAsync(from, to, salesPerson);
        using var wb = new XLWorkbook();

        // Sheet 1: Tổng quan & Phễu 7 bước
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

        // Sheet 2: ROI Nguồn Lead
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

        // Sheet 3: Doanh thu & Rò rỉ Chiết khấu theo Mẫu xe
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

        // Sheet 4: Tiến độ Giao xe & PDI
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
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9f).FontColor("#1E293B"));

                page.Header().Element(c => ComposeDocumentHeader(
                    c,
                    "MINISHOWROOM — BÁO CÁO BI PHỄU CHUYỂN ĐỔI & HIỆU SUẤT",
                    $"Ngày xuất: {report.GeneratedAt:dd/MM/yyyy HH:mm}  |  Tổng Lead: {report.TotalLeads}  |  Win Rate: {report.WinRatePct}%  |  Chu kỳ TB: {report.AvgCycleDays} ngày"));

                page.Content().PaddingTop(10).Column(col =>
                {
                    col.Spacing(10);

                    // 1. KPI Tổng quan
                    col.Item().Text("1. CHỈ SỐ HIỆU SUẤT KINH DOANH (KPI)").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.5f); cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(1.5f); cols.RelativeColumn(1.5f);
                        });
                        AddSpecRow(t, "Tổng Lead / Đang theo", $"{report.TotalLeads} / {report.ActiveLeads}", "Giao xe / Mất & Hủy", $"{report.DeliveredCount} / {report.LostCount + report.CancelledCount}");
                        AddSpecRow(t, "Tỷ lệ chốt (Win Rate)", $"{report.WinRatePct}%", "Chu kỳ chốt TB", $"{report.AvgCycleDays} ngày");
                        AddSpecRow(t, "Doanh thu (sau CK)", FormatVnd(report.TotalGrossRevenue), "Tổng chiết khấu", $"{FormatVnd(report.TotalDiscount)} ({report.DiscountLeakagePct}%)");
                        AddSpecRow(t, "Lãi gộp ước tính", FormatVnd(report.EstimatedGrossMargin), "Biên lãi gộp (%)", $"{report.MarginPct}%", highlightRight: true);
                    });

                    // 2. Phễu 7 tầng
                    col.Item().Text("2. PHỄU CHUYỂN ĐỔI 7 GIAI ĐOẠN").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(2.2f); cols.RelativeColumn(1f);
                            cols.RelativeColumn(1f); cols.RelativeColumn(1.2f); cols.RelativeColumn(1.2f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Giai đoạn");
                            HeaderCell(h.Cell(), "Hiện tại", right: true);
                            HeaderCell(h.Cell(), "Lũy kế", right: true);
                            HeaderCell(h.Cell(), "CR bước trước", right: true);
                            HeaderCell(h.Cell(), "CR từ đầu", right: true);
                        });
                        foreach (var s in report.Stages)
                        {
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(s.StageName).Bold();
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(s.ExactCount.ToString());
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(s.ReachedCount.ToString());
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text($"{s.ConversionFromPrevPct}%");
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text($"{s.ConversionFromTopPct}%");
                        }
                    });

                    // 3. Hiệu quả Nguồn Lead (ROI)
                    col.Item().Text("3. HIỆU QUẢ NGUỒN LEAD (ROI)").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.6f); cols.RelativeColumn(0.8f); cols.RelativeColumn(0.8f);
                            cols.RelativeColumn(0.8f); cols.RelativeColumn(1.0f); cols.RelativeColumn(1.5f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Nguồn");
                            HeaderCell(h.Cell(), "Lead", right: true);
                            HeaderCell(h.Cell(), "Lái thử", right: true);
                            HeaderCell(h.Cell(), "Giao xe", right: true);
                            HeaderCell(h.Cell(), "Tỷ lệ chốt", right: true);
                            HeaderCell(h.Cell(), "Doanh thu", right: true);
                        });
                        foreach (var r in report.SourceRoi)
                        {
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(r.SourceName).Bold();
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(r.LeadsCount.ToString());
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(r.TestDrivesCount.ToString());
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(r.DeliveredCount.ToString());
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text($"{r.ConversionRatePct}%");
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(FormatVnd(r.TotalRevenue));
                        }
                    });

                    // 4. Doanh thu & Chiết khấu theo Mẫu xe
                    col.Item().Text("4. DOANH THU, CHIẾT KHẤU & LÃI GỘP THEO MẪU XE").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.8f); cols.RelativeColumn(0.9f);
                            cols.RelativeColumn(1.3f); cols.RelativeColumn(1.0f);
                            cols.RelativeColumn(1.4f); cols.RelativeColumn(1.4f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Mẫu xe");
                            HeaderCell(h.Cell(), "HĐ (BG/Cọc/Giao)", right: true);
                            HeaderCell(h.Cell(), "Chiết khấu", right: true);
                            HeaderCell(h.Cell(), "% CK", right: true);
                            HeaderCell(h.Cell(), "Doanh thu thuần", right: true);
                            HeaderCell(h.Cell(), "Lãi gộp", right: true);
                        });
                        foreach (var m in report.ModelMetrics)
                        {
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(m.ModelName).Bold();
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text($"{m.UnitsQuoted}/{m.UnitsDeposited}/{m.UnitsDelivered}");
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(FormatVnd(m.TotalDiscount));
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text($"{m.DiscountLeakagePct}%");
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(FormatVnd(m.NetRevenue));
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(FormatVnd(m.EstimatedMargin));
                        }
                    });
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();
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

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9f).FontColor("#1E293B"));

                page.Header().Element(c => ComposeDocumentHeader(
                    c,
                    "MINISHOWROOM — BẢNG TÍNH LĂN BÁNH & TRẢ GÓP NGÂN HÀNG",
                    $"{modelTitle}  |  Tỉnh ĐK: {sim.Rolling.ProvinceName}  |  Ngân hàng: {sim.BankName} ({sim.AnnualInterestRate}%/năm · {sim.TermMonths} tháng)"));

                page.Content().PaddingTop(10).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Text("1. CHI TIẾT CHI PHÍ LĂN BÁNH & VỐN ĐỐI ỨNG").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols => { cols.RelativeColumn(3f); cols.RelativeColumn(1.5f); });
                        AddDealMoneyRow(t, "Giá xe niêm yết (đã gồm VAT 10%)", FormatVnd(sim.Rolling.ListPrice));
                        AddDealMoneyRow(t, "Chiết khấu", $"- {FormatVnd(sim.Rolling.Discount)}");
                        AddDealMoneyRow(t, "Giá bán sau CK (VAT tách 10%/1.10)", $"{FormatVnd(sim.Rolling.FinalPrice)} (VAT: {FormatVnd(sim.Rolling.ExtractedVat)})", bold: true);
                        AddDealMoneyRow(t, $"Lệ phí trước bạ ({sim.Rolling.RegistrationRate * 100:0.#}%)", FormatVnd(sim.Rolling.RegistrationFee));
                        AddDealMoneyRow(t, $"Phí cấp biển số ({sim.Rolling.FeeZone})", FormatVnd(sim.Rolling.PlateFee));
                        AddDealMoneyRow(t, "Đăng kiểm + Đường bộ + TNDS", FormatVnd(sim.Rolling.InspectionFee + sim.Rolling.RoadFee + sim.Rolling.TndsFee));
                        AddDealMoneyRow(t, "Bảo hiểm vật chất + Phụ kiện", FormatVnd(sim.Rolling.PhysicalInsuranceFee + sim.Rolling.AccessoriesAmount));
                        TotalCell(t.Cell(), "TỔNG CHI PHÍ LĂN BÁNH");
                        TotalCell(t.Cell(), FormatVnd(sim.Rolling.TotalRollingPayable), right: true);
                        AddDealMoneyRow(t, $"Trả trước tiền xe ({sim.DownPaymentPercent}%)", FormatVnd(sim.DownPaymentAmount));
                        AddDealMoneyRow(t, "Số tiền vay ngân hàng", FormatVnd(sim.LoanAmount), bold: true);
                        AddDealMoneyRow(t, "Tổng tiền cần chuẩn bị ban đầu (Trả trước + Phí ĐK)", FormatVnd(sim.InitialCashRequired), bold: true, highlight: true);
                        AddDealMoneyRow(t, "Trả tháng đầu (Dư nợ giảm dần) / Trả đều (Annuity)", $"{FormatVnd(sim.FirstMonthReducingPayment)} / {FormatVnd(sim.MonthlyAnnuityPayment)}");
                        AddDealMoneyRow(t, "Tổng lãi phải trả (Giảm dần / Trả đều)", $"{FormatVnd(sim.TotalInterestReducing)} / {FormatVnd(sim.TotalInterestAnnuity)}");
                    });

                    col.Item().Text($"2. LỊCH TRẢ NỢ CHI TIẾT THEO DƯ NỢ GIẢM DẦN ({sim.TermMonths} KỲ)").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(0.6f); cols.RelativeColumn(1.4f); cols.RelativeColumn(1.2f);
                            cols.RelativeColumn(1.2f); cols.RelativeColumn(1.3f); cols.RelativeColumn(1.4f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Kỳ");
                            HeaderCell(h.Cell(), "Dư nợ đầu", right: true);
                            HeaderCell(h.Cell(), "Gốc", right: true);
                            HeaderCell(h.Cell(), "Lãi", right: true);
                            HeaderCell(h.Cell(), "Tổng trả", right: true);
                            HeaderCell(h.Cell(), "Dư nợ cuối", right: true);
                        });
                        foreach (var row in sim.ReducingSchedule)
                        {
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(4).Text(row.Month.ToString());
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(4).AlignRight().Text(FormatVnd(row.OpeningBalance));
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(4).AlignRight().Text(FormatVnd(row.PrincipalPayment));
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(4).AlignRight().Text(FormatVnd(row.InterestPayment));
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(4).AlignRight().Text(FormatVnd(row.TotalPayment)).Bold();
                            t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(4).AlignRight().Text(FormatVnd(row.ClosingBalance));
                        }
                    });
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();
    }

    // ───────────────────────── Excel Builders ─────────────────────────

    private static void BuildModelsSheet(IXLWorksheet ws, List<VehicleModel> models)
    {
        var headers = new[]
        {
            "Mã xe", "Tên mẫu xe", "Phiên bản", "Đời xe", "Nhiên liệu", "Số chỗ",
            "Phân khúc", "Màu sắc", "Giá niêm yết (VNĐ)", "Bảo hành (tháng)", "Trạng thái"
        };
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
            ws.Cell(r, 9).Value = m.ListPrice;
            ws.Cell(r, 9).Style.NumberFormat.Format = "#,##0";
            ws.Cell(r, 10).Value = m.WarrantyMonths;
            ws.Cell(r, 11).Value = m.IsActive ? "Đang kinh doanh" : "Ngừng bán";
        }

        SetColumnWidths(ws, 14, 24, 22, 10, 14, 10, 14, 16, 20, 18, 18);
    }

    private static void BuildLeadsSheet(IXLWorksheet ws, List<Lead> leads)
    {
        var headers = new[]
        {
            "Mã KH", "Họ tên", "SĐT", "Email", "CCCD", "Địa chỉ",
            "Nguồn", "Xe quan tâm", "Giai đoạn", "Phễu 7 bước", "NV Tư vấn", "Ghi chú", "Ngày tạo"
        };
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
        var headers = new[]
        {
            "ID", "Mã KH", "Khách hàng", "SĐT", "Mẫu xe", "Thời gian hẹn", "Trạng thái", "GPLX", "Ghi chú"
        };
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
            if (d.ExpectedDelivery.HasValue)
            {
                ws.Cell(r, 24).Value = d.ExpectedDelivery.Value;
                ws.Cell(r, 24).Style.DateFormat.Format = "dd/MM/yyyy";
            }
            if (d.DeliveredAt.HasValue)
            {
                ws.Cell(r, 25).Value = d.DeliveredAt.Value;
                ws.Cell(r, 25).Style.DateFormat.Format = "dd/MM/yyyy";
            }
        }

        SetColumnWidths(ws,
            14, 14, 24, 15, 22, 16,
            18, 16, 16, 16, 16, 16,
            16, 20, 18, 18, 16,
            18, 18, 20, 15, 16,
            14, 14, 14);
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

    // ───────────────────────── PDF Helpers ─────────────────────────

    private static void ComposeDocumentHeader(IContainer container, string title, string subtitle)
    {
        container.Column(col =>
        {
            col.Item().Background(TealHex).PaddingVertical(12).PaddingHorizontal(14).Column(inner =>
            {
                inner.Item().Text(title).Bold().FontSize(13.5f).FontColor("#FFFFFF");
                inner.Item().PaddingTop(3).Text(subtitle).FontSize(9f).FontColor("#CCFBF1");
            });
        });
    }

    private static void ComposeFooter(IContainer container)
    {
        container.BorderTop(0.5f).BorderColor(BorderHex).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text("MiniShowroom — Hệ thống quản lý bán hàng ô tô").FontSize(8.5f).FontColor(MutedHex);
            row.RelativeItem().AlignRight().Text(text =>
            {
                text.DefaultTextStyle(s => s.FontSize(8.5f).FontColor(MutedHex));
                text.Span("Trang ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        });
    }

    private static void HeaderCell(IContainer cell, string text, bool right = false)
    {
        var c = cell.Background(TealHex).Border(0.5f).BorderColor(TealHex).PaddingVertical(6).PaddingHorizontal(8);
        if (right) c.AlignRight().Text(text).Bold().FontColor("#FFFFFF");
        else c.Text(text).Bold().FontColor("#FFFFFF");
    }

    private static void TotalCell(IContainer cell, string text, bool right = false)
    {
        var c = cell.Background(TealLightHex).Border(0.75f).BorderColor(TealHex).PaddingVertical(7).PaddingHorizontal(8);
        if (right) c.AlignRight().Text(text).Bold().FontColor(TealHex).FontSize(10f);
        else c.Text(text).Bold().FontColor(TealHex).FontSize(10f);
    }

    private static void AddSpecRow(TableDescriptor t, string k1, string v1, string k2, string v2, bool highlightRight = false)
    {
        t.Cell().Background("#F8FAFC").Border(0.5f).BorderColor(BorderHex).Padding(6).Text(k1).FontColor(MutedHex);
        t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(6).Text(v1).Bold();
        t.Cell().Background("#F8FAFC").Border(0.5f).BorderColor(BorderHex).Padding(6).Text(k2).FontColor(MutedHex);
        var c4 = t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(6);
        if (highlightRight) c4.Text(v2).Bold().FontColor(TealHex);
        else c4.Text(v2).Bold();
    }

    private static void AddQuoteCostRow(TableDescriptor t, string label, string hn, string hcm, string prov)
    {
        t.Cell().Border(0.5f).BorderColor(BorderHex).PaddingVertical(5).PaddingHorizontal(8).Text(label);
        t.Cell().Border(0.5f).BorderColor(BorderHex).PaddingVertical(5).PaddingHorizontal(8).AlignRight().Text(hn);
        t.Cell().Border(0.5f).BorderColor(BorderHex).PaddingVertical(5).PaddingHorizontal(8).AlignRight().Text(hcm);
        t.Cell().Border(0.5f).BorderColor(BorderHex).PaddingVertical(5).PaddingHorizontal(8).AlignRight().Text(prov);
    }

    private static void AddDealMoneyRow(TableDescriptor t, string label, string value, bool bold = false, bool highlight = false)
    {
        var left = t.Cell().Border(0.5f).BorderColor(BorderHex).PaddingVertical(5).PaddingHorizontal(8);
        var right = t.Cell().Border(0.5f).BorderColor(BorderHex).PaddingVertical(5).PaddingHorizontal(8).AlignRight();

        if (bold) left.Text(label).Bold();
        else left.Text(label);

        if (highlight) right.Text(value).Bold().FontColor("#B45309");
        else if (bold) right.Text(value).Bold();
        else right.Text(value);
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
}
