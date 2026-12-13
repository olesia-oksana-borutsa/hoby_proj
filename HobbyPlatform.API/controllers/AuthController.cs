using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.Auth;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;

    public AuthController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterDto dto)
    {
        var email = NormalizeEmail(dto.Email);
        var fullName = dto.FullName?.Trim() ?? string.Empty;
        var password = dto.Password ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(password))
        {
            return BadRequest(new { message = "Заповніть ім'я, email і пароль" });
        }

        if (!email.Contains('@') || !email.Contains('.'))
        {
            return BadRequest(new { message = "Вкажіть коректний email" });
        }

        if (password.Length < 4)
        {
            return BadRequest(new { message = "Пароль має містити щонайменше 4 символи" });
        }

        if (await _context.Users.AnyAsync(u => u.Email.ToLower() == email))
        {
            return BadRequest(new { message = "Користувач з таким Email вже існує" });
        }

        var user = new UserEntity
        {
            Email = email,
            PasswordHash = HashPassword(password),
            FullName = fullName
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var session = CreateSession(user);
        await _context.SaveChangesAsync();
        return Ok(ToResponse(user, false, session.AccessToken, session.ExpiresAt));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginDto dto)
    {
        var email = NormalizeEmail(dto.Email);
        var password = dto.Password ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return BadRequest(new { message = "Вкажіть email і пароль" });
        }

        var user = await _context.Users
            .Include(u => u.Onboarding)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        if (user == null || !VerifyPassword(password, user.PasswordHash))
        {
            return Unauthorized(new { message = "Невірний email або пароль" });
        }

        if (!user.PasswordHash.StartsWith("pbkdf2-sha256$", StringComparison.Ordinal))
        {
            user.PasswordHash = HashPassword(password);
            await _context.SaveChangesAsync();
        }

        var session = CreateSession(user);
        await _context.SaveChangesAsync();
        return Ok(ToResponse(user, user.Onboarding != null, session.AccessToken, session.ExpiresAt));
    }

    [HttpGet("session")]
    public async Task<IActionResult> ValidateSession([FromQuery] Guid userId)
    {
        var token = Request.Headers.Authorization.ToString();
        if (!token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return Unauthorized(new { message = "Сесію не знайдено." });

        var accessToken = token["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(accessToken))
            return Unauthorized(new { message = "Сесію не знайдено." });

        var user = await _context.Users
            .Include(u => u.Onboarding)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null ||
            user.SessionExpiresAt is not { } expiresAt ||
            expiresAt <= DateTime.UtcNow ||
            string.IsNullOrWhiteSpace(user.SessionTokenHash) ||
            !FixedTimeEquals(user.SessionTokenHash, HashToken(accessToken)))
        {
            return Unauthorized(new { message = "Сесія недійсна або прострочена." });
        }

        return Ok(new
        {
            user.Id,
            user.Email,
            user.FullName,
            HasCompletedOnboarding = user.Onboarding != null
        });
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromQuery] Guid userId)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user != null)
        {
            user.SessionTokenHash = null;
            user.SessionExpiresAt = null;
            await _context.SaveChangesAsync();
        }

        return Ok();
    }

    private static string NormalizeEmail(string? email) =>
        (email ?? string.Empty).Trim().ToLowerInvariant();

    private static (string AccessToken, DateTime ExpiresAt) CreateSession(UserEntity user)
    {
        var accessToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var expiresAt = DateTime.UtcNow.AddDays(7);
        user.SessionTokenHash = HashToken(accessToken);
        user.SessionExpiresAt = expiresAt;
        return (accessToken, expiresAt);
    }

    private static string HashPassword(string password)
    {
        const int iterations = 100_000;
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            32);

        return $"pbkdf2-sha256${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string storedPassword)
    {
        if (!storedPassword.StartsWith("pbkdf2-sha256$", StringComparison.Ordinal))
            return string.Equals(password, storedPassword, StringComparison.Ordinal);

        var parts = storedPassword.Split('$', 4);
        if (parts.Length != 4 ||
            !int.TryParse(parts[1], out var iterations) ||
            iterations < 10_000)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string HashToken(string accessToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(accessToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool FixedTimeEquals(string leftHex, string rightHex)
    {
        var left = Convert.FromHexString(leftHex);
        var right = Convert.FromHexString(rightHex);
        return left.Length == right.Length &&
               CryptographicOperations.FixedTimeEquals(left, right);
    }

    private static AuthResponseDto ToResponse(
        UserEntity user,
        bool hasCompletedOnboarding,
        string accessToken,
        DateTime expiresAt) => new()
    {
        UserId = user.Id,
        Email = user.Email,
        FullName = user.FullName,
        HasCompletedOnboarding = hasCompletedOnboarding,
        AccessToken = accessToken,
        ExpiresAt = expiresAt
    };
}
