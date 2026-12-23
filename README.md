# 點餐機系統後端（C#／ASP.NET Core）

提供菜單、接收訂單，並附一個店家查看訂單的頁面。`wwwroot` 裡已放好建置完成的 React 前端，啟動後就能直接點餐。

## 執行

需要 .NET 10 SDK，第一次執行時要連上網路，會自動下載 SQLite 套件。在這個資料夾開啟 PowerShell：

```powershell
dotnet run
```

- 點餐頁：<http://localhost:5080/>
- 店家頁：<http://localhost:5080/staff.html>
- 管理碼會顯示在 PowerShell 視窗裡，每次啟動都會換一組。

想固定管理碼，啟動前先設定（請勿把管理碼寫進 GitHub）：

```powershell
$env:Staff__Key = '自己取一組'
dotnet run
```

同一個 Wi-Fi 的手機要連線時，改用下面的指令，再用手機開 `http://電腦的IP:5080/`。Windows 可能會詢問是否允許防火牆連線。

```powershell
dotnet run --urls http://0.0.0.0:5080
```

## 檔案

| 檔案 | 內容 |
| --- | --- |
| `Program.cs` | API 路由與管理碼檢查 |
| `MenuService.cs` | 讀取菜單、分類與搜尋 |
| `OrderService.cs` | 檢查訂單、計算金額、保存 |
| `Models.cs` | 資料格式 |
| `Data/menu.json` | 菜單，改完重新啟動即可 |
| `Data/ordering.db` | SQLite 訂單資料庫，第一次啟動時自動建立 |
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

學習展示用，以 AI 協作完成。訂單存在本機的 SQLite，適合單機使用；沒有線上付款，桌號由顧客自行輸入。
