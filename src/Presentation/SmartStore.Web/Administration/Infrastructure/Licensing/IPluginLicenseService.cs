using SmartStore.Core.Plugins;

namespace SmartStore.Admin.Infrastructure.Licensing
{
    public enum PluginLicenseState
    {
        Unknown,
        Unlicensed,
        Demo,
        Licensed
    }

    public class PluginLicenseInfo
    {
        public PluginLicenseState State { get; set; }
        public string TruncatedLicenseKey { get; set; }
        public int? RemainingDemoDays { get; set; }
    }

    public class PluginLicenseResult : PluginLicenseInfo
    {
        public bool Success { get; set; }
        public bool IsFailureWarning { get; set; }
        public string Message { get; set; }

        public override string ToString() => Message;
    }

    /// <summary>
    /// The plugin license checks behind the Plugins page. The vendor licensing library targets .NET Framework and System.Web,
    /// so per decision #69 the admin uses <see cref="NullPluginLicenseService"/>, which reports every plugin as needing no license.
    /// A real checker registers its own implementation of this interface.
    /// </summary>
    public interface IPluginLicenseService
    {
        bool IsLicensable(PluginDescriptor descriptor, out bool singleLicenseForAllStores);

        /// <summary>
        /// The license of the plugin for the store URL (the current store when null), or null when there is no license data yet.
        /// </summary>
        PluginLicenseInfo GetLicense(string systemName, string storeUrl = null);

        /// <summary>
        /// Activates a license key. Null when there was nothing to activate.
        /// </summary>
        PluginLicenseResult Activate(string licenseKey, string systemName, string storeUrl = null);

        PluginLicenseResult ResetState(string systemName, string storeUrl = null);
    }

    public class NullPluginLicenseService : IPluginLicenseService
    {
        public bool IsLicensable(PluginDescriptor descriptor, out bool singleLicenseForAllStores)
        {
            singleLicenseForAllStores = false;
            return false;
        }

        public PluginLicenseInfo GetLicense(string systemName, string storeUrl = null) => null;

        public PluginLicenseResult Activate(string licenseKey, string systemName, string storeUrl = null) => null;

        public PluginLicenseResult ResetState(string systemName, string storeUrl = null)
            => new PluginLicenseResult { Success = true, State = PluginLicenseState.Unknown };
    }
}
