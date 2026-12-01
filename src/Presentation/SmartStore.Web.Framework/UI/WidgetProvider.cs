using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json.Linq;
using SmartStore.Collections;
using SmartStore.Core;
using SmartStore.Core.IO;

namespace SmartStore.Web.Framework.UI
{
    public class WidgetProvider : IWidgetProvider
    {
        private const string WidgetZonesFileName = "widgetzones.json";
        private const string WidgetZonesCacheKey = "sm:widgetzones.json";

        private readonly IApplicationEnvironment _env;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IMemoryCache _memoryCache;

        private Multimap<string, WidgetInfo> _zoneWidgetsMap;
        private Multimap<Regex, WidgetInfo> _zoneExpressionWidgetsMap;

        public WidgetProvider(IApplicationEnvironment env, IHttpContextAccessor httpContextAccessor, IMemoryCache memoryCache)
        {
            _env = env;
            _httpContextAccessor = httpContextAccessor;
            _memoryCache = memoryCache;
        }

        private bool WidgetsDisabled => _httpContextAccessor.HttpContext?.Request.Query.ContainsKey("nowidgets") == true;

        public void RegisterAction(string[] widgetZones, string actionName, string controllerName, RouteValueDictionary routeValues, int order = 0)
        {
            Guard.NotEmpty(actionName, nameof(actionName));
            Guard.NotEmpty(controllerName, nameof(controllerName));

            RegisterWidget(widgetZones, new WidgetRouteInfo
            {
                ActionName = actionName,
                ControllerName = controllerName,
                RouteValues = new RouteValueDictionary(routeValues ?? new RouteValueDictionary()),
                Order = order
            });
        }

        public void RegisterAction(Regex widgetZoneExpression, string actionName, string controllerName, RouteValueDictionary routeValues, int order = 0)
        {
            Guard.NotEmpty(actionName, nameof(actionName));
            Guard.NotEmpty(controllerName, nameof(controllerName));

            RegisterWidget(widgetZoneExpression, new WidgetRouteInfo
            {
                ActionName = actionName,
                ControllerName = controllerName,
                RouteValues = routeValues ?? new RouteValueDictionary(),
                Order = order
            });
        }

        public void RegisterWidget(string[] widgetZones, WidgetInfo widget)
        {
            Guard.NotNull(widgetZones, nameof(widgetZones));
            Guard.NotNull(widget, nameof(widget));

            if (WidgetsDisabled)
            {
                return;
            }

            if (_zoneWidgetsMap == null)
            {
                _zoneWidgetsMap = new Multimap<string, WidgetInfo>(StringComparer.OrdinalIgnoreCase);
            }

            foreach (var zone in widgetZones)
            {
                if (zone.HasValue())
                {
                    _zoneWidgetsMap.Add(zone, widget);
                }
            }
        }

        public void RegisterWidget(Regex widgetZoneExpression, WidgetInfo widget)
        {
            Guard.NotNull(widgetZoneExpression, nameof(widgetZoneExpression));
            Guard.NotNull(widget, nameof(widget));

            if (WidgetsDisabled)
            {
                return;
            }

            if (_zoneExpressionWidgetsMap == null)
            {
                _zoneExpressionWidgetsMap = new Multimap<Regex, WidgetInfo>();
            }

            _zoneExpressionWidgetsMap.Add(widgetZoneExpression, widget);
        }

        public IEnumerable<WidgetInfo> GetWidgets(string widgetZone)
        {
            if (widgetZone.IsEmpty())
                return null;

            var result = new List<WidgetInfo>();

            if (_zoneWidgetsMap != null && _zoneWidgetsMap.ContainsKey(widgetZone))
            {
                result.AddRange(_zoneWidgetsMap[widgetZone]);
            }

            if (_zoneExpressionWidgetsMap != null)
            {
                foreach (var entry in _zoneExpressionWidgetsMap)
                {
                    var rg = entry.Key;
                    if (rg.IsMatch(widgetZone))
                    {
                        foreach (var widget in entry.Value)
                        {
                            // Each zone gets its own route values, which the action may change.
                            result.Add(widget is WidgetRouteInfo routeInfo
                                ? new WidgetRouteInfo
                                {
                                    ActionName = routeInfo.ActionName,
                                    ControllerName = routeInfo.ControllerName,
                                    Order = routeInfo.Order,
                                    RouteValues = new RouteValueDictionary(routeInfo.RouteValues)
                                }
                                : widget);
                        }
                    }
                }
            }

            if (result.Count == 0)
                return null;

            return result;
        }

        public dynamic GetAllKnownWidgetZones()
        {
            var json = _memoryCache.GetOrCreate(WidgetZonesCacheKey, entry =>
            {
                var folder = _env.AppDataFolder;
                var virtualPath = folder.GetVirtualPath(WidgetZonesFileName);

                // Reload when the file is created, changed or deleted.
                entry.AddExpirationToken(folder.VirtualPathProvider.GetChangeToken(virtualPath));

                var content = folder.FileExists(WidgetZonesFileName) ? folder.ReadFile(WidgetZonesFileName) : null;
                if (content.HasValue())
                {
                    try
                    {
                        JObject.Parse(content);
                        return content;
                    }
                    catch
                    {
                        // Json is invalid. Don't parse again until the file changes.
                    }
                }

                return string.Empty;
            });

            return json.HasValue() ? JObject.Parse(json) : null;
        }
    }
}
