using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Blogs;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.News;
using SmartStore.Core.Domain.Topics;
using SmartStore.Services.Localization;
using SmartStore.Services.Security;
using SmartStore.Services.Seo;
using SmartStore.Services.Stores;
using SmartStore.Services.Topics;

namespace SmartStore.Services.Cms
{
    public partial class LinkResolver : ILinkResolver
    {
        /// <remarks>
        /// {0} : Expression w/o q
        /// {1} : LanguageId
        /// {2} : Store
        /// {3} : RolesIdent
        /// </remarks>
        internal const string LINKRESOLVER_KEY = "linkresolver:{0}-{1}-{2}-{3}";

        // 0: Expression
        internal const string LINKRESOLVER_PATTERN_KEY = "linkresolver:{0}-*";

        protected readonly ICommonServices _services;
        protected readonly IUrlRecordService _urlRecordService;
        protected readonly ILocalizedEntityService _localizedEntityService;
        protected readonly IAclService _aclService;
        protected readonly IStoreMappingService _storeMappingService;
        protected readonly ITopicService _topicService;
        protected readonly LinkGenerator _linkGenerator;
        protected readonly IHttpContextAccessor _httpContextAccessor;

        public LinkResolver(
            ICommonServices services,
            IUrlRecordService urlRecordService,
            ILocalizedEntityService localizedEntityService,
            IAclService aclService,
            IStoreMappingService storeMappingService,
            ITopicService topicService,
            LinkGenerator linkGenerator,
            IHttpContextAccessor httpContextAccessor)
        {
            _services = services;
            _urlRecordService = urlRecordService;
            _localizedEntityService = localizedEntityService;
            _aclService = aclService;
            _storeMappingService = storeMappingService;
            _topicService = topicService;
            _linkGenerator = linkGenerator;
            _httpContextAccessor = httpContextAccessor;
        }

        public DbQuerySettings QuerySettings { get; set; } = DbQuerySettings.Default;

