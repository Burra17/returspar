using System.Text.Json.Serialization;
using Returspar.Api;
using Returspar.Api.Auth;
using Returspar.Infrastructure;
using Returspar.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.AddSecurityHeaders();

// Enums skickas som namn ("Refurbish", "Cracking"), inte som tal, så att ordningen i enumen kan ändras.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddJwtAuthentication();
builder.Services.AddAuthRateLimiting(builder.Configuration);

// Bara frontendens egen adress får anropa API:t från webbläsaren.
// localhost:8081 i compose, Renders adress för frontenden i drift.
var frontendOrigin = builder.Configuration["Frontend:Origin"]
    ?? throw new InvalidOperationException("Frontend:Origin saknas.");
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(frontendOrigin).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Först av allt, så att taket och loggar ser användarens adress och inte Renders proxy.
app.UseClientIpBehindProxy();
app.UseSecurityHeaders();

// Migreringar körs när API:t startar. Render kör bara en instans på gratisnivån,
// så två instanser kan inte migrera samtidigt.
app.Services.MigrateDatabase();
await app.Services.SeedTestAccountsAsync(app.Configuration);
await app.Services.SeedDemoDataAsync(app.Configuration);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

// Valideringsfel blir 400 med felen per fält (ValidationExceptionHandler). Alla andra fel blir 500 med
// ProblemDetails, utan stacktrace. Körs även lokalt, så att felen ser likadana ut överallt.
app.UseExceptionHandler();

// Fel utan egen kropp, till exempel 401 och 403 från inloggningsskyddet, får en ProblemDetails-kropp.
app.UseStatusCodePages();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

// Används av Docker, Render och CD för att se att API:t är uppe.
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

app.Run();

// Låter WebApplicationFactory<Program> i integrationstesterna hitta startpunkten.
public partial class Program;
