using System.IO;
using System.ServiceModel.Syndication;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.AspNetCore.Mvc;

// ReSharper disable once CheckNamespace
namespace SmartStore.Web.Framework.Modelling
{
    public class RssActionResult : IActionResult
    {
        public SyndicationFeed Feed { get; set; }

        public async Task ExecuteResultAsync(ActionContext context)
        {
            context.HttpContext.Response.ContentType = "application/rss+xml";

            var rssFormatter = new Rss20FeedFormatter(Feed, false);
            var settings = new XmlWriterSettings { Indent = true, IndentChars = "\t", CheckCharacters = false, Encoding = new UTF8Encoding(false), Async = true };

            using (var buffer = new MemoryStream())
            {
                using (var writer = XmlWriter.Create(buffer, settings))
                {
                    rssFormatter.WriteTo(writer);
                }

                buffer.Position = 0;
                await buffer.CopyToAsync(context.HttpContext.Response.Body);
            }
        }
    }
}
