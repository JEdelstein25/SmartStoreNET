using System.Collections.Generic;
using Microsoft.AspNetCore.Html;

namespace SmartStore.Web.Framework.UI
{
    public interface IContentContainer
    {
        IDictionary<string, object> ContentHtmlAttributes
        {
            get;
        }

        IHtmlContent Content
        {
            get;
            set;
        }
    }
}
