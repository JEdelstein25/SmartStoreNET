using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartStore.Core;
using SmartStore.Core.Infrastructure;

namespace SmartStore
{
    public static class HttpExtensions
    {
        const string RememberPathKey = "AppRelativeCurrentExecutionFilePath.Original";

        private static readonly List<Tuple<string, string>> _sslHeaders = new List<Tuple<string, string>>
        {
            new Tuple<string, string>("Cluster-Https", "on"),
            new Tuple<string, string>("X-Forwarded-Proto", "https"),
            new Tuple<string, string>("x-arr-ssl", null),
            new Tuple<string, string>("X-Forwarded-Protocol", "https"),
            new Tuple<string, string>("X-Forwarded-Ssl", "on"),
            new Tuple<string, string>("X-Url-Scheme", "https")
        };

        /// <summary>
        /// Gets the <see cref="HttpRequest"/> of the given context, or <c>null</c> when there is no context.
        /// </summary>
        /// <returns>The <see cref="HttpRequest"/> instance or <c>null</c>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static HttpRequest SafeGetHttpRequest(this HttpContext httpContext)
        {
            return httpContext?.Request;
        }

        /// <summary>
        /// Gets a value indicating whether the client is on loopback or on the server's own address (formerly <c>HttpRequest.IsLocal</c>).
        /// A request that came through a reverse proxy is never local, even one on the same machine: its peer address is the proxy's.
        /// </summary>
        public static bool IsLocal(this HttpRequest request)
        {
            var connection = request.HttpContext.Connection;
            var remote = connection.RemoteIpAddress;

            if (remote == null || IsProxied(request))
            {
                return false;
            }

            return IPAddress.IsLoopback(remote) || remote.Equals(connection.LocalIpAddress);
        }

