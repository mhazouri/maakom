using System.Net;
using System.Threading.RateLimiting;
using Maakom.BackgroundWorkers;
using Maakom.EntityFrameworkCore;
using Maakom.Hosting;
using Maakom.Integrations.Mock;
using Medallion.Threading;
using Medallion.Threading.Redis;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.OpenApi;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using StackExchange.Redis;
using Volo.Abp;
using Volo.Abp.AspNetCore.ExceptionHandling;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc.AntiForgery;
using Volo.Abp.AspNetCore.Serilog;
using Volo.Abp.AspNetCore.SignalR;
using Volo.Abp.Auditing;
using Volo.Abp.Autofac;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.BlobStoring;
using Volo.Abp.BlobStoring.FileSystem;
using Volo.Abp.BlobStoring.Minio;
using Volo.Abp.Caching;
using Volo.Abp.Caching.StackExchangeRedis;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Identity.AspNetCore;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict;
using Volo.Abp.Swashbuckle;
using Volo.Abp.Timing;

namespace Maakom;

[DependsOn(
    typeof(MaakomApplicationModule),
    typeof(MaakomEntityFrameworkCoreModule),
    typeof(AbpAutofacModule),
    typeof(AbpAspNetCoreMvcModule),
    typeof(AbpAspNetCoreSerilogModule),
    typeof(AbpAspNetCoreSignalRModule),
    typeof(AbpSwashbuckleModule),
    typeof(AbpOpenIddictAspNetCoreModule),
    typeof(AbpIdentityAspNetCoreModule),
    typeof(AbpCachingStackExchangeRedisModule),
    typeof(AbpDistributedLockingModule),
    typeof(AbpBlobStoringMinioModule),
    typeof(AbpBlobStoringFileSystemModule)
)]
public class MaakomHttpApiHostModule : AbpModule
{
    public const string ApiPolicyScheme = "maakom";

    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        var publicUrl = configuration["Maakom:PublicBaseUrl"] ?? "http://localhost:8080";

        PreConfigure<OpenIddictBuilder>(builder =>
        {
            builder.AddValidation(options =>
            {
                options.AddAudiences(Data.OpenIddictSeeder.ApiScope);
                options.UseLocalServer();
                options.UseAspNetCore();
            });
        });

        // Persistent signing/encryption keys (generated once, stored on a volume) so tokens survive restarts.
        PreConfigure<AbpOpenIddictAspNetCoreOptions>(options => options.AddDevelopmentEncryptionAndSigningCertificate = false);
        PreConfigure<OpenIddictServerBuilder>(server =>
        {
            var (signing, encryption) = SigningCertificateStore.LoadOrCreate(configuration);
            server.AddSigningCertificate(signing);
            server.AddEncryptionCertificate(encryption);
            server.SetIssuer(new Uri(publicUrl.TrimEnd('/') + "/"));
            server.SetAccessTokenLifetime(TimeSpan.FromMinutes(60));
            server.SetRefreshTokenLifetime(TimeSpan.FromDays(7));
        });

