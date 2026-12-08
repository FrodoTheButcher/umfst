using Microsoft.EntityFrameworkCore;
using DocumentValidation.Models;

namespace DocumentValidation.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Client> Clients => Set<Client>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Client>(entity =>
        {
            entity.ToTable("client");
            entity.HasKey(client => client.ClientId);
            entity.HasIndex(client => client.ClientId).IsUnique();
            entity.Property(client => client.ClientTenant).HasColumnName("client_tenant");
            entity.Property(client => client.ClientPassword).HasColumnName("client_password");
            entity.Property(client => client.ClientId).HasColumnName("client_id");
            entity.Property(client => client.ClientName).HasColumnName("client_name");
            entity.Property(client => client.ClientPolicies)
                .HasColumnName("client_policies")
                .HasColumnType("jsonb");
        });
    }
}
