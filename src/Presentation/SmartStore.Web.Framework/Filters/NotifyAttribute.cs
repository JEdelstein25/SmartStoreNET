using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Localization;
using SmartStore.Core.Logging;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Filters
{
    public class NotifyAttribute : ResultFilterAttribute
    {
        public const string NotificationsKey = "sm.notifications.all";

        public override void OnResultExecuting(ResultExecutingContext filterContext)
        {
            var notifier = filterContext.HttpContext.RequestServices.GetService<INotifier>();
            if (notifier == null || notifier.Entries.Count == 0)
                return;

            if (!filterContext.IsChildAction() && filterContext.HttpContext.Request.IsAjaxRequest())
            {
                HandleAjaxRequest(notifier.Entries.FirstOrDefault(), filterContext.HttpContext.Response);
                return;
            }

            if (filterContext.Controller is Controller controller)
            {
                Persist(controller.ViewData, notifier.Entries.Where(x => x.Durable == false));
                Persist(controller.TempData, notifier.Entries.Where(x => x.Durable == true));
            }

            notifier.Entries.Clear();
        }

        /// <summary>
        /// Reads the notifications <see cref="NotifyAttribute"/> stored in a view data or TempData bag.
        /// They are stored as a JSON string, because ASP.NET Core's TempData providers serialize only simple types.
        /// </summary>
        public static IEnumerable<NotifyEntry> GetNotifications(IDictionary<string, object> bag)
        {
            if (bag == null || !bag.TryGetValue(NotificationsKey, out var value) || value is not string json)
                return Enumerable.Empty<NotifyEntry>();

            return JsonSerializer.Deserialize<StoredEntry[]>(json)
                .Select(x => new NotifyEntry { Type = x.Type, Message = new LocalizedString(x.Message), Durable = x.Durable });
        }

        private void Persist(IDictionary<string, object> bag, IEnumerable<NotifyEntry> source)
        {
            if (!source.Any())
                return;

            var existing = new HashSet<NotifyEntry>(GetNotifications(bag));

            source.Each(x =>
            {
                if (x.Message.Text.HasValue())
                    existing.Add(x);
            });

            var stored = TrimSet(existing).Select(x => new StoredEntry { Type = x.Type, Message = x.Message.Text, Durable = x.Durable });
            bag[NotificationsKey] = JsonSerializer.Serialize(stored);
        }

        private class StoredEntry
        {
            public NotifyType Type { get; set; }
            public string Message { get; set; }
            public bool Durable { get; set; }
        }

        private void HandleAjaxRequest(NotifyEntry entry, HttpResponse response)
        {
            if (entry == null)
                return;

            response.Headers.Append("X-Message-Type", entry.Type.ToString().ToLower());
            response.Headers.Append("X-Message", entry.Message.Text);
        }

        private HashSet<NotifyEntry> TrimSet(HashSet<NotifyEntry> entries)
        {
            if (entries.Count <= 20)
            {
                return entries;
            }

            return new HashSet<NotifyEntry>(entries.Skip(entries.Count - 20));
        }
    }

}
