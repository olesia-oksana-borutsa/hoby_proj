using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.PromoCodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PromoCodesController : ControllerBase
{
    private readonly AppDbContext _context;

    public PromoCodesController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("user/{userId:guid}")]
    public async Task<IActionResult> GetUserPromoCodes(Guid userId)
    {
        var now = DateTime.UtcNow;
        var codes = await _context.UserPromoCodes
            .Where(p => p.UserId == userId && !p.IsUsed &&
                (p.ExpiresAt == null || p.ExpiresAt > now))
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
        return Ok(codes);
    }

    [HttpPost("validate")]
    public async Task<IActionResult> Validate(ValidatePromoCodeDto dto)
    {
        var now = DateTime.UtcNow;
        var promo = await _context.UserPromoCodes.FirstOrDefaultAsync(p =>
            p.UserId == dto.UserId &&
            p.Code == dto.Code.Trim().ToUpperInvariant() &&
            !p.IsUsed &&
            (p.ExpiresAt == null || p.ExpiresAt > now));
        if (promo == null)
            return BadRequest(new { message = "Промокод недійсний або вже використаний" });
        if (!await _context.Hobbies.AnyAsync(h => h.Id == dto.HobbyId))
            return NotFound(new { message = "Курс не знайдено" });
        return Ok(new { discountPercent = promo.DiscountPercent });
    }

    [HttpPost("apply")]
    public async Task<IActionResult> Apply(ApplyPromoCodeDto dto)
    {
        var now = DateTime.UtcNow;
        var promo = await _context.UserPromoCodes.FirstOrDefaultAsync(p =>
            p.UserId == dto.UserId &&
            p.Code == dto.Code.Trim().ToUpperInvariant() &&
            !p.IsUsed &&
            (p.ExpiresAt == null || p.ExpiresAt > now));
        if (promo == null)
            return BadRequest(new { message = "Промокод недійсний або вже використаний" });

        promo.IsUsed = true;
        await _context.SaveChangesAsync();
        return Ok(new { applied = true, discountPercent = promo.DiscountPercent });
    }
}
