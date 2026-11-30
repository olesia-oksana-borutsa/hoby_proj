using System.Runtime.CompilerServices;

namespace HobbyPlatform.Client.Helpers;

public static class AnimationHelper
{
    private static readonly ConditionalWeakTable<Button, object> AnimatedButtons = new();

    public static async Task AnimatePageEntryAsync(VisualElement element)
    {
        element.Opacity = 0;
        element.TranslationY = 14;
        await Task.WhenAll(
            element.FadeToAsync(1, 280, Easing.CubicOut),
            element.TranslateToAsync(0, 0, 280, Easing.CubicOut));
    }

    public static void AttachPressAnimations(VisualElement root)
    {
        var buttons = root.GetVisualTreeDescendants().OfType<Button>().ToList();
        if (root is Button rootButton)
            buttons.Add(rootButton);

        foreach (var button in buttons)
        {
            if (AnimatedButtons.TryGetValue(button, out _))
                continue;

            AnimatedButtons.Add(button, new object());
            button.Pressed += OnButtonPressed;
            button.Released += OnButtonReleased;
        }
    }

    public static async Task AnimatePressAsync(VisualElement element)
    {
        await element.ScaleToAsync(0.97, 80, Easing.CubicOut);
        await element.ScaleToAsync(1, 100, Easing.CubicIn);
    }

    private static async void OnButtonPressed(object? sender, EventArgs e)
    {
        if (sender is Button button)
            await button.ScaleToAsync(0.97, 80, Easing.CubicOut);
    }

    private static async void OnButtonReleased(object? sender, EventArgs e)
    {
        if (sender is Button button)
            await button.ScaleToAsync(1, 100, Easing.CubicIn);
    }
}
