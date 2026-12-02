using System.ComponentModel;
using System.ComponentModel.DataAnnotations.Schema;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace HobbyPlatform.Shared.Entities;

public class TaskEntity : INotifyPropertyChanged
{
    private bool _isCompleted;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HobbyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
    public int XpReward { get; set; } = 50;
    public string? DetailedInstructions { get; set; }
    public string? MediaUrl { get; set; }
    public string? MediaType { get; set; }

    [NotMapped]
    public bool IsCompleted
    {
        get => _isCompleted;
        set
        {
            if (_isCompleted == value)
                return;
            _isCompleted = value;
            OnPropertyChanged();
        }
    }

    [JsonIgnore]
    public HobbyEntity? Hobby { get; set; }

    [JsonIgnore]
    public ICollection<UserProgressEntity> UserProgresses { get; set; } = new List<UserProgressEntity>();

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}