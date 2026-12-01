using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;
using SmartStore.Collections;
using SmartStore.Utilities;

namespace SmartStore.Services.Search
{
    public abstract partial class SearchQueryFactoryBase
    {
        protected readonly IHttpContextAccessor _httpContextAccessor;

        private Multimap<string, string> _aliases;

        protected SearchQueryFactoryBase(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        /// <summary>
        /// The current request, or <c>null</c> outside of a request.
        /// </summary>
        protected HttpRequest Request => _httpContextAccessor.HttpContext?.Request;

        protected abstract string[] Tokens { get; }

        protected virtual Multimap<string, string> Aliases
        {
            get
            {
                if (_aliases == null)
                {
                    _aliases = new Multimap<string, string>();

                    var request = Request;
                    if (request != null)
                    {
                        var tokens = Tokens;

                        if (request.HasFormContentType)
                        {
                            foreach (var pair in request.Form)
                            {
                                if (pair.Key.HasValue() && !tokens.Contains(pair.Key))
                                {
                                    _aliases.AddRange(pair.Key, pair.Value.ToString().SplitSafe(","));
                                }
                            }
                        }

                        foreach (var pair in request.Query)
                        {
                            if (pair.Key.HasValue() && !tokens.Contains(pair.Key))
                            {
                                _aliases.AddRange(pair.Key, pair.Value.ToString().SplitSafe(","));
                            }
                        }
                    }
                }

                return _aliases;
            }
        }

        protected virtual T GetValueFor<T>(string key)
        {
            return TryGetValueFor(key, out T value) ? value : default;
        }

        protected virtual bool TryGetValueFor<T>(string key, out T value)
        {
            // Like NameValueCollection[key]: a form value wins when the key is posted, multiple values are joined by commas.
            string strValue = null;
            var request = Request;
            if (request != null)
            {
                if (request.HasFormContentType && request.Form.TryGetValue(key, out StringValues formValue))
                {
                    strValue = formValue.ToString();
                }
                else if (request.Query.TryGetValue(key, out StringValues queryValue))
                {
                    strValue = queryValue.ToString();
                }
            }

            if (strValue.HasValue())
            {
                return CommonHelper.TryConvert<T>(strValue, out value);
            }

            value = default;
            return false;
        }

        /// <summary>
        /// The session of the current request, or <c>null</c> when there is no request or no session.
        /// </summary>
        protected ISession Session => _httpContextAccessor.HttpContext?.Features.Get<ISessionFeature>()?.Session;

        protected virtual bool TryParseRange<T>(string query, out T? min, out T? max) where T : struct
        {
            min = max = null;

            if (query.IsEmpty())
            {
                return false;
            }

            // Format: from~to || from[~] || ~to
            var arr = query.Split('~').Select(x => x.Trim()).Take(2).ToArray();

            CommonHelper.TryConvert(arr[0], out min);
            if (arr.Length == 2)
            {
                CommonHelper.TryConvert(arr[1], out max);
            }

            return min != null || max != null;
        }
    }
}
