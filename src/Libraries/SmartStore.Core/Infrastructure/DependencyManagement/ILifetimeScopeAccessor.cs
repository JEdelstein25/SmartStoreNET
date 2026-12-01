using System;
using Autofac;

namespace SmartStore.Core.Infrastructure.DependencyManagement
{
    public interface ILifetimeScopeAccessor
    {
        /// <summary>
        /// Gets the global, application-wide container.
        /// </summary>
        ILifetimeScope ApplicationContainer { get; }

        /// <summary>
        /// Ends the current lifetime scope.
        /// </summary>
        void EndLifetimeScope();

        /// <summary>
        ///		Gets a nested lifetime scope that services can be resolved from
        /// </summary>
        /// <param name="configurationAction">A configuration action that will execute during lifetime scope creation.</param>
        /// <returns>
        ///		A new or existing nested lifetime scope.
        ///	</returns>
        ILifetimeScope GetLifetimeScope(Action<ContainerBuilder> configurationAction);

        /// <summary>
        ///		Either creates a new lifetime scope when there is no current HTTP request,
        ///		OR returns the current request's lifetime scope.
        /// </summary>
        /// <returns>
        ///		A disposable object which does nothing when internal lifetime scope is bound to the http context,
        ///		OR ends the lifetime scope otherwise.
        /// </returns>
        /// <remarks>
        ///		This method is intended for usage in background threads or tasks. The current HttpContext flows into tasks
        ///		started during a request. In this case it may not be desirable to create a new scope, but use the existing, request bound scope instead.
        /// </remarks>
        IDisposable BeginContextAwareScope();

        /// <summary>
        ///		Creates a nested lifetime scope that services can be resolved from
        /// </summary>
        /// <param name="configurationAction">A configuration action that will execute during lifetime scope creation.</param>
        /// <returns>
        ///		A new nested lifetime scope.
        ///	</returns>
        ILifetimeScope BeginLifetimeScope(Action<ContainerBuilder> configurationAction);
    }
}
