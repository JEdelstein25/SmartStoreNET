using SmartStore.Core.Plugins;
using SmartStore.PayPal.Settings;
using SmartStore.Services;

namespace SmartStore.PayPal
{
    [SystemName("Widgets.PayPal")]
    [FriendlyName("PayPal")]
    public class Plugin : BasePlugin
    {
        // Every settings class the plugin ever stored, including those of PayPal Express, PayPal PLUS and
        // PayPal Instalments, which were dropped (decision #106), so shops that used them can still clean up.
        // Deleting by key prefix also removes properties the kept classes no longer have, such as ClientId.
        private static readonly string[] _settingClasses = new[]
        {
            nameof(PayPalDirectPaymentSettings),
            nameof(PayPalStandardPaymentSettings),
            "PayPalExpressPaymentSettings",
            "PayPalPlusPaymentSettings",
            "PayPalInstalmentsSettings"
        };

        private readonly ICommonServices _services;

        public Plugin(ICommonServices services)
        {
            _services = services;
        }

        public static string SystemName => "SmartStore.PayPal";

        public override void Install()
        {
            _services.Settings.SaveSetting(new PayPalDirectPaymentSettings());
            _services.Settings.SaveSetting(new PayPalStandardPaymentSettings());

            _services.Localization.ImportPluginResourcesFromXml(this.PluginDescriptor);

            base.Install();
        }

        public override void Uninstall()
        {
            foreach (var name in _settingClasses)
            {
                // Setting keys are stored in lower case.
                _services.Settings.DeleteSettings(name.ToLowerInvariant());
            }

            _services.Localization.DeleteLocaleStringResources(PluginDescriptor.ResourceRootKey);

            base.Uninstall();
        }
    }
}
