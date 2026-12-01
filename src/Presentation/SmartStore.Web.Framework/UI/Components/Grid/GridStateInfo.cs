using System;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Newtonsoft.Json;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// The saved state of a grid with <c>PreserveGridState()</c>. The grid posts it after each load to the action in
    /// <c>data-statepreserver-href</c> (Admin's <c>CommonController.SetGridState</c>), which saves it with <see cref="Save"/>;
    /// the grid restores it with <see cref="Load"/> on the next visit.
    /// </summary>
    [Serializable]
    public class GridStateInfo
    {
        public GridState State { get; set; }

        /// <summary>
        /// Path and query of the page the state was saved on. Page and size are restored only on the same path.
        /// </summary>
        public string Path { get; set; }

        [Serializable]
        public class GridState
        {
            /// <summary>
            /// Filters as <c>Member~operator~value</c> joined by <c>~and~</c> (see <see cref="GridCommand.Parse"/>).
            /// </summary>
            public string Filter { get; set; }

            /// <summary>
            /// Sort order as <c>Member-asc~Member-desc</c>.
            /// </summary>
            public string OrderBy { get; set; }

            public int Page { get; set; }
            public int Size { get; set; }
        }

        /// <summary>
        /// Saves the state as JSON, because ASP.NET Core's TempData stores only simple types.
        /// </summary>
        public static void Save(ITempDataDictionary tempData, string gridId, GridStateInfo info)
        {
            Guard.NotNull(tempData, nameof(tempData));
            Guard.NotEmpty(gridId, nameof(gridId));

            tempData[gridId] = info == null ? null : JsonConvert.SerializeObject(info);
        }

        /// <summary>
        /// Reads the state saved with <see cref="Save"/> and keeps it for the next request.
        /// </summary>
        public static GridStateInfo Load(ITempDataDictionary tempData, string gridId)
        {
            if (tempData == null || gridId.IsEmpty() || !(tempData.Peek(gridId) is string json) || json.IsEmpty())
            {
                return null;
            }

            try
            {
                return JsonConvert.DeserializeObject<GridStateInfo>(json);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
