using SmartStore.Web.Framework.Theming.Assets;

namespace SmartStore.Web.Framework.Theming
{
    /// <summary>
    /// The virtual "~/.app/themevars.scss" import: the theme variables of the working theme and store
    /// as Sass variable declarations (see <see cref="ThemeVarsRepository.GetPreprocessorCss"/>).
    /// </summary>
    public class ThemeVarsVirtualFile : VirtualTextFile
    {
        private readonly string _content;

        public ThemeVarsVirtualFile(string virtualPath, string content)
            : base(virtualPath)
        {
            _content = content;
        }

        protected override string GetContent() => _content;
    }
}
