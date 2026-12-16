using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;

namespace Gam106Shop;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ShopService service, IConfiguration config) : ControllerBase
{
    private const string CookieName = "gam106_auth";

    [AllowAnonymous, HttpPost("register")]
    public async Task<ActionResult<AccountDto>> Register(RegisterRequest request) => Ok(await service.Register(request));

    [AllowAnonymous, HttpPost("login")]
    public async Task<ActionResult<AccountDto>> Login(LoginRequest request)
    {
        var player = await service.Authenticate(request.Username, request.Password);
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var credentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, player.PlayerId.ToString()), new Claim(ClaimTypes.Name, player.Username), new Claim(ClaimTypes.Role, player.Role), new Claim("token_version", player.TokenVersion.ToString()) };
        var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], claims, expires: DateTime.UtcNow.AddMinutes(config.GetValue<int>("Jwt:ExpiresMinutes")), signingCredentials: credentials);
        Response.Cookies.Append(CookieName, new JwtSecurityTokenHandler().WriteToken(token), new CookieOptions { HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Lax, Path = "/", Expires = token.ValidTo });
        return Ok(ShopService.Account(player));
    }

    [Authorize, HttpGet("me")]
    public async Task<ActionResult<ProfileDto>> Me() => Ok(await service.Profile(UserId()));

    [Authorize, HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        await service.ChangePassword(UserId(), request); Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/", SameSite = SameSiteMode.Lax, Secure = Request.IsHttps });
        return NoContent();
    }

    [Authorize, HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await service.Revoke(UserId()); Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/", SameSite = SameSiteMode.Lax, Secure = Request.IsHttps });
        return NoContent();
    }

    private int UserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}

[ApiController, Authorize(Roles = "Player")]
[Route("api/shop")]
public sealed class ShopController(ShopService service) : ControllerBase
{
    [HttpGet("items")] public async Task<ActionResult<List<ShopItemDto>>> Items([FromQuery] string? search, [FromQuery] string? type) => Ok(await service.ShopItems(search, type));
    [HttpPost("buy")] public async Task<ActionResult<TradeResultDto>> Buy(TradeRequest request) => Ok(await service.Buy(UserId(), request));
    private int UserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}

[ApiController, Authorize(Roles = "Player")]
[Route("api/inventory")]
public sealed class InventoryController(ShopService service) : ControllerBase
{
    [HttpGet] public async Task<ActionResult<List<InventoryDto>>> Get() => Ok(await service.Inventory(UserId()));
    [HttpPost("sell")] public async Task<ActionResult<TradeResultDto>> Sell(TradeRequest request) => Ok(await service.Sell(UserId(), request));
    private int UserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}

[ApiController, Authorize(Roles = "Player")]
[Route("api/purchases")]
public sealed class PurchasesController(ShopService service) : ControllerBase
{
    [HttpGet] public async Task<ActionResult<List<PurchaseDto>>> Get() => Ok(await service.History(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)));
}

[ApiController, Authorize(Roles = "Admin")]
[Route("api/admin")]
public sealed class AdminController(ShopService service) : ControllerBase
{
    [HttpGet("items")] public async Task<ActionResult<List<AdminItemDto>>> Items([FromQuery] string? search) => Ok(await service.AdminItems(search));
    [HttpPost("items")] public async Task<ActionResult<AdminItemDto>> CreateItem(CreateItemRequest request) => Ok(await service.CreateItem(request));
    [HttpPut("items/{id:int}")] public async Task<ActionResult<AdminItemDto>> UpdateItem(int id, UpdateItemRequest request) => Ok(await service.UpdateItem(id, request));
    [HttpDelete("items/{id:int}")] public async Task<IActionResult> DeleteItem(int id) { await service.DeleteItem(id); return NoContent(); }
    [HttpGet("players")] public async Task<ActionResult<List<AdminPlayerDto>>> Players([FromQuery] string? search) => Ok(await service.AdminPlayers(search));
    [HttpPatch("players/{id:int}/lock")] public async Task<IActionResult> LockPlayer(int id, SetPlayerLockRequest request) { await service.SetLock(id, request.IsLocked); return NoContent(); }
}

public sealed class ApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
            if (context.Response.StatusCode == StatusCodes.Status404NotFound && !context.Response.HasStarted)
            {
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsJsonAsync(new MessageDto("Không tìm thấy tài nguyên"));
            }
        }
        catch (ApiException ex)
        {
            context.Response.StatusCode = ex.StatusCode; context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new MessageDto(ex.Message));
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Xung đột dữ liệu"); context.Response.StatusCode = StatusCodes.Status409Conflict; context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new MessageDto("Dữ liệu bị trùng hoặc vi phạm ràng buộc"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi máy chủ"); context.Response.StatusCode = StatusCodes.Status500InternalServerError; context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new MessageDto("Đã xảy ra lỗi máy chủ"));
        }
    }
}
