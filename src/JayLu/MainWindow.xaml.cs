using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using JayLu.Models;
using JayLu.Services;

namespace JayLu;

public partial class MainWindow : Window
{
    sealed class Row : INotifyPropertyChanged
    {
        readonly LaunchProfile _profile;
        public ProfileEntry Entry { get; }

        public Row(ProfileEntry entry)
        {
            Entry = entry;
            _profile = entry.Profile;
        }

        public string Name => _profile.Name;
        public string ConsoleTag => _profile.Console == ConsoleKind.SeriesS ? "S" : "X";

        public event PropertyChangedEventHandler? PropertyChanged;
        public void Touch(LaunchProfile p)
        {
            Raise(nameof(Name));
            Raise(nameof(ConsoleTag));
        }
        void Raise(string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    readonly ProfileStore _store;
    readonly LaunchBuilder _builder;
    readonly AppConfig _config;
    readonly ObservableCollection<Row> _rows = new();
    Row? _current;
    GameSession? _session;
    LaunchBuilder.Built? _built;
    bool _loading;
    bool _dirty;

    static string AppDir => AppContext.BaseDirectory;
    static string ProfilesDir => Path.Combine(AppDir, "profiles");

    public static readonly RoutedUICommand Launch = new("Abrir o jogo", nameof(Launch), typeof(MainWindow));
    public static readonly RoutedUICommand ShowPlay = new("Aba Jogar", nameof(ShowPlay), typeof(MainWindow));
    public static readonly RoutedUICommand ShowSettings = new("Aba Ajustes", nameof(ShowSettings), typeof(MainWindow));
    public static readonly RoutedUICommand ShowAdvanced = new("Aba Avançado", nameof(ShowAdvanced), typeof(MainWindow));
    public static readonly RoutedUICommand ShowTools = new("Aba Problemas", nameof(ShowTools), typeof(MainWindow));
    public static readonly RoutedUICommand ShowHardware = new("Aba Meu PC", nameof(ShowHardware), typeof(MainWindow));
    public static readonly RoutedUICommand ShowUpdate = new("Aba Atualização", nameof(ShowUpdate), typeof(MainWindow));

    /// <summary>
    /// Sobe a partir da pasta do executável procurando o jogo e o runtime:
    /// funciona tanto rodando do build quanto da raiz do repositório.
    /// </summary>
    static IEnumerable<string> Upwards()
    {
        var dir = new DirectoryInfo(AppDir);
        for (int depth = 0; depth < 7 && dir is not null; depth++, dir = dir.Parent)
            yield return dir.FullName;
    }

    static string FindGameDir()
    {
        foreach (var dir in Upwards())
        {
            var direct = Path.Combine(dir, "game");
            if (File.Exists(Path.Combine(direct, LaunchBuilder.GameExeName)))
                return direct;
            if (File.Exists(Path.Combine(dir, LaunchBuilder.GameExeName)))
                return dir;
            var nested = Path.Combine(direct, "game");
            if (File.Exists(Path.Combine(nested, LaunchBuilder.GameExeName)))
                return nested;
        }
        return string.Empty;
    }

    static string FindRuntimeRoot()
    {
        // Primeiro os ancestrais (build dentro do runtime), depois irmãos
        // como `larp-run` a partir da raiz do repositório.
        foreach (var dir in Upwards())
            if (HasEngine(dir))
                return dir;

        var roots = new[] { AppDir, Path.Combine(AppDir, ".."), Path.Combine(AppDir, "..", "..") }
            .Select(p => { try { return Path.GetFullPath(p); } catch (Exception) { return null; } })
            .Where(p => p is not null)
            .Distinct();

        foreach (var root in roots)
        {
            var parent = Path.GetDirectoryName(root!);
            if (parent is null) continue;
            foreach (var name in new[] { "*-run", "larp*", "game", "engine" })
                foreach (var candidate in Directory.EnumerateDirectories(parent, name))
                    if (HasEngine(candidate))
                        return candidate;
        }
        return string.Empty;
    }

    /// <summary>A pasta tem um motor utilizável (larp.exe ou jaylu.exe, em bin\ ou na raiz)?</summary>
    static bool HasEngine(string dir) =>
        LaunchProfile.HasEngineExe(Path.Combine(dir, "bin"))
        || LaunchProfile.HasEngineExe(dir);

    public MainWindow()
    {
        InitializeComponent();

        _store = new ProfileStore(ProfilesDir);
        _builder = new LaunchBuilder();
        _config = AppConfig.Load(AppDir);

        _store.SeedIfEmpty(FindRuntimeRoot(), FindGameDir());
        LoadProfiles();

        Profiles.ItemsSource = _rows;
        if (_rows.Count > 0)
            Profiles.SelectedIndex = 0;

        Closing += OnClosing;
        Loaded += (_, _) => TabPlay.Focus();
    }

    // ============ perfis ============

    void LoadProfiles()
    {
        _rows.Clear();
        foreach (var entry in _store.Load().OrderBy(e => e.Profile.Name, StringComparer.CurrentCultureIgnoreCase))
            _rows.Add(new Row(entry));
    }

    void ProfileSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (_dirty && _current is not null) Persist(_current);
        _current = Profiles.SelectedItem as Row;
        _note = null;
        BuildDetail();
    }

