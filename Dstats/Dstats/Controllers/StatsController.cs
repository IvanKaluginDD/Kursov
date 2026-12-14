using Dstats.Data;
using Dstats.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dstats.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StatsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly OpenDotaService _openDotaService;

        public StatsController(AppDbContext context, OpenDotaService openDotaService)
        {
            _context = context;
            _openDotaService = openDotaService;
        }

        [HttpPost("sync/{userId}/{dotaPlayerId}")]
        public async Task<IActionResult> SyncProfile(int userId, long dotaPlayerId)
        {
            var profile = await _openDotaService.SyncPlayerProfileAsync(userId, dotaPlayerId);
            if (profile == null) return NotFound("Игрок в OpenDota не найден.");
            return Ok(new { profile.ProfileId, profile.PersonaName, profile.RankTier });
        }

        [HttpGet("dashboard/{profileId}")]
        public async Task<IActionResult> GetDashboard(
            int profileId,
            [FromQuery] int? heroId,
            [FromQuery] bool? isWin,
            [FromQuery] string? sortBy)
        {
            var query = _context.PlayerStats.Where(s => s.ProfileId == profileId);

            if (heroId.HasValue) query = query.Where(s => s.HeroId == heroId.Value);
            if (isWin.HasValue) query = query.Where(s => s.IsWin == isWin.Value);

            query = sortBy switch
            {
                "match_asc" => query.OrderBy(s => s.MatchId),
                "gpm_desc" => query.OrderByDescending(s => s.Gpm),
                "gpm_asc" => query.OrderBy(s => s.Gpm),
                "kills_desc" => query.OrderByDescending(s => s.Kills),
                "kills_asc" => query.OrderBy(s => s.Kills),
                _ => query.OrderByDescending(s => s.MatchId)
            };

            var matches = await query.ToListAsync();
            int totalMatches = matches.Count;
            int wins = matches.Count(m => m.IsWin);

            double winrate = totalMatches > 0 ? Math.Round((double)wins / totalMatches * 100, 1) : 0;
            double avgKills = totalMatches > 0 ? Math.Round(matches.Average(m => m.Kills), 1) : 0;
            double avgDeaths = totalMatches > 0 ? Math.Round(matches.Average(m => m.Deaths), 1) : 0;
            double avgAssists = totalMatches > 0 ? Math.Round(matches.Average(m => m.Assists), 1) : 0;
            int avgGpm = totalMatches > 0 ? (int)Math.Round(matches.Average(m => m.Gpm)) : 0;
            int avgXpm = totalMatches > 0 ? (int)Math.Round(matches.Average(m => m.Xpm)) : 0;

            return Ok(new
            {
                Summary = new
                {
                    Winrate = winrate,
                    TotalMatches = totalMatches,
                    AvgKills = avgKills,
                    AvgDeaths = avgDeaths,
                    AvgAssists = avgAssists,
                    AvgGpm = avgGpm,
                    AvgXpm = avgXpm
                },
                Matches = matches
            });
        }

        [HttpGet("admin/users")]
        public async Task<IActionResult> GetAllUsers()
        {
            var users = await _context.Users
                .Include(u => u.Role)
                .Select(u => new { u.UserId, u.Login, Role = u.Role!.Name, u.CreatedAt })
                .ToListAsync();
            return Ok(users);
        }

        [HttpDelete("admin/users/{userId}")]
        public async Task<IActionResult> DeleteUser(int userId)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound("Пользователь не найден.");

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
            return Ok("Пользователь удален.");
        }

        [HttpDelete("matches/{statsId}")]
        public async Task<IActionResult> DeleteMatch(int statsId)
        {
            var stat = await _context.PlayerStats.FindAsync(statsId);
            if (stat == null) return NotFound("Запись матча не найдена.");

            _context.PlayerStats.Remove(stat);
            await _context.SaveChangesAsync();
            return Ok("Запись матча удалена.");
        }
    }
}
