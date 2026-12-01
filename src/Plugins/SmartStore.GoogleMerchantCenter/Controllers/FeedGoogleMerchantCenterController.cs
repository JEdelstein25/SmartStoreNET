using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SmartStore.Core;
using SmartStore.Core.Domain.Common;
using SmartStore.GoogleMerchantCenter.Models;
using SmartStore.GoogleMerchantCenter.Providers;
using SmartStore.GoogleMerchantCenter.Services;
using SmartStore.Services.DataExchange.Export;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.UI;

namespace SmartStore.GoogleMerchantCenter.Controllers
{
    [Area("SmartStore.GoogleMerchantCenter")]
    [AdminAuthorize]
    public class FeedGoogleMerchantCenterController : PluginControllerBase
    {
        private readonly IGoogleFeedService _googleFeedService;
        private readonly Lazy<AdminAreaSettings> _adminAreaSettings;
        private readonly Lazy<IExportProfileService> _exportService;

        public FeedGoogleMerchantCenterController(
            IGoogleFeedService googleFeedService,
            Lazy<AdminAreaSettings> adminAreaSettings,
            Lazy<IExportProfileService> exportService)
        {
            _googleFeedService = googleFeedService;
            _adminAreaSettings = adminAreaSettings;
            _exportService = exportService;
        }

        public IActionResult ProductEditTab(int productId)
        {
            var culture = CultureInfo.InvariantCulture;
            var model = new GoogleProductModel { ProductId = productId };
            var entity = _googleFeedService.GetGoogleProductRecord(productId);
            string notSpecified = T("Common.Unspecified");

            if (entity != null)
            {
                model.Taxonomy = entity.Taxonomy;
                model.Gender = entity.Gender;
                model.AgeGroup = entity.AgeGroup;
                model.IsAdult = entity.IsAdult;
                model.Color = entity.Color;
                model.Size = entity.Size;
                model.Material = entity.Material;
                model.Pattern = entity.Pattern;
                model.Export2 = entity.Export;
                model.Multipack2 = entity.Multipack;
                model.IsBundle = entity.IsBundle;
                model.EnergyEfficiencyClass = entity.EnergyEfficiencyClass;
                model.CustomLabel0 = entity.CustomLabel0;
                model.CustomLabel1 = entity.CustomLabel1;
                model.CustomLabel2 = entity.CustomLabel2;
                model.CustomLabel3 = entity.CustomLabel3;
                model.CustomLabel4 = entity.CustomLabel4;
            }
            else
            {
                model.Export2 = true;
            }

            ViewBag.DefaultCategory = "";
            ViewBag.DefaultColor = "";
            ViewBag.DefaultSize = "";
            ViewBag.DefaultMaterial = "";
            ViewBag.DefaultPattern = "";
            ViewBag.DefaultGender = notSpecified;
            ViewBag.DefaultAgeGroup = notSpecified;
            ViewBag.DefaultIsAdult = "";
            ViewBag.DefaultMultipack2 = "";
            ViewBag.DefaultIsBundle = "";
            ViewBag.DefaultEnergyEfficiencyClass = notSpecified;
            ViewBag.DefaultCustomLabel = "";
            ViewBag.LanguageSeoCode = Services.WorkContext.WorkingLanguage.UniqueSeoCode.EmptyNull().ToLower();

            // We do not have export profile context here, so we simply use the first profile.
            var profile = _exportService.Value.GetExportProfilesBySystemName(GmcXmlExportProvider.SystemName).FirstOrDefault();
            if (profile != null)
            {
                var config = XmlHelper.Deserialize(profile.ProviderConfigData, typeof(ProfileConfigurationModel)) as ProfileConfigurationModel;
                if (config != null)
                {
                    ViewBag.DefaultCategory = config.DefaultGoogleCategory;
                    ViewBag.DefaultColor = config.Color;
                    ViewBag.DefaultSize = config.Size;
                    ViewBag.DefaultMaterial = config.Material;
                    ViewBag.DefaultPattern = config.Pattern;

                    if (config.Gender.HasValue() && config.Gender != GmcXmlExportProvider.Unspecified)
                    {
                        ViewBag.DefaultGender = T("Plugins.Feed.Froogle.Gender" + culture.TextInfo.ToTitleCase(config.Gender));
                    }

                    if (config.AgeGroup.HasValue() && config.AgeGroup != GmcXmlExportProvider.Unspecified)
                    {
                        ViewBag.DefaultAgeGroup = T("Plugins.Feed.Froogle.AgeGroup" + culture.TextInfo.ToTitleCase(config.AgeGroup));
                    }
                }
            }

            ViewBag.AvailableCategories = model.Taxonomy.HasValue()
                ? new List<SelectListItem> { new SelectListItem { Text = model.Taxonomy, Value = model.Taxonomy, Selected = true } }
                : new List<SelectListItem>();

            ViewBag.AvailableGenders = new List<SelectListItem>
            {
                new SelectListItem { Value = "male", Text = T("Plugins.Feed.Froogle.GenderMale") },
                new SelectListItem { Value = "female", Text = T("Plugins.Feed.Froogle.GenderFemale") },
                new SelectListItem { Value = "unisex", Text = T("Plugins.Feed.Froogle.GenderUnisex") }
            };

            ViewBag.AvailableAgeGroups = new List<SelectListItem>
            {
                new SelectListItem { Value = "adult", Text = T("Plugins.Feed.Froogle.AgeGroupAdult") },
                new SelectListItem { Value = "kids", Text = T("Plugins.Feed.Froogle.AgeGroupKids") },
            };

            ViewBag.AvailableEnergyEfficiencyClasses = T("Plugins.Feed.Froogle.EnergyEfficiencyClasses").Text
                .SplitSafe(",")
                .Select(x => new SelectListItem { Value = x, Text = x })
                .ToList();

            // Product edit posts the tab's fields as CustomProperties[GMC].*, which ModelBoundEvent hands to Events.
            ViewData.TemplateInfo.HtmlFieldPrefix = "CustomProperties[GMC]";
            return PartialView(model);
        }