    void Persist(Row row)
    {
        // O arquivo acompanha o nome: renomear move o perfil em vez de deixar
        // o arquivo antigo para trás.
        var named = _store.SaveNamed(row.Entry);
        if (!string.Equals(named.FilePath, row.Entry.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            var index = _rows.IndexOf(row);
            if (index >= 0)
            {
                row = new Row(named);
                _rows[index] = row;
                Profiles.SelectedItem = row;
                _current = row;
            }
        }

        row.Touch(row.Entry.Profile);
        _dirty = false;
    }

    void NewProfile(object sender, ExecutedRoutedEventArgs e) => NewProfileClicked(sender, e);
    void SaveProfile(object sender, ExecutedRoutedEventArgs e) => SaveClicked(sender, e);
    void LaunchCommand(object sender, ExecutedRoutedEventArgs e) => LaunchClicked(sender, e);
    void PlayCommand(object sender, ExecutedRoutedEventArgs e) => SelectTab(TabPlay);
    void SettingsCommand(object sender, ExecutedRoutedEventArgs e) => SelectTab(TabSettings);
    void AdvancedCommand(object sender, ExecutedRoutedEventArgs e) => SelectTab(TabAdvanced);
    void ToolsCommand(object sender, ExecutedRoutedEventArgs e) => SelectTab(TabTools);
    void HardwareCommand(object sender, ExecutedRoutedEventArgs e) => SelectTab(TabHardware);
    void UpdateCommand(object sender, ExecutedRoutedEventArgs e) => SelectTab(TabUpdate);

    void SelectTab(RadioButton tab)
    {
        tab.IsChecked = true;
        tab.Focus();
    }

    void NewProfileClicked(object sender, RoutedEventArgs e)
    {
        if (_dirty && _current is not null) Persist(_current);
        var template = _current?.Entry.Profile ?? new LaunchProfile { GameDir = FindGameDir() };
        var name = UniqueName("Novo perfil");
        var clone = template.Clone(name);
        var path = _store.SaveAsNew(clone);

        var row = new Row(new ProfileEntry(path, clone));
        _rows.Add(row);
        SortRows(row);
        _loading = true;
        Profiles.SelectedItem = row;
        _loading = false;
        _current = row;
        _dirty = false;
        BuildDetail();
        Note($"Perfil “{name}” criado como cópia do atual.");
    }

    string UniqueName(string stem)
    {
        var taken = _rows.Select(r => r.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        if (!taken.Contains(stem)) return stem;
        for (int n = 2; ; n++)
            if (!taken.Contains($"{stem} {n}"))
                return $"{stem} {n}";
    }

    void SortRows(Row? select = null)
    {
        var keep = select ?? _current;
        var sorted = _rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        _rows.Clear();
        foreach (var r in sorted) _rows.Add(r);
        if (keep is not null)
            Profiles.SelectedItem = keep;
    }

    void DuplicateClicked(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        if (_dirty) Persist(_current);
        var clone = _current.Entry.Profile.Clone(UniqueName(_current.Name + " cópia"));
        var path = _store.SaveAsNew(clone);
        var row = new Row(new ProfileEntry(path, clone));
        _rows.Add(row);
        SortRows(row);
        _loading = true;
        Profiles.SelectedItem = row;
        _loading = false;
        _current = row;
        BuildDetail();
    }

    void DeleteClicked(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        var answer = MessageBox.Show(this, $"Excluir o perfil “{_current.Name}”?", "Excluir perfil",
            MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (answer != MessageBoxResult.OK) return;
        _store.Delete(_current.Entry);
        _rows.Remove(_current);
        _current = null;
        _dirty = false;
        if (_rows.Count > 0)
        {
            Profiles.SelectedIndex = 0;
            if (_current is null) BuildDetail();
        }
        else
            BuildDetail();
    }

    void SaveClicked(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        Persist(_current);
        Note("Perfil salvo.");
    }

    void Touch()
    {
        _dirty = true;
        if (_current is not null) UpdateFooter();
    }

    /// <summary>Uma nota curta no rodapé (sai quando o rodapé é reescrito).</summary>
    void Note(string line)
    {
        _note = line;
        if (_session is null) UpdateFooter();
    }

    string? _note;

    // ============ abas ============

    void TabChanged(object sender, RoutedEventArgs e) => BuildDetail();

    void BuildDetail()
    {
        if (Detail is null) return; // o XAML ainda não terminou
        _loading = true;
        Detail.Children.Clear();
        if (_current is null)
        {
            var empty = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 40, 0, 0),
            };
            empty.Children.Add(new TextBlock { Text = "Nenhum perfil", Style = Theme.Style("SectionTitle") });
            empty.Children.Add(new TextBlock
            {
                Text = "Um perfil guarda a pasta do motor, a do jogo e como abrir. Crie um para começar.",
                Style = Theme.Style("TextMuted"),
                MaxWidth = 380,
                Margin = new Thickness(0, 8, 0, 14),
            });
            var create = new Button { Style = Theme.Style("SecondaryButton"), Content = "Criar perfil" };
            create.Click += NewProfileClicked;
            empty.Children.Add(create);
            Detail.Children.Add(empty);
            _loading = false;
            UpdateFooter();
            return;
        }

        try
        {
            if (TabPlay.IsChecked == true) BuildPlay();
            else if (TabSettings.IsChecked == true) BuildSettings();
            else if (TabAdvanced.IsChecked == true) BuildAdvanced();
            else if (TabHardware.IsChecked == true) BuildHardware();
            else if (TabUpdate.IsChecked == true) BuildUpdate();
            else BuildTools();
        }
        catch (Exception ex)
        {
            Detail.Children.Add(new TextBlock { Text = ex.ToString(), Style = Theme.Style("TextFaint") });
        }

        UpdateFooter();
        _loading = false;
    }

    // ============ aba Jogar ============

    void BuildPlay()
    {
        var p = _current!.Entry.Profile;

        Detail.Children.Add(Header("Nome do perfil"));
        var nameBox = new TextBox
        {
            Style = Theme.Style("TextField"),
            Text = p.Name,
            MaxWidth = 330,
            HorizontalAlignment = HorizontalAlignment.Left,
            FontSize = (double)Theme.Get("FontMd"),
        };
        nameBox.TextChanged += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(nameBox.Text)) return;
            p.Name = nameBox.Text.Trim();
            _current.Touch(p);
            Touch();
        };
        Detail.Children.Add(nameBox);
        Detail.Children.Add(new Border { Style = Theme.Style("HRule"), Margin = new Thickness(0, 12, 0, 12) });

