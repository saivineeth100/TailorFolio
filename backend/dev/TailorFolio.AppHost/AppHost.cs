using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Hosting;

var builder = DistributedApplication.CreateBuilder(args);
if (!builder.Environment.IsDevelopment() || !builder.ExecutionContext.IsRunMode)
{
    throw new InvalidOperationException("The TailorFolio AppHost is for local development only.");
}

const string backend = "../..";
const string frontend = "../../../frontend";
const string angularCli = "node_modules/@angular/cli/bin/ng.js";

// Development and integration tests share the pinned PostgreSQL 18 Alpine image.
var database = builder.AddPostgres("postgres")
    .WithImageSHA256("8b91ad9fee480dd9c050dd82285299bd6922db2a7cf19afb00fdb936ec561ce5")
    .AddDatabase("tailorfolio");

// Integration tests host the HTTP pipeline in-process and migrate their own database.
if (builder.Configuration["DatabaseOnly"] == "true")
{
    builder.Build().Run();
    return;
}

var api = builder.AddDotnetProject("api", $"{backend}/src/TailorFolio.Api")
    .WithReference(database, "TailorFolio")
    .WithHttpEndpoint(port: 5101)
    .WithHttpHealthCheck("/health/live", statusCode: 204)
    .WaitFor(database);

// The frontend resolves shared libraries from dist. Build them once per session.
var core = BuildLibrary("core");
var uiKit = BuildLibrary("ui-kit");
var components = BuildLibrary("resume-components").WaitForCompletion(uiKit);
var studio = BuildLibrary("design-studio").WaitForCompletion(components);

builder.AddExecutable("frontend", "node", frontend, angularCli, "serve", "editor", "--port", "4200",
        "--proxy-config", "aspire.proxy.cjs")
    .WithHttpEndpoint(port: 4200, isProxied: false)
    .WithHttpHealthCheck("/")
    .WithEnvironment("TAILORFOLIO_API", api.GetEndpoint("http"))
    .WaitFor(api)
    .WaitForCompletion(core)
    .WaitForCompletion(studio);

builder.Build().Run();

IResourceBuilder<ExecutableResource> BuildLibrary(string name) =>
    builder.AddExecutable($"build-{name}", "node", frontend, angularCli, "build", name);
