using System.Collections.Generic;
using System.Runtime.Serialization;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core.Domain.Security;
using SmartStore.Rules.Domain;

namespace SmartStore.Core.Domain.Customers
{
    /// <summary>
    /// Represents a customer role
    /// </summary>
    [DataContract]
    [Index(nameof(Active), Name = "IX_Active")]
    [Index(nameof(IsSystemRole), Name = "IX_IsSystemRole")]
    [Index(nameof(SystemName), nameof(IsSystemRole), Name = "IX_CustomerRole_SystemName_IsSystemRole")]
    [Index(nameof(SystemName), Name = "IX_SystemName")]
    public partial class CustomerRole : BaseEntity, IRulesContainer
    {
        private ICollection<PermissionRoleMapping> _permissionRoleMappings;
        private ICollection<RuleSetEntity> _ruleSets;

        /// <summary>
        /// Gets or sets the customer role name
        /// </summary>
        [DataMember]
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the customer role is marked as free shiping
        /// </summary>
        [DataMember]
        public bool FreeShipping { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the customer role is marked as tax exempt
        /// </summary>
        [DataMember]
        public bool TaxExempt { get; set; }

        /// <summary>
        /// Gets or sets the tax display type
        /// </summary>
        [DataMember]
        public int? TaxDisplayType { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the customer role is active
        /// </summary>
        [DataMember]
        public bool Active { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the customer role is system
        /// </summary>
        [DataMember]
        public bool IsSystemRole { get; set; }

        /// <summary>
        /// Gets or sets the customer role system name
        /// </summary>
        [DataMember]
        public string SystemName { get; set; }

        /// <summary>
        /// Gets or sets a minimum order amount
        /// </summary>
        [DataMember]
        public decimal? OrderTotalMinimum { get; set; }

        /// <summary>
        /// Gets or sets a maximum order amount
        /// </summary>
        [DataMember]
        public decimal? OrderTotalMaximum { get; set; }

        /// <summary>
        /// Gets or sets the permission role mappings.
        /// </summary>
        public virtual ICollection<PermissionRoleMapping> PermissionRoleMappings
        {
            get => _permissionRoleMappings ?? (_permissionRoleMappings = new HashSet<PermissionRoleMapping>());
            protected set => _permissionRoleMappings = value;
        }

        /// <summary>
        /// Gets or sets assigned rule sets.
        /// </summary>
        public virtual ICollection<RuleSetEntity> RuleSets
        {
            get => _ruleSets ?? (_ruleSets = new HashSet<RuleSetEntity>());
            protected set => _ruleSets = value;
        }
    }
}