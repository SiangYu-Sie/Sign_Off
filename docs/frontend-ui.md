# 正式操作畫面

ApprovalFlow 前端位於 `src/ApprovalFlow.Web/ClientApp`，使用 Vite 建置，產出檔案由 ASP.NET Core 的 `wwwroot` 直接提供。登入使用員工編號及本機密碼；同源 HttpOnly Cookie 維持登入，寫入 API 帶有 CSRF Token。

## 已完成畫面

- 本機帳密登入、首次登入強制設定密碼與示範資料預覽入口
- 今日工作台、待辦數量與最近申請
- 我的申請、類型／狀態／關鍵字篩選及 CSV 匯出
- 我的待辦與已辦紀錄
- 請假／請購案件內容與多輪簽核時間軸
- 同意、退回、駁回與同仁名單轉簽操作
- 請假完整編輯、台北工作時數預估與工作代理人搜尋
- 請購完整編輯、明細增刪、即時小計／總額及總經理門檻提示
- 草稿儲存、退回案件補件、附件上傳／刪除／掃描狀態及確認送出
- 流程庫、版本化流程設計器、通用欄位條件及發布操作
- 請假／請購表單選擇已發布流程並預覽簽核路線
- 桌面、平板與手機響應式版面

預覽資料由使用者在登入畫面主動啟用，不會寫入 API 或資料庫。

## 未來 Microsoft Entra SPA 設定

目前登入未使用 Entra。以下是未來切換為 Entra 登入時的參考；完成 Redirect URI 尚不足以啟用 Entra，API 身分繫結及授權轉換也需先實作。SPA 使用 Authorization Code Flow with PKCE。屆時在 Entra App Registration 的 **Authentication** 中新增 Single-page application Redirect URI：

```text
https://approvalflow.company.com/
```

本機開發可另加：

```text
http://localhost:5099/
http://localhost:5173/
```

設定 IIS 環境變數：

```text
AzureAd__TenantId={tenant-guid}
AzureAd__ClientId={api-app-client-guid}
AzureAd__Audience=api://{api-app-client-guid}
Frontend__ClientId={spa-client-guid}
Frontend__ApiScope=api://{api-app-client-guid}/access_as_user
```

若 SPA 與 API 使用同一個 App Registration，可省略 `Frontend__ClientId`，系統會使用 `AzureAd__ClientId`。若未設定 `Frontend__ApiScope`，系統會由 `AzureAd__Audience` 組成 `access_as_user` scope。

Microsoft 官方參考：

