using System.Globalization;
using Microsoft.Data.Sqlite;

namespace OrderingApi;

/// <summary>建立、查詢與更新訂單，資料保存在 SQLite（Data/ordering.db）。</summary>
public class OrderService
{
    public const int MaxTable = 100;
    public const int MaxQuantity = 20;
    private const int DiscountThreshold = 260;
    private const int DiscountAmount = 15;

    private readonly MenuService _menu;
    private readonly string _connectionString;

    public OrderService(MenuService menu, IWebHostEnvironment env)
    {
        _menu = menu;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(env.ContentRootPath, "Data", "ordering.db"),
            ForeignKeys = true
        }.ToString();

        // 第一次啟動時建立資料表
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Orders (
                Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                TableNumber   INTEGER NOT NULL,
                OriginalTotal INTEGER NOT NULL,
                Discount      INTEGER NOT NULL,
                Total         INTEGER NOT NULL,
                Status        TEXT    NOT NULL,
                CreatedAt     TEXT    NOT NULL
            );
            CREATE TABLE IF NOT EXISTS OrderLines (
                OrderId    INTEGER NOT NULL REFERENCES Orders(Id),
                MenuItemId INTEGER NOT NULL,
                Name       TEXT    NOT NULL,
                UnitPrice  INTEGER NOT NULL,
                Quantity   INTEGER NOT NULL,
                PRIMARY KEY (OrderId, MenuItemId)
            );
            """;
        command.ExecuteNonQuery();
    }

    /// <summary>檢查內容並建立訂單；有問題時回傳錯誤訊息。</summary>
    public (Order? Order, string? Error) Create(CreateOrderRequest request)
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
            if (_menu.Find(group.Key) is not { } menuItem)
                return (null, $"找不到編號 {group.Key} 的餐點。");

            var quantity = group.Sum(item => (long)item.Quantity);
            if (quantity > MaxQuantity)
                return (null, $"每項餐點的數量請介於 1 到 {MaxQuantity}。");

            lines.Add(new OrderLine(menuItem.Id, $"{menuItem.Title} {menuItem.Chinese}".Trim(), menuItem.Price, (int)quantity));
        }

        var originalTotal = lines.Sum(line => line.Subtotal);
        var discount = originalTotal >= DiscountThreshold ? DiscountAmount : 0;

        var total = originalTotal - discount;
        var createdAt = DateTimeOffset.Now;

        // 訂單與明細放在同一個交易，要嘛全部寫入，要嘛都不寫入
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        using var insertOrder = connection.CreateCommand();
        insertOrder.Transaction = transaction;
        insertOrder.CommandText = """
            INSERT INTO Orders (TableNumber, OriginalTotal, Discount, Total, Status, CreatedAt)
            VALUES ($table, $original, $discount, $total, $status, $createdAt);
            SELECT last_insert_rowid();
            """;
        insertOrder.Parameters.AddWithValue("$table", request.TableNumber);
        insertOrder.Parameters.AddWithValue("$original", originalTotal);
        insertOrder.Parameters.AddWithValue("$discount", discount);
        insertOrder.Parameters.AddWithValue("$total", total);
        insertOrder.Parameters.AddWithValue("$status", nameof(OrderStatus.Pending));
        insertOrder.Parameters.AddWithValue("$createdAt", createdAt.ToString("O", CultureInfo.InvariantCulture));
        var id = Convert.ToInt32(insertOrder.ExecuteScalar());

        foreach (var line in lines)
        {
            using var insertLine = connection.CreateCommand();
            insertLine.Transaction = transaction;
            insertLine.CommandText = """
                INSERT INTO OrderLines (OrderId, MenuItemId, Name, UnitPrice, Quantity)
                VALUES ($order, $item, $name, $price, $quantity);
                """;
            insertLine.Parameters.AddWithValue("$order", id);
            insertLine.Parameters.AddWithValue("$item", line.MenuItemId);
            insertLine.Parameters.AddWithValue("$name", line.Name);
            insertLine.Parameters.AddWithValue("$price", line.UnitPrice);
            insertLine.Parameters.AddWithValue("$quantity", line.Quantity);
            insertLine.ExecuteNonQuery();
        }

        transaction.Commit();
        return (new Order(id, request.TableNumber, lines, originalTotal, discount, total, OrderStatus.Pending, createdAt), null);
    }

    /// <summary>最新的訂單排在最前面。</summary>
    public List<Order> List(OrderStatus? status) =>
        status is null
            ? Read("", null)
            : Read("WHERE o.Status = $value", status.Value.ToString());

    public Order? UpdateStatus(int id, OrderStatus status)
    {
        using (var connection = Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE Orders SET Status = $status WHERE Id = $id;";
            command.Parameters.AddWithValue("$status", status.ToString());
            command.Parameters.AddWithValue("$id", id);
            if (command.ExecuteNonQuery() == 0) return null;
        }

        return Read("WHERE o.Id = $value", id).Single();
    }

    // where 只使用上面寫好的固定條件，外部傳入的值一律走參數
    private List<Order> Read(string where, object? value)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT o.Id, o.TableNumber, o.OriginalTotal, o.Discount, o.Total, o.Status, o.CreatedAt,
                   l.MenuItemId, l.Name, l.UnitPrice, l.Quantity
            FROM Orders o
            JOIN OrderLines l ON l.OrderId = o.Id
            {where}
            ORDER BY o.Id DESC, l.MenuItemId;
            """;
        if (value is not null) command.Parameters.AddWithValue("$value", value);

        var orders = new List<Order>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            if (orders.Count == 0 || orders[^1].Id != id)
                orders.Add(new Order(id, reader.GetInt32(1), [], reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4),
                    Enum.Parse<OrderStatus>(reader.GetString(5)),
                    DateTimeOffset.Parse(reader.GetString(6), CultureInfo.InvariantCulture)));

            orders[^1].Lines.Add(new OrderLine(reader.GetInt32(7), reader.GetString(8), reader.GetInt32(9), reader.GetInt32(10)));
        }

        return orders;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
