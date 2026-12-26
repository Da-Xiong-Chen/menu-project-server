using Npgsql;

namespace OrderingApi;

/// <summary>建立、查詢與更新訂單，資料保存在 PostgreSQL。</summary>
public class OrderService(MenuService menu, NpgsqlDataSource database)
{
    public const int MaxTable = 100;
    public const int MaxQuantity = 20;
    private const int DiscountThreshold = 260;
    private const int DiscountAmount = 15;

    /// <summary>第一次啟動時建立資料表。資料庫還沒準備好時會等待，最多約一分鐘。</summary>
    public async Task InitializeAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var command = database.CreateCommand("""
                    CREATE TABLE IF NOT EXISTS orders (
                        id             integer     GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                        table_number   integer     NOT NULL CHECK (table_number > 0),
                        original_total integer     NOT NULL,
                        discount       integer     NOT NULL,
                        total          integer     NOT NULL CHECK (total = original_total - discount),
                        status         text        NOT NULL CHECK (status IN ('Pending', 'Preparing', 'Completed', 'Cancelled')),
                        created_at     timestamptz NOT NULL
                    );
                    CREATE TABLE IF NOT EXISTS order_lines (
                        order_id     integer NOT NULL REFERENCES orders (id) ON DELETE CASCADE,
                        menu_item_id integer NOT NULL,
                        name         text    NOT NULL,
                        unit_price   integer NOT NULL,
                        quantity     integer NOT NULL CHECK (quantity > 0),
                        PRIMARY KEY (order_id, menu_item_id)
                    );
                    CREATE INDEX IF NOT EXISTS orders_status_idx ON orders (status, id DESC);
                    """);
                await command.ExecuteNonQueryAsync();
                return;
            }
            // 連不上，或資料庫正在啟動
            catch (NpgsqlException error) when (attempt < 30 && error.IsTransient)
            {
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }

    /// <summary>檢查內容並建立訂單；有問題時回傳錯誤訊息。</summary>
    public async Task<(Order? Order, string? Error)> CreateAsync(CreateOrderRequest request)
    {
        if (request.TableNumber is < 1 or > MaxTable)
            return (null, $"桌號請輸入 1 到 {MaxTable}。");

        if (request.Items is not { Count: > 0 })
            return (null, "您還沒有點選任何餐點。");

        // 先逐項檢查再合併，避免負數互相抵銷
        if (request.Items.Any(item => item is null || item.Quantity is < 1 or > MaxQuantity))
            return (null, $"每項餐點的數量請介於 1 到 {MaxQuantity}。");

        var lines = new List<OrderLine>();
        foreach (var group in request.Items.GroupBy(item => item.MenuItemId))
        {
            if (menu.Find(group.Key) is not { } menuItem)
                return (null, $"找不到編號 {group.Key} 的餐點。");

            var quantity = group.Sum(item => (long)item.Quantity);
            if (quantity > MaxQuantity)
                return (null, $"每項餐點的數量請介於 1 到 {MaxQuantity}。");

            lines.Add(new OrderLine(menuItem.Id, $"{menuItem.Title} {menuItem.Chinese}".Trim(), menuItem.Price, (int)quantity));
        }

        var originalTotal = lines.Sum(line => line.Subtotal);
        var discount = originalTotal >= DiscountThreshold ? DiscountAmount : 0;
        var total = originalTotal - discount;

        // 訂單與明細放在同一個交易，要嘛全部寫入，要嘛都不寫入
        await using var connection = await database.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        int id;
        DateTimeOffset createdAt;
        await using (var insertOrder = new NpgsqlCommand("""
            INSERT INTO orders (table_number, original_total, discount, total, status, created_at)
            VALUES ($1, $2, $3, $4, $5, now())
            RETURNING id, created_at;
            """, connection, transaction))
        {
            insertOrder.Parameters.Add(new() { Value = request.TableNumber });
            insertOrder.Parameters.Add(new() { Value = originalTotal });
            insertOrder.Parameters.Add(new() { Value = discount });
            insertOrder.Parameters.Add(new() { Value = total });
            insertOrder.Parameters.Add(new() { Value = nameof(OrderStatus.Pending) });
            await using var reader = await insertOrder.ExecuteReaderAsync();
            await reader.ReadAsync();
            id = reader.GetInt32(0);
            createdAt = reader.GetFieldValue<DateTimeOffset>(1);
        }

        // 所有明細用一次來回寫入
        await using (var batch = new NpgsqlBatch(connection, transaction))
        {
            foreach (var line in lines)
            {
                batch.BatchCommands.Add(new NpgsqlBatchCommand("""
                    INSERT INTO order_lines (order_id, menu_item_id, name, unit_price, quantity)
                    VALUES ($1, $2, $3, $4, $5);
                    """)
                {
                    Parameters =
                    {
                        new() { Value = id },
                        new() { Value = line.MenuItemId },
                        new() { Value = line.Name },
                        new() { Value = line.UnitPrice },
                        new() { Value = line.Quantity }
                    }
                });
            }
            await batch.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        return (new Order(id, request.TableNumber, lines, originalTotal, discount, total, OrderStatus.Pending, createdAt), null);
    }

    /// <summary>清空所有訂單並從 1 號重新編號（線上展示版每天執行一次）。</summary>
    public async Task ClearAsync()
    {
        await using var command = database.CreateCommand("TRUNCATE orders, order_lines RESTART IDENTITY;");
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>最新的訂單排在最前面。</summary>
    public Task<List<Order>> ListAsync(OrderStatus? status) =>
        status is null
            ? ReadAsync("", null)
            : ReadAsync("WHERE o.status = $1", status.Value.ToString());

    public async Task<Order?> UpdateStatusAsync(int id, OrderStatus status)
    {
        await using (var command = database.CreateCommand("UPDATE orders SET status = $1 WHERE id = $2;"))
        {
            command.Parameters.Add(new() { Value = status.ToString() });
            command.Parameters.Add(new() { Value = id });
            if (await command.ExecuteNonQueryAsync() == 0) return null;
        }

        return (await ReadAsync("WHERE o.id = $1", id)).SingleOrDefault();
    }

    // where 只使用上面寫好的固定條件，外部傳入的值一律走參數
    private async Task<List<Order>> ReadAsync(string where, object? value)
    {
        await using var command = database.CreateCommand($"""
            SELECT o.id, o.table_number, o.original_total, o.discount, o.total, o.status, o.created_at,
                   l.menu_item_id, l.name, l.unit_price, l.quantity
            FROM orders o
            JOIN order_lines l ON l.order_id = o.id
            {where}
            ORDER BY o.id DESC, l.menu_item_id;
            """);
        if (value is not null) command.Parameters.Add(new() { Value = value });

        var orders = new List<Order>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var id = reader.GetInt32(0);
            if (orders.Count == 0 || orders[^1].Id != id)
                orders.Add(new Order(id, reader.GetInt32(1), [], reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4),
                    Enum.Parse<OrderStatus>(reader.GetString(5)), reader.GetFieldValue<DateTimeOffset>(6)));

            orders[^1].Lines.Add(new OrderLine(reader.GetInt32(7), reader.GetString(8), reader.GetInt32(9), reader.GetInt32(10)));
        }

        return orders;
    }
}
