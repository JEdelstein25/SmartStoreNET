using SmartStore.Core.Caching;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Security;
using SmartStore.Data;

namespace SmartStore.Services.Security
{
    /// <summary>
    /// Clears the cached <see cref="AclService.HasActiveAcl"/> flag whenever an AclRecord is saved,
    /// including records written through the repository rather than <see cref="AclService"/>.
    /// </summary>
    public class AclRecordHook : DbSaveHook<AclRecord>
    {
        private readonly ICacheManager _cacheManager;

        public AclRecordHook(ICacheManager cacheManager)
        {
            _cacheManager = cacheManager;
        }

        protected override void OnInserted(AclRecord entity, IHookedEntity entry) => Clear();
        protected override void OnUpdated(AclRecord entity, IHookedEntity entry) => Clear();
        protected override void OnDeleted(AclRecord entity, IHookedEntity entry) => Clear();

        private void Clear()
        {
            _cacheManager.Remove(AclService.HAS_ACTIVE_ACL_KEY);
        }
    }
}
