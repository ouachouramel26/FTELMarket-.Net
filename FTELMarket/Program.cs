using FTELMarket.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FTELMarket;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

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
}