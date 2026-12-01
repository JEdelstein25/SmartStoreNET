using System.Collections.Generic;
using SmartStore.Core.Domain.Localization;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Admin.Models.Common
{
    /// <remarks>
    /// Holds the language entities instead of Models/Localization's LanguageModel: the selector only reads their
    /// Id, Name, UniqueSeoCode and FlagImageFileName, and LanguageModel belongs to the configuration port (#64).
    /// </remarks>
    public class LanguageSelectorModel : ModelBase
    {
        public IList<Language> AvailableLanguages { get; set; } = new List<Language>();

        public Language CurrentLanguage { get; set; }
    }
}
