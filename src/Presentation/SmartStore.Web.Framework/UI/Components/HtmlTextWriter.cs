using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// The part of .NET Framework's HtmlTextWriter the component renderers use: attributes are collected with
    /// <see cref="AddAttribute(string, string)"/> and written by the next <see cref="RenderBeginTag(string)"/>.
    /// Writes no indentation. When an attribute is added twice before a tag, only the first is written; .NET Framework's
    /// wrote both, and browsers use the first.
    /// </summary>
    public class HtmlTextWriter : TextWriter
    {
        private static readonly HashSet<string> _voidTags = new HashSet<string> { "area", "br", "col", "hr", "img", "input", "link", "meta" };

        private readonly TextWriter _inner;
        private readonly List<KeyValuePair<string, string>> _attributes = new List<KeyValuePair<string, string>>();
        private readonly Stack<string> _openTags = new Stack<string>();

        public HtmlTextWriter(TextWriter inner)
        {
            Guard.NotNull(inner, nameof(inner));

            _inner = inner;
            NewLine = inner.NewLine;
        }

        public override Encoding Encoding => _inner.Encoding;

        public override void Write(char value) => _inner.Write(value);

        public override void Write(string value) => _inner.Write(value);

        public void AddAttribute(string name, string value)
        {
            AddAttribute(name, value, true);
        }

        public void AddAttribute(string name, string value, bool encode)
        {
            Guard.NotEmpty(name, nameof(name));

            if (_attributes.Exists(x => x.Key == name))
            {
                return;
            }

            _attributes.Add(new KeyValuePair<string, string>(name, encode ? WebUtility.HtmlEncode(value) : value));
        }

        public void AddAttributes(IDictionary<string, object> attributes)
        {
            if (attributes == null)
            {
                return;
            }

            foreach (var pair in attributes)
            {
                if (pair.Value != null)
                {
                    AddAttribute(pair.Key, pair.Value.ToString(), true);
                }
            }
        }

        public void RenderBeginTag(string tagName)
        {
            Guard.NotEmpty(tagName, nameof(tagName));

            _inner.Write('<');
            _inner.Write(tagName);

            foreach (var attr in _attributes)
            {
                _inner.Write(' ');
                _inner.Write(attr.Key);

                // Like .NET Framework's writer, an attribute without a value is written as its bare name.
                if (attr.Value != null)
                {
                    _inner.Write("=\"");
                    _inner.Write(attr.Value);
                    _inner.Write('"');
                }
            }

            _attributes.Clear();

            if (_voidTags.Contains(tagName))
            {
                _inner.Write(" />");
                _openTags.Push(null);
            }
            else
            {
                _inner.Write('>');
                _openTags.Push(tagName);
            }
        }

        public void RenderEndTag()
        {
            var tagName = _openTags.Pop();
            if (tagName != null)
            {
                _inner.Write("</");
                _inner.Write(tagName);
                _inner.Write('>');
            }
        }

        public void WriteEncodedText(string text)
        {
            _inner.Write(WebUtility.HtmlEncode(text));
        }

        public override void Flush() => _inner.Flush();
    }
}
