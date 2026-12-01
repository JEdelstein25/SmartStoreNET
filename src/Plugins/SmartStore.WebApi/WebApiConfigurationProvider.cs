using System;
using System.Net.Http;
using Microsoft.OData.ModelBuilder;
using SmartStore.Core.Domain.Blogs;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Configuration;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.DataExchange;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Messages;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Payments;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Shipping;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Domain.Tax;
using SmartStore.Services.Media;
using SmartStore.WebApi.Infrastructure;
using SmartStore.WebApi.Models.OData;
using SmartStore.WebApi.Models.OData.Media;
using SmartStore.WebApi.Services;

namespace SmartStore.WebApi
{
    public partial class WebApiConfigurationProvider : IWebApiConfigurationProvider
    {
        public int Priority => 0;

        public void Configure(WebApiConfigurationBroadcaster configData)
        {
            var m = configData.ModelBuilder;

            m.EntitySet<Address>("Addresses");
            m.EntitySet<BlogComment>("BlogComments");
            m.EntitySet<BlogPost>("BlogPosts");
            m.EntitySet<Category>("Categories");
            m.EntitySet<Country>("Countries");
            m.EntitySet<Currency>("Currencies");
            m.EntitySet<Customer>("Customers");
            m.EntitySet<CustomerRole>("CustomerRoles");
            m.EntitySet<CustomerRoleMapping>("CustomerRoleMappings");
            m.EntitySet<DeliveryTime>("DeliveryTimes");
            m.EntitySet<Discount>("Discounts");
            m.EntitySet<Download>("Downloads");
            m.EntitySet<GenericAttribute>("GenericAttributes");
            m.EntitySet<Language>("Languages");
            m.EntitySet<LocalizedProperty>("LocalizedProperties");
            m.EntitySet<Manufacturer>("Manufacturers");
            m.EntitySet<MeasureDimension>("MeasureDimensions");
            m.EntitySet<MeasureWeight>("MeasureWeights");

            m.EntitySet<MediaFile>("MediaFiles");
            m.EntitySet<MediaFolder>("MediaFolders");
            m.EntitySet<MediaTag>("MediaTags");
            m.EntitySet<MediaTrack>("MediaTracks");

            m.EntitySet<NewsLetterSubscription>("NewsLetterSubscriptions");
            m.EntitySet<OrderNote>("OrderNotes");
            m.EntitySet<Order>("Orders");
            m.EntitySet<OrderItem>("OrderItems");
            m.EntitySet<PaymentMethod>("PaymentMethods");
            m.EntitySet<ProductAttribute>("ProductAttributes");
            m.EntitySet<ProductAttributeOption>("ProductAttributeOptions");
            m.EntitySet<ProductAttributeOptionsSet>("ProductAttributeOptionsSets");
            m.EntitySet<ProductBundleItem>("ProductBundleItems");
            m.EntitySet<ProductCategory>("ProductCategories");
            m.EntitySet<ProductManufacturer>("ProductManufacturers");
            m.EntitySet<ProductMediaFile>("ProductPictures");
            m.EntitySet<Product>("Products");
            m.EntitySet<ProductSpecificationAttribute>("ProductSpecificationAttributes");
            m.EntitySet<ProductTag>("ProductTags");
            m.EntitySet<ProductVariantAttribute>("ProductVariantAttributes");
            m.EntitySet<ProductVariantAttributeValue>("ProductVariantAttributeValues");
            m.EntitySet<ProductVariantAttributeCombination>("ProductVariantAttributeCombinations");
            m.EntitySet<QuantityUnit>("QuantityUnits");
            m.EntitySet<RelatedProduct>("RelatedProducts");
            m.EntitySet<ReturnRequest>("ReturnRequests");
            m.EntitySet<RewardPointsHistory>("RewardPointsHistory");
            m.EntitySet<Setting>("Settings");
            m.EntitySet<Shipment>("Shipments");
            m.EntitySet<ShipmentItem>("ShipmentItems");
            m.EntitySet<ShippingMethod>("ShippingMethods");
            m.EntitySet<SpecificationAttributeOption>("SpecificationAttributeOptions");
            m.EntitySet<SpecificationAttribute>("SpecificationAttributes");
            m.EntitySet<StateProvince>("StateProvinces");
            m.EntitySet<Store>("Stores");
            m.EntitySet<StoreMapping>("StoreMappings");
            m.EntitySet<TaxCategory>("TaxCategories");
            m.EntitySet<TierPrice>("TierPrices");
            m.EntitySet<UrlRecord>("UrlRecords");
            m.EntitySet<SyncMapping>("SyncMappings");

            // OData actions and functions, formerly registered by the static Init methods of the controllers.
            RegisterDeliveryTimeOperations(m);
            RegisterOrderOperations(m);
            RegisterOrderItemOperations(m);
            RegisterProductOperations(m);
            RegisterMediaFileOperations(m);
            RegisterMediaFolderOperations(m);

            // Custom routing convention.
            configData.RoutingConventions.Add(new CustomRoutingConvention());

            // Swagger (formerly Swashbuckle on /swagger/ui/index) comes back with #135.
        }

