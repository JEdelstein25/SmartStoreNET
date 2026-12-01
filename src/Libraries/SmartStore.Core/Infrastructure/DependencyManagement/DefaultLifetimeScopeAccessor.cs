using System;
using Autofac;
using Microsoft.AspNetCore.Http;
using SmartStore.Utilities;

namespace SmartStore.Core.Infrastructure.DependencyManagement
{
    public class DefaultLifetimeScopeAccessor : ILifetimeScopeAccessor
    {
        class ContextAwareScope : IDisposable
        {
            private readonly Action _disposer;

            public ContextAwareScope(Action disposer)
            {
                _disposer = disposer;
            }

            public void Dispose()
            {
                _disposer?.Invoke();
            }
        }

        private readonly ContextState<ILifetimeScope> _state;
        private readonly ILifetimeScope _rootContainer;
        private readonly IHttpContextAccessor _httpContextAccessor;
        internal static readonly object ScopeTag = "AutofacWebRequest";

        public DefaultLifetimeScopeAccessor(ILifetimeScope rootContainer)
            : this(rootContainer, new HttpContextAccessor())
        {
        }

        public DefaultLifetimeScopeAccessor(ILifetimeScope rootContainer, IHttpContextAccessor httpContextAccessor)
        {
            Guard.NotNull(rootContainer, nameof(rootContainer));
            Guard.NotNull(httpContextAccessor, nameof(httpContextAccessor));

            _rootContainer = rootContainer;
            _httpContextAccessor = httpContextAccessor;
            _state = new ContextState<ILifetimeScope>("CustomLifetimeScopeProvider.WorkScope");
        }

        public ILifetimeScope ApplicationContainer => _rootContainer;

        public IDisposable BeginContextAwareScope()
        {
            // Stack-like behaviour outside of a request:
            // Only the first call returns a disposer, all nested calls to this method are void.
            return GetRequestScope() != null
                ? (IDisposable)ActionDisposable.Empty
                : new ContextAwareScope(
                    _state.GetState() == null
                        ? this.EndLifetimeScope
                        : (Action)null);
        }

        public void EndLifetimeScope()
        {
            // The request scope belongs to ASP.NET Core, which disposes it when the request ends.
            if (GetRequestScope() != null)
            {
                return;
            }

            try
            {
                var scope = _state.GetState();
                if (scope != null)
                {
                    scope.Dispose();
                    _state.RemoveState();
                }
            }
            catch { }
        }

        public ILifetimeScope GetLifetimeScope(Action<ContainerBuilder> configurationAction)
        {
            var scope = GetRequestScope();
            if (scope != null)
            {
                return scope;
            }

            scope = _state.GetState();
            if (scope == null)
            {
                _state.SetState((scope = BeginLifetimeScope(configurationAction)));
            }

            return scope;
        }

        public ILifetimeScope BeginLifetimeScope(Action<ContainerBuilder> configurationAction)
        {
            return (configurationAction == null)
                ? _rootContainer.BeginLifetimeScope(ScopeTag)
                : _rootContainer.BeginLifetimeScope(ScopeTag, configurationAction);
        }

        /// <summary>
        /// Gets the lifetime scope that Autofac.Extensions.DependencyInjection created for the current request,
        /// or <c>null</c> outside of a request.
        /// </summary>
        private ILifetimeScope GetRequestScope()
        {
            var requestServices = _httpContextAccessor.HttpContext?.RequestServices;
            return requestServices?.GetService(typeof(ILifetimeScope)) as ILifetimeScope;
        }
    }
}
