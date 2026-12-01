using System.ComponentModel.DataAnnotations;
using SmartStore.ComponentModel;
using SmartStore.PayPal.Settings;
using SmartStore.Web.Framework;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.PayPal.Models
{
    public abstract class ApiConfigurationModel : ModelBase
    {
        public string PrimaryStoreCurrencyCode { get; set; }

        [SmartResourceDisplayName("Plugins.Payments.PayPal.UseSandbox")]
        public bool UseSandbox { get; set; }

        [SmartResourceDisplayName("Plugins.Payments.PayPal.IpnChangesPaymentStatus")]
        public bool IpnChangesPaymentStatus { get; set; }

        [SmartResourceDisplayName("Plugins.Payments.PayPal.TransactMode")]
        public TransactMode TransactMode { get; set; }

        [SmartResourceDisplayName("Plugins.Payments.PayPal.ApiAccountName")]
        public string ApiAccountName { get; set; }

        [SmartResourceDisplayName("Plugins.Payments.PayPal.ApiAccountPassword")]
        [DataType(DataType.Password)]
        public string ApiAccountPassword { get; set; }

        [SmartResourceDisplayName("Plugins.Payments.PayPal.Signature")]
        public string Signature { get; set; }

        [SmartResourceDisplayName("Admin.Configuration.Payment.Methods.AdditionalFee")]
        public decimal AdditionalFee { get; set; }

        [SmartResourceDisplayName("Admin.Configuration.Payment.Methods.AdditionalFeePercentage")]
        public bool AdditionalFeePercentage { get; set; }
    }

    public class PayPalDirectConfigurationModel : ApiConfigurationModel
    {
        public void Copy(PayPalDirectPaymentSettings settings, bool fromSettings)
        {
            if (fromSettings)
            {
                MiniMapper.Map(settings, this);
            }
            else
            {
                MiniMapper.Map(this, settings);
                settings.ApiAccountName = ApiAccountName.TrimSafe();
                settings.ApiAccountPassword = ApiAccountPassword.TrimSafe();
                settings.Signature = Signature.TrimSafe();
            }
        }
    }
}
