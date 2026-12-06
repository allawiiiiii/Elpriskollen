using Microsoft.EntityFrameworkCore;

namespace Elpriskollen.Api.Data;

public class ElpriskollenDbContext(DbContextOptions<ElpriskollenDbContext> options) : DbContext(options)
{
    public DbSet<PriceEntry> Prices => Set<PriceEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var price = modelBuilder.Entity<PriceEntry>();

        // Spara elområdet som text ("SE3") i stället för en siffra – lättare att läsa i databasen.
        price.Property(p => p.Area).HasConversion<string>().HasMaxLength(3);

        // Samma kvart i samma område får bara finnas en gång.
        price.HasIndex(p => new { p.Area, p.TimeStart }).IsUnique();

        // Vanligaste frågan: "ge mig dygnet X i område Y".
        price.HasIndex(p => new { p.Area, p.Date });
    }
}
