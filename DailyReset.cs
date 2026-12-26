namespace OrderingApi;

/// <summary>線上展示版：每天臺灣時間清晨 4 點清空訂單。設定 DailyReset=true 才會啟用。</summary>
public sealed class DailyReset(OrderService orders, ILogger<DailyReset> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8));
            var next = new DateTimeOffset(now.Date.AddHours(4), TimeSpan.FromHours(8));
            if (next <= now) next = next.AddDays(1);
            await Task.Delay(next - now, stoppingToken);
            try { await orders.ClearAsync(); logger.LogInformation("訂單已清空。"); }
            catch (Exception error) { logger.LogError(error, "訂單清空失敗，明天再試。"); }
        }
    }
}
