using System.Windows;

namespace JayLu;

/// <summary>Acesso único aos recursos de tema (um look por elemento).</summary>
public static class Theme
{
    public static object Get(string key) => Application.Current.TryFindResource(key)!;

    public static Style Style(string key) => (Style)Get(key);
}
