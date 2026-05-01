namespace FfwEditor.App.Models;

public sealed class EditRow
{
    public EditRow(string rowId, IReadOnlyList<string> cells, Func<object?> getter, Action<object?> setter)
    {
        RowId = rowId;
        Cells = cells;
        Getter = getter;
        Setter = setter;
    }

    public string RowId { get; }
    public IReadOnlyList<string> Cells { get; }
    public Func<object?> Getter { get; }
    public Action<object?> Setter { get; }
    public string SearchText => string.Join(" ", Cells.Append(DisplayValue(Getter()))).ToLowerInvariant();

    public static string DisplayValue(object? value) => value switch
    {
        null => "",
        bool b => b ? "true" : "false",
        _ => Convert.ToString(value) ?? "",
    };
}
