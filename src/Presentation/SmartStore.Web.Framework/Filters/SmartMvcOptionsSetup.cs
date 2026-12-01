using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autofac;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using SmartStore.Core.Data;
using SmartStore.Core.Events;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Filters
{
    /// <summary>
    /// The one place where the framework registers global MVC filters. It runs when the host configures MVC
    /// (<c>AddControllersWithViews</c>): it adds the framework's filters, then publishes <see cref="AppRegisterGlobalFiltersEvent"/>
    /// so that plugins add theirs to <see cref="MvcOptions.Filters"/>.
    /// </summary>
    public class SmartMvcOptionsSetup : IConfigureOptions<MvcOptions>
    {
        private readonly IEventPublisher _eventPublisher;
        private readonly ILifetimeScope _container;

        public SmartMvcOptionsSetup(IEventPublisher eventPublisher, ILifetimeScope container)
        {
            _eventPublisher = eventPublisher;
            _container = container;
        }

        public void Configure(MvcOptions options)
        {
            if (!DataSettings.DatabaseIsInstalled())
            {
                // Redirects every request to the installer.
                options.Filters.Add(new HandleInstallFilter());
                return;
            }

            var controllerFilters = new ControllerFilterConvention()
                // As MVC 5: exception filter for SmartController, and its OnActionExecuted runs first (innermost).
                .Add<SmartController, HandleExceptionFilter>(int.MaxValue)
                .Add<SmartController, SetWorkingCultureAttribute>(2)
                .Add<PublicControllerBase, CookieConsentFilter>()
                .Add<SmartController, MenuActionFilter>()
                .Add<SmartController, MenuResultFilter>();

            // Filters that registrars, mostly plugins', registered with AsActionFilterFor/AsResultFilterFor. Read from the built
            // container, so registrars that run after the framework's are included.
            foreach (var registration in _container.ComponentRegistry.Registrations)
            {
                if (registration.Metadata.TryGetValue(ControllerFilterRegistrationExtensions.MetadataKey, out var targets))
                {
                    foreach (var target in (IEnumerable<ControllerFilterTarget>)targets)
                    {
                        controllerFilters.Add(target.ControllerType, registration.Activator.LimitType, target.Action, target.Order);
                    }
                }
            }

            options.Conventions.Add(controllerFilters);

            _eventPublisher.Publish(new AppRegisterGlobalFiltersEvent { Filters = options.Filters });
        }
    }

    /// <summary>
    /// Adds filters to every controller that derives from a given type, or to one action of it, as Autofac's MVC 5
    /// <c>AsActionFilterFor&lt;TController&gt;()</c> did. The filters are resolved from the request services
    /// (<see cref="ServiceFilterAttribute"/>), so they must be registered.
    /// </summary>
    public class ControllerFilterConvention : IApplicationModelConvention
    {
        private readonly List<(Type ControllerType, Type FilterType, MethodInfo Action, int Order)> _filters = new List<(Type, Type, MethodInfo, int)>();

        public ControllerFilterConvention Add<TController, TFilter>(int order = 0)
            where TController : ControllerBase
            where TFilter : IFilterMetadata
        {
            return Add(typeof(TController), typeof(TFilter), null, order);
        }

        /// <param name="action">An action method of <paramref name="controllerType"/>, or <c>null</c> for every action.</param>
        public ControllerFilterConvention Add(Type controllerType, Type filterType, MethodInfo action, int order = 0)
        {
            _filters.Add((controllerType, filterType, action?.GetBaseDefinition(), order));
            return this;
        }

        public void Apply(ApplicationModel application)
        {
            foreach (var controller in application.Controllers)
            {
                foreach (var (controllerType, filterType, action, order) in _filters)
                {
                    if (!controllerType.IsAssignableFrom(controller.ControllerType))
                    {
                        continue;
                    }

                    if (action == null)
                    {
                        controller.Filters.Add(new ServiceFilterAttribute(filterType) { Order = order });
                        continue;
                    }

                    // Compare declarations, so that an override of the action in a derived controller matches too.
                    foreach (var actionModel in controller.Actions.Where(x => IsSameMethod(x.ActionMethod.GetBaseDefinition(), action)))
                    {
                        actionModel.Filters.Add(new ServiceFilterAttribute(filterType) { Order = order });
                    }
                }
            }
        }

        private static bool IsSameMethod(MethodInfo a, MethodInfo b)
        {
            return a.DeclaringType == b.DeclaringType && a.MethodHandle == b.MethodHandle;
        }
    }
}
