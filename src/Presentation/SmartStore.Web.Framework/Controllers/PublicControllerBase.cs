using SmartStore.Web.Framework.Filters;

namespace SmartStore.Web.Framework.Controllers
{
    // CookieConsentFilter is added to every PublicControllerBase by SmartMvcOptionsSetup.
    [StoreClosed]
    [PublicStoreAllowNavigation]
    // #151: [RewriteUrl(SslRequirement.Retain, Order = 0)] (Seo/).
    // #152: [LanguageSeoCode(Order = 1)] (Localization/).
    [CustomerLastActivity]
    [StoreIpAddress]
    [StoreLastVisitedPage]
    [CheckAffiliate]
    public abstract partial class PublicControllerBase : SmartController
    {
    }
}
