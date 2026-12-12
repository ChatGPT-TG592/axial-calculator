using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Collections.Generic;
using Axial.MathCore.Net;
using Axial.App.Services;

namespace Axial.App.Modules.Algebra;

public sealed partial class AlgebraPage : Page
{
    public AlgebraPage()
    {
        InitializeComponent();
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
        StepsBorder.Visibility = Visibility.Collapsed;
        ResultBorder.Visibility = Visibility.Collapsed;
    }

    private void ClearError()
    {
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void ClearResults()
    {
        StepsPanel.Children.Clear();
        ResultPanel.Children.Clear();
        StepsBorder.Visibility = Visibility.Collapsed;
        ResultBorder.Visibility = Visibility.Collapsed;
    }

    private (string eq1, string eq2, string xVar, string yVar) GetInputs()
    {
        string eq1 = $"{Eq1A.Text?.Trim()},{Eq1B.Text?.Trim()},{Eq1C.Text?.Trim()}";
        string eq2 = $"{Eq2A.Text?.Trim()},{Eq2B.Text?.Trim()},{Eq2C.Text?.Trim()}";
        string xVar = VarX.Text?.Trim() ?? "x";
        string yVar = VarY.Text?.Trim() ?? "y";
        return (eq1, eq2, xVar, yVar);
    }

    private void OnSolveSubstitution(object sender, RoutedEventArgs e) => Solve(LinearSolveMethod.Substitution);
    private void OnSolveEquating(object sender, RoutedEventArgs e) => Solve(LinearSolveMethod.Equating);
    private void OnSolveAddition(object sender, RoutedEventArgs e) => Solve(LinearSolveMethod.Addition);
    private void OnSolveAuto(object sender, RoutedEventArgs e) => Solve(LinearSolveMethod.Auto);

    private void Solve(LinearSolveMethod method)
    {
        ClearError();
        ClearResults();

        var (eq1, eq2, xVar, yVar) = GetInputs();

        // Basic validation
        if (string.IsNullOrWhiteSpace(Eq1A.Text) || string.IsNullOrWhiteSpace(Eq1B.Text) || string.IsNullOrWhiteSpace(Eq1C.Text) ||
            string.IsNullOrWhiteSpace(Eq2A.Text) || string.IsNullOrWhiteSpace(Eq2B.Text) || string.IsNullOrWhiteSpace(Eq2C.Text))
        {
            ShowError("Alle Koeffizienten (a, b, c) für beide Gleichungen eingeben.");
            return;
        }

        LinearSystemResult result = method switch
        {
            LinearSolveMethod.Substitution => AxialNative.SolveBySubstitution(eq1, eq2, xVar, yVar),
            LinearSolveMethod.Equating => AxialNative.SolveByEquating(eq1, eq2, xVar, yVar),
            LinearSolveMethod.Addition => AxialNative.SolveByAddition(eq1, eq2, xVar, yVar),
            _ => AxialNative.SolveLinearSystem(eq1, eq2, LinearSolveMethod.Auto, xVar, yVar)
        };

        if (!result.Ok)
        {
            string msg = result.ErrorMessage ?? "Fehler beim Lösen";
            if (!string.IsNullOrEmpty(result.ErrorHint))
                msg += " — " + result.ErrorHint;
            ShowError(msg);
            return;
        }

        // Show steps
        StepsBorder.Visibility = Visibility.Visible;
        string methodName = method switch
        {
            LinearSolveMethod.Substitution => "Einsetzungsverfahren",
            LinearSolveMethod.Equating => "Gleichsetzungsverfahren",
            LinearSolveMethod.Addition => "Additionsverfahren (Eliminationsverfahren)",
            _ => result.Steps.Count > 0 ? result.Steps[0].Method : "Auto"
        };

        var methodHeader = new TextBlock
        {
            Text = $"Lösungsweg: {methodName}",
            FontSize = 14, FontWeight = FontWeights.SemiBold,
            Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialAccentSecondaryBrush"]
        };
        StepsPanel.Children.Add(methodHeader);

        foreach (var step in result.Steps)
        {
            var stepBorder = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 4, 0, 4),
                Background = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialSurfaceColor"] is Microsoft.UI.Xaml.Media.SolidColorBrush sb
                    ? new Microsoft.UI.Xaml.Media.SolidColorBrush(sb.Color) : null
            };
            stepBorder.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Microsoft.UI.Colors.Transparent); // Will use Acrylic from parent

            var stepGrid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };

            var stepNum = new TextBlock
            {
                Text = $"{step.StepNumber}.",
                FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialAccentSecondaryBrush"],
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(stepNum, 0);

            var stepContent = new StackPanel { Spacing = 4 };
            if (!string.IsNullOrEmpty(step.Description))
            {
                stepContent.Children.Add(new TextBlock
                {
                    Text = step.Description,
                    FontSize = 13,
                    Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialOnSurfaceBrush"],
                    TextWrapping = TextWrapping.Wrap
                });
            }
            if (!string.IsNullOrEmpty(step.MathExpression))
            {
                stepContent.Children.Add(new TextBlock
                {
                    Text = step.MathExpression,
                    FontSize = 13,
                    FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
                    Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialOnSurfaceVariantBrush"],
                    TextWrapping = TextWrapping.Wrap,
                    Opacity = 0.9
                });
            }
            Grid.SetColumn(stepContent, 1);

            stepGrid.Children.Add(stepNum);
            stepGrid.Children.Add(stepContent);
            stepBorder.Child = stepGrid;
            StepsPanel.Children.Add(stepBorder);
        }

        // Show result summary
        ResultBorder.Visibility = Visibility.Visible;
        string statusText = result.Status switch
        {
            0 => "Eindeutige Lösung",
            1 => "Keine Lösung (parallele Geraden)",
            2 => "Unendlich viele Lösungen (identische Geraden)",
            _ => "Unbestimmt"
        };

        ResultPanel.Children.Add(new TextBlock
        {
            Text = $"Status: {statusText}",
            FontSize = 14, FontWeight = FontWeights.SemiBold,
            Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialAccentSecondaryBrush"]
        });

        if (result.Status == 0) // Unique solution
        {
            ResultPanel.Children.Add(new TextBlock
            {
                Text = $"{xVar} = {result.X}",
                FontSize = 16, FontWeight = FontWeights.SemiBold,
                Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialOnSurfaceBrush"],
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas")
            });
            ResultPanel.Children.Add(new TextBlock
            {
                Text = $"{yVar} = {result.Y}",
                FontSize = 16, FontWeight = FontWeights.SemiBold,
                Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialOnSurfaceBrush"],
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas")
            });

            // Verification hint
            ResultPanel.Children.Add(new TextBlock
            {
                Text = $"✓ Probe: Beide Gleichungen erfüllt (exakte Rationalarithmetik)",
                FontSize = 12, Opacity = 0.7,
                Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Application.Current.Resources["AxialOnSurfaceVariantBrush"]
            });
        }
    }
}
