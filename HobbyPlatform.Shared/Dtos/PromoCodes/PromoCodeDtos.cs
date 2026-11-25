namespace HobbyPlatform.Shared.Dtos.PromoCodes;

public class ValidatePromoCodeDto
{
    public Guid UserId { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid HobbyId { get; set; }
}

public class ApplyPromoCodeDto
{
    public Guid UserId { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid HobbyId { get; set; }
}
