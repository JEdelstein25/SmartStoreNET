using System;
using WkHtmlToPdfDotNet;

namespace SmartStore.Services.Pdf
{
    public interface IPdfOptions
    {
        /// <summary>
        /// Applies the options to the wkhtmltopdf settings of a document object
        /// </summary>
        /// <param name="flag">The section flag</param>
        /// <param name="settings">The settings of the object the options belong to. Header and footer options apply to the page object.</param>
        /// <remarks>Possible flags are: page | header | footer | cover | toc</remarks>
        void Apply(string flag, ObjectSettings settings);
    }
}
