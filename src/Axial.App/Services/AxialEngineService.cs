using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Axial.MathCore.Net;

namespace Axial.App.Services;

/// <summary>
/// Zustandsbehaftete Fassade des Mathe-Kerns: Winkelmodus, Variablen
/// (inkl. ans), Verlauf, Memory, Favoriten.
/// </summary>
public sealed class AxialEngineService : INotifyPropertyChanged
{
    private static readonly Lazy<AxialEngineService> Lazy =
        new(() => new AxialEngineService());
    public static AxialEngineService Instance => Lazy.Value;

    private double _memory;
    private bool _hasMemory;

    public AxialAngleMode Angle { get; set; } = AxialAngleMode.Deg;

    public double Ans { get; private set; }
    public bool HasAns { get; private set; }

    public double Memory => _memory;
    public bool HasMemory => _hasMemory;

    public ObservableCollection<HistoryEntry> History { get; } = new();
    public ObservableCollection<string> Favorites { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private AxialEngineService() { }

    public AxialResult Evaluate(string expression)
    {
        if (HasAns) Variables["ans"] = Ans;

        var vars = new Dictionary<string, double>(Variables);
        if (HasAns) vars["ans"] = Ans;

        AxialResult result = AxialNative.Eval(expression, Angle, vars);
        if (result.Ok)
        {
            Ans = result.Approx;
            HasAns = true;
            History.Insert(0, new HistoryEntry { Expr = expression, Result = result.Text });
            if (History.Count > 200) History.RemoveAt(History.Count - 1);
            OnPropertyChanged(nameof(HasAns));
            OnPropertyChanged(nameof(Ans));
        }
        return result;
    }

    public void ClearHistory() => History.Clear();

    // Memory operations
    public void MemoryClear() { _memory = 0; _hasMemory = false; OnPropertyChanged(nameof(HasMemory)); OnPropertyChanged(nameof(Memory)); }
    public void MemoryStore(double value) { _memory = value; _hasMemory = true; OnPropertyChanged(nameof(HasMemory)); OnPropertyChanged(nameof(Memory)); }
    public double MemoryRecall() => _hasMemory ? _memory : 0;
    public void MemoryAdd(double value) { _memory += value; _hasMemory = true; OnPropertyChanged(nameof(Memory)); }
    public void MemorySubtract(double value) { _memory -= value; _hasMemory = true; OnPropertyChanged(nameof(Memory)); }

    // Favorites
    public void ToggleFavorite(string expr)
    {
        if (Favorites.Contains(expr)) Favorites.Remove(expr);
        else Favorites.Add(expr);
    }
    public bool IsFavorite(string expr) => Favorites.Contains(expr);

    /// <summary>Bekannte Variablen; "ans" wird ergänzt, wenn gesetzt.</summary>
    public Dictionary<string, double> Variables { get; } = new();

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class HistoryEntry
{
    public string Expr { get; set; } = "";
    public string Result { get; set; } = "";
}
