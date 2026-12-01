using Microsoft.AspNetCore.Builder;

namespace SmartStore.Web.Framework.Session
{
    public static class SessionApplicationBuilderExtensions
    {
        /// <summary>
        /// Adds the session middleware and saves the objects of <see cref="SessionObjectAccessor"/> before it commits the session,
        /// also when the response has no body (redirects).
        /// </summary>
        public static IApplicationBuilder UseSmartSession(this IApplicationBuilder app)
        {
            Guard.NotNull(app, nameof(app));

            app.UseSession();
            return app.Use(async (context, next) =>
            {
                await next();
                SessionObjectAccessor.Save(context);
            });
        }
    }
}
