using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext context)
    {
        var unownedHobbies = await context.Hobbies
            .Where(hobby => hobby.AuthorId == Guid.Empty)
            .ToListAsync();
        if (unownedHobbies.Count == 0)
            return;

        var userIds = await context.Users
            .AsNoTracking()
            .Select(user => user.Id)
            .ToListAsync();
        var knownUserIds = userIds.ToHashSet();
        var hobbyIds = unownedHobbies.Select(hobby => hobby.Id).ToList();
        var commentAuthors = await context.HobbyComments
            .Where(comment => hobbyIds.Contains(comment.HobbyId))
            .Select(comment => new { comment.HobbyId, comment.UserId })
            .ToListAsync();
        var subscribers = await context.HobbySubscriptions
            .Where(subscription => hobbyIds.Contains(subscription.HobbyId))
            .Select(subscription => new { subscription.HobbyId, subscription.UserId })
            .ToListAsync();

        foreach (var hobby in unownedHobbies)
        {
            var candidates = commentAuthors
                .Where(comment => comment.HobbyId == hobby.Id)
                .Select(comment => comment.UserId)
                .Concat(subscribers
                    .Where(subscription => subscription.HobbyId == hobby.Id)
                    .Select(subscription => subscription.UserId))
                .Where(knownUserIds.Contains)
                .Distinct()
                .ToList();

            var authorId = candidates.Count == 1
                ? candidates[0]
                : userIds.Count == 1
                    ? userIds[0]
                    : Guid.Empty;
            if (authorId != Guid.Empty)
                hobby.AuthorId = authorId;
        }

        if (unownedHobbies.Any(hobby => hobby.AuthorId != Guid.Empty))
            await context.SaveChangesAsync();
    }
}
