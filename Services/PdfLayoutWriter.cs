using PdfSharpCore;
using PdfSharpCore.Drawing;
using PdfSharpCore.Fonts;
using PdfSharpCore.Pdf;

namespace MiniShowroom.Services;

/// <summary>
/// Bộ dựng PDF thuần managed C# (PdfSharpCore 1.3.65, 0 MB native SkiaSharp) hỗ trợ Unicode tiếng Việt
/// qua DejaVu Sans trên Linux Docker và Arial/Segoe UI trên Windows — tối ưu cho Render 512 MB RAM.
/// </summary>
public sealed class PdfLayoutWriter : IDisposable
{
    private static readonly object FontLock = new();
    private static bool _fontResolverInitialized;
    public const string FontFamilyName = "DejaVu Sans";

    private static readonly XColor Teal = XColor.FromArgb(0x0F, 0x76, 0x6E);
    private static readonly XColor TealSoft = XColor.FromArgb(0xF0, 0xFD, 0xFA);
    private static readonly XColor Slate = XColor.FromArgb(0x47, 0x55, 0x69);
    private static readonly XColor Ink = XColor.FromArgb(0x0F, 0x17, 0x2A);
    private static readonly XColor Zebra = XColor.FromArgb(0xF8, 0xFA, 0xFC);
    private static readonly XColor Border = XColor.FromArgb(0xCB, 0xD5, 0xE1);
    private static readonly XColor WarnBg = XColor.FromArgb(0xFF, 0xFB, 0xEB);
    private static readonly XColor WarnInk = XColor.FromArgb(0xB4, 0x53, 0x09);

    private readonly PdfDocument _doc;
    private readonly PageOrientation _orientation;
    private readonly string _topLabel;
    private readonly string _title;
    private readonly string _subtitle;
    private readonly IReadOnlyList<string> _metaRight;
    private readonly string _footerLeft;

    private const double Margin = 28;
    private const double FooterHeight = 22;

    private readonly List<PdfPage> _pages = [];
    private XGraphics? _gfx;
    private double _y;
    private double _pageWidth;
    private double _pageHeight;
    private double _contentWidth;
    private double _bottomLimit;

    private readonly XFont _fTop;
    private readonly XFont _fTitle;
    private readonly XFont _fSub;
    private readonly XFont _fMeta;
    private readonly XFont _fMetaBold;
    private readonly XFont _fSection;
    private readonly XFont _fKpiLabel;
    private readonly XFont _fKpiVal;
    private readonly XFont _fTh;
    private readonly XFont _fTd;
    private readonly XFont _fTdBold;
    private readonly XFont _fTdItalic;
    private readonly XFont _fBody;
    private readonly XFont _fBodyBold;
    private readonly XFont _fFooter;

    private readonly XBrush _bTeal = new XSolidBrush(Teal);
    private readonly XBrush _bTealSoft = new XSolidBrush(TealSoft);
    private readonly XBrush _bSlate = new XSolidBrush(Slate);
    private readonly XBrush _bInk = new XSolidBrush(Ink);
    private readonly XBrush _bWhite = XBrushes.White;
    private readonly XBrush _bZebra = new XSolidBrush(Zebra);
    private readonly XBrush _bWarnBg = new XSolidBrush(WarnBg);
    private readonly XBrush _bWarnInk = new XSolidBrush(WarnInk);
    private readonly XPen _pTeal = new XPen(Teal, 1.4);
    private readonly XPen _pBorder = new XPen(Border, 0.5);
    private readonly XPen _pBox = new XPen(Border, 0.8);

