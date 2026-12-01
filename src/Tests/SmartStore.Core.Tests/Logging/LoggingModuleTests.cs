using System;
using System.Collections.Concurrent;
using Autofac;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Core.Logging;

namespace SmartStore.Core.Tests.Logging
{
    [TestFixture]
    public class LoggingModuleTests
    {
        public class CtorLoggerComponent
        {
            public CtorLoggerComponent(ILogger logger)
            {
                Logger = logger;
            }

            public ILogger Logger { get; }
        }

        public class PropertyLoggerComponent
        {
            public ILogger Logger { get; set; }
        }

        private class FakeLoggerFactory : ILoggerFactory
        {
            public ConcurrentDictionary<string, ILogger> Loggers { get; } = new ConcurrentDictionary<string, ILogger>();

            public ILogger GetLogger(Type type) => GetLogger(type.FullName);
            public ILogger GetLogger(string name) => Loggers.GetOrAdd(name, _ => new Mock<ILogger>().Object);
            public void FlushAll() { }
        }

        private FakeLoggerFactory _loggerFactory;
        private IContainer _container;

        [SetUp]
        public void SetUp()
        {
            // LoggingModule hands out loggers per component type only once the database is installed.
            var settings = DataSettings.Current;
            settings.Reset();
            settings.DataProvider = "sqlserver";
            settings.DataConnectionString = "Data Source=test";

            _loggerFactory = new FakeLoggerFactory();

            var builder = new ContainerBuilder();
            builder.RegisterModule(new LoggingModule());
            builder.RegisterInstance(_loggerFactory).As<ILoggerFactory>();
            builder.RegisterType<CtorLoggerComponent>();
            builder.RegisterType<PropertyLoggerComponent>();
            _container = builder.Build();
        }

        [TearDown]
        public void TearDown()
        {
            _container.Dispose();
            DataSettings.Reload();
        }

        [Test]
        public void Injects_logger_for_own_type_into_constructor()
        {
            var component = _container.Resolve<CtorLoggerComponent>();

            Assert.That(component.Logger, Is.Not.Null);
            Assert.That(component.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(CtorLoggerComponent))));
        }

        [Test]
        public void Injects_logger_for_own_type_into_property()
        {
            var component = _container.Resolve<PropertyLoggerComponent>();

            Assert.That(component.Logger, Is.Not.Null);
            Assert.That(component.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(PropertyLoggerComponent))));
        }
    }
}
