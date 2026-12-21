using Auth0.AspNetCore.Authentication.Api;
using Microsoft.EntityFrameworkCore;
using server.Data;
using server.Services.Gtfs;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => npgsqlOptions.UseNetTopologySuite()));

builder.Services.Configure<GtfsOptions>(builder.Configuration.GetSection(GtfsOptions.SectionName));
builder.Services.AddHttpClient<EnturGtfsDownloader>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(5);
});
builder.Services.AddScoped<GtfsIngestionService>();

builder.Services.AddAuth0ApiAuthentication(options =>
{
    options.Domain = builder.Configuration["Auth0:Domain"] ?? string.Empty;
    options.Audience = builder.Configuration["Auth0:Audience"] ?? string.Empty;
});

builder.Services.AddAuthorization();

var app = builder.Build();

if (args.Contains("--ingest-gtfs", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    var ingestionService = scope.ServiceProvider.GetRequiredService<GtfsIngestionService>();
    await ingestionService.IngestAsync();
    return;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();


var api = app.MapGroup("/api");

api.MapGet("/getAllLines", () =>
{
    return Results.Json("These are all the lines");
})
.WithName("GetAllLines")
.RequireAuthorization();

app.Run();
