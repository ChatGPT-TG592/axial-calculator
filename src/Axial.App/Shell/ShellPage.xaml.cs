using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using System.Collections.Generic;
using System.Linq;
using Axial.App.Modules;
using Axial.App.Services;
using Axial.App.Modules.Calculator;
using Axial.App.Modules.Algebra;

namespace Axial.App.Shell;

public sealed partial class ShellPage : Page
{
    private IModule? currentModule;
    private readonly List<string> _recentModules = new();
    private const int MaxRecent = 5;
    private VariableSizedWrapGrid? _moduleGrid;

    public ShellPage()
    {
        InitializeComponent();

        // Titelleiste verschiebbar
        AppTitleBar.ManipulationMode = ManipulationModes.None;

        // Module registrieren
        ModuleRegistry.Register(new CalculatorModule());
        ModuleRegistry.Register(new AlgebraModule());

        // Status: Kern-Version
        StatusChip.Text = "Kern " + AxialNativeVersion();

        // Startmodul
        if (ModuleRegistry.Activate("calculator"))
        {
            ShowActiveModule();
            AddRecent("calculator");
        }

        // Modul-Aktionen initial bauen
        BuildModuleActions();

        // Engine-Service-Änderungen abhören für Winkelmodus-Sync
        AxialEngineService.Instance.PropertyChanged += OnEnginePropertyChanged;
    }

