using SmartStore.PayPal.Settings;

namespace SmartStore.PayPal
{
    internal static class MiscExtensions
    {
        public static string GetPayPalUrl(this PayPalSettingsBase settings)
        {
            return settings.UseSandbox ?
                "https://www.sandbox.paypal.com/cgi-bin/webscr" :
                "https://www.paypal.com/cgi-bin/webscr";
        }
    }
}
