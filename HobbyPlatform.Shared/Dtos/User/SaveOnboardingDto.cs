namespace HobbyPlatform.Shared.Dtos.User;

public class SaveOnboardingDto
{
    public Guid UserId { get; set; }
    public int FreeHoursPerWeek { get; set; }
    public decimal MonthlyBudget { get; set; }
    public string PreferredActivityType { get; set; } = "Calm"; // Active, Calm, Both
    public string PreferredFormat { get; set; } = "Individual"; // Individual, Group, Both
}