using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using JayLu.Services;

namespace JayLu;

/// <summary>Acompanha a saída de um lançamento ao vivo.</summary>
public sealed class TraceWindow : Window
{
    readonly GameSession _session;
    readonly TextBox _box;

    TraceWindow(GameSession session, string title)
    {
        _session = session;
        Title = title;
        Width = 860;
        Height = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Theme.Get("Surface0Brush");

        _box = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = (Brush)Theme.Get("Surface1Brush"),
            Foreground = (Brush)Theme.Get("TextPrimaryBrush"),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14),
            FontFamily = (FontFamily)Theme.Get("MonoFont"),
            FontSize = 12,
        };
        Content = _box;

        session.Line += OnLine;
        Closed += (_, _) => session.Line -= OnLine;
        foreach (var line in session.Lines)
            _box.AppendText(line + Environment.NewLine);
        _box.ScrollToEnd();
    }

    void OnLine(string line) => Dispatcher.InvokeAsync(() =>
    {
        _box.AppendText(line + Environment.NewLine);
        _box.ScrollToEnd();
    });

    /// <summary>Molde para os botões de ferramenta (não usar a Dependent type no XAML).</summary>
    public static void ShowFor(Window owner, GameSession session, string title)
    {
        var window = new TraceWindow(session, title) { Owner = owner };
        window.Show();
    }
}
