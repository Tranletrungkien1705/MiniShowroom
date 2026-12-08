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
}

public sealed class ShowroomExportService(AppDbContext db) : IShowroomExportService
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
        var isEv = string.Equals(model.FuelType, "Điện", StringComparison.OrdinalIgnoreCase);

        // Dự toán lệ phí trước bạ: 12% tại Hà Nội, 10% tại TP.HCM & Tỉnh (xe điện giữ ghi chú ưu đãi hoặc hiển thị khung chuẩn 10%-12%).
        var regRateHn = isEv ? 0m : 0.12m;
        var regRateOther = isEv ? 0m : 0.10m;
        var regHn = Math.Round(listPrice * regRateHn, 0);
        var regHcm = Math.Round(listPrice * regRateOther, 0);
        var regProv = Math.Round(listPrice * regRateOther, 0);

        const decimal plateHn = 20_000_000m;
        const decimal plateHcm = 20_000_000m;
        const decimal plateProv = 1_000_000m;
        const decimal inspectionFee = 340_000m;
        const decimal roadFee = 1_560_000m;
        var tndsFee = (model.Seats ?? 5) >= 6 ? 873_400m : 480_700m;

        var totalHn = listPrice + regHn + plateHn + inspectionFee + roadFee + tndsFee;
        var totalHcm = listPrice + regHcm + plateHcm + inspectionFee + roadFee + tndsFee;
        var totalProv = listPrice + regProv + plateProv + inspectionFee + roadFee + tndsFee;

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

                    // Thông tin mẫu xe & thông số kỹ thuật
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
                        AddSpecRow(t, "Bảo hành", $"{model.WarrantyMonths} tháng", "Giá niêm yết", FormatVnd(listPrice), highlightRight: true);
                    });

                    // Bảng dự toán chi phí lăn bánh 3 khu vực
                    col.Item().PaddingTop(4).Text("2. DỰ TOÁN CHI PHÍ LĂN BÁNH THEO KHU VỰC (ĐVT: VNĐ)").Bold().FontSize(10.5f).FontColor(TealHex);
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
                            HeaderCell(h.Cell(), "Tỉnh khác", right: true);
                        });

                        AddQuoteCostRow(t, "Giá xe niêm yết (đã gồm VAT)", FormatVnd(listPrice), FormatVnd(listPrice), FormatVnd(listPrice));
                        var regLabel = isEv
                            ? "Lệ phí trước bạ (0% ưu đãi xe điện; khung chuẩn 10% - 12%)"
                            : "Lệ phí trước bạ (10% - 12%: HN 12%, TP.HCM & Tỉnh 10%)";
                        AddQuoteCostRow(t, regLabel, FormatVnd(regHn), FormatVnd(regHcm), FormatVnd(regProv));
                        AddQuoteCostRow(t, "Phí cấp biển số đăng ký mới", FormatVnd(plateHn), FormatVnd(plateHcm), FormatVnd(plateProv));
                        AddQuoteCostRow(t, "Phí đăng kiểm lưu hành", FormatVnd(inspectionFee), FormatVnd(inspectionFee), FormatVnd(inspectionFee));
                        AddQuoteCostRow(t, "Phí bảo trì đường bộ (12 tháng)", FormatVnd(roadFee), FormatVnd(roadFee), FormatVnd(roadFee));
                        AddQuoteCostRow(t, "Bảo hiểm TNDS bắt buộc (1 năm)", FormatVnd(tndsFee), FormatVnd(tndsFee), FormatVnd(tndsFee));

                        // Tổng lăn bánh
                        TotalCell(t.Cell(), "TỔNG CHI PHÍ LĂN BÁNH DỰ KIẾN");
                        TotalCell(t.Cell(), FormatVnd(totalHn), right: true);
                        TotalCell(t.Cell(), FormatVnd(totalHcm), right: true);
                        TotalCell(t.Cell(), FormatVnd(totalProv), right: true);
                    });

                    // Ghi chú
                    col.Item().Background(TealLightHex).Border(0.75f).BorderColor(TealHex).Padding(10).Column(note =>
                    {
                        note.Spacing(3);
                        note.Item().Text("Ghi chú & Điều kiện áp dụng:").Bold().FontColor(TealHex);
                        note.Item().Text("• Bảng dự toán trên mang tính tham khảo tại thời điểm xuất báo giá; chưa bao gồm bảo hiểm vật chất thân xe và phụ kiện tùy chọn.");
                        note.Item().Text("• Chính sách khuyến mãi, quà tặng phụ kiện và hỗ trợ lãi suất vay ngân hàng sẽ được áp dụng trực tiếp trên Hợp đồng đặt cọc.");
                        note.Item().Text("• Báo giá có hiệu lực trong vòng 15 ngày kể từ ngày phát hành.");
                    });

                    // Khung ký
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

                    // 1. Thông tin khách hàng & Xe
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

                    // 2. Chi tiết tài chính & đặt cọc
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

                        AddDealMoneyRow(t, "Giá xe theo báo giá", FormatVnd(deal.Price));
                        AddDealMoneyRow(t, "Chiết khấu / Khuyến mãi", deal.Discount > 0 ? $"- {FormatVnd(deal.Discount)}" : FormatVnd(0));
                        AddDealMoneyRow(t, "Giá xe sau chiết khấu", FormatVnd(deal.FinalPrice), bold: true);
                        AddDealMoneyRow(t, "Thuế GTGT (VAT)", FormatVnd(deal.VatAmount));
                        AddDealMoneyRow(t, "Lệ phí trước bạ", FormatVnd(deal.RegistrationFee));
                        AddDealMoneyRow(t, "Phí cấp biển số", FormatVnd(deal.PlateFee));
                        AddDealMoneyRow(t, "Bảo hiểm (TNDS / Vật chất)", FormatVnd(deal.InsuranceAmount));
                        AddDealMoneyRow(t, "Phụ kiện & dịch vụ kèm theo", FormatVnd(deal.AccessoriesAmount));

                        TotalCell(t.Cell(), "TỔNG GIÁ TRỊ THANH TOÁN (LĂN BÁNH)");
                        TotalCell(t.Cell(), FormatVnd(deal.TotalPayable), right: true);

                        AddDealMoneyRow(t, $"Hình thức thanh toán: {payMethodText}" +
                            (deal.PaymentMethod == PayMethod.Installment && !string.IsNullOrWhiteSpace(deal.BankName) ? $" ({deal.BankName})" : ""),
                            deal.PaymentMethod == PayMethod.Installment ? $"Vay: {FormatVnd(deal.LoanAmount)}" : "Thanh toán trực tiếp");
                        AddDealMoneyRow(t, "Số tiền đặt cọc giữ xe", FormatVnd(deal.DepositAmount), bold: true);
                        AddDealMoneyRow(t, "Số tiền còn lại phải thanh toán", FormatVnd(deal.Remaining), bold: true, highlight: true);
                    });

                    // 3. Cam kết
                    col.Item().Background(TealLightHex).Border(0.75f).BorderColor(TealHex).Padding(10).Column(note =>
                    {
                        note.Spacing(3);
                        note.Item().Text("Điều khoản xác nhận đặt cọc:").Bold().FontColor(TealHex);
                        note.Item().Text("• Bên Mua xác nhận đặt mua xe đúng thông số, màu sắc, giá bán và các khoản phí liệt kê tại mục 1 & 2.");
                        note.Item().Text("• Tiền đặt cọc được khấu trừ trực tiếp vào tổng giá trị thanh toán khi ký Hợp đồng mua bán chính thức và nhận xe.");
                        note.Item().Text("• Mọi thay đổi về phụ kiện hoặc phương thức thanh toán cần được hai bên xác nhận bằng văn bản.");
                    });

                    // 4. Khung ký 3 bên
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
        var deals = await db.Deals.AsNoTracking().Include(d => d.Model).Include(d => d.Lead).OrderByDescending(d => d.CreatedAt).Take(12).ToListAsync(ct);
        var totalDealValue = deals.Sum(d => d.TotalPayable);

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

                    col.Item().Text("1. DANH MỤC MẪU XE ĐANG KINH DOANH").Bold().FontSize(10.5f).FontColor(TealHex);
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
                            foreach (var m in models.Take(15))
                            {
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(m.Code).Bold();
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text($"{m.Name} {m.Variant}".Trim());
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(m.FuelType ?? "—");
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(FormatVnd(m.ListPrice));
                            }
                        }
                    });

                    col.Item().PaddingTop(4).Text($"2. THƯƠNG VỤ GẦN NHẤT ({deals.Count} hồ sơ · Tổng giá trị: {FormatVnd(totalDealValue)})").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.1f);
                            cols.RelativeColumn(1.8f);
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(1.3f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Mã Deal");
                            HeaderCell(h.Cell(), "Khách hàng");
                            HeaderCell(h.Cell(), "Mẫu xe");
                            HeaderCell(h.Cell(), "Giá chốt", right: true);
                        });

                        if (deals.Count == 0)
                        {
                            t.Cell().ColumnSpan(4).Border(0.5f).BorderColor(BorderHex).Padding(6).Text("Chưa có thương vụ nào.").FontColor(MutedHex);
                        }
                        else
                        {
                            foreach (var d in deals)
                            {
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(d.Code).Bold();
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(!string.IsNullOrWhiteSpace(d.BuyerName) ? d.BuyerName : d.Lead?.Name ?? "—");
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).Text(d.Model?.Name ?? "—");
                                t.Cell().Border(0.5f).BorderColor(BorderHex).Padding(5).AlignRight().Text(FormatVnd(d.TotalPayable));
                            }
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
            "Nguồn", "Xe quan tâm", "Giai đoạn", "NV Tư vấn", "Ghi chú", "Ngày tạo"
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
            ws.Cell(r, 10).Value = l.SalesPerson ?? "";
            ws.Cell(r, 11).Value = l.Note ?? "";
            ws.Cell(r, 12).Value = l.CreatedAt;
            ws.Cell(r, 12).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
        }

        SetColumnWidths(ws, 14, 24, 15, 24, 16, 28, 16, 22, 16, 16, 34, 18);
    }

    private static void BuildTestDrivesSheet(IXLWorksheet ws, List<TestDrive> testDrives)
    {
        var headers = new[]
        {
            "ID", "Mã KH", "Khách hàng", "SĐT", "Mẫu xe", "Thời gian hẹn", "Trạng thái", "Ghi chú"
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
            ws.Cell(r, 8).Value = td.Note ?? "";
        }

        SetColumnWidths(ws, 10, 14, 24, 15, 24, 20, 16, 36);
    }

    private static void BuildDealsSheet(IXLWorksheet ws, List<Deal> deals)
    {
        var headers = new[]
        {
            "Mã Deal", "Trạng thái", "Khách hàng", "SĐT", "Mẫu xe", "Màu xe",
            "Giá xe", "Chiết khấu", "VAT", "Trước bạ", "Phí biển số", "Bảo hiểm",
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
        {
            ws.Column(i + 1).Width = widths[i];
        }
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
