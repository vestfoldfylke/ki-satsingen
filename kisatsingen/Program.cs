using kisatsingen.AIFunctions.KnowledgeFileTools;
using kisatsingen.AIFunctions.WebSearch;
using kisatsingen.Authorization;
using kisatsingen.Components;
using kisatsingen.Components.Usage;
using kisatsingen.Data;
using kisatsingen.Data.Repositories;
using kisatsingen.Security;
using kisatsingen.Services;
using kisatsingen.Services.Assistants;
using kisatsingen.Services.Chat;
using kisatsingen.Services.Cleanup;
using kisatsingen.Services.Attachments;
using kisatsingen.Services.KnowledgeFiles.Conversion;
using kisatsingen.Services.KnowledgeFiles.Pipeline;
using kisatsingen.Services.KnowledgeFiles.Reading;
using kisatsingen.Services.GeneratedFiles;
using kisatsingen.Services.MeetingDocuments;
using kisatsingen.Services.Presentations;
using kisatsingen.Services.Presentations.Pictures;
using kisatsingen.Services.Usage;
using kisatsingen.Services.WordDocuments;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Npgsql;
using Prometheus;
using Radzen;
using Vestfold.Extensions.Logging;
using Vestfold.Extensions.Metrics;

var builder = WebApplication.CreateBuilder(args);

// ─── Framework ─────────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// ─── Observability ─────────────────────────────────────
builder.Logging.AddVestfoldLogging();

builder.Services.AddVestfoldMetrics();
builder.Services.UseHttpClientMetrics();

builder.Services.AddHealthChecks();

// ─── Authentication & authorization ────────────────────
// Azure Web App terminates TLS at a reverse proxy; honor its X-Forwarded-* headers
// so the OIDC middleware builds the correct https redirect_uri.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor |
                               ForwardedHeaders.XForwardedProto |
                               ForwardedHeaders.XForwardedHost;

    // App Gateway → App Service front-end → Kestrel: two proxies. (Needed to prevent RemoteIpAddress becomes App Gateway's private IP, not the real client)
    options.ForwardLimit = 2;

    // App Gateway overrides Host with <app>.azurewebsites.net and stashes
    // the original public host here. Remove this line if App Gateway is
    // configured to preserve the client Host header.
    options.ForwardedHostHeaderName = "X-Original-Host";

    // Trust boundary is enforced by App Service Access Restrictions
    // (only App Gateway's subnet allowed). Header spoofing is blocked
    // at the network edge, not by IP allowlisting here.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Cascades authentication state seamlessly to <AuthorizeView> components
builder.Services.AddCascadingAuthenticationState();

// Native Code-Level Microsoft Entra ID Authentication
builder.Services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("EntraAuthConfiguration"));

builder.Services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
{
    options.ResponseType = OpenIdConnectResponseType.Code;

    // NOTE: Enable if you want metrics per Role per User signin
    /*var existingOnTokenValidated = options.Events.OnTokenValidated;
    options.Events.OnTokenValidated = async ctx =>
    {
        await existingOnTokenValidated(ctx);

        var metricsService = ctx.HttpContext.RequestServices.GetRequiredService<IMetricsService>();

        foreach (var role in AppConstants.ContributionRoles)
        {
            if (ctx.Principal?.IsInRole(role) ?? false)
            {
                metricsService.Count($"{MetricConstants.MetricsAppPrefix}_login_total", "Number of logins, by role", ("role", role));
                break;
            }
        }
    };*/
});

builder.Services.PostConfigure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
{
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});

// JWT bearer for programmatic callers. Registers on JwtBearerDefaults.AuthenticationScheme.
builder.Services
    .AddAuthentication()
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("EntraAuthConfiguration"));

const string cookieOrBearerScheme = "CookieOrBearer";

// Policy scheme used only by /metrics: bearer if there's a bearer header, OIDC otherwise.
// ForwardDefaultSelector covers authenticate, challenge, and forbid — no other wiring needed.
builder.Services
    .AddAuthentication()
    .AddPolicyScheme(cookieOrBearerScheme, cookieOrBearerScheme, options =>
    {
        options.ForwardDefaultSelector = ctx =>
            ctx.Request.Headers.Authorization.ToString()
                .StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? JwtBearerDefaults.AuthenticationScheme
                    : OpenIdConnectDefaults.AuthenticationScheme;
    });

