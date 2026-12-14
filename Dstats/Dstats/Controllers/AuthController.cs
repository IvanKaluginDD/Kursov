using System.Security.Cryptography;
using System.Text;
using Dstats.Data;
using Dstats.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dstats.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AuthController(AppDbContext context) => _context = context;

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] AuthDto dto)
        {
            if (await _context.Users.AnyAsync(u => u.Login == dto.Login))
                return BadRequest("Логин уже занят.");

            var user = new User
            {
                Login = dto.Login,
                PasswordHash = HashPassword(dto.Password),
                RoleId = 2
            };

            try
            {
                _context.Users.Add(user);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return BadRequest("Логин уже занят.");
            }

            return Ok(new
            {
                user.UserId,
                user.Login,
                Role = "Player",
                Profile = (object?)null
            });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] AuthDto dto)
        {
            var hash = HashPassword(dto.Password);
            var user = await _context.Users
                .Include(u => u.Role)
                .Include(u => u.GameProfiles)
                .FirstOrDefaultAsync(u => u.Login == dto.Login && u.PasswordHash == hash);

            if (user == null) return Unauthorized("Неверный логин или пароль.");

            var profile = user.GameProfiles
                .OrderByDescending(p => p.ProfileId)
                .FirstOrDefault();

            return Ok(new
            {
                user.UserId,
                user.Login,
                Role = user.Role?.Name,
                Profile = profile == null ? null : new
                {
                    profile.ProfileId,
                    profile.PersonaName,
                    profile.RankTier
                }
            });
        }

        private static string HashPassword(string password)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            return Convert.ToHexString(bytes);
        }
    }

    public record AuthDto(string Login, string Password);
}
