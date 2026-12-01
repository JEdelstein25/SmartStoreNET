using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace SmartStore.Web.Framework.UI
{
    public static class GridCommandExtensions
    {
        /// <summary>
        /// Applies the command's filters and sort order to <paramref name="current"/> (not the paging; see <see cref="PagedForCommand"/>).
        /// Members are property names or paths (<c>Customer.Email</c>), matched case-insensitively.
        /// </summary>
        public static IEnumerable<T> ForCommand<T>(this IEnumerable<T> current, GridCommand command)
        {
            Guard.NotNull(current, nameof(current));
            Guard.NotNull(command, nameof(command));

            var query = current.AsQueryable();
            var param = Expression.Parameter(typeof(T), "x");

            foreach (var filter in command.FilterDescriptors)
            {
                var predicate = BuildPredicate(param, filter);
                if (predicate != null)
                {
                    query = query.Where(Expression.Lambda<Func<T, bool>>(predicate, param));
                }
            }

            var sorts = command.SortDescriptors.ToList();
            if (sorts.Count == 0 && !(query is EnumerableQuery))
            {
                // Database providers need an order before Skip.
                var first = typeof(T).GetProperties().FirstOrDefault(x => x.PropertyType.IsPredefinedSimpleType())
                    ?? throw new NotSupportedException("Cannot find property to sort by.");
                sorts.Add(new SortDescriptor { Member = first.Name });
            }

            var ordered = false;
            foreach (var sort in sorts)
            {
                var member = MemberAccess(param, sort.Member);
                if (member == null)
                    continue;

                var methodName = (ordered ? "ThenBy" : "OrderBy") + (sort.SortDirection == ListSortDirection.Descending ? "Descending" : "");
                var call = Expression.Call(
                    typeof(Queryable),
                    methodName,
                    new[] { typeof(T), member.Type },
                    query.Expression,
                    Expression.Quote(Expression.Lambda(member, param)));

                query = query.Provider.CreateQuery<T>(call);
                ordered = true;
            }

            return query;
        }

        /// <summary>
        /// Takes the command's page. A page size of 0 returns all rows.
        /// </summary>
        public static IEnumerable<T> PagedForCommand<T>(this IEnumerable<T> current, GridCommand command)
        {
            if (command.PageSize <= 0)
                return current;

            return current.Skip((Math.Max(command.Page, 1) - 1) * command.PageSize).Take(command.PageSize);
        }

        /// <summary>
        /// The value of the first filter on <paramref name="member"/> (and <paramref name="filterOperator"/>), or an empty string.
        /// </summary>
        public static string GetValueFromAppliedFilters(this IEnumerable<GridFilter> filters, string member, GridFilterOperator? filterOperator = null)
        {
            var filter = filters?.FirstOrDefault(x =>
                x.Member.IsCaseInsensitiveEqual(member) &&
                (!filterOperator.HasValue || x.Operator == filterOperator.Value));

            return filter == null ? "" : Convert.ToString(filter.Value, CultureInfo.InvariantCulture).EmptyNull();
        }

        private static Expression MemberAccess(Expression instance, string path)
        {
            foreach (var name in path.SplitSafe("."))
            {
                var prop = instance.Type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (prop == null)
                    return null;

                instance = Expression.Property(instance, prop);
            }

            return instance;
        }

        private static Expression BuildPredicate(ParameterExpression param, GridFilter filter)
        {
            var member = MemberAccess(param, filter.Member);
            if (member == null)
                return null;

            var type = member.Type;
            var underlying = Nullable.GetUnderlyingType(type) ?? type;

            if (filter.Operator == GridFilterOperator.Contains || filter.Operator == GridFilterOperator.StartsWith || filter.Operator == GridFilterOperator.EndsWith)
            {
                if (type != typeof(string))
                    return null;

                var text = Convert.ToString(filter.Value, CultureInfo.InvariantCulture).EmptyNull();
                var method = typeof(string).GetMethod(filter.Operator.ToString(), new[] { typeof(string) });

                return Expression.AndAlso(
                    Expression.NotEqual(member, Expression.Constant(null, typeof(string))),
                    Expression.Call(member, method, Expression.Constant(text)));
            }

            object value;
            try
            {
                value = ConvertValue(filter.Value, underlying);
            }
            catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is OverflowException || ex is NotSupportedException || ex is ArgumentException)
            {
                // A value the column cannot hold matches no row.
                return Expression.Constant(false);
            }

            if (value == null && type.IsValueType && type == underlying)
                return Expression.Constant(false);

            Expression constant = Expression.Constant(value, type);

            if (type == typeof(string) && filter.Operator != GridFilterOperator.IsEqualTo && filter.Operator != GridFilterOperator.IsNotEqualTo)
            {
                // Strings have no < operator: compare string.Compare(member, value) with 0.
                member = Expression.Call(typeof(string).GetMethod(nameof(string.Compare), new[] { typeof(string), typeof(string) }), member, constant);
                constant = Expression.Constant(0);
            }

            switch (filter.Operator)
            {
                case GridFilterOperator.IsEqualTo: return Expression.Equal(member, constant);
                case GridFilterOperator.IsNotEqualTo: return Expression.NotEqual(member, constant);
                case GridFilterOperator.IsLessThan: return Expression.LessThan(member, constant);
                case GridFilterOperator.IsLessThanOrEqualTo: return Expression.LessThanOrEqual(member, constant);
                case GridFilterOperator.IsGreaterThan: return Expression.GreaterThan(member, constant);
                case GridFilterOperator.IsGreaterThanOrEqualTo: return Expression.GreaterThanOrEqual(member, constant);
                default: return null;
            }
        }

        private static object ConvertValue(object value, Type type)
        {
            if (value == null || type.IsInstanceOfType(value))
                return value;

            var text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (text.IsEmpty() && type != typeof(string))
                return null;

            if (type.IsEnum)
                return Enum.Parse(type, text, true);

            return TypeDescriptor.GetConverter(type).ConvertFromInvariantString(text);
        }
    }
}