        Detail.Children.Add(Header("Observação"));
        var noteBox = new TextBox
        {
            Style = Theme.Style("TextField"),
            Text = p.Note,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 62,
            MaxWidth = 520,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Top,
        };
        noteBox.TextChanged += (_, _) =>
        {
            p.Note = noteBox.Text;
            Touch();
        };
        Detail.Children.Add(noteBox);

        Detail.Children.Add(Header("Pasta do jogo"));
        Detail.Children.Add(PathRow(
            () => p.GameDir,
            v => { p.GameDir = v; Touch(); },
            () => Browse(() => p.GameDir, v => { p.GameDir = v; Touch(); })));

        Detail.Children.Add(Header("Pasta do motor (onde está o larp.exe ou jaylu.exe)"));
        Detail.Children.Add(PathRow(
            () => p.RuntimeRoot,
            v => { p.RuntimeRoot = v; Touch(); },
            () => Browse(() => p.RuntimeRoot, v => { p.RuntimeRoot = v; Touch(); })));

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        var checks = new StackPanel();
        checks.Children.Add(Check("Gravar o settings.ini a partir deste perfil",
            () => p.WriteSettingsIni,
            v => { p.WriteSettingsIni = v; Touch(); }));
        Detail.Children.Add(checks);
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("TextFaint"),
            Text = "O settings.ini fica na pasta de dados do runtime e o jogo escreve nele também. Com isto desligado, " +
                   "valem os ajustes que já estão no arquivo.",
            MaxWidth = 520,
            Margin = new Thickness(0, 4, 0, 0),
        });
    }

    void DocumentedSettings() => Touch();

    UIElement PathRow(Func<string> get, Action<string> set, Action browse)
    {
        var panel = new DockPanel { LastChildFill = true };
        var button = new Button
        {
            Style = Theme.Style("SecondaryButton"),
            Content = "Procurar",
            Margin = new Thickness(8, 0, 0, 0),
        };
        button.Click += (_, _) => browse();
        DockPanel.SetDock(button, Dock.Right);
        panel.Children.Add(button);

        var box = new TextBox
        {
            Style = Theme.Style("TextField"),
            Text = get(),
        };
        box.TextChanged += (_, _) => set(box.Text);
        panel.Children.Add(box);
        return panel;
    }

    void Browse(Func<string> get, Action<string> set)
        => BrowseInto(get, set);

    void BrowseInto(Func<string> get, Action<string> set)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Escolher pasta", Multiselect = false };
        if (Directory.Exists(get())) dialog.InitialDirectory = get();
        if (dialog.ShowDialog(this) == true)
            set(dialog.FolderName);
    }

    /// <summary>Um interruptor com o rótulo ao lado, num painel só.</summary>
    Border Check(string label, Func<bool> get, Action<bool> set)
    {
        var box = new CheckBox
        {
            Style = Theme.Style("Switch"),
            IsChecked = get(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var text = new TextBlock
        {
            Text = label,
            Style = Theme.Style("Text"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(box);
        panel.Children.Add(text);
        box.Checked += (_, _) => set(true);
        box.Unchecked += (_, _) => set(false);
        return new Border { Child = panel, Margin = new Thickness(0, 0, 0, 4) };
    }

    // ============ aba Ajustes ============

    void BuildSettings()
    {
        var p = _current!.Entry.Profile;

        AddField(Binder.Segmented("Console", this, Options.Consoles, () => p.Console, v => p.Console = v, Touch));
        AddField(Binder.Segmented("Modo de tela", this, Options.Displays, () => p.DisplayMode, v => p.DisplayMode = v, Touch));
        AddField(Binder.Combo("Resolução de saída", Options.Resolutions, () => p.Resolution, v => p.Resolution = v, Touch));
        AddField(Binder.Segmented("Limite de quadros", this, Options.FrameRates, () => p.FrameRate, v => p.FrameRate = v, Touch));        AddField(Binder.Segmented("Orçamento de memória de streaming", this, Options.Budgets, () => p.StreamBudgetMb, v => p.StreamBudgetMb = v, Touch));

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        AddField(Binder.Segmented("Upscaler", this, Options.Upscalers, () => p.Upscaler, v => p.Upscaler = v, Touch));
        AddField(Binder.Combo("Modo do upscaler (resolução de renderização)", Options.Scales, () => p.UpscalerScale, v => p.UpscalerScale = v, Touch));
        AddField(Binder.Segmented("Geração de quadros", this, Options.FrameGen, () => p.FrameGeneration, v => p.FrameGeneration = v, Touch));
        AddField(Binder.Combo("Detalhe das texturas", Options.Textures, () => p.TextureDetail, v => p.TextureDetail = v, Touch));

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        AddField(Binder.Segmented("Controles", this, Options.Controls, () => p.Controls, v => p.Controls = v, Touch));
        AddField(Binder.Combo("Ícones de botão", Options.Prompts, () => p.Prompts, v => p.Prompts = v, Touch));
        AddField(Binder.Switch("Saída em HDR", () => p.Hdr, v => p.Hdr = v, Touch));
    }

    void AddField<T>(Field<T> field)
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 16),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        if (field.Label.Length > 0)
            panel.Children.Add(new TextBlock
            {
                Text = field.Label,
                Style = Theme.Style("TextMuted"),
                Margin = new Thickness(0, 0, 0, 6),
            });
        panel.Children.Add(field.Control);
        Detail.Children.Add(panel);
    }

    // ============ aba Avançado ============

    void BuildAdvanced()
    {
        var p = _current!.Entry.Profile;

        AddField(Binder.Segmented("Como abrir", this, Options.Modes, () => p.Mode, v => p.Mode = v, Touch));
        AddField(Binder.Segmented("Orçamento de memória da placa", this, Options.Budgets, () => p.CardBudgetMb, v => p.CardBudgetMb = v, Touch));
        AddField(Binder.Segmented("Enquanto o jogo roda", this, Options.Extras, () => p.Extras, v => p.Extras = v, Touch));

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        AddField(Binder.Switch("Desbloquear geração de quadros em placas RTX 30",
            () => p.FrameGenUnlocker, v => p.FrameGenUnlocker = v, Touch));
        AddField(Binder.Switch("Recusar DLLs do sistema que a camada não conhece",
            () => p.RefuseHostDlls, v => p.RefuseHostDlls = v, Touch));
        AddField(Binder.Switch("Pular a introdução (vai direto ao menu)",
            () => p.SkipIntro, v => p.SkipIntro = v, Touch));
        AddField(Binder.Switch("Desligar o watchdog de 30 s do título (stall longo não vira crash)",
            () => p.StopTitleWatchdog, v => p.StopTitleWatchdog = v, Touch));

        Detail.Children.Add(Header("Argumentos extras para o motor"));
        var args = new TextBox
        {
            Style = Theme.Style("TextField"),
            Text = p.ExtraArguments,
            FontFamily = (FontFamily)Theme.Get("MonoFont"),
        };
        args.TextChanged += (_, _) => { p.ExtraArguments = args.Text; Touch(); };
        Detail.Children.Add(args);
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("TextFaint"),
            Text = "Entram depois dos argumentos do perfil. Exemplo: --unimplemented zero",
            Margin = new Thickness(0, 4, 0, 0),
        });

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        Detail.Children.Add(Header("Qualidade no título"));
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("TextFaint"),
            Text = "Escrito em [untested] do settings.ini. São ajustes do próprio jogo com os valores exatos que o motor aceita.",
            MaxWidth = 520,
            Margin = new Thickness(0, 0, 0, 12),
        });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        int row = 0;
        foreach (var (key, label, values) in LaunchBuilder.QualityKeys)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var text = new TextBlock
            {
                Text = label,
                Style = Theme.Style("TextMuted"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8),
            };
            Grid.SetRow(text, row);
            grid.Children.Add(text);

            var picks = new List<Pick<string>> { new(string.Empty, "Do jogo") };
            picks.AddRange(values.Select(v => new Pick<string>(v, v)));
            var combo = Binder.Combo(string.Empty, picks, () => p.Quality.GetValueOrDefault(key, string.Empty),
                v =>
                {
                    if (v.Length == 0) p.Quality.Remove(key);
                    else p.Quality[key] = v;
                    Touch();
                });
            combo.Control.Margin = new Thickness(0, 0, 0, 8);
            combo.Control.Width = 160;
            Grid.SetRow(combo.Control, row);
            Grid.SetColumn(combo.Control, 1);
            grid.Children.Add(combo.Control);
            row++;
        }
        Detail.Children.Add(grid);
    }

    // ============ aba Meu PC ============

    Hardware? _hardware;
    Recommendation? _recommendation;

    void BuildHardware()
    {
        _hardware ??= HardwareProbe.Read();
        _recommendation ??= Advisor.For(_hardware);

        Detail.Children.Add(Header("Esta máquina"));
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("Text"),
            Text = _hardware.Summary,
            Margin = new Thickness(0, 0, 0, 4),
        });
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("TextFaint"),
            Text = $"{_hardware.CpuName} · {_hardware.CpuCores} núcleos · Windows {_hardware.OsVersion}",
            Margin = new Thickness(0, 0, 0, 14),
        });

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        Detail.Children.Add(Header("Recomendação para esta máquina"));
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("SectionTitle"),
            Text = _recommendation.Headline,
            Margin = new Thickness(0, 0, 0, 6),
        });
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("TextMuted"),
            Text = _recommendation.Why,
            MaxWidth = 560,
            Margin = new Thickness(0, 0, 0, 12),
        });

        foreach (var line in _recommendation.Advice)
            Detail.Children.Add(Bullet(line));

        var apply = new Button
        {
            Style = Theme.Style("PrimaryButton"),
            Content = "Usar a configuração recomendada",
            Margin = new Thickness(0, 12, 0, 16),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        apply.Click += (_, _) =>
        {
            if (_current is null) return;
            Advisor.Apply(_recommendation, _current.Entry.Profile);
            Touch();
            BuildDetail();
            Note("Configuração recomendada aplicada a este perfil. Salve se quiser guardar.");
        };
        Detail.Children.Add(apply);

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        Detail.Children.Add(Header("Antes de abrir"));
        var found = _current is null
            ? Array.Empty<Diagnosis.Problem>()
            : Diagnosis.BeforeLaunch(_current.Entry.Profile, _hardware);
        if (found.Count == 0)
        {
            Detail.Children.Add(new TextBlock
            {
                Style = Theme.Style("TextMuted"),
                Text = "Nada pendente para esta máquina e este perfil.",
            });
            return;
        }

        foreach (var problem in found)
        {
            var card = new Border { Style = Theme.Style("InsetCard"), Margin = new Thickness(0, 0, 0, 10) };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = problem.Title,
                Style = Theme.Style("Text"),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4),
            });
            stack.Children.Add(new TextBlock
            {
                Text = problem.Why,
                Style = Theme.Style("TextMuted"),
                MaxWidth = 520,
            });
            foreach (var step in problem.Steps)
                stack.Children.Add(Bullet(step, small: true));
            card.Child = stack;
            Detail.Children.Add(card);
        }
    }

    TextBlock Bullet(string text, bool small = false)
    {
        var block = new TextBlock
        {
            Style = Theme.Style(small ? "TextFaint" : "TextMuted"),
            Text = "•  " + text,
            Margin = new Thickness(0, 2, 0, 2),
            MaxWidth = 560,
        };
        return block;
    }

    // ============ aba Atualização ============

    void BuildUpdate()
    {
        var p = _current!.Entry.Profile;

        Detail.Children.Add(Header("Motor de compatibilidade"));
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("TextMuted"),
            Text = "O motor que faz o jogo rodar no PC é baixado de um repositório público e compilado aqui. " +
                   "Atualizar traz correções de quem mantém o projeto.",
            MaxWidth = 560,
            Margin = new Thickness(0, 0, 0, 12),
        });

        Detail.Children.Add(new TextBlock { Style = Theme.Style("TextFaint"), Text = "Repositório" });
        var repo = new TextBox
        {
            Style = Theme.Style("TextField"),
            Text = _config.RepoUrl.Length > 0 ? _config.RepoUrl : Updater.DefaultRepo,
            Margin = new Thickness(0, 4, 0, 12),
        };
        repo.TextChanged += (_, _) => _config.RepoUrl = repo.Text.Trim();
        Detail.Children.Add(repo);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var check = new Button { Style = Theme.Style("SecondaryButton"), Content = "Verificar atualização" };
        check.Click += (_, _) => RunUpdate(checkOnly: true);
        var update = new Button { Style = Theme.Style("PrimaryButton"), Content = "Atualizar e compilar", Margin = new Thickness(8, 0, 0, 0) };
        update.Click += (_, _) => RunUpdate(checkOnly: false);
        var rollback = new Button { Style = Theme.Style("GhostButton"), Content = "Voltar à versão anterior", Margin = new Thickness(8, 0, 0, 0) };
        rollback.Click += (_, _) => RollbackEngine();
        row.Children.Add(check);
        row.Children.Add(update);
        row.Children.Add(rollback);
        Detail.Children.Add(row);

        if (!Updater.GitAvailable())
            Detail.Children.Add(new TextBlock
            {
                Style = Theme.Style("TextFaint"),
                Text = "O Git não está instalado. Instale em git-scm.com e abra o JayLu de novo para o botão funcionar.",
                MaxWidth = 560,
                Margin = new Thickness(0, 0, 0, 12),
            });

        _updateOutput = new TextBox
        {
            Style = Theme.Style("TextField"),
            IsReadOnly = true,
            AcceptsReturn = true,
            Height = 200,
            FontFamily = (FontFamily)Theme.Get("MonoFont"),
            FontSize = (double)Theme.Get("FontSm"),
            TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Detail.Children.Add(_updateOutput);

        if (Directory.Exists(Updater.SourceDir(p.RuntimeRoot)))
        {
            var openSource = new Button
            {
                Style = Theme.Style("GhostButton"),
                Content = "Abrir a pasta do código",
                Margin = new Thickness(0, 8, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            openSource.Click += (_, _) =>
                Process.Start(new ProcessStartInfo("explorer.exe", Updater.SourceDir(p.RuntimeRoot)) { UseShellExecute = true });
            Detail.Children.Add(openSource);
        }
    }

    TextBox? _updateOutput;
    bool _updating;

    void RunUpdate(bool checkOnly)
    {
        if (_updating || _current is null) return;
        var p = _current.Entry.Profile;
        if (!Updater.GitAvailable())
        {
            MessageBox.Show(this, "O Git não está instalado nesta máquina.", "Atualização",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _updating = true;
        if (_updateOutput is not null) _updateOutput.Clear();
        _config.RuntimeRoot = p.RuntimeRoot;
        _config.Save(AppDir);

        var updater = new Updater(line => Dispatcher.InvokeAsync(() => AppendUpdate(line)));
        Task.Run(() =>
        {
            try
            {
                var sync = updater.Sync(p.RuntimeRoot, _config.RepoUrl);
                if (sync.Error is not null)
                {
                    Dispatcher.InvokeAsync(() => AppendUpdate("Falhou: " + sync.Error));
                    return;
                }
                Dispatcher.InvokeAsync(() => AppendUpdate($"Código na versão {sync.Commit}."));

                if (checkOnly)
                {
                    Dispatcher.InvokeAsync(() => AppendUpdate("Verificação concluída. Use Atualizar e compilar para aplicar e compilar."));
                    return;
                }

                if (!updater.Build(p.RuntimeRoot, out var build))
                {
                    Dispatcher.InvokeAsync(() =>
                    {
                        AppendUpdate("A compilação falhou. Nada mudou no jogo.");
                        AppendUpdate(build);
                    });
                    return;
                }

                if (updater.Install(p.RuntimeRoot, out var install))
                    Dispatcher.InvokeAsync(() => AppendUpdate("Pronto. O motor foi atualizado."));
                else
                    Dispatcher.InvokeAsync(() => AppendUpdate("Compilou, mas a troca falhou: " + install));
            }
            finally
            {
                _updating = false;
                Dispatcher.InvokeAsync(() => Note("Atualização concluída."));
            }
        });
    }

    void AppendUpdate(string line)
    {
        if (_updateOutput is null) return;
        _updateOutput.AppendText(line + Environment.NewLine);
        _updateOutput.ScrollToEnd();
    }

    void RollbackEngine()
    {
        if (_current is null) return;
        var updater = new Updater(_ => { });
        if (updater.Rollback(_current.Entry.Profile.RuntimeRoot, out var why))
            Note("Voltou à versão anterior do motor.");
        else
            MessageBox.Show(this, why, "Voltar", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ============ aba Problemas ============

    void BuildTools()
    {
        var p = _current!.Entry.Profile;

        if (_lastProblem is { } problem)
        {
            Detail.Children.Add(Header("Última vez que o jogo fechou"));
            Detail.Children.Add(new TextBlock
            {
                Style = Theme.Style("SectionTitle"),
                Text = problem.Title,
                Margin = new Thickness(0, 0, 0, 6),
            });
            Detail.Children.Add(new TextBlock { Style = Theme.Style("TextMuted"), Text = problem.What, MaxWidth = 560 });
            Detail.Children.Add(new TextBlock
            {
                Style = Theme.Style("TextFaint"),
                Text = "O que fazer",
                Margin = new Thickness(0, 10, 0, 4),
            });
            for (int i = 0; i < problem.Steps.Count; i++)
                Detail.Children.Add(Bullet($"{i + 1}. {problem.Steps[i]}"));

            var details = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 4) };
            var full = new Button { Style = Theme.Style("SecondaryButton"), Content = "Ver detalhes técnicos e o registro" };
            full.Click += (_, _) => TextWindow.ShowFor(this, problem.Title, Diagnosis.AsText(problem, _lastEvidence ?? string.Empty));
            details.Children.Add(full);
            Detail.Children.Add(details);
            Detail.Children.Add(new Border { Style = Theme.Style("HRule") });
        }

        Detail.Children.Add(Header("Estado do motor"));
        var state = new StackPanel();
        bool haveRuntime = Directory.Exists(p.BinPath);
        var exeName = Path.GetFileName(p.ExePath);
        state.Children.Add(Diagnostic($"motor ({exeName})", File.Exists(p.ExePath)));
        state.Children.Add(Diagnostic("shader-replace", Directory.Exists(Path.Combine(p.BinPath, "shader-replace"))));
        state.Children.Add(Diagnostic("D3D12\\D3D12Core.dll", File.Exists(Path.Combine(p.BinPath, "D3D12", "D3D12Core.dll"))));
        state.Children.Add(Diagnostic("dlss\\nvngx_dlss.dll", File.Exists(Path.Combine(p.BinPath, "dlss", "nvngx_dlss.dll"))));
        state.Children.Add(Diagnostic("pasta do jogo", File.Exists(p.GameExePath)));
        Detail.Children.Add(state);

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        Detail.Children.Add(Header("Shader heap da NVIDIA"));
        var heap = new StackPanel { Orientation = Orientation.Horizontal };
        var run1024 = new Button { Style = Theme.Style("SecondaryButton"), Content = "Aplicar 1 GiB (8 GB de VRAM)" };
        run1024.Click += (_, _) => Task.Run(() => ApplyHeap(p, 1024));
        var run2048 = new Button { Style = Theme.Style("SecondaryButton"), Content = "Aplicar 2 GiB (12 GB ou mais)", Margin = new Thickness(8, 0, 0, 0) };
        run2048.Click += (_, _) => Task.Run(() => ApplyHeap(p, 2048));
        var checkHeap = new Button { Style = Theme.Style("GhostButton"), Content = "Consultar", Margin = new Thickness(4, 0, 0, 0) };
        checkHeap.Click += (_, _) => Task.Run(() => RunCommand(p, "nv-profile", TimeSpan.FromSeconds(30)));
        heap.Children.Add(run1024);
        heap.Children.Add(run2048);
        heap.Children.Add(checkHeap);
        Detail.Children.Add(heap);
        Detail.Children.Add(new TextBlock
        {
            Style = Theme.Style("TextFaint"),
            Text = "O Windows pede confirmação de administrador. Sem o valor aplicado, o jogo cai com 0x887A0005 " +
                   "depois da tela de carregamento.",
            MaxWidth = 520,
            Margin = new Thickness(0, 6, 0, 0),
        });

        if (!haveRuntime)
        {
            Detail.Children.Add(new TextBlock
            {
                Style = Theme.Style("TextMuted"),
                Text = "Escolha a pasta do motor na aba Jogar para liberar as ferramentas.",
                Margin = new Thickness(0, 10, 0, 0),
            });
        }

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        Detail.Children.Add(Header("Pacote de logs"));
        var zip = new Button { Style = Theme.Style("SecondaryButton"), Content = "Gerar pacote sanitizado" };
        zip.Click += (_, _) => Task.Run(() => RunCommand(p, "zip-logs", TimeSpan.FromMinutes(2)));
        Detail.Children.Add(zip);

        Detail.Children.Add(new Border { Style = Theme.Style("HRule") });

        Detail.Children.Add(Header("Pasta de perfis"));
        Detail.Children.Add(new TextBlock { Style = Theme.Style("Mono"), Text = ProfilesDir });
        var open = new Button { Style = Theme.Style("GhostButton"), Content = "Abrir pasta", Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        open.Click += (_, _) => Process.Start(new ProcessStartInfo("explorer.exe", ProfilesDir) { UseShellExecute = true });
        Detail.Children.Add(open);

        var log = new Button { Style = Theme.Style("GhostButton"), Content = "Abrir pasta dos lançamentos", Margin = new Thickness(0, 2, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        log.Click += (_, _) =>
        {
            Directory.CreateDirectory(RunsDir);
            Process.Start(new ProcessStartInfo("explorer.exe", RunsDir) { UseShellExecute = true });
        };
        Detail.Children.Add(log);
    }

    

    static Border Diagnostic(string label, bool ok)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
        panel.Children.Add(new TextBlock
        {
            Text = ok ? "ok" : "falta",
            FontSize = (double)Theme.Get("FontXs"),
            Width = 46,
            Foreground = (Brush)Theme.Get(ok ? "SuccessBrush" : "DangerBrush"),
        });
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontFamily = (FontFamily)Theme.Get("MonoFont"),
            FontSize = (double)Theme.Get("FontSm"),
            Foreground = (Brush)Theme.Get("TextMutedBrush"),
        });
        return new Border { Child = panel };
    }

    void ApplyHeap(LaunchProfile p, int mb) =>
        RunCommand(p, $"nv-profile --mb {mb}", TimeSpan.FromMinutes(2), elevated: true);

    /// <summary>Roda um subcomando do motor e abre o resultado numa janela de texto.</summary>
    void RunCommand(LaunchProfile p, string arguments, TimeSpan timeout, bool elevated = false)
    {
        try
        {
            var info = new ProcessStartInfo(p.ExePath, arguments)
            {
                WorkingDirectory = p.BinPath,
                UseShellExecute = elevated,
                CreateNoWindow = !elevated,
                RedirectStandardOutput = !elevated,
                RedirectStandardError = !elevated,
            };
            if (elevated) info.Verb = "runas";

            using var process = Process.Start(info)!;
            if (elevated)
            {
                Note($"Ação elevada iniciada: motor {arguments}");
                return;
            }

            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit((int)timeout.TotalMilliseconds))
            {
                try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            }

            var output = stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult();
            if (process.ExitCode != 0 && output.Length == 0)
                output = $"o comando terminou com {process.ExitCode}";
            Dispatcher.Invoke(() => TextWindow.ShowFor(this, $"motor {arguments}", output.Length == 0 ? "(sem saída)" : output));
        }
        catch (Exception e)
        {
            Dispatcher.Invoke(() => Note($"Falhou: {e.Message}"));
        }
    }

    // ============ lançamento ============

    static string RunsDir => Path.Combine(ProfilesDir, "runs");

    void LaunchClicked(object sender, RoutedEventArgs e)
    {
        if (_session is { Running: true })
        {
            StopClicked(sender, e);
            return;
        }
        if (_current is null) return;

        var profile = _current.Entry.Profile;
        var problems = profile.Problems();
        if (problems.Count > 0)
        {
            MessageBox.Show(this, string.Join(Environment.NewLine, problems), "Não dá para abrir",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Persist(_current);

        try
        {
            _built = _builder.Build(profile);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Não dá para abrir", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        var logPath = Path.Combine(RunsDir, $"{stamp}_{Safe(profile.Name)}.log");
        // O que o jogo escreve (stderr) fica em arquivo à parte.
        var stderrPath = Path.Combine(RunsDir, $"{stamp}_{Safe(profile.Name)}.console.log");

        try
        {
            _session?.Dispose();
            _session = GameSession.Start(_built, logPath, stderrPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "O processo não iniciou", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _session.Line += OnGameLine;
        _session.Exited += _ => Dispatcher.InvokeAsync(() => OnGameEnded());

        RunTitle.Text = $"Rodando: {profile.Name}";
        RunProblems.Text = $"Saída em {logPath}";
        LaunchButton.Content = "Interromper";
        StopButton.Visibility = Visibility.Collapsed;

        foreach (var note in _built.Notes)
            AppendTrace(note);

        if (profile.Extras == ExtraWatches.LogTail)
            TraceWindow.ShowFor(this, _session, $"{profile.Name} — log");    }

    void StopClicked(object sender, RoutedEventArgs e)
    {
        if (_session is null) return;
        if (MessageBox.Show(this, "Encerrar o jogo?", "Interromper",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        _session.Stop();
    }

    void OnGameLine(string line)
    {
        var queued = GameSession.PipelinesQueued(line);
        if (queued is { } n)
            Dispatcher.InvokeAsync(() =>
            {
                const int Started = 62000;
                RunTitle.Text = "Preparando shaders";
                RunProblems.Text = n == 0
                    ? "Fila zerada"
                    : $"{n} pipelines na fila — o input fica travado até o fim";
                RunProgress.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible;
                RunProgress.IsIndeterminate = false;
                RunProgress.Maximum = Started;
                RunProgress.Value = Math.Max(0, Started - n);
            });
    }

    Diagnosis.Problem? _lastProblem;
    string? _lastEvidence;

    void OnGameEnded()
    {
        var code = _session?.LastExitCode ?? 0;
        var dataDir = Path.Combine(_built!.DataDir, LaunchBuilder.TitleId);
        RunProgress.Visibility = Visibility.Collapsed;
        LaunchButton.Content = "Abrir jogo";
        StopButton.Visibility = Visibility.Collapsed;

        var crashes = Path.Combine(dataDir, "crashes.log");
        var log = _session?.LogPath ?? string.Empty;
        var evidence = Diagnosis.Evidence(File.Exists(crashes) ? crashes : log);

        _lastProblem = code == 0 ? null : Diagnosis.FromExit(code, evidence, _current!.Entry.Profile);
        _lastEvidence = evidence;

        if (code == 0)
        {
            RunTitle.Text = "Terminado sem erro";
            RunProblems.Text = $"Encerrado às {DateTime.Now:HH:mm}";
            return;
        }

        RunTitle.Text = _lastProblem?.Title ?? $"Terminou com o código 0x{code:X8}";
        RunProblems.Text = _lastProblem is null
            ? "Abra a aba Problemas para ver o que fazer."
            : "Abra a aba Problemas: o app explica e dá o passo a passo.";
    }

    static string Safe(string name)
    {
        var chars = name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray();
        return new string(chars).Trim();
    }

    // ============ rodapé ============

    void UpdateFooter()
    {
        if (_session is { Running: true })
        {
            LaunchButton.Content = "Interromper";
            LaunchButton.IsEnabled = true;
            StopButton.Visibility = Visibility.Collapsed;
            return;
        }

        LaunchButton.Content = "Abrir o jogo";
        StopButton.Visibility = Visibility.Collapsed;
        if (_session is not null)
            RunProgress.Visibility = Visibility.Collapsed;

        if (_current is null)
        {
            RunTitle.Text = "Nenhum perfil";
            RunProblems.Text = "Crie um perfil para abrir o jogo";
            LaunchButton.IsEnabled = false;
            return;
        }

        var problems = _current.Entry.Profile.Problems();
        RunTitle.Text = _current.Name;
        RunProblems.Text = problems.Count > 0
            ? problems[0]
            : _note ?? $"{(_current.Entry.Profile.Console == ConsoleKind.SeriesS ? "Série S" : "Série X")} · " +
              $"{_current.Entry.Profile.Resolution} · " +
              $"{(_current.Entry.Profile.Upscaler == UpscalerKind.Off ? "upscaler do título" : _current.Entry.Profile.Upscaler.ToString())}" +
              $"{(_dirty ? " · não salvo" : string.Empty)}";
        LaunchButton.IsEnabled = true;
    }

    void RefreshStatus(object sender, ExecutedRoutedEventArgs e) => BuildDetail();

    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_dirty && _current is not null)
            try { _store.Save(_current.Entry); } catch (IOException) { }

        if (_session is { Running: true })
        {
            var answer = MessageBox.Show(this, "O jogo está rodando. Encerrar junto?", "Fechar o lançador",
                MessageBoxButton.OKCancel, MessageBoxImage.Question);
            if (answer != MessageBoxResult.OK)
            {
                e.Cancel = true;
                return;
            }
            _session.Stop();
        }
    }

    static TextBlock Header(string text) => new()
    {
        Text = text,
        Style = Theme.Style("TextMuted"),
        Margin = new Thickness(0, 0, 0, 6),
    };

    /// <summary>Uma linha do lançamento, no corpo, quando não há janela de log.</summary>
    void AppendTrace(string line) => Note(line);
}
