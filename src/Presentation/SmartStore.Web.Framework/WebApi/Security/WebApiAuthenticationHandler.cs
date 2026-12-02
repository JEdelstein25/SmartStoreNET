using System;
using System.Linq;
using System.Net;
using System.Security;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartStore.Core;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Logging;
using SmartStore.Core.Security;
using SmartStore.Services.Customers;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.WebApi.Caching;
using SmartLoggerFactory = SmartStore.Core.Logging.ILoggerFactory;

namespace SmartStore.Web.Framework.WebApi.Security
{
    /// <summary>
    /// Authenticates Web API requests signed with HMAC-SHA256 (<see cref="HmacAuthentication"/>) and answers failed ones
    /// with 401 and the SmartStore-Net-Api-HmacResult* headers. Registered as <see cref="WebApiGlobal.AuthenticationScheme"/>
    /// by <see cref="WebApiAuthenticationExtensions.AddSmartStoreWebApiAuthentication"/> and applied by <see cref="WebApiAuthenticateAttribute"/>.
    /// </summary>
    /// <remarks>
    /// The signature covers the request URL as the client saw it. Behind a reverse proxy the host must run
    /// <c>app.UseForwardedHeaders()</c> (X-Forwarded-Proto, X-Forwarded-Host and X-Forwarded-Prefix) before the API endpoints.
    /// The URL the former server signed is accepted too (<see cref="GetLegacyUrl"/>).
    /// The request body is buffered and rewound after hashing, so actions still read it.
    /// </remarks>
    public class WebApiAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        internal const string ResultItemKey = "SmartStore.WebApi.HmacResult";
        internal const string PermissionPropertyKey = "SmartStore.WebApi.Permission";

        private readonly HmacAuthentication _hmac = new HmacAuthentication();
        private readonly WebApiCachingControllingData _controllingData;
        private readonly WebApiCachingUserData _userData;

