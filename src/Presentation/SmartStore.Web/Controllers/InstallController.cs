using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Autofac;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SmartStore.Core;
using SmartStore.Core.Async;
using SmartStore.Core.Data;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.Data;
using SmartStore.Data.Setup;
using SmartStore.Services.Configuration;
using SmartStore.Services.Hooks;
using SmartStore.Services.Media;
using SmartStore.Utilities;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Infrastructure.Installation;
using SmartStore.Web.Models.Install;

namespace SmartStore.Web.Controllers
{
    public partial class InstallController : Controller
    {
        private const string SqlServer = "sqlserver";
        private const string PostgreSql = "postgresql";

        /// <summary>
        /// The installer's script reads the results in PascalCase, whatever the app's JSON options are.
        /// </summary>
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions();

        private readonly IInstallationLocalizationService _locService;
        private readonly IAsyncState _asyncState;
        private readonly IHostApplicationLifetime _hostApplicationLifetime;

        public InstallController(
            IInstallationLocalizationService locService,
            IAsyncState asyncState,
            IHostApplicationLifetime hostApplicationLifetime)
        {
            _locService = locService;
            _asyncState = asyncState;
            _hostApplicationLifetime = hostApplicationLifetime;

            Logger = NullLogger.Instance;
        }

        public ILogger Logger
        {
            get;
            set;
        }

        private InstallationResult GetInstallResult()
        {
            var result = _asyncState.Get<InstallationResult>();
            if (result == null)
            {
                result = new InstallationResult();
                _asyncState.Set<InstallationResult>(result);
            }
            return result;
        }

        private InstallationResult UpdateResult(Action<InstallationResult> fn)
        {
            var result = GetInstallResult();
            fn(result);
            _asyncState.Set<InstallationResult>(result);

            return result;
        }

        private static bool IsPostgreSql(string dataProvider)
        {
            return dataProvider.IsCaseInsensitiveEqual(PostgreSql);
        }

