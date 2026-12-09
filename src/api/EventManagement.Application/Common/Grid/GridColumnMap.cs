using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using EventManagement.Application.Common.Exceptions;

namespace EventManagement.Application.Common.Grid;

/// <summary>
/// Whitelist of grid columns for one entity, translating AG Grid sort/filter models into
/// strongly-typed, parameterised LINQ expressions that EF Core turns into SQL.
/// </summary>
/// <remarks>
/// SECURITY: column ids from the client are only ever used as dictionary keys. They are never
/// reflected onto properties or concatenated into SQL. Unknown columns/operators are rejected (400).
/// Every value is captured in a closure so EF Core emits a SQL parameter, never a literal.
/// </remarks>
public sealed class GridColumnMap<T>
{
    private readonly Dictionary<string, GridColumn> _columns = new(StringComparer.OrdinalIgnoreCase);

    public GridColumnMap<T> Text(string colId, Expression<Func<T, string?>> selector)
        => Add(colId, new TextColumn(selector, Sorter(selector)));

    public GridColumnMap<T> Number<TNumber>(string colId, Expression<Func<T, TNumber>> selector)
        where TNumber : struct, INumber<TNumber>
        => Add(colId, new NumberColumn<TNumber>(selector, Sorter(selector)));

    public GridColumnMap<T> Date(string colId, Expression<Func<T, DateTimeOffset>> selector)
        => Add(colId, new DateColumn(selector, Sorter(selector)));

    public GridColumnMap<T> Date(string colId, Expression<Func<T, DateTimeOffset?>> selector)
        => Add(colId, new DateColumn(selector, Sorter(selector)));

    /// <summary>An enum column filtered with a text filter against the enum member names.</summary>
    public GridColumnMap<T> Enum<TEnum>(string colId, Expression<Func<T, TEnum>> selector)
        where TEnum : struct, Enum
        => Add(colId, new EnumColumn<TEnum>(selector, Sorter(selector)));

    public IQueryable<T> ApplyFilters(IQueryable<T> query, IReadOnlyDictionary<string, GridFilterModel> filterModel)
    {
        foreach (var (colId, filter) in filterModel)
        {
            var column = GetColumn(colId);
            var parameter = Expression.Parameter(typeof(T), "x");
            var member = ParameterReplacer.Replace(column.Selector, parameter);
            var body = BuildCombined(column, filter, member);
            query = query.Where(Expression.Lambda<Func<T, bool>>(body, parameter));
        }

        return query;
    }

    /// <summary>
    /// Applies the requested sort, then a stable tie-breaker so paging never skips or repeats rows.
    /// </summary>
    public IOrderedQueryable<T> ApplySort(
        IQueryable<T> query,
        IReadOnlyList<GridSortModel> sortModel,
        Func<IQueryable<T>, IOrderedQueryable<T>> defaultSort,
        Func<IOrderedQueryable<T>, IOrderedQueryable<T>> tieBreaker)
    {
        IOrderedQueryable<T>? ordered = null;
        foreach (var sort in sortModel)
        {
            var descending = sort.Sort.ToUpperInvariant() switch
            {
                "ASC" => false,
                "DESC" => true,
                _ => throw new InvalidQueryException($"Unknown sort direction '{sort.Sort}'."),
            };
            ordered = GetColumn(sort.ColId).Sort(ordered ?? query, descending, ordered is null);
        }

        return tieBreaker(ordered ?? defaultSort(query));
    }

    private GridColumnMap<T> Add(string colId, GridColumn column)
    {
        _columns.Add(colId, column);
        return this;
    }

    private GridColumn GetColumn(string colId)
        => _columns.TryGetValue(colId, out var column)
            ? column
            : throw new InvalidQueryException($"Column '{colId}' cannot be sorted or filtered.");

