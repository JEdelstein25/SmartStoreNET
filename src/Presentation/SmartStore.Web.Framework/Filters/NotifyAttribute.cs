using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Logging;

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

            if (filterContext.HttpContext.Request.IsAjaxRequest())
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

        private void Persist(IDictionary<string, object> bag, IEnumerable<NotifyEntry> source)
        {
            if (!source.Any())
                return;

            var existing = (bag.TryGetValue(NotificationsKey, out var value) ? value : null) as HashSet<NotifyEntry> ?? new HashSet<NotifyEntry>();

            source.Each(x =>
            {
                if (x.Message.Text.HasValue())
                    existing.Add(x);
            });

            bag[NotificationsKey] = TrimSet(existing);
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
