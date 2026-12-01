using System.Collections.Generic;
using System.Linq;
using SmartStore.Core;
using SmartStore.Core.Data;

namespace SmartStore.Data.Caching
{
    /// <summary>
    /// The query extensions of the former EF6 second-level cache. EF Core has no hook for it,
    /// so they run the query against the database without caching its result.
    /// </summary>
    public static class DbCacheExtensions
    {
        public static List<T> ToListCached<T>(this IQueryable<T> source)
        {
            return source.ToList();
        }

        public static List<T> ToListCached<T>(this IQueryable<T> source, string customKey)
        {
            return source.ToList();
        }

        public static T FirstOrDefaultCached<T>(this IQueryable<T> source)
        {
            return source.FirstOrDefault();
        }

        public static T FirstOrDefaultCached<T>(this IQueryable<T> source, string customKey)
        {
            return source.FirstOrDefault();
        }

        /// <summary>
        /// Gets an entity by id from the local change tracker or the database.
        /// </summary>
        public static T GetByIdCached<T>(this IRepository<T> rs, object id)
            where T : BaseEntity
        {
            return rs.GetById(id);
        }

        /// <summary>
        /// Gets an entity by id from the local change tracker or the database.
        /// </summary>
        public static T GetByIdCached<T>(this IRepository<T> rs, object id, string customKey)
            where T : BaseEntity
        {
            return rs.GetById(id);
        }

        public static IQueryable<T> Cached<T>(this IQueryable<T> source)
            where T : class
        {
            return source;
        }
    }
}
