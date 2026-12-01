using Microsoft.AspNetCore.Routing;
using SmartStore.Core.Data;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Routing;
using SmartStore.Web.Framework.Seo;

namespace SmartStore.Web.Infrastructure
{
    public partial class SeoRoutes : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            // Main generic path route: resolves SEO slugs to the controller actions registered below.
            // Slugs are URL records in the database, so an uninstalled shop has none.
            if (DataSettings.DatabaseIsInstalled())
            {
                routes.MapGenericPathRoute();
            }

            GenericPathRoute.RegisterPaths(
                new GenericPath
                {
                    EntityName = "Product",
                    IdParamName = "productid",
                    Order = int.MinValue,
                    Controller = "Product",
                    Action = "ProductDetails",
                    Pattern = UrlTemplateFor("Product")
                },
                new GenericPath
                {
                    EntityName = "Category",
                    IdParamName = "categoryid",
                    Order = int.MinValue + 1,
                    Controller = "Catalog",
                    Action = "Category",
                    Pattern = UrlTemplateFor("Category")
                },
                new GenericPath
                {
                    EntityName = "Manufacturer",
                    IdParamName = "manufacturerid",
                    Order = int.MinValue + 2,
                    Controller = "Catalog",
                    Action = "Manufacturer",
                    Pattern = UrlTemplateFor("Manufacturer")
                },
                new GenericPath
                {
                    EntityName = "Topic",
                    IdParamName = "topicId",
                    Order = int.MinValue + 3,
                    Controller = "Topic",
                    Action = "TopicDetails",
                    Pattern = UrlTemplateFor("Topic")
                },
                new GenericPath
                {
                    EntityName = "NewsItem",
                    IdParamName = "newsItemId",
                    Order = int.MinValue + 4,
                    Controller = "News",
                    Action = "NewsItem",
                    Pattern = UrlTemplateFor("NewsItem")
                },
                new GenericPath
                {
                    EntityName = "BlogPost",
                    IdParamName = "blogPostId",
                    Order = int.MinValue + 5,
                    Controller = "Blog",
                    Action = "BlogPost",
                    Pattern = UrlTemplateFor("BlogPost")
                }
            );

            string UrlTemplateFor(string entityName)
            {
                var url = "{SeName}";
                var prefix = GenericPathRoute.GetUrlPrefixFor(entityName);
                if (prefix.HasValue())
                {
                    return prefix + "/" + "{SeName}";
                }

                return url;
            }
        }

        public int Priority { get; } = int.MinValue + 100;
    }
}