        /// <summary>
        /// Checks if the specified database exists, returns true if database exists
        /// </summary>
        [NonAction]
        protected bool DatabaseExists(string dataProvider, string connectionString)
        {
            try
            {
                // just try to connect
                using (var conn = CreateConnection(dataProvider, connectionString))
                {
                    conn.Open();
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Creates a database on the server.
        /// </summary>
        /// <param name="collation">Server collation (SQL Server only); the default one will be used if not specified</param>
        /// <returns>Error</returns>
        [NonAction]
        protected string CreateDatabase(string dataProvider, string connectionString, string collation)
        {
            try
            {
                var query = "CREATE DATABASE " + QuoteDatabaseName(dataProvider, connectionString, out var serverConnectionString);
                if (!IsPostgreSql(dataProvider) && collation.HasValue())
                {
                    query = string.Format("{0} COLLATE {1}", query, collation);
                }

                ExecuteOnServer(dataProvider, serverConnectionString, query);

                return string.Empty;
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
                return string.Format(_locService.GetResource("DatabaseCreationError"), ex.Message);
            }
        }

        /// <summary>
        /// Drops a database that <see cref="CreateDatabase"/> created, after a failed installation.
        /// </summary>
        [NonAction]
        protected void DeleteDatabase(string dataProvider, string connectionString)
        {
            var name = QuoteDatabaseName(dataProvider, connectionString, out var serverConnectionString);

            // Pooled connections of the installation keep the database in use.
            if (IsPostgreSql(dataProvider))
            {
                NpgsqlConnection.ClearAllPools();
                ExecuteOnServer(dataProvider, serverConnectionString, $"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
            }
            else
            {
                SqlConnection.ClearAllPools();
                ExecuteOnServer(dataProvider, serverConnectionString, $"ALTER DATABASE {name} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {name}");
            }
        }

        /// <summary>
        /// Gets the quoted name of the database of <paramref name="connectionString"/>,
        /// and a connection string to the server's database that always exists ('master' or 'postgres').
        /// </summary>
        private static string QuoteDatabaseName(string dataProvider, string connectionString, out string serverConnectionString)
        {
            if (IsPostgreSql(dataProvider))
            {
                var pgBuilder = new NpgsqlConnectionStringBuilder(connectionString);
                var pgName = pgBuilder.Database;
                pgBuilder.Database = "postgres";
                pgBuilder.Pooling = false;
                serverConnectionString = pgBuilder.ConnectionString;

                return "\"" + pgName.Replace("\"", "\"\"") + "\"";
            }

            var builder = new SqlConnectionStringBuilder(connectionString);
            var name = builder.InitialCatalog;
            builder.InitialCatalog = "master";
            builder.Pooling = false;
            serverConnectionString = builder.ConnectionString;

            return "[" + name.Replace("]", "]]") + "]";
        }

        private static void ExecuteOnServer(string dataProvider, string serverConnectionString, string query)
        {
            using (var conn = CreateConnection(dataProvider, serverConnectionString))
            {
                conn.Open();
                using (var command = conn.CreateCommand())
                {
                    command.CommandText = query;
                    command.ExecuteNonQuery();
                }
            }
        }

        private static DbConnection CreateConnection(string dataProvider, string connectionString)
        {
            return IsPostgreSql(dataProvider)
                ? new PostgreSqlDataProvider().CreateConnection(connectionString)
                : new SqlServerDataProvider().CreateConnection(connectionString);
        }

        /// <summary>
        /// Create contents of connection strings used by the SqlConnection class
        /// </summary>
        /// <param name="trustedConnection">Avalue that indicates whether User ID and Password are specified in the connection (when false) or whether the current Windows account credentials are used for authentication (when true)</param>
        /// <param name="serverName">The name or network address of the instance of SQL Server to connect to</param>
        /// <param name="databaseName">The name of the database associated with the connection</param>
        /// <param name="userName">The user ID to be used when connecting to SQL Server</param>
        /// <param name="password">The password for the SQL Server account</param>
        /// <param name="timeout">The connection timeout</param>
        /// <returns>Connection string</returns>
        [NonAction]
        protected string CreateConnectionString(
            bool trustedConnection,
            string serverName, string databaseName,
            string userName, string password, int timeout = 15)
        {
            var builder = new SqlConnectionStringBuilder();
            builder.IntegratedSecurity = trustedConnection;
            builder.DataSource = serverName;
            builder.InitialCatalog = databaseName;
            if (!trustedConnection)
            {
                builder.UserID = userName;
                builder.Password = password;
            }
            builder.PersistSecurityInfo = false;
            //builder.MultipleActiveResultSets = true;

            builder.UserInstance = false;
            builder.Pooling = true;
            builder.MinPoolSize = 1;
            builder.MaxPoolSize = 100;
            builder.Enlist = false;

            // Microsoft.Data.SqlClient encrypts by default, and most servers (SQL Server Express, local or containerized
            // instances) have a self-signed certificate. System.Data.SqlClient did not encrypt at all.
            builder.TrustServerCertificate = true;

            if (timeout > 0)
            {
                builder.ConnectTimeout = timeout;
            }
            return builder.ConnectionString;
        }

        /// <summary>
        /// Create contents of connection strings used by the NpgsqlConnection class
        /// </summary>
        [NonAction]
        protected string CreatePostgreSqlConnectionString(
            string serverName, string databaseName,
            string userName, string password, int timeout = 15)
        {
            // "host:port" as in psql's connection URIs.
            var host = serverName;
            int? port = null;
            var colon = serverName.LastIndexOf(':');
            if (colon > 0 && int.TryParse(serverName.Substring(colon + 1), out var p))
            {
                host = serverName.Substring(0, colon);
                port = p;
            }

            var builder = new NpgsqlConnectionStringBuilder
            {
                Host = host,
                Database = databaseName,
                Username = userName,
                Password = password,
                PersistSecurityInfo = false,
                Pooling = true,
                MaxPoolSize = 100
            };

            if (port.HasValue)
            {
                builder.Port = port.Value;
            }

            if (timeout > 0)
            {
                builder.Timeout = timeout;
            }

            return builder.ConnectionString;
        }

        public IActionResult Index()
        {
            if (DataSettings.DatabaseIsInstalled())
                return RedirectToRoute("HomePage");

            var model = new InstallModel
            {
                AdminEmail = _locService.GetResource("AdminEmailValue"),
                //AdminPassword = "admin",
                //ConfirmPassword = "admin",
                InstallSampleData = false,
                DatabaseConnectionString = "",
                DataProvider = SqlServer,
                SqlAuthenticationType = "sqlauthentication",
                SqlConnectionInfo = "sqlconnectioninfo_values",
                SqlServerCreateDatabase = false,
                UseCustomCollation = false,
                Collation = "SQL_Latin1_General_CP1_CI_AS",
            };

            var curLanguage = _locService.GetCurrentLanguage();
            var availableLanguages = _locService.GetAvailableLanguages();

            foreach (var lang in availableLanguages)
            {
                model.AvailableLanguages.Add(new SelectListItem
                {
                    Value = Url.Action("ChangeLanguage", "Install", new { language = lang.Code }),
                    Text = lang.Name,
                    Selected = curLanguage.Code == lang.Code,
                });
            }

            foreach (var lang in _locService.GetAvailableAppLanguages())
            {
                model.AvailableAppLanguages.Add(new SelectListItem
                {
                    Value = lang.Culture,
                    Text = lang.Name,
                    Selected = lang.UniqueSeoCode.IsCaseInsensitiveEqual(curLanguage.Code)
                });
            }

            if (!model.AvailableAppLanguages.Any(x => x.Selected))
            {
                model.AvailableAppLanguages.FirstOrDefault(x => x.Value.IsCaseInsensitiveEqual("en")).Selected = true;
            }

            model.AvailableMediaStorages.Add(new SelectListItem { Value = "fs", Text = _locService.GetResource("MediaStorage.FS"), Selected = true });
            model.AvailableMediaStorages.Add(new SelectListItem { Value = "db", Text = _locService.GetResource("MediaStorage.DB") });

            // By path: finding a view by name asks the theme context, which needs the database.
            return View("~/Views/Install/Index.cshtml", model);
        }

        [HttpPost]
        public JsonResult Progress()
        {
            return Json(GetInstallResult(), _jsonOptions);
        }

        [HttpPost]
        public async Task<JsonResult> Install(InstallModel model)
        {
            // URLs are generated here: the installation itself runs without the request.
            var homeUrl = Url.RouteUrl("HomePage") ?? Url.Content("~/");
            var t = AsyncRunner.Run((c, ct, state) => InstallCore(c, (InstallModel)state, homeUrl), model);
            return Json(await t, _jsonOptions);
        }

        [NonAction]
        protected virtual InstallationResult InstallCore(ILifetimeScope scope, InstallModel model, string homeUrl)
        {
            UpdateResult(x =>
            {
                x.ProgressMessage = _locService.GetResource("Progress.CheckingRequirements");
                x.Completed = false;
                Logger.Info(x.ProgressMessage);
            });

            if (DataSettings.DatabaseIsInstalled())
            {
                return UpdateResult(x =>
                {
                    x.Success = true;
                    x.RedirectUrl = homeUrl;
                    Logger.Info("Application already installed");
                });
            }

            if (model.DatabaseConnectionString != null)
            {
                model.DatabaseConnectionString = model.DatabaseConnectionString.Trim();
            }

            var dataProvider = IsPostgreSql(model.DataProvider) ? PostgreSql : SqlServer;
            var isPostgreSql = dataProvider == PostgreSql;

            if (!model.DataProvider.IsCaseInsensitiveEqual(SqlServer) && !isPostgreSql)
            {
                // SQL Server Compact is no longer supported.
                UpdateResult(x =>
                {
                    x.Errors.Add(_locService.GetResource("DataProviderNotSupported").FormatInvariant(model.DataProvider));
                    Logger.Error(x.Errors.Last());
                });
            }
            else if (model.SqlConnectionInfo.Equals("sqlconnectioninfo_raw", StringComparison.InvariantCultureIgnoreCase))
            {
                // raw connection string
                if (string.IsNullOrEmpty(model.DatabaseConnectionString))
                {
                    UpdateResult(x =>
                    {
                        x.Errors.Add(_locService.GetResource("ConnectionStringRequired"));
                        Logger.Error(x.Errors.Last());
                    });
                }

                try
                {
                    // try to create connection string
                    if (isPostgreSql)
                    {
                        new NpgsqlConnectionStringBuilder(model.DatabaseConnectionString);
                    }
                    else
                    {
                        new SqlConnectionStringBuilder(model.DatabaseConnectionString);
                    }
                }
                catch (Exception ex)
                {
                    UpdateResult(x =>
                    {
                        x.Errors.Add(_locService.GetResource("ConnectionStringWrongFormat"));
                        Logger.Error(ex, x.Errors.Last());
                    });
                }
            }
            else
            {
                // values
                if (string.IsNullOrEmpty(model.SqlServerName))
                {
                    UpdateResult(x =>
                    {
                        x.Errors.Add(_locService.GetResource("SqlServerNameRequired"));
                        Logger.Error(x.Errors.Last());
                    });
                }

                if (string.IsNullOrEmpty(model.SqlDatabaseName))
                {
                    UpdateResult(x =>
                    {
                        x.Errors.Add(_locService.GetResource("DatabaseNameRequired"));
                        Logger.Error(x.Errors.Last());
                    });
                }

                // authentication type (PostgreSQL always authenticates with user name and password)
                if (isPostgreSql || model.SqlAuthenticationType.Equals("sqlauthentication", StringComparison.InvariantCultureIgnoreCase))
                {
                    // SQL authentication
                    if (string.IsNullOrEmpty(model.SqlServerUsername))
                    {
                        UpdateResult(x =>
                        {
                            x.Errors.Add(_locService.GetResource("SqlServerUsernameRequired"));
                            Logger.Error(x.Errors.Last());
                        });
                    }

                    if (string.IsNullOrEmpty(model.SqlServerPassword))
                    {
                        UpdateResult(x =>
                        {
                            x.Errors.Add(_locService.GetResource("SqlServerPasswordRequired"));
                            Logger.Error(x.Errors.Last());
                        });
                    }
                }
            }

            // The account the application runs under needs write access to these directories and files.
            var webHelper = scope.Resolve<IWebHelper>();
            // validate permissions
            var dirsToCheck = FilePermissionHelper.GetDirectoriesWrite(webHelper);
            foreach (string dir in dirsToCheck)
            {
                if (!FilePermissionHelper.CheckPermissions(dir, false, true, true, false))
                {
                    UpdateResult(x =>
                    {
                        x.Errors.Add(string.Format(_locService.GetResource("ConfigureDirectoryPermissions"), Environment.UserName, dir));
                        Logger.Error(x.Errors.Last());
                    });
                }
            }

            var filesToCheck = FilePermissionHelper.GetFilesWrite(webHelper);
            foreach (string file in filesToCheck)
            {
                if (!FilePermissionHelper.CheckPermissions(file, false, true, true, true))
                {
                    UpdateResult(x =>
                    {
                        x.Errors.Add(string.Format(_locService.GetResource("ConfigureFilePermissions"), Environment.UserName, file));
                        Logger.Error(x.Errors.Last());
                    });
                }
            }

            if (GetInstallResult().HasErrors)
            {
                return UpdateResult(x =>
                {
                    x.Completed = true;
                    x.Success = false;
                    x.RedirectUrl = null;
                    Logger.Error("Aborting installation.");
                });
            }
            else
            {
                string connectionString = null;
                var shouldDeleteDbOnFailure = false;

                try
                {
                    if (model.SqlConnectionInfo.Equals("sqlconnectioninfo_raw", StringComparison.InvariantCultureIgnoreCase))
                    {
                        //raw connection string
                        if (isPostgreSql)
                        {
                            connectionString = model.DatabaseConnectionString;
                        }
                        else
                        {
                            //we know that MARS option is required when using Entity Framework
                            //let's ensure that it's specified
                            var sqlCsb = new SqlConnectionStringBuilder(model.DatabaseConnectionString);
                            sqlCsb.MultipleActiveResultSets = true;
                            connectionString = sqlCsb.ToString();
                        }
                    }
                    else if (isPostgreSql)
                    {
                        connectionString = CreatePostgreSqlConnectionString(
                            model.SqlServerName, model.SqlDatabaseName,
                            model.SqlServerUsername, model.SqlServerPassword);
                    }
                    else
                    {
                        // values
                        connectionString = CreateConnectionString(
                            model.SqlAuthenticationType == "windowsauthentication",
                            model.SqlServerName, model.SqlDatabaseName,
                            model.SqlServerUsername, model.SqlServerPassword);
                    }

                    // resolve SeedData instance from primary language (before a database is created)
                    var lazyLanguage = _locService.GetAppLanguage(model.PrimaryLanguage);
                    if (lazyLanguage == null)
                    {
                        return UpdateResult(x =>
                        {
                            x.Errors.Add(_locService.GetResource("Install.LanguageNotRegistered").FormatInvariant(model.PrimaryLanguage));
                            x.Completed = true;
                            x.Success = false;
                            x.RedirectUrl = null;
                            Logger.Error(x.Errors.Last());
                        });
                    }

                    if (model.SqlServerCreateDatabase)
                    {
                        if (!DatabaseExists(dataProvider, connectionString))
                        {
                            //create database
                            var collation = model.UseCustomCollation ? model.Collation : "";
                            var errorCreatingDatabase = CreateDatabase(dataProvider, connectionString, collation);
                            if (errorCreatingDatabase.HasValue())
                            {
                                return UpdateResult(x =>
                                {
                                    x.Errors.Add(errorCreatingDatabase);
                                    x.Completed = true;
                                    x.Success = false;
                                    x.RedirectUrl = null;
                                    Logger.Error(errorCreatingDatabase);
                                });
                            }
                            else
                            {
                                shouldDeleteDbOnFailure = true;
                            }
                        }
                    }
                    else
                    {
                        // check whether database exists
                        if (!DatabaseExists(dataProvider, connectionString))
                        {
                            return UpdateResult(x =>
                            {
                                x.Errors.Add(_locService.GetResource("DatabaseNotExists"));
                                x.Completed = true;
                                x.Success = false;
                                x.RedirectUrl = null;
                                Logger.Error(x.Errors.Last());
                            });
                        }
                    }

                    // save settings
                    var settings = DataSettings.Current;
                    settings.AppVersion = SmartStoreVersion.Version;
                    settings.DataProvider = dataProvider;
                    settings.DataConnectionString = connectionString;
                    settings.Save();

                    // The context of the shop's database, now that the settings name it. Plugins install through it too.
                    var dbContext = (SmartObjectContext)scope.Resolve<IDbContext>();

                    // AuditableHook must run during install
                    dbContext.DbHookHandler = new DefaultDbHookHandler(new[]
                    {
                        new Lazy<IDbSaveHook, HookMetadata>(() => new AuditableHook(), HookMetadata.Create<AuditableHook, SmartObjectContext>(typeof(IAuditable), true), false)
                    });

                    // create Language domain object from lazyLanguage
                    var primaryLanguage = scope.Resolve<IRepository<Language>>().Create(); // create a proxied type, resources cannot be saved otherwise
                    primaryLanguage.Name = lazyLanguage.Metadata.Name;
                    primaryLanguage.LanguageCulture = lazyLanguage.Metadata.Culture;
                    primaryLanguage.UniqueSeoCode = lazyLanguage.Metadata.UniqueSeoCode;
                    primaryLanguage.FlagImageFileName = lazyLanguage.Metadata.FlagImageFileName;

                    // Build the seed configuration model
                    var seedConfiguration = new SeedDataConfiguration
                    {
                        DefaultUserName = model.AdminEmail,
                        DefaultUserPassword = model.AdminPassword,
                        SeedSampleData = model.InstallSampleData,
                        Data = lazyLanguage.Value,
                        Language = primaryLanguage,
                        StoreMediaInDB = model.MediaStorage == "db",
                        ProgressMessageCallback = msg => UpdateResult(x => x.ProgressMessage = _locService.GetResource(msg))
                    };

                    var seeder = new InstallDataSeeder(seedConfiguration, Logger);

                    UpdateResult(x =>
                    {
                        x.ProgressMessage = _locService.GetResource("Progress.BuildingDatabase");
                        Logger.Info(x.ProgressMessage);
                    });

                    // Creates the tables, then calls InstallDataSeeder.Seed().
                    // The scope restores the context's switches that the seeder turns off.
                    using (new DbContextScope(dbContext))
                    {
                        new InstallDatabaseInitializer { DataSeeders = new[] { seeder } }.InitializeDatabase(dbContext);
                    }

                    // Install plugins.
                    PluginManager.MarkAllPluginsAsUninstalled();
                    var pluginFinder = scope.Resolve<IPluginFinder>();
                    var plugins = pluginFinder.GetPlugins<IPlugin>(false)
                        //.ToList()
                        .OrderBy(x => x.PluginDescriptor.Group)
                        .ThenBy(x => x.PluginDescriptor.DisplayOrder)
                        .ToList();

                    var ignoredPluginsSetting = CommonHelper.GetAppSetting<string>("sm:PluginsIgnoredDuringInstallation");
                    var pluginsIgnoredDuringInstallation = String.IsNullOrEmpty(ignoredPluginsSetting) ?
                        new List<string>() :
                        ignoredPluginsSetting
                            .Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(x => x.Trim())
                        .ToList();

                    if (pluginsIgnoredDuringInstallation.Count > 0)
                    {
                        plugins = plugins.Where(x => !pluginsIgnoredDuringInstallation.Contains(x.PluginDescriptor.SystemName, StringComparer.OrdinalIgnoreCase)).ToList();
                    }

                    var pluginsCount = plugins.Count;
                    var idx = 0;

                    using (var dbScope = new DbContextScope(dbContext, autoDetectChanges: false, hooksEnabled: false))
                    {
                        foreach (var plugin in plugins)
                        {
                            try
                            {
                                idx++;
                                UpdateResult(x =>
                                {
                                    x.ProgressMessage = _locService.GetResource("Progress.InstallingPlugins").FormatInvariant(idx, pluginsCount);
                                    Logger.InfoFormat("Installing plugin '{0}'.", plugin.PluginDescriptor.FriendlyName ?? plugin.PluginDescriptor.SystemName);
                                });
                                plugin.Install();
                                dbScope.Commit();
                            }
                            catch (Exception ex)
                            {
                                Logger.Error(ex);

                                if (plugin.PluginDescriptor.Installed)
                                {
                                    PluginManager.MarkPluginAsUninstalled(plugin.PluginDescriptor.SystemName);
                                }
                            }
                        }
                    }

                    // Detect media file tracks (must come after plugins installation)
                    UpdateResult(x =>
                    {
                        x.ProgressMessage = _locService.GetResource("Progress.ProcessingMedia");
                        Logger.Info(x.ProgressMessage);
                    });
                    var mediaTracker = scope.Resolve<IMediaTracker>();
                    foreach (var album in scope.Resolve<IAlbumRegistry>().GetAlbumNames(true))
                    {
                        mediaTracker.DetectAllTracks(album, true);
                    }

                    UpdateResult(x =>
                    {
                        x.ProgressMessage = _locService.GetResource("Progress.Finalizing");
                        Logger.Info(x.ProgressMessage);
                    });

                    // Do not ignore settings migrated by data seeder (e.g. default media storage provider).
                    scope.Resolve<ISettingService>().ClearCache();

                    // SUCCESS: Redirect to home page
                    return UpdateResult(x =>
                    {
                        x.Completed = true;
                        x.Success = true;
                        x.RedirectUrl = homeUrl;
                        Logger.Info("Installation completed successfully");
                    });
                }
                catch (Exception ex)
                {
                    Logger.Error(ex);

                    // Clear provider settings if something got wrong
                    DataSettings.Delete();

                    // Delete Db if it was auto generated
                    if (shouldDeleteDbOnFailure)
                    {
                        try
                        {
                            Logger.Debug("Deleting database");
                            DeleteDatabase(dataProvider, connectionString);
                        }
                        catch (Exception ex2)
                        {
                            Logger.Error(ex2, "Deleting the database failed.");
                        }
                    }

                    var msg = ex.Message;
                    var realException = ex;
                    while (realException.InnerException != null)
                    {
                        realException = realException.InnerException;
                    }

                    if (!Object.Equals(ex, realException))
                    {
                        msg += " (" + realException.Message + ")";
                    }

                    return UpdateResult(x =>
                    {
                        x.Errors.Add(string.Format(_locService.GetResource("SetupFailed"), msg));
                        x.Success = false;
                        x.Completed = true;
                        x.RedirectUrl = null;
                    });
                }
            }
        }

        [HttpPost]
        public IActionResult Finalize(bool restart)
        {
            _asyncState.Remove<InstallationResult>();

            if (restart)
            {
                // The services of an installed shop are only registered on start. IIS, a service manager or a container
                // runtime starts the application again; with "dotnet run" it has to be started by hand.
                Logger.Info("Installation finalized. Stopping the application so that it starts as an installed shop.");
                _hostApplicationLifetime.StopApplication();
            }

            return Json(new { Success = true }, _jsonOptions);
        }

        public IActionResult ChangeLanguage(string language)
        {
            if (DataSettings.DatabaseIsInstalled())
                return RedirectToRoute("HomePage");

            _locService.SaveCurrentLanguage(language);

            //Reload the page);
            return RedirectToAction("Index", "Install");
        }

        public IActionResult RestartInstall()
        {
            if (DataSettings.DatabaseIsInstalled())
                return RedirectToRoute("HomePage");

            // Nothing is cached before the installation: discard a running installation's state and show the form again.
            _asyncState.Remove<InstallationResult>();

            return RedirectToAction("Index", "Install");
        }
    }

    public class InstallationResult : ICloneable<InstallationResult>
    {
        public InstallationResult()
        {
            this.Errors = new List<string>();
        }

        public string ProgressMessage { get; set; }
        public bool Completed { get; set; }
        public bool Success { get; set; }
        public string RedirectUrl { get; set; }
        public IList<string> Errors { get; private set; }
        public bool HasErrors => this.Errors.Count > 0;

        public InstallationResult Clone()
        {
            var clone = new InstallationResult
            {
                ProgressMessage = this.ProgressMessage,
                Completed = this.Completed,
                RedirectUrl = this.RedirectUrl,
                Success = this.Success
            };

            clone.Errors.AddRange(this.Errors);

            return clone;
        }

        object ICloneable.Clone()
        {
            return this.Clone();
        }
    }
}