var administratorRole = builder.Configuration["EntraAuthConfiguration:AppRoleAdministrator"]
                ?? throw new InvalidOperationException("EntraAuthConfiguration:AppRoleAdministrator is not configured. Set it via environment variables.");

var contributorRole = builder.Configuration["EntraAuthConfiguration:AppRoleContributor"]
                        ?? throw new InvalidOperationException("EntraAuthConfiguration:AppRoleContributor is not configured. Set it via environment variables.");

var metricsRole = builder.Configuration["EntraAuthConfiguration:AppRoleMetrics"]
                        ?? throw new InvalidOperationException("EntraAuthConfiguration:AppRoleMetrics is not configured. Set it via environment variables.");

var userRole = builder.Configuration["EntraAuthConfiguration:AppRoleUser"]
                  ?? throw new InvalidOperationException("EntraAuthConfiguration:AppRoleUser is not configured. Set it via environment variables.");

builder.Services.AddAuthorizationBuilder()
    .AddDefaultPolicy(AuthorizationPolicies.CanUseApp, policy => policy.RequireRole(userRole, contributorRole, administratorRole))
    .AddPolicy(AuthorizationPolicies.IsAdministrator, policy => policy.RequireRole(administratorRole))
    .AddPolicy(AuthorizationPolicies.CanContributeOrganizationWide, policy => policy.RequireRole(administratorRole, contributorRole))
    .AddPolicy(AuthorizationPolicies.CanEditAssistant, policy => policy.AddRequirements(new CanEditAssistantRequirement(administratorRole)))
    .AddPolicy(AuthorizationPolicies.CanDisableBaseInstructions, policy => policy.RequireRole(administratorRole))
    .AddPolicy(AuthorizationPolicies.CanReadMetrics, policy => policy
        .AddAuthenticationSchemes(cookieOrBearerScheme)
        .RequireAuthenticatedUser()
        .RequireRole(metricsRole));

builder.Services.AddSingleton<IAuthorizationHandler, CanEditAssistantHandler>();

// ─── Application configuration ─────────────────────────
// No default IChatClient in the container: every caller picks a model by key.
builder.Services.AddChatModels();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured. Set it via user-secrets or environment variables.");

var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString)
{
    Name = "ChatDb"
};

var dataSource = dataSourceBuilder.Build();
builder.Services.AddSingleton(dataSource);

builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseNpgsql(dataSource));

// Startup-time required config: refuse to boot rather than accept a code-level
// default. Ops changes the policy in appsettings.json, not by editing this file.
var maxKnowledgeFileTokens = builder.Configuration.GetValue<int?>("KnowledgeFile:MaxEstimatedTokenCount")
    ?? throw new InvalidOperationException("Required configuration 'KnowledgeFile:MaxEstimatedTokenCount' is missing. Set it in appsettings.json.");
if (maxKnowledgeFileTokens <= 0)
{
    throw new InvalidOperationException($"Configuration 'KnowledgeFile:MaxEstimatedTokenCount' must be positive (got {maxKnowledgeFileTokens}).");
}

var databaseCleanupConfigurations = builder.Configuration.GetSection(DatabaseCleanupConfigurations.SectionName).Get<DatabaseCleanupConfigurations>() ?? new DatabaseCleanupConfigurations();
databaseCleanupConfigurations.Validate();

// ─── Application services ──────────────────────────────
builder.Services.AddSingleton<IGraphService, GraphService>();
builder.Services.AddSingleton<IUserInfoCache, UserInfoCache>();
builder.Services.AddSingleton<IUserUsageResolver, UserUsageResolver>();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IChatRepository, ChatRepository>();
builder.Services.AddScoped<IAssistantRepository, AssistantRepository>();
builder.Services.AddScoped<IKnowledgeFileRepository>(sp =>
    new KnowledgeFileRepository(sp.GetRequiredService<IDbContextFactory<AppDbContext>>(), maxKnowledgeFileTokens));
builder.Services.AddSingleton<IOrganizationUsageRepository, OrganizationUsageRepository>();
builder.Services.AddSingleton<IUserUsageRepository, UserUsageRepository>();

// For the warning on /chats about chats close to being deleted.
builder.Services.AddSingleton(databaseCleanupConfigurations);

