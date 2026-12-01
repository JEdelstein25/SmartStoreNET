using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Constraints;
using SmartStore.Core.Data;
using SmartStore.Services.Media;
using SmartStore.Web.Framework;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.Web.Infrastructure
{
    public partial class StoreRoutes : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            var idConstraint = new MinRouteConstraint(1);

            /* Media
			----------------------------------------*/

            // By default IIS handles requests for static files (through its static file handler, even if they don't exist physically), but we don't want that. 
            // Registering the following patterns ensures that MVC catches this requests and passes them to our media controller.
            // Within this controller we gonna find the actual file and stream it back to the client, 
            // or - in case of blob storage - redirect the client to the computed public url.

            var mediaPublicPath = MediaFileSystem.GetMediaPublicPath();

            void RegisterMediaRoute(string routeName, string actionName, string url)
            {
                routes.MapControllerRoute(routeName,
                    mediaPublicPath + url + "/{*path}",
                    new { controller = "Media", action = actionName });
            }

            #region V3 Media legacy routes

            //// Match URL pattern /{pub}/image/{id}/{path}[?{query}], e.g. '/media/image/234/myproduct.png?size=250' 
            //SmartUrlRoutingModule.RegisterRoutablePath(@"/{0}image/([1-9]\d*|0)/.*?$".FormatInvariant(mediaPublicPath), "GET|HEAD");
            //routes.MapRoute("Image",
            //	mediaPublicPath + "image/{id}/{*name}",
            //	new { controller = "Media", action = "Image" },
            //	//new { id = new MinRouteConstraint(0) }, // Don't bother with this, the Regex matches this already
            //	new[] { "SmartStore.Web.Controllers" });

            #endregion

            #region Media routes

            // Legacy URL redirection: match URL pattern /{pub}/uploaded/{path}[?{query}], e.g. '/media/uploaded/subfolder/image.png' 
            SmartUrlRoutingModule.RegisterRoutablePath(@"/{0}uploaded/.*?$".FormatInvariant(mediaPublicPath), "GET|HEAD");
            RegisterMediaRoute("MediaUploaded", "Uploaded", "uploaded");

            // Legacy tenant URL redirection: match URL pattern /{pub}/{tenant}/uploaded/{path}[?{query}], e.g. '/media/default/uploaded/subfolder/image.png' 
            var str = DataSettings.Current.TenantName + "/uploaded";
            SmartUrlRoutingModule.RegisterRoutablePath(@"/{0}{1}/.*?$".FormatInvariant(mediaPublicPath, str), "GET|HEAD");
            RegisterMediaRoute("MediaUploadedWithTenant", "Uploaded", str);

            // Legacy media URL redirection: /{pub}/image/{id}/{path}[?{query}], e.g. '/media/image/234/myproduct.png?size=250' 
            SmartUrlRoutingModule.RegisterRoutablePath(@"/{0}image/([1-9]\d*|0)/.*?$".FormatInvariant(mediaPublicPath), "GET|HEAD");
            RegisterMediaRoute("MediaImage", "Image", "image");

            // Match URL pattern /{pub}/media/{id}/{path}[?{query}], e.g. '/media/234/{album}/myproduct.png?size=250'
            SmartUrlRoutingModule.RegisterRoutablePath(@"/{0}[0-9]*/.*?$".FormatInvariant(mediaPublicPath), "GET|HEAD");
            RegisterMediaRoute("Media", "File", "{id}");

            #endregion


            /* Common
			----------------------------------------*/

            routes.MapLocalizedRoute("HomePage",
                "",
                new { controller = "Home", action = "Index" });

            routes.MapLocalizedRoute("Register",
                "register/",
                new { controller = "Customer", action = "Register" });

            routes.MapLocalizedRoute("Login",
                "login/",
                new { controller = "Customer", action = "Login" });

            routes.MapLocalizedRoute("Logout",
                "logout/",
                new { controller = "Customer", action = "Logout" });

            routes.MapLocalizedRoute("ContactUs",
                "contactus",
                new { controller = "Home", action = "ContactUs" });

            routes.MapLocalizedRoute("ShoppingCart",
                "cart/",
                new { controller = "ShoppingCart", action = "Cart" });

            routes.MapLocalizedRoute("Wishlist",
                "wishlist/{customerGuid?}",
                new { controller = "ShoppingCart", action = "Wishlist" });

            routes.MapLocalizedRoute("TopicLegacy",
                "t/{SystemName}",
                new { controller = "Topic", action = "TopicDetailsLegacy" });

            routes.MapLocalizedRoute("Search",
                "search/",
                new { controller = "Search", action = "Search" });

            routes.MapLocalizedRoute("InstantSearch",
                "instantsearch",
                new { controller = "Search", action = "InstantSearch" });

            routes.MapLocalizedRoute("ChangeCurrency",
                "changecurrency/{customercurrency}",
                new { controller = "Common", action = "CurrencySelected" },
                new { customercurrency = idConstraint });

            routes.MapControllerRoute("ChangeLanguage",
                "changelanguage/{langid}",
                new { controller = "Common", action = "SetLanguage" },
                new { langid = idConstraint });

            routes.MapLocalizedRoute("ChangeTaxType",
                "changetaxtype/{customertaxtype}",
                new { controller = "Common", action = "TaxTypeSelected" },
                new { customertaxtype = idConstraint });


            /* Catalog
			----------------------------------------*/

            routes.MapLocalizedRoute("ManufacturerList",
                "manufacturer/all/",
                new { controller = "Catalog", action = "ManufacturerAll" });

            routes.MapLocalizedRoute("ProductsByTag",
                "producttag/{productTagId}/{*path}",
                new { controller = "Catalog", action = "ProductsByTag" },
                new { productTagId = idConstraint });

            routes.MapLocalizedRoute("ProductTagsAll",
                "producttag/all/",
                new { controller = "Catalog", action = "ProductTagsAll" });

            routes.MapLocalizedRoute("RecentlyViewedProducts",
                "recentlyviewedproducts/",
                new { controller = "Catalog", action = "RecentlyViewedProducts" });

            routes.MapLocalizedRoute("RecentlyAddedProducts",
                "newproducts/",
                new { controller = "Catalog", action = "RecentlyAddedProducts" });

            routes.MapLocalizedRoute("RecentlyAddedProductsRSS",
                "newproducts/rss",
                new { controller = "Catalog", action = "RecentlyAddedProductsRss" });

            routes.MapLocalizedRoute("CompareProducts",
                "compareproducts/",
                new { controller = "Catalog", action = "CompareProducts" });

            routes.MapLocalizedRoute("CookieManager",
                "cookiemanager/",
                new { controller = "Common", action = "CookieManager" });

            /* Shopping Cart
			----------------------------------------*/

            // add product to cart (without any attributes and options). used on catalog pages.
            routes.MapLocalizedRoute("AddProductToCartSimple",
                "cart/addproductsimple/{productId}",
                new { controller = "ShoppingCart", action = "AddProductSimple" },
                new { productId = idConstraint });

            // add product to cart (with attributes and options). used on the product details pages.
            routes.MapLocalizedRoute("AddProductToCart",
                "cart/addproduct/{productId}/{shoppingCartTypeId}",
                new { controller = "ShoppingCart", action = "AddProduct" },
                new { productId = idConstraint, shoppingCartTypeId = idConstraint });


            /* Checkout
			----------------------------------------*/

            routes.MapLocalizedRoute("Checkout",
                "checkout/",
                new { controller = "Checkout", action = "Index" });


            /* Newsletter
			----------------------------------------*/

            routes.MapLocalizedRoute("NewsletterActivation",
                "newsletter/subscriptionactivation/{token}/{active}",
                new { controller = "Newsletter", action = "SubscriptionActivation" },
                new { token = new GuidConstraint(false) });

            routes.MapLocalizedRoute("SubscribeNewsletter", // COMPAT: subscribenewsletter >> newsletter/subscribe
                "Newsletter/Subscribe",
                new { controller = "Newsletter", action = "Subscribe" });


            /* Customer
			----------------------------------------*/

            routes.MapLocalizedRoute("AccountActivation",
                "customer/activation",
                new { controller = "Customer", action = "AccountActivation" });

            routes.MapLocalizedRoute("CustomerProfile",
                "profile/{id?}",
                new { controller = "Profile", action = "Index" },
                new { id = idConstraint });


            /* Blog
			----------------------------------------*/

            routes.MapLocalizedRoute("Blog",
                "blog",
                new { controller = "Blog", action = "List" });

            routes.MapLocalizedRoute("BlogByTag",
                "blog/tag/{tag}",
                new { controller = "Blog", action = "BlogByTag" });

            routes.MapLocalizedRoute("BlogByMonth",
                "blog/month/{month}",
                new { controller = "Blog", action = "BlogByMonth" });

            routes.MapLocalizedRoute("BlogRSS",
                "blog/rss",
                new { controller = "Blog", action = "ListRss" });


            /* Boards
			----------------------------------------*/

            routes.MapLocalizedRoute("Boards",
                "boards",
                new { controller = "Boards", action = "Index" });

            routes.MapLocalizedRoute("BoardPostCreate",
                "boards/postcreate/{id}/{quote?}",
                new { controller = "Boards", action = "PostCreate" },
                new { id = idConstraint });

            routes.MapLocalizedRoute("TopicSlug",
                "boards/topic/{id}/{slug?}",
                new { controller = "Boards", action = "Topic" },
                new { id = idConstraint });

            routes.MapLocalizedRoute("TopicSlugPaged",
                "boards/topic/{id}/{slug}/page/{page}",
                new { controller = "Boards", action = "Topic" },
                new { id = idConstraint, page = idConstraint });

            routes.MapLocalizedRoute("ForumSlug",
                "boards/forum/{id}/{slug?}",
                new { controller = "Boards", action = "Forum" },
                new { id = idConstraint });

            routes.MapLocalizedRoute("ForumSlugPaged",
                "boards/forum/{id}/{slug}/page/{page}",
                new { controller = "Boards", action = "Forum" },
                new { id = idConstraint, page = idConstraint });

            routes.MapLocalizedRoute("ForumGroupSlug",
                "boards/forumgroup/{id}/{slug?}",
                new { controller = "Boards", action = "ForumGroup" },
                new { id = idConstraint });

            routes.MapLocalizedRoute("BoardSearch",
                "boards/search",
                new { controller = "Boards", action = "Search" });


            /* Misc
			----------------------------------------*/

            routes.MapLocalizedRoute("RegisterResult",
                "registerresult/{resultId}",
                new { controller = "Customer", action = "RegisterResult" },
                new { resultId = idConstraint });

            routes.MapLocalizedRoute("PrivateMessages",
                "privatemessages/{tab?}",
                new { controller = "PrivateMessages", action = "Index" },
                new { tab = @"inbox|sent" });

            routes.MapLocalizedRoute("NewsArchive",
                "news",
                new { controller = "News", action = "List" });

            routes.MapLocalizedRoute("NewsRss",
                "news/rss",
                new { controller = "News", action = "rss" });

            routes.MapLocalizedRoute("Sitemap",
                "sitemap",
                new { controller = "Home", action = "Sitemap" });

            routes.MapLocalizedRoute("XmlSitemap",
                "sitemap.xml",
                new { controller = "Media", action = "XmlSitemap" });

            routes.MapLocalizedRoute("StoreClosed",
                "storeclosed",
                new { controller = "Home", action = "StoreClosed" });

            routes.MapControllerRoute("robots.txt",
                "robots.txt",
                new { controller = "Common", action = "RobotsTextFile" });

            routes.MapControllerRoute("browserconfig.xml",
                "browserconfig.xml",
                new { controller = "Common", action = "BrowserConfigXmlFile" });

            routes.MapLocalizedRoute("Settings",
                "settings",
                new { controller = "Common", action = "Settings" });

        }

        public int Priority { get; } = 0;
    }

}