    public PdfLayoutWriter(
        string topLabel,
        string title,
        string subtitle,
        IReadOnlyList<string> metaRight,
        string footerLeft,
        bool landscape = false)
    {
        EnsureFontResolver();
        _doc = new PdfDocument();
        _doc.Info.Title = title;
        _doc.Info.Author = "MiniShowroom Enterprise";
        _orientation = landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
        _topLabel = topLabel;
        _title = title;
        _subtitle = subtitle;
        _metaRight = metaRight;
        _footerLeft = footerLeft;

        var opts = new XPdfFontOptions(PdfFontEncoding.Unicode);
        _fTop = new XFont(FontFamilyName, 8.2, XFontStyle.Bold, opts);
        _fTitle = new XFont(FontFamilyName, 13.0, XFontStyle.Bold, opts);
        _fSub = new XFont(FontFamilyName, 8.4, XFontStyle.Regular, opts);
        _fMeta = new XFont(FontFamilyName, 8.0, XFontStyle.Regular, opts);
        _fMetaBold = new XFont(FontFamilyName, 8.5, XFontStyle.Bold, opts);
        _fSection = new XFont(FontFamilyName, 10.0, XFontStyle.Bold, opts);
        _fKpiLabel = new XFont(FontFamilyName, 7.5, XFontStyle.Bold, opts);
        _fKpiVal = new XFont(FontFamilyName, 10.5, XFontStyle.Bold, opts);
        _fTh = new XFont(FontFamilyName, 7.8, XFontStyle.Bold, opts);
        _fTd = new XFont(FontFamilyName, 7.8, XFontStyle.Regular, opts);
        _fTdBold = new XFont(FontFamilyName, 7.8, XFontStyle.Bold, opts);
        _fTdItalic = new XFont(FontFamilyName, 7.8, XFontStyle.Italic, opts);
        _fBody = new XFont(FontFamilyName, 8.6, XFontStyle.Regular, opts);
        _fBodyBold = new XFont(FontFamilyName, 8.6, XFontStyle.Bold, opts);
        _fFooter = new XFont(FontFamilyName, 7.5, XFontStyle.Regular, opts);

        StartNewPage();
    }

    public static void EnsureFontResolver()
    {
        if (_fontResolverInitialized) return;
        lock (FontLock)
        {
            if (_fontResolverInitialized) return;
            try
            {
                // In PdfSharpCore 1.3.65+, merely reading GlobalFontSettings.FontResolver lazy-inits a default resolver
                // and throws InvalidOperationException on subsequent assignment. Assign directly inside try/catch.
                GlobalFontSettings.FontResolver = new MiniShowroomFontResolver();
            }
            catch (InvalidOperationException ex)
            {
                // FontResolver was already initialized earlier in the process.
                Console.Error.WriteLine($"[MiniShowroom] PdfLayoutWriter.EnsureFontResolver: {ex.Message}");
            }
            _fontResolverInitialized = true;
        }
    }

    private void StartNewPage()
    {
        _gfx?.Dispose();
        var page = _doc.AddPage();
        page.Size = PageSize.A4;
        page.Orientation = _orientation;
        _pages.Add(page);

        _pageWidth = page.Width.Point;
        _pageHeight = page.Height.Point;
        _contentWidth = _pageWidth - 2 * Margin;
        _bottomLimit = _pageHeight - Margin - FooterHeight;

        _gfx = XGraphics.FromPdfPage(page);
        DrawHeader();
    }

    private void DrawHeader()
    {
        var g = _gfx!;
        double y = Margin;
        double rightW = 195;
        double leftW = _contentWidth - rightW - 10;

        if (!string.IsNullOrWhiteSpace(_topLabel))
        {
            g.DrawString(_topLabel, _fTop, _bTeal, new XRect(Margin, y, leftW, 12), XStringFormats.TopLeft);
            y += 12;
        }

        foreach (var line in WrapText(g, _title, _fTitle, leftW, 2))
        {
            g.DrawString(line, _fTitle, _bTeal, new XRect(Margin, y, leftW, 16), XStringFormats.TopLeft);
            y += 15.5;
        }

        if (!string.IsNullOrWhiteSpace(_subtitle))
        {
            foreach (var line in WrapText(g, _subtitle, _fSub, leftW, 2))
            {
                g.DrawString(line, _fSub, _bSlate, new XRect(Margin, y, leftW, 12), XStringFormats.TopLeft);
                y += 11.5;
            }
        }

        double ry = Margin;
        for (int i = 0; i < _metaRight.Count; i++)
        {
            g.DrawString(_metaRight[i], i == 0 ? _fMetaBold : _fMeta, i == 0 ? _bInk : _bSlate,
                new XRect(Margin + _contentWidth - rightW, ry, rightW, 12), XStringFormats.TopRight);
            ry += 12;
        }

        var lineY = Math.Max(y, ry) + 5;
        g.DrawLine(_pTeal, Margin, lineY, Margin + _contentWidth, lineY);
        _y = lineY + 10;
    }

    private void EnsureSpace(double needed)
    {
        if (_y + needed > _bottomLimit) StartNewPage();
    }

    public void AddSectionHeading(string text)
    {
        EnsureSpace(22);
        _gfx!.DrawString(text, _fSection, _bTeal, new XRect(Margin, _y, _contentWidth, 14), XStringFormats.TopLeft);
        _y += 16.5;
    }

    public void AddSpacer(double pts = 6) => _y += pts;

