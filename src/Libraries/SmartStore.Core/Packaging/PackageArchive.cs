using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace SmartStore.Core.Packaging
{
    /// <summary>
    /// Reads and writes the NuGet package (.nupkg) format that SmartStore extension and update packages use,
    /// in place of the NuGet 2 library. A package is an OPC zip archive with a root .nuspec manifest; extension files
    /// live under <c>Content/</c> and install relative to the application root.
    /// </summary>
    internal sealed class PackageArchive : IDisposable
    {
        private const string NuspecNamespace = "http://schemas.microsoft.com/packaging/2010/07/nuspec.xsd";

        // Content files NuGet 2 transformed instead of copying. SmartStore packages do not use them.
        private static readonly string[] _transformExtensions = new[] { ".transform", ".pp", ".install.xdt", ".uninstall.xdt" };

        private readonly ZipArchive _archive;

        private PackageArchive(ZipArchive archive)
        {
            _archive = archive;

            var manifest = archive.Entries.FirstOrDefault(x => !x.FullName.Contains('/') && x.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("The package does not contain a .nuspec manifest.");

            XDocument doc;
            using (var stream = manifest.Open())
            {
                doc = XDocument.Load(stream);
            }

            var metadata = doc.Root?.Elements().FirstOrDefault(x => x.Name.LocalName == "metadata");
            string Get(string name) => metadata?.Elements().FirstOrDefault(x => x.Name.LocalName == name)?.Value.Trim().NullEmpty();

            Id = Get("id") ?? throw new InvalidDataException("The package manifest has no id.");
            Version = Get("version") ?? throw new InvalidDataException("The package manifest has no version.");
            Title = Get("title");

            Files = archive.Entries
                .Select(x => new { Entry = x, Path = NormalizeEntryName(x.FullName) })
                .Where(x => x.Path.Length > 0 && !x.Path.EndsWith("/") && !IsPackageInternal(x.Path))
                .Select(x => new PackageArchiveFile(x.Entry, x.Path))
                .ToList();
        }

        public static PackageArchive Open(Stream stream, bool leaveOpen = false)
        {
            Guard.NotNull(stream, nameof(stream));
            return new PackageArchive(new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen));
        }

        public static PackageArchive Open(string path)
        {
            return Open(File.OpenRead(path));
        }

        public string Id { get; }
        public string Version { get; }
        public string Title { get; }

        /// <summary>
        /// The package payload: every file except the manifest and the OPC parts.
        /// </summary>
        public IReadOnlyList<PackageArchiveFile> Files { get; }

        /// <summary>
        /// Copies the files under <c>Content/</c> to <paramref name="targetPath"/>, overwriting existing files,
        /// the way NuGet 2 added content files to a project.
        /// </summary>
        /// <returns>The content files that NuGet 2 would have transformed, which are skipped.</returns>
        public IList<string> ExtractContent(string targetPath)
        {
            var root = Path.GetFullPath(targetPath);
            var rootWithSeparator = root.EnsureEndsWith(Path.DirectorySeparatorChar.ToString());
            var skipped = new List<string>();

            foreach (var file in Files.Where(x => x.EffectivePath != null))
            {
                if (_transformExtensions.Any(x => file.Path.EndsWith(x, StringComparison.OrdinalIgnoreCase)))
                {
                    skipped.Add(file.Path);
                    continue;
                }

                var destination = Path.GetFullPath(Path.Combine(root, file.EffectivePath));
                if (!destination.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("The package file '{0}' points outside the target folder.".FormatInvariant(file.Path));
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                using (var source = file.Open())
                using (var target = File.Create(destination))
                {
                    source.CopyTo(target);
                }
            }

            return skipped;
        }

        /// <summary>
        /// Writes a package in the layout the NuGet 2 PackageBuilder produced, so either version can read it.
        /// </summary>
        /// <param name="files">Package paths with '/' separators, such as <c>Content/Plugins/MyPlugin/Description.txt</c>, and their content.</param>
        public static void Write(Stream output, PackageManifest manifest, IEnumerable<KeyValuePair<string, Func<Stream>>> files)
        {
            Guard.NotNull(output, nameof(output));
            Guard.NotNull(manifest, nameof(manifest));

            var partNames = new List<string>();

            using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                var nuspecName = manifest.Id + ".nuspec";
                WriteXml(archive, nuspecName, CreateNuspec(manifest));
                partNames.Add(nuspecName);

                foreach (var file in files)
                {
                    // OPC part names are URI-escaped per segment, as NuGet 2 wrote them.
                    var partName = string.Join("/", file.Key.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));
                    using (var source = file.Value())
                    using (var target = archive.CreateEntry(partName).Open())
                    {
                        source.CopyTo(target);
                    }
                    partNames.Add(partName);
                }

                var corePropertiesName = "package/services/metadata/core-properties/" + Guid.NewGuid().ToString("N") + ".psmdcp";
                WriteXml(archive, corePropertiesName, CreateCoreProperties(manifest));
                WriteXml(archive, "_rels/.rels", CreateRelationships(nuspecName, corePropertiesName));
                WriteXml(archive, "[Content_Types].xml", CreateContentTypes(partNames));
            }
        }

        public void Dispose()
        {
            _archive.Dispose();
        }

        private static string NormalizeEntryName(string entryName)
        {
            // Entries are URI-escaped OPC part names. Packages built on a non-Windows OS by NuGet 2
            // contain escaped backslashes instead of folders.
            return Uri.UnescapeDataString(entryName).Replace('\\', '/').TrimStart('/');
        }

        private static bool IsPackageInternal(string path)
        {
            return path.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("_rels/", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("package/", StringComparison.OrdinalIgnoreCase)
                || (!path.Contains('/') && path.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        }

        private static XDocument CreateNuspec(PackageManifest manifest)
        {
            XNamespace ns = NuspecNamespace;
            var authors = string.Join(",", manifest.Authors);
            var metadata = new XElement(ns + "metadata",
                new XElement(ns + "id", manifest.Id),
                new XElement(ns + "version", manifest.Version),
                manifest.Title.HasValue() ? new XElement(ns + "title", manifest.Title) : null,
                new XElement(ns + "authors", authors),
                new XElement(ns + "owners", authors),
                manifest.ProjectUrl != null ? new XElement(ns + "projectUrl", manifest.ProjectUrl.OriginalString) : null,
                new XElement(ns + "requireLicenseAcceptance", "false"),
                new XElement(ns + "description", manifest.Description));

            return new XDocument(new XElement(ns + "package", metadata));
        }

        private static XDocument CreateCoreProperties(PackageManifest manifest)
        {
            XNamespace ns = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
            XNamespace dc = "http://purl.org/dc/elements/1.1/";
            XNamespace dcterms = "http://purl.org/dc/terms/";
            XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";

            return new XDocument(new XElement(ns + "coreProperties",
                new XAttribute(XNamespace.Xmlns + "dc", dc),
                new XAttribute(XNamespace.Xmlns + "dcterms", dcterms),
                new XAttribute(XNamespace.Xmlns + "xsi", xsi),
                new XElement(dc + "creator", string.Join(",", manifest.Authors)),
                new XElement(dc + "description", manifest.Description),
                new XElement(dc + "identifier", manifest.Id),
                new XElement(ns + "version", manifest.Version),
                new XElement(ns + "keywords", ""),
                manifest.Title.HasValue() ? new XElement(dc + "title", manifest.Title) : null,
                new XElement(ns + "lastModifiedBy", "SmartStore.Core")));
        }

        private static XDocument CreateRelationships(string nuspecName, string corePropertiesName)
        {
            XNamespace ns = "http://schemas.openxmlformats.org/package/2006/relationships";
            XElement Relationship(string type, string target) => new XElement(ns + "Relationship",
                new XAttribute("Type", type),
                new XAttribute("Target", "/" + target),
                new XAttribute("Id", "R" + Guid.NewGuid().ToString("N").Substring(0, 16)));

            return new XDocument(new XElement(ns + "Relationships",
                Relationship("http://schemas.microsoft.com/packaging/2010/07/manifest", nuspecName),
                Relationship("http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties", corePropertiesName)));
        }

        private static XDocument CreateContentTypes(IEnumerable<string> partNames)
        {
            XNamespace ns = "http://schemas.openxmlformats.org/package/2006/content-types";
            const string octet = "application/octet";

            var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var overrides = new List<string>();
            foreach (var partName in partNames)
            {
                var fileName = partName.Substring(partName.LastIndexOf('/') + 1);
                var dot = fileName.LastIndexOf('.');
                if (dot >= 0 && dot < fileName.Length - 1)
                {
                    extensions.Add(fileName.Substring(dot + 1));
                }
                else
                {
                    overrides.Add(partName);
                }
            }

            extensions.Remove("psmdcp");
            extensions.Remove("rels");

            return new XDocument(new XElement(ns + "Types",
                extensions.Select(x => new XElement(ns + "Default", new XAttribute("Extension", x), new XAttribute("ContentType", octet))),
                new XElement(ns + "Default", new XAttribute("Extension", "psmdcp"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.core-properties+xml")),
                new XElement(ns + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                overrides.Select(x => new XElement(ns + "Override", new XAttribute("PartName", "/" + x), new XAttribute("ContentType", octet)))));
        }

        private static void WriteXml(ZipArchive archive, string entryName, XDocument doc)
        {
            using (var stream = archive.CreateEntry(entryName).Open())
            using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(true), Indent = true }))
            {
                doc.Save(writer);
            }
        }
    }

    internal sealed class PackageArchiveFile
    {
        private readonly ZipArchiveEntry _entry;

        internal PackageArchiveFile(ZipArchiveEntry entry, string path)
        {
            _entry = entry;
            Path = path;

            if (path.StartsWith("content/", StringComparison.OrdinalIgnoreCase))
            {
                EffectivePath = path.Substring("content/".Length);
            }
        }

        /// <summary>
        /// The path inside the package with '/' separators, such as <c>Content/Themes/MyTheme/theme.config</c>.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// For content files the path relative to the application root, such as <c>Themes/MyTheme/theme.config</c>; otherwise <c>null</c>.
        /// </summary>
        public string EffectivePath { get; }

        public Stream Open() => _entry.Open();
    }

    internal sealed class PackageManifest
    {
        public string Id { get; set; }
        public string Version { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public IList<string> Authors { get; } = new List<string>();
        public Uri ProjectUrl { get; set; }
    }
}
