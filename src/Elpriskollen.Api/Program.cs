using System.Text.Json.Serialization;
using Elpriskollen.Api.Data;
using Elpriskollen.Api.Overview;
using Elpriskollen.Api.Prices;
using Elpriskollen.Api.Weather;
using Scalar.AspNetCore;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Elpriskollen API";
    document.Info.Description =
        "Svenska elpriser per kvart (SE1–SE4) och väder. Hitta den billigaste tiden att använda el.";
    return Task.CompletedTask;
}));

// Skriv enum-värden som text i JSON ("SE3") i stället för siffror (2).
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Klockan injiceras så att tester kan låtsas att det är en annan tid.
builder.Services.AddSingleton(TimeProvider.System);

// SQLite: hela databasen är en fil, ingen server behövs.
builder.Services.AddDbContext<ElpriskollenDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Elpriskollen")));

// "Typed HttpClient": .NET skapar och återanvänder HttpClient åt oss.
builder.Services.AddHttpClient<ElprisClient>(http =>
    http.BaseAddress = new Uri("https://www.elprisetjustnu.se/"));

// Scoped = en ny instans per HTTP-anrop, samma livslängd som DbContext.
builder.Services.AddScoped<PriceService>();

// Väder från Open-Meteo, cachat i minnet.
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<WeatherClient>(http =>
    http.BaseAddress = new Uri("https://api.open-meteo.com/"));
builder.Services.AddScoped<WeatherService>();

// Bakgrundsjobb som hämtar dagens och morgondagens priser automatiskt.
builder.Services.Configure<PriceFetcherOptions>(
    builder.Configuration.GetSection(PriceFetcherOptions.SectionName));
builder.Services.AddHostedService<PriceFetcher>();

var app = builder.Build();

// Skapa eller uppdatera databasen till senaste migrationen vid uppstart.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<ElpriskollenDbContext>().Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    // OpenAPI-beskrivningen (/openapi/v1.json) och en sida för att testa API:t (/scalar).
    app.MapOpenApi();
    app.MapScalarApiReference(options => options.WithTitle("Elpriskollen API"));
    app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();
}
else
{
    // Lokalt kör vi bara http, så omdirigeringen behövs (och fungerar) bara i produktion.
    app.UseHttpsRedirection();
}

app.MapPriceEndpoints();
app.MapOverviewEndpoints();

app.Run();