        /// <summary>
        /// Whether a proxy forwarded the request: it still has forwarding headers, or UseForwardedHeaders applied them
        /// (it moves the X-Forwarded-For/Host/Proto it applies to X-Original-*). A proxy that adds none of them can't be detected.
        /// </summary>
        private static bool IsProxied(HttpRequest request)
        {
            var headers = request.Headers;

            return headers.ContainsKey("Forwarded")
                || headers.ContainsKey("Via")
                || headers.ContainsKey("X-Real-IP")
                || headers.ContainsKey("X-Original-For")
                || headers.ContainsKey("X-Original-Host")
                || headers.ContainsKey("X-Original-Proto")
                || headers.Keys.Any(x => x.StartsWith("X-Forwarded-", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Returns wether the specified url is local to the host or not
        /// </summary>
        /// <param name="request"></param>
        /// <param name="url"></param>
        /// <returns></returns>
        public static bool IsAppLocalUrl(this HttpRequest request, string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }

            url = url.Trim();

            if (url.StartsWith("~/"))
            {
                return true;
            }

            if (url.StartsWith("//") || url.StartsWith("/\\"))
            {
                return false;
            }

            // At this point when the url starts with "/" it is local
            if (url.StartsWith("/"))
            {
                return true;
            }

            // At this point, check for a fully qualified url
            try
            {
                var uri = new Uri(url);

                if (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) && !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (uri.Authority.Equals(request.Host.Value, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                // Finally, check the base url from the settings
                var storeContext = EngineContext.Current.Resolve<IStoreContext>();
                if (storeContext != null)
                {
                    var baseUrl = storeContext.CurrentStore.Url;
                    if (baseUrl.HasValue())
                    {
                        if (uri.Authority.Equals(new Uri(baseUrl).Authority, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }
            catch
            {
                // mall-formed url e.g, "abcdef"
                return false;
            }
        }

        /// <summary>
        /// Gets a value which indicates whether the HTTP connection uses secure sockets (HTTPS protocol). 
        /// Works with Cloud's load balancers.
        /// </summary>
        public static bool IsHttps(this HttpRequest request)
        {
            if (request.IsHttps)
            {
                return true;
            }

            foreach (var tuple in _sslHeaders)
            {
                if (request.Headers.TryGetValue(tuple.Item1, out var headerValue))
                {
                    return tuple.Item2 == null || tuple.Item2.Equals(headerValue.ToString(), StringComparison.OrdinalIgnoreCase);
                }
            }

            return false;
        }

        /// <summary>
        /// Gets a value which indicates whether the current request requests a static resource, like .txt, .pdf, .js, .css etc.
        /// </summary>
        public static bool IsStaticResourceRequested(this HttpContext context)
        {
            if (context?.Request == null)
                return false;

            return context.GetItem<bool>(
                "IsStaticResourceRequested",
                () => WebHelper.IsStaticResourceRequested(context.Request),
                true);
        }

        /// <summary>
        /// Copies the authentication cookie of the default authentication scheme (including its chunks) to the web request.
        /// </summary>
        [SuppressMessage("ReSharper", "PossibleNullReferenceException")]
        public static void SetFormsAuthenticationCookie(this HttpWebRequest webRequest, HttpRequest httpRequest)
        {
            Guard.NotNull(httpRequest, nameof(httpRequest));

            var cookieName = GetAuthenticationCookieName(httpRequest.HttpContext);
            if (cookieName.HasValue())
            {
                CopyCookie(webRequest, httpRequest, cookieName, includeChunks: true);
            }
        }

        [SuppressMessage("ReSharper", "PossibleNullReferenceException")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetAnonymousIdentCookie(this HttpWebRequest webRequest, HttpRequest httpRequest)
        {
            CopyCookie(webRequest, httpRequest, "SMARTSTORE.ANONYMOUS");
        }

        [SuppressMessage("ReSharper", "PossibleNullReferenceException")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetVisitorCookie(this HttpWebRequest webRequest, HttpRequest httpRequest)
        {
            CopyCookie(webRequest, httpRequest, "SMARTSTORE.VISITOR");
        }

        private static string GetAuthenticationCookieName(HttpContext httpContext)
        {
            var services = httpContext?.RequestServices;
            var schemeProvider = services?.GetService<IAuthenticationSchemeProvider>();
            var options = services?.GetService<IOptionsMonitor<CookieAuthenticationOptions>>();

            if (schemeProvider == null || options == null)
            {
                return null;
            }

            var scheme = schemeProvider.GetDefaultAuthenticateSchemeAsync().GetAwaiter().GetResult();
            if (scheme == null || !typeof(CookieAuthenticationHandler).IsAssignableFrom(scheme.HandlerType))
            {
                return null;
            }

            return options.Get(scheme.Name).Cookie.Name;
        }

        private static void CopyCookie(HttpWebRequest webRequest, HttpRequest sourceHttpRequest, string cookieName, bool includeChunks = false)
        {
            Guard.NotNull(webRequest, nameof(webRequest));
            Guard.NotNull(sourceHttpRequest, nameof(sourceHttpRequest));
            Guard.NotEmpty(cookieName, nameof(cookieName));

            // The cookie authentication handler splits large cookies into "{name}C1", "{name}C2"...
            var sourceCookies = sourceHttpRequest.Cookies
                .Where(x => x.Key == cookieName || (includeChunks && x.Key.StartsWith(cookieName + "C", StringComparison.Ordinal)))
                .ToList();

            if (sourceCookies.Count == 0)
                return;

            if (webRequest.CookieContainer == null)
            {
                webRequest.CookieContainer = new CookieContainer();
            }

            foreach (var sourceCookie in sourceCookies)
            {
                var sendCookie = new Cookie(sourceCookie.Key, sourceCookie.Value, "/", sourceHttpRequest.Host.Host);
                webRequest.CookieContainer.Add(sendCookie);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RememberAppRelativePath(this HttpContext httpContext)
        {
            httpContext.Items[RememberPathKey] = GetAppRelativePath(httpContext.Request);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string GetOriginalAppRelativePath(this HttpContext httpContext)
        {
            return GetItem<string>(httpContext, RememberPathKey, forceCreation: false) ?? GetAppRelativePath(httpContext.Request);
        }

        /// <summary>
        /// Gets the request path relative to the application root, e.g. "~/en/cart".
        /// </summary>
        private static string GetAppRelativePath(HttpRequest request)
        {
            return "~" + (request.Path.Value.NullEmpty() ?? "/");
        }

        public static T GetItem<T>(this HttpContext httpContext, string key, Func<T> factory = null, bool forceCreation = true)
        {
            Guard.NotEmpty(key, nameof(key));

            var items = httpContext?.Items;
            if (items == null)
            {
                return default(T);
            }

            if (items.TryGetValue(key, out var value))
            {
                return (T)value;
            }
            else
            {
                if (forceCreation)
                {
                    var item = items[key] = (factory ?? (() => Activator.CreateInstance<T>())).Invoke();
                    return (T)item;
                }
                else
                {
                    return default(T);
                }
            }
        }

        /// <summary>
        /// Gets a value indicating whether the view renders a page without layout chrome (popup or framed).
        /// </summary>
        public static bool IsBareBonePage(this ViewContext viewContext)
        {
            if (viewContext == null)
            {
                return false;
            }

            // IsPopUp or Framed
            return viewContext.ViewData["IsPopup"] is true || viewContext.ViewData["Framed"] is true;
        }
    }
}
