using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace SmartStore.Web.Framework.Session
{
    /// <summary>
    /// Request-scoped access to objects kept in session. Each object is read once per request, and every object
    /// read or set is written back to <see cref="ISession"/> when the response starts. Code that changes a returned
    /// object in place therefore keeps its change, as it did with the in-process session state of ASP.NET.
    /// </summary>
    public sealed class SessionObjectAccessor
    {
        private static readonly object _itemsKey = typeof(SessionObjectAccessor);

        private readonly HttpContext _context;
        private readonly SessionObjectSerializer _serializer;
        private readonly Dictionary<string, (object Value, Type Type)> _entries = new Dictionary<string, (object, Type)>(StringComparer.Ordinal);
        private bool _saveScheduled;

        private SessionObjectAccessor(HttpContext context)
        {
            _context = context;
            _serializer = context.RequestServices?.GetService<SessionObjectSerializer>() ?? SessionObjectSerializer.Default;
        }

        /// <summary>
        /// Gets the accessor of the request.
        /// </summary>
        public static SessionObjectAccessor For(HttpContext context)
        {
            Guard.NotNull(context, nameof(context));

            if (context.Items.TryGetValue(_itemsKey, out var obj) && obj is SessionObjectAccessor accessor)
            {
                return accessor;
            }

            accessor = new SessionObjectAccessor(context);
            context.Items[_itemsKey] = accessor;
            return accessor;
        }

        // Null when the host has no session middleware, as with the old SafeGetValue.
        private ISession Session => _context.Features.Get<ISessionFeature>()?.Session;

        /// <summary>
        /// Gets the object stored under <paramref name="key"/>, or <c>null</c> when there is none or it cannot be read.
        /// </summary>
        public T Get<T>(string key) where T : class
        {
            Guard.NotEmpty(key, nameof(key));

            if (_entries.TryGetValue(key, out var entry))
            {
                return entry.Value as T;
            }

            var session = Session;
            if (session == null || !session.TryGetValue(key, out var data))
            {
                return null;
            }

            T value;
            try
            {
                value = (T)_serializer.Deserialize(data, typeof(T));
            }
            catch (Exception ex)
            {
                ex.Dump();
                return null;
            }

            if (value != null)
            {
                Track(key, value, typeof(T));
            }

            return value;
        }

        /// <summary>
        /// Stores <paramref name="value"/> under <paramref name="key"/>; <c>null</c> removes the key.
        /// </summary>
        public void Set<T>(string key, T value) where T : class
        {
            Guard.NotEmpty(key, nameof(key));

            if (value == null)
            {
                Remove(key);
                return;
            }

            Track(key, value, typeof(T));
        }

        public void Remove(string key)
        {
            Guard.NotEmpty(key, nameof(key));

            _entries.Remove(key);
            Session?.Remove(key);
        }

        private void Track(string key, object value, Type type)
        {
            _entries[key] = (value, type);

            if (_context.Response.HasStarted)
            {
                // Too late to wait for OnStarting; later in-place changes are lost.
                Write(key, value, type);
            }
            else if (!_saveScheduled)
            {
                _saveScheduled = true;
                _context.Response.OnStarting(SaveAsync);
            }
        }

        /// <summary>
        /// Writes the objects the request read or set to <see cref="ISession"/>. <c>UseSmartSession()</c> calls it before the
        /// session middleware commits: a response without a body, such as a redirect, starts only after that commit,
        /// so its OnStarting callback would write too late.
        /// </summary>
        public static void Save(HttpContext context)
        {
            if (context.Items.TryGetValue(_itemsKey, out var obj) && obj is SessionObjectAccessor accessor)
            {
                accessor.SaveAsync();
            }
        }

        private Task SaveAsync()
        {
            foreach (var entry in _entries)
            {
                Write(entry.Key, entry.Value.Value, entry.Value.Type);
            }

            return Task.CompletedTask;
        }

        private void Write(string key, object value, Type type)
        {
            Session?.Set(key, _serializer.Serialize(value, type));
        }
    }
}
