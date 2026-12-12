using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PropertyHub.Api.Data;
using PropertyHub.Contracts;

namespace PropertyHub.Api.Controllers;

[ApiController]
[Route("api/account")]
public sealed class AccountController(PropertyHubDb db, UserManager<IdentityUser> users,
    SignInManager<IdentityUser> signIn, ILogger<AccountController> logger) : ControllerBase
{
    [HttpPost("register"), EnableRateLimiting("account")]
    public async Task<IActionResult> Register(Registration input, CancellationToken ct)
    {
        var email = input.Email.Trim();
        var user = new IdentityUser { UserName = email, Email = email };
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        try
        {
            var result = await users.CreateAsync(user, input.Password);
            if (!result.Succeeded)
                return IdentityErrors(result);

            result = await users.AddToRoleAsync(user, input.Role);
            if (!result.Succeeded)
                return IdentityErrors(result);

            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(new ProblemDetails { Title = "An account already exists for that email." });
        }

        logger.LogInformation("Registered account {UserId} with role {Role}", user.Id, input.Role);
        return StatusCode(StatusCodes.Status201Created);
    }

    [HttpPost("login"), EnableRateLimiting("account")]
    public async Task<IActionResult> Login(Credentials input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is null || !(await signIn.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true)).Succeeded)
            return Unauthorized(new ProblemDetails { Title = "The email or password was incorrect, or the account is temporarily locked." });

        var principal = await signIn.CreateUserPrincipalAsync(user);
        return SignIn(principal, IdentityConstants.BearerScheme);
    }

    [Authorize, HttpGet("me")]
    public AccountProfile Me() => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!,
        User.FindFirstValue(ClaimTypes.Email)!, User.IsInRole(Roles.Owner) ? Roles.Owner : Roles.Seeker);

    private IActionResult IdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
            ModelState.AddModelError(error.Code, error.Description);
        return ValidationProblem(ModelState);
    }
}