        public WebApiAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            Microsoft.Extensions.Logging.ILoggerFactory logger,
            UrlEncoder encoder,
            WebApiCachingControllingData controllingData,
            WebApiCachingUserData userData)
            : base(options, logger, encoder)
        {
            _controllingData = controllingData;
            _userData = userData;
        }

        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var controllingData = _controllingData.Data();
            var utcNow = TimeProvider.GetUtcNow().UtcDateTime;
            var result = HmacResult.FailedForUnknownReason;
            Customer customer = null;

            try
            {
                (result, customer) = await AuthenticateAsync(controllingData, utcNow);
            }
            catch (Exception ex)
            {
                ex.Dump();
            }

            Context.Items[ResultItemKey] = result;

            if (result != HmacResult.Success)
            {
                return AuthenticateResult.Fail(result.ToString());
            }

            var headers = Response.Headers;
            headers[WebApiGlobal.Header.AppVersion] = SmartStoreVersion.CurrentFullVersion;
            headers[WebApiGlobal.Header.Version] = controllingData.Version;
            headers[WebApiGlobal.Header.MaxTop] = controllingData.MaxTop.ToString();
            headers[WebApiGlobal.Header.Date] = utcNow.ToString("o");
            headers[WebApiGlobal.Header.CustomerId] = customer.Id.ToString();
            headers.CacheControl = "no-cache";

            var principal = new SmartStorePrincipal(customer, HmacAuthentication.Scheme1);
            return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
        }

        protected virtual async Task<(HmacResult, Customer)> AuthenticateAsync(WebApiControllingCacheData controllingData, DateTime utcNow)
        {
            if (controllingData.ApiUnavailable)
                return (HmacResult.ApiUnavailable, null);

            var authorization = Request.Headers.Authorization.ToString().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (authorization.Length != 2)
                return (HmacResult.InvalidAuthorizationHeader, null);

            var headers = Request.Headers;
            string headContentMd5 = headers["Content-Md5"].FirstOrDefault();
            string headTimestamp = headers[WebApiGlobal.Header.Date].FirstOrDefault();
            string headPublicKey = headers[WebApiGlobal.Header.PublicKey].FirstOrDefault();
            string signatureConsumer = authorization[1];

            if (string.IsNullOrWhiteSpace(headPublicKey))
                return (HmacResult.UserInvalid, null);

            if (!_hmac.IsAuthorizationHeaderValid(authorization[0], signatureConsumer))
                return (HmacResult.InvalidAuthorizationHeader, null);

            if (!_hmac.ParseTimestamp(headTimestamp, out var headDateTime))
                return (HmacResult.InvalidTimestamp, null);

            int maxMinutes = (controllingData.ValidMinutePeriod <= 0 ? WebApiGlobal.DefaultTimePeriodMinutes : controllingData.ValidMinutePeriod);

            if (Math.Abs((headDateTime - utcNow).TotalMinutes) > maxMinutes)
                return (HmacResult.TimestampOutOfPeriod, null);

            var apiUser = _userData.Data().FirstOrDefault(x => x.PublicKey == headPublicKey);
            if (apiUser == null)
                return (HmacResult.UserUnknown, null);

            if (!apiUser.Enabled)
                return (HmacResult.UserDisabled, null);

            if (!controllingData.NoRequestTimestampValidation && apiUser.LastRequest.HasValue && headDateTime <= apiUser.LastRequest.Value)
                return (HmacResult.TimestampOlderThanLastRequest, null);

            var context = new WebApiRequestContext
            {
                HttpMethod = Request.Method,
                HttpAcceptType = headers.Accept.ToString(),
                PublicKey = headPublicKey,
                SecretKey = apiUser.SecretKey
            };

            var contentMd5 = await CreateContentMd5HashAsync();

            if (headContentMd5.HasValue() && headContentMd5 != contentMd5)
                return (HmacResult.ContentMd5NotMatching, null);

            // The URL as the client saw it (once UseForwardedHeaders has applied X-Forwarded-Proto/Host/Prefix), and the URL
            // the former server signed, which clients behind a proxy (such as the client's ProxyPort setting) may still sign.
            var urls = new[] { Request.GetEncodedUrl(), GetLegacyUrl() }.Distinct(StringComparer.OrdinalIgnoreCase);
            var md5Hashes = controllingData.AllowEmptyMd5Hash ? new[] { contentMd5, null } : new[] { contentMd5 };

            var messages = urls
                .SelectMany(url => md5Hashes, (url, md5Hash) =>
                {
                    context.Url = WebUtility.UrlDecode(url.ToLower());
                    return _hmac.CreateMessageRepresentation(context, md5Hash, headTimestamp);
                })
                .ToList();

            if (messages.Any(string.IsNullOrEmpty))
                return (HmacResult.MissingMessageRepresentationParameter, null);

            if (!messages.Any(x => _hmac.CreateSignature(apiUser.SecretKey, x) == signatureConsumer))
                return (HmacResult.InvalidSignature, null);

            var customer = Context.RequestServices.GetRequiredService<ICustomerService>().GetCustomerById(apiUser.CustomerId);
            if (customer == null)
                return (HmacResult.UserUnknown, null);

            if (!customer.Active || customer.Deleted)
                return (HmacResult.UserIsInactive, null);

            // The permission check is the attribute's, per action. A signed request by an active user moves the replay check forward.
            apiUser.LastRequest = headDateTime;

            return (HmacResult.Success, customer);
        }

        /// <summary>
        /// The URL as the former server built it (System.Web's Request.Url): the scheme, host name and path base the server
        /// itself received, before UseForwardedHeaders applied a proxy's headers, with the server's own port instead of the Host header's.
        /// </summary>
        protected virtual string GetLegacyUrl()
        {
            var headers = Request.Headers;
            var scheme = headers[ForwardedHeadersDefaults.XOriginalProtoHeaderName].FirstOrDefault() ?? Request.Scheme;
            var host = new HostString(headers[ForwardedHeadersDefaults.XOriginalHostHeaderName].FirstOrDefault() ?? Request.Host.Value).Host;
            var pathBase = headers[ForwardedHeadersDefaults.XOriginalPrefixHeaderName].FirstOrDefault() is string prefix ? new PathString(prefix) : Request.PathBase;
            var port = Context.Connection.LocalPort;
            var defaultPort = port == 0 || (port == 80 && scheme == "http") || (port == 443 && scheme == "https");

            return UriHelper.BuildAbsolute(scheme, defaultPort ? new HostString(host) : new HostString(host, port), pathBase, Request.Path, Request.QueryString);
        }

        /// <summary>
        /// Hashes the request body as it streams in and rewinds it, so model binding and the action read it from the start.
        /// Buffering keeps small bodies in memory and spills larger ones to a temporary file, so a large upload is never held in memory.
        /// </summary>
        protected virtual async Task<string> CreateContentMd5HashAsync()
        {
            Request.EnableBuffering();

            var hash = await _hmac.CreateContentMd5HashAsync(Request.Body, Context.RequestAborted);
            Request.Body.Position = 0;

            return hash;
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            var controllingData = _controllingData.Data();
            var result = Context.Items.TryGetValue(ResultItemKey, out var value) ? (HmacResult)value : HmacResult.FailedForUnknownReason;
            string permission = null;
            properties?.Items.TryGetValue(PermissionPropertyKey, out permission);

            Response.StatusCode = StatusCodes.Status401Unauthorized;

            var headers = Response.Headers;
            var consumerScheme = Request.Headers.Authorization.ToString().Split(' ', 2)[0];

            // See RFC-2616
            headers.WWWAuthenticate = _hmac.GetWwwAuthenticateScheme(consumerScheme);
            headers[WebApiGlobal.Header.AppVersion] = SmartStoreVersion.CurrentFullVersion;
            headers[WebApiGlobal.Header.Version] = controllingData.Version;
            headers[WebApiGlobal.Header.MaxTop] = controllingData.MaxTop.ToString();
            headers[WebApiGlobal.Header.Date] = TimeProvider.GetUtcNow().UtcDateTime.ToString("o");
            headers[WebApiGlobal.Header.HmacResultId] = ((int)result).ToString();
            headers[WebApiGlobal.Header.HmacResultDescription] = result.ToString();

            if (result == HmacResult.UserHasNoPermission && permission.HasValue())
            {
                headers[WebApiGlobal.Header.MissingPermission] = permission;
            }

            if (controllingData.LogUnauthorized)
            {
                LogUnauthorized(result);
            }

            return Task.CompletedTask;
        }

        protected virtual void LogUnauthorized(HmacResult result)
        {
            try
            {
                var localization = Context.RequestServices.GetRequiredService<ILocalizationService>();
                var logger = Context.RequestServices.GetRequiredService<SmartLoggerFactory>().GetLogger(GetType());

                var strResult = result.ToString();
                var description = localization.GetResource("Admin.WebApi.AuthResult." + strResult, 0, false, strResult);
                var requestHeaders = string.Join("\r\n", Request.Headers.Select(x => x.Key + ": " + x.Value));

                logger.Warn(
                    new SecurityException("{0}\r\n{1}".FormatInvariant(description, requestHeaders)),
                    localization.GetResource("Admin.WebApi.UnauthorizedRequest").FormatInvariant(strResult)
                );
            }
            catch (Exception ex)
            {
                ex.Dump();
            }
        }
    }
}
