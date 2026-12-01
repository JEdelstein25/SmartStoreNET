using System.Collections.Generic;

namespace SmartStore.Core.Packaging
{
    public class PackageInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
        public string Type { get; set; }
        public string Path { get; set; }
        public ExtensionDescriptor ExtensionDescriptor { get; set; }

        /// <summary>
        /// Content files the install skipped because NuGet 2 would have transformed them (.transform, .pp, .xdt).
        /// </summary>
        public IList<string> SkippedFiles { get; set; } = new List<string>();
    }
}