    public void AddKpiRow(IReadOnlyList<(string Label, string Value)> cards)
    {
        if (cards.Count == 0) return;
        const double cardH = 38;
        EnsureSpace(cardH + 8);
        var g = _gfx!;
        double gap = 7;
        double w = (_contentWidth - gap * (cards.Count - 1)) / cards.Count;

        for (int i = 0; i < cards.Count; i++)
        {
            double x = Margin + i * (w + gap);
            g.DrawRectangle(_pBox, _bTealSoft, new XRect(x, _y, w, cardH));
            g.DrawString(Truncate(g, cards[i].Label, _fKpiLabel, w - 10), _fKpiLabel, _bSlate,
                new XRect(x + 6, _y + 5, w - 12, 11), XStringFormats.TopLeft);
            g.DrawString(Truncate(g, cards[i].Value, _fKpiVal, w - 10), _fKpiVal, _bInk,
                new XRect(x + 6, _y + 17, w - 12, 15), XStringFormats.TopLeft);
        }
        _y += cardH + 10;
    }

    public void AddKeyValueTable(IReadOnlyList<(string Label, string Value, bool Highlight)> rows)
    {
        if (rows.Count == 0) return;
        double kW = _contentWidth * 0.56;
        double vW = _contentWidth - kW;
        foreach (var row in rows)
        {
            EnsureSpace(19);
            var g = _gfx!;
            var bg = row.Highlight ? _bWarnBg : _bZebra;
            var valBrush = row.Highlight ? _bWarnInk : _bInk;
            var valFont = row.Highlight ? _fTdBold : _fTd;

            g.DrawRectangle(_pBorder, bg, new XRect(Margin, _y, kW, 18));
            g.DrawRectangle(_pBorder, bg, new XRect(Margin + kW, _y, vW, 18));
            g.DrawString(Truncate(g, row.Label, _fTd, kW - 10), _fTd, _bSlate, new XRect(Margin + 6, _y + 4, kW - 12, 12), XStringFormats.TopLeft);
            g.DrawString(Truncate(g, row.Value, valFont, vW - 10), valFont, valBrush, new XRect(Margin + kW + 5, _y + 4, vW - 11, 12), XStringFormats.TopRight);
            _y += 18;
        }
        _y += 8;
    }

    public void AddTwoColumnInfoBoxes(string leftTitle, IReadOnlyList<string> leftLines, string rightTitle, IReadOnlyList<string> rightLines)
    {
        double gap = 10;
        double boxW = (_contentWidth - gap) / 2;
        var g = _gfx!;
        var lWrap = leftLines.SelectMany(l => WrapText(g, l, _fBody, boxW - 14, 3)).ToList();
        var rWrap = rightLines.SelectMany(l => WrapText(g, l, _fBody, boxW - 14, 3)).ToList();
        int maxLines = Math.Max(lWrap.Count, rWrap.Count);
        double boxH = 22 + maxLines * 12.2 + 8;
        EnsureSpace(boxH + 8);
        g = _gfx!;

        void DrawBox(double x, string title, List<string> lines)
        {
            g.DrawRectangle(_pBox, _bZebra, new XRect(x, _y, boxW, boxH));
            g.DrawString(Truncate(g, title, _fBodyBold, boxW - 12), _fBodyBold, _bTeal, new XRect(x + 7, _y + 6, boxW - 14, 13), XStringFormats.TopLeft);
            double ty = _y + 21;
            foreach (var line in lines)
            {
                g.DrawString(line, _fBody, _bInk, new XRect(x + 7, ty, boxW - 14, 12), XStringFormats.TopLeft);
                ty += 12.2;
            }
        }

        DrawBox(Margin, leftTitle, lWrap);
        DrawBox(Margin + boxW + gap, rightTitle, rWrap);
        _y += boxH + 10;
    }

    public void AddInfoBox(IEnumerable<string> rawLines)
    {
        var g = _gfx!;
        var wrapped = rawLines.Where(x => !string.IsNullOrWhiteSpace(x))
            .SelectMany(l => WrapText(g, l, _fBody, _contentWidth - 16, 4))
            .ToList();
        if (wrapped.Count == 0) return;

        double h = wrapped.Count * 12.5 + 12;
        EnsureSpace(h + 8);
        g = _gfx!;
        g.DrawRectangle(_pBox, _bTealSoft, new XRect(Margin, _y, _contentWidth, h));
        double ty = _y + 6;
        foreach (var l in wrapped)
        {
            g.DrawString(l, _fBody, _bInk, new XRect(Margin + 8, ty, _contentWidth - 16, 12), XStringFormats.TopLeft);
            ty += 12.5;
        }
        _y += h + 10;
    }

