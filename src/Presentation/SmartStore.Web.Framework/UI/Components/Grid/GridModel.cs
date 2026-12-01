using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using STJ = System.Text.Json.Serialization;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// The JSON result of a grid's select, update, insert or delete action: one page of rows and the total row count,
    /// serialized as <c>{ "data": [...], "total": n, "aggregates": {...} }</c>. Return it with <c>Json(model)</c>.
    /// </summary>
    public class GridModel
    {
        public GridModel()
        {
        }

        public GridModel(IEnumerable data, int total)
        {
            Data = data;
            Total = total;
        }

        [JsonProperty("data")]
        [STJ.JsonPropertyName("data")]
        public IEnumerable Data { get; set; }

        [JsonProperty("total")]
        [STJ.JsonPropertyName("total")]
        public int Total { get; set; }

        /// <summary>
        /// Values for the grid's footer, such as column sums. Omitted when <c>null</c>.
        /// </summary>
        [JsonProperty("aggregates", NullValueHandling = NullValueHandling.Ignore)]
        [STJ.JsonPropertyName("aggregates")]
        [STJ.JsonIgnore(Condition = STJ.JsonIgnoreCondition.WhenWritingNull)]
        public object Aggregates { get; set; }
    }

    public class GridModel<T> : GridModel
    {
        public GridModel()
        {
            Data = new List<T>();
        }

        public GridModel(IEnumerable<T> data)
            : this(data, data?.Count() ?? 0)
        {
        }

        public GridModel(IEnumerable<T> data, int total)
            : base(data, total)
        {
        }
    }
}
