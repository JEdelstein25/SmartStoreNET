using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartStore.Core;
using SmartStore.Services.Authentication;
using SmartStore.Utilities;
using WkHtmlToPdfDotNet;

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

        public void Apply(string flag, ObjectSettings settings)
        {
            var load = settings.LoadSettings;

            if (UserName.HasValue())
            {
                load.Username = UserName;
            }

            if (Password.HasValue())
            {
                load.Password = Password;
            }

            if (Post != null && Post.Count > 0)
            {
                load.Post ??= new Dictionary<string, string>();
                foreach (var kvp in Post)
                {
                    load.Post[kvp.Key] = kvp.Value.EmptyNull();
                }
            }

            if (Cookies != null && Cookies.Count > 0)
            {
                load.Cookies ??= new Dictionary<string, string>();
                foreach (var kvp in Cookies)
                {
                    load.Cookies[kvp.Key] = kvp.Value.EmptyNull();
                }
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
                        load.Cookies ??= new Dictionary<string, string>();
                        load.Cookies[authCookie.Key] = authCookie.Value;
                    }
                }
            }
        }

        public void Teardown()
        {
            // noop
        }
    }
}
