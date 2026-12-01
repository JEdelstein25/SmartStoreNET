using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DartSassHost;
using JavaScriptEngineSwitcher.V8;
using Microsoft.Extensions.FileProviders;

namespace SmartStore.Web.Framework.Theming.Assets
{
    /// <summary>
    /// What a Sass compile reads besides the files: the theme variables, the plugin imports,
    /// and how a theme path maps to the working theme.
    /// </summary>
    public class SassCompileContext
    {
        /// <summary>
        /// The content of the virtual "~/.app/themevars.scss" import.
        /// </summary>
        public Func<string> ThemeVars { get; set; }

        /// <summary>
        /// Whether "~/.app/moduleimports.scss" imports the plugins' admin.scss (or public.scss).
        /// </summary>
        public bool IsAdmin { get; set; }

        /// <summary>
        /// Maps a requested path (such as "/Themes/Flex/Content/_custom.scss") to the path read through the theme file provider.
        /// </summary>
        public Func<string, string> MapPath { get; set; }
    }

    public class SassCompileResult
    {
        public string Css { get; set; }

        /// <summary>
        /// The app-rooted paths of the files the stylesheet imports, itself included,
        /// as read through the theme file provider. The virtual "~/.app/" imports are left out.
        /// </summary>
        public IList<string> Dependencies { get; set; }
    }

    public interface ISassCompiler
    {
        /// <summary>
        /// Compiles the Sass file at <paramref name="path"/> (app-rooted, such as "/Themes/Flex/Content/theme.scss").
        /// </summary>
        /// <exception cref="SassCompilationException">The stylesheet has an error.</exception>
        SassCompileResult Compile(string path, SassCompileContext context, bool minify);
    }

    /// <summary>
    /// Compiles Sass with Dart Sass (its JavaScript build, through DartSassHost) on V8, on Linux, Windows and macOS.
    /// </summary>
    /// <remarks>
    /// Replaces BundleTransformer.SassAndScss on LibSass. The compiler and its V8 engine are created once
    /// and used by one compile at a time: compiled stylesheets are cached by <see cref="IAssetCache"/>.
    /// </remarks>
    public sealed class DartSassCompiler : ISassCompiler, IDisposable
    {
        private readonly object _lock = new object();
        private readonly SassFileManager _fileManager;
        private readonly Lazy<SassCompiler> _compiler;

        public DartSassCompiler(IFileProvider fileProvider)
        {
            Guard.NotNull(fileProvider, nameof(fileProvider));

            _fileManager = new SassFileManager(fileProvider);
            _compiler = new Lazy<SassCompiler>(() => new SassCompiler(new V8JsEngineFactory(), _fileManager));
        }

        public SassCompileResult Compile(string path, SassCompileContext context, bool minify)
        {
            Guard.NotEmpty(path, nameof(path));
            Guard.NotNull(context, nameof(context));

            var options = new CompilationOptions
            {
                OutputStyle = minify ? OutputStyle.Compressed : OutputStyle.Expanded,
                IndentType = IndentType.Space,
                IndentWidth = 2,
                // Bootstrap 4 and the themes use @import, slash division and global functions,
                // which Dart Sass deprecates. They still compile; the warnings are noise here.
                QuietDependencies = true,
                WarningLevel = WarningLevel.Quiet
            };

            lock (_lock)
            {
                _fileManager.Context = context;
                try
                {
                    var result = _compiler.Value.CompileFile(path.EnsureStartsWith("/"), null, null, options);

                    return new SassCompileResult
                    {
                        Css = result.CompiledContent,
                        Dependencies = result.IncludedFilePaths
                            .Select(x => x.Replace('\\', '/').TrimStart('~'))
                            .Where(x => !SassFileManager.IsVirtualImport(x))
                            .Select(context.MapPath ?? (x => x))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList()
                    };
                }
                finally
                {
                    _fileManager.Context = null;
                }
            }
        }

        public void Dispose()
        {
            if (_compiler.IsValueCreated)
            {
                _compiler.Value.Dispose();
            }
        }
    }

    /// <summary>
    /// Lets Dart Sass read app paths through a file provider (the theme file provider, so a child theme
    /// imports its base theme's partials), and serves the virtual "~/.app/themevars.scss" and "~/.app/moduleimports.scss".
    /// </summary>
    public class SassFileManager : IFileManager
    {
        private const string ThemeVarsPath = "/.app/themevars.scss";
        private const string ModuleImportsPath = "/.app/moduleimports.scss";

        private readonly IFileProvider _fileProvider;

        public SassFileManager(IFileProvider fileProvider)
        {
            _fileProvider = fileProvider;
        }

        internal SassCompileContext Context { get; set; }

        public bool SupportsVirtualPaths => true;

        public string GetCurrentDirectory() => "/";

        public bool IsAppRelativeVirtualPath(string path) => path.StartsWith("~/");

        public string ToAbsoluteVirtualPath(string path) => path.StartsWith("~/") ? path.Substring(1) : path;

        internal static bool IsVirtualImport(string path) => path.StartsWith("/.app/", StringComparison.OrdinalIgnoreCase);

        public bool FileExists(string path)
        {
            if (IsVirtualImport(path))
            {
                // Only the exact names: Dart Sass also probes "_themevars.scss", and two hits are ambiguous.
                return path.Equals(ThemeVarsPath, StringComparison.OrdinalIgnoreCase) || path.Equals(ModuleImportsPath, StringComparison.OrdinalIgnoreCase);
            }

            var file = _fileProvider.GetFileInfo(Map(path));
            return file.Exists && !file.IsDirectory;
        }

        public string ReadFile(string path)
        {
            IFileInfo file;

            if (path.Equals(ThemeVarsPath, StringComparison.OrdinalIgnoreCase))
            {
                file = new ThemeVarsVirtualFile(path, Context?.ThemeVars?.Invoke());
            }
            else if (path.Equals(ModuleImportsPath, StringComparison.OrdinalIgnoreCase))
            {
                file = new ModuleImportsVirtualFile(path, Context?.IsAdmin == true);
            }
            else
            {
                file = _fileProvider.GetFileInfo(Map(path));
            }

            if (!file.Exists)
            {
                throw new FileNotFoundException($"Sass file '{path}' does not exist.", path);
            }

            using (var stream = file.CreateReadStream())
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
            {
                return reader.ReadToEnd();
            }
        }

        private string Map(string path)
        {
            return Context?.MapPath?.Invoke(path) ?? path;
        }
    }
}
