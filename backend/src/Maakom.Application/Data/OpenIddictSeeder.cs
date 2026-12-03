using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using Volo.Abp.DependencyInjection;
using OIC = OpenIddict.Abstractions.OpenIddictConstants;

namespace Maakom.Data;

/// <summary>
/// OpenID Connect clients. Browser and mobile clients are public clients using authorization code + PKCE.
/// The password-grant client exists only for automated tests and scripts in the demonstration/testing environments.
/// </summary>
public class OpenIddictSeeder : ITransientDependency
{
    public const string ApiScope = "Maakom";
    public const string PortalClient = "Maakom_Portal";
    public const string CitizenClient = "Maakom_Citizen";
    public const string SwaggerClient = "Maakom_Swagger";
    public const string TestClient = "Maakom_E2E";

    private readonly IOpenIddictApplicationManager _apps;
    private readonly IOpenIddictScopeManager _scopes;
    private readonly IConfiguration _configuration;
    private readonly MaakomOptions _options;

    public OpenIddictSeeder(IOpenIddictApplicationManager apps, IOpenIddictScopeManager scopes, IConfiguration configuration, IOptions<MaakomOptions> options)
    {
        _apps = apps;
        _scopes = scopes;
        _configuration = configuration;
        _options = options.Value;
    }

    public async Task SeedAsync()
    {
        if (await _scopes.FindByNameAsync(ApiScope) is null)
        {
            await _scopes.CreateAsync(new OpenIddictScopeDescriptor { Name = ApiScope, DisplayName = "MA'AKOM API", Resources = { ApiScope } });
        }

        var baseUrl = _options.PublicBaseUrl.TrimEnd('/');
        var extraOrigins = (_configuration["OpenIddict:ExtraOrigins"] ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(o => o.TrimEnd('/')).ToList();
        var origins = new[] { baseUrl }.Concat(extraOrigins).Distinct().ToList();

        await UpsertPublicClientAsync(PortalClient, "MA'AKOM Administrative Portals",
            origins.SelectMany(o => new[] { $"{o}/portal/", $"{o}/portal/auth/callback", $"{o}/" }).ToList(),
            origins.SelectMany(o => new[] { $"{o}/portal/", $"{o}/" }).ToList());

        var mobileRedirect = _configuration["OpenIddict:MobileRedirectUri"] ?? "sa.maakom.demo://callback";
        await UpsertPublicClientAsync(CitizenClient, "MA'AKOM Citizen App",
            origins.SelectMany(o => new[] { $"{o}/citizen/auth.html", $"{o}/citizen/" }).Append(mobileRedirect).ToList(),
            origins.Select(o => $"{o}/citizen/").Append(mobileRedirect).ToList());

        await UpsertPublicClientAsync(SwaggerClient, "MA'AKOM Swagger UI",
            origins.Select(o => $"{o}/swagger/oauth2-redirect.html").ToList(), new List<string>());

        // Confidential client with the password grant: automated tests, health scripts and load tests only.
        var testSecret = _configuration["OpenIddict:TestClientSecret"];
        if (_options.DemoMode && !string.IsNullOrWhiteSpace(testSecret))
        {
            var descriptor = new OpenIddictApplicationDescriptor
            {
                ClientId = TestClient,
                ClientSecret = testSecret,
                ClientType = OIC.ClientTypes.Confidential,
                ConsentType = OIC.ConsentTypes.Implicit,
                DisplayName = "MA'AKOM automated tests (demo only)"
            };
            descriptor.Permissions.UnionWith(new[]
            {
                OIC.Permissions.Endpoints.Token, OIC.Permissions.GrantTypes.Password, OIC.Permissions.GrantTypes.RefreshToken,
                OIC.Permissions.Scopes.Email, OIC.Permissions.Scopes.Profile, OIC.Permissions.Scopes.Roles, OIC.Permissions.Prefixes.Scope + ApiScope,
                OIC.Permissions.Prefixes.Scope + "offline_access"
            });
            var existing = await _apps.FindByClientIdAsync(TestClient);
            if (existing is null) await _apps.CreateAsync(descriptor);
            else await _apps.UpdateAsync(existing, descriptor);
        }
    }

    private async Task UpsertPublicClientAsync(string clientId, string displayName, List<string> redirectUris, List<string> postLogoutUris)
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientType = OIC.ClientTypes.Public,
            ConsentType = OIC.ConsentTypes.Implicit,
            DisplayName = displayName
        };
        foreach (var uri in redirectUris.Distinct()) descriptor.RedirectUris.Add(new Uri(uri));
        foreach (var uri in postLogoutUris.Distinct()) descriptor.PostLogoutRedirectUris.Add(new Uri(uri));
        descriptor.Permissions.UnionWith(new[]
        {
            OIC.Permissions.Endpoints.Authorization, OIC.Permissions.Endpoints.Token, OIC.Permissions.Endpoints.EndSession, OIC.Permissions.Endpoints.Revocation,
            OIC.Permissions.GrantTypes.AuthorizationCode, OIC.Permissions.GrantTypes.RefreshToken, OIC.Permissions.ResponseTypes.Code,
            OIC.Permissions.Scopes.Email, OIC.Permissions.Scopes.Profile, OIC.Permissions.Scopes.Roles, OIC.Permissions.Prefixes.Scope + ApiScope,
            OIC.Permissions.Prefixes.Scope + "offline_access"
        });
        descriptor.Requirements.Add(OIC.Requirements.Features.ProofKeyForCodeExchange);
        descriptor.Settings[OIC.Settings.TokenLifetimes.AccessToken] = TimeSpan.FromMinutes(60).ToString("c", CultureInfo.InvariantCulture);

        var existing = await _apps.FindByClientIdAsync(clientId);
        if (existing is null) await _apps.CreateAsync(descriptor);
        else await _apps.UpdateAsync(existing, descriptor);
    }
}
