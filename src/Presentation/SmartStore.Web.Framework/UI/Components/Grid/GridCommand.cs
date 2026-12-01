using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Microsoft.AspNetCore.Mvc;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// The state of a data grid request: page, page size, sort order and filters.
    /// Bound from the request by <see cref="GridCommandModelBinder"/>, so an action takes it as a parameter
    /// (as Telerik's <c>GridCommand</c>): <c>public IActionResult List(GridCommand command)</c>.
    /// </summary>
    [ModelBinder(typeof(GridCommandModelBinder))]
    public class GridCommand
    {
        public GridCommand()
        {
            Page = 1;
            SortDescriptors = new List<SortDescriptor>();
            FilterDescriptors = new List<GridFilter>();
        }

        /// <summary>
        /// The 1-based page number.
        /// </summary>
        public int Page { get; set; }

        /// <summary>
        /// The number of rows per page. 0 means "all rows".
        /// </summary>
        public int PageSize { get; set; }

        public IList<SortDescriptor> SortDescriptors { get; private set; }

        public IList<GridFilter> FilterDescriptors { get; private set; }

        /// <summary>
        /// Creates a command from the serialized grid state (see <see cref="GridStateInfo"/>).
        /// </summary>
        /// <param name="orderBy">Sort expressions as <c>Member-asc~Member-desc</c>.</param>
        /// <param name="filter">Filter expressions as <c>Member~operator~value</c>, joined by <c>~and~</c>.</param>
        public static GridCommand Parse(int page, int pageSize, string orderBy, string filter)
        {
            var command = new GridCommand { Page = Math.Max(page, 1), PageSize = Math.Max(pageSize, 0) };

            foreach (var part in orderBy.SplitSafe("~"))
            {
                var dash = part.LastIndexOf('-');
                var member = dash > 0 ? part.Substring(0, dash) : part;
                var dir = dash > 0 ? part.Substring(dash + 1) : "asc";

                command.SortDescriptors.Add(new SortDescriptor
                {
                    Member = member,
                    SortDirection = dir.IsCaseInsensitiveEqual("desc") ? ListSortDirection.Descending : ListSortDirection.Ascending
                });
            }

            foreach (var part in filter.EmptyNull().Split(new[] { "~and~" }, StringSplitOptions.RemoveEmptyEntries))
            {
                var tokens = part.Split(new[] { '~' }, 3);
                if (tokens.Length == 3 && GridFilter.TryParseOperator(tokens[1], out var op))
                {
                    command.FilterDescriptors.Add(new GridFilter { Member = tokens[0], Operator = op, Value = tokens[2] });
                }
            }

            return command;
        }

        /// <summary>
        /// Serializes the sort order for <see cref="Parse"/>.
        /// </summary>
        public string FormatOrderBy()
        {
            return string.Join("~", SortDescriptors.Select(x => x.Member + "-" + (x.SortDirection == ListSortDirection.Descending ? "desc" : "asc")));
        }

        /// <summary>
        /// Serializes the filters for <see cref="Parse"/>.
        /// </summary>
        public string FormatFilter()
        {
            return string.Join("~and~", FilterDescriptors.Select(x => x.Member + "~" + GridFilter.FormatOperator(x.Operator) + "~" + Convert.ToString(x.Value, CultureInfo.InvariantCulture)));
        }
    }

    public class SortDescriptor
    {
        public string Member { get; set; }

        public ListSortDirection SortDirection { get; set; }
    }

    /// <summary>
    /// Filter operators. The member names are those of Telerik's <c>FilterOperator</c>.
    /// </summary>
    public enum GridFilterOperator
    {
        IsEqualTo,
        IsNotEqualTo,
        IsLessThan,
        IsLessThanOrEqualTo,
        IsGreaterThan,
        IsGreaterThanOrEqualTo,
        Contains,
        StartsWith,
        EndsWith
    }

    /// <summary>
    /// A filter on one column, as the client grid sends it (<c>filter[i][field]</c>, <c>[type]</c> and <c>[value]</c>).
    /// </summary>
    public class GridFilter
    {
        // The client grid's (Tabulator) filter types.
        private static readonly IReadOnlyDictionary<string, GridFilterOperator> _operators = new Dictionary<string, GridFilterOperator>(StringComparer.OrdinalIgnoreCase)
        {
            ["="] = GridFilterOperator.IsEqualTo,
            ["!="] = GridFilterOperator.IsNotEqualTo,
            ["<"] = GridFilterOperator.IsLessThan,
            ["<="] = GridFilterOperator.IsLessThanOrEqualTo,
            [">"] = GridFilterOperator.IsGreaterThan,
            [">="] = GridFilterOperator.IsGreaterThanOrEqualTo,
            ["like"] = GridFilterOperator.Contains,
            ["starts"] = GridFilterOperator.StartsWith,
            ["ends"] = GridFilterOperator.EndsWith
        };

        public string Member { get; set; }

        public GridFilterOperator Operator { get; set; }

        /// <summary>
        /// The value as the client sent it (a string), or a typed value set in code.
        /// </summary>
        public object Value { get; set; }

        public static bool TryParseOperator(string type, out GridFilterOperator op)
        {
            op = default;
            return type != null && _operators.TryGetValue(type, out op);
        }

        public static string FormatOperator(GridFilterOperator op)
        {
            return _operators.First(x => x.Value == op).Key;
        }
    }
}
