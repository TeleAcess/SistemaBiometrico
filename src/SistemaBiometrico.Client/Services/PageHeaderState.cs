namespace Application.Services;

public class PageHeaderState
{
    public string Title { get; private set; } = string.Empty;
    public string Subtitle { get; private set; } = string.Empty;
    public string ActivePage { get; private set; } = string.Empty;

    public event Action? OnChange;

    public void Set(string title, string subtitle, string activePage)
    {
        Title = title;
        Subtitle = subtitle;
        ActivePage = activePage;
        OnChange?.Invoke();
    }
}