    private static Expression BuildCombined(GridColumn column, GridFilterModel filter, Expression member)
    {
        if (filter.Conditions is not { Count: > 0 } conditions)
        {
            return column.BuildPredicate(filter, member);
        }

        var isOr = string.Equals(filter.Operator, "OR", StringComparison.OrdinalIgnoreCase);
        if (!isOr && !string.Equals(filter.Operator ?? "AND", "AND", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidQueryException($"Unknown filter operator '{filter.Operator}'.");
        }

        return conditions
            .Select(c => column.BuildPredicate(c, member))
            .Aggregate((left, right) => isOr ? Expression.OrElse(left, right) : Expression.AndAlso(left, right));
    }

    private static Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>> Sorter<TKey>(Expression<Func<T, TKey>> selector)
        => (query, descending, isFirst) => (isFirst, descending) switch
        {
            (true, false) => query.OrderBy(selector),
            (true, true) => query.OrderByDescending(selector),
            (false, false) => ((IOrderedQueryable<T>)query).ThenBy(selector),
            (false, true) => ((IOrderedQueryable<T>)query).ThenByDescending(selector),
        };

    /// <summary>Wraps a value in a closure so EF Core parameterises it instead of inlining a literal.</summary>
    private static Expression Param<TValue>(TValue value)
    {
        Expression<Func<TValue>> capture = () => value;
        return capture.Body;
    }

    private static InvalidQueryException UnsupportedOperator(GridFilterModel f)
        => new($"Filter operator '{f.Type}' is not supported for '{f.FilterType}' columns.");

    private abstract class GridColumn(LambdaExpression selector, Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>> sort)
    {
        public LambdaExpression Selector { get; } = selector;
        public Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>> Sort { get; } = sort;

        public abstract Expression BuildPredicate(GridFilterModel filter, Expression member);
    }

    private sealed class TextColumn(LambdaExpression selector, Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>> sort)
        : GridColumn(selector, sort)
    {
        private static readonly MethodInfo ContainsMethod = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
        private static readonly MethodInfo StartsWithMethod = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;
        private static readonly MethodInfo EndsWithMethod = typeof(string).GetMethod(nameof(string.EndsWith), [typeof(string)])!;

        public override Expression BuildPredicate(GridFilterModel filter, Expression member)
        {
            var nullValue = Expression.Constant(null, typeof(string));
            var isNull = Expression.Equal(member, nullValue);
            var notNull = Expression.NotEqual(member, nullValue);

            switch (filter.Type)
            {
                case "blank":
                    return Expression.OrElse(isNull, Expression.Equal(member, Param(string.Empty)));
                case "notBlank":
                    return Expression.AndAlso(notNull, Expression.NotEqual(member, Param(string.Empty)));
            }

            var text = ReadText(filter);
            var value = Param(text);
            return filter.Type switch
            {
                "contains" => Expression.AndAlso(notNull, Expression.Call(member, ContainsMethod, value)),
                "notContains" => Expression.OrElse(isNull, Expression.Not(Expression.Call(member, ContainsMethod, value))),
                "equals" => Expression.Equal(member, value),
                "notEqual" => Expression.OrElse(isNull, Expression.NotEqual(member, value)),
                "startsWith" => Expression.AndAlso(notNull, Expression.Call(member, StartsWithMethod, value)),
                "endsWith" => Expression.AndAlso(notNull, Expression.Call(member, EndsWithMethod, value)),
                _ => throw UnsupportedOperator(filter),
            };
        }
    }

    private sealed class EnumColumn<TEnum>(LambdaExpression selector, Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>> sort)
        : GridColumn(selector, sort)
        where TEnum : struct, Enum
    {
        public override Expression BuildPredicate(GridFilterModel filter, Expression member)
        {
            // Non-nullable enum: blank never matches, notBlank always matches.
            if (filter.Type is "blank" or "notBlank")
            {
                return Expression.Constant(filter.Type == "notBlank");
            }

            // Resolve the text operator against member names in memory, then filter with IN (...).
            var text = ReadText(filter);
            Func<string, bool> matches = filter.Type switch
            {
                "contains" => n => n.Contains(text, StringComparison.OrdinalIgnoreCase),
                "notContains" => n => !n.Contains(text, StringComparison.OrdinalIgnoreCase),
                "equals" => n => n.Equals(text, StringComparison.OrdinalIgnoreCase),
                "notEqual" => n => !n.Equals(text, StringComparison.OrdinalIgnoreCase),
                "startsWith" => n => n.StartsWith(text, StringComparison.OrdinalIgnoreCase),
                "endsWith" => n => n.EndsWith(text, StringComparison.OrdinalIgnoreCase),
                _ => throw UnsupportedOperator(filter),
            };

            var values = System.Enum.GetValues<TEnum>().Where(v => matches(v.ToString())).ToList();
            return Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(TEnum)], Param(values), member);
        }
    }

    private sealed class NumberColumn<TNumber>(LambdaExpression selector, Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>> sort)
        : GridColumn(selector, sort)
        where TNumber : struct, INumber<TNumber>
    {
        public override Expression BuildPredicate(GridFilterModel filter, Expression member)
        {
            if (filter.Type is "blank" or "notBlank")
            {
                return Expression.Constant(filter.Type == "notBlank");
            }

            var value = Param(ReadNumber(filter.Filter, filter));
            return filter.Type switch
            {
                "equals" => Expression.Equal(member, value),
                "notEqual" => Expression.NotEqual(member, value),
                "lessThan" => Expression.LessThan(member, value),
                "lessThanOrEqual" => Expression.LessThanOrEqual(member, value),
                "greaterThan" => Expression.GreaterThan(member, value),
                "greaterThanOrEqual" => Expression.GreaterThanOrEqual(member, value),
                "inRange" => Expression.AndAlso(
                    Expression.GreaterThanOrEqual(member, value),
                    Expression.LessThanOrEqual(member, Param(ReadNumber(filter.FilterTo, filter)))),
                _ => throw UnsupportedOperator(filter),
            };
        }

        private static TNumber ReadNumber(JsonElement? element, GridFilterModel filter)
        {
            if (element is not { ValueKind: JsonValueKind.Number } number)
            {
                throw new InvalidQueryException($"Filter '{filter.Type}' requires a numeric value.");
            }

            return TNumber.Parse(number.GetRawText(), NumberStyles.Number, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Date filters compare whole UTC days, matching AG Grid's date-only filter UI:
    /// "equals 2026-03-01" means any time on that day.
    /// </summary>
    private sealed class DateColumn(LambdaExpression selector, Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>> sort)
        : GridColumn(selector, sort)
    {
        private static readonly string[] Formats = ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss"];

        public override Expression BuildPredicate(GridFilterModel filter, Expression member)
        {
            var isNullable = Nullable.GetUnderlyingType(member.Type) is not null;
            if (filter.Type is "blank" or "notBlank")
            {
                if (!isNullable)
                {
                    return Expression.Constant(filter.Type == "notBlank");
                }

                var nullValue = Expression.Constant(null, member.Type);
                return filter.Type == "blank" ? Expression.Equal(member, nullValue) : Expression.NotEqual(member, nullValue);
            }

            var dayStart = ParseDay(filter.DateFrom, filter);
            var start = Param(dayStart);
            var nextDay = Param(dayStart.AddDays(1));
            Expression Lt(Expression v) => Expression.LessThan(member, Lift(v, member.Type));
            Expression Ge(Expression v) => Expression.GreaterThanOrEqual(member, Lift(v, member.Type));

            return filter.Type switch
            {
                "equals" => Expression.AndAlso(Ge(start), Lt(nextDay)),
                "notEqual" => Expression.OrElse(Lt(start), Ge(nextDay)),
                "lessThan" => Lt(start),
                "lessThanOrEqual" => Lt(nextDay),
                "greaterThan" => Ge(nextDay),
                "greaterThanOrEqual" => Ge(start),
                "inRange" => Expression.AndAlso(Ge(start), Lt(Param(ParseDay(filter.DateTo, filter).AddDays(1)))),
                _ => throw UnsupportedOperator(filter),
            };
        }

        private static Expression Lift(Expression value, Type target)
            => value.Type == target ? value : Expression.Convert(value, target);

        private static DateTimeOffset ParseDay(string? raw, GridFilterModel filter)
        {
            if (!DateTime.TryParseExact(raw, Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                throw new InvalidQueryException($"Filter '{filter.Type}' requires a date in 'yyyy-MM-dd' format.");
            }

            return new DateTimeOffset(parsed.Date, TimeSpan.Zero);
        }
    }

    private static string ReadText(GridFilterModel filter)
        => filter.Filter is { ValueKind: JsonValueKind.String } s
            ? s.GetString()!
            : throw new InvalidQueryException($"Filter '{filter.Type}' requires a text value.");

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        public static Expression Replace(LambdaExpression lambda, ParameterExpression to)
            => new ParameterReplacer(lambda.Parameters[0], to).Visit(lambda.Body);

        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
