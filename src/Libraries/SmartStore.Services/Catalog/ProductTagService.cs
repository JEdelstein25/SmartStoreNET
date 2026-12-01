using System;
using System.Collections.Generic;
using System.Linq;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Stores;

namespace SmartStore.Services.Catalog
{
    public partial class ProductTagService : ScopedServiceBase, IProductTagService
    {
        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : store ID
        /// {1} : include hidden
        /// </remarks>
        private const string PRODUCTTAG_COUNT_KEY = "producttag:count-{0}-{1}";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        private const string PRODUCTTAG_PATTERN_KEY = "producttag:*";

        private readonly IRepository<ProductTag> _productTagRepository;
        private readonly IRepository<StoreMapping> _storeMappingRepository;
        private readonly ICacheManager _cacheManager;

        public ProductTagService(
            IRepository<ProductTag> productTagRepository,
            IRepository<StoreMapping> storeMappingRepository,
            ICacheManager cacheManager)
        {
            _productTagRepository = productTagRepository;
            _storeMappingRepository = storeMappingRepository;
            _cacheManager = cacheManager;

            QuerySettings = DbQuerySettings.Default;
        }

        public DbQuerySettings QuerySettings { get; set; }

        public virtual IList<ProductTag> GetAllProductTags(bool includeHidden = false)
        {
            var query = _productTagRepository.Table;

            if (!includeHidden)
            {
                query = query.Where(x => x.Published);
            }

            var productTags = query.ToList();
            return productTags;
        }

        public virtual IList<string> GetAllProductTagNames()
        {
            var query = from pt in _productTagRepository.TableUntracked
                        orderby pt.Name ascending
                        select pt.Name;
            return query.ToList();
        }

        public virtual ProductTag GetProductTagById(int productTagId)
        {
            if (productTagId == 0)
            {
                return null;
            }

            var productTag = _productTagRepository.GetById(productTagId);
            return productTag;
        }

        public virtual ProductTag GetProductTagByName(string name)
        {
            var query = from pt in _productTagRepository.Table
                        where pt.Name == name
                        select pt;

            var productTag = query.FirstOrDefault();
            return productTag;
        }

        public virtual void DeleteProductTag(ProductTag productTag)
        {
            if (productTag != null)
            {
                _productTagRepository.Delete(productTag);

                HasChanges = true;

                if (!IsInScope)
                {
                    _cacheManager.RemoveByPattern(PRODUCTTAG_PATTERN_KEY);
                }
            }
        }

        public virtual void InsertProductTag(ProductTag productTag)
        {
            Guard.NotNull(productTag, nameof(productTag));

            _productTagRepository.Insert(productTag);

            HasChanges = true;

            if (!IsInScope)
            {
                _cacheManager.RemoveByPattern(PRODUCTTAG_PATTERN_KEY);
            }
        }

        public virtual void UpdateProductTag(ProductTag productTag)
        {
            Guard.NotNull(productTag, nameof(productTag));

            _productTagRepository.Update(productTag);

            HasChanges = true;

            if (!IsInScope)
            {
                _cacheManager.RemoveByPattern(PRODUCTTAG_PATTERN_KEY);
            }
        }

        public virtual void UpdateProductTags(Product product, string[] tagNames)
        {
            Guard.NotNull(product, nameof(product));

            _productTagRepository.Context.LoadCollection(product, (Product x) => x.ProductTags);

            if (!(tagNames?.Any() ?? false))
            {
                // Remove all tag mappings.
                if (product.ProductTags.Any())
                {
                    HasChanges = true;
                    product.ProductTags.Clear();
                }
            }
            else
            {
                // Remove tag mappings.
                var tagsToRemove = new List<ProductTag>();
                var newTagNames = new HashSet<string>(tagNames
                    .Select(x => x.TrimSafe())
                    .Where(x => x.HasValue()),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var existingTag in product.ProductTags)
                {
                    var found = false;
                    foreach (var tagName in newTagNames)
                    {
                        if (existingTag.Name.IsCaseInsensitiveEqual(tagName))
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        tagsToRemove.Add(existingTag);
                    }
                }

                foreach (var tag in tagsToRemove)
                {
                    HasChanges = true;
                    product.ProductTags.Remove(tag);
                }

                // Add tag mappings.
                if (newTagNames.Any())
                {
                    var oldAutoCommit = _productTagRepository.AutoCommitEnabled;

                    // True because tags must be saved and assigned an id prior adding a mapping.
                    _productTagRepository.AutoCommitEnabled = true;

                    try
                    {
                        foreach (var name in newTagNames)
                        {
                            ProductTag tag = null;
                            var existingTag = GetProductTagByName(name);

                            if (existingTag == null)
                            {
                                tag = new ProductTag { Name = name, Published = true };

                                HasChanges = true;
                                _productTagRepository.Insert(tag);
                            }
                            else
                            {
                                tag = existingTag;
                            }

                            if (!product.ProductTags.Any(x => x.Id == tag.Id))
                            {
                                HasChanges = true;
                                product.ProductTags.Add(tag);
                            }
                        }
                    }
                    finally
                    {
                        _productTagRepository.AutoCommitEnabled = oldAutoCommit;
                    }
                }
            }

            if (HasChanges && !IsInScope)
            {
                _cacheManager.RemoveByPattern(PRODUCTTAG_PATTERN_KEY);
            }
        }

        public virtual int GetProductCount(int productTagId, int storeId, bool includeHidden = false)
        {
            var dictionary = GetProductCount(storeId, includeHidden);

            if (dictionary.TryGetValue(productTagId, out var count))
            {
                return count;
            }

            return 0;
        }

        protected virtual Dictionary<int, int> GetProductCount(int storeId, bool includeHidden)
        {
            var storeToken = QuerySettings.IgnoreMultiStore ? "0" : storeId.ToString();
            var key = string.Format(PRODUCTTAG_COUNT_KEY, storeId, includeHidden.ToString().ToLower());

            // TODO: ACL.

            return _cacheManager.Get(key, () =>
            {
                // Counts like the former ProductTagCountLoadAll stored procedure: tags without a matching product are left out.
                var storeMappings = _storeMappingRepository.TableUntracked;
                var tagCount =
                    from pt in _productTagRepository.TableUntracked
                    where includeHidden || pt.Published
                    from p in pt.Products
                    where !p.Deleted && p.Published && p.Visibility == ProductVisibility.Full
                        && (storeId == 0 || !p.LimitedToStores || storeMappings.Any(sm => sm.EntityId == p.Id && sm.EntityName == "Product" && sm.StoreId == storeId))
                    group p by pt.Id into g
                    select new ProductTagWithCount { ProductTagId = g.Key, ProductCount = g.Count() };

                return tagCount.ToDictionary(x => x.ProductTagId, x => x.ProductCount);
            });
        }

        protected override void OnClearCache()
        {
            _cacheManager.RemoveByPattern(PRODUCTTAG_PATTERN_KEY);
        }

        private class ProductTagWithCount
        {
            public int ProductTagId { get; set; }
            public int ProductCount { get; set; }
        }
    }
}
