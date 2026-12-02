using SmartStore.Core.Caching;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Media;

namespace SmartStore.Services.Media
{
    /// <summary>
    /// Removes a saved or deleted file from the cache of <see cref="IMediaService.GetCachedFileById"/>,
    /// so that renamed, moved or replaced files show at once. Important: it also runs when imports turn hooks off.
    /// </summary>
    [Important]
    public class MediaFileCacheHook : DbSaveHook<MediaFile>
    {
        private readonly ICacheManager _cache;

        public MediaFileCacheHook(ICacheManager cache)
        {
            _cache = cache;
        }

        public override void OnAfterSave(IHookedEntity entry)
        {
            _cache.Remove(MediaService.FileCacheKey.FormatInvariant(entry.Entity.Id));
        }
    }
}
