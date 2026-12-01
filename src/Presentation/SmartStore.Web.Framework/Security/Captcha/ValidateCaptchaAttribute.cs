using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using SmartStore.Core.Logging;
using SmartStore.Services.Localization;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.Security
{
    /// <summary>
    /// Verifies the Google reCAPTCHA response and passes the result to the action's <c>captchaValid</c> and <c>captchaError</c> parameters.
    /// </summary>
    public class ValidateCaptchaAttribute : ActionFilterAttribute
    {
        private static readonly HttpClient _httpClient = new HttpClient();

        public override async Task OnActionExecutionAsync(ActionExecutingContext filterContext, ActionExecutionDelegate next)
        {
            var services = filterContext.HttpContext.RequestServices;
            var captchaSettings = services.GetRequiredService<CaptchaSettings>();
            var localizationService = services.GetRequiredService<ILocalizationService>();
            var logger = services.GetService<ILoggerFactory>()?.CreateLogger<ValidateCaptchaAttribute>() ?? NullLogger.Instance;

            var valid = false;
            var verify = true;

            try
            {
                verify = captchaSettings.CanDisplayCaptcha && VerifyRecaptcha(filterContext, captchaSettings);

                if (verify)
                {
                    var verifyUrl = CommonHelper.GetAppSetting<string>("g:RecaptchaVerifyUrl");
                    var request = filterContext.HttpContext.Request;
                    string recaptchaResponse = request.HasFormContentType ? request.Form["g-recaptcha-response"].ToString() : null;

                    var url = "{0}?secret={1}&response={2}".FormatInvariant(
                        verifyUrl,
                        Uri.EscapeDataString(captchaSettings.ReCaptchaPrivateKey.EmptyNull()),
                        Uri.EscapeDataString(recaptchaResponse.EmptyNull())
                    );

                    var jsonResponse = await _httpClient.GetStringAsync(url);
                    var result = JsonConvert.DeserializeObject<GoogleRecaptchaApiResponse>(jsonResponse);

                    if (result == null)
                    {
                        logger.Error(localizationService.GetResource("Common.CaptchaUnableToVerify"));
                    }
                    else if (result.ErrorCodes == null)
                    {
                        valid = result.Success;
                    }
                    else
                    {
                        // Do not log 'missing input'. Could be a regular case.
                        foreach (var error in result.ErrorCodes.Where(x => x.HasValue() && x != "missing-input-response"))
                        {
                            logger.Error("Error while getting Google Recaptcha response: " + error);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.ErrorsAll(ex);
            }

            // Push the result values as parameters in our action method.
            filterContext.ActionArguments["captchaValid"] = valid;

            filterContext.ActionArguments["captchaError"] = !valid && verify
                ? localizationService.GetResource(captchaSettings.UseInvisibleReCaptcha ? "Common.WrongInvisibleCaptcha" : "Common.WrongCaptcha")
                : null;

            await next();
        }

        private static bool VerifyRecaptcha(ActionExecutingContext context, CaptchaSettings captchaSettings)
        {
            // Poor method to avoid unnecessary requests to the Google API.
            var descriptor = context.ActionDescriptor as ControllerActionDescriptor;
            var controller = descriptor?.ControllerName.EmptyNull();
            var action = descriptor?.ActionName.EmptyNull();

            if (controller == "Blog" && action == "BlogCommentAdd")
            {
                return captchaSettings.ShowOnBlogCommentPage;
            }
            else if (controller == "Boards")
            {
                switch (action)
                {
                    case "TopicCreate":
                    case "TopicEdit":
                    case "PostCreate":
                    case "PostEdit":
                        return captchaSettings.ShowOnForumPage;
                }
            }
            else if (controller == "Customer")
            {
                switch (action)
                {
                    case "Login":
                        return captchaSettings.ShowOnLoginPage;
                    case "Register":
                        return captchaSettings.ShowOnRegistrationPage;
                }
            }
            else if (controller == "Home" && action == "ContactUsSend")
            {
                return captchaSettings.ShowOnContactUsPage;
            }
            else if (controller == "News" && action == "NewsCommentAdd")
            {
                return captchaSettings.ShowOnNewsCommentPage;
            }
            else if (controller == "Product")
            {
                switch (action)
                {
                    case "ReviewsAdd":
                        return captchaSettings.ShowOnProductReviewPage;
                    case "AskQuestionSend":
                        return captchaSettings.ShowOnAskQuestionPage;
                    case "EmailAFriendSend":
                        return captchaSettings.ShowOnEmailProductToFriendPage;
                }
            }
            else if (controller == "ShoppingCart" && action == "EmailWishlistSend")
            {
                return captchaSettings.ShowOnEmailWishlistToFriendPage;
            }

            return true;
        }
    }

    public class GoogleRecaptchaApiResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("error-codes")]
        public List<string> ErrorCodes { get; set; }
    }
}
