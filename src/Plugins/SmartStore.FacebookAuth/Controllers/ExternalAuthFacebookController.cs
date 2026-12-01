using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Security;
using SmartStore.FacebookAuth.Core;
using SmartStore.FacebookAuth.Models;
using SmartStore.Services.Authentication.External;
using SmartStore.Web.Framework;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.Settings;

namespace SmartStore.FacebookAuth.Controllers
{
    [Area("SmartStore.FacebookAuth")]
    public class ExternalAuthFacebookController : PluginControllerBase
    {
        private readonly IExternalAuthorizer _authorizer;
        private readonly IOpenAuthenticationService _openAuthenticationService;
        private readonly ExternalAuthenticationSettings _externalAuthenticationSettings;

        public ExternalAuthFacebookController(
            IExternalAuthorizer authorizer,
            IOpenAuthenticationService openAuthenticationService,
            ExternalAuthenticationSettings externalAuthenticationSettings)
        {
            _authorizer = authorizer;
            _openAuthenticationService = openAuthenticationService;
            _externalAuthenticationSettings = externalAuthenticationSettings;
        }

        [LoadSetting, AdminAuthorize]
        [Permission(Permissions.Configuration.Authentication.Read)]
        public IActionResult Configure(FacebookExternalAuthSettings settings)
        {
            var model = new ConfigurationModel();
            MiniMapper.Map(settings, model);

            var host = Services.StoreContext.CurrentStore.GetHost(true);
            model.RedirectUrl = host.TrimEnd('/') + FacebookAuthentication.CallbackPath;

            return View(model);
        }

        [SaveSetting, HttpPost, AdminAuthorize]
        [ValidateAntiForgeryToken]
        [Permission(Permissions.Configuration.Authentication.Update)]
        public IActionResult Configure(FacebookExternalAuthSettings settings, ConfigurationModel model)
        {
            if (!ModelState.IsValid)
            {
                return Configure(settings);
            }

            MiniMapper.Map(model, settings);
            settings.ClientKeyIdentifier = model.ClientKeyIdentifier.TrimSafe();
            settings.ClientSecret = model.ClientSecret.TrimSafe();

            NotifySuccess(T("Admin.Common.DataSuccessfullySaved"));

            return RedirectToConfiguration(FacebookExternalAuthMethod.SystemName, true);
        }

        public IActionResult PublicInfo()
        {
            if (FacebookStoreCredentials.Get(HttpContext).IsConfigured)
            {
                return View();
            }

            return new EmptyResult();
        }

        /// <summary>
        /// Redirects to Facebook. Facebook returns to <see cref="FacebookAuthentication.CallbackPath"/>, where the Facebook handler
        /// signs in to the external cookie and redirects to <see cref="LoginComplete"/>.
        /// </summary>
        public IActionResult Login(string returnUrl)
        {
            if (!IsMethodActive() || !FacebookStoreCredentials.Get(HttpContext).IsConfigured)
            {
                NotifyError(T("Plugins.CannotLoadModule", T("Plugins.FriendlyName.SmartStore.FacebookAuth")));
                return new RedirectResult(Url.LogOn(returnUrl));
            }

            var properties = new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(LoginComplete), new { returnUrl })
            };

            return Challenge(properties, FacebookAuthentication.Scheme);
        }

        public async Task<IActionResult> LoginComplete(string returnUrl)
        {
            if (!IsMethodActive())
            {
                NotifyError(T("Plugins.CannotLoadModule", T("Plugins.FriendlyName.SmartStore.FacebookAuth")));
                return new RedirectResult(Url.LogOn(returnUrl));
            }

            var result = await AuthorizeAsync(returnUrl);
            switch (result.AuthenticationStatus)
            {
                case OpenAuthenticationStatus.Error:
                    {
                        if (!result.Success)
                        {
                            result.Errors.Each(x => NotifyError(x));
                        }

                        return new RedirectResult(Url.LogOn(returnUrl));
                    }
                case OpenAuthenticationStatus.AssociateOnLogon:
                    {
                        return new RedirectResult(Url.LogOn(returnUrl));
                    }
                case OpenAuthenticationStatus.AutoRegisteredEmailValidation:
                    {
                        return RedirectToRoute("RegisterResult", new { resultId = (int)UserRegistrationType.EmailValidation, returnUrl });
                    }
                case OpenAuthenticationStatus.AutoRegisteredAdminApproval:
                    {
                        return RedirectToRoute("RegisterResult", new { resultId = (int)UserRegistrationType.AdminApproval, returnUrl });
                    }
                case OpenAuthenticationStatus.AutoRegisteredStandard:
                    {
                        return RedirectToRoute("RegisterResult", new { resultId = (int)UserRegistrationType.Standard, returnUrl });
                    }
                default:
                    break;
            }

            if (result.Result != null)
            {
                return result.Result;
            }

            return User?.Identity?.IsAuthenticated == true
                ? RedirectToReferrer(returnUrl, "~/")
                : new RedirectResult(Url.LogOn(returnUrl));
        }

        private bool IsMethodActive()
        {
            var processor = _openAuthenticationService.LoadExternalAuthenticationMethodBySystemName(FacebookExternalAuthMethod.SystemName, Services.StoreContext.CurrentStore.Id);
            return processor != null && processor.IsMethodActive(_externalAuthenticationSettings);
        }

        /// <summary>
        /// Reads the Facebook identity from the external cookie, removes the cookie and hands the identity to <see cref="IExternalAuthorizer"/>.
        /// </summary>
        private async Task<AuthorizeState> AuthorizeAsync(string returnUrl)
        {
            var auth = await HttpContext.AuthenticateAsync(FacebookAuthentication.ExternalCookieScheme);
            await HttpContext.SignOutAsync(FacebookAuthentication.ExternalCookieScheme);

            var principal = auth?.Principal;
            var id = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var accessToken = auth?.Properties?.GetTokenValue("access_token");

            if (auth?.Succeeded != true || id.IsEmpty() || accessToken.IsEmpty())
            {
                var error = new AuthorizeState(returnUrl, OpenAuthenticationStatus.Error);
                error.AddError(Services.Localization.GetResource("Admin.Common.UnknownError"));
                return error;
            }

            var parameters = new OAuthAuthenticationParameters(FacebookExternalAuthMethod.SystemName)
            {
                ExternalIdentifier = id,
                OAuthToken = accessToken,
                OAuthAccessToken = id
            };

            if (_externalAuthenticationSettings.AutoRegisterEnabled)
            {
                parameters.AddClaim(CreateClaims(principal));
            }

            return new AuthorizeState(returnUrl, _authorizer.Authorize(parameters));
        }

        private static UserClaims CreateClaims(ClaimsPrincipal principal)
        {
            var claims = new UserClaims
            {
                Contact = new ContactClaims { Email = principal.FindFirstValue(ClaimTypes.Email) },
                Name = new NameClaims
                {
                    First = principal.FindFirstValue(ClaimTypes.GivenName),
                    Last = principal.FindFirstValue(ClaimTypes.Surname)
                }
            };

            // Same fallback as before: split the full name when Facebook sends no first and last name.
            if (claims.Name.First.IsEmpty() && claims.Name.Last.IsEmpty())
            {
                var nameSplit = principal.FindFirstValue(ClaimTypes.Name).EmptyNull().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (nameSplit.Length >= 2)
                {
                    claims.Name.First = nameSplit[0];
                    claims.Name.Last = nameSplit[1];
                }
                else if (nameSplit.Length == 1)
                {
                    claims.Name.Last = nameSplit[0];
                }
            }

            return claims;
        }
    }
}
