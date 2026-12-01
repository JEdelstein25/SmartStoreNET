using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Security;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Seo
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public class RewriteUrlAttribute : Attribute, IAuthorizationFilter, IOrderedFilter
    {
        public RewriteUrlAttribute(SslRequirement sslRequirement)
        {
            SslRequirement = sslRequirement;
            // As the MVC 5 route table (RouteTable.Routes) was configured: lowercase URLs, no trailing slash.
            AppendTrailingSlash = false;
            LowercaseUrls = true;
            Order = 100;
        }

        // Taken from the request services when not set.
        public Lazy<SeoSettings> SeoSettings { get; set; }
        public Lazy<SecuritySettings> SecuritySettings { get; set; }
        public Lazy<IStoreContext> StoreContext { get; set; }
        public Lazy<IWebHelper> WebHelper { get; set; }
        public Lazy<IWorkContext> WorkContext { get; set; }

        public SslRequirement SslRequirement { get; set; }
        public bool AppendTrailingSlash { get; set; }
        public bool LowercaseUrls { get; set; }
        public int Order { get; set; }

        public virtual void OnAuthorization(AuthorizationFilterContext filterContext)
        {
            // don't apply filter to child methods
            if (filterContext.IsChildAction())
                return;

            var request = filterContext.HttpContext.Request;

            // only redirect for GET requests, 
            // otherwise the browser might not propagate the verb and request body correctly.
            if (!HttpMethods.IsGet(request.Method))
                return;

            if (!DataSettings.DatabaseIsInstalled())
                return;

            // The attribute instance is shared by all requests: request services go into the rewrite context, not into properties.
            var services = filterContext.HttpContext.RequestServices;
            var currentStore = (StoreContext?.Value ?? services.GetRequiredService<IStoreContext>()).CurrentStore;
            var originalUrl = new Uri(request.GetEncodedUrl());

            var rewriteContext = new RewriteContext
            {
                Request = request,
                OriginalUrl = originalUrl,
                IsLoopback = originalUrl.IsLoopback || request.IsLocal(),
                CurrentStore = currentStore,
                SecurityMode = currentStore.GetSecurityMode(),
                IsAdmin = (WorkContext?.Value ?? services.GetRequiredService<IWorkContext>()).IsAdmin,
                SeoSettings = SeoSettings?.Value ?? services.GetRequiredService<SeoSettings>(),
                SecuritySettings = SecuritySettings?.Value ?? services.GetRequiredService<SecuritySettings>(),
                WebHelper = WebHelper?.Value ?? services.GetRequiredService<IWebHelper>()
            };

            // Applies HTTP protocol rule
            TryRewriteScheme(rewriteContext);

            // Applies canonical host name rule
            TryRewriteHostName(rewriteContext);

            // Applies trailing slash and lowercase rules
            TryRewritePath(rewriteContext);

            if (rewriteContext.Url.HasValue())
            {
                filterContext.Result = new RedirectResult(rewriteContext.Url, rewriteContext.Permanent ?? !rewriteContext.IsLoopback);
            }
        }

        /// <summary>
        /// Applies HTTP protocol rule
        /// </summary>
        private bool TryRewriteScheme(RewriteContext context)
        {
            if (context.IsLoopback && !context.SecuritySettings.UseSslOnLocalhost)
                return false;

            var webHelper = context.WebHelper;

            var currentConnectionSecured = webHelper.IsCurrentConnectionSecured();
            var currentStore = context.CurrentStore;

            // all pages are forced to be SSL no matter of the specified value
            var sslRequirement = currentStore.ForceSslForAllPages ? SslRequirement.Yes : this.SslRequirement;

            switch (sslRequirement)
            {
                case SslRequirement.Yes:
                    {
                        if (!currentConnectionSecured && context.SecurityMode > HttpSecurityMode.Unsecured)
                        {
                            // Redirect to HTTPS version of page
                            context.Url = webHelper.GetThisPageUrl(true, true);
                            return true;
                        }
                    }
                    break;
                case SslRequirement.No:
                    {
                        if (currentConnectionSecured)
                        {
                            // Redirect to HTTP version of page
                            context.Url = webHelper.GetThisPageUrl(true, false);
                            return true;
                        }
                    }
                    break;
                default:
                    return false;
            }

            return false;
        }

        /// <summary>
        /// Applies canonical host name rule
        /// </summary>
        private bool TryRewriteHostName(RewriteContext context)
        {
            var rule = context.SeoSettings.CanonicalHostNameRule;
            if (rule == CanonicalHostNameRule.NoRule)
                return false;

            if (context.IsLoopback)
            {
                // Allows testing of "localtest.me"
                return false;
            }

            var uri = context.Url == null ? context.OriginalUrl : new Uri(context.Url);
            var url = context.Url ?? uri.ToString();
            var protocol = uri.Scheme.ToLower();
            var isHttps = protocol.IsCaseInsensitiveEqual("https");
            var startsWith = "{0}://www.".FormatInvariant(protocol);
            var hasPrefix = url.StartsWith(startsWith, StringComparison.OrdinalIgnoreCase);

            if (isHttps)
            {
                if (context.SecurityMode == HttpSecurityMode.SharedSsl)
                {
                    // Don't attempt to redirect when shared SSL is being used and current request is secured.
                    // Redirecting from http://ssl.bla.com to https://www.ssl.bla.com will most probably fail.
                    return false;
                }
            }

            if (hasPrefix && rule == CanonicalHostNameRule.OmitWww)
            {
                context.Url = url.Replace("://www.", "://");
                return true;
            }

            if (!hasPrefix && rule == CanonicalHostNameRule.RequireWww)
            {
                context.Url = url.Replace("{0}://".FormatInvariant(protocol), startsWith);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Applies trailing slash and lowercase rules
        /// </summary>
        private bool TryRewritePath(RewriteContext context)
        {
            // Be tolerant in backend
            if (context.IsAdmin)
                return false;

            // Don't try to fix root path
            if (context.Request.Path.Value.IsEmpty() || context.Request.Path.Value == "/")
                return false;

            bool rewritten = false;

            var url = context.Url ?? context.OriginalUrl.ToString();
            var queryIndex = url.IndexOf('?');

            if (queryIndex == -1)
            {
                bool hasTrailingSlash = url[url.Length - 1] == '/';

                if (this.AppendTrailingSlash)
                {
                    // Append a trailing slash to the end of the URL.
                    if (!hasTrailingSlash)
                    {
                        url += "/";
                        rewritten = true;
                    }
                }
                else
                {
                    // Trim a trailing slash from the end of the URL.
                    if (hasTrailingSlash)
                    {
                        url = url.TrimEnd('/');
                        rewritten = true;
                    }
                }
            }
            else
            {
                bool hasTrailingSlash = url[queryIndex - 1] == '/';

                if (this.AppendTrailingSlash)
                {
                    // Append a trailing slash to the end of the URL but before the query string.
                    if (!hasTrailingSlash)
                    {
                        url = url.Insert(queryIndex, "/");
                        rewritten = true;
                    }
                }
                else
                {
                    // Trim a trailing slash to the end of the URL but before the query string.
                    if (hasTrailingSlash)
                    {
                        url = url.Remove(queryIndex - 1, 1);
                        rewritten = true;
                    }
                }
            }

            if (this.LowercaseUrls)
            {
                foreach (char c in url)
                {
                    if (char.IsUpper(c))
                    {
                        var qIndex = url.IndexOf('?');
                        url = qIndex == -1
                            ? url.ToLower()
                            : url.Substring(0, qIndex).ToLower() + url.Substring(qIndex);

                        rewritten = true;
                        break;
                    }
                    if (c == '?')
                    {
                        break;
                    }
                }
            }

            if (rewritten)
            {
                context.Url = url;
            }

            return rewritten;
        }

        class RewriteContext
        {
            public Uri OriginalUrl { get; set; }
            public bool IsLoopback { get; set; }
            public HttpSecurityMode SecurityMode { get; set; }
            public HttpRequest Request { get; set; }
            public SeoSettings SeoSettings { get; set; }
            public SecuritySettings SecuritySettings { get; set; }
            public IWebHelper WebHelper { get; set; }
            public Store CurrentStore { get; set; }
            public bool IsAdmin { get; set; }

            public string Url { get; set; }
            public bool? Permanent { get; set; }
        }
    }
}
