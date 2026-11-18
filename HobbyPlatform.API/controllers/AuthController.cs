using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.Auth;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
            PasswordHash = password,
            FullName = fullName
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        return Ok(ToResponse(user, hasCompletedOnboarding: false));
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
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.PasswordHash == password);

        if (user == null)
        {
            return Unauthorized(new { message = "Невірний email або пароль" });
        }

        return Ok(ToResponse(user, user.Onboarding != null));
    }

    private static string NormalizeEmail(string? email) =>
        (email ?? string.Empty).Trim().ToLowerInvariant();

    private static AuthResponseDto ToResponse(UserEntity user, bool hasCompletedOnboarding) => new()
    {
        UserId = user.Id,
        Email = user.Email,
        FullName = user.FullName,
        HasCompletedOnboarding = hasCompletedOnboarding
    };
}
