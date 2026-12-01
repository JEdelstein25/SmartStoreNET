using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
#if WINDOWS
using System.Windows.Forms;
#endif

namespace SmartStore.Packager
{
    static class Program
    {
        private const string Usage =
@"Usage: SmartStore.Packager --root <dir> --out <dir> [--plugin <SystemName>]... [--theme <Name>]... [--all]

  --root    Folder that contains Plugins/ and Themes/ (e.g. build/Web).
  --out     Folder the .nupkg files are written to.
  --plugin  Package the plugin in Plugins/<SystemName>. Repeatable.
  --theme   Package the theme in Themes/<Name>. Repeatable.
  --all     Package every plugin and theme found below the root.";

        /// <summary>
        /// Runs the command line when arguments are given; otherwise the WinForms UI on Windows.
        /// </summary>
        [STAThread]
        static int Main(string[] args)
        {
#if WINDOWS
            if (args.Length == 0)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
                return 0;
            }
#endif
            return RunCommandLine(args);
        }

        private static int RunCommandLine(string[] args)
        {
            string rootPath = null, outputPath = null;
            var pluginNames = new List<string>();
            var themeNames = new List<string>();
            var all = false;

            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                string Value() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Missing value for {arg}.");

                try
                {
                    switch (arg)
                    {
                        case "--root": rootPath = Value(); break;
                        case "--out": outputPath = Value(); break;
                        case "--plugin": pluginNames.Add(Value()); break;
                        case "--theme": themeNames.Add(Value()); break;
                        case "--all": all = true; break;
                        case "-h":
                        case "--help":
                            Console.WriteLine(Usage);
                            return 0;
                        default:
                            throw new ArgumentException($"Unknown argument '{arg}'.");
                    }
                }
                catch (ArgumentException ex)
                {
                    return Fail(ex.Message);
                }
            }

            if (rootPath == null || outputPath == null)
                return Fail("--root and --out are required.");
            if (!Directory.Exists(rootPath))
                return Fail($"Root path '{rootPath}' does not exist.");
            if (!all && pluginNames.Count == 0 && themeNames.Count == 0)
                return Fail("Specify --plugin, --theme or --all.");

            var vpp = new RootedVirtualPathProvider(rootPath);
            var creator = new PackageCreator(rootPath, outputPath);
            var plugins = new List<ExtensionInfo>();
            var themes = new List<ExtensionInfo>();

            if (all)
            {
                PackageCreator.ReadExtensions(vpp, plugins, themes);
            }

            plugins.AddRange(pluginNames.Select(x => new ExtensionInfo("~/Plugins/" + x, x)));
            themes.AddRange(themeNames.Select(x => new ExtensionInfo("~/Themes/" + x, x)));

            var failed = 0;

            foreach (var plugin in plugins)
            {
                failed += Report(plugin, () => creator.CreatePluginPackage(plugin.Path));
            }

            foreach (var theme in themes)
            {
                failed += Report(theme, () => creator.CreateThemePackage(theme.Path));
            }

            Console.WriteLine($"Created {plugins.Count + themes.Count - failed} of {plugins.Count + themes.Count} packages in {Path.GetFullPath(outputPath)}.");
            return failed == 0 ? 0 : 1;
        }

        private static int Report(ExtensionInfo extension, Func<FileInfo> create)
        {
            try
            {
                var file = create();
                if (file != null)
                {
                    Console.WriteLine($"Created {file.Name}");
                    return 0;
                }

                Console.Error.WriteLine($"Unable to create package for '{extension.Name}': no description or manifest in {extension.Path}.");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Unable to create package for '{extension.Name}': {ex.Message}");
            }

            return 1;
        }

        private static int Fail(string message)
        {
            Console.Error.WriteLine(message);
            Console.Error.WriteLine();
            Console.Error.WriteLine(Usage);
            return 2;
        }
    }
}
