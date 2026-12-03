using System.Globalization;
using System.Reflection;
using Maakom.Branding;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace Maakom.Documents;

/// <summary>Embedded IBM Plex Sans (SIL OFL) font resolver for PDFsharp – no system fonts required in containers.</summary>
public sealed class EmbeddedFontResolver : IFontResolver
{
    private static readonly Lazy<byte[]> Regular = new(() => Load("IBMPlexSans-Regular.ttf"));
    private static readonly Lazy<byte[]> Bold = new(() => Load("IBMPlexSans-Bold.ttf"));
    private static readonly object Sync = new();
    private static bool _registered;

    public static void EnsureRegistered()
    {
        lock (Sync)
        {
            if (_registered) return;
            if (GlobalFontSettings.FontResolver is null) GlobalFontSettings.FontResolver = new EmbeddedFontResolver();
            _registered = true;
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
        new(isBold ? "plex-bold" : "plex-regular");

    public byte[]? GetFont(string faceName) => faceName == "plex-bold" ? Bold.Value : Regular.Value;

    private static byte[] Load(string file)
    {
        var asm = Assembly.GetExecutingAssembly();
        var name = asm.GetManifestResourceNames().First(n => n.EndsWith(file, StringComparison.OrdinalIgnoreCase));
        using var s = asm.GetManifestResourceStream(name)!;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }
}

/// <summary>Minimal page-flow helper for A4 reports in the deployment's brand (header band, colours, wordmark).</summary>
public sealed class PdfWriter : IDisposable
{
    private readonly BrandProfile _brand;
    private readonly XColor Primary;
    private readonly XColor Secondary;
    private readonly XColor Emergency;
    private readonly XColor Muted;
    private readonly XColor Surface;

    private readonly PdfDocument _doc = new();
    private readonly string _watermark;
    private readonly string _footer;
    private PdfPage _page = default!;
    private XGraphics _gfx = default!;
    public double Y { get; private set; }
    public const double Margin = 48;

    public PdfWriter(BrandProfile brand, string title, string watermark, string footer)
    {
        EmbeddedFontResolver.EnsureRegistered();
        _brand = brand;
        Primary = Hex(brand.Primary);
        Secondary = Hex(brand.Accent);
        Emergency = Hex(brand.EmergencyStrong);
        Muted = Hex(brand.Muted);
        Surface = Hex(brand.Surface);
        _doc.Info.Title = title;
        _doc.Info.Author = $"{brand.NameEn} demonstration platform";
        _watermark = watermark;
        _footer = footer;
        NewPage();
    }

    public double Width => _page.Width.Point;

    public void NewPage()
    {
        _gfx?.Dispose();
        _page = _doc.AddPage();
        _page.Size = PdfSharp.PageSize.A4;
        _gfx = XGraphics.FromPdfPage(_page);
        DrawWatermark();
        // Header band
        _gfx.DrawRectangle(new XSolidBrush(Primary), 0, 0, _page.Width.Point, 64);
        var x = Margin;
        if (_brand.Id == MaakomBrands.Maakum)
        {
            DrawMaakumMark(Margin, 14, 36);
            x += 46;
        }
        var nameFont = new XFont("Plex", 20, XFontStyleEx.Bold);
        _gfx.DrawString(_brand.NameEn, nameFont, XBrushes.White, x, 40);
        var nameWidth = Math.Max(_gfx.MeasureString(_brand.NameEn, nameFont).Width, 108);
        _gfx.DrawString(_brand.TaglineEn, new XFont("Plex", 9, XFontStyleEx.Regular), XBrushes.White, x + nameWidth + 12, 38);
        _gfx.DrawString("DEMONSTRATION", new XFont("Plex", 9, XFontStyleEx.Bold), new XSolidBrush(XColor.FromArgb(0xC4, 0x85, 0x20)), _page.Width.Point - Margin - 90, 38);
        _gfx.DrawString(_footer, new XFont("Plex", 7, XFontStyleEx.Regular), new XSolidBrush(Muted), Margin, _page.Height.Point - 24);
        Y = 96;
    }

    /// <summary>Reversed MA'AKUM mark (white arc, Beacon dot) in a square of <paramref name="size"/> points at (x, y).</summary>
    private void DrawMaakumMark(double x, double y, double size)
    {
        var k = size / 100.0;
        var pen = new XPen(XColors.White, 11 * k) { LineCap = XLineCap.Round };
        // Arc: radius 34 around (61, 50), from 70° (bottom right) clockwise through the left for 220°.
        _gfx.DrawArc(pen, x + (61 - 34) * k, y + (50 - 34) * k, 68 * k, 68 * k, 70, 220);
        _gfx.DrawEllipse(new XSolidBrush(Hex(MaakomBrands.MaakumProfile.Emergency)), x + (61 - 13) * k, y + (50 - 13) * k, 26 * k, 26 * k);
    }

    private static XColor Hex(string hex)
    {
        var v = int.Parse(hex.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return XColor.FromArgb((v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
    }

    private void DrawWatermark()
    {
        var state = _gfx.Save();
        _gfx.TranslateTransform(_page.Width.Point / 2, _page.Height.Point / 2);
        _gfx.RotateTransform(-35);
        var font = new XFont("Plex", 34, XFontStyleEx.Bold);
        var brush = new XSolidBrush(XColor.FromArgb(48, Emergency));
        var size = _gfx.MeasureString(_watermark, font);
        _gfx.DrawString(_watermark, font, brush, -size.Width / 2, 0);
        _gfx.Restore(state);
    }

    private void Ensure(double height)
    {
        if (Y + height > _page.Height.Point - 48) NewPage();
    }

    public void Title(string text, XColor? color = null)
    {
        Ensure(30);
        _gfx.DrawString(text, new XFont("Plex", 16, XFontStyleEx.Bold), new XSolidBrush(color ?? Primary), Margin, Y);
        Y += 26;
    }

    public void Banner(string text)
    {
        Ensure(30);
        _gfx.DrawRectangle(new XSolidBrush(Emergency), Margin, Y - 14, Width - 2 * Margin, 24);
        _gfx.DrawString(text, new XFont("Plex", 11, XFontStyleEx.Bold), XBrushes.White, Margin + 10, Y + 3);
        Y += 26;
    }

    public void Heading(string text)
    {
        Ensure(26);
        Y += 6;
        _gfx.DrawString(text, new XFont("Plex", 11, XFontStyleEx.Bold), new XSolidBrush(Secondary), Margin, Y);
        _gfx.DrawLine(new XPen(Secondary, 0.6), Margin, Y + 4, Width - Margin, Y + 4);
        Y += 18;
    }

    public void Field(string label, string? value)
    {
        foreach (var line in Wrap(value ?? "—", 62))
        {
            Ensure(16);
            if (label.Length > 0) _gfx.DrawString(label, new XFont("Plex", 9, XFontStyleEx.Regular), new XSolidBrush(Muted), Margin, Y);
            _gfx.DrawString(line, new XFont("Plex", 10, XFontStyleEx.Bold), XBrushes.Black, Margin + 170, Y);
            label = "";
            Y += 15;
        }
    }

    public void Paragraph(string text, double size = 9)
    {
        foreach (var line in Wrap(text, 105))
        {
            Ensure(14);
            _gfx.DrawString(line, new XFont("Plex", size, XFontStyleEx.Regular), XBrushes.Black, Margin, Y);
            Y += size + 4;
        }
        Y += 4;
    }

    public void Row(IReadOnlyList<string> cells, IReadOnlyList<double> widths, bool header = false)
    {
        Ensure(16);
        var x = Margin;
        var font = new XFont("Plex", 8, header ? XFontStyleEx.Bold : XFontStyleEx.Regular);
        if (header) _gfx.DrawRectangle(new XSolidBrush(Surface), Margin, Y - 10, Width - 2 * Margin, 14);
        for (var i = 0; i < cells.Count; i++)
        {
            var text = cells[i];
            var maxChars = (int)(widths[i] / 4.6);
            if (text.Length > maxChars) text = text[..Math.Max(1, maxChars - 1)] + "…";
            _gfx.DrawString(text, font, XBrushes.Black, x + 2, Y);
            x += widths[i];
        }
        Y += 14;
    }

    public byte[] ToBytes()
    {
        _gfx.Dispose();
        using var ms = new MemoryStream();
        _doc.Save(ms, false);
        return ms.ToArray();
    }

    public void Dispose()
    {
        _gfx?.Dispose();
        _doc.Dispose();
    }

    private static IEnumerable<string> Wrap(string text, int width)
    {
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' '))
            {
                if ((line + " " + word).Trim().Length > width)
                {
                    if (line.Length > 0) yield return line;
                    line = word;
                }
                else line = (line + " " + word).Trim();
            }
            yield return line;
        }
    }
}
