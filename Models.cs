namespace OrderingApi;

/// <summary>菜單上的一項餐點。</summary>
public record MenuItem(int Id, string Title, string Chinese, string Descrip, int Price, string Img, string Category);

/// <summary>訂單狀態：待處理 → 製作中 → 已完成，或取消。</summary>
public enum OrderStatus { Pending, Preparing, Completed, Cancelled }

/// <summary>訂單裡的一項餐點；名稱與單價記錄下單當時的內容。</summary>
public record OrderLine(int MenuItemId, string Name, int UnitPrice, int Quantity)
{
    public int Subtotal => UnitPrice * Quantity;
}

public record Order(
    int Id,
    int TableNumber,
    List<OrderLine> Lines,
    int OriginalTotal,
    int Discount,
    int Total,
    OrderStatus Status,
    DateTimeOffset CreatedAt);

// 前端傳進來的資料。只收餐點編號與數量，價格一律由後端計算。
public record CreateOrderRequest(int TableNumber, List<CreateOrderItem>? Items);
public record CreateOrderItem(int MenuItemId, int Quantity);
public record UpdateStatusRequest(OrderStatus Status);
