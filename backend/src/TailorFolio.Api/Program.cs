using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using TailorFolio.Api;
using TailorFolio.Api.OAuth;
using TailorFolio.Application;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Engagement;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Proposals;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;
using TailorFolio.Infrastructure;
using TailorFolio.Mcp;
using TailorFolio.Persistence;
using TailorFolio.Public.Measurement;

if (args is ["--seed-accounts" or "--bootstrap-admin" or "--publish-homepage" or "--withdraw-homepage", ..])
{
    Environment.ExitCode = await OperatorCommand.RunAsync(args);
    return;
}

if (args is ["--queue-once" or "--check-worker"])
{
    Environment.ExitCode = await QueueBatch.RunAsync(checkOnly: args[0] == "--check-worker",
        ReadMeasurementPolicy(Host.CreateApplicationBuilder().Configuration));
    return;
}

var migrateOnly = args is ["--migrate-only"];
var builder = WebApplication.CreateBuilder(migrateOnly ? [] : args);
var connection = builder.Configuration.GetConnectionString("TailorFolio")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:TailorFolio.");
builder.Services.AddCatalog(connection);
builder.Services.AddAccountStore(builder.Configuration.GetConnectionString("Accounts") ?? connection).AddDefaultTokenProviders();
builder.Services.AddScoped<OwnerSessions>();
builder.Services.AddSingleton(new TailorFolio.Persistence.Distribution.DemoPublication(
    builder.Configuration.GetValue<bool>("Demo:PublishHomepage")));
builder.Services.AddSingleton(new DistributionLinkOrigin(builder.Configuration["DistributionLinks:Origin"]));
builder.Services.AddSingleton(ReadMeasurementPolicy(builder.Configuration));
var pdf = builder.Configuration.GetSection("SharePdf");
builder.Services.AddSingleton<ISharePdfFiles>(new StagedSharePdfFiles(pdf["Host"], pdf["Worker"], pdf["Stage"],
    pdf["Node"], pdf["Script"], pdf["Assets"]));
builder.Services.AddSingleton<IJobParser, LocalJobParser>();
builder.Services.AddScoped<InterpretRequirements>();
builder.Services.AddSingleton<LocalFieldRewriter>();
builder.Services.AddSingleton<IFieldRewriter>(services => services.GetRequiredService<LocalFieldRewriter>());
builder.Services.AddSingleton<IRewriteEvidence>(services => services.GetRequiredService<LocalFieldRewriter>());
builder.Services.AddScoped<GenerateProposal>();
builder.Services.AddScoped<ProposalWorkflow>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPdfLinkTokens, PdfLinkTokens>();
builder.Services.AddScoped<WebMeasurementContexts>();
builder.Services.AddScoped<ViewerMeasurementContexts>();
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(1));
var mail = builder.Configuration.GetSection("Mail");
builder.Services.AddSingleton<IAccountMail>(new AccountMail(mail["Host"] ?? "localhost",
    mail.GetValue("Port", 587), mail["From"] ?? "accounts@example.invalid", mail["User"], mail["Password"],
    builder.Environment.IsDevelopment() && mail["Host"] is null
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".tailorfolio-inbox") : null));
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.SlidingExpiration = false;
        options.Events.OnValidatePrincipal = context =>
            context.HttpContext.RequestServices.GetRequiredService<OwnerSessions>().ValidateAsync(context);
    });
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy("OwnerSession", policy => policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme)
        .RequireAuthenticatedUser())
    .AddPolicy(ListComponents.ReadScope,
        policy => policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme)
            .RequireAuthenticatedUser().RequireClaim("scope", ListComponents.ReadScope));
builder.Services.AddTailorFolioMcp();
var localIssuer = !migrateOnly && builder.Configuration.GetValue<bool>("Mcp:LocalIssuer");
if (localIssuer) builder.AddMcpIssuer();
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()))
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<MeasurementSignals>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<MeasurementStatus>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<EngagementClass>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<EngagementCoverage>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<LinkDelivery>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<ProposalState>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<RecordKind>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<Visibility>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<EvidenceSetting>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<Priority>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<RequirementSetting>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<EvidenceStatus>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<CredentialState>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<Approval>(allowIntegerValues: false));
    });
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();
// Complete database setup before any HTTP endpoint can accept traffic.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.InitializeDatabasesAsync(migrateOnly, app.Lifetime.ApplicationStopping);
}
if (migrateOnly)
{
    await app.DisposeAsync();
    return;
}

app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    var api = context.Request.Path.StartsWithSegments("/v1");
    if (api) context.Response.Headers.CacheControl = "no-store";
    await next();
    if (api && HttpMethods.IsGet(context.Request.Method) && context.Response.StatusCode is 401 or 403 or 404)
    {
        // Keep identifiers and user-supplied path segments out of denial records.
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        app.Logger.LogInformation(new EventId(1001, "PrivateReadDenied"),
            "Read denied for {Route} with status {Status}", route, context.Response.StatusCode);
    }
});
app.UseTailorFolioMcpDiscovery();
app.UseMcpIssuer(localIssuer);
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapControllers();
app.MapTailorFolioMcp();
await app.RunAsync();

static MeasurementPolicy ReadMeasurementPolicy(IConfiguration configuration)
{
    var measurement = configuration.GetSection("Measurement");
    _ = int.TryParse(measurement["PolicyVersion"], out var policyVersion);
    _ = int.TryParse(measurement["DetailDays"], out var detailDays);
    _ = int.TryParse(measurement["AggregateDays"], out var aggregateDays);
    _ = bool.TryParse(measurement["RetentionAvailable"], out var retentionAvailable);
    _ = bool.TryParse(measurement["WebPixelEnabled"], out var webPixelEnabled);
    _ = int.TryParse(measurement["AutomaticPolicyVersion"], out var automaticPolicyVersion);
    return new MeasurementPolicy(policyVersion, detailDays, aggregateDays, retentionAvailable, webPixelEnabled, automaticPolicyVersion);
}

public partial class Program;
