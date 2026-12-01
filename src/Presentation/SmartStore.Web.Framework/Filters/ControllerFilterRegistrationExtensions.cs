using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using Autofac.Builder;
using Microsoft.AspNetCore.Mvc;

namespace SmartStore.Web.Framework.Filters
{
    /// <summary>
    /// Registers a component as a filter for a controller type or for one of its actions, as Autofac.Mvc5's
    /// <c>AsActionFilterFor</c> and <c>AsResultFilterFor</c> did. Plugins call them in their <c>IDependencyRegistrar</c>:
    /// <code>
    /// builder.RegisterType&lt;MyCheckoutFilter&gt;().AsActionFilterFor&lt;CheckoutController&gt;(x => x.PaymentMethod()).InstancePerLifetimeScope();
    /// builder.RegisterType&lt;MyWidgetFilter&gt;().AsResultFilterFor&lt;ShoppingCartController&gt;(x => x.OffCanvasShoppingCart()).InstancePerLifetimeScope();
    /// builder.RegisterType&lt;MyFilter&gt;().AsActionFilterFor&lt;PublicControllerBase&gt;().InstancePerLifetimeScope();
    /// </code>
    /// The registration is recorded in the component's metadata; <see cref="SmartMvcOptionsSetup"/> reads it from the built container
    /// and adds the filter to the matching controllers and actions through <see cref="ControllerFilterConvention"/>.
    /// The filter runs as every filter interface it implements (ASP.NET Core does not split filters by kind), and it is
    /// resolved from the request services, so use <c>InstancePerLifetimeScope()</c> instead of MVC 5's <c>InstancePerRequest()</c>.
    /// </summary>
    public static class ControllerFilterRegistrationExtensions
    {
        internal const string MetadataKey = "SmartStore.ControllerFilters";

        /// <param name="actionSelector">The action, such as <c>x => x.PaymentMethod()</c>. Omit it for every action of the controller type.</param>
        /// <param name="order">The filter order, as <see cref="IOrderedFilter.Order"/>.</param>
        public static IRegistrationBuilder<object, IConcreteActivatorData, SingleRegistrationStyle> AsActionFilterFor<TController>(
            this IRegistrationBuilder<object, IConcreteActivatorData, SingleRegistrationStyle> registration,
            Expression<Action<TController>> actionSelector = null,
            int order = 0)
            where TController : ControllerBase
        {
            return AsFilterFor(registration, typeof(TController), actionSelector, order);
        }

        /// <inheritdoc cref="AsActionFilterFor{TController}"/>
        public static IRegistrationBuilder<object, IConcreteActivatorData, SingleRegistrationStyle> AsResultFilterFor<TController>(
            this IRegistrationBuilder<object, IConcreteActivatorData, SingleRegistrationStyle> registration,
            Expression<Action<TController>> actionSelector = null,
            int order = 0)
            where TController : ControllerBase
        {
            return AsFilterFor(registration, typeof(TController), actionSelector, order);
        }

        private static IRegistrationBuilder<object, IConcreteActivatorData, SingleRegistrationStyle> AsFilterFor(
            IRegistrationBuilder<object, IConcreteActivatorData, SingleRegistrationStyle> registration,
            Type controllerType,
            LambdaExpression actionSelector,
            int order)
        {
            MethodInfo action = null;
            if (actionSelector != null)
            {
                action = (actionSelector.Body as MethodCallExpression)?.Method
                    ?? throw new ArgumentException("The action selector must call an action method, such as x => x.Index().", nameof(actionSelector));
            }

            // ServiceFilterAttribute resolves the filter by its own type.
            registration.As(registration.ActivatorData.Activator.LimitType);

            var metadata = registration.RegistrationData.Metadata;
            if (!metadata.TryGetValue(MetadataKey, out var targets))
            {
                metadata[MetadataKey] = targets = new List<ControllerFilterTarget>();
            }

            ((List<ControllerFilterTarget>)targets).Add(new ControllerFilterTarget(controllerType, action, order));

            return registration;
        }
    }

    /// <summary>A controller type, and optionally one of its actions, that a registered filter applies to.</summary>
    internal sealed record ControllerFilterTarget(Type ControllerType, MethodInfo Action, int Order);
}