// The cleanup repository deletes data in bulk, so it is deliberately left out of
// the container: only the background service gets one, and nothing can inject it.
builder.Services.AddHostedService(sp => new DatabaseCleanupBackgroundService(
    sp.GetRequiredService<DatabaseCleanupConfigurations>(),
    new DatabaseCleanupRepository(
        sp.GetRequiredService<IDbContextFactory<AppDbContext>>(),
        sp.GetRequiredService<ILogger<DatabaseCleanupRepository>>()),
    sp.GetRequiredService<ILogger<DatabaseCleanupBackgroundService>>()));

// Radzen Charts depend on scoped UI services (TooltipService et al.) injected
// via [Inject] into RadzenChart. AddRadzenComponents() is Radzen's canonical
// one-liner that registers all of them.
builder.Services.AddRadzenComponents();

builder.Services.AddScoped<ChatManager>();
builder.Services.AddScoped<ChatSession>();
builder.Services.AddScoped<CircuitHandler, BlazorCircuitObserver>();
builder.Services.AddScoped<CircuitHandler, UserLogScopeCircuitHandler>();

// ─── Attachments ───────────────────────────────────────
// Defaults live in AttachmentOptions; the section overrides them.
var attachmentOptions = builder.Configuration.GetSection(AttachmentOptions.SectionName).Get<AttachmentOptions>()
    ?? new AttachmentOptions();
attachmentOptions.Validate();

builder.Services.AddSingleton(attachmentOptions);
builder.Services.AddSingleton(sp => AttachmentStorage.StartFresh(
    Path.GetTempPath(),
    sp.GetRequiredService<ILogger<AttachmentStorage>>()));
builder.Services.AddSingleton<AttachmentQuota>();
builder.Services.AddSingleton<AttachmentUploader>();
builder.Services.AddSingleton<AttachmentMetrics>();
builder.Services.AddScoped<ChatAttachments>();
builder.Services.AddScoped<AssistantFileUploads>();

// ─── Usage quota ───────────────────────────────────────
// Defaults live in UsageQuotaOptions; the section overrides them.
var usageQuotaOptions = builder.Configuration.GetSection(UsageQuotaOptions.SectionName).Get<UsageQuotaOptions>()
    ?? new UsageQuotaOptions();
usageQuotaOptions.Validate();

builder.Services.AddSingleton(usageQuotaOptions);
builder.Services.AddSingleton<UsageQuota>();

// ─── Knowledge-file pipeline ───────────────────────────
builder.Services.AddKnowledgeFilePipeline(builder.Configuration, maxKnowledgeFileTokens);

// ─── Knowledge file tools ──────────────────────────────
var knowledgeFileToolOptions = new KnowledgeFileToolOptions();
knowledgeFileToolOptions.Validate();

builder.Services.AddSingleton(knowledgeFileToolOptions);
builder.Services.AddScoped<IKnowledgeFileReader, KnowledgeFileReader>();
builder.Services.AddScoped<KnowledgeFileToolFactory>();

// ─── Web search tool ───────────────────────────────────
var webSearchModel = WebSearchModel.FromConfiguration(builder.Configuration);
builder.Services.AddSingleton(sp => new SearchWebToolFactory(webSearchModel, sp.GetRequiredService<ILogger<SearchWebToolFactory>>()));

// ─── Generated files (presentation and Word tools) ────
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PresentationTemplate>();
// The same instance the static presentation tool validates against; see PictureCatalog.
// An instance, not a factory, so a broken catalog stops the app at startup.
builder.Services.AddSingleton(PictureCatalog.Embedded);
builder.Services.AddSingleton<VestfoldPresentationBuilder>();
builder.Services.AddSingleton<WordTemplateFiles>();
builder.Services.AddSingleton<VestfoldWordDocumentBuilder>();
builder.Services.AddSingleton<VestfoldMeetingDocumentBuilder>();
builder.Services.AddSingleton(FileBuildLimiterOptions.Default);
builder.Services.AddSingleton<FileBuildLimiter>();
builder.Services.AddScoped<GeneratedFileBuilder>();

var app = builder.Build();

// ─── One-time startup: chat models ─────────────────────
// Resolved eagerly because building the catalogue validates it: a bad catalogue
// must stop startup, not surface later as a failed turn.
_ = app.Services.GetRequiredService<IChatModelCatalog>();

// ─── One-time startup: document converters ─────────────
// Resolved eagerly because building the registry validates it: two converters
// for one type must stop startup, not surface later as a failed upload.
_ = app.Services.GetRequiredService<DocumentConverterRegistry>();

