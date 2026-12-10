using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyHub.Contracts;
using PropertyHub.Web.Services;

namespace PropertyHub.Web.Controllers;

public sealed class AccountController(PropertyHubClient api) : Controller
{
    [HttpGet("/sign-in")]
    public IActionResult Login(string? returnUrl) => LoginForm(new(), returnUrl);

    [HttpPost("/sign-in")]
    public async Task<IActionResult> Login(Credentials credentials, string? returnUrl, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return LoginForm(credentials, returnUrl);

        try
        {
            var token = await api.ReadAsync<ApiToken>(HttpMethod.Post, "api/account/login", credentials, ct);
            var user = await api.GetAsync<AccountProfile>("api/account/me", ct, token.AccessToken);
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                [new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.Email), new(ClaimTypes.Role, user.Role)],
                CookieAuthenticationDefaults.AuthenticationScheme));
            var session = new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn) };
            session.StoreTokens([new AuthenticationToken { Name = "access_token", Value = token.AccessToken }]);
            await HttpContext.SignInAsync(principal, session);

            if (Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            return user.Role == Roles.Owner ? RedirectToAction("Index", "Owner") : RedirectToAction("Index", "Home");
        }
        catch (ApiException exception) when (exception.Status == HttpStatusCode.Unauthorized || exception.IsFormError)
        {
            foreach (var error in exception.Errors.DefaultIfEmpty("Sign-in failed. Please try again."))
                ModelState.AddModelError("", error);
            return LoginForm(credentials, returnUrl);
        }
    }

    [HttpGet("/register")]
    public IActionResult Register(string? role, string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new Registration { Role = role == Roles.Owner ? Roles.Owner : Roles.Seeker });
    }

    [HttpPost("/register")]
    public async Task<IActionResult> Register(Registration registration, string? returnUrl, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await api.WriteAsync(HttpMethod.Post, "api/account/register", registration, ct);
                TempData["Notice"] = "Your account was created. Sign in to continue.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }
            catch (ApiException exception) when (exception.IsFormError)
            {
                foreach (var error in exception.Errors.DefaultIfEmpty("Registration failed. Please try again."))
                    ModelState.AddModelError("", error);
            }
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(registration);
    }

    [Authorize, HttpPost("/sign-out")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    private IActionResult LoginForm(Credentials credentials, string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(nameof(Login), credentials);
    }
}
