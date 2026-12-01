using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using SmartStore.Core.Data;
using SmartStore.Core.Events;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Localization;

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

        public SmartMvcOptionsSetup(IEventPublisher eventPublisher)
        {
            _eventPublisher = eventPublisher;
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
                .Add<PublicControllerBase, CookieConsentFilter>();
            // #157: .Add<SmartController, MenuActionFilter>().Add<SmartController, MenuResultFilter>() (UI/Menus).

            options.Conventions.Add(controllerFilters);

            _eventPublisher.Publish(new AppRegisterGlobalFiltersEvent { Filters = options.Filters });
        }
    }

    /// <summary>
    /// Adds filters to every controller that derives from a given type, as Autofac's MVC 5 <c>AsActionFilterFor&lt;TController&gt;()</c> did.
    /// The filters are resolved from the request services (<see cref="ServiceFilterAttribute"/>), so they must be registered.
    /// </summary>
    public class ControllerFilterConvention : IApplicationModelConvention
    {
        private readonly List<(Type ControllerType, Type FilterType, int Order)> _filters = new List<(Type, Type, int)>();

        public ControllerFilterConvention Add<TController, TFilter>(int order = 0)
            where TController : ControllerBase
            where TFilter : IFilterMetadata
        {
            _filters.Add((typeof(TController), typeof(TFilter), order));
            return this;
        }

        public void Apply(ApplicationModel application)
        {
            foreach (var controller in application.Controllers)
            {
                foreach (var (controllerType, filterType, order) in _filters)
                {
                    if (controllerType.IsAssignableFrom(controller.ControllerType))
                    {
                        controller.Filters.Add(new ServiceFilterAttribute(filterType) { Order = order });
                    }
                }
            }
        }
    }
}
