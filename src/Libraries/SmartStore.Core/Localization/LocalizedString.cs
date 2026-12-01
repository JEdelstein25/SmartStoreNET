using System;
using System.IO;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;

namespace SmartStore.Core.Localization
{
    [Serializable]
    public class LocalizedString : IHtmlContent
    {
        private readonly string _localized;
        private readonly string _textHint;
        private readonly object[] _args;

        public LocalizedString(string localized)
        {
            _localized = localized;
        }

        public LocalizedString(string localized, string textHint, object[] args)
        {
            _localized = localized;
            _textHint = textHint;
            _args = args;
        }

        public static LocalizedString TextOrDefault(string text, LocalizedString defaultValue)
        {
            if (string.IsNullOrEmpty(text))
                return defaultValue;

            return new LocalizedString(text);
        }

        public string TextHint => _textHint;

        public object[] Args => _args;

        public string Text => _localized;

        /// <summary>
        /// Returns a js encoded string which already contains delimiters.
        /// </summary>
        public IHtmlContent JsText => new HtmlString(_localized.EncodeJsString());

        public static implicit operator string(LocalizedString obj)
        {
            return obj.Text;
        }

        public static implicit operator LocalizedString(string obj)
        {
            return new LocalizedString(obj);
        }

        public override string ToString()
        {
            return _localized;
        }

        public string ToHtmlString()
        {
            return _localized;
        }

        public void WriteTo(TextWriter writer, HtmlEncoder encoder)
        {
            // Like the former IHtmlString: localized resources may contain markup and are written as is.
            writer.Write(_localized);
        }

        public override int GetHashCode()
        {
            var hashCode = 0;
            if (_localized != null)
                hashCode ^= _localized.GetHashCode();
            return hashCode;
        }

        public override bool Equals(object obj)
        {
            if (obj == null || obj.GetType() != GetType())
                return false;

            var that = (LocalizedString)obj;
            return string.Equals(_localized, that._localized);
        }
    }
}
