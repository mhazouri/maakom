namespace Maakom.Branding;

/// <summary>Active visual brand of the deployment (public, read before sign-in by the portal and the citizen app).</summary>
public class BrandingDto
{
    /// <summary>Brand id: <c>maakum</c> or <c>classic</c>.</summary>
    public string Brand { get; set; } = MaakomBrands.Default;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string TaglineEn { get; set; } = default!;
    public string TaglineAr { get; set; } = default!;
    /// <summary>Brand ids this release can render.</summary>
    public List<string> Available { get; set; } = new();
}
