using FfwEditor.Core;
using FfwEditor.App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FfwEditor.App.Pages;

public sealed class PresetsPage : Page
{
    private readonly SaveContext _context;
    private readonly Action<string> _setStatus;
    private readonly Dictionary<string, CheckBox> _checks = new();

    public PresetsPage(SaveContext context, Action<string> setStatus)
    {
        _context = context;
        _setStatus = setStatus;
        Content = BuildContent();
    }

    private UIElement BuildContent()
    {
        var root = new Grid { Padding = new Thickness(18), RowSpacing = 12 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var heading = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        heading.Children.Add(new TextBlock { Text = "Presets", FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        heading.Children.Add(new TextBlock
        {
            Text = "Tick what you want, click Apply Selected, then Save.",
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.72,
        });
        root.Children.Add(heading);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var apply = new Button { Content = "Apply Selected" };
        apply.Click += ApplyClicked;
        var all = new Button { Content = "Select All" };
        all.Click += (_, _) => SetAll(true);
        var clear = new Button { Content = "Clear" };
        clear.Click += (_, _) => SetAll(false);
        actions.Children.Add(apply);
        actions.Children.Add(all);
        actions.Children.Add(clear);
        Grid.SetRow(actions, 1);
        root.Children.Add(actions);

        var list = new StackPanel { Spacing = 8 };
        foreach (var preset in Presets.All)
            list.Children.Add(BuildPresetRow(preset));

        var scroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);
        return root;
    }

    private UIElement BuildPresetRow(Preset preset)
    {
        var border = new Border
        {
            Padding = new Thickness(14, 12, 14, 12),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.DimGray),
            Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(24, 255, 255, 255)),
        };

        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var check = new CheckBox { VerticalAlignment = VerticalAlignment.Center };
        _checks[preset.Key] = check;
        row.Children.Add(check);

        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(new TextBlock { Text = preset.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        text.Children.Add(new TextBlock { Text = preset.Description, Opacity = 0.72, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(text, 1);
        row.Children.Add(text);

        border.Child = row;
        border.Tapped += (_, e) =>
        {
            if (e.OriginalSource is CheckBox) return;
            check.IsChecked = check.IsChecked != true;
        };
        return border;
    }

    private void SetAll(bool value)
    {
        foreach (var check in _checks.Values)
            check.IsChecked = value;
    }

    private void ApplyClicked(object sender, RoutedEventArgs e)
    {
        if (_context.Gvas is null)
        {
            _ = ShowMessage("No save loaded", "Open a save first.");
            return;
        }

        var keys = _checks.Where(kv => kv.Value.IsChecked == true).Select(kv => kv.Key).ToList();
        if (keys.Count == 0)
        {
            _ = ShowMessage("Nothing selected", "Tick at least one preset.");
            return;
        }

        var log = Presets.Apply(_context.PlayerProps(), keys);
        _context.NotifyChanged();
        _setStatus($"Applied {keys.Count} preset(s). Save to write the file.");
        _ = ShowMessage("Presets applied",
            string.Join(Environment.NewLine, log) + Environment.NewLine + Environment.NewLine + "Click Save to write changes to disk.");
    }

    private async Task ShowMessage(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "OK",
        };
        await dialog.ShowAsync();
    }
}
