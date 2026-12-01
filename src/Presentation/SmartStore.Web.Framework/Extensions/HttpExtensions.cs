using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Orders;
using SmartStore.Services.Payments;
using SmartStore.Utilities;
using SmartStore.Web.Framework.Session;

namespace SmartStore
{
    public static class HttpExtensions
    {
        private const string UserThemeChoiceCookieName = "sm.UserThemeChoice";
        private const string PreviewModeCookieName = "sm.PreviewModeOverrides";
        private const string PreviewModeValuesKey = "sm.PreviewModeOverrides.Values";

        private static readonly string[] _adminPaths = new[] { "/administration/", "/admin/" };

        public static bool IsAdminArea(this HttpRequest request)
        {
            if (request == null)
            {
                return false;
            }

            // TODO: not really reliable. Change this.
            var area = request.RouteValues["area"] as string;
            if (area != null)
            {
                return area.IsCaseInsensitiveEqual("admin");
            }

            // The old check compared AppRelativeCurrentExecutionFilePath ("~/admin/...") with a trailing slash.
            var path = request.Path.Value.EmptyNull() + "/";
            return _adminPaths.Any(x => path.StartsWith(x, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsPublicArea(this HttpRequest request)
        {
            if (request == null)
            {
                return false;
            }

            // TODO: not really reliable. Change this.
            return (request.RouteValues["area"] as string).IsEmpty();
        }

        /// <summary>
        /// Gets a value indicating whether the request was made by XMLHttpRequest (formerly MVC 5 <c>Request.IsAjaxRequest()</c>).
        /// </summary>
        public static bool IsAjaxRequest(this HttpRequest request)
        {
            Guard.NotNull(request, nameof(request));

            return request.Headers.XRequestedWith == "XMLHttpRequest";
        }

        /// <summary>
        /// Gets a value indicating whether the client is on loopback or on the server's own address (formerly <c>HttpRequest.IsLocal</c>).
        /// </summary>
        public static bool IsLocal(this HttpRequest request)
        {
            var connection = request.HttpContext.Connection;
            var remote = connection.RemoteIpAddress;

            return remote != null && (System.Net.IPAddress.IsLoopback(remote) || remote.Equals(connection.LocalIpAddress));
        }

        public static PostedFileResult ToPostedFileResult(this HttpRequest httpRequest)
        {
            if (httpRequest != null && httpRequest.HasFormContentType && httpRequest.Form.Files.Count > 0)
            {
                return httpRequest.Form.Files[0].ToPostedFileResult();
            }

            return null;
        }

        public static PostedFileResult ToPostedFileResult(this IFormFile httpFile)
        {
            if (httpFile != null && httpFile.Length > 0)
            {
                return new PostedFileResult(httpFile);
            }

            return null;
        }

        public static IEnumerable<PostedFileResult> ToPostedFileResults(this IFormFileCollection httpFileCollection)
        {
            if (httpFileCollection == null)
                yield break;

            var batchId = Guid.NewGuid();

            foreach (var httpFile in httpFileCollection)
            {
                var result = httpFile.ToPostedFileResult();
                if (result != null)
                {
                    result.BatchId = batchId;
                    yield return result;
                }
            }
        }

        internal static string GetUserThemeChoiceFromCookie(this HttpContext context)
        {
            if (context == null)
                return null;

            return context.Request.Cookies[UserThemeChoiceCookieName].NullEmpty();
        }

        internal static void SetUserThemeChoiceInCookie(this HttpContext context, string value)
        {
            if (context == null || context.Response.HasStarted)
            {
                return;
            }

            if (value.IsEmpty())
            {
                context.Response.Cookies.Delete(UserThemeChoiceCookieName);
                return;
            }

            var options = CreateCookieOptions(context.Request);
            options.Expires = DateTime.UtcNow.AddYears(1);

            context.Response.Cookies.Append(UserThemeChoiceCookieName, value, options);
        }

        /// <summary>
        /// Gets a value of the preview mode cookie (theme or store overrides), or <c>null</c>.
        /// </summary>
        internal static string GetPreviewModeValue(this HttpContext context, string key)
        {
            var values = GetPreviewModeValues(context);
            return values != null && values.TryGetValue(key, out var value) ? value : null;
        }

        /// <summary>
        /// Sets or removes (<paramref name="value"/> is empty) a value of the preview mode cookie and sends the cookie with the response.
        /// </summary>
        internal static void SetPreviewModeValue(this HttpContext context, string key, string value)
        {
            var values = GetPreviewModeValues(context);
            if (values == null)
                return;

            if (value.HasValue())
            {
                values[key] = value;
            }
            else
            {
                values.Remove(key);
            }

            WritePreviewModeCookie(context, values);
        }

        /// <summary>
        /// Gets the checkout state of the session, creating it when there is none.
        /// Changes made to it during the request are saved when the response starts.
        /// </summary>
        public static CheckoutState GetCheckoutState(this HttpContext httpContext)
        {
            Guard.NotNull(httpContext, nameof(httpContext));

            var accessor = SessionObjectAccessor.For(httpContext);
            var state = accessor.Get<CheckoutState>(CheckoutState.CheckoutStateSessionKey);

            if (state == null)
            {
                state = new CheckoutState();
                accessor.Set(CheckoutState.CheckoutStateSessionKey, state);
            }

            return state;
        }

        public static void RemoveCheckoutState(this HttpContext httpContext)
        {
            Guard.NotNull(httpContext, nameof(httpContext));

            SessionObjectAccessor.For(httpContext).Remove(CheckoutState.CheckoutStateSessionKey);
        }

        /// <summary>
        /// Gets the payment info of the session, or <c>null</c> when there is none.
        /// Changes made to it during the request are saved when the response starts.
        /// </summary>
        public static ProcessPaymentRequest GetOrderPaymentInfo(this HttpContext httpContext)
        {
            Guard.NotNull(httpContext, nameof(httpContext));

            return SessionObjectAccessor.For(httpContext).Get<ProcessPaymentRequest>(ProcessPaymentRequest.OrderPaymentInfoSessionKey);
        }

        public static void SetOrderPaymentInfo(this HttpContext httpContext, ProcessPaymentRequest paymentInfo)
        {
            Guard.NotNull(httpContext, nameof(httpContext));

            SessionObjectAccessor.For(httpContext).Set(ProcessPaymentRequest.OrderPaymentInfoSessionKey, paymentInfo);
        }

        public static void RemoveOrderPaymentInfo(this HttpContext httpContext)
        {
            Guard.NotNull(httpContext, nameof(httpContext));

            SessionObjectAccessor.For(httpContext).Remove(ProcessPaymentRequest.OrderPaymentInfoSessionKey);
        }

        /// <summary>
        /// Extends the lifetime of the preview mode cookie when the returned object is disposed,
        /// or deletes the cookie when it holds no values anymore.
        /// </summary>
        public static IDisposable PreviewModeCookie(this HttpContext context)
        {
            return new ActionDisposable(() =>
            {
                if (context?.Request.Cookies.ContainsKey(PreviewModeCookieName) == true || context?.Items.ContainsKey(PreviewModeValuesKey) == true)
                {
                    WritePreviewModeCookie(context, GetPreviewModeValues(context));
                }
            });
        }

        public static string GetContentUrl(this HttpContext context, string path)
        {
            if (path.HasValue())
            {
                if (path.StartsWith("~"))
                {
                    path = path.Substring(1);
                }

                if (!path.StartsWith("/"))
                {
                    path = "/" + path;
                }

                return context.Request.PathBase.Add(path).Value;
            }

            return path;
        }

        /// <summary>
        /// The preview mode values of the current request: parsed once from the request cookie
        /// (stored as "key=value&amp;key2=value2" like the former multi-value HttpCookie), then kept in HttpContext.Items.
        /// </summary>
        private static IDictionary<string, string> GetPreviewModeValues(HttpContext context)
        {
            if (context == null)
                return null;

            return context.GetItem<IDictionary<string, string>>(PreviewModeValuesKey, () =>
            {
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var cookie = context.Request.Cookies[PreviewModeCookieName];

                if (cookie.HasValue())
                {
                    foreach (var pair in QueryHelpers.ParseQuery(cookie))
                    {
                        values[pair.Key] = pair.Value.ToString();
                    }
                }

                return values;
            });
        }

        private static void WritePreviewModeCookie(HttpContext context, IDictionary<string, string> values)
        {
            if (context.Response.HasStarted)
                return;

            if (values == null || values.Count == 0)
            {
                context.Response.Cookies.Delete(PreviewModeCookieName);
                return;
            }

            var cookieValue = string.Join("&", values.Select(x => Uri.EscapeDataString(x.Key) + "=" + Uri.EscapeDataString(x.Value)));

            // When the cookie gets created or touched, extend its lifetime.
            var options = CreateCookieOptions(context.Request);
            options.Expires = DateTime.UtcNow.AddMinutes(20);

            context.Response.Cookies.Append(PreviewModeCookieName, cookieValue, options);
        }

        private static CookieOptions CreateCookieOptions(HttpRequest request)
        {
            var settings = request.HttpContext.RequestServices?.GetService<PrivacySettings>() ?? new PrivacySettings();
            var secure = request.IsHttps();

            return new CookieOptions
            {
                HttpOnly = true,
                Secure = secure,
                SameSite = secure ? (SameSiteMode)settings.SameSiteMode : SameSiteMode.Lax
            };
        }
    }
}
