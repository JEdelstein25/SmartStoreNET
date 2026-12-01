using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartStore.Core;
using SmartStore.Services.Authentication;
using SmartStore.Utilities;

namespace SmartStore.Services.Pdf
{
    public class PdfUrlContent : IPdfContent
    {
        private static readonly Uri _engineBaseUri;
        private readonly string _url;

        static PdfUrlContent()
        {
            var baseUrl = CommonHelper.GetAppSetting<string>("sm:PdfEngineBaseUrl").TrimSafe().NullEmpty();
            if (baseUrl != null)
            {
                Uri uri;
                if (Uri.TryCreate(baseUrl, UriKind.Absolute, out uri))
                {
                    _engineBaseUri = uri;
                }
            }
        }

        public PdfUrlContent(string url)
        {
            Guard.NotEmpty(url, nameof(url));
            _url = url;

            this.SendAuthCookie = false;
            this.Post = new Dictionary<string, string>();
            this.Cookies = new Dictionary<string, string>();
        }

        #region Options

        /// <summary>
        /// Send the authentication cookie of the current request to authorize
        /// </summary>
        public bool SendAuthCookie { get; set; }

        /// <summary>
        /// HTTP Authentication username.
        /// </summary>
        public string UserName { get; set; }

        /// <summary>
        /// HTTP Authentication password.
        /// </summary>
        public string Password { get; set; }

        /// <summary>
        /// Sets cookies.
        /// </summary>
        public IDictionary<string, string> Post { get; set; }

        /// <summary>
        /// Sets post values.
        /// </summary>
        public IDictionary<string, string> Cookies { get; set; }

        #endregion

        public PdfContentKind Kind => PdfContentKind.Url;

        protected virtual string GetAbsoluteUrl()
        {
            var request = new HttpContextAccessor().HttpContext?.Request;

            if (_engineBaseUri != null)
            {
                var url = _url;
                if (url.StartsWith("~"))
                {
                    // "~/x" > "{PathBase}/x"
                    url = (request?.PathBase ?? PathString.Empty).Add(url.TrimStart('~').EnsureStartsWith("/")).Value;
                }

                return _engineBaseUri.ToString() + url.TrimStart('/');
            }
            else if (request != null)
            {
                return WebHelper.GetAbsoluteUrl(_url, request);
            }

            return _url;
        }

        public string Process(string flag)
        {
            return GetAbsoluteUrl();
        }

        public void WriteArguments(string flag, StringBuilder builder)
        {
            if (UserName.HasValue())
            {
                builder.AppendFormat(CultureInfo.InvariantCulture, " --username {0}", UserName);
            }

            if (Password.HasValue())
            {
                builder.AppendFormat(CultureInfo.InvariantCulture, " --password {0}", Password);
            }

            if (Post != null && Post.Count > 0)
            {
                CreateRepeatableFlags("--post", Post, builder);
            }

            if (Cookies != null && Cookies.Count > 0)
            {
                CreateRepeatableFlags("--cookie", Cookies, builder);
            }

            // Send the authentication cookie, including the chunks the cookie handler splits large cookies into ("{name}C1", "{name}C2"...).
            var request = new HttpContextAccessor().HttpContext?.Request;
            if (SendAuthCookie && request != null)
            {
                var authCookieName = request.HttpContext.RequestServices?
                    .GetService<IOptionsMonitor<CookieAuthenticationOptions>>()?
                    .Get(CookieAuthenticationService.AuthenticationScheme)
                    .Cookie.Name;

                if (authCookieName.HasValue() && (Cookies == null || !Cookies.ContainsKey(authCookieName)))
                {
                    var authCookies = request.Cookies.Where(x => x.Key == authCookieName || x.Key.StartsWith(authCookieName + "C", StringComparison.Ordinal));
                    foreach (var authCookie in authCookies)
                    {
                        builder.AppendFormat(CultureInfo.InvariantCulture, " {0} {1} {2}", "--cookie", authCookie.Key, authCookie.Value);
                    }
                }
            }
        }

        private void CreateRepeatableFlags(string flagName, IDictionary<string, string> dict, StringBuilder sb)
        {
            foreach (var kvp in dict)
            {
                sb.AppendFormat(CultureInfo.InvariantCulture, " {0} {1} {2}", flagName, kvp.Key, kvp.Value.EmptyNull());
            }
        }

        public void Teardown()
        {
            // noop
        }
    }
}
