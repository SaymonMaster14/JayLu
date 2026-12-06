using System.Windows;

namespace JayLu;

/// <summary>Uma janela só de texto, para o resultado de um comando do runtime.</summary>
public partial class TextWindow : Window
{
    public TextWindow(string title, string body)
    {
        Title = title;
        Width = 720;
        Height = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (System.Windows.Media.Brush)Theme.Get("Surface0Brush");

        var box = new System.Windows.Controls.TextBox
        {
            Text = body,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
            Background = (System.Windows.Media.Brush)Theme.Get("Surface1Brush"),
            Foreground = (System.Windows.Media.Brush)Theme.Get("TextPrimaryBrush"),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14),
            FontFamily = (System.Windows.Media.FontFamily)Theme.Get("MonoFont"),
            FontSize = 12,
        };
        Content = box;
    }

    public static void ShowFor(Window owner, string title, string body)
    {
        var window = new TextWindow(title, body) { Owner = owner };
        window.Show();
    }
}
