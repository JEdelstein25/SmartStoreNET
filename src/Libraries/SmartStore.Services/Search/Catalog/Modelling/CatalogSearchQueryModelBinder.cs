using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SmartStore.Services.Search.Modelling
{
    /// <summary>
    /// Binds <see cref="CatalogSearchQuery"/> from the current request through <see cref="ICatalogSearchQueryFactory"/>.
    /// The web framework registers it for <see cref="CatalogSearchQuery"/> with a model binder provider.
    /// </summary>
    public class CatalogSearchQueryModelBinder : IModelBinder
    {
        private readonly ICatalogSearchQueryFactory _factory;

        public CatalogSearchQueryModelBinder(ICatalogSearchQueryFactory factory)
        {
            _factory = factory;
        }

        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            if (_factory.Current != null)
            {
                // Don't bind again for current request.
                bindingContext.Result = ModelBindingResult.Success(_factory.Current);
                return Task.CompletedTask;
            }

            var modelType = bindingContext.ModelType;
            if (modelType != typeof(CatalogSearchQuery))
            {
                bindingContext.Result = ModelBindingResult.Success(new CatalogSearchQuery());
                return Task.CompletedTask;
            }

            bindingContext.Result = ModelBindingResult.Success(_factory.CreateFromQuery());
            return Task.CompletedTask;
        }
    }
}
