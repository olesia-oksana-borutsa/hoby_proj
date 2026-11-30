using HobbyPlatform.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext context)
    {
        var existingHobbies = await context.Hobbies.ToListAsync();

        if (existingHobbies.Count == 0)
        {
            var initialHobbies = new List<HobbyEntity>
            {
                new HobbyEntity
                {
                    Title = "Розпис Писанок (Писанкарство)",
                    Description = "Традиційне українське мистецтво орнаментального розпису яєць за допомогою воску та анілінових барвників.",
                    Category = "Crafts",
                    Difficulty = "Beginner",
                    EstimatedMonthlyCost = 400,
                    Format = "Offline",
                    ActivityType = "Calm",
                    IsCourse = true,
                    Tasks = new List<TaskEntity>
                    {
                        new TaskEntity { Title = "Підготовка інструментів", Description = "Придбати писачок, натуральний бджолиний віск та анілінові фарби.", OrderIndex = 1, XpReward = 50 },
                        new TaskEntity { Title = "Підготовка яйця", Description = "Очистити та видути свіже куряче яйце, просушити його.", OrderIndex = 2, XpReward = 100 },
                        new TaskEntity { Title = "Перший восковий візерунок", Description = "За допомогою писачка та воску нанести базові лінії орнаменту.", OrderIndex = 3, XpReward = 150 }
                    }
                },
                new HobbyEntity
                {
                    Title = "Гра на Сопілці",
                    Description = "Освоєння українського народного духового інструмента. Чудовий вибір для розвитку дихання та музичного слуху.",
                    Category = "Music",
                    Difficulty = "Beginner",
                    EstimatedMonthlyCost = 200,
                    Format = "Both",
                    ActivityType = "Calm",
                    IsCourse = true,
                    Tasks = new List<TaskEntity>
                    {
                        new TaskEntity { Title = "Вибір інструмента", Description = "Придбати сопрано-сопілку (10 отворів).", OrderIndex = 1, XpReward = 50 },
                        new TaskEntity { Title = "Постановка дихання та аплікатура", Description = "Вивчити як правильно тримати пальці та видобувати чистий звук ноти До.", OrderIndex = 2, XpReward = 100 },
                        new TaskEntity { Title = "Перша гама", Description = "Зіграти гаму До-мажор в одну октаву.", OrderIndex = 3, XpReward = 150 }
                    }
                },
                new HobbyEntity
                {
                    Title = "3D-Моделювання у Blender",
                    Description = "Створення цифрових 3D-об'єктів, персонажів та анімації у безкоштовній програмі Blender.",
                    Category = "Tech & Art",
                    Difficulty = "Intermediate",
                    EstimatedMonthlyCost = 0,
                    Format = "Online",
                    ActivityType = "Calm",
                    IsCourse = true,
                    Tasks = new List<TaskEntity>
                    {
                        new TaskEntity { Title = "Встановлення Blender", Description = "Завантажити Blender з офіційного сайту та налаштувати гарячі клавіші.", OrderIndex = 1, XpReward = 50 },
                        new TaskEntity { Title = "Легендарний пончик (Donut Tutorial)", Description = "Створити свою першу 3D-модель пончика за туторіалом.", OrderIndex = 2, XpReward = 200 }
                    }
                }
            };

            await context.Hobbies.AddRangeAsync(initialHobbies);
            existingHobbies.AddRange(initialHobbies);
        }

        var legacyCourseTitles = new HashSet<string>(
            ["Розпис Писанок (Писанкарство)", "Гра на Сопілці", "3D-Моделювання у Blender"],
            StringComparer.OrdinalIgnoreCase);
        foreach (var hobby in existingHobbies.Where(hobby =>
                     legacyCourseTitles.Contains(hobby.Title) && !hobby.IsCourse && !hobby.IsWorkshop))
            hobby.IsCourse = true;

        if (existingHobbies.Count(hobby => hobby.IsCourse || hobby.IsWorkshop) < 4)
        {
            var starterHobbies = CreateStarterHobbies();
            var knownTitles = existingHobbies
                .Select(hobby => hobby.Title)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missingHobbies = starterHobbies
                .Where(hobby => knownTitles.Add(hobby.Title))
                .ToList();
            await context.Hobbies.AddRangeAsync(missingHobbies);
        }

        if (context.ChangeTracker.HasChanges())
            await context.SaveChangesAsync();
    }

    private static List<HobbyEntity> CreateStarterHobbies() =>
    [
        new HobbyEntity
        {
            Title = "Гончарство та кераміка з нуля",
            Description = "Практичний майстер-клас у Львові: працюємо з глиною, опановуємо гончарство та створюємо руками й власноруч перший керамічний виріб.",
            Category = "Ремесла",
            Difficulty = "Beginner",
            EstimatedMonthlyCost = 650,
            Format = "Offline",
            ActivityType = "Calm",
            IsWorkshop = true,
            IsOffline = true,
            LocationAddress = "вул. Вірменська, 12"
        },
        new HobbyEntity
        {
            Title = "Гра на сопілці та народні мелодії",
            Description = "Онлайн-курс гри на сопілці з нуля: вивчаємо інструмент, народні мелодії, ритм і музичний слух, розвиваємо нові музичні навички.",
            Category = "Музика",
            Difficulty = "Beginner",
            EstimatedMonthlyCost = 450,
            Format = "Online",
            ActivityType = "Calm",
            IsCourse = true
        },
        new HobbyEntity
        {
            Title = "Акварельний скетчинг міських вуличок",
            Description = "Майстер-клас у Львові для тих, хто хоче малювати аквареллю, створювати руками й скетчити архітектуру міста просто неба.",
            Category = "Малювання",
            Difficulty = "Beginner",
            EstimatedMonthlyCost = 500,
            Format = "Offline",
            ActivityType = "Calm",
            IsWorkshop = true,
            IsOffline = true,
            LocationAddress = "пл. Ринок, 10"
        },
        new HobbyEntity
        {
            Title = "Випічка крафтового хліба на заквасці",
            Description = "Онлайн-курс кулінарії: готуємо закваску, замішуємо тісто та вчимося випікати ароматний крафтовий хліб, розвиваючи нові кулінарні навички.",
            Category = "Кулінарія",
            Difficulty = "Beginner",
            EstimatedMonthlyCost = 550,
            Format = "Online",
            ActivityType = "Calm",
            IsCourse = true
        }
    ];
}