        PreConfigure<ISignalRServerBuilder>(signalR =>
        {
            if (configuration.GetValue<bool>("Redis:IsEnabled") && !string.IsNullOrWhiteSpace(configuration["Redis:Configuration"]))
            {
                // Redis backplane: worker and API instances fan out real-time events to every connected client.
                signalR.AddStackExchangeRedis(configuration["Redis:Configuration"]!, o => o.Configuration.ChannelPrefix = RedisChannel.Literal("maakom-signalr"));
            }
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var services = context.Services;
        var configuration = services.GetConfiguration();
        var env = services.GetHostingEnvironment();

        Configure<AbpClockOptions>(o => o.Kind = DateTimeKind.Utc);
        Configure<Volo.Abp.AspNetCore.Mvc.Libs.AbpMvcLibsOptions>(o => o.CheckLibs = false); // pages use self-contained CSS/JS (no ABP MVC theme libs)
        Configure<AbpAspNetCoreMvcOptions>(o =>
        {
            o.ConventionalControllers.Create(typeof(MaakomApplicationModule).Assembly, c => c.RootPath = "app");
            // Inputs carrying files are bound from multipart/form-data.
            o.ConventionalControllers.FormBodyBindingIgnoredTypes.Add(typeof(Documents.UploadDocumentInput));
            o.ConventionalControllers.FormBodyBindingIgnoredTypes.Add(typeof(Communication.SendMediaMessageInput));
        });
        Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(o => o.Filters.Add<RemoteStreamResultFilter>());

        // Transport: TLS terminates at the reverse proxy in production; the local demo uses HTTP on localhost.
        Configure<OpenIddictServerAspNetCoreOptions>(o => o.DisableTransportSecurityRequirement = !configuration.GetValue("AuthServer:RequireHttps", false));
        services.ConfigureApplicationCookie(o =>
        {
            o.LoginPath = "/Account/Login";
            o.LogoutPath = "/connect/endsession";
            // The interactive login cookie is only sent to the OpenID Connect endpoints; APIs accept bearer tokens only.
            o.Cookie.Path = "/connect";
            o.Cookie.Name = "maakom.auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = configuration.GetValue("AuthServer:RequireHttps", false) ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            o.ExpireTimeSpan = TimeSpan.FromHours(8);
            o.SlidingExpiration = true;
            // Requests carrying a bearer token are authenticated by OpenIddict validation, not by the cookie.
            o.ForwardDefaultSelector = ctx =>
            {
                string? authorization = ctx.Request.Headers.Authorization;
                return !string.IsNullOrWhiteSpace(authorization) && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
                    : null;
            };
        });
        // APIs and the real-time hub authenticate and challenge with bearer tokens only (401/403 JSON, never a cookie or redirect);
        // the interactive sign-in cookie is used only by the OpenID Connect endpoints and the login page.
        services.AddAuthentication().AddPolicyScheme(ApiPolicyScheme, "MA'AKOM", o => o.ForwardDefaultSelector = ctx =>
            ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/signalr-hubs") || ctx.Request.Path.StartsWithSegments("/health")
                ? OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
                : Microsoft.AspNetCore.Identity.IdentityConstants.ApplicationScheme);
        services.PostConfigure<AuthenticationOptions>(o =>
        {
            o.DefaultScheme = ApiPolicyScheme;
            o.DefaultAuthenticateScheme = ApiPolicyScheme;
            o.DefaultChallengeScheme = ApiPolicyScheme;
            o.DefaultForbidScheme = ApiPolicyScheme;
        });
        services.Configure<Microsoft.AspNetCore.Identity.IdentityOptions>(o =>
        {
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            o.Password.RequiredLength = 10;
        });
        Configure<AbpAntiForgeryOptions>(o =>
        {
            o.AutoValidate = true;
            o.TokenCookie.Path = "/";
        });

        Configure<AbpAuditingOptions>(o =>
        {
            o.ApplicationName = "MA'AKOM";
            o.IsEnabledForGetRequests = false;
            o.HideErrors = true;
            o.EntityHistorySelectors.Clear(); // business audit trail is written explicitly (redacted)
        });

        Configure<AbpExceptionHttpStatusCodeOptions>(o =>
        {
            o.Map(MaakomErrorCodes.InvalidTransition, HttpStatusCode.Conflict);
            o.Map(MaakomErrorCodes.CaseNotActive, HttpStatusCode.Conflict);
            o.Map(MaakomErrorCodes.ExceptionalRequestPending, HttpStatusCode.Conflict);
            o.Map(MaakomErrorCodes.CoverageNotIneligible, HttpStatusCode.Conflict);
            o.Map(MaakomErrorCodes.InsurerNotAssigned, HttpStatusCode.Conflict);
            o.Map(MaakomErrorCodes.HospitalRequired, HttpStatusCode.Conflict);
            o.Map(MaakomErrorCodes.EvacuationPrerequisitesMissing, HttpStatusCode.Conflict);
            o.Map(MaakomErrorCodes.NotAuthorizedForCase, HttpStatusCode.Forbidden);
            o.Map(MaakomErrorCodes.CitizenProfileMissing, HttpStatusCode.Forbidden);
            o.Map(MaakomErrorCodes.ClinicalAuthorityRequired, HttpStatusCode.Forbidden);
            o.Map(MaakomErrorCodes.LocationSharingDisabled, HttpStatusCode.Forbidden);
            o.Map(MaakomErrorCodes.DemoModeOnly, HttpStatusCode.Forbidden);
            o.Map(MaakomErrorCodes.ValidationFailed, HttpStatusCode.BadRequest);
            o.Map(MaakomErrorCodes.FileRejected, HttpStatusCode.BadRequest);
            o.Map(MaakomErrorCodes.CurrencyMismatch, HttpStatusCode.BadRequest);
            o.Map(MaakomErrorCodes.GopNotFoundForCase, HttpStatusCode.NotFound);
            o.Map(MaakomErrorCodes.ReasonRequired, HttpStatusCode.BadRequest);
            o.Map(MaakomErrorCodes.WebhookSignatureInvalid, HttpStatusCode.Unauthorized);
        });
        Configure<AbpExceptionHandlingOptions>(o => o.SendExceptionsDetailsToClients = env.IsDevelopment());

        ConfigureSwagger(services, configuration);
        ConfigureCors(services, configuration);
        ConfigureStorage(services, configuration);
        ConfigureRedis(services, configuration, env);
        ConfigureRateLimiting(services);
        ConfigureObservability(services, configuration);

        // Enums travel as readable strings (e.g. "InProgress") in every API response; numeric input is still accepted.
        services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(o => o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        services.AddMaakomMockIntegrations(configuration);
        services.AddRazorPages();
        services.AddHttpContextAccessor();
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
            // Number of proxies in front of the API: 1 = the bundled nginx (local); 2 = a TLS front (Caddy / tunnel) + nginx,
            // so that the per-IP sign-in rate limit sees each visitor's address rather than the front's.
            o.ForwardLimit = Math.Clamp(configuration.GetValue("ForwardedHeaders:ForwardLimit", 1), 1, 5);
        });

        var health = services.AddHealthChecks()
            .AddNpgSql(configuration.GetConnectionString("Default")!, name: "postgresql", tags: ["ready"]);
        if (configuration.GetValue<bool>("Redis:IsEnabled")) health.AddRedis(configuration["Redis:Configuration"]!, name: "redis", tags: ["ready"]);
        health.AddCheck<BlobStorageHealthCheck>("object-storage", tags: ["ready"]);
        health.AddCheck<MockServicesHealthCheck>("integration-simulator", tags: ["simulator"]);
    }

