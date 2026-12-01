using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Forums;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Core.Domain.Customers
{
    /// <summary>
    /// Represents a customer
    /// </summary>
    [DataContract]
    [Index(nameof(Deleted), Name = "IX_Deleted")]
    [Index(nameof(Deleted), nameof(IsSystemAccount), Name = "IX_Customer_Deleted_IsSystemAccount")]
    [Index(nameof(IsSystemAccount), Name = "IX_IsSystemAccount")]
    [Index(nameof(SystemName), Name = "IX_SystemName")]
    [Index(nameof(LastIpAddress), Name = "IX_Customer_LastIpAddress")]
    [Index(nameof(CreatedOnUtc), Name = "IX_Customer_CreatedOn")]
    [Index(nameof(LastActivityDateUtc), Name = "IX_Customer_LastActivity")]
    [Index(nameof(FullName), Name = "IX_Customer_FullName")]
    [Index(nameof(Company), Name = "IX_Customer_Company")]
    [Index(nameof(CustomerNumber), Name = "IX_Customer_CustomerNumber")]
    [Index(nameof(BirthDate), Name = "IX_Customer_BirthDate")]
    public partial class Customer : BaseEntity, ISoftDeletable
    {
        private ICollection<ExternalAuthenticationRecord> _externalAuthenticationRecords;
        private ICollection<CustomerContent> _customerContent;
        private ICollection<CustomerRoleMapping> _customerRoleMappings;
        private ICollection<ShoppingCartItem> _shoppingCartItems;
        private ICollection<Order> _orders;
        private ICollection<RewardPointsHistory> _rewardPointsHistory;
        private ICollection<WalletHistory> _walletHistory;
        private ICollection<ReturnRequest> _returnRequests;
        private ICollection<Address> _addresses;
        private ICollection<ForumTopic> _forumTopics;
        private ICollection<ForumPost> _forumPosts;

        /// <summary>
        /// Ctor
        /// </summary>
        public Customer()
        {
            this.CustomerGuid = Guid.NewGuid();
            this.PasswordFormat = PasswordFormat.Clear;
        }

        /// <summary>
        /// Gets or sets the customer Guid
        /// </summary>
        [DataMember]
        public Guid CustomerGuid { get; set; }

        /// <summary>
        /// Gets or sets the username
        /// </summary>
        [DataMember]
        public string Username { get; set; }

        /// <summary>
        /// Gets or sets the email
        /// </summary>
        [DataMember]
        public string Email { get; set; }

        /// <summary>
        /// Gets or sets the password
        /// </summary>
        public string Password { get; set; }

        /// <summary>
        /// Gets or sets the password format
        /// </summary>
        public int PasswordFormatId { get; set; }

        /// <summary>
        /// Gets or sets the password format
        /// </summary>
        public PasswordFormat PasswordFormat
        {
            get => (PasswordFormat)PasswordFormatId;
            set => this.PasswordFormatId = (int)value;
        }

        /// <summary>
        /// Gets or sets the password salt
        /// </summary>
        public string PasswordSalt { get; set; }

        /// <summary>
        /// Gets or sets the admin comment
        /// </summary>
        [DataMember]
        public string AdminComment { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the customer is tax exempt
        /// </summary>
        [DataMember]
        public bool IsTaxExempt { get; set; }

        /// <summary>
        /// Gets or sets the affiliate identifier
        /// </summary>
		[DataMember]
        public int AffiliateId { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the customer is active
        /// </summary>
        [DataMember]
        public bool Active { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the customer has been deleted
        /// </summary>
        public bool Deleted { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the customer account is system
        /// </summary>
		[DataMember]
        public bool IsSystemAccount { get; set; }

        /// <summary>
        /// Gets or sets the customer system name
        /// </summary>
		[DataMember]
        public string SystemName { get; set; }

        /// <summary>
        /// Gets or sets the last IP address
        /// </summary>
		[DataMember]
        public string LastIpAddress { get; set; }

        /// <summary>
        /// Gets or sets the date and time of entity creation
        /// </summary>
		[DataMember]
        public DateTime CreatedOnUtc { get; set; }

        /// <summary>
        /// Gets or sets the date and time of last login
        /// </summary>
		[DataMember]
        public DateTime? LastLoginDateUtc { get; set; }

        /// <summary>
        /// Gets or sets the date and time of last activity
        /// </summary>
		[DataMember]
        public DateTime LastActivityDateUtc { get; set; }

        /// <summary>
        /// For future use
        /// </summary>
        public string Salutation { get; set; }

        [DataMember]
        public string Title { get; set; }

        [DataMember]
        public string FirstName { get; set; }

        [DataMember]
        public string LastName { get; set; }

        [DataMember]
        public string FullName { get; set; }

        [DataMember]
        public string Company { get; set; }

        [DataMember]
        public string CustomerNumber { get; set; }

        [DataMember]
        public DateTime? BirthDate { get; set; }

        [DataMember]
        public string Gender { get; set; }

        [DataMember]
        public int VatNumberStatusId { get; set; }

        [DataMember]
        public string TimeZoneId { get; set; }

        [DataMember]
        public int TaxDisplayTypeId { get; set; }

        [DataMember]
        public DateTime? LastForumVisit { get; set; }

        [DataMember]
        public string LastUserAgent { get; set; }

        [DataMember]
        public string LastUserDeviceType { get; set; }

        #region Navigation properties

        /// <summary>
        /// Gets or sets customer generated content
        /// </summary>
        public virtual ICollection<ExternalAuthenticationRecord> ExternalAuthenticationRecords
        {
            get => _externalAuthenticationRecords ?? (_externalAuthenticationRecords = new HashSet<ExternalAuthenticationRecord>());
            protected set => _externalAuthenticationRecords = value;
        }

        /// <summary>
        /// Gets or sets customer generated content
        /// </summary>
        public virtual ICollection<CustomerContent> CustomerContent
        {
            get => _customerContent ?? (_customerContent = new HashSet<CustomerContent>());
            protected set => _customerContent = value;
        }

        /// <summary>
        /// Gets or sets the customer role mappings.
        /// </summary>
        [DataMember]
        public virtual ICollection<CustomerRoleMapping> CustomerRoleMappings
        {
            get => _customerRoleMappings ?? (_customerRoleMappings = new HashSet<CustomerRoleMapping>());
            protected set => _customerRoleMappings = value;
        }

        /// <summary>
        /// Gets or sets shopping cart items
        /// </summary>
        public virtual ICollection<ShoppingCartItem> ShoppingCartItems
        {
            get => _shoppingCartItems ?? (_shoppingCartItems = new HashSet<ShoppingCartItem>());
            protected set => _shoppingCartItems = value;
        }

        /// <summary>
        /// Gets or sets orders
        /// </summary>
		[DataMember]
        public virtual ICollection<Order> Orders
        {
            get => _orders ?? (_orders = new HashSet<Order>());
            protected internal set => _orders = value;
        }

        /// <summary>
        /// Gets or sets reward points history
        /// </summary>
        [DataMember]
        public virtual ICollection<RewardPointsHistory> RewardPointsHistory
        {
            get => _rewardPointsHistory ?? (_rewardPointsHistory = new HashSet<RewardPointsHistory>());
            protected set => _rewardPointsHistory = value;
        }

        /// <summary>
        /// Gets or sets the wallet history.
        /// </summary>
        public virtual ICollection<WalletHistory> WalletHistory
        {
            get => _walletHistory ?? (_walletHistory = new HashSet<WalletHistory>());
            protected set => _walletHistory = value;
        }

        /// <summary>
        /// Gets or sets return request of this customer
        /// </summary>
		[DataMember]
        public virtual ICollection<ReturnRequest> ReturnRequests
        {
            get => _returnRequests ?? (_returnRequests = new HashSet<ReturnRequest>());
            protected set => _returnRequests = value;
        }

        /// <summary>
        /// Default billing address
        /// </summary>
        [DataMember]
        public virtual Address BillingAddress { get; set; }

        /// <summary>
        /// Default shipping address
        /// </summary>
		[DataMember]
        public virtual Address ShippingAddress { get; set; }

        /// <summary>
        /// Gets or sets customer addresses
        /// </summary>
		[DataMember]
        public virtual ICollection<Address> Addresses
        {
            get => _addresses ?? (_addresses = new HashSet<Address>());
            protected set => _addresses = value;
        }

        /// <summary>
        /// Gets or sets the created forum topics
        /// </summary>
        public virtual ICollection<ForumTopic> ForumTopics
        {
            get => _forumTopics ?? (_forumTopics = new HashSet<ForumTopic>());
            protected set => _forumTopics = value;
        }

        /// <summary>
        /// Gets or sets the created forum posts
        /// </summary>
        public virtual ICollection<ForumPost> ForumPosts
        {
            get => _forumPosts ?? (_forumPosts = new HashSet<ForumPost>());
            protected set => _forumPosts = value;
        }

        #endregion

        #region Utils


        /// <summary>
        /// Gets a string identifier for the customer's roles by joining all role ids
        /// </summary>
        /// <param name="onlyActiveCustomerRoles"><c>true</c> ignores all inactive roles</param>
        /// <returns>The identifier</returns>
        public string GetRolesIdent(bool onlyActiveCustomerRoles = true)
        {
            return string.Join(",", GetRoleIds(onlyActiveCustomerRoles));
        }

        /// <summary>
        /// Get identifiers of assigned customer roles.
        /// </summary>
        /// <param name="onlyActiveCustomerRoles"><c>true</c> ignores all inactive roles</param>
        /// <returns>Customer role identifiers.</returns>
        public int[] GetRoleIds(bool onlyActiveCustomerRoles = true)
        {
            return CustomerRoleMappings
                .Select(x => x.CustomerRole)
                .Where(x => !onlyActiveCustomerRoles || x.Active)
                .Select(x => x.Id)
                .ToArray();
        }

        public virtual void RemoveAddress(Address address)
        {
            // EF Core fills loaded collections with a HashSet that compares references, so look up the collection's own
            // instance with BaseEntity equality: the same reference, or the same non-zero Id.
            var loaded = this.Addresses.FirstOrDefault(x => x == address);
            if (loaded != null)
            {
                if (this.BillingAddress == loaded) this.BillingAddress = null;
                if (this.ShippingAddress == loaded) this.ShippingAddress = null;

                this.Addresses.Remove(loaded);
            }
        }

        public void AddRewardPointsHistoryEntry(
            int points,
            string message = "",
            Order usedWithOrder = null,
            decimal usedAmount = 0M)
        {
            int newPointsBalance = this.GetRewardPointsBalance() + points;

            var rewardPointsHistory = new RewardPointsHistory()
            {
                Customer = this,
                UsedWithOrder = usedWithOrder,
                Points = points,
                PointsBalance = newPointsBalance,
                UsedAmount = usedAmount,
                Message = message,
                CreatedOnUtc = DateTime.UtcNow
            };

            this.RewardPointsHistory.Add(rewardPointsHistory);
        }

        /// <summary>
        /// Gets reward points balance
        /// </summary>
        public int GetRewardPointsBalance()
        {
            int result = 0;
            if (this.RewardPointsHistory.Count > 0)
                result = this.RewardPointsHistory.OrderByDescending(rph => rph.CreatedOnUtc).ThenByDescending(rph => rph.Id).FirstOrDefault().PointsBalance;
            return result;
        }

        #endregion
    }
}