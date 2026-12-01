using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using SmartStore.Collections;

namespace SmartStore.Web.Framework
{
    public enum ZoneInjectMode
    {
        Append,
        Prepend,
        Replace
    }

    public static class HtmlZoneExtensions
    {
        private class DocumentZone : IDisposable
        {
            internal const string ItemsKey = "DocumentTail.Snippets";
            private const string UniqueKeysKey = "DocumentTail.UniqueKeys";

            private readonly ViewContext _viewContext;
            private readonly TextWriter _originalViewContextWriter;
            private readonly StringWriter _writer;
            private readonly string _targetZone;
            private readonly ZoneInjectMode _injectMode;
            private readonly bool _isVoid;

            public DocumentZone(IHtmlHelper html, string targetZone, ZoneInjectMode injectMode, string key)
            {
                Guard.NotEmpty(targetZone, nameof(targetZone));

                _viewContext = html.ViewContext;
                _originalViewContextWriter = _viewContext.Writer;

                // Razor pages write to ViewContext.Writer, so swapping it captures the zone content
                // (MVC 5 needed WebViewPage.OutputStack for this).
                _writer = new StringWriter();
                _viewContext.Writer = _writer;

                _targetZone = targetZone;
                _injectMode = injectMode;

                if (key.HasValue())
                {
                    var httpContext = _viewContext.HttpContext;
                    if (HasUniqueKey(httpContext, key))
                    {
                        _isVoid = true;
                    }
                    else
                    {
                        GetUniqueKeys(httpContext).Add(key);
                    }
                }

                if (_viewContext.HttpContext.Request.IsAjaxRequest())
                {
                    _isVoid = true;
                }
            }

            public static IEnumerable<string> GetZoneContent(HttpContext httpContext, string zone)
            {
                Guard.NotEmpty(zone, nameof(zone));

                var storage = httpContext?.GetItem<Multimap<string, string>>(ItemsKey, forceCreation: false);
                return storage?[zone];
            }

            public static bool HasUniqueKey(HttpContext httpContext, string key)
            {
                Guard.NotEmpty(key, nameof(key));

                var uniqueKeys = httpContext?.GetItem<HashSet<string>>(UniqueKeysKey, forceCreation: false);
                return uniqueKeys != null && uniqueKeys.Contains(key);
            }

            private static HashSet<string> GetUniqueKeys(HttpContext httpContext)
                => httpContext?.GetItem<HashSet<string>>(UniqueKeysKey, () => new HashSet<string>(StringComparer.OrdinalIgnoreCase), true);

            private Multimap<string, string> GetStorage()
            {
                return _viewContext.HttpContext?.GetItem<Multimap<string, string>>(ItemsKey, () => new Multimap<string, string>(StringComparer.OrdinalIgnoreCase));
            }

            public void Dispose()
            {
                _viewContext.Writer = _originalViewContextWriter;

                var storage = GetStorage();
                if (storage == null)
                    return;

                var content = _isVoid ? string.Empty : _writer.ToString();

                if (_injectMode == ZoneInjectMode.Append)
                {
                    storage[_targetZone].Add(content);
                }
                else if (_injectMode == ZoneInjectMode.Prepend)
                {
                    var list = new List<string>(storage[_targetZone]);
                    list.Insert(0, content);
                    storage.RemoveAll(_targetZone);
                    storage[_targetZone].AddRange(list);
                }
                else // Replace
                {
                    storage.RemoveAll(_targetZone);
                    storage[_targetZone].Add(content);
                }
            }
        }

        public static IDisposable BeginZoneContent(this IHtmlHelper helper,
            string targetZone,
            ZoneInjectMode injectMode = ZoneInjectMode.Append,
            string key = null)
        {
            return new DocumentZone(helper, targetZone, injectMode, key);
        }

        public static void RenderZone(this IHtmlHelper helper, string zone)
        {
            var snippets = DocumentZone.GetZoneContent(helper.ViewContext.HttpContext, zone);
            if (snippets == null)
            {
                return;
            }

            foreach (var snippet in snippets)
            {
                helper.ViewContext.Writer.WriteLine(snippet);
            }
        }
    }
}
