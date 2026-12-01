using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Configuration;
using SmartStore.Services;

namespace SmartStore.Web.Framework.Settings
{
    /// <summary>
    /// Loads the action's <see cref="ISettings"/> parameters for the active store scope, and marks the settings
    /// that the store overrides in the view's <see cref="StoreDependingSettingData"/>.
    /// </summary>
    /// <remarks>
    /// MVC creates one copy of the attribute per request (<see cref="IFilterFactory"/>), so the fields hold that request's state.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public class LoadSettingAttribute : Attribute, IActionFilter, IFilterFactory, IOrderedFilter
    {
        public sealed class SettingParam
        {
            public ISettings Instance { get; set; }
            public ParameterDescriptor Parameter { get; set; }
        }

        protected int _storeId;
        protected SettingParam[] _settingParams;

        public LoadSettingAttribute()
            : this(true)
        {
        }

        public LoadSettingAttribute(bool updateParameterFromStore)
        {
            UpdateParameterFromStore = updateParameterFromStore;
        }

        public bool UpdateParameterFromStore { get; set; }
        public bool IsRootedModel { get; set; }
        public int Order { get; set; }
        public ICommonServices Services { get; set; }

        bool IFilterFactory.IsReusable => false;

        IFilterMetadata IFilterFactory.CreateInstance(IServiceProvider serviceProvider)
        {
            var filter = (LoadSettingAttribute)MemberwiseClone();
            filter.Services = serviceProvider.GetRequiredService<ICommonServices>();
            return filter;
        }

        public virtual void OnActionExecuting(ActionExecutingContext filterContext)
        {
            // Get the current configured store id
            _storeId = StoreDependingSettingHelper.GetActiveStoreScopeConfiguration(Services.StoreService, Services.WorkContext);
            Func<ParameterDescriptor, bool> predicate = (x) => new[] { "storescope", "storeid" }.Contains(x.Name, StringComparer.OrdinalIgnoreCase);
            var storeScopeParam = FindActionParameters<int>(filterContext.ActionDescriptor, false, false, predicate).FirstOrDefault();
            if (storeScopeParam != null)
            {
                // We found an action param named storeScope with type int. Assign our storeId to it.
                filterContext.ActionArguments[storeScopeParam.Name] = _storeId;
            }

            // Find the required ISettings concrete types in the action's parameters
            _settingParams = FindActionParameters<ISettings>(filterContext.ActionDescriptor)
                .Select(x =>
                {
                    // Load settings for the settings type obtained with FindActionParameters<ISettings>()
                    var settings = UpdateParameterFromStore
                        ? Services.Settings.LoadSetting(x.ParameterType, _storeId)
                        : filterContext.ActionArguments.TryGetValue(x.Name, out var arg) ? arg as ISettings : null;

                    if (settings == null)
                    {
                        throw new InvalidOperationException($"Could not load settings for type '{x.ParameterType.FullName}'.");
                    }

                    // Replace settings from action parameters with our loaded settings
                    if (UpdateParameterFromStore)
                    {
                        filterContext.ActionArguments[x.Name] = settings;
                    }

                    return new SettingParam
                    {
                        Instance = settings,
                        Parameter = x
                    };
                })
                .ToArray();
        }

        public virtual void OnActionExecuted(ActionExecutedContext filterContext)
        {
            var (model, viewData) = filterContext.Result switch
            {
                ViewResult x => (x.Model, x.ViewData),
                PartialViewResult x => (x.Model, x.ViewData),
                _ => (null, null)
            };

            if (model == null)
            {
                // Nothing to override. E.g. insufficient permission.
                return;
            }

            var modelType = model.GetType();
            var settingsHelper = new StoreDependingSettingHelper(viewData);
            if (IsRootedModel)
            {
                settingsHelper.CreateViewDataObject(_storeId);
            }

            foreach (var param in _settingParams)
            {
                var settingInstance = param.Instance;
                var modelInstance = model;

                if (IsRootedModel)
                {
                    modelInstance = modelType.GetProperty(settingInstance.GetType().Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)?.GetValue(model);
                    if (modelInstance == null)
                    {
                        continue;
                    }
                }

                settingsHelper.GetOverrideKeys(settingInstance, modelInstance, _storeId, Services.Settings, !IsRootedModel);
            }
        }

        protected IEnumerable<ParameterDescriptor> FindActionParameters<T>(
            ActionDescriptor actionDescriptor,
            bool requireDefaultConstructor = true,
            bool throwIfNotFound = true,
            Func<ParameterDescriptor, bool> predicate = null)
        {
            Guard.NotNull(actionDescriptor, nameof(actionDescriptor));

            var t = typeof(T);

            var query = actionDescriptor.Parameters
                .Where(x => t.IsAssignableFrom(x.ParameterType));

            if (predicate != null)
            {
                query = query.Where(predicate);
            }

            if (throwIfNotFound && !query.Any())
            {
                throw new InvalidOperationException(
                    $"A controller action method with a '{this.GetType().Name}' attribute requires an action parameter of type '{t.Name}' in order to execute properly.");
            }

            if (requireDefaultConstructor)
            {
                foreach (var param in query)
                {
                    if (!param.ParameterType.HasDefaultConstructor())
                    {
                        throw new InvalidOperationException($"The parameter '{param.Name}' must have a default parameterless constructor.");
                    }
                }
            }

            return query;
        }
    }
}
