using System;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// A number input (<c>&lt;input type="number"&gt;</c>) that replaces Telerik's NumericTextBox and IntegerTextBox.
    /// Values are written with the invariant culture, as the browser expects.
    /// </summary>
    public class NumericTextBox : Component
    {
        public override bool NameIsRequired => true;

        /// <summary>
        /// Whether the value type is an integer type, so the input accepts only whole numbers.
        /// </summary>
        public bool IsIntegral { get; set; }

        public decimal? Value { get; set; }
        public decimal? MinValue { get; set; }
        public decimal? MaxValue { get; set; }

        /// <summary>
        /// The spinner increment. Integer inputs default to 1; decimal inputs accept any value when it is not set.
        /// </summary>
        public decimal? IncrementStep { get; set; }

        /// <summary>
        /// The number of decimals the value is shown with.
        /// </summary>
        public int? DecimalDigits { get; set; }

        public string EmptyMessage { get; set; }
        public string ButtonTitleUp { get; set; }
        public string ButtonTitleDown { get; set; }
    }

    public class NumericTextBoxBuilder<T, TModel> : ComponentBuilder<NumericTextBox, NumericTextBoxBuilder<T, TModel>, TModel>
        where T : struct
    {
        public NumericTextBoxBuilder(NumericTextBox component, IHtmlHelper<TModel> htmlHelper)
            : base(component, htmlHelper)
        {
            var type = typeof(T);
            component.IsIntegral = type == typeof(byte) || type == typeof(short) || type == typeof(int) || type == typeof(long)
                || type == typeof(sbyte) || type == typeof(ushort) || type == typeof(uint) || type == typeof(ulong);
        }

        private static decimal? ToDecimal(T? value) => value.HasValue ? Convert.ToDecimal(value.Value, CultureInfo.InvariantCulture) : null;

        public NumericTextBoxBuilder<T, TModel> Value(T? value)
        {
            Component.Value = ToDecimal(value);
            return this;
        }

        public NumericTextBoxBuilder<T, TModel> MinValue(T? value)
        {
            Component.MinValue = ToDecimal(value);
            return this;
        }

        public NumericTextBoxBuilder<T, TModel> MaxValue(T? value)
        {
            Component.MaxValue = ToDecimal(value);
            return this;
        }

        public NumericTextBoxBuilder<T, TModel> IncrementStep(T value)
        {
            Component.IncrementStep = ToDecimal(value);
            return this;
        }

        public NumericTextBoxBuilder<T, TModel> DecimalDigits(int digits)
        {
            Component.DecimalDigits = digits;
            return this;
        }

        public NumericTextBoxBuilder<T, TModel> EmptyMessage(string text)
        {
            Component.EmptyMessage = text;
            return this;
        }

        public NumericTextBoxBuilder<T, TModel> ButtonTitleUp(string text)
        {
            Component.ButtonTitleUp = text;
            return this;
        }

        public NumericTextBoxBuilder<T, TModel> ButtonTitleDown(string text)
        {
            Component.ButtonTitleDown = text;
            return this;
        }
    }

    public class NumericTextBoxRenderer : ComponentRenderer<NumericTextBox>
    {
        protected override void WriteHtmlCore(HtmlTextWriter writer)
        {
            var box = Component;
            string Format(decimal value) => box.DecimalDigits.HasValue && !box.IsIntegral
                ? value.ToString("F" + box.DecimalDigits.Value, CultureInfo.InvariantCulture)
                : value.ToString(CultureInfo.InvariantCulture);

            box.HtmlAttributes.AppendCssClass("form-control numerictextbox");
            box.HtmlAttributes["type"] = "number";
            box.HtmlAttributes["name"] = box.Name;

            if (box.Value.HasValue)
                box.HtmlAttributes["value"] = Format(box.Value.Value);
            if (box.MinValue.HasValue)
                box.HtmlAttributes["min"] = Format(box.MinValue.Value);
            if (box.MaxValue.HasValue)
                box.HtmlAttributes["max"] = Format(box.MaxValue.Value);

            // A decimal input with step 1 would reject 1.5, so it takes any value unless a step is set.
            box.HtmlAttributes["step"] = box.IncrementStep.HasValue
                ? box.IncrementStep.Value.ToString(CultureInfo.InvariantCulture)
                : (box.IsIntegral ? "1" : "any");

            if (box.EmptyMessage.HasValue())
                box.HtmlAttributes["placeholder"] = box.EmptyMessage;
            if (box.ButtonTitleUp.HasValue())
                box.HtmlAttributes["data-title-up"] = box.ButtonTitleUp;
            if (box.ButtonTitleDown.HasValue())
                box.HtmlAttributes["data-title-down"] = box.ButtonTitleDown;

            writer.AddAttributes(box.HtmlAttributes);
            writer.RenderBeginTag("input");
            writer.RenderEndTag();

            // The browser posts an invariant value ("1234.5"), but form values bind with the working culture,
            // which reads it as 12345 under de-DE. MVC's FormValueProvider binds the fields named in "__Invariant" invariantly.
            writer.AddAttribute("type", "hidden");
            writer.AddAttribute("name", "__Invariant");
            writer.AddAttribute("value", box.Name);
            writer.RenderBeginTag("input");
            writer.RenderEndTag();
        }
    }
}
