using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Security;

namespace SmartStore.Services.Catalog
{
    /// <summary>
    /// Recently viewed products service
    /// </summary>
    public partial class RecentlyViewedProductsService : IRecentlyViewedProductsService
    {
        #region Fields

        private readonly ICommonServices _services;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private const string CookieName = "SmartStore.RecentlyViewedProducts";
        private const string ValueKey = "RecentlyViewedProductIds";
        private readonly IProductService _productService;
        private readonly IAclService _aclService;
        private readonly CatalogSettings _catalogSettings;
        private readonly PrivacySettings _privacySettings;

        #endregion

        #region Ctor

        /// <summary>
        /// Ctor
        /// </summary>
        /// <param name="httpContextAccessor">HTTP context accessor</param>
        /// <param name="productService">Product service</param>
        /// <param name="catalogSettings">Catalog settings</param>
        public RecentlyViewedProductsService(
            ICommonServices services,
            IHttpContextAccessor httpContextAccessor,
            IProductService productService,
            IAclService aclService,
            CatalogSettings catalogSettings,
            PrivacySettings privacySettings)
        {
            _services = services;
            _httpContextAccessor = httpContextAccessor;
            _productService = productService;
            _aclService = aclService;
            _catalogSettings = catalogSettings;
            _privacySettings = privacySettings;
        }

        #endregion

        #region Utilities

        /// <summary>
        /// Gets a "recently viewed products" identifier list
        /// </summary>
        /// <returns>"recently viewed products" list</returns>
        protected IList<int> GetRecentlyViewedProductsIds()
        {
            return GetRecentlyViewedProductsIds(int.MaxValue);
        }

        /// <summary>
        /// Gets a "recently viewed products" identifier list
        /// </summary>
        /// <param name="number">Number of products to load</param>
        /// <returns>"recently viewed products" list</returns>
        protected IList<int> GetRecentlyViewedProductsIds(int number)
        {
            var productIds = new List<int>();
            var recentlyViewedCookie = _httpContextAccessor.HttpContext?.Request.Cookies[CookieName];
            if (recentlyViewedCookie.IsEmpty())
                return productIds;

            // Same format as the former multi-value HttpCookie: "RecentlyViewedProductIds=1&RecentlyViewedProductIds=2".
            var values = QueryHelpers.ParseQuery(recentlyViewedCookie)[ValueKey];

            productIds.AddRange(values.Select(x => int.Parse(x)).Distinct().Take(number));

            return productIds;
        }

        #endregion

        #region Methods

        /// <summary>
        /// Gets a "recently viewed products" list
        /// </summary>
        /// <param name="number">Number of products to load</param>
        /// <returns>"recently viewed products" list</returns>
        public virtual IList<Product> GetRecentlyViewedProducts(int number)
        {
            var productIds = GetRecentlyViewedProductsIds(number);
            var recentlyViewedProducts = _productService
                .GetProductsByIds(productIds.ToArray())
                .Where(x => x.Published && !x.Deleted && !x.IsSystemProduct && _aclService.Authorize(x))
                .ToList();

            return recentlyViewedProducts;
        }

        /// <summary>
        /// Adds a product to a recently viewed products list
        /// </summary>
        /// <param name="productId">Product identifier</param>
        public virtual void AddProductToRecentlyViewedList(int productId)
        {
            if (!_catalogSettings.RecentlyViewedProductsEnabled)
            {
                return;
            }

            var oldProductIds = GetRecentlyViewedProductsIds();
            var newProductIds = new List<int>(oldProductIds);

            newProductIds.Remove(productId);
            newProductIds.Insert(0, productId);

            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null)
            {
                return;
            }

            var maxProducts = _catalogSettings.RecentlyViewedProductsNumber;
            if (maxProducts <= 0)
            {
                maxProducts = 8;
            }

            var value = string.Join("&", newProductIds.Take(maxProducts).Select(x => ValueKey + "=" + x));
            var secure = _services.WebHelper.IsCurrentConnectionSecured();

            httpContext.Response.Cookies.Append(CookieName, value, new CookieOptions
            {
                Expires = DateTime.UtcNow.AddDays(10.0),
                HttpOnly = true,
                Secure = secure,
                SameSite = secure ? (SameSiteMode)_privacySettings.SameSiteMode : SameSiteMode.Lax
            });
        }

        #endregion
    }
}
