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

// Use the same disposable PostgreSQL 18 Alpine image as the integration suite.
var database = builder.AddPostgres("postgres")
    .WithImageSHA256("8b91ad9fee480dd9c050dd82285299bd6922db2a7cf19afb00fdb936ec561ce5")
    .AddDatabase("tailorfolio");

// Only this development process migrates the database created above.
var migrate = builder.AddExecutable("migrate", "dotnet", backend,
        "ef", "database", "update", "--context", "CatalogContext", "--no-build",
        "--project", "src/TailorFolio.Persistence", "--startup-project", "src/TailorFolio.Api")
    .WithReference(database, "TailorFolio")
    .WaitFor(database);

var api = builder.AddDotnetProject("api", $"{backend}/src/TailorFolio.Api")
    .WithReference(database, "TailorFolio")
    .WithHttpEndpoint(port: 5101)
    .WithHttpHealthCheck("/health/live", statusCode: 204)
    .WaitForCompletion(migrate);

// Both applications resolve shared libraries from dist. Build them once per session.
var core = BuildLibrary("core");
var uiKit = BuildLibrary("ui-kit");
var components = BuildLibrary("resume-components").WaitForCompletion(uiKit);
var studio = BuildLibrary("design-studio").WaitForCompletion(components);

Serve("editor", 4200)
    .WithArgs("--proxy-config", "aspire.proxy.cjs")
    .WithEnvironment("TAILORFOLIO_API", api.GetEndpoint("http"))
    .WaitForCompletion(core)
    .WaitForCompletion(studio)
    .WaitFor(api);

Serve("recipient", 4201).WaitForCompletion(components);

builder.Build().Run();

IResourceBuilder<ExecutableResource> BuildLibrary(string name) =>
    builder.AddExecutable($"build-{name}", "node", frontend, angularCli, "build", name);

IResourceBuilder<ExecutableResource> Serve(string name, int port) =>
    builder.AddExecutable(name, "node", frontend, angularCli, "serve", name, "--port", port.ToString())
        .WithHttpEndpoint(port: port, isProxied: false)
        .WithHttpHealthCheck("/");
