using Maakom.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace Maakom.Pages;

/// <summary>Evaluation landing page – available only in demonstration mode (404 otherwise).</summary>
public class IndexModel : PageModel
{
    private readonly MaakomOptions _options;
    private readonly IdentitySeeder _identity;

    public IndexModel(IOptions<MaakomOptions> options, IdentitySeeder identity)
    {
        _options = options.Value;
        _identity = identity;
    }

    [BindProperty(SupportsGet = true)] public string Lang { get; set; } = "en";
    /// <summary>Null when <c>Maakom:ShowDemoPassword</c> is off (internet-facing deployment).</summary>
    public string? DemoPassword => _options.VisibleDemoCredential(_identity.DemoPassword);
    public string Version => _options.Version;

    public IActionResult OnGet()
    {
        if (!_options.DemoMode) return NotFound();
        if (Lang is not ("ar" or "en")) Lang = "en";
        ViewData["Lang"] = Lang;
        return Page();
    }

    public string T(string en, string ar) => Lang == "ar" ? ar : en;
}
