using System;
using System.Collections.Concurrent;
using System.Threading;
using Microsoft.AspNetCore.Http;

namespace SmartStore.Core.Infrastructure
{
    /// <summary>
    /// Holds some state for the current HttpContext or, outside of a request, for the current async flow.
    /// </summary>
    /// <typeparam name="T">The type of data to store</typeparam>
    public class ContextState<T> where T : class
    {
        // HttpContextAccessor keeps the current context in a static AsyncLocal,
        // so every instance sees the context the host set for the current request.
        private static readonly IHttpContextAccessor _httpContextAccessor = new HttpContextAccessor();

        // One async-flowing slot per key for code that runs outside of a request.
        private static readonly ConcurrentDictionary<string, AsyncLocal<object>> _asyncSlots = new ConcurrentDictionary<string, AsyncLocal<object>>();

        private readonly string _name;
        private readonly Func<T> _defaultValue;

        public ContextState(string name)
        {
            _name = name;
        }

        public ContextState(string name, Func<T> defaultValue)
        {
            _name = name;
            _defaultValue = defaultValue;
        }

        public T GetState()
        {
            var key = BuildKey();
            var httpContext = _httpContextAccessor.HttpContext;

            if (httpContext == null)
            {
                var slot = GetSlot(key);
                var data = slot.Value;

                if (data == null && _defaultValue != null)
                {
                    slot.Value = data = _defaultValue();
                }

                return data as T;
            }

            if (!httpContext.Items.TryGetValue(key, out var value) || value == null)
            {
                httpContext.Items[key] = value = _defaultValue?.Invoke();
            }

            return value as T;
        }

        public void SetState(T state)
        {
            var key = BuildKey();
            var httpContext = _httpContextAccessor.HttpContext;

            if (httpContext == null)
            {
                GetSlot(key).Value = state;
            }
            else
            {
                httpContext.Items[key] = state;
            }
        }

        public void RemoveState()
        {
            var key = BuildKey();
            var httpContext = _httpContextAccessor.HttpContext;

            if (httpContext == null)
            {
                if (_asyncSlots.TryGetValue(key, out var slot))
                {
                    slot.Value = null;
                }
            }
            else
            {
                httpContext.Items.Remove(key);
            }
        }

        private static AsyncLocal<object> GetSlot(string key)
        {
            return _asyncSlots.GetOrAdd(key, _ => new AsyncLocal<object>());
        }

        private string BuildKey()
        {
            return "__ContextState." + _name;
        }
    }
}
