using FTELMarket.Infrastructure;
using FTELMarket.Services;
using FTELMarket.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Serilog;

namespace FTELMarket;

public class Program
{
    public static void Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Console()
            .WriteTo.File("logs/ftelmarket-.txt", rollingInterval: RollingInterval.Day)
            .CreateLogger();

        try
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Host.UseSerilog();

            // Validation de la configuration de l'API externe au démarrage
            builder.Services.AddOptions<FlakySettings>()
                .BindConfiguration(nameof(FlakySettings))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            // Client HTTP typé pour FlakyService avec politique de retry exponentiel (Polly / Resilience)
            builder.Services.AddHttpClient<FlakyService>((sp, client) =>
            {
                var settings = sp.GetRequiredService<IOptions<FlakySettings>>().Value;
                client.BaseAddress = new Uri(settings.BaseAddress);
            })
            .AddResilienceHandler("flaky-pipeline", pipeline =>
            {
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 5,
                    Delay = TimeSpan.FromMilliseconds(300),
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true
                });
            });

            // Autoriser le Front (http://localhost:3000) à appeler l'API (CORS)
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowFront", policy =>
                {
                    policy.WithOrigins("http://localhost:3000")
                          .AllowAnyHeader()
                          .AllowAnyMethod();
                });
            });

            builder.Services.AddControllers();
            builder.Services.AddOpenApi();

            // Enregistrement du DbContext PostgreSQL dans l'injecteur de dépendances
            builder.Services.AddDbContext<FtelMarketDbContext>(options =>
                options.UseNpgsql(builder.Configuration.GetConnectionString("FtelMarket")));

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
            }

            app.UseCors("AllowFront");

            app.UseAuthorization();

            app.MapControllers();

            app.Run();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "L'application s'est arrêtée de manière inattendue.");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}