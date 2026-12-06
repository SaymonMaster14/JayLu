using System.Windows;
using JayLu.Models;
using JayLu.Services;

namespace JayLu;

/// <summary>Uma escolha de ajuste: rótulo e o campo do perfil que ela escreve.</summary>
public sealed class Field<T>
{
    public string Label { get; }
    public FrameworkElement Control { get; }

    public Field(string label, FrameworkElement control)
    {
        Label = label;
        Control = control;
    }
}

/// <summary>Ligações entre os controles de um ajuste e o perfil.</summary>
public static class Binder
{
    /// <summary>
    /// Um seletor segmentado: cada opção é um rádio no mesmo grupo. O grupo
    /// é único por controle, então dois segmentados na mesma tela não se
    /// atrapalham.
    /// </summary>
    public static Field<T> Segmented<T>(
        string label,
        FrameworkElement owner,
        IReadOnlyList<Pick<T>> picks,
        Func<T> get,
        Action<T> set,
        Action? changed = null)
    {
        var group = "seg-" + Guid.NewGuid().ToString("N");
        var border = new System.Windows.Controls.Border
        {
            Style = Theme.Style("SegmentHost"),
        };
        var panel = new System.Windows.Controls.WrapPanel();
        border.Child = panel;

        foreach (var pick in picks)
        {
            var radio = new System.Windows.Controls.RadioButton
            {
                Content = pick.Label,
                GroupName = group,
                Style = Theme.Style("Segment"),
                IsChecked = EqualityComparer<T>.Default.Equals(pick.Value, get()),
            };
            var value = pick.Value;
            radio.Checked += (_, _) =>
            {
                set(value);
                changed?.Invoke();
            };
            panel.Children.Add(radio);
        }

        owner.RegisterName(group.Replace("-", "_"), border);
        return new Field<T>(label, border);
    }

    /// <summary>Um combo com as opções dadas.</summary>
    public static Field<T> Combo<T>(
        string label,
        IReadOnlyList<Pick<T>> picks,
        Func<T> get,
        Action<T> set,
        Action? changed = null)
    {
        var combo = new System.Windows.Controls.ComboBox
        {
            Style = Theme.Style("Combo"),
            Width = 220,
            HorizontalAlignment = HorizontalAlignment.Left,
            ItemsSource = picks.Select(p => p.Label).ToArray(),
            SelectedIndex = Math.Max(0, IndexOf(picks, get())),
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0) return;
            set(picks[combo.SelectedIndex].Value);
            changed?.Invoke();
        };
        return new Field<T>(label, combo);
    }

    public static Field<bool> Switch(string label, Func<bool> get, Action<bool> set, Action? changed = null)
    {
        var box = new System.Windows.Controls.CheckBox
        {
            Style = Theme.Style("Switch"),
            IsChecked = get(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var text = new System.Windows.Controls.TextBlock
        {
            Text = label,
            Style = Theme.Style("TextMuted"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };
        var panel = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        panel.Children.Add(box);
        panel.Children.Add(text);
        box.Checked += (_, _) => { set(true); changed?.Invoke(); };
        box.Unchecked += (_, _) => { set(false); changed?.Invoke(); };
        return new Field<bool>(string.Empty, panel);
    }

    public static Field<string> Text(string label, Func<string> get, Action<string> set, Action? changed = null, int width = 330)
    {
        var box = new System.Windows.Controls.TextBox
        {
            Style = Theme.Style("TextField"),
            Text = get(),
            Width = width,
        };
        box.TextChanged += (_, _) => { set(box.Text); changed?.Invoke(); };
        return new Field<string>(label, box);
    }

    static int IndexOf<T>(IReadOnlyList<Pick<T>> picks, T value)
    {
        for (int i = 0; i < picks.Count; i++)
            if (EqualityComparer<T>.Default.Equals(picks[i].Value, value))
                return i;
        return -1;
    }
}
