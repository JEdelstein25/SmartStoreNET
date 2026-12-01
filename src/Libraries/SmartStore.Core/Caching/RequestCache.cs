using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using SmartStore.Utilities;

namespace SmartStore.Core.Caching
{
    public class RequestCache : DisposableObject, IRequestCache
    {
        const string RegionName = "SmartStoreNET:";

        private readonly IDictionary<object, object> _emptyDictionary = new Dictionary<object, object>();

        private readonly IHttpContextAccessor _httpContextAccessor;

        public RequestCache(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public T Get<T>(string key)
        {
            return Get<T>(key, null);
        }

        public T Get<T>(string key, Func<T> acquirer)
        {
            var items = GetItems();

            key = BuildKey(key);

            if (items.TryGetValue(key, out var existing))
            {
                return (T)existing;
            }

            if (acquirer != null)
            {
                var value = acquirer();
                items.Add(key, value);
                return value;
            }

            return default(T);
        }

        public void Put(string key, object value)
        {
            var items = GetItems();

            key = BuildKey(key);

            items[key] = value;
        }

        public void Clear()
        {
            RemoveByPattern("*");
        }

        public bool Contains(string key)
        {
            return GetItems().ContainsKey(BuildKey(key));
        }

        public void Remove(string key)
        {
            GetItems().Remove(BuildKey(key));
        }

        public void RemoveByPattern(string pattern)
        {
            var items = GetItems();

            var keysToRemove = Keys(pattern).ToArray();

            foreach (string key in keysToRemove)
            {
                items.Remove(BuildKey(key));
            }
        }

        protected IDictionary<object, object> GetItems()
        {
            return _httpContextAccessor?.HttpContext?.Items ?? _emptyDictionary;
        }

        public IEnumerable<string> Keys(string pattern)
        {
            var items = GetItems();

            if (items.Count == 0)
                yield break;

            var prefixLen = RegionName.Length;

            pattern = pattern.NullEmpty() ?? "*";
            var wildcard = new Wildcard(pattern, RegexOptions.IgnoreCase);

            foreach (var item in items.ToArray())
            {
                if (item.Key is string key)
                {
                    if (key.StartsWith(RegionName))
                    {
                        key = key.Substring(prefixLen);
                        if (pattern == "*" || wildcard.IsMatch(key))
                        {
                            yield return key;
                        }
                    }
                }
            }
        }

        private string BuildKey(string key)
        {
            return RegionName + key.EmptyNull();
        }

        protected override void OnDispose(bool disposing)
        {
            if (disposing)
                Clear();
        }
    }
}
