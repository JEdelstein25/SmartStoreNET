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
            private ILogger _logger;

            public int LoggerSetCount { get; private set; }

            public ILogger Logger
            {
                get => _logger;
                set
                {
                    _logger = value;
                    LoggerSetCount++;
                }
            }
        }

        public class ChildCtorLoggerComponent
        {
            public ChildCtorLoggerComponent(ILogger logger)
            {
                Logger = logger;
            }

            public ILogger Logger { get; }
        }

        public class ChildPropertyLoggerComponent : PropertyLoggerComponent
        {
        }

        // Declares its own property, so each closed type has a different PropertyInfo.
        public class GenericPropertyLoggerComponent<T>
        {
            private ILogger _logger;

            public int LoggerSetCount { get; private set; }

            public ILogger Logger
            {
                get => _logger;
                set
                {
                    _logger = value;
                    LoggerSetCount++;
                }
            }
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
            builder.RegisterGeneric(typeof(GenericPropertyLoggerComponent<>));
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
            Assert.That(component.LoggerSetCount, Is.EqualTo(1));
        }

        [Test]
        public void Injects_logger_for_own_type_into_each_closed_generic()
        {
            // Autofac shares one metadata dictionary across the closed registrations of an open generic.
            _container.Resolve<GenericPropertyLoggerComponent<int>>();
            var second = _container.Resolve<GenericPropertyLoggerComponent<string>>();
            // Resolve the first closing again after the second one was registered.
            var first = _container.Resolve<GenericPropertyLoggerComponent<int>>();

            Assert.That(first.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(GenericPropertyLoggerComponent<int>))));
            Assert.That(second.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(GenericPropertyLoggerComponent<string>))));
            Assert.That(first.LoggerSetCount, Is.EqualTo(1));
            Assert.That(second.LoggerSetCount, Is.EqualTo(1));
        }

        [Test]
        public void Injects_logger_for_own_type_in_configured_child_scope()
        {
            using (var scope = _container.BeginLifetimeScope(b =>
            {
                b.RegisterType<ChildCtorLoggerComponent>();
                b.RegisterType<ChildPropertyLoggerComponent>();
            }))
            {
                // Registered in the child scope.
                var childCtor = scope.Resolve<ChildCtorLoggerComponent>();
                var childProp = scope.Resolve<ChildPropertyLoggerComponent>();

                Assert.That(childCtor.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(ChildCtorLoggerComponent))));
                Assert.That(childProp.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(ChildPropertyLoggerComponent))));
                Assert.That(childProp.LoggerSetCount, Is.EqualTo(1));

                // Registered in the parent, resolved through the child scope.
                var parentCtor = scope.Resolve<CtorLoggerComponent>();
                var parentProp = scope.Resolve<PropertyLoggerComponent>();

                Assert.That(parentCtor.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(CtorLoggerComponent))));
                Assert.That(parentProp.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(PropertyLoggerComponent))));
                Assert.That(parentProp.LoggerSetCount, Is.EqualTo(1));

                // Open generic registered in the parent, closed twice through the child scope.
                var genericInt = scope.Resolve<GenericPropertyLoggerComponent<int>>();
                var genericLong = scope.Resolve<GenericPropertyLoggerComponent<long>>();

                Assert.That(genericInt.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(GenericPropertyLoggerComponent<int>))));
                Assert.That(genericLong.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(GenericPropertyLoggerComponent<long>))));
                Assert.That(genericInt.LoggerSetCount, Is.EqualTo(1));
                Assert.That(genericLong.LoggerSetCount, Is.EqualTo(1));
            }

            // The root container still works after the child scope attached its hooks.
            var rootProp = _container.Resolve<PropertyLoggerComponent>();
            Assert.That(rootProp.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(PropertyLoggerComponent))));
            Assert.That(rootProp.LoggerSetCount, Is.EqualTo(1));
        }

        [Test]
        public void Injects_property_logger_once_across_nested_configured_scopes()
        {
            using (var outer = _container.BeginLifetimeScope(b => b.RegisterType<ChildCtorLoggerComponent>()))
            using (var inner = outer.BeginLifetimeScope(b => b.RegisterType<ChildPropertyLoggerComponent>()))
            {
                var parentProp = inner.Resolve<PropertyLoggerComponent>();
                var childProp = inner.Resolve<ChildPropertyLoggerComponent>();

                Assert.That(parentProp.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(PropertyLoggerComponent))));
                Assert.That(parentProp.LoggerSetCount, Is.EqualTo(1));
                Assert.That(childProp.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(ChildPropertyLoggerComponent))));
                Assert.That(childProp.LoggerSetCount, Is.EqualTo(1));

                var generic = inner.Resolve<GenericPropertyLoggerComponent<int>>();
                Assert.That(generic.Logger, Is.SameAs(_loggerFactory.GetLogger(typeof(GenericPropertyLoggerComponent<int>))));
                Assert.That(generic.LoggerSetCount, Is.EqualTo(1));
            }
        }
    }
}
