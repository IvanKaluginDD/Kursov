using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dstats.Models
{
    public class Role
    {
        [Key]
        public int RoleId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class User
    {
        [Key]
        public int UserId { get; set; }
        public int RoleId { get; set; }
        public string Login { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("RoleId")]
        public Role? Role { get; set; }
        public List<GameProfile> GameProfiles { get; set; } = new();
    }

    public class GameProfile
    {
        [Key]
        public int ProfileId { get; set; }
        public int UserId { get; set; }
        public long DotaPlayerId { get; set; }
        public string? PersonaName { get; set; }
        public int? RankTier { get; set; }

        [ForeignKey("UserId")]
        public User? User { get; set; }
        public List<PlayerStat> PlayerStats { get; set; } = new();
    }

    public class PlayerStat
    {
        [Key]
        public int StatsId { get; set; }
        public int ProfileId { get; set; }
        public long MatchId { get; set; }
        public int HeroId { get; set; }
        public int Kills { get; set; }
        public int Deaths { get; set; }
        public int Assists { get; set; }
        public int Gpm { get; set; }
        public int Xpm { get; set; }
        public bool IsWin { get; set; }

        [ForeignKey("ProfileId")]
        public GameProfile? GameProfile { get; set; }
    }
}
