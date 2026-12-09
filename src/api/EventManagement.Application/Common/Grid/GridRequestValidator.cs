using FluentValidation;

namespace EventManagement.Application.Common.Grid;

/// <summary>Bounds every grid request so a client cannot ask for unbounded work.</summary>
public sealed class GridRequestValidator : AbstractValidator<GridRequest>
{
    public const int MaxBlockSize = 500;
    public const int MaxSortColumns = 5;
    public const int MaxFilterColumns = 20;
    public const int MaxConditionsPerColumn = 5;
    public const int MaxSearchLength = 200;

    public GridRequestValidator()
    {
        RuleFor(x => x.StartRow).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EndRow)
            .GreaterThan(x => x.StartRow)
            .Must((req, end) => end - req.StartRow <= MaxBlockSize)
            .WithMessage($"A single request may return at most {MaxBlockSize} rows.");
        RuleFor(x => x.SortModel.Count).LessThanOrEqualTo(MaxSortColumns).OverridePropertyName("sortModel");
        RuleFor(x => x.FilterModel.Count).LessThanOrEqualTo(MaxFilterColumns).OverridePropertyName("filterModel");
        RuleForEach(x => x.FilterModel.Values)
            .Must(f => f.Conditions is null || f.Conditions.Count <= MaxConditionsPerColumn)
            .OverridePropertyName("filterModel")
            .WithMessage($"A column filter may have at most {MaxConditionsPerColumn} conditions.");
        RuleFor(x => x.QuickSearch).MaximumLength(MaxSearchLength);
    }
}
