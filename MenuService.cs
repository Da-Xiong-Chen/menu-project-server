using System.Text.Json;

namespace OrderingApi;

/// <summary>啟動時從 Data/menu.json 載入菜單，並提供分類與關鍵字查詢。</summary>
public class MenuService
{
    private readonly List<MenuItem> _items;

    public MenuService(IWebHostEnvironment env)
    {
        var path = Path.Combine(env.ContentRootPath, "Data", "menu.json");
        _items = JsonSerializer.Deserialize<List<MenuItem>>(File.ReadAllText(path), JsonSerializerOptions.Web)
                 ?? throw new InvalidOperationException("menu.json 沒有內容");
    }

    public MenuItem? Find(int id) => _items.FirstOrDefault(item => item.Id == id);

    public IEnumerable<MenuItem> Search(string? category, string? keyword)
    {
        IEnumerable<MenuItem> result = _items;

        if (!string.IsNullOrWhiteSpace(category))
            result = result.Where(item => item.Category.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var word = keyword.Trim();
            result = result.Where(item =>
                item.Title.Contains(word, StringComparison.OrdinalIgnoreCase) ||
                item.Chinese.Contains(word, StringComparison.OrdinalIgnoreCase));
        }

        return result;
    }
}
