using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SmartStore.Services.Search.Modelling
{
    /// <summary>
    /// Binds <see cref="ForumSearchQuery"/> from the current request through <see cref="IForumSearchQueryFactory"/>.
    /// The web framework registers it for <see cref="ForumSearchQuery"/> with a model binder provider.
    /// </summary>
    public class ForumSearchQueryModelBinder : IModelBinder
    {
        private readonly IForumSearchQueryFactory _factory;

        public ForumSearchQueryModelBinder(IForumSearchQueryFactory factory)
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
            if (modelType != typeof(ForumSearchQuery))
            {
                bindingContext.Result = ModelBindingResult.Success(new ForumSearchQuery());
                return Task.CompletedTask;
            }

            bindingContext.Result = ModelBindingResult.Success(_factory.CreateFromQuery());
            return Task.CompletedTask;
        }
    }
}
