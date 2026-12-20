using Microsoft.AspNetCore.Authentication.BearerToken;
using ModelContextProtocol.AspNetCore;
using TailorFolio.Application.Catalog;
using TailorFolio.Mcp.Tools;
using TailorFolio.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCatalog(builder.Configuration.GetConnectionString("TailorFolio")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:TailorFolio."));
// No token issuance endpoint. Remote OAuth and live grant checks belong to I03.
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme).AddBearerToken();
builder.Services.AddAuthorizationBuilder().AddPolicy(ListComponents.ReadScope,
    policy => policy.RequireAuthenticatedUser().RequireClaim("scope", ListComponents.ReadScope));
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<CatalogTools>();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapMcp("/mcp").RequireAuthorization(ListComponents.ReadScope);
app.Run();

public partial class Program;
