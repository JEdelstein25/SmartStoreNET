using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Services.Catalog.Modelling;
using SmartStore.Services.Search;
using SmartStore.Services.Search.Modelling;

namespace SmartStore.Web.Framework.Modelling
{
    /// <summary>
    /// Returns SmartStore's model binders: <see cref="CustomPropertiesDictionary"/>, <see cref="ModelBase"/> models
    /// (which get <see cref="ModelBase.BindModel"/> after MVC bound them), and the search and variant query binders from Services.
    /// Insert it into <c>MvcOptions.ModelBinderProviders</c> ahead of the defaults.
    /// </summary>
    public class SmartModelBinderProvider : IModelBinderProvider
    {
        private static readonly Dictionary<Type, Type> _serviceBinders = new Dictionary<Type, Type>
        {
            [typeof(CatalogSearchQuery)] = typeof(CatalogSearchQueryModelBinder),
            [typeof(ForumSearchQuery)] = typeof(ForumSearchQueryModelBinder),
            [typeof(ProductVariantQuery)] = typeof(ProductAttributeQueryModelBinder)
        };

        private readonly ComplexObjectModelBinderProvider _complexProvider = new ComplexObjectModelBinderProvider();

        public IModelBinder GetBinder(ModelBinderProviderContext context)
        {
            Guard.NotNull(context, nameof(context));

            var modelType = context.Metadata.ModelType;

            if (_serviceBinders.TryGetValue(modelType, out var binderType))
            {
                return new RequestServicesModelBinder(binderType);
            }

            if (modelType == typeof(CustomPropertiesDictionary))
            {
                return new CustomPropertiesDictionaryModelBinder();
            }

            if (typeof(ModelBase).IsAssignableFrom(modelType))
            {
                var inner = _complexProvider.GetBinder(context);
                return inner == null ? null : new SmartModelBinder(inner);
            }

            return null;
        }
    }

    /// <summary>
    /// Binds a <see cref="ModelBase"/> with MVC's binder, then lets the model bind anything else through <see cref="ModelBase.BindModel"/>.
    /// </summary>
    public class SmartModelBinder : IModelBinder
    {
        private readonly IModelBinder _inner;

        public SmartModelBinder(IModelBinder inner)
        {
            _inner = inner;
        }

        public async Task BindModelAsync(ModelBindingContext bindingContext)
        {
            await _inner.BindModelAsync(bindingContext);

            if (bindingContext.Result.IsModelSet && bindingContext.Result.Model is ModelBase model)
            {
                model.BindModel(bindingContext);
            }
        }
    }

    /// <summary>
    /// Creates the binder from the request's services for each binding, so binders with request-scoped dependencies work.
    /// </summary>
    internal class RequestServicesModelBinder : IModelBinder
    {
        private readonly Type _binderType;

        public RequestServicesModelBinder(Type binderType)
        {
            _binderType = binderType;
        }

        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            var binder = (IModelBinder)ActivatorUtilities.GetServiceOrCreateInstance(bindingContext.HttpContext.RequestServices, _binderType);
            return binder.BindModelAsync(bindingContext);
        }
    }

    /// <summary>
    /// Binds <c>CustomProperties[key]</c> form, route and query values. Complex values name their type in <c>CustomProperties[key].__Type__</c>,
    /// and that type must be decorated with <see cref="CustomModelPartAttribute"/>.
    /// </summary>
    public class CustomPropertiesDictionaryModelBinder : IModelBinder
    {
        private const string TypeSuffix = ".__Type__";

        public async Task BindModelAsync(ModelBindingContext bindingContext)
        {
            var model = bindingContext.Model as CustomPropertiesDictionary ?? new CustomPropertiesDictionary();
            var prefix = bindingContext.ModelName + "[";
            var keys = GetValueProviderKeys(bindingContext.HttpContext, prefix);

            foreach (var key in keys)
            {
                var keyEnd = key.IndexOf(']', prefix.Length);
                if (keyEnd == -1)
                    continue;

                var keyName = key.Substring(prefix.Length, keyEnd - prefix.Length);
                if (model.ContainsKey(keyName))
                    continue;

                var modelName = key.Substring(0, keyEnd + 1);
                var isComplex = key.Length > modelName.Length;

                if (!isComplex)
                {
                    // A simple value, optionally converted to the type named by __Type__.
                    var valueType = GetValueType(keys, modelName, bindingContext.ValueProvider);
                    var value = bindingContext.ValueProvider.GetValue(key).FirstValue;
                    model[keyName] = valueType == typeof(object) ? value : value.Convert(valueType);
                }
                else if (!key.EndsWith(TypeSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    var valueType = GetValueType(keys, modelName, bindingContext.ValueProvider);
                    if (!valueType.HasAttribute<CustomModelPartAttribute>(false))
                    {
                        throw new SecurityException("For security reasons complex types in '{0}' must be decorated with the '{1}' attribute.".FormatInvariant(
                            typeof(CustomPropertiesDictionary).AssemblyQualifiedNameWithoutVersion(),
                            typeof(CustomModelPartAttribute).AssemblyQualifiedNameWithoutVersion()));
                    }

                    var services = bindingContext.HttpContext.RequestServices;
                    var metadata = services.GetRequiredService<IModelMetadataProvider>().GetMetadataForType(valueType);
                    var binder = services.GetRequiredService<IModelBinderFactory>().CreateBinder(new ModelBinderFactoryContext
                    {
                        Metadata = metadata,
                        CacheToken = metadata
                    });

                    using (bindingContext.EnterNestedScope(metadata, keyName, modelName, null))
                    {
                        await binder.BindModelAsync(bindingContext);
                        if (bindingContext.Result.IsModelSet)
                        {
                            model[keyName] = bindingContext.Result.Model;
                        }
                    }
                }
            }

            bindingContext.Result = ModelBindingResult.Success(model);
        }

        private static List<string> GetValueProviderKeys(HttpContext httpContext, string prefix)
        {
            var request = httpContext.Request;
            var keys = request.Query.Keys.Concat(httpContext.GetRouteData().Values.Keys);

            if (request.HasFormContentType)
            {
                keys = keys.Concat(request.Form.Keys).Concat(request.Form.Files.Select(x => x.Name));
            }

            return keys
                .Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static Type GetValueType(List<string> keys, string modelName, IValueProvider valueProvider)
        {
            var typeKey = modelName + TypeSuffix;
            if (keys.Contains(typeKey, StringComparer.OrdinalIgnoreCase))
            {
                return Type.GetType(valueProvider.GetValue(typeKey).FirstValue, true);
            }

            return typeof(object);
        }
    }
}
