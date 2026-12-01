using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Localization;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.GoogleMerchantCenter.Data;
using SmartStore.GoogleMerchantCenter.Domain;
using SmartStore.GoogleMerchantCenter.Models;
using SmartStore.Services;

namespace SmartStore.GoogleMerchantCenter.Services
{
    public partial class GoogleFeedService : IGoogleFeedService
    {
        private const string _googleNamespace = "http://base.google.com/ns/1.0";

        private readonly IRepository<GoogleProductRecord> _gpRepository;
        private readonly GoogleProductObjectContext _context;
        private readonly ICommonServices _services;
        private readonly IPluginFinder _pluginFinder;
        private readonly ILogger _logger;

        public GoogleFeedService(
            IRepository<GoogleProductRecord> gpRepository,
            GoogleProductObjectContext context,
            ICommonServices services,
            IPluginFinder pluginFinder,
            ILogger logger)
        {
            _gpRepository = gpRepository;
            _context = context;
            _services = services;
            _pluginFinder = pluginFinder;
            _logger = logger;

            T = NullLocalizer.Instance;
        }

        public Localizer T { get; set; }

        public GoogleProductRecord GetGoogleProductRecord(int productId)
        {
            if (productId == 0)
                return null;

            var query =
                from gp in _gpRepository.Table
                where gp.ProductId == productId
                select gp;

            var record = query.FirstOrDefault();
            return record;
        }

        public List<GoogleProductRecord> GetGoogleProductRecords(int[] productIds)
        {
            if (productIds == null || productIds.Length == 0)
                return new List<GoogleProductRecord>();

            var lst = _gpRepository.TableUntracked.Where(x => productIds.Contains(x.ProductId)).ToList();
            return lst;
        }

        public void InsertGoogleProductRecord(GoogleProductRecord record)
        {
            if (record == null)
                throw new ArgumentNullException("googleProductRecord");

            _gpRepository.Insert(record);
        }

        public void UpdateGoogleProductRecord(GoogleProductRecord record)
        {
            if (record == null)
                throw new ArgumentNullException("record");

            _gpRepository.Update(record);
        }

        public void DeleteGoogleProductRecord(GoogleProductRecord record)
        {
            if (record == null)
                throw new ArgumentNullException("record");

            _gpRepository.Delete(record);
        }

        public void Upsert(int pk, string name, string value)
        {
            if (pk == 0 || name.IsEmpty())
                return;

            var product = GetGoogleProductRecord(pk);
            var insert = (product == null);
            var utcNow = DateTime.UtcNow;

            if (product == null)
            {
                product = new GoogleProductRecord
                {
                    ProductId = pk,
                    CreatedOnUtc = utcNow
                };
            }

            switch (name)
            {
                case "Taxonomy":
                    product.Taxonomy = value;
                    break;
                case "Gender":
                    product.Gender = value;
                    break;
                case "AgeGroup":
                    product.AgeGroup = value;
                    break;
                case "Color":
                    product.Color = value;
                    break;
                case "Size":
                    product.Size = value;
                    break;
                case "Material":
                    product.Material = value;
                    break;
                case "Pattern":
                    product.Pattern = value;
                    break;
                case "Export2":
                    product.Export = value.ToBool(true);
                    break;
                case "Multipack2":
                    product.Multipack = value.ToInt();
                    break;
                case "IsBundle":
                    product.IsBundle = (value.IsEmpty() ? (bool?)null : value.ToBool());
                    break;
                case "IsAdult":
                    product.IsAdult = (value.IsEmpty() ? (bool?)null : value.ToBool());
                    break;
                case "EnergyEfficiencyClass":
                    product.EnergyEfficiencyClass = value;
                    break;
                case "CustomLabel0":
                    product.CustomLabel0 = value;
                    break;
                case "CustomLabel1":
                    product.CustomLabel1 = value;
                    break;
                case "CustomLabel2":
                    product.CustomLabel2 = value;
                    break;
                case "CustomLabel3":
                    product.CustomLabel3 = value;
                    break;
                case "CustomLabel4":
                    product.CustomLabel4 = value;
                    break;
            }

            product.UpdatedOnUtc = utcNow;
            product.IsTouched = product.IsTouched();

            if (!insert && !product.IsTouched)
            {
                _gpRepository.Delete(product);
                return;
            }

            if (insert)
            {
                _gpRepository.Insert(product);
            }
            else
            {
                _gpRepository.Update(product);
            }
        }

