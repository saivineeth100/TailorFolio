using Microsoft.AspNetCore.Identity;
using TailorFolio.Application.Catalog;
using TailorFolio.Mcp;
using TailorFolio.Persistence;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("TailorFolio")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:TailorFolio.");
builder.Services.AddCatalog(connection);
builder.Services.AddAccountStore(connection);
builder.Services.AddAuthentication()
    .AddCookie(IdentityConstants.ApplicationScheme, options => options.Cookie.HttpOnly = true);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("OwnerSession", policy => policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme)
        .RequireAuthenticatedUser())
    .AddPolicy(ListComponents.ReadScope,
        policy => policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme)
            .RequireAuthenticatedUser().RequireClaim("scope", ListComponents.ReadScope));
builder.Services.AddCatalogMcp();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapControllers();
app.MapCatalogMcp();
app.Run();

public partial class Program;
