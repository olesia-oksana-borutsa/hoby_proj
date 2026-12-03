using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.Media;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MediaController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly Cloudinary _cloudinary;

    public MediaController(AppDbContext context, IConfiguration config)
    {
        _context = context;

    var account = new Account(
    config["Cloudinary:CloudName"],
    config["Cloudinary:ApiKey"],
    config["Cloudinary:ApiSecret"]
);
_cloudinary = new Cloudinary(account);
_cloudinary.Api.Secure = true;
    }
    // Завантаження фото або відео в галерею
    [HttpPost("upload")]
    [RequestSizeLimit(100_000_000)] // Дозволяємо відео до 100 МБ
    public async Task<ActionResult<UserMediaDto>> UploadMedia(
        [FromForm] IFormFile file,
        [FromQuery] Guid? userId,
        [FromForm] Guid? formUserId = null,
        [FromForm] string? caption = null,
        [FromForm] Guid? hobbyId = null,
        [FromForm] string? contentType = null)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "Файл не обрано" });
        var resolvedUserId = userId ?? formUserId;
        if (!resolvedUserId.HasValue)
            return BadRequest(new { message = "UserId є обов'язковим" });
        var userIdValue = resolvedUserId.Value;
        if (userIdValue == Guid.Empty)
            return BadRequest(new { message = "UserId є обов'язковим" });

        var user = await _context.Users.FindAsync(userIdValue);
        if (user == null)
            return NotFound(new { message = "Користувача не знайдено" });

        await using var stream = file.OpenReadStream();
        var effectiveContentType = !string.IsNullOrWhiteSpace(contentType)
            ? contentType
            : file.ContentType;
        effectiveContentType ??= "application/octet-stream";
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var isVideo = effectiveContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ||
                      extension is ".mp4" or ".mov" or ".avi" or ".webm";

        string secureUrl;
        string publicId;

        if (isVideo)
        {
            var uploadParams = new VideoUploadParams
            {
                File = new FileDescription(file.FileName, stream)
            };
            var result = await _cloudinary.UploadAsync(uploadParams);
            if (result.Error != null)
                return BadRequest(new { message = result.Error.Message });

            secureUrl = result.SecureUrl?.ToString() ?? string.Empty;
            publicId = result.PublicId;
        }
        else
        {
            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(file.FileName, stream),
                Transformation = new Transformation()
                    .Width(1600)
                    .Crop("limit")
                    .Quality("auto")
                    .FetchFormat("auto")
            };
            var result = await _cloudinary.UploadAsync(uploadParams);
            if (result.Error != null)
                return BadRequest(new { message = result.Error.Message });

            secureUrl = result.SecureUrl?.ToString() ?? string.Empty;
            publicId = result.PublicId;
        }

        if (string.IsNullOrWhiteSpace(secureUrl))
            return BadRequest(new { message = "Cloudinary не повернув SecureUrl" });

        var mediaEntity = new UserMediaEntity
        {
            UserId = userIdValue,
            HobbyId = hobbyId,
            Url = secureUrl,
            PublicId = publicId,
            MediaType = isVideo ? "Video" : "Image",
            Caption = caption
        };

        _context.UserMedias.Add(mediaEntity);
        await _context.SaveChangesAsync();

        return Ok(new UserMediaDto
        {
            Id = mediaEntity.Id,
            UserId = mediaEntity.UserId,
            HobbyId = mediaEntity.HobbyId,
            Url = mediaEntity.Url,
            MediaType = mediaEntity.MediaType,
            Caption = mediaEntity.Caption,
            CreatedAt = mediaEntity.CreatedAt
        });
    }

    // Завантаження аватара профілю в Cloudinary
    [HttpPost("avatar/{userId:guid}")]
    public async Task<IActionResult> UploadAvatar(Guid userId, IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "Файл не обрано" });

        var user = await _context.Users.FindAsync(userId);
        if (user == null)
            return NotFound(new { message = "Користувача не знайдено" });

        await using var stream = file.OpenReadStream();
        var contentType = file.ContentType;
        if (string.IsNullOrWhiteSpace(contentType))
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            contentType = extension switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                _ => "application/octet-stream"
            };
        }
        if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Аватар має бути зображенням" });
        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(file.FileName, stream),
            Folder = "hobby_platform/avatars",
            Transformation = new Transformation().Width(400).Height(400).Crop("fill").Gravity("face")
        };

        var result = await _cloudinary.UploadAsync(uploadParams);
        if (result.Error != null)
            return BadRequest(new { message = result.Error.Message });

        var secureUrl = result.SecureUrl?.ToString();
        if (string.IsNullOrWhiteSpace(secureUrl))
            return BadRequest(new { message = "Cloudinary не повернув SecureUrl" });

        user.AvatarUrl = secureUrl;
        await _context.SaveChangesAsync();

        return Ok(new { avatarUrl = user.AvatarUrl });
    }

    // Отримання галереї користувача
    [HttpGet("user/{userId:guid}")]
    public async Task<ActionResult<List<UserMediaDto>>> GetUserMedia(Guid userId)
    {
        var items = await _context.UserMedias
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new UserMediaDto
            {
                Id = m.Id,
                UserId = m.UserId,
                HobbyId = m.HobbyId,
                Url = m.Url,
                MediaType = m.MediaType,
                Caption = m.Caption,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync();

        return Ok(items);
    }

    // Видалення медіафайлу
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteMedia(Guid id)
    {
        var media = await _context.UserMedias.FindAsync(id);
        if (media == null)
            return NotFound();

        if (!string.IsNullOrEmpty(media.PublicId))
        {
            var resourceType = media.MediaType == "Video" ? ResourceType.Video : ResourceType.Image;
            await _cloudinary.DestroyAsync(new DeletionParams(media.PublicId) { ResourceType = resourceType });
        }

        _context.UserMedias.Remove(media);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}