
using DocumentValidation.Data;
using DocumentValidation.Migrations;
using DocumentValidation.Services;
using Microsoft.EntityFrameworkCore;

namespace DocumentValidation
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            builder.Services.AddControllers();
            builder.Services.AddHttpClient();
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseNpgsql(
                    builder.Configuration.GetConnectionString("DefaultConnection"),
                    npgsql => npgsql.UseVector()));
            builder.Services.AddScoped<AzureEmbeddingService>();
            builder.Services.AddScoped<AzureDocumentService>();
            builder.Services.AddSingleton<IDatabaseMigration, CreateClientMigration>();
            builder.Services.AddSingleton<IDatabaseMigration, EnableVectorExtensionMigration>();
            builder.Services.AddSingleton<IDatabaseMigration, ConvertClientPoliciesToJsonMigration>();
            builder.Services.AddSingleton<IDatabaseMigration, SeedTestClientMigration>();
            builder.Services.AddSingleton<DatabaseMigrationRunner>();
            // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            var app = builder.Build();

            await app.Services.GetRequiredService<DatabaseMigrationRunner>().RunAsync();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();

            app.UseAuthorization();


            app.MapControllers();

            app.Run();
        }
    }
}
