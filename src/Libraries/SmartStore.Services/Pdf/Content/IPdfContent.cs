using System;
using WkHtmlToPdfDotNet;

namespace SmartStore.Services.Pdf
{
    public interface IPdfContent
    {
        PdfContentKind Kind { get; }

        string Process(string flag);

        /// <summary>
        /// Applies content specific settings, such as credentials and cookies, to the wkhtmltopdf object that loads the content.
        /// Header and footer contents apply to the page object.
        /// </summary>
        void Apply(string flag, ObjectSettings settings);

        void Teardown();
    }

    public enum PdfContentKind
    {
        Html,
        Url
    }
}