        public IPagedList<GoogleProductModel> GetGridProducts(int pageIndex, int pageSize, string searchProductName = null, string touched = null)
        {
            var textInfo = CultureInfo.InvariantCulture.TextInfo;
            string yes = T("Admin.Common.Yes");
            string no = T("Admin.Common.No");

            var query =
                from p in _context.Set<GoogleProductGridProduct>()
                join gp in _context.Set<GoogleProductRecord>() on p.Id equals gp.ProductId into gpj
                from gp in gpj.DefaultIfEmpty()
                where !p.Deleted && p.Visibility != ProductVisibility.Hidden
                select new { p, gp };

            if (searchProductName.HasValue())
            {
                query = query.Where(x => x.p.Name.Contains(searchProductName));
            }

            if (touched.HasValue())
            {
                query = touched.IsCaseInsensitiveEqual("touched")
                    ? query.Where(x => x.gp != null && x.gp.IsTouched)
                    : query.Where(x => x.gp == null || !x.gp.IsTouched);
            }

            var total = query.Count();

            var data = query
                .OrderBy(x => x.p.Name)
                .ThenBy(x => x.p.Id)
                .Skip(pageIndex * pageSize)
                .Take(pageSize)
                .Select(x => new GoogleProductModel
                {
                    Id = x.p.Id,
                    Name = x.p.Name,
                    SKU = x.p.Sku,
                    ProductTypeId = x.p.ProductTypeId,
                    Taxonomy = x.gp.Taxonomy,
                    Gender = x.gp.Gender,
                    AgeGroup = x.gp.AgeGroup,
                    Color = x.gp.Color,
                    Size = x.gp.Size,
                    Material = x.gp.Material,
                    Pattern = x.gp.Pattern,
                    Export = x.gp == null || x.gp.Export ? 1 : 0,
                    Multipack = x.gp != null ? x.gp.Multipack : 0,
                    IsBundle = x.gp.IsBundle,
                    IsAdult = x.gp.IsAdult,
                    EnergyEfficiencyClass = x.gp.EnergyEfficiencyClass,
                    CustomLabel0 = x.gp.CustomLabel0,
                    CustomLabel1 = x.gp.CustomLabel1,
                    CustomLabel2 = x.gp.CustomLabel2,
                    CustomLabel3 = x.gp.CustomLabel3,
                    CustomLabel4 = x.gp.CustomLabel4
                })
                .ToList();

            data.ForEach(x =>
            {
                if (x.ProductType != ProductType.SimpleProduct)
                    x.ProductTypeName = T("Admin.Catalog.Products.ProductType.{0}.Label".FormatInvariant(x.ProductType.ToString()));

                if (x.Gender.HasValue())
                    x.GenderLocalize = T("Plugins.Feed.Froogle.Gender" + textInfo.ToTitleCase(x.Gender));

                if (x.AgeGroup.HasValue())
                    x.AgeGroupLocalize = T("Plugins.Feed.Froogle.AgeGroup" + textInfo.ToTitleCase(x.AgeGroup));

                x.Export2Localize = (x.Export == 0 ? no : yes);

                if (x.IsBundle.HasValue)
                    x.IsBundleLocalize = (x.IsBundle.Value ? yes : no);
                else
                    x.IsBundleLocalize = null;

                if (x.IsAdult.HasValue)
                    x.IsAdultLocalize = (x.IsAdult.Value ? yes : no);
                else
                    x.IsAdultLocalize = null;
            });

            return new PagedList<GoogleProductModel>(data, pageIndex, pageSize, total);
        }

        public List<string> GetTaxonomyList(string searchTerm)
        {
            var result = new List<string>();

            try
            {
                var descriptor = _pluginFinder.GetPluginDescriptorBySystemName(GoogleMerchantCenterFeedPlugin.SystemName);
                var fileDir = Path.Combine(descriptor.Assembly.OriginalFile.Directory.FullName, "Files");
                var fileName = "taxonomy.{0}.txt".FormatInvariant(_services.WorkContext.WorkingLanguage.LanguageCulture ?? "de-DE");
                var path = Path.Combine(fileDir, fileName);
                var filter = searchTerm.HasValue();
                string line;

                if (!File.Exists(path))
                {
                    path = Path.Combine(fileDir, "taxonomy.en-US.txt");
                }

                using (var file = new StreamReader(path, Encoding.UTF8))
                {
                    while ((line = file.ReadLine()) != null)
                    {
                        if (string.IsNullOrWhiteSpace(line))
                        {
                            continue;
                        }
                        if (filter && line.IndexOf(searchTerm, StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            continue;
                        }

                        result.Add(line);
                    }
                }
            }
            catch (Exception exc)
            {
                _logger.Error(exc);
            }

            return result;
        }
    }
}
