using System;
using Microsoft.AspNetCore.Http;
using SmartStore.Web.Framework.Session;

namespace SmartStore
{
    /// <summary>
    /// Reads and writes single session values through <see cref="SessionObjectSerializer.Default"/>.
    /// The values are copies: an object changed in place must be set again. For objects that change in place,
    /// such as the checkout state, use <see cref="SessionObjectAccessor"/> and its HttpContext extensions instead.
    /// </summary>
    public static class HttpSessionStateExtensions
    {
        public static void SafeRemove(this ISession session, string key)
        {
            try
            {
                session?.Remove(key);
            }
            catch (Exception exc)
            {
                exc.Dump();
            }
        }

        public static T SafeGetValue<T>(this ISession session, string key, T defaultValue = default(T))
        {
            try
            {
                if (session != null && session.TryGetValue(key, out var data))
                {
                    var value = SessionObjectSerializer.Default.Deserialize(data, typeof(T));
                    if (value != null)
                        return (T)value;
                }
            }
            catch (Exception exc)
            {
                exc.Dump();
            }

            return defaultValue;
        }

        public static void SafeSet(this ISession session, string key, object value)
        {
            try
            {
                if (session != null)
                {
                    if (value == null)
                        session.SafeRemove(key);
                    else
                        session.Set(key, SessionObjectSerializer.Default.Serialize(value, typeof(object)));
                }
            }
            catch (Exception exc)
            {
                exc.Dump();
            }
        }
    }
}
