# Microsoft Entra ID 設定與首次開通

目前系統使用本機員工編號／密碼及 Cookie 登入，尚未在公司 Microsoft Entra 租戶建立 App Registration。此文件記錄未來接回 Entra 時的設定方向；App Registration 是 Entra 端的應用程式識別與權限設定，不是建立或部署 API 程式碼。建議分別建立 `ApprovalFlow API` 及 `ApprovalFlow Web` 兩個登錄。切換登入方式前，需另行設計本機帳號與 Entra Object ID 的安全綁定，不能直接套用下方舊版 Entra 首次登入流程。

## 開通前需向公司管理員取得

- Microsoft Entra Directory (tenant) ID。
- API App Registration 的 Application (client) ID。
- SPA App Registration 的 Application (client) ID；若公司政策允許，可與 API 共用同一 App Registration。
- 首位系統管理員的公司帳號、員工編號及該使用者的 Entra Object ID。Object ID 可從 Entra 管理中心使用者頁面取得，必須是使用者物件的 ID，不是應用程式 ID。
- 正式環境的 HTTPS 網址、正式 SQL Server 連線及部署位置。

首位管理員已確認為目前操作者，員工編號 `112011`；該編號已出現在本機名冊，對應「軟體開發部」，資料沒有待確認旗標。尚待確認其 Entra 使用者 Object ID 及公司租戶／應用程式設定。不要將 Token、Client Secret 或含機密連線字串寫入版控、預覽檔或稽核備註。

## 建立 API App Registration

建立登錄需要租戶允許使用者註冊應用程式，或帳號具有可管理應用程式的角色（例如 Application Developer／Application Administrator）。若入口沒有「New registration」或送出時被拒絕，請公司的 Entra 管理員代建兩個登錄並提供 Overview 上的 Tenant ID、API Client ID、SPA Client ID；Microsoft 的[單頁應用程式設定指南](https://learn.microsoft.com/en-us/entra/identity-platform/scenario-spa-app-configuration)列出相關角色及前置資料。

1. 在 Microsoft Entra 管理中心建立單一租戶應用程式，例如 `ApprovalFlow API`。
2. 記錄 Directory (tenant) ID 與 Application (client) ID。
3. 在 **Expose an API** 設定 Application ID URI `api://<API client ID>`，新增 delegated scope `access_as_user`。
4. 在 **App roles** 新增 `ApprovalFlow Administrator`，Value 為 `ApprovalFlow.Admin`，Allowed member types 選 Users/Groups。
5. 先建立管理員角色指派所需的群組或指派對象。首位管理員稍後完成本機人員配對後，將其公司帳號（或受控管理員群組）指派到此 App Role。

## 建立 SPA App Registration

1. 建立單一租戶 SPA 應用程式，或使用公司批准的共用 API App Registration。
2. 在 **Authentication** 加入 Single-page application Redirect URI。正式 URI 範例：`https://approvalflow.company.com/`。
3. 本機需要實際登入測試時加入 `http://localhost:5099/` 或 `http://localhost:5173/`，並使用與實際 API 對應的設定啟動；前端的設定入口見 [正式操作畫面](frontend-ui.md)。
4. 在 **API permissions** 加入 API 的 delegated `access_as_user` scope，並依公司同意流程完成 consent。

建議先建立 API 登錄，再建立 SPA 登錄：API 登錄會提供 API Client ID 與 Scope；SPA 登錄需在 **API permissions > Add a permission > My APIs** 選取該 API，加入 `access_as_user` delegated permission。Microsoft 文件也以兩個登錄說明此 SPA 呼叫自訂 API 的情境。[API 權限設定](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-configure-app-access-web-apis)

完成 Entra 登錄設定本身不會切換目前本機帳密登入。尚未有真實 Tenant ID、Client ID 及 Redirect URI；需先規劃並實作認證方式切換，才能進行公司帳號登入驗收。

## 設定執行環境

正式環境使用部署平台的環境變數或受控 Secret Store，不修改版控的 `appsettings.json`：

```text
AzureAd__Instance=https://login.microsoftonline.com/
AzureAd__TenantId=<Directory tenant ID>
AzureAd__ClientId=<API app client ID>
AzureAd__Audience=api://<API app client ID>
Frontend__ClientId=<SPA app client ID>
Frontend__ApiScope=api://<API app client ID>/access_as_user
ConnectionStrings__ApprovalFlow=<正式 SQL Server 連線字串>
```

若 SPA 與 API 共用 App Registration，可讓 `Frontend__ClientId` 使用 API Client ID。設定完成後重啟網站，確認 `GET /api/ui/config` 回傳 `configured: true`；此端點只公開登入所需的非機密識別值，不回傳 Secret。Production 必須使用有效 HTTPS URI；正式環境不應用 Development 環境啟動。

本機 LocalDB 登入設定只有在取得公司核准的測試 App Registration 資料後再設定。本專案已設定 User Secrets，可在專案根目錄執行下列命令；值只寫入目前 Windows 使用者的本機 Secret Store，不提交到版控：

```powershell
dotnet user-secrets set "AzureAd:TenantId" "<Directory tenant ID>" --project src/ApprovalFlow.Web
dotnet user-secrets set "AzureAd:ClientId" "<API app client ID>" --project src/ApprovalFlow.Web
dotnet user-secrets set "AzureAd:Audience" "api://<API app client ID>" --project src/ApprovalFlow.Web
dotnet user-secrets set "Frontend:ClientId" "<SPA app client ID>" --project src/ApprovalFlow.Web
dotnet user-secrets set "Frontend:ApiScope" "api://<API app client ID>/access_as_user" --project src/ApprovalFlow.Web
```

正式資料庫連線維持 `appsettings.json` 內的 LocalDB 值；不要設定正式 `ConnectionStrings:ApprovalFlow` 到 User Secrets，避免誤將本機測試指向正式資料庫。真實 Tenant／Client ID 尚未提供，因此以上命令目前沒有執行。

## 未來接回 Entra 時的身份切換待辦

本機帳密目前由 `Users.IsSystemAdministrator` 授權，首位管理員 `112011` 已開通。以下 Entra 步驟尚未執行，也不應直接取代現行本機登入：

1. 建立 API 與 SPA App Registration，完成 delegated scope 及管理員角色指派。
2. 設計現有本機帳號如何經本人驗證綁定 Entra Object ID；禁止僅以相同 Email 自動綁定。
3. 決定轉換期間是否保留兩種登入方式、管理員角色如何對應，並實作與驗證帳號鎖定、Cookie／Bearer 權限、稽核及復原流程。
4. 完成認證方式切換後，再進行公司帳號登入及權限驗收。

## 驗收檢查

- 本機登入驗收請依 [公司人員匯入與帳密登入說明](personnel-import-preview.md) 執行。
- Entra 登錄設定完成後，還需先完成上述身份切換設計；此文件目前不代表 Entra 登入已實作或啟用。
- 不記錄或分享完整 Access Token。檢查日誌與畫面截圖時遮蔽個人資料。

## 官方參考

- [Microsoft Identity Web：保護 ASP.NET Core Web API](https://learn.microsoft.com/en-us/entra/msidweb/getting-started/quickstart-webapi)
- [Microsoft Identity Web 授權](https://learn.microsoft.com/en-us/entra/msidweb/authentication/authorization)
- [註冊並公開 Web API](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-configure-app-expose-web-apis)
- [MSAL Browser 初始化](https://learn.microsoft.com/en-us/entra/msal/javascript/browser/initialization)
- [MSAL Browser 使用者登入](https://learn.microsoft.com/en-us/entra/msal/javascript/browser/login-user)
