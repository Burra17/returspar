using Returspar.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddInfrastructure(builder.Configuration);

// Bara frontendens egen adress får anropa API:t från webbläsaren.
// localhost:8081 i compose, Renders adress för frontenden i drift.
var frontendOrigin = builder.Configuration["Frontend:Origin"]
    ?? throw new InvalidOperationException("Frontend:Origin saknas.");
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(frontendOrigin).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Migreringar körs när API:t startar. Render kör bara en instans på gratisnivån,
// så två instanser kan inte migrera samtidigt.
app.Services.MigrateDatabase();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors();
app.UseAuthorization();

app.MapControllers();

// Used by Docker, the hosting platform and the CD pipeline to see that the API is up.
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

// Lets WebApplicationFactory<Program> in the integration tests find the entry point.
public partial class Program;
