using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SmartStore.Services.Catalog.Modelling
{
    /// <summary>
    /// Binds <see cref="ProductVariantQuery"/> from the current request through <see cref="IProductVariantQueryFactory"/>.
    /// The web framework registers it for <see cref="ProductVariantQuery"/> with a model binder provider.
    /// </summary>
    public class ProductAttributeQueryModelBinder : IModelBinder
    {
        private readonly IProductVariantQueryFactory _factory;

        public ProductAttributeQueryModelBinder(IProductVariantQueryFactory factory)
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
            if (modelType != typeof(ProductVariantQuery))
            {
                bindingContext.Result = ModelBindingResult.Success(new ProductVariantQuery());
                return Task.CompletedTask;
            }

            bindingContext.Result = ModelBindingResult.Success(_factory.CreateFromQuery());
            return Task.CompletedTask;
        }
    }
}
