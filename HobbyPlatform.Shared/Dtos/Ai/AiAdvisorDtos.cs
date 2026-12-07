namespace HobbyPlatform.Shared.Dtos.Ai;

public class AiChatMessageDto
{
    public string Role { get; set; } = "user";
    public string Text { get; set; } = string.Empty;
}

public class AiAdvisorRequestDto
{
    public List<AiChatMessageDto> History { get; set; } = [];
    public bool IsQuizMode { get; set; }
    public int QuizStep { get; set; }
}

public class HobbyCardDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string? CoverImageUrl { get; set; }
    public bool IsCourse { get; set; }
    public bool IsWorkshop { get; set; }
    public bool IsOffline { get; set; }
}

public class AiAdvisorResponseDto
{
    public string ReplyText { get; set; } = string.Empty;
    public List<string> QuickReplies { get; set; } = [];
    public List<HobbyCardDto> RecommendedHobbies { get; set; } = [];
}