        public virtual LinkResolverResult Resolve(string linkExpression, IEnumerable<CustomerRole> roles = null, int languageId = 0, int storeId = 0)
        {
            if (linkExpression.IsEmpty())
            {
                return new LinkResolverResult { Type = LinkType.Url, Status = LinkStatus.NotFound };
            }

            if (roles == null)
            {
                roles = _services.WorkContext.CurrentCustomer.CustomerRoleMappings.Select(x => x.CustomerRole);
            }

            if (languageId == 0)
            {
                languageId = _services.WorkContext.WorkingLanguage.Id;
            }

            if (storeId == 0)
            {
                storeId = _services.StoreContext.CurrentStore.Id;
            }

            var d = Parse(linkExpression);
            var queryString = d.QueryString;

            if (d.Type == LinkType.Url)
            {
                var url = d.Value.ToString();
                if (url.EmptyNull().StartsWith("~"))
                {
                    // ~/path > {PathBase}/path
                    url = GetPathBase(storeId) + url.Substring(1);
                }
                d.Link = d.Label = url;
            }
            else if (d.Type == LinkType.File)
            {
                d.Link = d.Label = d.Value.ToString();
            }
            else
            {
                var cacheKey = LINKRESOLVER_KEY.FormatInvariant(
                    d.Expression.EmptyNull().ToLower(),
                    languageId,
                    storeId,
                    string.Join(",", roles.Where(x => x.Active).Select(x => x.Id)));

                d = _services.Cache.Get(cacheKey, () =>
                {
                    var d2 = d.Clone();

                    switch (d2.Type)
                    {
                        case LinkType.Product:
                            GetEntityData<Product>(d2, storeId, languageId, x => new ResolverEntitySummary
                            {
                                Name = x.Name,
                                Published = x.Published,
                                Deleted = x.Deleted,
                                SubjectToAcl = x.SubjectToAcl,
                                LimitedToStores = x.LimitedToStores,
                                PictureId = x.MainPictureId
                            });
                            break;
                        case LinkType.Category:
                            GetEntityData<Category>(d2, storeId, languageId, x => new ResolverEntitySummary
                            {
                                Name = x.Name,
                                Published = x.Published,
                                Deleted = x.Deleted,
                                SubjectToAcl = x.SubjectToAcl,
                                LimitedToStores = x.LimitedToStores,
                                PictureId = x.MediaFileId
                            });
                            break;
                        case LinkType.Manufacturer:
                            GetEntityData<Manufacturer>(d2, storeId, languageId, x => new ResolverEntitySummary
                            {
                                Name = x.Name,
                                Published = x.Published,
                                Deleted = x.Deleted,
                                LimitedToStores = x.LimitedToStores,
                                PictureId = x.MediaFileId
                            });
                            break;
                        case LinkType.Topic:
                            GetEntityData<Topic>(d2, storeId, languageId, x => null);
                            break;
                        case LinkType.BlogPost:
                            GetEntityData<BlogPost>(d2, storeId, languageId, x => new ResolverEntitySummary
                            {
                                Name = x.Title,
                                Published = x.IsPublished,
                                LimitedToStores = x.LimitedToStores,
                                PictureId = x.MediaFileId
                            });
                            break;
                        case LinkType.NewsItem:
                            GetEntityData<NewsItem>(d2, storeId, languageId, x => new ResolverEntitySummary
                            {
                                Name = x.Title,
                                Published = x.Published,
                                LimitedToStores = x.LimitedToStores,
                                PictureId = x.MediaFileId
                            });
                            break;
                        default:
                            throw new SmartException("Unknown link builder type.");
                    }

                    return d2;
                });
            }

            var result = new LinkResolverResult
            {
                Type = d.Type,
                Status = d.Status,
                Value = d.Value,
                Link = d.Link,
                QueryString = queryString,
                Label = d.Label,
                Id = d.Id,
                PictureId = d.PictureId
            };

            // Check ACL and limited to stores.
            switch (d.Type)
            {
                case LinkType.Product:
                case LinkType.Category:
                case LinkType.Manufacturer:
                case LinkType.Topic:
                case LinkType.BlogPost:
                case LinkType.NewsItem:
                    var entityName = d.Type.ToString();

                    if (d.CheckLimitedToStores &&
                        d.LimitedToStores &&
                        d.Status == LinkStatus.Ok &&
                        !QuerySettings.IgnoreMultiStore &&
                        !_storeMappingService.Authorize(entityName, d.Id, storeId))
                    {
                        result.Status = LinkStatus.NotFound;
                    }
                    else if (d.SubjectToAcl &&
                        d.Status == LinkStatus.Ok &&
                        !QuerySettings.IgnoreAcl &&
                        !_aclService.Authorize(entityName, d.Id, roles))
                    {
                        result.Status = LinkStatus.Forbidden;
                    }
                    break;
            }

            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TokenizeExpression(string expression, out string type, out string path, out string query)
        {
            type = null;
            path = null;
            query = null;

            if (string.IsNullOrWhiteSpace(expression))
            {
                return false;
            }

            var colonIndex = expression.IndexOf(':');
            if (colonIndex > -1)
            {
                type = expression.Substring(0, colonIndex);
                if (type.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    type = null;
                    colonIndex = -1;
                }
            }

            path = expression.Substring(colonIndex + 1);

            var qmIndex = path.IndexOf('?');
            if (qmIndex > -1)
            {
                query = path.Substring(qmIndex + 1);
                path = path.Substring(0, qmIndex);
            }

            return true;
        }

        /// <summary>
        /// Gets the application's path base from the current request or, without a request (e.g. in background tasks), from the store URL.
        /// </summary>
        private PathString GetPathBase(int storeId)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext != null)
            {
                return httpContext.Request.PathBase;
            }

            var storeUrl = _services.StoreService.GetStoreById(storeId)?.Url;
            if (storeUrl.HasValue() && Uri.TryCreate(storeUrl, UriKind.Absolute, out var uri))
            {
                return new PathString(uri.AbsolutePath.TrimEnd('/').NullEmpty());
            }

            return PathString.Empty;
        }

        protected virtual string GetLocalized(int entityId, string localeKeyGroup, string localeKey, int languageId, string defaultValue)
        {
            return _localizedEntityService.GetLocalizedValue(languageId, entityId, localeKeyGroup, localeKey).NullEmpty() ?? defaultValue.NullEmpty();
        }

