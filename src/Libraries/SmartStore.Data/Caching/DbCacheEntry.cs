using System;

namespace SmartStore.Data.Caching
{
    [Serializable]
    public class DbCacheEntry
    {
        public string Key { get; set; }
        public DateTime CachedOnUtc { get; set; }
        public TimeSpan? Duration { get; set; }
        public string[] EntitySets { get; set; }
        public object Value { get; set; }

        public bool HasExpired(DateTime utcNow)
        {
            if (Duration.HasValue)
            {
                return utcNow > (CachedOnUtc + Duration.Value);
            }

            return false;
        }
    }
}