    private static void ConfigureSwagger(IServiceCollection services, IConfiguration configuration)
    {
        var publicUrl = (configuration["Maakom:PublicBaseUrl"] ?? "http://localhost:8080").TrimEnd('/');
        services.AddAbpSwaggerGenWithOidc(publicUrl, new[] { Data.OpenIddictSeeder.ApiScope }, new[] { AbpSwaggerOidcFlows.AuthorizationCode }, null, options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "MA'AKOM API (demonstration)",
                Version = "v1",
                Description = "National medical emergency & evacuation platform – demonstration environment with synthetic data. " +
                              "Authorize with client 'Maakom_Swagger' (authorization code + PKCE)."
            });
            options.DocInclusionPredicate((_, _) => true);
            options.CustomSchemaIds(type => type.FullName);
        });
    }

    private static void ConfigureCors(IServiceCollection services, IConfiguration configuration)
    {
        var origins = (configuration["App:CorsOrigins"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(o => o.TrimEnd('/')).ToArray();
        services.AddCors(o => o.AddDefaultPolicy(p =>
        {
            if (origins.Length > 0) p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }));
    }

    private void ConfigureStorage(IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["BlobStoring:Provider"] ?? "FileSystem";
        Configure<AbpBlobStoringOptions>(options =>
        {
            options.Containers.ConfigureDefault(container =>
            {
                if (provider.Equals("Minio", StringComparison.OrdinalIgnoreCase))
                {
                    container.UseMinio(m =>
                    {
                        m.EndPoint = configuration["BlobStoring:Minio:EndPoint"] ?? "minio:9000";
                        m.AccessKey = configuration["BlobStoring:Minio:AccessKey"] ?? "";
                        m.SecretKey = configuration["BlobStoring:Minio:SecretKey"] ?? "";
                        m.BucketName = configuration["BlobStoring:Minio:BucketName"] ?? "maakom-documents";
                        m.WithSSL = configuration.GetValue("BlobStoring:Minio:WithSSL", false);
                        m.CreateBucketIfNotExists = true;
                    });
                }
                else
                {
                    container.UseFileSystem(fs => fs.BasePath = configuration["BlobStoring:FileSystem:BasePath"] ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "blobs"));
                }
            });
        });
    }

    private void ConfigureRedis(IServiceCollection services, IConfiguration configuration, IWebHostEnvironment env)
    {
        Configure<AbpDistributedCacheOptions>(o => o.KeyPrefix = "maakom:");
        var keysPath = configuration["Maakom:KeysPath"] ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "keys");
        Directory.CreateDirectory(keysPath);
        var dataProtection = services.AddDataProtection().SetApplicationName("maakom");
        if (configuration.GetValue<bool>("Redis:IsEnabled") && !string.IsNullOrWhiteSpace(configuration["Redis:Configuration"]))
        {
            var redis = ConnectionMultiplexer.Connect(configuration["Redis:Configuration"]!);
            services.AddSingleton<IConnectionMultiplexer>(redis);
            dataProtection.PersistKeysToStackExchangeRedis(redis, "maakom:data-protection-keys");
            services.AddSingleton<IDistributedLockProvider>(_ => new RedisDistributedSynchronizationProvider(redis.GetDatabase()));
        }
        else
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
            // Single-instance development / tests: in-process locks instead of Redis locks.
            services.Replace(ServiceDescriptor.Singleton<IAbpDistributedLock, LocalAbpDistributedLock>());
        }
    }

    private static void ConfigureRateLimiting(IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            static string Key(HttpContext ctx) => ctx.User.Identity?.IsAuthenticated == true
                ? "u:" + ctx.User.FindFirst("sub")?.Value
                : "ip:" + ctx.Connection.RemoteIpAddress;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                RateLimitPartition.GetFixedWindowLimiter(Key(ctx), _ => new FixedWindowRateLimiterOptions { PermitLimit = 1200, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter("ip:" + ctx.Connection.RemoteIpAddress,
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy("webhook", ctx => RateLimitPartition.GetFixedWindowLimiter("ip:" + ctx.Connection.RemoteIpAddress,
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1) }));
        });
    }

    private static void ConfigureObservability(IServiceCollection services, IConfiguration configuration)
    {
        var otlp = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var otel = services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("maakom-api", serviceVersion: configuration["Maakom:Version"] ?? "1.0.0"))
            .WithTracing(t =>
            {
                t.AddAspNetCoreInstrumentation(o => o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health"));
                t.AddHttpClientInstrumentation();
                if (!string.IsNullOrWhiteSpace(otlp)) t.AddOtlpExporter();
            })
            .WithMetrics(m =>
            {
                m.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddMeter("Maakom");
                if (!string.IsNullOrWhiteSpace(otlp)) m.AddOtlpExporter();
            });
    }

    public override async Task OnPostApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        await DropCachedOidcClientsAsync(context.ServiceProvider);
        var options = context.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MaakomOptions>>().Value;
        if (!options.RunBackgroundWorkers) return;
        var workers = context.ServiceProvider.GetRequiredService<IBackgroundWorkerManager>();
        await workers.AddAsync(context.ServiceProvider.GetRequiredService<OutboxWorker>());
        await workers.AddAsync(context.ServiceProvider.GetRequiredService<SlaWorker>());
        await workers.AddAsync(context.ServiceProvider.GetRequiredService<NotificationDeliveryWorker>());
        await workers.AddAsync(context.ServiceProvider.GetRequiredService<CrashTimeoutWorker>());
        await workers.AddAsync(context.ServiceProvider.GetRequiredService<GopExpiryWorker>());
        await workers.AddAsync(context.ServiceProvider.GetRequiredService<RetentionWorker>());
    }

    /// <summary>
    /// The migrator registers the OpenID Connect clients' redirect addresses from MAAKOM_PUBLIC_URL and the extra origins, but it
    /// writes only to the database: the API's Redis cache of client registrations would keep the previous addresses (sign-in then
    /// fails with "redirect_uri is not valid"). The API starts after the migrator, so it drops those cache entries at start-up.
    /// </summary>
    private static async Task DropCachedOidcClientsAsync(IServiceProvider services)
    {
        var redis = services.GetService<IConnectionMultiplexer>();
        if (redis is null) return;
        var log = services.GetRequiredService<ILogger<MaakomHttpApiHostModule>>();
        try
        {
            var db = redis.GetDatabase();
            var removed = 0;
            foreach (var endpoint in redis.GetEndPoints())
            {
                var server = redis.GetServer(endpoint);
                if (!server.IsConnected || server.IsReplica) continue;
                // ABP distributed-cache keys: "c:<cache item type>,k:<prefix><key>".
                await foreach (var key in server.KeysAsync(pattern: "*c:Volo.Abp.OpenIddict.Applications.*", pageSize: 500))
                {
                    if (await db.KeyDeleteAsync(key)) removed++;
                }
            }
            log.LogInformation("Cleared {Count} cached OpenID Connect client registration(s)", removed);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            log.LogWarning(ex, "Could not clear cached OpenID Connect client registrations; a changed public address may need a Redis restart");
        }
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        var app = context.GetApplicationBuilder();
        var env = context.GetEnvironment();
        var configuration = context.GetConfiguration();

        var brand = context.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MaakomOptions>>().Value.Brand;
        var startupLog = context.ServiceProvider.GetRequiredService<ILogger<MaakomHttpApiHostModule>>();
        if (!Branding.MaakomBrands.IsKnown(brand))
            startupLog.LogWarning("Unknown brand '{Brand}' (Maakom:Brand / MAAKOM_BRAND); using '{Default}'. Known brands: {Known}.", brand,
                Branding.MaakomBrands.Default, string.Join(", ", Branding.MaakomBrands.All.Select(b => b.Id)));
        startupLog.LogInformation("Active brand: {Brand}", Branding.MaakomBrands.Resolve(brand).Id);

        app.UseForwardedHeaders();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseCorrelationId();
        app.UseAbpRequestLocalization();
        app.UseStaticFiles();
        app.UseRouting();
        app.UseCors();
        app.UseMiddleware<AccessTokenQueryStringMiddleware>();
        app.UseAuthentication();
        app.UseAbpOpenIddictValidation();
        app.UseRateLimiter();
        app.UseUnitOfWork();
        app.UseDynamicClaims();
        app.UseAuthorization();
        app.UseSwagger();
        app.UseAbpSwaggerUI(o =>
        {
            o.SwaggerEndpoint("/swagger/v1/swagger.json", "MA'AKOM API");
            o.OAuthClientId(Data.OpenIddictSeeder.SwaggerClient);
            o.OAuthScopes(Data.OpenIddictSeeder.ApiScope);
            o.OAuthUsePkce();
        });
        app.UseAuditing();
        app.UseAbpSerilogEnrichers();
        app.UseConfiguredEndpoints(endpoints =>
        {
            endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
            endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready"), ResponseWriter = HealthResponseWriter.WriteAsync });
            endpoints.MapRazorPages();
        });
    }
}