        public IActionResult Configure()
        {
            var model = new FeedGoogleMerchantCenterModel();

            model.GridPageSize = _adminAreaSettings.Value.GridPageSize;
            model.LanguageSeoCode = Services.WorkContext.WorkingLanguage.UniqueSeoCode.EmptyNull().ToLower();
            model.EnergyEfficiencyClasses = T("Plugins.Feed.Froogle.EnergyEfficiencyClasses").Text.SplitSafe(",");

            return View(model);
        }

        [HttpPost]
        public IActionResult GoogleProductList(GridCommand command, string searchProductName, string touched)
        {
            // GridCommand.Page is 1-based, GetGridProducts takes a 0-based page index.
            var products = _googleFeedService.GetGridProducts(Math.Max(command.Page - 1, 0), command.PageSize, searchProductName, touched);

            return Json(new GridModel<GoogleProductModel>(products, products.TotalCount));
        }

        [HttpPost]
        public IActionResult GoogleProductEdit(int pk, string name, string value)
        {
            _googleFeedService.Upsert(pk, name, value);

            return new EmptyResult();
        }

        public IActionResult GetGoogleCategories(string search, int? page)
        {
            page = page ?? 1;
            const int take = 100;
            var skip = (page.Value - 1) * take;
            var categories = _googleFeedService.GetTaxonomyList(search);
            var hasMoreItems = (page.Value * take) < categories.Count;
            //$"{skip}\\{categories.Length} {hasMoreItems}: {search.NaIfEmpty()}".Dump();

            var items = categories.Select(x => new
            {
                id = x,
                text = x
            })
                .Skip(skip)
                .Take(take)
                .ToList();

            return Json(new
            {
                hasMoreItems,
                results = items
            });
        }
    }
}