    public void AddTable(
        IReadOnlyList<string> headers,
        float[] weights,
        IReadOnlyList<IReadOnlyList<string>> rows,
        bool[]? rightAlign = null,
        string emptyText = "Chưa có dữ liệu.")
    {
        if (headers.Count == 0) return;
        double totalW = weights.Take(headers.Count).Sum(w => Math.Max(0.2f, w));
        var colW = new double[headers.Count];
        for (int i = 0; i < headers.Count; i++)
            colW[i] = _contentWidth * Math.Max(0.2f, weights[i]) / totalW;

        void DrawHead()
        {
            var g = _gfx!;
            var wrapped = new List<List<string>>(headers.Count);
            int maxLines = 1;
            for (int c = 0; c < headers.Count; c++)
            {
                var lines = WrapText(g, headers[c], _fTh, Math.Max(14, colW[c] - 8), 2);
                wrapped.Add(lines);
                if (lines.Count > maxLines) maxLines = lines.Count;
            }
            double hRow = maxLines * 10.5 + 8;
            if (_y + hRow > _bottomLimit) StartNewPage();
            g = _gfx!;

            double x = Margin;
            for (int c = 0; c < headers.Count; c++)
            {
                var rect = new XRect(x, _y, colW[c], hRow);
                g.DrawRectangle(_bTeal, rect);
                g.DrawRectangle(_pBorder, rect);
                double ty = _y + 4;
                bool isR = rightAlign != null && c < rightAlign.Length && rightAlign[c];
                var fmt = isR ? XStringFormats.TopRight : XStringFormats.TopLeft;
                foreach (var l in wrapped[c])
                {
                    g.DrawString(l, _fTh, _bWhite, new XRect(x + 4, ty, Math.Max(10, colW[c] - 8), 11), fmt);
                    ty += 10.5;
                }
                x += colW[c];
            }
            _y += hRow;
        }

        DrawHead();

        if (rows.Count == 0)
        {
            EnsureSpace(22);
            var rect = new XRect(Margin, _y, _contentWidth, 21);
            _gfx!.DrawRectangle(_pBorder, _bZebra, rect);
            _gfx!.DrawString(emptyText, _fTdItalic, _bSlate, rect, XStringFormats.Center);
            _y += 26;
            return;
        }

        for (int r = 0; r < rows.Count; r++)
        {
            var g = _gfx!;
            var vals = rows[r];
            var cellLines = new List<List<string>>(headers.Count);
            int maxLines = 1;
            for (int c = 0; c < headers.Count; c++)
            {
                var text = c < vals.Count ? (vals[c] ?? "") : "";
                var lines = WrapText(g, text, _fTd, Math.Max(14, colW[c] - 8), 3);
                cellLines.Add(lines);
                if (lines.Count > maxLines) maxLines = lines.Count;
            }

            double rowH = maxLines * 10.2 + 7;
            if (_y + rowH > _bottomLimit)
            {
                StartNewPage();
                DrawHead();
                g = _gfx!;
            }

            double x = Margin;
            var bg = (r % 2 == 1) ? _bZebra : _bWhite;
            for (int c = 0; c < headers.Count; c++)
            {
                var rect = new XRect(x, _y, colW[c], rowH);
                g.DrawRectangle(bg, rect);
                g.DrawRectangle(_pBorder, rect);
                double ty = _y + 3.5;
                bool isR = rightAlign != null && c < rightAlign.Length && rightAlign[c];
                var fmt = isR ? XStringFormats.TopRight : XStringFormats.TopLeft;
                foreach (var l in cellLines[c])
                {
                    g.DrawString(l, _fTd, _bInk, new XRect(x + 4, ty, Math.Max(10, colW[c] - 8), 10.5), fmt);
                    ty += 10.2;
                }
                x += colW[c];
            }
            _y += rowH;
        }
        _y += 9;
    }

    public void AddSignatureRow(IReadOnlyList<(string Title, string Sub, string Name)> signers)
    {
        if (signers.Count == 0) return;
        EnsureSpace(80);
        var g = _gfx!;
        double gap = 12;
        double w = (_contentWidth - gap * (signers.Count - 1)) / signers.Count;
        for (int i = 0; i < signers.Count; i++)
        {
            double x = Margin + i * (w + gap);
            g.DrawRectangle(_pBorder, new XRect(x, _y, w, 72));
            g.DrawString(signers[i].Title, _fBodyBold, _bTeal, new XRect(x + 4, _y + 7, w - 8, 13), XStringFormats.TopCenter);
            g.DrawString(signers[i].Sub, _fMeta, _bSlate, new XRect(x + 4, _y + 20, w - 8, 11), XStringFormats.TopCenter);
            g.DrawString(signers[i].Name, _fBodyBold, _bInk, new XRect(x + 4, _y + 52, w - 8, 13), XStringFormats.TopCenter);
        }
        _y += 80;
    }

