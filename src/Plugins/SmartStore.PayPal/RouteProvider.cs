using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using SmartStore.Web.Framework.Routing;

namespace SmartStore.PayPal
{
    public partial class RouteProvider : IRouteProvider
    {
        public void RegisterRoutes(IEndpointRouteBuilder routes)
        {
            // Legacy URLs that shops registered at PayPal (risk #110). Keep them unchanged.
            routes.MapAreaControllerRoute("SmartStore.PayPalDirect.IPN",
                Plugin.SystemName,
                "Plugins/PaymentPayPalDirect/IPNHandler",
                new { controller = "PayPalDirect", action = "IPNHandler" });

            routes.MapAreaControllerRoute("SmartStore.PayPalStandard.IPN",
                Plugin.SystemName,
                "Plugins/PaymentPayPalStandard/IPNHandler",
                new { controller = "PayPalStandard", action = "IPNHandler" });

            routes.MapAreaControllerRoute("SmartStore.PayPalStandard.PDT",
                Plugin.SystemName,
                "Plugins/PaymentPayPalStandard/PDTHandler",
                new { controller = "PayPalStandard", action = "PDTHandler" });

            routes.MapAreaControllerRoute("SmartStore.PayPalStandard.CancelOrder",
                Plugin.SystemName,
                "Plugins/PaymentPayPalStandard/CancelOrder",
                new { controller = "PayPalStandard", action = "CancelOrder" });

            routes.MapAreaControllerRoute("SmartStore.PayPal",
                Plugin.SystemName,
                "Plugins/SmartStore.PayPal/{controller}/{action=Index}");
        }

        public int Priority => 0;
    }
}
