using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAgent.API.Auth;
using RestaurantAgent.Application.Auth;

namespace RestaurantAgent.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthSetup.LoginRateLimitPolicy)]
    public Task<LoginResult> Login(LoginRequest request, CancellationToken ct) =>
        auth.LoginAsync(request.Email, request.Password, ct);

    [HttpGet("me")]
    [Authorize]
    public Task<MeDto> Me(CancellationToken ct) => auth.GetMeAsync(User.CurrentUserId(), ct);

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(User.CurrentUserId(), request.CurrentPassword, request.NewPassword, ct);
        return NoContent();
    }
}