    public byte[] Build()
    {
        _gfx?.Dispose();
        _gfx = null;

        int total = _pages.Count;
        for (int i = 0; i < total; i++)
        {
            using var g = XGraphics.FromPdfPage(_pages[i]);
            double pw = _pages[i].Width.Point;
            double ph = _pages[i].Height.Point;
            double fy = ph - Margin - 12;
            g.DrawLine(_pBorder, Margin, fy - 4, pw - Margin, fy - 4);
            g.DrawString(_footerLeft, _fFooter, _bSlate, new XRect(Margin, fy, (pw - 2 * Margin) * 0.72, 12), XStringFormats.TopLeft);
            g.DrawString($"Trang {i + 1} / {total}", _fFooter, _bSlate, new XRect(Margin + (pw - 2 * Margin) * 0.72, fy, (pw - 2 * Margin) * 0.28, 12), XStringFormats.TopRight);
        }

        using var ms = new MemoryStream();
        _doc.Save(ms, false);
        return ms.ToArray();
    }

    public void Dispose()
    {
        _gfx?.Dispose();
        _doc.Dispose();
    }

    private static string Truncate(XGraphics g, string text, XFont font, double maxW)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (g.MeasureString(text, font).Width <= maxW) return text;
        int len = text.Length;
        while (len > 1 && g.MeasureString(text[..len] + "…", font).Width > maxW) len--;
        return len <= 1 ? text[..1] : text[..len] + "…";
    }

    private static List<string> WrapText(XGraphics g, string text, XFont font, double maxW, int maxLines)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) { result.Add(""); return result; }
        var clean = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (g.MeasureString(clean, font).Width <= maxW) { result.Add(clean); return result; }

        var words = clean.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var cur = "";
        foreach (var w in words)
        {
            var cand = cur.Length == 0 ? w : $"{cur} {w}";
            if (g.MeasureString(cand, font).Width <= maxW) cur = cand;
            else
            {
                if (cur.Length > 0)
                {
                    result.Add(cur);
                    if (result.Count >= maxLines)
                    {
                        result[^1] = Truncate(g, result[^1] + " " + w, font, maxW);
                        return result;
                    }
                    cur = g.MeasureString(w, font).Width <= maxW ? w : Truncate(g, w, font, maxW);
                }
                else
                {
                    result.Add(Truncate(g, w, font, maxW));
                    if (result.Count >= maxLines) return result;
                    cur = "";
                }
            }
        }
        if (cur.Length > 0 && result.Count < maxLines) result.Add(cur);
        return result.Count == 0 ? [""] : result;
    }

    private sealed class MiniShowroomFontResolver : IFontResolver
    {
        private readonly byte[] _regular;
        private readonly byte[] _bold;
        private readonly byte[] _italic;

        public string DefaultFontName => FontFamilyName;

        public MiniShowroomFontResolver()
        {
            _regular = LoadFirst(
                "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
                "/usr/share/fonts/dejavu/DejaVuSans.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
                @"C:\Windows\Fonts\arial.ttf",
                @"C:\Windows\Fonts\segoeui.ttf",
                @"C:\Windows\Fonts\tahoma.ttf")
                ?? throw new FileNotFoundException("Không tìm thấy font Unicode (DejaVu Sans / Arial) cho PdfSharpCore.");

            _bold = LoadFirst(
                "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
                "/usr/share/fonts/dejavu/DejaVuSans-Bold.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
                @"C:\Windows\Fonts\arialbd.ttf",
                @"C:\Windows\Fonts\segoeuib.ttf",
                @"C:\Windows\Fonts\tahomabd.ttf") ?? _regular;

            _italic = LoadFirst(
                "/usr/share/fonts/truetype/dejavu/DejaVuSans-Oblique.ttf",
                "/usr/share/fonts/dejavu/DejaVuSans-Oblique.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Italic.ttf",
                @"C:\Windows\Fonts\ariali.ttf",
                @"C:\Windows\Fonts\segoeuii.ttf") ?? _regular;
        }

        public byte[] GetFont(string faceName) => faceName switch
        {
            "sr#b" => _bold,
            "sr#i" => _italic,
            _ => _regular
        };

        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
            => isBold ? new FontResolverInfo("sr#b") : isItalic ? new FontResolverInfo("sr#i") : new FontResolverInfo("sr#r");

        private static byte[]? LoadFirst(params string[] paths)
        {
            foreach (var p in paths)
                if (File.Exists(p)) return File.ReadAllBytes(p);
            return null;
        }
    }
}
