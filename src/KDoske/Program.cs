using System.Threading.RateLimiting;
using KDoske.Data;
using KDoske.Games;
using KDoske.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Render сообщает порт через переменную PORT.
if (builder.Configuration["PORT"] is { Length: > 0 } port) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
builder.WebHost.ConfigureKestrel(o => { o.Limits.MaxRequestBodySize = 64 * 1024; o.AddServerHeader = false; });

var connection = builder.Configuration["DATABASE_URL"] ?? builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Не задан адрес базы данных DATABASE_URL.");
builder.Services.AddDbContext<AppDb>(o =>
    o.UseNpgsql(ConnectionStrings.Normalize(connection), n => n.EnableRetryOnFailure(4)));
builder.Services.AddDataProtection().SetApplicationName("k-doske").PersistKeysToDbContext<AppDb>();

builder.Services.AddSingleton<Clock>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<GameEngine, NightGame>();
builder.Services.AddSingleton<GameEngine, BoardGame>();
builder.Services.AddSingleton<GameEngine, MemoryGame>();
builder.Services.AddSingleton<GameCatalog>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<GameService>();
builder.Services.AddScoped<AchievementService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "kd_auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromDays(30);
    o.LoginPath = "/login";
    o.AccessDeniedPath = "/login";
    o.ReturnUrlParameter = "returnUrl";
    // После смены пароля или удаления аккаунта старая cookie не работает.
    o.Events.OnValidatePrincipal = async c =>
    {
        var db = c.HttpContext.RequestServices.GetRequiredService<AppDb>();
        var id = c.Principal?.UserId();
        var stamp = c.Principal?.FindFirst("stamp")?.Value;
        if (id is null || !await db.Users.AnyAsync(u => u.Id == id && u.SecurityStamp == stamp)) c.RejectPrincipal();
    };
});
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(o => { o.HeaderName = "X-CSRF"; o.Cookie.Name = "kd_csrf"; });
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizePage("/Planner");
    o.Conventions.AuthorizePage("/Profile");
    o.Conventions.AuthorizePage("/Moderation");
});
builder.Services.AddRouting(o => o.LowercaseUrls = true);
builder.Services.AddResponseCompression();

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});
// Предел на один адрес щедрый: у целого класса в школе адрес может быть общий.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c =>
    {
        var ip = c.Connection.RemoteIpAddress?.ToString() ?? "?";
        if (!HttpMethods.IsPost(c.Request.Method)) return RateLimitPartition.GetNoLimiter("get");
        var account = c.Request.Path.StartsWithSegments("/login") || c.Request.Path.StartsWithSegments("/register")
            || c.Request.Path.StartsWithSegments("/recover");
        return RateLimitPartition.GetFixedWindowLimiter((account ? "a:" : "p:") + ip, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1), PermitLimit = account ? 60 : 900
        });
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<AppDb>().Database.MigrateAsync();

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error/500");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.Use((c, next) =>
{
    var h = c.Response.Headers;
    h.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'";
    h.XContentTypeOptions = "nosniff";
    h["Referrer-Policy"] = "same-origin";
    return next();
});
app.UseResponseCompression();
app.MapStaticAssets().ShortCircuit();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.MapGet("/healthz", () => "ok");

var api = app.MapGroup("/api").AddEndpointFilter(async (context, next) =>
{
    // Запрос должен прийти со страницы сайта, а не с чужой.
    var anti = context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>();
    if (!await anti.IsRequestValidAsync(context.HttpContext))
        return Results.BadRequest(new { error = "Страница устарела. Обнови её и попробуй снова." });
    try { return await next(context); }
    catch (BadMoveException e) { return Results.BadRequest(new { error = e.Message }); }
});

api.MapPost("/games/{kind}/start", async (string kind, HttpContext http, GameService games) =>
    await games.Start(kind, http.User.UserId()) is { } r ? Results.Json(r) : Results.NotFound());

api.MapPost("/games/{id:guid}/move", async (Guid id, GameMove move, HttpContext http, GameService games) =>
    await games.Move(id, move, http.User.UserId()) is { } r ? Results.Json(r)
        : Results.NotFound(new { error = "Игра не найдена. Начни новую." }));

api.MapPost("/stories/{id}/finish", async (string id, int[] path, HttpContext http, AppDb db, Clock clock) =>
{
    // Сервер сам проходит путь игрока, поэтому конец нельзя приписать себе.
    var ending = path.Length <= 20 ? KDoske.Content.Stories.Find(id)?.Walk(path) : null;
    if (ending is null) return Results.BadRequest(new { error = "Такого пути в истории нет." });
    if (http.User.UserId() is not { } userId) return Results.Json(new { saved = false });
    if (!await db.StoryResults.AnyAsync(r => r.UserId == userId && r.StoryId == id && r.EndingId == ending.Id))
    {
        db.StoryResults.Add(new StoryResult { UserId = userId, StoryId = id, EndingId = ending.Id, CreatedAt = clock.Now });
        try { await db.SaveChangesAsync(); } catch (DbUpdateException) { /* уже записано вторым окном */ }
    }
    return Results.Json(new { saved = true });
});

app.Run();