- [MSAL Browser 初始化](https://learn.microsoft.com/en-us/entra/msal/javascript/browser/initialization)
- [MSAL Browser 使用者登入](https://learn.microsoft.com/en-us/entra/msal/javascript/browser/login-user)
- [MSAL Browser 套件說明](https://learn.microsoft.com/en-us/entra/msal/javascript/browser/about-msal-browser)

## 本機前端開發

啟動 API：

```powershell
dotnet run --project src/ApprovalFlow.Web --urls http://localhost:5099
```

另一個終端機啟動 Vite：

```powershell
cd src/ApprovalFlow.Web/ClientApp
npm install
npm run dev
```

Vite 會將 `/api` 與 `/health` 代理至 `http://localhost:5099`。

建立正式資產：

```powershell
cd src/ApprovalFlow.Web/ClientApp
npm ci
npm run build
```

正式資產輸出至 `src/ApprovalFlow.Web/wwwroot`。Release publish 會自動執行 `npm ci` 與 `npm run build`。

## UI 自動驗證

瀏覽器 smoke test 位於 `tests/ui_smoke.py`，涵蓋：

- 桌面與手機預覽模式
- 工作台、我的申請篩選及唯讀案件詳情
- 退回請購編輯、明細增刪、總額與簽核門檻
- 待辦詳情、簽核確認視窗與轉簽同仁名單
- 請假內容、代理人、工作時數、草稿、附件與送出
- 流程庫、流程關卡新增、表單欄位條件及預覽發布
- 桌面請假／請購及手機請假編輯器視覺截圖
- Browser console error 檢查
- 員工編號空白密碼首登後強制設定新密碼，設定前 API 存取被拒

測試會將截圖輸出至 `tests/ui-artifacts`。

## 簽核結果不明時的重試

時間軸現在會依案件記錄顯示轉簽來源、最近一次退回的工作，以及本輪是補件續簽或因條件變更從第一關重簽。轉簽後保留原關卡名稱；畫面不顯示內部關卡 GUID。舊歷程缺關聯資料時保留既有事件，不推測來源。

同意、退回、駁回及轉簽在送出前保存原內容、版本與操作識別碼。網路中斷或伺服器錯誤時，內容會鎖定並提供「重試並確認結果」；關閉視窗再開啟或重新整理頁面仍會沿用同一筆操作。待辦頁另顯示「尚未確認的操作」，可處理已從待辦移除但尚未收到確認的工作。確認成功後才移除該暫存，後續待辦載入失敗不會被當成簽核失敗。

暫存依登入人員與工作區分，存於分頁的 `sessionStorage`，關閉分頁或清除暫存後不再提供恢復入口。明確的欄位／前置條件拒絕，以及沒有成功收據的版本衝突，允許結束原操作後重新填寫；結果不明時維持原操作。

- `node --test tests/approval_operations.test.mjs`：驗證重試資料保留、使用者隔離及儲存失敗時不產生不可恢復操作。
- `py tests/approval_retry_ui.py`：以攔截 API 模擬斷線，驗證桌機／手機在無待辦時仍可恢復原操作，重新整理後 Key、內容及版本不變，確認成功後清除暫存。
- `ApprovalFlow.IntegrationChecks`：以真正 SQL Server 與 HTTP 驗證四種命令、案件推進後的原快照回放、不同內容衝突、同步請求、不同操作者範圍、快照寫入故障整筆回復及舊紀錄處理。

## 權限與登入狀態同步

人員與組織頁已提供新增本機人員、基本資料／部門編輯、待確認篩選及確認說明；手機以單欄表單操作，名冊表格可水平捲動。基本資料、主管與帳號分別儲存，操作期間阻擋同一編輯器的重複送出，衝突時保留輸入並提供重新載入入口。完整規則見 [人員與部門管理](personnel-administration.md)。本輪未執行瀏覽器功能驗收。

待辦 API 的 `taskId`／`taskStatus` 為真實資料欄位；畫面同時相容預覽資料的 `id`／`status`。只有 Pending 的待辦顯示操作按鈕，後端再次核對指派人、申請人、案件／流程狀態及輪次。桌機／手機重試檢查現在從符合真實 DTO 的待辦開啟詳情、送出，再模擬斷線恢復。

密碼重設、停用再啟用等安全狀態變化使舊登入失效；失效時重新取得匿名 CSRF 與登入狀態，回到帳密登入畫面。首次密碼設定期間的一般 API 仍受限制。SQL Server 整合檢查另使用真正 Cookie 登入驗證首次設定、舊設定 Cookie 不可覆寫、密碼重設及重新啟用後舊登入持續失效。

## 表單草稿與版本

表單設計器提供「儲存草稿」與「儲存並發布」。表單庫顯示最新待發布版本及名稱，可直接發布該草稿；建立新版本以最新版本的名稱、說明、欄位與綁定為基礎。正式填寫入口使用已發布版本。

表單及流程管理寫入均攜帶定義的 RowVersion；儲存新版本後發布，改用該次回應的 `definitionRowVersion`。遇到衝突時停用儲存、保留輸入並提供返回重新載入入口。草稿已儲存但發布未確認時，先返回列表確認狀態，避免重新建立同一版本；流程庫也提供直接發布最新草稿的入口。C02 本輪已完成建置，尚未執行並行操作或瀏覽器功能驗收。

C03 的 `workflow_incompatible` 錯誤會在畫面列出流程／表單版本、關卡與欄位。流程草稿尚未儲存時可直接修正輸入；草稿已儲存但發布失敗時，返回列表確認版本，再建立修正版或調整流程。API 錯誤訊息優先顯示 `errors` 的具體內容，避免僅顯示通用標題。是／否欄位的運算子清單不再包含「包含」。本輪尚未執行瀏覽器驗收。

既有動態案件由自身 API 回傳鎖定版本的名稱、說明、欄位與流程，不再套用最新可用表單。畫面保存 `formVersionId`；新申請遇到新版發布時由 API 回傳 409，提示重新開啟。歷史流程選項仍保留名稱，並標示目前不可用的流程，避免被靜默替換。此輪已完成建置，尚未執行新增介面的瀏覽器功能驗收。
