using System.Net.Http.Headers;
using System.Runtime.Serialization;

namespace SmartStore.WebApi.Models.Api
{
    [DataContract]
    public partial class UploadImportFile : UploadFileBase
    {
        public UploadImportFile()
        {
        }

        public UploadImportFile(ContentDispositionHeaderValue contentDisposition, string contentType)
            : base(contentDisposition, contentType)
        {
        }

        /// <summary>
        /// Whether the file type is supported by the import profile
        /// </summary>
        [DataMember]
        public bool IsSupportedByProfile { get; set; }
    }
}
