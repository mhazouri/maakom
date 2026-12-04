using Maakom.Citizens;
using Maakom.Data;
using Maakom.Integrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Identity.AspNetCore;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Maakom.Pages.Account;

/// <summary>
/// MA'AKOM sign-in page used by the OpenID Connect authorization endpoint. Two methods:
/// (1) username + password, (2) national identity verification through the identity-provider abstraction
/// (a simulated Nafath-style flow in the demo; a real integration would plug in behind IIdentityVerificationProvider).
/// </summary>
[EnableRateLimiting("auth")]
public class LoginModel : PageModel
{
    private readonly AbpSignInManager _signIn;
    private readonly IdentityUserManager _users;
    private readonly IIdentityVerificationProvider _identity;
    private readonly IExternalSystemSimulator _simulator;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IUnitOfWorkManager _uow;
    private readonly IClock _clock;
    private readonly MaakomOptions _options;
    private readonly IdentitySeeder _demoAccounts;
    private readonly ILogger<LoginModel> _logger;

    public LoginModel(AbpSignInManager signIn, IdentityUserManager users, IIdentityVerificationProvider identity, IExternalSystemSimulator simulator,
        IRepository<Citizen, Guid> citizens, IUnitOfWorkManager uow, IClock clock, IOptions<MaakomOptions> options, IdentitySeeder demoAccounts,
        ILogger<LoginModel> logger)
    {
        _signIn = signIn;
        _users = users;
        _identity = identity;
        _simulator = simulator;
        _citizens = citizens;
        _uow = uow;
        _clock = clock;
        _options = options.Value;
        _demoAccounts = demoAccounts;
        _logger = logger;
    }

    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty(SupportsGet = true)] public string Lang { get; set; } = "";
    [BindProperty] public string? UserName { get; set; }
    [BindProperty] public string? Password { get; set; }
    [BindProperty] public string? NationalId { get; set; }
    [BindProperty] public string? TransactionId { get; set; }
    public string? DisplayCode { get; set; }
    public string? Error { get; set; }
    public string Mode { get; set; } = "password";
    public bool DemoMode => _options.DemoMode;

    /// <summary>
    /// Demonstration mode only (null otherwise): the shared password of the seeded synthetic accounts, also shown on the landing
    /// page. Null as well when <c>Maakom:ShowDemoPassword</c> is off (internet-facing deployment: evaluators receive it separately).
    /// </summary>
    public string? DemoPassword => _options.VisibleDemoCredential(_demoAccounts.DemoPassword);
    public IReadOnlyList<DemoCitizenAccount> DemoCitizens => _options.DemoMode ? DemoDataSeeder.CitizenAccounts : [];
    public IReadOnlyList<DemoAccount> DemoStaff => _options.DemoMode ? IdentitySeeder.StaffAccounts : [];
    public bool IsCitizenClient => ReturnUrl?.Contains("client_id=Maakom_Citizen", StringComparison.OrdinalIgnoreCase) == true;

    public void OnGet()
    {
        ResolveLanguage();
        if (IsCitizenClient) Mode = "nafath";
    }

    public async Task<IActionResult> OnPostPasswordAsync()
    {
        ResolveLanguage();
        if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password))
        {
            Error = T("Enter your username and password.", "أدخل اسم المستخدم وكلمة المرور.");
            return Page();
        }
        var result = await _signIn.PasswordSignInAsync(UserName.Trim(), Password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded) return SafeRedirect();
        Error = result.IsLockedOut
            ? T("Account temporarily locked after repeated failures. Try again in 5 minutes.", "تم قفل الحساب مؤقتاً بعد محاولات فاشلة متكررة. حاول بعد 5 دقائق.")
            : T("Invalid username or password.", "اسم المستخدم أو كلمة المرور غير صحيحة.");
        _logger.LogWarning("Failed sign-in attempt (locked: {Locked})", result.IsLockedOut);
        return Page();
    }

    public async Task<IActionResult> OnPostNafathStartAsync()
    {
        ResolveLanguage();
        Mode = "nafath";
        if (string.IsNullOrWhiteSpace(NationalId) || NationalId.Length != 10 || !NationalId.All(char.IsDigit))
        {
            Error = T("Enter a valid 10-digit national ID.", "أدخل رقم هوية وطنية صحيح من 10 أرقام.");
            return Page();
        }
        var result = await _identity.StartAsync(NationalId, new IntegrationContext(Guid.NewGuid().ToString("N"), HttpContext.TraceIdentifier));
        if (!result.IsSuccess)
        {
            Error = T("The identity verification service is unavailable. Use username and password.", "خدمة التحقق من الهوية غير متاحة. استخدم اسم المستخدم وكلمة المرور.");
            return Page();
        }
        TransactionId = result.Value!.TransactionId;
        DisplayCode = result.Value.DisplayCode;
        return Page();
    }

    /// <summary>Demo only: simulates the citizen approving the request in the (simulated) Nafath app, then completes sign-in.</summary>
    public async Task<IActionResult> OnPostNafathApproveAsync()
    {
        ResolveLanguage();
        Mode = "nafath";
        if (!_options.DemoMode || string.IsNullOrWhiteSpace(TransactionId)) return BadRequest();
        await _simulator.ApproveIdentityAsync(TransactionId);
        return await CompleteNafathAsync();
    }

    public async Task<IActionResult> OnPostNafathCheckAsync()
    {
        ResolveLanguage();
        Mode = "nafath";
        if (string.IsNullOrWhiteSpace(TransactionId)) return Page();
        return await CompleteNafathAsync();
    }

    private async Task<IActionResult> CompleteNafathAsync()
    {
        var status = await _identity.GetStatusAsync(TransactionId!, new IntegrationContext(Guid.NewGuid().ToString("N"), HttpContext.TraceIdentifier));
        if (!status.IsSuccess || status.Value!.State != IdentityVerificationState.Approved)
        {
            Error = T("Verification not yet approved.", "لم تتم الموافقة على التحقق بعد.");
            return Page();
        }

        using var uow = _uow.Begin(requiresNew: true, isTransactional: true);
        var citizen = await _citizens.FirstOrDefaultAsync(c => c.NationalId == status.Value.NationalId);
        if (citizen?.UserId is null)
        {
            Error = T($"No {_options.GetBrand().NameEn} account is registered for this national ID (demo accounts: see the evaluation page).",
                "لا يوجد حساب معكم مسجل لرقم الهوية هذا (الحسابات التجريبية في صفحة التقييم).");
            return Page();
        }
        var user = await _users.GetByIdAsync(citizen.UserId.Value);
        citizen.MarkIdentityVerified(_identity.ProviderName, _clock.Now);
        await _citizens.UpdateAsync(citizen);
        await uow.CompleteAsync();
        await _signIn.SignInAsync(user, isPersistent: false);
        return SafeRedirect();
    }

    private IActionResult SafeRedirect()
    {
        // Only local URLs (the authorization endpoint) are accepted – no open redirects.
        if (!string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl)) return LocalRedirect(ReturnUrl);
        return Redirect("/");
    }

    private void ResolveLanguage()
    {
        if (Lang is not ("ar" or "en"))
        {
            var ui = HttpUtility(ReturnUrl, "ui_locales");
            Lang = ui?.StartsWith("en") == true ? "en" : ui?.StartsWith("ar") == true ? "ar" : (IsCitizenClient ? "ar" : "en");
        }
        ViewData["Lang"] = Lang;
    }

    private static string? HttpUtility(string? url, string key)
    {
        if (string.IsNullOrEmpty(url)) return null;
        var q = url.IndexOf('?');
        if (q < 0) return null;
        var parsed = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url[q..]);
        return parsed.TryGetValue(key, out var v) ? v.ToString() : null;
    }

    public string T(string en, string ar) => Lang == "ar" ? ar : en;
}
