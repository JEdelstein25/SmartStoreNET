using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartStore.Services.Search;
using SmartStore.Services.Search.Modelling;
using SmartStore.Web.Framework.WebApi.Caching;

namespace SmartStore.WebApi.Services
{
    /// <summary>
    /// Binds the <see cref="CatalogSearchQuery"/> of POST ~/Products/Search from the query string or form (q, i, s, o and the other tokens
    /// of <see cref="CatalogSearchQueryFactory"/>), without facets, and limits the page size to the merchant's MaxTop.
    /// </summary>
    public class WebApiCatalogSearchQueryModelBinder : IModelBinder
    {
        private readonly ICatalogSearchQueryFactory _factory;
        private readonly WebApiCachingControllingData _controllingData;

        public WebApiCatalogSearchQueryModelBinder(ICatalogSearchQueryFactory factory, WebApiCachingControllingData controllingData)
        {
            _factory = factory;
            _controllingData = controllingData;
        }

        private CatalogSearchQuery NormalizeQuery(CatalogSearchQuery query)
        {
            var controllingData = _controllingData.Data();

            query = query
                .BuildFacetMap(false)
                .Slice(query.Skip, Math.Min(query.Take, controllingData.MaxTop));

            return query;
        }

        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            CatalogSearchQuery query;

            if (bindingContext.ModelType != typeof(CatalogSearchQuery))
            {
                query = new CatalogSearchQuery();
            }
            else
            {
                query = _factory.Current ?? _factory.CreateFromQuery();
            }

            bindingContext.Result = ModelBindingResult.Success(NormalizeQuery(query));
            return Task.CompletedTask;
        }
    }
}
