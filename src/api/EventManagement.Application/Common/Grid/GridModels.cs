using System.Text.Json;

namespace EventManagement.Application.Common.Grid;

/// <summary>
/// A block request from the AG Grid Infinite Row Model. Shape mirrors AG Grid's
/// <c>IGetRowsParams</c> (startRow, endRow, sortModel, filterModel) plus a free-text quick search.
/// </summary>
public sealed record GridRequest
{
    public int StartRow { get; init; }
    public int EndRow { get; init; } = 100;
    public IReadOnlyList<GridSortModel> SortModel { get; init; } = [];
    public IReadOnlyDictionary<string, GridFilterModel> FilterModel { get; init; } = new Dictionary<string, GridFilterModel>();
    public string? QuickSearch { get; init; }
}

/// <summary>One AG Grid sort entry: <c>{ colId: "title", sort: "asc" }</c>.</summary>
public sealed record GridSortModel(string ColId, string Sort);

/// <summary>
/// One AG Grid Community column filter (text / number / date), either a single condition or a
/// combined model with <see cref="Operator"/> and <see cref="Conditions"/>.
/// </summary>
public sealed record GridFilterModel
{
    public string? FilterType { get; init; }
    public string? Type { get; init; }

    /// <summary>String for text filters, number for number filters.</summary>
    public JsonElement? Filter { get; init; }

    /// <summary>Upper bound for number <c>inRange</c>.</summary>
    public JsonElement? FilterTo { get; init; }

    /// <summary>Date filter value, AG Grid format <c>yyyy-MM-dd HH:mm:ss</c>.</summary>
    public string? DateFrom { get; init; }

    /// <summary>Upper bound for date <c>inRange</c>.</summary>
    public string? DateTo { get; init; }

    /// <summary><c>AND</c> / <c>OR</c> when <see cref="Conditions"/> is set.</summary>
    public string? Operator { get; init; }

    public IReadOnlyList<GridFilterModel>? Conditions { get; init; }
}

/// <summary>A block of rows plus the total match count, so the grid knows the last row.</summary>
public sealed record GridResult<T>(IReadOnlyList<T> Rows, int TotalCount);