        private static void RegisterDeliveryTimeOperations(ODataConventionModelBuilder m)
        {
            var entityConfig = m.EntityType<DeliveryTime>();

            entityConfig.Collection
                .Function("GetDeliveryDate")
                .Returns<SimpleRange<DateTime?>>()
                .Parameter<int>("Id");
        }

        private static void RegisterOrderOperations(ODataConventionModelBuilder m)
        {
            var entityConfig = m.EntityType<Order>();

            entityConfig
                .Action("Infos")
                .Returns<OrderInfo>();

            entityConfig.Action("Pdf");

            entityConfig
                .Action("PaymentPending")
                .ReturnsFromEntitySet<Order>("Orders");

            entityConfig
                .Action("PaymentPaid")
                .ReturnsFromEntitySet<Order>("Orders")
                .Parameter<string>("PaymentMethodName");

            entityConfig
                .Action("PaymentRefund")
                .ReturnsFromEntitySet<Order>("Orders")
                .Parameter<bool>("Online");

            entityConfig
                .Action("Cancel")
                .ReturnsFromEntitySet<Order>("Orders");

            var addShipment = entityConfig
                .Action("AddShipment")
                .ReturnsFromEntitySet<Order>("Orders");
            addShipment.Parameter<string>("TrackingNumber");
            addShipment.Parameter<bool?>("SetAsShipped");

            entityConfig
                .Action("CompleteOrder")
                .ReturnsFromEntitySet<Order>("Orders");
        }

        private static void RegisterOrderItemOperations(ODataConventionModelBuilder m)
        {
            var entityConfig = m.EntityType<OrderItem>();

            entityConfig.Action("Infos").Returns<OrderItemInfo>();
        }

        private static void RegisterProductOperations(ODataConventionModelBuilder m)
        {
            var entityConfig = m.EntityType<Product>();

            entityConfig.Ignore(x => x.MergedDataValues);

            entityConfig.Collection
                .Action("Search")
                .ReturnsCollectionFromEntitySet<Product>("Products");

            entityConfig
                .Action("FinalPrice")
                .Returns<decimal>();

            entityConfig
                .Action("LowestPrice")
                .Returns<decimal>();

            entityConfig
                .Action("CreateAttributeCombinations")
                .ReturnsCollectionFromEntitySet<ProductVariantAttributeCombination>("ProductVariantAttributeCombinations");

            var manageAttributes = entityConfig
                .Action("ManageAttributes")
                .ReturnsCollectionFromEntitySet<ProductVariantAttribute>("ProductVariantAttributes");
            manageAttributes.Parameter<bool>("Synchronize");
            manageAttributes.CollectionParameter<ManageAttributeType>("Attributes");
        }

