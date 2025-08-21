
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

using Microsoft.EntityFrameworkCore;


using OpenTelemetry.Instrumentation.EntityFrameworkCore;
using Microsoft.Data.Sqlite;

var serviceName = "dotnet-api";
var serviceVersion = "1.0.0";
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService(serviceName: serviceName, serviceVersion: serviceVersion)
        .AddTelemetrySdk()
        .AddEnvironmentVariableDetector())
        .WithLogging(logging => logging
            .AddOtlpExporter(options =>
            {
                options.Endpoint = new Uri("http://localhost:4317");
            }))
    .WithTracing(tracing => tracing
        .SetSampler(new AlwaysOnSampler()) 
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddEntityFrameworkCoreInstrumentation(options =>
        {
            options.SetDbStatementForText = true;
            options.SetDbStatementForStoredProcedure = true;
        })
        .AddOtlpExporter(options =>
        {
            options.Endpoint = new Uri("http://localhost:4317"); // OTLP HTTP
        }))
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddRuntimeInstrumentation()
        .AddProcessInstrumentation()
        .AddHttpClientInstrumentation()
        
        .AddOtlpExporter(options =>
        {
            options.Endpoint = new Uri("http://localhost:4317");
        }));

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// using Microsoft.Data.Sqlite;
// Use a persistent in-memory SQLite connection
var keepAliveConnection = new SqliteConnection("Data Source=:memory:");
keepAliveConnection.Open();
builder.Services.AddDbContext<WeatherDbContext>(options =>
    options.UseSqlite(keepAliveConnection));

// Ensure database is created
using (var scope = builder.Services.BuildServiceProvider().CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WeatherDbContext>();
    db.Database.EnsureCreated();
}

// Seed test data
using (var scope = builder.Services.BuildServiceProvider().CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WeatherDbContext>();
    if (!db.WeatherEntities.Any())
    {
        db.WeatherEntities.AddRange(new[]
        {
            new WeatherEntity { Date = DateOnly.FromDateTime(DateTime.Now.AddDays(1)), TemperatureC = 21, Summary = "Sunny" },
            new WeatherEntity { Date = DateOnly.FromDateTime(DateTime.Now.AddDays(2)), TemperatureC = 18, Summary = "Cloudy" },
            new WeatherEntity { Date = DateOnly.FromDateTime(DateTime.Now.AddDays(3)), TemperatureC = 15, Summary = "Rainy" }
        });
        db.SaveChanges();
    }
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", async () =>
{
    var logger = app.Services.GetRequiredService<ILogger<WeatherForecast>>();
    logger.LogInformation("Fetching weather forecast from DB");
    var newWeather = new WeatherEntity { Date = DateOnly.FromDateTime(DateTime.Now), TemperatureC = 20, Summary = Guid.NewGuid().ToString() };
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<WeatherDbContext>();
    db.WeatherEntities.Add(newWeather);
    await db.SaveChangesAsync();
    var entities = await db.WeatherEntities.ToListAsync();
    var idx = new Random().Next(0, summaries.Length - 1);
    return entities.Select(e => new WeatherForecast(e.Date, e.TemperatureC, e.Summary)).ToArray();
})
.WithName("GetWeatherForecast");

app.Run();

// EFCore DbContext and Entity
public class WeatherDbContext : DbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<WeatherEntity>().ToTable("Weather");
        
    }
    public WeatherDbContext(DbContextOptions<WeatherDbContext> options) : base(options) { }
    public DbSet<WeatherEntity> WeatherEntities => Set<WeatherEntity>();
}

public class WeatherEntity
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public int TemperatureC { get; set; }
    public string? Summary { get; set; }
}

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
