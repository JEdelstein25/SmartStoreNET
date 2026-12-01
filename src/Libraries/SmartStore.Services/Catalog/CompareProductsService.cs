using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Search;

namespace SmartStore.Services.Catalog
{
    /// <summary>
    /// Compare products service
    /// </summary>
    public partial class CompareProductsService : ICompareProductsService
    {
        private const string COMPARE_PRODUCTS_COOKIE_NAME = "sm.CompareProducts";
        private const string ValueKey = "CompareProductIds";

        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IProductService _productService;
        private readonly ICatalogSearchService _catalogSearchService;
        private readonly PrivacySettings _privacySettings;

        public CompareProductsService(
            IHttpContextAccessor httpContextAccessor,
            IProductService productService,
            ICatalogSearchService catalogSearchService,
            PrivacySettings privacySettings)
        {
            _httpContextAccessor = httpContextAccessor;
            _productService = productService;
            _catalogSearchService = catalogSearchService;
            _privacySettings = privacySettings;
        }

        #region Utilities

        /// <summary>
        /// Gets a "compare products" identifier list
        /// </summary>
        /// <returns>"compare products" identifier list</returns>
        protected virtual HashSet<int> GetComparedProductIds()
        {
            var compareCookie = _httpContextAccessor.HttpContext?.Request.Cookies[COMPARE_PRODUCTS_COOKIE_NAME];
            if (compareCookie.IsEmpty())
            {
                return new HashSet<int>();
            }

            // Same format as the former multi-value HttpCookie: "CompareProductIds=1&CompareProductIds=2".
            var values = QueryHelpers.ParseQuery(compareCookie)[ValueKey];

            var result = new HashSet<int>(values.Select(x => x.ToInt()));
            return result;
        }

        #endregion

        #region Methods

        /// <summary>
        /// Clears a "compare products" list
        /// </summary>
        public virtual void ClearCompareProducts()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext != null && httpContext.Request.Cookies.ContainsKey(COMPARE_PRODUCTS_COOKIE_NAME))
            {
                httpContext.Response.Cookies.Delete(COMPARE_PRODUCTS_COOKIE_NAME, CreateCookieOptions(httpContext));
            }
        }

        /// <summary>
        /// Gets a "compare products" list
        /// </summary>
        /// <returns>"Compare products" list</returns>
        public virtual IList<Product> GetComparedProducts()
        {
            var productIds = GetComparedProductIds();
            var products = _productService.GetProductsByIds(productIds.ToArray());
            var result = products.Where(x => !x.Deleted && x.Published && !x.IsSystemProduct).ToList();

            return result;
        }

        public virtual int GetComparedProductsCount()
        {
            var productIds = GetComparedProductIds();
            if (productIds.Count == 0)
                return 0;

            var searchQuery = new CatalogSearchQuery()
                .VisibleOnly()
                .WithProductIds(productIds.ToArray())
                .BuildHits(false);

            var result = _catalogSearchService.Search(searchQuery);
            return result.TotalHitsCount;
        }

        /// <summary>
        /// Removes a product from a "compare products" list
        /// </summary>
        /// <param name="productId">Product identifier</param>
        public virtual void RemoveProductFromCompareList(int productId)
        {
            var oldProductIds = GetComparedProductIds();
            var newProductIds = new List<int>();
            newProductIds.AddRange(oldProductIds);
            newProductIds.Remove(productId);

            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null || !httpContext.Request.Cookies.ContainsKey(COMPARE_PRODUCTS_COOKIE_NAME))
            {
                return;
            }

            SetCompareCookie(httpContext, newProductIds);
        }

        /// <summary>
        /// Adds a product to a "compare products" list
        /// </summary>
        /// <param name="productId">Product identifier</param>
        public virtual void AddProductToCompareList(int productId)
        {
            var oldProductIds = GetComparedProductIds();
            var newProductIds = new List<int>();
            newProductIds.Add(productId);

            foreach (int oldProductId in oldProductIds)
            {
                if (oldProductId != productId)
                    newProductIds.Add(oldProductId);
            }

            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null)
            {
                return;
            }

            int maxProducts = 4;
            SetCompareCookie(httpContext, newProductIds.Take(maxProducts));
        }

        private void SetCompareCookie(HttpContext httpContext, IEnumerable<int> productIds)
        {
            var value = string.Join("&", productIds.Select(x => ValueKey + "=" + x));
            var options = CreateCookieOptions(httpContext);
            options.Expires = DateTime.UtcNow.AddDays(10.0);

            httpContext.Response.Cookies.Append(COMPARE_PRODUCTS_COOKIE_NAME, value, options);
        }

        private CookieOptions CreateCookieOptions(HttpContext httpContext)
        {
            var secure = httpContext.Request.IsHttps();
            return new CookieOptions
            {
                HttpOnly = true,
                Secure = secure,
                SameSite = secure ? (SameSiteMode)_privacySettings.SameSiteMode : SameSiteMode.Lax
            };
        }

        #endregion
    }
}
