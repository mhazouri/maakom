using Microsoft.AspNetCore.Authorization;

namespace Maakom.Branding;

/// <summary><c>GET /api/app/branding</c> – the deployment's brand (configuration <c>Maakom:Brand</c> / <c>MAAKOM_BRAND</c>).</summary>
[AllowAnonymous]
public class BrandingAppService : MaakomAppService
{
    public Task<BrandingDto> GetAsync()
    {
        var b = Options.GetBrand();
        return Task.FromResult(new BrandingDto
        {
            Brand = b.Id, NameEn = b.NameEn, NameAr = b.NameAr, TaglineEn = b.TaglineEn, TaglineAr = b.TaglineAr,
            Available = MaakomBrands.All.Select(x => x.Id).ToList()
        });
    }
}
