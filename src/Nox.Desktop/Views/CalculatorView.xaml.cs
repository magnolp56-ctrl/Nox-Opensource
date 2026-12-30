using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Nox.Core;
using Nox.Desktop.Services;
using Windows.System;

namespace Nox.Desktop.Views;

public sealed partial class CalculatorView : UserControl
{
    private readonly List<string> _history = [];
    private bool _initialized;

    public CalculatorView(NoxAppHost host)
    {
        InitializeComponent();
        BuildKeypad();
        PopulateUnits("Länge");
        _initialized = true;
    }

    private void BuildKeypad()
    {
        string[][] rows =
        [
            ["C", "(", ")", "÷"],
            ["7", "8", "9", "×"],
            ["4", "5", "6", "−"],
            ["1", "2", "3", "+"],
            ["0", ",", "⌫", "="]
        ];
        for (int c = 0; c < 4; c++) NumPadGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int r = 0; r < rows.Length; r++)
        {
            NumPadGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(50) });
            for (int c = 0; c < 4; c++)
            {
                string key = rows[r][c];
                bool isEq = key == "=";
                var btn = new Button
                {
                    Content = key,
                    FontSize = 16,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Style = (Style)Application.Current.Resources[isEq ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"]
                };
                btn.Click += (_, _) => HandleKey(key);
                Grid.SetRow(btn, r);
                Grid.SetColumn(btn, c);
                NumPadGrid.Children.Add(btn);
            }
        }
    }

    private void HandleKey(string key)
    {
        if (key == "C") { ExprBox.Text = ""; ResultText.Text = "0"; return; }
        if (key == "⌫") { if (ExprBox.Text.Length > 0) ExprBox.Text = ExprBox.Text[..^1]; return; }
        if (key == "=") { Evaluate(); return; }
        ExprBox.Text += key;
    }

    private void Evaluate()
    {
        if (NoxCalculatorEngine.TryEvaluate(ExprBox.Text, out double val, out string err))
        {
            string formatted = NoxCalculatorEngine.FormatResult(val);
            ResultText.Text = formatted;
            _history.Insert(0, $"{ExprBox.Text} = {formatted}");
            if (_history.Count > 3) _history.RemoveAt(3);
            HistoryText.Text = string.Join("  ·  ", _history);
        }
        else
        {
            ResultText.Text = err;
        }
    }

    private void PopulateUnits(string cat)
    {
        if (UnitFromCombo is null || UnitToCombo is null) return;
        string[] units = cat switch
        {
            "Gewicht" => ["mg", "g", "kg", "t", "oz", "lb"],
            "Temperatur" => ["°C", "°F", "K"],
            "Daten" => ["B", "KB", "MB", "GB", "TB"],
            _ => ["mm", "cm", "m", "km", "in", "ft", "mi"]
        };
        UnitFromCombo.ItemsSource = units;
        UnitToCombo.ItemsSource = units;
        UnitFromCombo.SelectedIndex = Math.Min(1, units.Length - 1);
        UnitToCombo.SelectedIndex = Math.Min(2, units.Length - 1);
        UpdateUnitResult();
    }

    private void UpdateUnitResult()
    {
        if (UnitCategoryCombo is null || UnitFromCombo is null || UnitToCombo is null || UnitValueBox is null || UnitResultText is null) return;
        string cat = (UnitCategoryCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Länge";
        string? from = UnitFromCombo.SelectedItem as string;
        string? to = UnitToCombo.SelectedItem as string;
        if (from is null || to is null) return;
        if (double.TryParse((UnitValueBox.Text ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v))
        {
            double converted = NoxCalculatorEngine.ConvertUnit(cat, from, to, v);
            UnitResultText.Text = $"{NoxCalculatorEngine.FormatResult(v)} {from} = {NoxCalculatorEngine.FormatResult(converted)} {to}";
        }
    }

    private void OnModeClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        ModeStdBtn.Style = (Style)Application.Current.Resources[tag == "std" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        ModeSciBtn.Style = (Style)Application.Current.Resources[tag == "sci" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        ModeUnitBtn.Style = (Style)Application.Current.Resources[tag == "unit" ? "NoxPrimaryButtonStyle" : "NoxPillButtonStyle"];
        KeypadPanel.Visibility = tag == "unit" ? Visibility.Collapsed : Visibility.Visible;
        UnitPanel.Visibility = tag == "unit" ? Visibility.Visible : Visibility.Collapsed;
        SciRow.Visibility = tag == "sci" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnAppendClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string s }) ExprBox.Text += s;
    }

    private void OnExprKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) { Evaluate(); e.Handled = true; }
    }

    private void OnUnitChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_initialized) return;
        if (ReferenceEquals(sender, UnitCategoryCombo) && UnitCategoryCombo.SelectedItem is ComboBoxItem item)
        {
            PopulateUnits(item.Content?.ToString() ?? "Länge");
        }
        else
        {
            UpdateUnitResult();
        }
    }

    private void OnUnitValueChanged(object sender, TextChangedEventArgs e)
    {
        if (!_initialized) return;
        UpdateUnitResult();
    }
}
