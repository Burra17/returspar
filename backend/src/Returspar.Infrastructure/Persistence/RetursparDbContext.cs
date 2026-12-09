using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Returspar.Domain.Customers;
using Returspar.Infrastructure.Auth;

namespace Returspar.Infrastructure.Persistence;

// IdentityDbContext ger tabellerna för användare, roller och kopplingen mellan dem.
public class RetursparDbContext(DbContextOptions<RetursparDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Customer>(customer =>
        {
            customer.Property(c => c.Name).HasMaxLength(200);
            customer.HasIndex(c => c.Name).IsUnique();
        });

        modelBuilder.Entity<AppUser>()
            .HasOne(u => u.Customer)
            .WithMany()
            .HasForeignKey(u => u.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
