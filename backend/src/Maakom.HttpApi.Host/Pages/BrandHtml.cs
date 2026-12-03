using Maakom.Branding;
using Microsoft.AspNetCore.Html;

namespace Maakom.Pages;

/// <summary>Logo markup of the active brand for the server-rendered pages (sign-in, evaluation landing).</summary>
public static class BrandHtml
{
    /// <summary>Arc of the MA'AKUM mark (viewBox 100×100): radius 34 around (61, 50), open to the right, round caps.</summary>
    public const string MarkArcPath = "M72.63 18.05A34 34 0 1 0 72.63 81.95";

    /// <param name="large">Hero size.</param>
    /// <param name="onDark">Reversed variant (white arc, Beacon dot) for Midnight backgrounds.</param>
    public static IHtmlContent Mark(BrandProfile brand, bool large = false, bool onDark = false)
    {
        var size = large ? " big" : "";
        if (brand.Id == MaakomBrands.Classic)
            return new HtmlString($"<div class=\"brand-mark{size}\" aria-hidden=\"true\">م</div>");
        var arc = onDark ? "#FFFFFF" : "#0E1B3D";
        var dot = onDark ? "#FF5A4E" : "#2F6BFF";
        return new HtmlString(
            $"<svg class=\"brand-logo{size}\" data-testid=\"brand-logo\" viewBox=\"0 0 100 100\" aria-hidden=\"true\" focusable=\"false\">" +
            $"<path d=\"{MarkArcPath}\" fill=\"none\" stroke=\"{arc}\" stroke-width=\"11\" stroke-linecap=\"round\"/>" +
            $"<circle cx=\"61\" cy=\"50\" r=\"13\" fill=\"{dot}\"/></svg>");
    }
}
