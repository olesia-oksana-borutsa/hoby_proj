using HobbyPlatform.Client.Helpers;
using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.Ai;
using System.Collections.ObjectModel;

namespace HobbyPlatform.Client.Views;

public partial class AiAdvisorPage : ContentPage
{
    private readonly HobbyApiService _api;
    private ObservableCollection<ChatMessageViewModel> Messages { get; } = [];
    private readonly List<AiChatMessageDto> _history = [];
    private bool _isQuizMode;
    private int _quizStep;

    public AiAdvisorPage()
    {
        InitializeComponent();
        _api = ServiceHelper.Get<HobbyApiService>();
        MessagesCollectionView.ItemsSource = Messages;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimatePageEntryAsync(MessagesCollectionView);
    }

    private async void OnQuizClicked(object? sender, EventArgs e)
    {
        if (_isQuizMode)
        {
            ResetQuiz();
            return;
        }

        _isQuizMode = true;
        _quizStep = 0;
        QuizButton.Text = "Скинути тест";
        await SendAsync("Розпочати тест на ідеальне хобі");
    }

    private void ResetQuiz()
    {
        _isQuizMode = false;
        _quizStep = 0;
        _history.Clear();
        QuizButton.Text = "✨ Розпочати тест на ідеальне хобі";
        QuickRepliesLayout.Clear();
    }

    private async void OnSendClicked(object? sender, EventArgs e)
    {
        var text = MessageEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(text))
            return;
        MessageEntry.Text = string.Empty;
        await SendAsync(text);
    }

    private async Task SendAsync(string text)
    {
        Messages.Add(new ChatMessageViewModel
        {
            IsUser = true,
            Text = text
        });
        await ScrollToBottomAsync();
        _history.Add(new AiChatMessageDto { Role = "user", Text = text });
        await RequestAsync();
    }

    private async Task RequestAsync()
    {
        LoadingLabel.IsVisible = true;
        QuickRepliesLayout.Clear();
        try
        {
            var result = await _api.SendAiMessageAsync(new AiAdvisorRequestDto
            {
                History = [.. _history],
                IsQuizMode = _isQuizMode,
                QuizStep = _quizStep
            });

            Messages.Add(new ChatMessageViewModel
            {
                IsAi = true,
                Text = result.ReplyText,
                Recommendations = result.RecommendedHobbies ?? []
            });
            await ScrollToBottomAsync();
            _history.Add(new AiChatMessageDto { Role = "model", Text = result.ReplyText });
            RenderQuickReplies(result.QuickReplies);

            if (_isQuizMode)
                _quizStep = Math.Min(4, _quizStep + 1);
        }
        finally
        {
            LoadingLabel.IsVisible = false;
        }
    }

    private async Task ScrollToBottomAsync()
    {
        await Task.Delay(80);
        if (Messages.Count > 0)
            MessagesCollectionView.ScrollTo(Messages.Last(), position: ScrollToPosition.End, animate: true);
    }

    private void RenderQuickReplies(List<string> replies)
    {
        QuickRepliesLayout.Clear();
        foreach (var reply in replies)
        {
            var button = new Button
            {
                Text = reply,
                BackgroundColor = Color.FromArgb("#E9F2EC"),
                TextColor = Color.FromArgb("#1B4332"),
                BorderColor = Color.FromArgb("#D7E4DA"),
                BorderWidth = 1,
                CornerRadius = 18,
                Padding = new Thickness(12, 7),
                FontSize = 13
            };
            button.Clicked += async (_, _) => await SendAsync(reply);
            QuickRepliesLayout.Add(button);
        }
    }

    private async void OnRecommendationTapped(object? sender, TappedEventArgs e)
    {
        if (sender is TapGestureRecognizer
            {
                CommandParameter: Guid hobbyId
            })
            await OpenRecommendationAsync(hobbyId);
    }

    private async void OnRecommendationClicked(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: Guid hobbyId })
            await OpenRecommendationAsync(hobbyId);
    }

    private async Task OpenRecommendationAsync(Guid hobbyId)
    {
        try
        {
            await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={hobbyId}");
        }
        catch (Exception ex)
        {
            App.LogClientException($"AiAdvisorPage.OpenRecommendation ({hobbyId})", ex);
            await DisplayAlertAsync(
                "Не вдалося відкрити активність",
                "Спробуйте відкрити її ще раз.",
                "Зрозуміло");
        }
    }

    private sealed class ChatMessageViewModel
    {
        public bool IsUser { get; init; }
        public bool IsAi { get; init; }
        public string Text { get; init; } = string.Empty;
        public List<HobbyCardDto> Recommendations { get; init; } = [];
        public bool HasRecommendations => Recommendations.Count > 0;
    }
}