        private static void RegisterMediaFileOperations(ODataConventionModelBuilder m)
        {
            const string infoSetName = "FileItemInfos";
            m.EntitySet<FileItemInfo>(infoSetName);

            var entityConfig = m.EntityType<MediaFile>();

            entityConfig.Collection
                .Action("GetFileByPath")
                .ReturnsFromEntitySet<FileItemInfo>(infoSetName)
                .Parameter<string>("Path");

            entityConfig.Collection
                .Function("GetFilesByIds")
                .ReturnsFromEntitySet<FileItemInfo>(infoSetName)
                .CollectionParameter<int>("Ids");

            entityConfig.Collection
                .Function("Download")
                .Returns<StreamContent>()
                .Parameter<int>("Id");

            entityConfig.Collection
                .Action("SearchFiles")
                .ReturnsFromEntitySet<FileItemInfo>(infoSetName)
                .Parameter<MediaSearchQuery>("Query");

            entityConfig.Collection
                .Action("FileExists")
                .Returns<bool>()
                .Parameter<string>("Path");

            entityConfig.Collection
                .Action("CheckUniqueFileName")
                .Returns<CheckUniquenessResult>()
                .Parameter<string>("Path");

            entityConfig.Collection
                .Action("CountFiles")
                .Returns<int>()
                .Parameter<MediaSearchQuery>("Query");

            entityConfig.Collection
                .Action("CountFilesGrouped")
                .Returns<MediaCountResult>()
                .Parameter<MediaFilesFilter>("Filter");

            entityConfig
                .Action("MoveFile")
                .ReturnsFromEntitySet<FileItemInfo>(infoSetName)
                .AddParameter<string>("DestinationFileName")
                .AddParameter<DuplicateFileHandling>("DuplicateFileHandling", true);

            entityConfig
                .Action("CopyFile")
                .Returns<MediaFileOperationResult>()
                .AddParameter<string>("DestinationFileName")
                .AddParameter<DuplicateFileHandling>("DuplicateFileHandling", true);

            entityConfig
                .Action("DeleteFile")
                .AddParameter<bool>("Permanent")
                .AddParameter<bool>("Force", true);

            entityConfig.Collection
                .Action("SaveFile")
                .ReturnsFromEntitySet<FileItemInfo>(infoSetName);
        }

        private static void RegisterMediaFolderOperations(ODataConventionModelBuilder m)
        {
            const string infoSetName = "FolderNodeInfos";
            m.EntitySet<FolderNodeInfo>(infoSetName);

            var entityConfig = m.EntityType<MediaFolder>();

            entityConfig.Collection
                .Action("FolderExists")
                .Returns<bool>()
                .Parameter<string>("Path");

            entityConfig.Collection
                .Action("CreateFolder")
                .ReturnsFromEntitySet<FolderNodeInfo>(infoSetName)
                .Parameter<string>("Path");

            entityConfig.Collection
                .Action("MoveFolder")
                .ReturnsFromEntitySet<FolderNodeInfo>(infoSetName)
                .AddParameter<string>("Path")
                .AddParameter<string>("DestinationPath");

            entityConfig.Collection
                .Action("CopyFolder")
                .Returns<MediaFolderOperationResult>()
                .AddParameter<string>("Path")
                .AddParameter<string>("DestinationPath")
                .AddParameter<DuplicateEntryHandling>("DuplicateEntryHandling", true);

            entityConfig.Collection
                .Action("DeleteFolder")
                .Returns<MediaFolderDeleteResult>()
                .AddParameter<string>("Path")
                .AddParameter<FileHandling>("FileHandling", true);

            entityConfig.Collection
                .Action("CheckUniqueFolderName")
                .Returns<CheckUniquenessResult>()
                .Parameter<string>("Path");

            entityConfig.Collection
                .Function("GetRootNode")
                .ReturnsCollectionFromEntitySet<FolderNodeInfo>(infoSetName);

            entityConfig.Collection
                .Action("GetNodeByPath")
                .ReturnsCollectionFromEntitySet<FolderNodeInfo>(infoSetName)
                .Parameter<string>("Path");
        }
    }
}
