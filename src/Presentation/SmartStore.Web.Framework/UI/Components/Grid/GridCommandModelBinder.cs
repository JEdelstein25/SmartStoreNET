using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// Binds a <see cref="GridCommand"/> from the parameters the client grid posts (or sends in the query string):
    /// <c>page</c>, <c>size</c>, <c>sort[i][field]</c>, <c>sort[i][dir]</c>, <c>filter[i][field]</c>, <c>filter[i][type]</c>
    /// and <c>filter[i][value]</c>.
    /// </summary>
    public class GridCommandModelBinder : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            var values = bindingContext.ValueProvider;
            string Get(string key) => values.GetValue(key).FirstValue;

            var command = new GridCommand();

            if (int.TryParse(Get("page"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page > 0)
            {
                command.Page = page;
            }

            if (int.TryParse(Get("size"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) && size > 0)
            {
                command.PageSize = size;
            }

            for (var i = 0; ; i++)
            {
                var field = Get($"sort[{i}][field]");
                if (field.IsEmpty())
                    break;

                command.SortDescriptors.Add(new SortDescriptor
                {
                    Member = field,
                    SortDirection = Get($"sort[{i}][dir]").IsCaseInsensitiveEqual("desc") ? ListSortDirection.Descending : ListSortDirection.Ascending
                });
            }

            for (var i = 0; ; i++)
            {
                var field = Get($"filter[{i}][field]");
                if (field.IsEmpty())
                    break;

                if (GridFilter.TryParseOperator(Get($"filter[{i}][type]"), out var op))
                {
                    command.FilterDescriptors.Add(new GridFilter { Member = field, Operator = op, Value = Get($"filter[{i}][value]") });
                }
            }

            bindingContext.Result = ModelBindingResult.Success(command);
            return Task.CompletedTask;
        }
    }
}