    private void OnEnginePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AxialEngineService.Angle))
        {
            BuildModuleActions(); // Winkelmodus-Button aktualisieren
        }
    }

    private static string AxialNativeVersion()
    {
        try { return AxialNativeVersionSafe(); }
        catch { return "?"; }
    }

    private static string AxialNativeVersionSafe() => MathCore.Net.AxialNative.Version();

    private void BuildModuleActions()
    {
        ModuleActions.Children.Clear();

        var svc = AxialEngineService.Instance;
        string label = svc.Angle switch
        {
            AxialAngleMode.Deg => "DEG",
            AxialAngleMode.Rad => "RAD",
            _ => "GON"
        };

        var toggle = new Button
        {
            Content = "Winkelmodus: " + label,
            Padding = new Thickness(12, 6),
            CornerRadius = new CornerRadius(6),
            Style = (Style)Application.Current.Resources["AxialKeyButtonStyle"]
        };
        toggle.Click += (_, _) =>
        {
            svc.Angle = svc.Angle switch
            {
                AxialAngleMode.Deg => AxialAngleMode.Rad,
                AxialAngleMode.Rad => AxialAngleMode.Gon,
                _ => AxialAngleMode.Deg
            };
        };

        ModuleActions.Children.Add(toggle);
    }

    private void ShowActiveModule()
    {
        var m = ModuleRegistry.Active;
        if (m is null) return;
        currentModule = m;
        ModuleTitle.Text = m.Title;
        ModuleHost.Content = m.CreateView();
    }

    private void AddRecent(string moduleId)
    {
        _recentModules.Remove(moduleId);
        _recentModules.Insert(0, moduleId);
        if (_recentModules.Count > MaxRecent) _recentModules.RemoveAt(_recentModules.Count - 1);
    }

    private void OnToolMenu(object sender, RoutedEventArgs e)
    {
        var flyout = new Flyout();
        flyout.Placement = FlyoutPlacementMode.TopEdgeAlignedLeft;

        var root = new StackPanel { Spacing = 0, MaxWidth = 360 };

        // --- Suchleiste ---
        var searchBox = new AutoSuggestBox
        {
            PlaceholderText = "Module suchen…",
            Margin = new Thickness(12, 12, 12, 8),
            Style = (Style)Application.Current.Resources["AxialAutoSuggestBoxStyle"]
        };
        searchBox.TextChanged += (s, args) =>
        {
            if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            {
                FilterModuleGrid(searchBox.Text);
            }
        };
        searchBox.QuerySubmitted += (s, args) =>
        {
            var firstMatch = ModuleRegistry.All.FirstOrDefault(m =>
                m.Title.Contains(args.QueryText, StringComparison.OrdinalIgnoreCase) ||
                m.Id.Contains(args.QueryText, StringComparison.OrdinalIgnoreCase));
            if (firstMatch != null)
            {
                ActivateModule(firstMatch.Id);
                flyout.Hide();
            }
        };
        root.Children.Add(searchBox);

        // --- Modul-Grid ---
        _moduleGrid = new VariableSizedWrapGrid
        {
            Orientation = Orientation.Horizontal,
            MaximumRowsOrColumns = 3,
            ItemWidth = 110,
            ItemHeight = 110,
            Margin = new Thickness(12, 0, 12, 8)
        };

        foreach (var m in ModuleRegistry.All)
        {
            AddModuleTile(_moduleGrid, m);
        }

        var scroll = new ScrollViewer
        {
            Content = _moduleGrid,
            VerticalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 380
        };
        root.Children.Add(scroll);

        // --- Zuletzt genutzt ---
        if (_recentModules.Count > 0)
        {
            var recentHeader = new TextBlock
            {
                Text = "Zuletzt genutzt",
                FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = (SolidColorBrush)Application.Current.Resources["AxialOnSurfaceVariantBrush"],
                Margin = new Thickness(12, 8, 12, 4)
            };
            root.Children.Add(recentHeader);

            var recentPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(12, 0, 12, 8) };
            foreach (var id in _recentModules)
            {
                var mod = ModuleRegistry.Find(id);
                if (mod == null) continue;
                var btn = new Button
                {
                    Content = new StackPanel { Spacing = 4, Children = {
                        new FontIcon { Glyph = mod.IconGlyph, FontSize = 20 },
                        new TextBlock { Text = mod.Title, FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxWidth = 80 }
                    }},
                    Padding = new Thickness(12, 8),
                    CornerRadius = new CornerRadius(8),
                    Style = (Style)Application.Current.Resources["AxialKeyButtonStyle"],
                    Tag = mod.Id
                };
                btn.Click += (_, _) => { ActivateModule((string)btn.Tag); flyout.Hide(); };
                recentPanel.Children.Add(btn);
            }
            root.Children.Add(recentPanel);
        }

        // --- Trennlinie + Verlauf leeren ---
        root.Children.Add(new Border { Height = 1, Background = (SolidColorBrush)Application.Current.Resources["AxialOnSurfaceVariantBrush"], Opacity = 0.2, Margin = new Thickness(12, 4) });

        var clearHistory = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = {
                new FontIcon { Glyph = "&#xE74D;", FontSize = 16 },
                new TextBlock { Text = "Verlauf leeren", FontSize = 14 }
            }},
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(12, 10),
            Background = (SolidColorBrush)Application.Current.Resources["AxialAccentBrush"],
            Foreground = new SolidColorBrush(Windows.UI.Colors.White),
            CornerRadius = new CornerRadius(8)
        };
        clearHistory.Click += (_, _) => { AxialEngineService.Instance.ClearHistory(); flyout.Hide(); };
        root.Children.Add(clearHistory);

        flyout.Content = root;
        flyout.ShowAt(ToolMenuButton);
    }

    private void AddModuleTile(VariableSizedWrapGrid grid, IModule module)
    {
        var tile = new Button
        {
            Content = new StackPanel { Spacing = 8, Children = {
                new FontIcon { Glyph = module.IconGlyph, FontSize = 28 },
                new TextBlock { Text = module.Title, FontSize = 13, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxLines = 2 }
            }},
            Padding = new Thickness(16, 12),
            CornerRadius = new CornerRadius(12),
            Style = (Style)Application.Current.Resources["AxialKeyButtonStyle"],
            Tag = module.Id
        };
        ToolTipService.SetToolTip(tile, module.Description);
        tile.Click += (_, _) => { ActivateModule((string)tile.Tag); };
        grid.Children.Add(tile);
    }

    private void FilterModuleGrid(string query)
    {
        if (_moduleGrid == null) return;
        foreach (var child in _moduleGrid.Children)
        {
            if (child is Button btn && btn.Tag is string id)
            {
                var mod = ModuleRegistry.Find(id);
                if (mod != null)
                {
                    bool match = string.IsNullOrWhiteSpace(query) ||
                                 mod.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                 mod.Id.Contains(query, StringComparison.OrdinalIgnoreCase);
                    btn.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }
    }

    private void ActivateModule(string id)
    {
        if (ModuleRegistry.Activate(id))
        {
            AddRecent(id);
            ShowActiveModule();
        }
    }
}
