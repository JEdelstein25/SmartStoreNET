using System.Linq;
using Microsoft.EntityFrameworkCore.Query.Internal;

namespace SmartStore
{
    public static class MiscExtensions
    {
        public static bool IsEntityFrameworkProvider(this IQueryProvider provider)
        {
            return provider is EntityQueryProvider;
        }
    }
}