        protected virtual LinkResolverData Parse(string linkExpression)
        {
            if (TokenizeExpression(linkExpression, out var type, out var path, out var query))
            {
                if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse(type, true, out LinkType linkType))
                {
                    var result = new LinkResolverData { Type = linkType, Expression = string.Concat(type, ":", path) };

                    switch (linkType)
                    {
                        case LinkType.Product:
                        case LinkType.Category:
                        case LinkType.Manufacturer:
                        case LinkType.Topic:
                        case LinkType.BlogPost:
                        case LinkType.NewsItem:
                            if (int.TryParse(path, out var id))
                            {
                                // Reduce thrown exceptions in console
                                result.Value = id;
                            }
                            else
                            {
                                result.Value = path;
                            }

                            result.QueryString = query;
                            break;
                        case LinkType.Url:
                            result.Value = path + (query.HasValue() ? "?" + query : "");
                            break;
                        case LinkType.File:
                            result.Value = path;
                            result.QueryString = query;
                            break;
                        default:
                            throw new SmartException("Unknown link builder type.");
                    }

                    return result;
                }
            }

            return new LinkResolverData { Type = LinkType.Url, Value = linkExpression.EmptyNull() };
        }

        internal void GetEntityData<T>(
            LinkResolverData data,
            int storeId,
            int languageId,
            Expression<Func<T, ResolverEntitySummary>> selector) where T : BaseEntity
        {
            ResolverEntitySummary summary = null;
            string systemName = null;

            if (data.Value is string)
            {
                data.Id = 0;
                systemName = (string)data.Value;
            }
            else
            {
                data.Id = (int)data.Value;
            }

            if (data.Type == LinkType.Topic)
            {
                Topic topic = null;

                if (string.IsNullOrEmpty(systemName))
                {
                    topic = _services.DbContext.Set<Topic>()
                        .AsNoTracking()
                        .FirstOrDefault(x => x.Id == data.Id);
                }
                else
                {
                    topic = _topicService.GetTopicBySystemName(systemName, storeId, false);
                    data.CheckLimitedToStores = false;
                }

                if (topic != null)
                {
                    summary = new ResolverEntitySummary
                    {
                        Id = topic.Id,
                        Name = topic.SystemName,
                        Title = topic.Title,
                        ShortTitle = topic.ShortTitle,
                        Published = topic.IsPublished,
                        SubjectToAcl = topic.SubjectToAcl,
                        LimitedToStores = topic.LimitedToStores
                    };
                }
            }
            else
            {
                summary = _services.DbContext.Set<T>()
                    .AsNoTracking()
                    .Where(x => x.Id == data.Id)
                    .Select(selector)
                    .FirstOrDefault();
            }

            if (summary != null)
            {
                var entityName = data.Type.ToString();

                data.Id = summary.Id != 0 ? summary.Id : data.Id;
                data.SubjectToAcl = summary.SubjectToAcl;
                data.LimitedToStores = summary.LimitedToStores;
                data.PictureId = summary.PictureId;
                data.Status = summary.Deleted
                    ? LinkStatus.NotFound
                    : summary.Published ? LinkStatus.Ok : LinkStatus.Hidden;

                switch (data.Type)
                {
                    case LinkType.Topic:
                        data.Label = GetLocalized(data.Id, entityName, nameof(Topic.ShortTitle), languageId, null)
                            ?? GetLocalized(data.Id, entityName, "Title", languageId, null)
                            ?? summary.ShortTitle.NullEmpty()
                            ?? summary.Title.NullEmpty()
                            ?? summary.Name;
                        break;
                    case LinkType.BlogPost:
                    case LinkType.NewsItem:
                        data.Label = GetLocalized(data.Id, entityName, "Title", languageId, summary.Name);
                        break;
                    default:
                        data.Label = GetLocalized(data.Id, entityName, "Name", languageId, summary.Name);
                        break;
                }

                data.Slug = _urlRecordService.GetActiveSlug(data.Id, entityName, languageId).NullEmpty() ?? _urlRecordService.GetActiveSlug(data.Id, entityName, 0);
                if (!string.IsNullOrEmpty(data.Slug))
                {
                    var httpContext = _httpContextAccessor.HttpContext;
                    var routeValues = new RouteValueDictionary(new { SeName = data.Slug });

                    data.Link = httpContext != null
                        ? _linkGenerator.GetPathByRouteValues(httpContext, entityName, routeValues)
                        : _linkGenerator.GetPathByRouteValues(entityName, routeValues, GetPathBase(storeId));
                }
            }
            else
            {
                data.Label = systemName;
                data.Status = LinkStatus.NotFound;
            }
        }
    }

    internal class ResolverEntitySummary
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Title { get; set; }
        public string ShortTitle { get; set; }
        public bool Deleted { get; set; }
        public bool Published { get; set; }
        public bool SubjectToAcl { get; set; }
        public bool LimitedToStores { get; set; }
        public int? PictureId { get; set; }
    }
}
