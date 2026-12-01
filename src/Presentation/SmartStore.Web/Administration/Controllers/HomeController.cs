using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.ServiceModel.Syndication;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Admin.Models.Common;
using SmartStore.Core;
using SmartStore.Core.Domain.Common;
using SmartStore.Services;
using SmartStore.Services.Common;
using SmartStore.Web.Framework;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Security;

namespace SmartStore.Admin.Controllers
{
    [AdminAuthorize]
    public class HomeController : AdminControllerBase
    {
        #region Fields

        private readonly ICommonServices _services;
        private readonly CommonSettings _commonSettings;
        private readonly Lazy<IUserAgent> _userAgent;
        private readonly IHttpClientFactory _httpClientFactory;

        #endregion

        #region Ctor

        public HomeController(
            ICommonServices services,
            CommonSettings commonSettings,
            Lazy<IUserAgent> userAgent,
            IHttpClientFactory httpClientFactory)
        {
            _commonSettings = commonSettings;
            _services = services;
            _userAgent = userAgent;
            _httpClientFactory = httpClientFactory;
        }

        #endregion

        #region Methods

        public ActionResult Index()
        {
            return View();
        }

        public ActionResult About()
        {
            return View();
        }

        public ActionResult UaTester(string ua = null)
        {
            if (ua.HasValue())
            {
                _userAgent.Value.RawValue = ua;
            }
            return View(_userAgent.Value);
        }

        // Child action.
        public async Task<ActionResult> SmartStoreNews()
        {
            try
            {
                string feedUrl = string.Format("https://www.smartstore.com/NewsRSS.aspx?Version={0}&Localhost={1}&HideAdvertisements={2}&StoreURL={3}",
                    SmartStoreVersion.CurrentVersion,
                    Request.IsLocal(),
                    _commonSettings.HideAdvertisementsOnAdminArea,
                    _services.StoreContext.CurrentStore.Url);

                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(5);

                using (var stream = await client.GetStreamAsync(feedUrl))
                using (var reader = XmlReader.Create(stream))
                {
                    var rssData = SyndicationFeed.Load(reader);
                    return PartialView(rssData);
                }
            }
            catch (Exception)
            {
                return Content("");
            }
        }

        // Child action.
        public async Task<ActionResult> MarketplaceFeed()
        {
            var watch = new Stopwatch();
            watch.Start();

            var result = await _services.Cache.GetAsync("admin:marketplacefeed", async () =>
            {
                try
                {
                    string url = "http://community.smartstore.com/index.php?/rss/downloads/";

                    var client = _httpClientFactory.CreateClient();
                    client.Timeout = TimeSpan.FromSeconds(3);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("Smartstore {0}".FormatInvariant(SmartStoreVersion.CurrentFullVersion));

                    using (var stream = await client.GetStreamAsync(url))
                    using (var reader = XmlReader.Create(stream))
                    {
                        var feed = SyndicationFeed.Load(reader);
                        var model = new List<FeedItemModel>();
                        foreach (var item in feed.Items)
                        {
                            if (!item.Id.EndsWith("error=1", StringComparison.OrdinalIgnoreCase))
                            {
                                var modelItem = new FeedItemModel();
                                modelItem.Title = item.Title.Text;
                                modelItem.Summary = item.Summary.Text.RemoveHtml().Truncate(150, "...");
                                modelItem.PublishDate = item.PublishDate.LocalDateTime.RelativeFormat();

                                var link = item.Links.FirstOrDefault();
                                if (link != null)
                                {
                                    modelItem.Link = link.Uri.ToString();
                                }

                                model.Add(modelItem);
                            }
                        }

                        return model;
                    }
                }
                catch (Exception ex)
                {
                    return new List<FeedItemModel> { new FeedItemModel { IsError = true, Summary = ex.Message } };
                }
            }, TimeSpan.FromHours(12));

            if (result.Any() && result.First().IsError)
            {
                ModelState.AddModelError("", result.First().Summary);
            }

            watch.Stop();
            Debug.WriteLine("MarketplaceFeed >>> " + watch.ElapsedMilliseconds);

            return PartialView(result);
        }

        [HttpPost]
        public ActionResult SmartStoreNewsHideAdv()
        {
            _commonSettings.HideAdvertisementsOnAdminArea = !_commonSettings.HideAdvertisementsOnAdminArea;
            _services.Settings.SaveSetting(_commonSettings);
            return Content("Setting changed");
        }

        #endregion
    }
}
