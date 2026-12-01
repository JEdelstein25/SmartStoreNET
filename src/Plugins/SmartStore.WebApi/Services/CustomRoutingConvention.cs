using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.OData.Extensions;
using Microsoft.AspNetCore.OData.Routing;
using Microsoft.AspNetCore.OData.Routing.Conventions;
using Microsoft.AspNetCore.OData.Routing.Template;
using Microsoft.OData.Edm;

namespace SmartStore.WebApi.Services
{
    /// <summary>
    /// Serves URL paths that OData does not route by default, with the actions the plugin's controllers have always used:
    /// <list type="bullet">
    /// <item>~/entityset/key/navigation and ~/entityset/key/navigation/key: Get{Navigation}, Post{Navigation} and Delete{Navigation}
    /// with the parameters key and relatedKey. Post requires the related key; Delete without one removes all assignments.</item>
    /// <item>~/entityset/key/property: GetProperty(key, propertyName) for every structural property.</item>
    /// </list>
    /// Standard OData paths differ: ~/entityset/key/navigation/$ref (OData 4 "reference").
    /// <see href="https://learn.microsoft.com/en-us/odata/webapi-8/fundamentals/routing-overview"/>
    /// </summary>
    public class CustomRoutingConvention : IODataControllerActionConvention
    {
        public const string PropertyNameRouteValue = "propertyName";

        private const string KeyTemplate = "{key}";
        private const string RelatedKeyTemplate = "{relatedKey}";

        private static readonly string[] _navigationMethods = new[] { "Get", "Post", "Delete" };

        /// <summary>
        /// Ahead of the built-in conventions (the first has order 0), as the old convention was inserted first.
        /// </summary>
        public int Order => -100;

        public bool AppliesToController(ODataControllerActionContext context)
        {
            return context.EntitySet != null;
        }

        public bool AppliesToAction(ODataControllerActionContext context)
        {
            var action = context.Action;
            var actionName = action.ActionName;
            var entitySet = context.EntitySet;
            var entityType = entitySet.EntityType;

            if (actionName == "GetProperty")
            {
                if (!HasParameter(action, "key") || !HasParameter(action, PropertyNameRouteValue))
                {
                    return false;
                }

                foreach (var property in entityType.StructuralProperties())
                {
                    var template = new ODataPathTemplate(
                        new EntitySetSegmentTemplate(entitySet),
                        CreateKeySegment(entityType, entitySet, KeyTemplate),
                        new PropertyNameSegmentTemplate(property));

                    action.AddSelector("Get", context.Prefix, context.Model, template, context.Options?.RouteOptions);
                }

                return true;
            }

            var method = _navigationMethods.FirstOrDefault(x => actionName.StartsWith(x, StringComparison.Ordinal));
            if (method == null || !HasParameter(action, "key"))
            {
                return false;
            }

            var navProperty = entityType.NavigationProperties().FirstOrDefault(x => x.Name == actionName.Substring(method.Length));
            if (navProperty == null)
            {
                return false;
            }

            var navSource = entitySet.FindNavigationTarget(navProperty);
            var segments = new List<ODataSegmentTemplate>
            {
                new EntitySetSegmentTemplate(entitySet),
                CreateKeySegment(entityType, entitySet, KeyTemplate),
                new NavigationSegmentTemplate(navProperty, navSource)
            };

            // The related key is mandatory for Post.
            if (method != "Post")
            {
                action.AddSelector(method, context.Prefix, context.Model, new ODataPathTemplate(segments), context.Options?.RouteOptions);
            }

            if (navProperty.TargetMultiplicity() == EdmMultiplicity.Many && navSource is IEdmEntitySet)
            {
                var relatedType = navProperty.ToEntityType();
                segments.Add(CreateKeySegment(relatedType, navSource, RelatedKeyTemplate));
                action.AddSelector(method, context.Prefix, context.Model, new ODataPathTemplate(segments), context.Options?.RouteOptions);
            }

            return true;
        }

        private static bool HasParameter(Microsoft.AspNetCore.Mvc.ApplicationModels.ActionModel action, string name)
        {
            return action.Parameters.Any(x => x.ParameterName.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        private static KeySegmentTemplate CreateKeySegment(IEdmEntityType entityType, IEdmNavigationSource navigationSource, string template)
        {
            var keys = entityType.Key().ToDictionary(x => x.Name, x => template);
            return new KeySegmentTemplate(keys, entityType, navigationSource);
        }

        /// <summary>
        /// A property segment that also passes the property's name to the action as <see cref="PropertyNameRouteValue"/>.
        /// </summary>
        private class PropertyNameSegmentTemplate : ODataSegmentTemplate
        {
            private readonly PropertySegmentTemplate _inner;
            private readonly string _propertyName;

            public PropertyNameSegmentTemplate(IEdmStructuralProperty property)
            {
                _inner = new PropertySegmentTemplate(property);
                _propertyName = property.Name;
            }

            public override IEnumerable<string> GetTemplates(ODataRouteOptions options)
            {
                return _inner.GetTemplates(options);
            }

            public override bool TryTranslate(ODataTemplateTranslateContext context)
            {
                if (!_inner.TryTranslate(context))
                {
                    return false;
                }

                context.UpdatedValues[PropertyNameRouteValue] = _propertyName;
                return true;
            }
        }
    }
}