// ─── One-time startup: web search ──────────────────────
// Search is optional, so a missing key only leaves it out, but says so once.
if (webSearchModel is null)
{
    app.Logger.LogWarning(
        "Web search is unavailable: configuration '{ConfigurationPath}' is missing or empty. Set it to offer the search_web tool.",
        WebSearchModel.CredentialConfigurationPath);
}

// ─── One-time startup: attachment temp files ───────────
// Resolved eagerly so StartFresh wipes the folder before the server accepts a
// request, and no upload can race it.
var attachmentStorage = app.Services.GetRequiredService<AttachmentStorage>();

// Measured at each scrape rather than kept up to date: the folder is the
// truth, as it is for the quota.
var attachmentMetrics = app.Services.GetRequiredService<AttachmentMetrics>();
Metrics.DefaultRegistry.AddBeforeCollectCallback(() => attachmentMetrics.RecordFolderUsage(attachmentStorage));

// ─── One-time startup: database ────────────────────────
if (app.Environment.IsDevelopment())
{
    await using var migrationContext = AppDbContext.CreateForMigrations(app.Configuration);
    await migrationContext.Database.MigrateAsync();
}
else
{
    // Pending-migration check only — this uses the low-privilege DefaultConnection
    // via the registered factory, never the migration user. Actual migrations for
    // non-Development environments are applied by their own CI/CD job.
    await using var db = await app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();

    var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
    if (pending.Length != 0)
    {
        app.Logger.LogWarning("{Count} pending migration(s). Run \"dotnet ef database update\" before continuing.", pending.Length);
    }
}

app.MapHealthChecks("/healthz");

// ─── Forwarded headers (must run before auth/HTTPS redirect) ───
app.UseForwardedHeaders();

// ─── Culture ───────────────────────────────────────────
// Fixed, not negotiated: the app is Norwegian only. A circuit keeps the culture
// of the request that opened it.
const string appCulture = "nb-NO";
app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture(appCulture)
    .AddSupportedCultures(appCulture)
    .AddSupportedUICultures(appCulture));

// ─── Security response headers (apply to every response) ───
var contentSecurityPolicy = ContentSecurityPolicy.Build(isDevelopment: app.Environment.IsDevelopment());

app.Use(async (context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy = contentSecurityPolicy;

    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    // Not the clipboard: the copy buttons write to it.
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";

    await next();
});

// ─── Errors & transport ────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

// ─── Observability endpoints ───────────────────────────
app.UseHttpMetrics();

// ─── Auth ──────────────────────────────────────────────
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// ─── Endpoints ─────────────────────────────────────────
app.MapMetrics().RequireAuthorization(AuthorizationPolicies.CanReadMetrics);
app.MapStaticAssets();

// Root has no page of its own. First visit in this browser goes to /about,
// every later visit funnels straight into the new-chat flow.
// Left unauthenticated on purpose: a signed-out visitor gets redirected
// once, then the OIDC challenge fires on /new. Authorizing here would just add
// a redirect before the redirect.
app.MapGet("/", (HttpContext context) =>
{
    const string hasSeenAboutPageCookieName = "has_seen_about_page";

    if (context.Request.Cookies.ContainsKey(hasSeenAboutPageCookieName))
    {
        return Results.Redirect("/new");
    }

    context.Response.Cookies.Append(hasSeenAboutPageCookieName, "1", new CookieOptions
    {
        MaxAge = TimeSpan.FromDays(365),
        Secure = true,
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
    });

    return Results.Redirect("/about");
});

var razorComponents = app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = ContentSecurityPolicy.FrameAncestors);

/*
.NET 11 - for the CloseOnAuthenticationExpiration
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode(options =>
    {
        options.ConfigureConnection = dispatcherOptions =>
        {
            dispatcherOptions.CloseOnAuthenticationExpiration = true;
        };
    });

Reaching into endpoint metadata below is a workaround until the .NET 11 option above exists.
*/
razorComponents.Add(endpoint =>
{
    var dispatcherOptions = endpoint.Metadata.OfType<HttpConnectionDispatcherOptions>().FirstOrDefault();
    if (dispatcherOptions is not null)
    {
        dispatcherOptions.CloseOnAuthenticationExpiration = true;
    }
});

razorComponents.RequireAuthorization();

app.Run();
