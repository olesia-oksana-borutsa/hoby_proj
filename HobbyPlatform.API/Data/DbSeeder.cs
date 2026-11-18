using HobbyPlatform.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext context)
    {
        // Якщо хобі вже є в базі — нічого не робимо
        if (await context.Hobbies.AnyAsync())
            return;

        var hobbies = new List<HobbyEntity>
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
                Tasks = new List<TaskEntity>
                {
                    new TaskEntity { Title = "Встановлення Blender", Description = "Завантажити Blender з офіційного сайту та налаштувати гарячі клавіші.", OrderIndex = 1, XpReward = 50 },
                    new TaskEntity { Title = "Легендарний пончик (Donut Tutorial)", Description = "Створити свою першу 3D-модель пончика за туторіалом Andrew Price.", OrderIndex = 2, XpReward = 200 }
                }
            }
        };

        await context.Hobbies.AddRangeAsync(hobbies);
        await context.SaveChangesAsync();
    }
}