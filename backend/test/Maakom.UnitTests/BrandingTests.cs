using System.Text;
using Maakom.Branding;
using Maakom.Documents;
using Shouldly;
using Xunit;

namespace Maakom.UnitTests;

public class BrandingTests
{
    [Theory]
    [InlineData(null, MaakomBrands.Maakum)]
    [InlineData("", MaakomBrands.Maakum)]
    [InlineData("maakum", MaakomBrands.Maakum)]
    [InlineData(" MAAKUM ", MaakomBrands.Maakum)]
    [InlineData("classic", MaakomBrands.Classic)]
    [InlineData("Classic", MaakomBrands.Classic)]
    [InlineData("unknown-brand", MaakomBrands.Maakum)]
    public void Configured_brand_resolves_case_insensitively_and_unknown_values_fall_back_to_the_default(string? configured, string expected)
    {
        MaakomBrands.Resolve(configured).Id.ShouldBe(expected);
        new MaakomOptions { Brand = configured! }.GetBrand().Id.ShouldBe(expected);
    }

    [Fact]
    public void Default_brand_is_maakum_and_both_brands_are_known()
    {
        new MaakomOptions().Brand.ShouldBe(MaakomBrands.Maakum);
        MaakomBrands.IsKnown("classic").ShouldBeTrue();
        MaakomBrands.IsKnown("maakum").ShouldBeTrue();
        MaakomBrands.IsKnown("other").ShouldBeFalse();
        MaakomBrands.All.Select(b => b.Id).ShouldBe(new[] { "maakum", "classic" });
    }

    [Fact]
    public void Maakum_brand_uses_the_brand_sheet_palette_and_wordmark()
    {
        var b = MaakomBrands.MaakumProfile;
        (b.NameEn, b.NameAr).ShouldBe(("MA'AKUM", "معكم"));
        (b.Primary, b.Accent, b.Emergency, b.Background, b.Surface).ShouldBe(("#0E1B3D", "#2F6BFF", "#FF5A4E", "#F7F1E8", "#E8EEF9"));
        MaakomBrands.ClassicProfile.NameEn.ShouldBe("MA'AKOM");
        MaakomBrands.ClassicProfile.Primary.ShouldBe("#124B3C");
    }

    [Theory]
    [InlineData(MaakomBrands.Maakum)]
    [InlineData(MaakomBrands.Classic)]
    public void Pdf_documents_render_in_either_brand(string brand)
    {
        var profile = MaakomBrands.Resolve(brand);
        using var pdf = new PdfWriter(profile, "Test", "DEMO", "footer");
        pdf.Title("Title");
        pdf.Banner("Banner");
        pdf.Heading("Heading");
        pdf.Row(["a", "b"], [100, 100], header: true);
        var bytes = pdf.ToBytes();
        Encoding.ASCII.GetString(bytes, 0, 5).ShouldBe("%PDF-");
        bytes.Length.ShouldBeGreaterThan(1000);
    }
}
