using System.Globalization;
using System.Windows;
using System.Windows.Markup;

namespace JayLu;

/// <summary>Composição do aplicativo: um WPF sem janela inicial.</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // WPF diz o contrário desde o .NET 4.6, mas toolkits e mais de um
        // processo no mesmo usuário ainda embaralham a cultura e a formatação.
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentUICulture.IetfLanguageTag)));

        base.OnStartup(e);
        new MainWindow().Show();
    }
}
