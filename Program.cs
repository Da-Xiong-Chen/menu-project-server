using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Npgsql;
using OrderingApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<MenuService>();
builder.Services.AddSingleton<OrderService>();
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(
    builder.Configuration.GetConnectionString("Default") is { Length: > 0 } connectionString
        ? connectionString
        : throw new InvalidOperationException("請設定 ConnectionStrings__Default（PostgreSQL 連線字串）。")));
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

if (builder.Configuration.GetValue<bool>("DailyReset")) builder.Services.AddHostedService<DailyReset>();
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 64 * 1024);

// 同一位訪客每分鐘最多送 10 筆訂單；店家頁每分鐘 60 次，避免有人一直猜管理碼。
// 以 X-Forwarded-For 分辨訪客，這個標頭由 Tailscale Funnel 覆寫。
static string Visitor(HttpContext context) =>
    context.Request.Headers["X-Forwarded-For"].FirstOrDefault() ?? context.Connection.RemoteIpAddress?.ToString() ?? "local";
static RateLimitPartition<string> PerMinute(HttpContext context, int limit) =>
    RateLimitPartition.GetFixedWindowLimiter(Visitor(context), _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = limit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
    });
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("order", context => PerMinute(context, 10));
    options.AddPolicy("staff", context => PerMinute(context, 60));
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(new { error = "操作太頻繁，請一分鐘後再試。" }, token);
    };
});

var app = builder.Build();
await app.Services.GetRequiredService<OrderService>().InitializeAsync();

// 店家頁面的管理碼：沒有設定時，每次啟動產生一組新的並顯示在視窗裡
var staffKey = app.Configuration["Staff:Key"];
var generated = string.IsNullOrWhiteSpace(staffKey);
if (generated) staffKey = RandomNumberGenerator.GetHexString(8, lowercase: true);
var staffKeyBytes = Encoding.UTF8.GetBytes(staffKey!);

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRateLimiter();

var api = app.MapGroup("/api");

// ---- 顧客端 ----
api.MapGet("/menu", (string? category, string? search, MenuService menu) => menu.Search(category, search));

api.MapPost("/orders", async (CreateOrderRequest request, OrderService orders) =>
{
    var (order, error) = await orders.CreateAsync(request);
    return order is null
        ? Results.BadRequest(new { error })
        : Results.Json(order, statusCode: StatusCodes.Status201Created);
}).RequireRateLimiting("order");

// ---- 店家端：需要在標頭帶 X-Staff-Key ----
var staff = api.MapGroup("/staff").RequireRateLimiting("staff").AddEndpointFilter(async (context, next) =>
{
    var key = context.HttpContext.Request.Headers["X-Staff-Key"].ToString();
    return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), staffKeyBytes)
        ? await next(context)
        : Results.Json(new { error = "管理碼不正確。" }, statusCode: StatusCodes.Status401Unauthorized);
});

staff.MapGet("/orders", (OrderStatus? status, OrderService orders) => orders.ListAsync(status));

staff.MapPatch("/orders/{id:int}", async (int id, UpdateStatusRequest request, OrderService orders) =>
    await orders.UpdateStatusAsync(id, request.Status) is { } order
        ? Results.Ok(order)
        : Results.NotFound(new { error = "找不到這筆訂單。" }));

// 不存在的 API 回 404；其他網址交給 React 前端處理
api.MapFallback(() => Results.NotFound(new { error = "沒有這個 API。" }));
app.MapFallbackToFile("index.html");

app.Lifetime.ApplicationStarted.Register(() =>
{
    var url = app.Urls.First().Replace("0.0.0.0", "localhost");
    Console.WriteLine();
    Console.WriteLine($"  點餐頁：{url}/");
    Console.WriteLine($"  店家頁：{url}/staff.html");
    Console.WriteLine(generated ? $"  管理碼：{staffKey}（這次啟動有效）" : "  管理碼：使用設定檔裡的 Staff:Key");
    Console.WriteLine();
});

app.Run();
