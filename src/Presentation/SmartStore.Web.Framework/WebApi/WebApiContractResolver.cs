using System.Reflection;
using Newtonsoft.Json.Serialization;
using SmartStore.ComponentModel;

namespace SmartStore.Web.Framework.WebApi
{
    /// <summary>
    /// Reads and writes properties through <see cref="FastPropertyValueProvider"/> instead of reflection.
    /// Set it as <c>SerializerSettings.ContractResolver</c> of the Web API's Newtonsoft.Json formatter.
    /// </summary>
    public partial class WebApiContractResolver : DefaultContractResolver
    {
        protected override IValueProvider CreateMemberValueProvider(MemberInfo member)
        {
            if (member is PropertyInfo pi)
            {
                return new FastPropertyValueProvider(pi);
            }

            return base.CreateMemberValueProvider(member);
        }
    }
}
