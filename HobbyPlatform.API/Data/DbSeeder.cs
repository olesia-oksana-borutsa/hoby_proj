using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext context)
    {
        await context.Hobbies
            .Where(hobby => hobby.AuthorId == Guid.Empty)
            .ExecuteDeleteAsync();
    }
}
