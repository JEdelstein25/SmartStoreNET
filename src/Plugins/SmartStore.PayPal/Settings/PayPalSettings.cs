using SmartStore.Core.Configuration;

namespace SmartStore.PayPal.Settings
{
    public abstract class PayPalSettingsBase
    {
        public PayPalSettingsBase()
        {
            IpnChangesPaymentStatus = true;
            AddOrderNotes = true;
        }

        public bool UseSandbox { get; set; }

        public bool AddOrderNotes { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to "additional fee" is specified as percentage. true - percentage, false - fixed value.
        /// </summary>
        public bool AdditionalFeePercentage { get; set; }

        public decimal AdditionalFee { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether an IPN should change the payment status
        /// </summary>
        public bool IpnChangesPaymentStatus { get; set; }
    }

    public class PayPalApiSettingsBase : PayPalSettingsBase
    {
        public TransactMode TransactMode { get; set; }
        public string ApiAccountName { get; set; }
        public string ApiAccountPassword { get; set; }
        public string Signature { get; set; }
    }


    public class PayPalDirectPaymentSettings : PayPalApiSettingsBase, ISettings
    {
        public PayPalDirectPaymentSettings()
        {
            TransactMode = TransactMode.Authorize;
        }
    }

    public class PayPalStandardPaymentSettings : PayPalSettingsBase, ISettings
    {
        public PayPalStandardPaymentSettings()
        {
            EnableIpn = true;
            IsShippingAddressRequired = true;
        }

        public string BusinessEmail { get; set; }
        public string PdtToken { get; set; }
        public bool PassProductNamesAndTotals { get; set; }
        public bool PdtValidateOrderTotal { get; set; }
        public bool PdtValidateOnlyWarn { get; set; }
        public bool EnableIpn { get; set; }
        public string IpnUrl { get; set; }

        /// <summary>
        /// Specifies whether to use PayPal shipping address. <c>true</c> use PayPal address, <c>false</c> use checkout address.
        /// </summary>
        public bool UsePayPalAddress { get; set; }

        /// <summary>
        /// Specifies whether a shipping address is required.
        /// </summary>
        public bool IsShippingAddressRequired { get; set; }
    }


    /// <summary>
    /// Represents payment processor transaction mode
    /// </summary>
    public enum TransactMode
    {
        Authorize = 1,
        AuthorizeAndCapture = 2
    }
}
