using System.Security.Claims;
using System.Text;
using Gam106Shop;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("MySql")!;
builder.Services.AddDbContext<ShopDbContext>(o => o.UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 36))));
builder.Services.AddScoped<ShopService>();
builder.Services.AddScoped<IPasswordHasher<Player>, PasswordHasher<Player>>();
builder.Services.AddControllers().ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = _ => new BadRequestObjectResult(new MessageDto("Dữ liệu gửi lên không hợp lệ")));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
var jwtKey = builder.Configuration["Jwt:Key"]!;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidateAudience = true, ValidAudience = builder.Configuration["Jwt:Audience"],
        NameClaimType = ClaimTypes.Name, RoleClaimType = ClaimTypes.Role,
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateLifetime = true, ClockSkew = TimeSpan.Zero
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = context => { if (context.Request.Cookies.TryGetValue("gam106_auth", out var token)) context.Token = token; return Task.CompletedTask; },
        OnTokenValidated = async context =>
        {
            var idValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var version = context.Principal?.FindFirstValue("token_version");
            if (!int.TryParse(idValue, out var id) || !int.TryParse(version, out var tokenVersion)) { context.Fail("Phiên đăng nhập không hợp lệ"); return; }
            var db = context.HttpContext.RequestServices.GetRequiredService<ShopDbContext>();
            var player = await db.Players.AsNoTracking().Where(x => x.PlayerId == id).Select(x => new { x.IsLocked, x.TokenVersion }).SingleOrDefaultAsync();
            if (player is null) context.Fail("Tài khoản không còn tồn tại");
            else if (player.IsLocked) context.Fail("Tài khoản đã bị khóa");
            else if (player.TokenVersion != tokenVersion) context.Fail("Phiên đăng nhập đã hết hạn hoặc bị thu hồi");
        },
        OnChallenge = async context =>
        {
            context.HandleResponse(); context.Response.StatusCode = StatusCodes.Status401Unauthorized; context.Response.ContentType = "application/json; charset=utf-8";
            var message = context.AuthenticateFailure?.Message is "Tài khoản đã bị khóa" or "Phiên đăng nhập đã hết hạn hoặc bị thu hồi" ? context.AuthenticateFailure.Message : "Bạn cần đăng nhập để thực hiện thao tác này";
            await context.Response.WriteAsJsonAsync(new MessageDto(message));
        },
        OnForbidden = async context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; context.Response.ContentType = "application/json; charset=utf-8"; await context.Response.WriteAsJsonAsync(new MessageDto("Bạn không có quyền thực hiện thao tác này")); }
    };
});
builder.Services.AddAuthorization();

var app = builder.Build();
app.UseMiddleware<ApiExceptionMiddleware>();
app.UseSwagger(); app.UseSwaggerUI();
app.UseAuthentication(); app.UseAuthorization();
app.MapControllers();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();
    await db.Database.MigrateAsync();
    await SeedData.SeedAsync(db);
}
await app.RunAsync();
