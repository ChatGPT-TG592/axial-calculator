using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Axial.App.Services;
using Axial.MathCore.Net;

namespace Axial.App.Modules.Calculator;

public sealed partial class CalculatorPage : Page, INotifyPropertyChanged
{
    private bool _isRpnMode = false;
    private string _rpnBuffer = "";
    private bool _showSidePanel = true;
    private bool _showHistoryTab = true;

    public CalculatorPage()
    {
        InitializeComponent();
        DataContext = this;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool SidePanelVisible
    {
        get => _showSidePanel;
        set { _showSidePanel = value; OnPropertyChanged(); }
    }

    public ObservableCollection<HistoryEntry> HistoryItems => AxialEngineService.Instance.History;
    public ObservableCollection<string> FavoriteItems => AxialEngineService.Instance.Favorites;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Window.Current.CoreWindow.KeyDown += OnCoreWindowKeyDown;
        AxialEngineService.Instance.PropertyChanged += OnEnginePropertyChanged;
        UpdateAngleLabel();
        UpdateFavButton();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        Window.Current.CoreWindow.KeyDown -= OnCoreWindowKeyDown;
        AxialEngineService.Instance.PropertyChanged -= OnEnginePropertyChanged;
    }

    private void OnEnginePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AxialEngineService.HasMemory) or nameof(AxialEngineService.Memory))
        {
            // Memory-Buttons könnten visuell aktualisiert werden
        }
    }

    // --- Tastatur-Support (physisch) ---
    private void OnCoreWindowKeyDown(Microsoft.UI.Xaml.Window sender, Microsoft.UI.Xaml.Input.KeyEventArgs args)
    {
        if (!this.IsLoaded) return;

        var key = args.VirtualKey;
        var ctrl = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        // Strg+K -> History/Favoriten Panel toggle
        if (ctrl && key == Windows.System.VirtualKey.K)
        {
            SidePanelVisible = !SidePanelVisible;
            args.Handled = true;
            return;
        }

        // Escape -> Clear
        if (key == Windows.System.VirtualKey.Escape)
        {
            OnKey(this, new RoutedEventArgs { OriginalSource = new Button { Tag = "clear" } });
            args.Handled = true;
            return;
        }

        // Ziffern & Operatoren direkt
        string? tag = key switch
        {
            Windows.System.VirtualKey.Number0 or Windows.System.VirtualKey.NumberPad0 => "0",
            Windows.System.VirtualKey.Number1 or Windows.System.VirtualKey.NumberPad1 => "1",
            Windows.System.VirtualKey.Number2 or Windows.System.VirtualKey.NumberPad2 => "2",
            Windows.System.VirtualKey.Number3 or Windows.System.VirtualKey.NumberPad3 => "3",
            Windows.System.VirtualKey.Number4 or Windows.System.VirtualKey.NumberPad4 => "4",
            Windows.System.VirtualKey.Number5 or Windows.System.VirtualKey.NumberPad5 => "5",
            Windows.System.VirtualKey.Number6 or Windows.System.VirtualKey.NumberPad6 => "6",
            Windows.System.VirtualKey.Number7 or Windows.System.VirtualKey.NumberPad7 => "7",
            Windows.System.VirtualKey.Number8 or Windows.System.VirtualKey.NumberPad8 => "8",
            Windows.System.VirtualKey.Number9 or Windows.System.VirtualKey.NumberPad9 => "9",
            Windows.System.VirtualKey.Decimal or Windows.System.VirtualKey.Subtract => ".",
            Windows.System.VirtualKey.Add => "+",
            Windows.System.VirtualKey.Subtract => "-",
            Windows.System.VirtualKey.Multiply => "*",
            Windows.System.VirtualKey.Divide => "/",
            Windows.System.VirtualKey.Enter => "=",
            _ => null
        };

        if (tag != null)
        {
            OnKey(this, new RoutedEventArgs { OriginalSource = new Button { Tag = tag } });
            args.Handled = true;
        }
    }

    // --- Button-Click Handler (Tastenfeld) ---
    private void OnKey(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string tag) return;

        ErrorText.Visibility = Visibility.Collapsed;

        switch (tag)
        {
            case "clear":
                InputBox.Text = "";
                _rpnBuffer = "";
                ResultText.Text = "—";
                break;

            case "back":
                if (InputBox.Text.Length > 0)
                    InputBox.Text = InputBox.Text[..^1];
                break;

            case "=":
                Evaluate();
                break;

            case "mem_clear":
                AxialEngineService.Instance.MemoryClear();
                break;

            case "mem_recall":
                if (AxialEngineService.Instance.HasMemory)
                    InsertText(AxialEngineService.Instance.MemoryRecall().ToString());
                break;

            case "mem_add":
                if (double.TryParse(ResultText.Text, out var mrAdd))
                    AxialEngineService.Instance.MemoryAdd(mrAdd);
                break;

            case "mem_sub":
                if (double.TryParse(ResultText.Text, out var mrSub))
                    AxialEngineService.Instance.MemorySubtract(mrSub);
                break;

            case "mem_store":
                if (double.TryParse(ResultText.Text, out var mrStore))
                    AxialEngineService.Instance.MemoryStore(mrStore);
                break;

            default:
                // Auto-close missing parenthesis hint: Tag direkt anhängen
                var box = InputBox;
                int caret = box.SelectionStart >= 0 ? box.SelectionStart : box.Text.Length;
                string insert = tag;
                box.Text = box.Text.Insert(caret, insert);
                box.SelectionStart = caret + insert.Length;
                break;
        }
    }

    private void OnInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            Evaluate();
            e.Handled = true;
        }
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e)
    {
        // Live-Vorschau könnte hier implementiert werden (partieller Parse)
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void Evaluate()
    {
        string expr = InputBox.Text?.Trim() ?? "";
        if (expr.Length == 0)
        {
            ResultText.Text = "—";
            return;
        }

        AxialResult result = AxialEngineService.Instance.Evaluate(expr);
        if (result.Ok)
        {
            ResultText.Text = result.Text;
            if (result.ParensFixed > 0)
                ShowNote($"Klammern automatisch geschlossen ({result.ParensFixed}).");
            UpdateFavButton();
        }
        else
        {
            ResultText.Text = "—";
            string msg = result.ErrorMessage ?? "Fehler";
            if (!string.IsNullOrEmpty(result.ErrorHint))
                msg += " — " + result.ErrorHint;
            if (result.ErrorPos >= 0)
                msg = $"Position {result.ErrorPos}: {msg}";
            ShowNote(msg);
        }
    }

    private void ShowNote(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    // --- Modus-Umschalter ALG/RPN ---
    private void OnModeToggle(object sender, RoutedEventArgs e)
    {
        _isRpnMode = ModeToggle.IsChecked == true;
        ModeToggle.Content = _isRpnMode ? "RPN" : "ALG";
        InputBox.Text = "";
        _rpnBuffer = "";
        ResultText.Text = "—";
        ErrorText.Visibility = Visibility.Collapsed;
        // TODO: Echter RPN-Parser im Kern; vorerst nur UI-Umschalter
    }

    // --- Winkelmodus-Anzeige aktualisieren ---
    private void UpdateAngleLabel()
    {
        AngleLabel.Text = AxialEngineService.Instance.Angle switch
        {
            AxialAngleMode.Deg => "DEG",
            AxialAngleMode.Rad => "RAD",
            _ => "GON"
        };
    }

    // --- Favoriten-Button ---
    private void OnFavClick(object sender, RoutedEventArgs e)
    {
        string expr = InputBox.Text?.Trim() ?? "";
        if (expr.Length == 0) return;

        AxialEngineService.Instance.ToggleFavorite(expr);
        UpdateFavButton();
    }

    private void UpdateFavButton()
    {
        string expr = InputBox.Text?.Trim() ?? "";
        FavButton.Content = AxialEngineService.Instance.IsFavorite(expr) ? "★" : "☆";
    }

    // --- Side-Panel Tabs ---
    private void OnTabChanged(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton btn || btn.Tag is not string tag) return;

        if (tag == "history")
        {
            _showHistoryTab = true;
            TabHistory.IsChecked = true;
            TabFavorites.IsChecked = false;
            HistoryList.Visibility = Visibility.Visible;
            FavoritesList.Visibility = Visibility.Collapsed;
        }
        else
        {
            _showHistoryTab = false;
            TabHistory.IsChecked = false;
            TabFavorites.IsChecked = true;
            HistoryList.Visibility = Visibility.Collapsed;
            FavoritesList.Visibility = Visibility.Visible;
        }
    }

    // --- History-Item ausgewählt -> in Input übernehmen ---
    private void OnHistorySelected(object sender, SelectionChangedEventArgs e)
    {
        if (HistoryList.SelectedItem is HistoryEntry entry)
        {
            InputBox.Text = entry.Expr;
            HistoryList.SelectedItem = null;
        }
    }

    // --- Favorite-Item ausgewählt -> in Input übernehmen ---
    private void OnFavoriteSelected(object sender, SelectionChangedEventArgs e)
    {
        if (FavoritesList.SelectedItem is string fav)
        {
            InputBox.Text = fav;
            FavoritesList.SelectedItem = null;
            UpdateFavButton();
        }
    }

    // --- Favorite entfernen ---
    private void OnFavRemove(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string expr)
        {
            AxialEngineService.Instance.Favorites.Remove(expr);
        }
    }

    private void InsertText(string text)
    {
        var box = InputBox;
        int caret = box.SelectionStart >= 0 ? box.SelectionStart : box.Text.Length;
        box.Text = box.Text.Insert(caret, text);
        box.SelectionStart = caret + text.Length;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
