using FfwEditor.App.Models;
using FfwEditor.App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FfwEditor.App.Pages;

public sealed class TablePage : Page
{
    private readonly string _key;
    private readonly IReadOnlyList<string> _columns;
    private readonly SaveContext _context;
    private readonly Action<string> _setStatus;
    private readonly ListView _list = new();
    private readonly TextBox _search = new();
    private readonly TextBox _field = new() { IsReadOnly = true };
    private readonly TextBox _type = new() { IsReadOnly = true };
    private readonly TextBox _value = new();
    private EditRow? _selected;

    public TablePage(string key, string title, IReadOnlyList<string> columns, SaveContext context, Action<string> setStatus)
    {
        _key = key;
        _columns = columns;
        _context = context;
        _setStatus = setStatus;
        Content = BuildContent(title);
        _context.Changed += (_, _) => Refresh();
        Refresh();
    }

    private UIElement BuildContent(string title)
    {
        var root = new Grid { Padding = new Thickness(18), RowSpacing = 12 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
        header.Children.Add(new TextBlock { Text = title, FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        var searchLabel = new TextBlock { Text = "Search", VerticalAlignment = VerticalAlignment.Center, Opacity = 0.72 };
        Grid.SetColumn(searchLabel, 1);
        header.Children.Add(searchLabel);
        _search.PlaceholderText = "Filter rows";
        _search.TextChanged += (_, _) => Refresh();
        Grid.SetColumn(_search, 2);
        header.Children.Add(_search);
        root.Children.Add(header);

        var body = new Grid { ColumnSpacing = 14 };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });

        var table = new Grid { RowSpacing = 4 };
        table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        table.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        table.Children.Add(BuildHeaderRow());
        _list.SelectionMode = ListViewSelectionMode.Single;
        _list.SelectionChanged += ListSelectionChanged;
        Grid.SetRow(_list, 1);
        table.Children.Add(_list);
        body.Children.Add(table);

        var editor = BuildEditor();
        Grid.SetColumn(editor, 1);
        body.Children.Add(editor);

        Grid.SetRow(body, 1);
        root.Children.Add(body);
        return root;
    }

    private UIElement BuildHeaderRow()
    {
        var row = BuildGrid();
        for (var i = 0; i < _columns.Count; i++)
        {
            var label = new TextBlock
            {
                Text = _columns[i],
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Opacity = 0.72,
                Margin = new Thickness(10, 6, 10, 6),
            };
            Grid.SetColumn(label, i);
            row.Children.Add(label);
        }
        return row;
    }

    private FrameworkElement BuildEditor()
    {
        var panel = new StackPanel
        {
            Spacing = 8,
            Padding = new Thickness(14),
            Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(24, 255, 255, 255)),
        };
        panel.Children.Add(new TextBlock { Text = "EDIT VALUE", Opacity = 0.72, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = "Field", Opacity = 0.72 });
        panel.Children.Add(_field);
        panel.Children.Add(new TextBlock { Text = "Type", Opacity = 0.72 });
        panel.Children.Add(_type);
        panel.Children.Add(new TextBlock { Text = "Value", Opacity = 0.72 });
        _value.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter) ApplySelected();
        };
        panel.Children.Add(_value);
        var apply = new Button { Content = "Apply", HorizontalAlignment = HorizontalAlignment.Stretch };
        apply.Click += (_, _) => ApplySelected();
        panel.Children.Add(apply);
        panel.Children.Add(new TextBlock
        {
            Text = "Save writes a timestamped .backup_gui_*.save next to your save before overwriting.",
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.72,
            Margin = new Thickness(0, 12, 0, 0),
        });
        return panel;
    }

    public bool ApplyPendingEdit(bool silent = false)
    {
        if (_selected is null) return true;
        if (_value.Text == EditRow.DisplayValue(_selected.Getter())) return true;
        return ApplySelected(silent);
    }

    private bool ApplySelected(bool silent = false)
    {
        if (_selected is null)
        {
            if (!silent)
                _ = ShowMessage("No selection", "Select a row first.");
            return true;
        }

        try
        {
            var current = _selected.Getter();
            var newValue = RowBuilders.ParseValue(_value.Text, current);
            _selected.Setter(newValue);
            var rowId = _selected.RowId;
            _context.NotifyChanged();
            Reselect(rowId);
            if (!silent) _setStatus($"Updated {string.Join(" / ", _selected.Cells.Take(Math.Max(1, _selected.Cells.Count - 1)))}. Save to write the file.");
            return true;
        }
        catch (Exception exc)
        {
            if (!silent)
                _ = ShowMessage("Invalid value", exc.Message);
            return false;
        }
    }

    private void Refresh()
    {
        var selectedId = _selected?.RowId;
        var query = _search.Text.Trim().ToLowerInvariant();
        _list.Items.Clear();
        foreach (var row in RowBuilders.Build(_key, _context))
        {
            if (query.Length > 0 && !row.SearchText.Contains(query, StringComparison.Ordinal)) continue;
            _list.Items.Add(BuildListItem(row));
        }
        if (selectedId is not null) Reselect(selectedId);
    }

    private ListViewItem BuildListItem(EditRow row)
    {
        var grid = BuildGrid();
        for (var i = 0; i < _columns.Count; i++)
        {
            var value = i == _columns.Count - 1
                ? EditRow.DisplayValue(row.Getter())
                : i < row.Cells.Count ? row.Cells[i] : "";
            var text = new TextBlock
            {
                Text = value,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(10, 6, 10, 6),
                HorizontalAlignment = i == _columns.Count - 1 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            };
            Grid.SetColumn(text, i);
            grid.Children.Add(text);
        }
        return new ListViewItem { Content = grid, Tag = row, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }

    private Grid BuildGrid()
    {
        var grid = new Grid { ColumnSpacing = 8 };
        for (var i = 0; i < _columns.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = i == 0
                    ? new GridLength(1, GridUnitType.Star)
                    : new GridLength(i == _columns.Count - 1 ? 160 : 220),
            });
        }
        return grid;
    }

    private void ListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_list.SelectedItem is not ListViewItem item || item.Tag is not EditRow row) return;
        _selected = row;
        _field.Text = row.Cells.Count > 1 ? string.Join(" / ", row.Cells.Take(row.Cells.Count - 1)) : row.Cells.FirstOrDefault() ?? "";
        var current = row.Getter();
        _type.Text = current?.GetType().Name ?? "null";
        _value.Text = EditRow.DisplayValue(current);
    }

    private void Reselect(string rowId)
    {
        foreach (var item in _list.Items.OfType<ListViewItem>())
        {
            if (item.Tag is EditRow row && row.RowId == rowId)
            {
                _list.SelectedItem = item;
                item.StartBringIntoView();
                return;
            }
        }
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
