using System.Text.Json.Serialization;

namespace HobbyPlatform.Shared.Entities;

public class UserOnboardingEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public int FreeHoursPerWeek { get; set; }
    public decimal MonthlyBudget { get; set; }
    public string PreferredActivityType { get; set; } = "Calm";
    public string PreferredFormat { get; set; } = "Individual";

    [JsonIgnore]
    public UserEntity? User { get; set; }
}