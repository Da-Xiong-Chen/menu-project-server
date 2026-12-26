# 點餐機系統後端（C#／ASP.NET Core）

提供菜單、接收訂單，並附一個店家查看訂單的頁面。`wwwroot` 裡已放好建置完成的 React 前端，啟動後就能直接點餐。

## 執行

需要 [Docker Desktop](https://www.docker.com/products/docker-desktop/)，網站和 PostgreSQL 會一起啟動：

```powershell
docker compose up --build
```

- 點餐頁：<http://localhost:5080/>
- 店家頁：<http://localhost:5080/staff.html>
- 管理碼會顯示在視窗的 `web` 訊息裡，每次啟動都會換一組。

想固定管理碼，啟動前先設定（請勿把管理碼寫進 GitHub）：

```powershell
$env:STAFF_KEY = '自己取一組'
docker compose up --build
```

想直接從原始碼執行時，另外需要 .NET 10 SDK：

```powershell
docker compose up -d --wait db
$env:ConnectionStrings__Default = 'Host=127.0.0.1;Port=5434;Database=ordering;Username=ordering;Password=ordering-local'
dotnet run
```

## 檔案

| 檔案 | 內容 |
| --- | --- |
| `Program.cs` | API 路由與管理碼檢查 |
| `MenuService.cs` | 讀取菜單、分類與搜尋 |
| `OrderService.cs` | 檢查訂單、計算金額、寫入 PostgreSQL |
| `DailyReset.cs` | 線上展示版每天清空訂單，設定 `DailyReset=true` 才啟用 |
| `Models.cs` | 資料格式 |
| `Data/menu.json` | 菜單，改完重新啟動即可 |
| `docker-compose.yml` | 網站與 PostgreSQL 17 的啟動設定，資料表在第一次啟動時自動建立 |
| `frontend-changes/` | 對 [`menu-project-client`](https://github.com/Da-Xiong-Chen/menu-project-client) 修改過的原始檔 |

新增或改價時，前端 `src/pages/order/data.js` 也要一起改，因為點餐頁的品項列表仍寫在前端。

## API

| 方法 | 路徑 | 用途 |
| --- | --- | --- |
| GET | `/api/menu?category=HotPot&search=牛` | 查詢菜單 |
| POST | `/api/orders` | 建立訂單 |
| GET | `/api/staff/orders?status=Pending` | 店家查詢訂單 |
| PATCH | `/api/staff/orders/{id}` | 店家更新狀態 |

店家的 API 需要在標頭帶 `X-Staff-Key`。狀態有 `Pending`、`Preparing`、`Completed`、`Cancelled`。

建立訂單只送桌號、餐點編號與數量，金額由後端計算（滿 260 元折 15 元）：

```json
{ "tableNumber": 12, "items": [{ "menuItemId": 1, "quantity": 2 }] }
```

## 目前的範圍

學習展示用，以 AI 協作完成。訂單存在 PostgreSQL，訂單與明細在同一個交易寫入；同一位訪客每分鐘最多送 10 筆。沒有線上付款，桌號由顧客自行輸入。
