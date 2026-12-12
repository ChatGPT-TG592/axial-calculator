using Microsoft.UI.Xaml;
using Axial.App.Modules.Algebra;

namespace Axial.App.Modules.Algebra;

/// <summary>Algebra-Werkstatt: Polynome, Nullstellen, Gleichungssysteme, Kurvendiskussion.</summary>
public sealed class AlgebraModule : IModule
{
    public string Id => "algebra";
    public string Title => "Algebra";
    public string IconGlyph => "\uE8F1";  // x² Symbol
    public string Description => "Polynome, Nullstellen, Faktorisierung, Gleichungssysteme, Kurvendiskussion";

    public FrameworkElement CreateView() => new AlgebraPage();
}
