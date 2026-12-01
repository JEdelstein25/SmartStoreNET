using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace SmartStore.Web.Framework.Bundling
{
    public enum BundleType
    {
        Script,
        Stylesheet
    }

    /// <summary>
    /// A named list of script or style files that the bundle middleware serves concatenated at <see cref="Path"/>.
    /// </summary>
    public class Bundle
    {
        private readonly List<string> _files = new List<string>();

        public Bundle(string path, BundleType type)
        {
            Guard.NotEmpty(path, nameof(path));

            Path = NormalizePath(path);
            Type = type;
        }

        /// <summary>
        /// The app-relative URL the bundle is served at, such as "~/bundles/vue".
        /// </summary>
        public string Path { get; }

        public BundleType Type { get; }

        /// <summary>
        /// The app-relative paths of the files, in output order.
        /// </summary>
        public IReadOnlyList<string> Files => _files;

        public Bundle Include(params string[] files)
        {
            _files.AddRange(files.Where(x => x.HasValue()).Select(NormalizePath));
            return this;
        }

        internal static string NormalizePath(string path)
        {
            path = path.Trim();
            return path.StartsWith("/") ? "~" + path : path;
        }
    }

    public class ScriptBundle : Bundle
    {
        public ScriptBundle(string path) : base(path, BundleType.Script) { }
    }

    public class StyleBundle : Bundle
    {
        public StyleBundle(string path) : base(path, BundleType.Stylesheet) { }
    }

    /// <summary>
    /// The bundles of the application: those that <see cref="IBundleProvider"/>s register at startup,
    /// and those that <see cref="UI.IBundleBuilder"/> creates for page assets.
    /// </summary>
    public class BundleCollection
    {
        private readonly ConcurrentDictionary<string, Bundle> _bundles = new ConcurrentDictionary<string, Bundle>(StringComparer.OrdinalIgnoreCase);

        public void Add(Bundle bundle)
        {
            Guard.NotNull(bundle, nameof(bundle));
            _bundles[bundle.Path] = bundle;
        }

        public Bundle GetOrAdd(string path, Func<string, Bundle> factory)
        {
            return _bundles.GetOrAdd(Bundle.NormalizePath(path), factory);
        }

        /// <summary>
        /// The bundle served at <paramref name="path"/> ("~/bundles/vue" or "/bundles/vue"), or <c>null</c>.
        /// </summary>
        public Bundle GetBundleFor(string path)
        {
            if (path.IsEmpty())
                return null;

            return _bundles.TryGetValue(Bundle.NormalizePath(path), out var bundle) ? bundle : null;
        }

        public IEnumerable<Bundle> All => _bundles.Values;
    }
}
