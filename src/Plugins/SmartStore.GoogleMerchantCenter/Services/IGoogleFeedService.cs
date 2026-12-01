using System.Collections.Generic;
using SmartStore.Core;
using SmartStore.GoogleMerchantCenter.Domain;
using SmartStore.GoogleMerchantCenter.Models;

namespace SmartStore.GoogleMerchantCenter.Services
{
    public partial interface IGoogleFeedService
    {
        GoogleProductRecord GetGoogleProductRecord(int productId);

        List<GoogleProductRecord> GetGoogleProductRecords(int[] productIds);

        void InsertGoogleProductRecord(GoogleProductRecord record);

        void UpdateGoogleProductRecord(GoogleProductRecord record);

        void DeleteGoogleProductRecord(GoogleProductRecord record);

        void Upsert(int pk, string name, string value);

        /// <summary>
        /// Products that are not deleted or hidden, with their Google data if they have any, ordered by name.
        /// </summary>
        /// <param name="pageIndex">0-based page index.</param>
        /// <param name="searchProductName">Part of the product name to filter by.</param>
        /// <param name="touched">"touched" for products with edited Google data, any other value for products without.</param>
        IPagedList<GoogleProductModel> GetGridProducts(int pageIndex, int pageSize, string searchProductName = null, string touched = null);

        List<string> GetTaxonomyList(string searchTerm);
    }
}
