using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartStore.Services.Search;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Models.Search
{
    public interface ISearchResultModel
    {
        CatalogSearchResult SearchResult { get; }
    }

    public interface IForumSearchResultModel
    {
        ForumSearchResult SearchResult { get; }
    }

    /// <summary>
    /// Returns <see cref="SearchResultModelBinder"/> for <see cref="ISearchResultModel"/> and <see cref="IForumSearchResultModel"/> parameters.
    /// </summary>
    public class SearchResultModelBinderProvider : IModelBinderProvider
    {
        public IModelBinder GetBinder(ModelBinderProviderContext context)
        {
            var modelType = context.Metadata.ModelType;
            return typeof(ISearchResultModel).IsAssignableFrom(modelType) || typeof(IForumSearchResultModel).IsAssignableFrom(modelType)
                ? new SearchResultModelBinder()
                : null;
        }
    }

    /// <summary>
    /// Binds a child action's search result parameter (e.g. of the facet filters) to the search result the view passed
    /// in the route values, or else to the model of the view that invoked the child action.
    /// </summary>
    public class SearchResultModelBinder : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            var actionContext = bindingContext.ActionContext;
            if (!actionContext.RouteData.Values.TryGetValue(bindingContext.FieldName, out var model) || model is string)
            {
                model = GetRootViewModel(actionContext);
            }

            var modelType = bindingContext.ModelType;

            if ((typeof(ISearchResultModel).IsAssignableFrom(modelType) && model is ISearchResultModel) ||
                (typeof(IForumSearchResultModel).IsAssignableFrom(modelType) && model is IForumSearchResultModel))
            {
                bindingContext.Result = ModelBindingResult.Success(model);
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// The model of the main action's view: MVC 5 read it from the root controller's ViewData.
        /// </summary>
        private static object GetRootViewModel(ActionContext context)
        {
            var viewContext = context.GetParentViewContext();
            while (viewContext?.GetParentViewContext() != null)
            {
                viewContext = viewContext.GetParentViewContext();
            }

            return viewContext?.ViewData.Model;
        }
    }
}
