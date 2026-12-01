using Microsoft.AspNetCore.Http;
using SmartStore.Core.Localization;

namespace SmartStore.Services.Localization
{
    public class LocalizedUrlHelper
    {
        /// <param name="rawUrl">
        /// <c>true</c> to use the request path with its query string (formerly <c>HttpRequest.RawUrl</c>),
        /// <c>false</c> to use the request path only (formerly <c>AppRelativeCurrentExecutionFilePath</c>).
        /// </param>
        public LocalizedUrlHelper(HttpRequest httpRequest, bool rawUrl = false)
            : this(
                  GetApplicationPath(httpRequest),
                  rawUrl
                    ? GetApplicationPath(httpRequest).TrimEnd('/') + GetPath(httpRequest) + httpRequest.QueryString.Value
                    : "~" + GetPath(httpRequest),
                  rawUrl)
        {
        }

        public LocalizedUrlHelper(string applicationPath, string relativePath, bool rawUrl = false)
        {
            Guard.NotNull(applicationPath, nameof(applicationPath));
            Guard.NotNull(relativePath, nameof(relativePath));

            this.ApplicationPath = applicationPath;

            if (rawUrl)
            {
                this.RelativePath = RemoveApplicationPathFromRawUrl(relativePath).TrimStart('~', '/');
            }
            else
            {
                this.RelativePath = relativePath.TrimStart('~', '/');
            }
        }

        public string ApplicationPath { get; private set; }

        public string RelativePath { get; private set; }

        public bool IsLocalizedUrl()
        {
            return IsLocalizedUrl(out _);
        }

        public bool IsLocalizedUrl(out string seoCode)
        {
            seoCode = null;

            string firstPart = this.RelativePath;

            if (firstPart.IsEmpty())
            {
                return false;
            }

            int firstSlash = firstPart.IndexOf('/');

            if (firstSlash > 0)
            {
                firstPart = firstPart.Substring(0, firstSlash);
            }

            if (LocalizationHelper.IsValidCultureCode(firstPart))
            {
                seoCode = firstPart;
                return true;
            }

            return false;
        }

        public string StripSeoCode()
        {
            if (IsLocalizedUrl(out var seoCode))
            {
                this.RelativePath = this.RelativePath.Substring(seoCode.Length).TrimStart('/');
                //if (this.RelativePath.IsEmpty())
                //{
                //    this.RelativePath = "/";
                //}
            }

            return this.RelativePath;
        }

        public string PrependSeoCode(string seoCode, bool safe = false)
        {
            Guard.NotEmpty(seoCode, nameof(seoCode));

            if (safe)
            {
                string currentSeoCode;
                if (IsLocalizedUrl(out currentSeoCode))
                {
                    if (seoCode == currentSeoCode)
                    {
                        return this.RelativePath;
                    }
                    else
                    {
                        StripSeoCode();
                    }
                }
            }

            this.RelativePath = "{0}/{1}".FormatCurrent(seoCode, this.RelativePath).TrimEnd('/');
            return this.RelativePath;
        }

        public string GetAbsolutePath()
        {
            string path = this.ApplicationPath.EnsureEndsWith("/");
            path += this.RelativePath;

            if (path.Length > 1 && path[0] != '/')
            {
                path = "/" + path;
            }

            return path;
        }

        /// <summary>
        /// Gets the application path of a request like ASP.NET did: the path base, or "/" when the app runs at the root.
        /// </summary>
        public static string GetApplicationPath(HttpRequest httpRequest)
        {
            Guard.NotNull(httpRequest, nameof(httpRequest));

            return httpRequest.PathBase.Value.NullEmpty() ?? "/";
        }

        private static string GetPath(HttpRequest httpRequest)
        {
            return httpRequest.Path.Value.EmptyNull().EnsureStartsWith("/");
        }

        private string RemoveApplicationPathFromRawUrl(string rawUrl)
        {
            if (rawUrl.Length == ApplicationPath.Length)
            {
                return "/";
            }

            var result = rawUrl.Substring(ApplicationPath.Length);
            // raw url always starts with '/'
            if (!result.StartsWith("/"))
            {
                result = "/" + result;
            }

            return result;
        }
    }
}
