using SmartStore.Admin.Infrastructure.Licensing;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Admin.Models.Plugins
{
    public class LicenseLabelModel : ModelBase
    {
        public string LicenseUrl { get; set; }
        public bool IsLicensable { get; set; }
        public bool HideLabel { get; set; }
        public PluginLicenseState LicenseState { get; set; }
        public string TruncatedLicenseKey { get; set; }
        public int? RemainingDemoUsageDays { get; set; }
    }
}
