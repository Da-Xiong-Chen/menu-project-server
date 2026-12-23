using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using OrderingApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<MenuService>();
builder.Services.AddSingleton<OrderService>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

var app = builder.Build();

// 店家頁面的管理碼：沒有設定時，每次啟動產生一組新的並顯示在視窗裡
var staffKey = app.Configuration["Staff:Key"];
var generated = string.IsNullOrWhiteSpace(staffKey);
if (generated) staffKey = RandomNumberGenerator.GetHexString(8, lowercase: true);
var staffKeyBytes = Encoding.UTF8.GetBytes(staffKey!);

app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("/api");

// ---- 顧客端 ----
api.MapGet("/menu", (string? category, string? search, MenuService menu) => menu.Search(category, search));

api.MapPost("/orders", (CreateOrderRequest request, OrderService orders) =>
{
    var (order, error) = orders.Create(request);
    return order is null
        ? Results.BadRequest(new { error })
        : Results.Json(order, statusCode: StatusCodes.Status201Created);
});

// ---- 店家端：需要在標頭帶 X-Staff-Key ----
var staff = api.MapGroup("/staff").AddEndpointFilter(async (context, next) =>
{
    var key = context.HttpContext.Request.Headers["X-Staff-Key"].ToString();
    return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), staffKeyBytes)
        ? await next(context)
        : Results.Json(new { error = "管理碼不正確。" }, statusCode: StatusCodes.Status401Unauthorized);
});

staff.MapGet("/orders", (OrderStatus? status, OrderService orders) => orders.List(status));

staff.MapPatch("/orders/{id:int}", (int id, UpdateStatusRequest request, OrderService orders) =>
    orders.UpdateStatus(id, request.Status) is { } order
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
