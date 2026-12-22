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

// Only this development process migrates the database created above.
var migrate = builder.AddExecutable("migrate", "dotnet", backend,
        "ef", "database", "update", "--context", "CatalogContext", "--no-build",
        "--project", "src/TailorFolio.Persistence", "--startup-project", "src/TailorFolio.Api")
    .WithReference(database, "TailorFolio")
    .WaitFor(database);

var accounts = builder.AddExecutable("accounts", "dotnet", backend,
        "ef", "database", "update", "--context", "AccountContext", "--no-build",
        "--project", "src/TailorFolio.Persistence", "--startup-project", "src/TailorFolio.Api")
    .WithReference(database, "TailorFolio")
    .WaitForCompletion(migrate);

var api = builder.AddDotnetProject("api", $"{backend}/src/TailorFolio.Api")
    .WithReference(database, "TailorFolio")
    .WithHttpEndpoint(port: 5101)
    .WithHttpHealthCheck("/health/live", statusCode: 204)
    .WaitForCompletion(accounts);

// Both applications resolve shared libraries from dist. Build them once per session.
var core = BuildLibrary("core");
var uiKit = BuildLibrary("ui-kit");
var components = BuildLibrary("resume-components").WaitForCompletion(uiKit);
var studio = BuildLibrary("design-studio").WaitForCompletion(components);

var editor = Serve("editor", 4201, "/admin/")
    .WaitForCompletion(core)
    .WaitForCompletion(studio);

// The public dev server mirrors the production paths on one origin.
Serve("recipient", 4200, "/")
    .WithArgs("--proxy-config", "aspire.proxy.cjs")
    .WithEnvironment("TAILORFOLIO_EDITOR", editor.GetEndpoint("http"))
    .WithEnvironment("TAILORFOLIO_API", api.GetEndpoint("http"))
    .WaitForCompletion(components);

builder.Build().Run();

IResourceBuilder<ExecutableResource> BuildLibrary(string name) =>
    builder.AddExecutable($"build-{name}", "node", frontend, angularCli, "build", name);

IResourceBuilder<ExecutableResource> Serve(string name, int port, string path) =>
    builder.AddExecutable(name, "node", frontend, angularCli, "serve", name, "--port", port.ToString())
        .WithHttpEndpoint(port: port, isProxied: false)
        .WithHttpHealthCheck(path);
