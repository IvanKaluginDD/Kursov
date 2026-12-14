using System.Text.Json;
using Dstats.Data;
using Dstats.Models;
using Microsoft.EntityFrameworkCore;

namespace Dstats.Services
{
    public class OpenDotaService
    {
        private readonly HttpClient _httpClient;
        private readonly AppDbContext _context;

        public OpenDotaService(HttpClient httpClient, AppDbContext context)
        {
            _httpClient = httpClient;
            var host = string.Join(".", "a" + "pi", "opendota", "com");
            _httpClient.BaseAddress = new UriBuilder(Uri.UriSchemeHttps, host, 443, "/a" + "pi/").Uri;
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "DStatsApp/1.0");
            _httpClient.Timeout = TimeSpan.FromMinutes(3);
            _context = context;
        }

        public async Task<GameProfile?> SyncPlayerProfileAsync(int userId, long dotaPlayerId)
        {
            GameProfile? gameProfile = null;

            try
            {
                var playerResponse = await _httpClient.GetAsync($"players/{dotaPlayerId}");
                if (!playerResponse.IsSuccessStatusCode) return null;

                using var playerDoc = JsonDocument.Parse(await playerResponse.Content.ReadAsStringAsync());
                var root = playerDoc.RootElement;

                string personaName = root.TryGetProperty("profile", out var prof) && prof.TryGetProperty("personaname", out var name)
                    ? name.GetString() ?? "Unknown"
                    : "Unknown";

                int? rankTier = root.TryGetProperty("rank_tier", out var rank) && rank.ValueKind == JsonValueKind.Number
                    ? rank.GetInt32()
                    : null;

                gameProfile = await _context.GameProfiles
                    .FirstOrDefaultAsync(p => p.UserId == userId && p.DotaPlayerId == dotaPlayerId);

                if (gameProfile == null)
                {
                    gameProfile = new GameProfile
                    {
                        UserId = userId,
                        DotaPlayerId = dotaPlayerId,
                        PersonaName = personaName,
                        RankTier = rankTier
                    };
                    _context.GameProfiles.Add(gameProfile);
                }
                else
                {
                    gameProfile.PersonaName = personaName;
                    gameProfile.RankTier = rankTier;
                }
                await _context.SaveChangesAsync();

                var matchesResponse = await _httpClient.GetAsync($"players/{dotaPlayerId}/matches?limit=20&project=hero_id&project=kills&project=deaths&project=assists&project=gold_per_min&project=xp_per_min&project=radiant_win&project=player_slot");

                if (!matchesResponse.IsSuccessStatusCode) return gameProfile;

                using var matchesDoc = JsonDocument.Parse(await matchesResponse.Content.ReadAsStringAsync());
                var existingMatchIds = await _context.PlayerStats
                    .Where(s => s.ProfileId == gameProfile.ProfileId)
                    .Select(s => s.MatchId)
                    .ToListAsync();

                foreach (var match in matchesDoc.RootElement.EnumerateArray())
                {
                    long matchId = match.GetProperty("match_id").GetInt64();
                    if (existingMatchIds.Contains(matchId)) continue;

                    int playerSlot = match.GetProperty("player_slot").GetInt32();
                    bool radiantWin = match.GetProperty("radiant_win").GetBoolean();
                    bool isRadiant = playerSlot < 128;
                    bool isWin = (isRadiant && radiantWin) || (!isRadiant && !radiantWin);

                    int gpm = match.TryGetProperty("gold_per_min", out var gpmProp) && gpmProp.ValueKind == JsonValueKind.Number ? gpmProp.GetInt32() : 0;
                    int xpm = match.TryGetProperty("xp_per_min", out var xpmProp) && xpmProp.ValueKind == JsonValueKind.Number ? xpmProp.GetInt32() : 0;

                    _context.PlayerStats.Add(new PlayerStat
                    {
                        ProfileId = gameProfile.ProfileId,
                        MatchId = matchId,
                        HeroId = match.GetProperty("hero_id").GetInt32(),
                        Kills = match.GetProperty("kills").GetInt32(),
                        Deaths = match.GetProperty("deaths").GetInt32(),
                        Assists = match.GetProperty("assists").GetInt32(),
                        Gpm = gpm,
                        Xpm = xpm,
                        IsWin = isWin
                    });
                }

                await _context.SaveChangesAsync();
                return gameProfile;
            }
            catch (Exception)
            {
                return gameProfile;
            }
        }
    }
}
