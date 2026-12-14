using Dstats.Models;
using Microsoft.EntityFrameworkCore;

namespace Dstats.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Role> Roles { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<GameProfile> GameProfiles { get; set; }
        public DbSet<PlayerStat> PlayerStats { get; set; }
    }
}
