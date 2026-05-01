using FfwEditor.App.Pages;
using FfwEditor.App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace FfwEditor.App;

public sealed partial class MainWindow : Window
{
    private readonly SaveContext _context = new();
    private readonly Dictionary<string, Page> _pages = new();
    private readonly List<TablePage> _tablePages = new();

    private static readonly (string Key, string Label)[] NavItems =
    [
        ("presets", "Presets"),
        ("overview", "Overview"),
        ("inventory", "Inventory"),
        ("levels", "Levels & Stats"),
        ("upgrades", "Item Upgrades"),
        ("jokers", "Jokers"),
        ("rewards", "Rewards"),
        ("other", "Other Fields"),
    ];

    private static readonly Dictionary<string, string[]> TableColumns = new()
    {
        ["overview"] = ["Field", "Value"],
        ["inventory"] = ["Item", "Amount"],
        ["levels"] = ["Counter", "Linked Inventory", "Value"],
        ["upgrades"] = ["Item", "Upgrade", "Value"],
        ["jokers"] = ["Item", "Slot", "Value"],
        ["rewards"] = ["Index", "Challenge"],
        ["other"] = ["Path", "Value"],
    };

    public MainWindow()
    {
        InitializeComponent();
        _context.SaveIdentityChanged += (_, _) => FileLabel.Text = _context.FileName;
        BuildPages();
        BuildNavigation();
        TryLoadDefaultSave();
    }

    private void BuildPages()
    {
        _pages["presets"] = new PresetsPage(_context, SetStatus);
        foreach (var (key, label) in NavItems.Where(item => item.Key != "presets"))
        {
            var page = new TablePage(key, label, TableColumns[key], _context, SetStatus);
            _pages[key] = page;
            _tablePages.Add(page);
        }
    }

    private void BuildNavigation()
    {
        foreach (var (key, label) in NavItems)
        {
            var item = new NavigationViewItem { Content = label, Tag = key };
            Nav.MenuItems.Add(item);
            if (key == "presets")
            {
                Nav.SelectedItem = item;
                ContentFrame.Content = _pages[key];
            }
        }
    }

    private void TryLoadDefaultSave()
    {
        var path = _context.FindDefaultSave();
        if (path is null) return;
        try
        {
            _context.Load(path);
            var total = TableColumns.Keys.Sum(key => RowBuilders.Build(key, _context).Count);
            SetStatus($"Loaded {Path.GetFileName(path)} - {total} editable values across pages.");
        }
        catch (Exception exc)
        {
            SetStatus($"Default save load failed: {exc.Message}");
        }
    }

    private void NavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem item &&
            item.Tag is string key &&
            _pages.TryGetValue(key, out var page))
        {
            ContentFrame.Content = page;
        }
    }

    private async void OpenClicked(object sender, RoutedEventArgs e)
    {
        if (!ApplyPendingEdits()) return;
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add(".save");
        picker.FileTypeFilter.Add("*");
        var file = await picker.PickSingleFileAsync();
        if (file is not null) LoadSave(file.Path);
    }

    private void SaveClicked(object sender, RoutedEventArgs e)
    {
        if (!ApplyPendingEdits()) return;
        if (_context.SavePath is null)
        {
            SaveAsClicked(sender, e);
            return;
        }
        try
        {
            _context.SaveCurrent();
            SetStatus($"Saved {_context.FileName}.");
        }
        catch (Exception exc)
        {
            _ = ShowMessage("Save failed", exc.Message);
            SetStatus($"Save failed: {exc.Message}");
        }
    }

    private async void SaveAsClicked(object sender, RoutedEventArgs e)
    {
        if (!ApplyPendingEdits()) return;
        var picker = new FileSavePicker
        {
            SuggestedFileName = _context.SavePath is null ? "edited" : Path.GetFileNameWithoutExtension(_context.SavePath),
        };
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
        picker.FileTypeChoices.Add("Save files", [".save"]);
        var file = await picker.PickSaveFileAsync();
        if (file is null) return;
        try
        {
            _context.SaveTo(file.Path, File.Exists(file.Path));
            SetStatus($"Saved {_context.FileName}.");
        }
        catch (Exception exc)
        {
            _ = ShowMessage("Save failed", exc.Message);
            SetStatus($"Save failed: {exc.Message}");
        }
    }

    private void LoadSave(string path)
    {
        try
        {
            _context.Load(path);
            var total = TableColumns.Keys.Sum(key => RowBuilders.Build(key, _context).Count);
            SetStatus($"Loaded {Path.GetFileName(path)} - {total} editable values across pages.");
        }
        catch (Exception exc)
        {
            _ = ShowMessage("Load failed", exc.Message);
            SetStatus($"Load failed: {exc.Message}");
        }
    }

    private bool ApplyPendingEdits()
    {
        foreach (var page in _tablePages)
        {
            if (!page.ApplyPendingEdit(silent: true)) return false;
        }
        return true;
    }

    private void SetStatus(string text) => StatusLabel.Text = text;

    private async Task ShowMessage(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = ContentFrame.XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "OK",
        };
        await dialog.ShowAsync();
    }
}
