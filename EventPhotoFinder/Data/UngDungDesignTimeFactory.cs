using EventPhotoFinder.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EventPhotoFinder.Data;
// Tooling builds the model without running web startup or seeding administrator accounts.
public sealed class UngDungDesignTimeFactory : IDesignTimeDbContextFactory<UngDungDbContext>
{
    public UngDungDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<UngDungDbContext>();
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=LAPTOP-1OLPGQ5K\\SUGAR;Database=EventPhotoFinderDb;Trusted_Connection=True;TrustServerCertificate=True;";
        return new UngDungDbContext(builder.UseSqlServer(connection).Options);
    }
}
