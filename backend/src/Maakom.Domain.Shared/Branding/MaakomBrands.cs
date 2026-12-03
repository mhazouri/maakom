namespace Maakom.Branding;

/// <summary>
/// Visual brands the platform can present. One brand is active per deployment (<c>Maakom:Brand</c>, environment
/// variable <c>MAAKOM_BRAND</c>); the API publishes it at <c>GET /api/app/branding</c> so the portal and the citizen app
/// follow the same switch. Colours are the brand anchors used by server-rendered pages and PDF documents; each client
/// keeps its full token set (see docs/product/BRANDING.md).
/// </summary>
public static class MaakomBrands
{
    /// <summary>New brand: Midnight / Horizon / Beacon / Sand / Mist, arc-and-dot logo, "MA'AKUM" wordmark.</summary>
    public const string Maakum = "maakum";

    /// <summary>Original brand of the demonstration: deep green palette, "م" monogram, "MA'AKOM" wordmark.</summary>
    public const string Classic = "classic";

    public const string Default = Maakum;

    public static readonly BrandProfile MaakumProfile = new(
        Maakum, "MA'AKUM", "معكم", "With you, wherever you are.", "معك أينما كنت",
        Primary: "#0E1B3D", Accent: "#2F6BFF", Action: "#2B63F2", Emergency: "#FF5A4E", EmergencyStrong: "#D2362C",
        Background: "#F7F1E8", Surface: "#E8EEF9", Muted: "#4F5B78");

    public static readonly BrandProfile ClassicProfile = new(
        Classic, "MA'AKOM", "معكم", "With you, wherever you are.", "معك أينما كنت",
        Primary: "#124B3C", Accent: "#17654F", Action: "#124B3C", Emergency: "#C52F35", EmergencyStrong: "#C52F35",
        Background: "#F5F7F6", Surface: "#E8EFEC", Muted: "#5B6763");

    public static IReadOnlyList<BrandProfile> All { get; } = [MaakumProfile, ClassicProfile];

    public static bool IsKnown(string? id) => Find(id) is not null;

    /// <summary>Resolves a configured brand id (case-insensitive); unknown or empty values fall back to <see cref="Default"/>.</summary>
    public static BrandProfile Resolve(string? id) => Find(id) ?? MaakumProfile;

    private static BrandProfile? Find(string? id)
    {
        var key = id?.Trim();
        return string.IsNullOrEmpty(key) ? null : All.FirstOrDefault(b => string.Equals(b.Id, key, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Brand identity and anchor colours (hex, #RRGGBB).</summary>
/// <param name="Primary">Structural colour: headers, document bands, headings.</param>
/// <param name="Accent">Brand accent (non-text accents, rules, logo dot).</param>
/// <param name="Action">Fill of primary buttons; meets WCAG AA (4.5:1) with white text.</param>
/// <param name="Emergency">SOS / critical colour.</param>
/// <param name="EmergencyStrong">Emergency variant that carries white text at AA contrast.</param>
public sealed record BrandProfile(
    string Id, string NameEn, string NameAr, string TaglineEn, string TaglineAr,
    string Primary, string Accent, string Action, string Emergency, string EmergencyStrong,
    string Background, string Surface, string Muted);
