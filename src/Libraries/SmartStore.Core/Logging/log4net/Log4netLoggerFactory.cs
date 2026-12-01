using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using log4net;
using log4net.Appender;
using log4net.Config;
using Microsoft.Extensions.Hosting;
using SmartStore.Utilities;

namespace SmartStore.Core.Logging
{
    public class Log4netLoggerFactory : ILoggerFactory
    {
        private readonly ConcurrentDictionary<string, ILogger> _loggerCache = new ConcurrentDictionary<string, ILogger>(StringComparer.OrdinalIgnoreCase);

        /// <param name="applicationLifetime">When set, empty log files are removed when the application stops.</param>
        public Log4netLoggerFactory(IHostApplicationLifetime applicationLifetime = null)
        {
            if (CommonHelper.IsHosted)
            {
                var configFile = GetConfigFile(CommonHelper.GetAppSetting<string>("log4net.Config", "Config/log4net.config"));

                XmlConfigurator.ConfigureAndWatch(configFile);

                // The "database" appender (DbAppender) resolves the shop's connection itself when it is activated.
                LogManager.GetRepository().ConfigurationChanged += OnConfigurationChanged;

                applicationLifetime?.ApplicationStopping.Register(RemoveEmptyLogFiles);
            }
        }

        private void OnConfigurationChanged(object sender, EventArgs e)
        {
            _loggerCache.Clear();
        }

        private static FileInfo GetConfigFile(string fileName)
        {
            FileInfo result;

            if (Path.IsPathRooted(fileName))
            {
                result = new FileInfo(fileName);
            }
            else
            {
                string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
                result = new FileInfo(Path.Combine(baseDirectory, fileName));
            }

            return result;
        }

        public ILogger GetLogger(Type type)
        {
            Guard.NotNull(type, nameof(type));

            return GetLogger(type.FullName);
        }

        public ILogger GetLogger(string name)
        {
            Guard.NotEmpty(name, nameof(name));

            var logger = _loggerCache.GetOrAdd(name, key => new Log4netLogger(LogManager.GetLogger(name).Logger));
            return logger;
        }

        public void FlushAll()
        {
            var bufferingAppenders = LogManager.GetRepository().GetAppenders().OfType<BufferingAppenderSkeleton>();
            foreach (var appender in bufferingAppenders)
            {
                appender.Flush();
            }
        }


        internal static void RemoveEmptyLogFiles()
        {
            var fileAppenders = LogManager.GetRepository()?.GetAppenders()?.OfType<FileAppender>();
            if (fileAppenders != null)
            {
                foreach (var appender in fileAppenders)
                {
                    // Delete log file if it's empty
                    var logFile = new FileInfo(appender.File);
                    if (logFile.Exists && logFile.Length <= 0)
                    {
                        logFile.Delete();
                    }
                }
            }
        }
    }
}
