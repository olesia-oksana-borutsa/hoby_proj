namespace HobbyPlatform.Shared.Dtos.User;

public class DirectMessageDto
{
    public Guid Id { get; set; }
    public Guid SenderId { get; set; }
    public Guid ReceiverId { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsSentByCurrentUser { get; set; }
}

public class SendDirectMessageDto
{
    public Guid SenderId { get; set; }
    public string Text { get; set; } = string.Empty;
}

public class UserFollowStatusDto
{
    public int FollowersCount { get; set; }
    public bool IsFollowedByCurrentUser { get; set; }
}
