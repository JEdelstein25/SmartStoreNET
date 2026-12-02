using System.Collections.Generic;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Rendering;
using Newtonsoft.Json;
using SmartStore.Services.Cms.Blocks;
using SmartStore.Web.Framework;
using SmartStore.Web.Framework.Validators;

namespace SmartStore.DevTools.Blocks
{
    /// <summary>
    /// The block handler is the controller which is responsible for loading, instantiating, storing and rendering block types.
    /// The 'BlockHandlerBase' abstract class already implements all relevant parts.
    /// You can, however, overwrite any method to fulfill your custom needs.
    /// </summary>
    [Block("sample", Icon = "far fa-terminal", FriendlyName = "Sample", DisplayOrder = 50, IsInternal = true)] // REMOVE IsInternal = true to display the block in the page builder
    public class SampleBlockHandler : BlockHandlerBase<SampleBlock>
    {
        public override SampleBlock Load(IBlockEntity entity, StoryViewMode viewMode)
        {
            var block = base.Load(entity, viewMode);

            // By default 'BlockHandlerBase<TBlock>' stores block instance data as JSON in the 'Model' field of the 'PageStoryBlock' table.
            // You can, however, store data anywhere you like and override loading behaviour in this method.

            if (viewMode == StoryViewMode.Edit)
            {
                // You can prepare your model especially for the edit mode of the block, 
                // e.g. add some SelectListItems for dropdownmenus which you will only need in the edit mode of the block
                block.MyProperties.Add(new SelectListItem { Text = "Item1", Value = "1" });
            }
            else if (viewMode == StoryViewMode.GridEdit)
            {
                // Manipulate properties especially for the grid edit mode e.g. turn of any animation which could distract the user from editing the grid. 
                //block.Autoplay = false;
            }

            return block;
        }

        public override void Save(SampleBlock block, IBlockEntity entity)
        {
            // By default 'BlockHandlerBase<TBlock>' stores block instance data as JSON in the 'Model' field of the 'PageStoryBlock' table.
            // You can, however, store data anywhere you like and override persistance behaviour in this method.

            base.Save(block, entity);
        }

        /// <summary>
        /// By default block templates (Edit & Public) will be searched in '{Area}\Views\Story\BlockTemplates\{BlockSystemName}' or '{Area}\Views\Shared\BlockTemplates\{BlockSystemName}',
        /// while {Area} represents your plugin folder.
        /// You can override this behaviour by e.g. rendering a view component instead of directly rendering a view.
        /// For this to take effect you have to override both methods 'RenderCoreAsync()' and 'GetViewComponent()'.
        /// </summary>
        //protected override Task RenderCoreAsync(IBlockContainer element, IEnumerable<string> templates, IHtmlHelper htmlHelper, TextWriter textWriter)
        //{
        //    if (templates.First() == "Edit")
        //    {
        //        return base.RenderCoreAsync(element, templates, htmlHelper, textWriter);
        //    }
        //
        //    return RenderByViewComponentAsync(element, templates, htmlHelper, textWriter);
        //}

        // A view component named "SampleBlock" in your plugin (a class SampleBlockViewComponent : ViewComponent)
        // receives the block instance and returns the result that should be rendered by the Page Builder.
        //protected override ViewComponentResult GetViewComponent(IBlockContainer element, string template)
        //{
        //    return new ViewComponentResult
        //    {
        //        ViewComponentName = "SampleBlock",
        //        Arguments = new { block = element.Block }
        //    };
        //}
    }

    /// <summary>
    /// Any type that implements the 'IBlock' interface acts as a model.
    /// </summary>
    [Validator(typeof(SampleBlockValidator))]
    public class SampleBlock : IBlock
    {
        [SmartResourceDisplayName("Plugins.SmartStore.DevTools.Block.Property")]
        public string Property { get; set; }

        // By default a block instance will be converted to JSON and stored in the 'Model' field of the 'PageStoryBlock' table.
        // If your block type contains some special properties - e.g. volatile data for the edit mode - and you don't want them to be persisted, add the [JsonIgnore] attribute to your property.
        [JsonIgnore]
        public IList<SelectListItem> MyProperties { get; set; } = new List<SelectListItem>();
    }

    /// <summary>
    /// This is the validator which is used to validate the user input while editing your block
    /// </summary>
    public partial class SampleBlockValidator : AbstractValidator<SampleBlock>
    {
        public SampleBlockValidator()
        {
            RuleFor(x => x.Property).NotEmpty();
        }
    }
}