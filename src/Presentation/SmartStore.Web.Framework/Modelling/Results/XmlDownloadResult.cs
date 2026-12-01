using System.Text;
using System.Xml;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Utilities;

// ReSharper disable once CheckNamespace
namespace SmartStore.Web.Framework.Modelling
{
    public class XmlDownloadResult : FileContentResult
    {
        public XmlDownloadResult(string xml, string fileDownloadName)
            : base(CreateContent(xml), "text/xml; charset=utf-8")
        {
            Xml = xml;
            FileDownloadName = fileDownloadName;
        }

        public string Xml { get; }

        private static byte[] CreateContent(string xml)
        {
            var document = new XmlDocument();
            document.LoadXml(xml);
            if (document.FirstChild is XmlDeclaration decl)
            {
                decl.Encoding = "utf-8";
            }

            return Encoding.UTF8.GetBytes(Prettifier.PrettifyXML(document.InnerXml));
        }
    }
}
