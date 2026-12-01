using System;
using System.Runtime.Serialization;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core.Data.Hooks;

namespace SmartStore.Core.Domain.DataExchange
{
    /// <summary>
    /// Holds info about a synchronization operation with an external system
    /// </summary>
    [DataContract]
    [Hookable(false)]
    [Index(nameof(EntityId), nameof(EntityName), nameof(ContextName), Name = "IX_SyncMapping_ByEntity", IsUnique = true)]
    [Index(nameof(SourceKey), nameof(EntityName), nameof(ContextName), Name = "IX_SyncMapping_BySource", IsUnique = true)]
    public partial class SyncMapping : BaseEntity
    {
        public SyncMapping()
        {
            this.SyncedOnUtc = DateTime.UtcNow;
        }

        /// <summary>
        /// Gets or sets the entity identifier in SmartStore
        /// </summary>
        [DataMember]
        public int EntityId { get; set; }

        /// <summary>
        /// Gets or sets the entity's key in the external application
        /// </summary>
        [DataMember]
        public string SourceKey { get; set; }

        /// <summary>
        /// Gets or sets a name representing the entity type
        /// </summary>
        [DataMember]
        public string EntityName { get; set; }

        /// <summary>
        /// Gets or sets a name for the external application
        /// </summary>
        [DataMember]
        public string ContextName { get; set; }

        /// <summary>
        /// Gets or sets an optional content hash reflecting the source model at the time of last sync
        /// </summary>
        [DataMember]
        public string SourceHash { get; set; }

        /// <summary>
        /// Gets or sets a custom integer value
        /// </summary>
        [DataMember]
        public int? CustomInt { get; set; }

        /// <summary>
        /// Gets or sets a custom string value
        /// </summary>
        [DataMember]
        public string CustomString { get; set; }

        /// <summary>
        /// Gets or sets a custom bool value
        /// </summary>
        [DataMember]
        public bool? CustomBool { get; set; }

        /// <summary>
        /// Gets or sets the date of the last sync operation
        /// </summary>
        [DataMember]
        public DateTime SyncedOnUtc { get; set; }

    }
}
