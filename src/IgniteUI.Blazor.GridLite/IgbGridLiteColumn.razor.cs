using Microsoft.AspNetCore.Components;

namespace IgniteUI.Blazor.Controls;

/// <summary>
/// Column component for IgbGridLite. Used declaratively to define columns.
/// </summary>
public partial class IgbGridLiteColumn : ComponentBase
{
    /// <summary>
    /// The field from the data that the column references.
    /// </summary>
    [Parameter, EditorRequired]
    public string Field { get; set; } = string.Empty;

    /// <summary>
    /// The header text of the column.
    /// </summary>
    [Parameter]
    public string? Header { get; set; }

    /// <summary>
    /// The data type of the column's values.
    /// </summary>
    [Parameter]
    public GridLiteColumnDataType? DataType { get; set; }

    /// <summary>
    /// The width of the column (CSS value).
    /// </summary>
    [Parameter]
    public string? Width { get; set; }

    /// <summary>
    /// Whether the column is hidden.
    /// </summary>
    [Parameter]
    public bool Hidden { get; set; }

    /// <summary>
    /// Whether the column is resizable.
    /// </summary>
    [Parameter]
    public bool Resizable { get; set; }

    /// <summary>
    /// Whether the column is sortable.
    /// </summary>
    [Parameter]
    public bool Sortable { get; set; }

    /// <summary>
    /// Whether sorting should be case sensitive for this column.
    /// </summary>
    [Parameter]
    public bool SortingCaseSensitive { get; set; }

    /// <summary>
    /// Whether the column is filterable.
    /// </summary>
    [Parameter]
    public bool Filterable { get; set; }

    /// <summary>
    /// Whether filtering should be case sensitive for this column.
    /// </summary>
    [Parameter]
    public bool FilteringCaseSensitive { get; set; }

    /// <summary>
    /// The name of a client-side function, registered with <c>registerScript</c> from
    /// <c>_content/IgniteUI.Blazor.GridLite/api.js</c>, that renders the column's cells.
    /// </summary>
    /// <remarks>
    /// Receives grid-lite's cell context (<c>value</c>, <c>column</c>, <c>row</c>, <c>parent</c>) and returns the cell
    /// content, such as a template built with the module's <c>html</c> tag. A name registered later applies when it
    /// registers.
    /// </remarks>
    [Parameter]
    public string? CellTemplateScript { get; set; }

    /// <summary>
    /// The name of a client-side function, registered with <c>registerScript</c> from
    /// <c>_content/IgniteUI.Blazor.GridLite/api.js</c>, that renders the column's header.
    /// </summary>
    /// <remarks>
    /// Receives grid-lite's header context (<c>column</c>, <c>parent</c>) and returns the header content, such as a
    /// template built with the module's <c>html</c> tag. A name registered later applies when it registers.
    /// </remarks>
    [Parameter]
    public string? HeaderTemplateScript { get; set; }

    /// <summary>
    /// The name of a client-side function, registered with <c>registerScript</c> from
    /// <c>_content/IgniteUI.Blazor.GridLite/api.js</c>, that compares two of the column's values when it sorts.
    /// </summary>
    /// <remarks>
    /// Called as <c>(a, b) =&gt; number</c> with the two values; returns a negative number, zero or a positive number,
    /// like <c>Array.prototype.sort</c>'s comparer. A name registered later applies when it registers.
    /// </remarks>
    [Parameter]
    public string? SortComparerScript { get; set; }

    // TODO: CellTemplate and HeaderTemplate as RenderFragment<T> parameters here, with context types
    // mirroring igniteui-grid-lite's IgcCellContext and IgcHeaderContext, once templates are supported.
}
