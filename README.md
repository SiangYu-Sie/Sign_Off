# ApprovalFlow 表單簽核系統

ASP.NET Core／C# 表單簽核系統。已完成本機員工編號／密碼登入、組織管理、請假／請購、逐關簽核、多輪退回、待辦／已辦、時間軸、Microsoft Graph Email Outbox，以及附件隔離、背景防毒掃描與安全下載。公司 Entra 整合保留為後續工作。

2026-11-08：第一階段先在既有電腦版 Web 加入打卡／出勤、人事表單、主管簽核與 HR 班表／報表，不做自動計薪；完成 Web 驗收後再進行獨立手機 App。兩邊共用資料和簽核流程。詳見[整體計畫](docs/attendance-system-plan.md)與[專案紀錄](Attendance.Mobile/PROJECT_LOG.md)。

2026-10-28：本機開發與預覽支援 SQLite，不需連接 SQL Server。公司日後使用獨立的 SQL Server 結構，僅建立資料表與系統預設，不轉移 SQLite 使用資料。啟動與切換方式見 [SQLite 本機預覽](docs/sqlite-development.md)。E01 部署準備紀錄見 [E01 驗證紀錄](docs/security-and-release-20261025.md) 與 [IIS 部署說明](docs/production-deployment.md)。

C01～C04、D01～D08 核心功能仍維持 135 項單元測試、368 項整合斷言及桌機／手機驗收通過。既有範圍、重跑命令及限制見 [核心驗收紀錄](docs/acceptance-20261024.md)；較早的「功能驗收待執行」或套件警告為歷史紀錄，以最新紀錄及路線圖為準。

D06／D07 已加入「系統維運 → 簽核期限」：每關啟用才起算期限，提供日曆日／工作日、每週工作日、例外日期、自動催簽及升級通知。首次送出保存政策，轉簽／交接保留期限，退回重送重新起算。催簽與升級開關預設關閉；背景程序每分鐘檢查一次，實際寄信另須啟用 Email。規則見 [通知設定](docs/email-notifications.md#6-逾期催簽與升級通知d07)。

D08 提供「系統維運 → 期間代理」，支援台北日期起訖、重疊及循環防護、附原因取消與歷史追溯。代理只在關卡啟用時套用，已交付工作不因到期或取消而轉移。詳見 [期間代理規則](docs/configurable-workflows.md#期間代理d08)。

## 專案結構

```text
src/
  ApprovalFlow.Web             HTTP API 與電腦版操作畫面
  ApprovalFlow.Application     使用案例與簽核路徑規則
  ApprovalFlow.Domain          領域實體、狀態與商業規則
  ApprovalFlow.Infrastructure  EF Core、SQL Server 與基礎設施
  ApprovalFlow.Contracts       對外 Request／Response 契約
  ApprovalFlow.ImportPreview   公司人員與組織匯入暫存預覽工具
Attendance.Mobile/             獨立的 .NET MAUI 出勤／簽核手機 App
tests/
  ApprovalFlow.UnitTests       領域與流程規則測試
```

## 本機建置

```powershell
dotnet restore ApprovalFlow.sln -m:1
dotnet build ApprovalFlow.sln --no-restore -m:1
dotnet test ApprovalFlow.sln --no-build -m:1
```

目前環境在平行 MSBuild 節點下偶爾會無錯誤退出，因此命令暫時使用 `-m:1`。這不影響應用程式本身。

## 資料庫

動態表單已實作名稱、說明、欄位與流程綁定的版本隔離，設計器可儲存及發布草稿；既有案件沿用建立時版本。詳見 [動態表單設計器](docs/dynamic-form-designer.md)。C01 本輪前後端建置及第 15 個資料移轉已完成，功能驗收待執行。

表單／流程管理已實作定義 RowVersion、發布交易與正式版唯一索引（C02），第 16 個 Migration 已套用本機。既有定義的新增版本、發布及停用 API 現在必須提供 `If-Match`；前端已同步更新，請重新整理頁面。並行與交易回復功能驗收待執行。

發布前相容性檢查（C03）已實作：檢查條件欄位、型別、運算子、比較值及未送出的舊版草稿，送出時再次驗證；不相容回傳 422 與具體問題。表單與流程發布及新草稿建立共用表單代碼交易鎖。本輪無新增 Migration，已建置，功能驗收待執行。

退回重送（C04）依已確認規則實作：一般補件回原關卡原簽核人、主管沿用首次送出快照，流程條件欄位變更時從第一關重簽。關卡、轉簽鏈與重送來源可追溯；第 17／18 個 Migration 保存關聯及快照。詳見 [流程設定與重送規則](docs/configurable-workflows.md)。本輪已建置，功能驗收待執行。

Development 預設使用 SQLite，設定在 `src/ApprovalFlow.Web/appsettings.Development.json`；首次啟動會建立及更新本機資料庫。正式環境使用 SQL Server，請用環境變數或 IIS 設定覆寫 `ConnectionStrings__ApprovalFlow`，不要把正式密碼提交至版本控制。兩種資料庫有各自的 migration；公司空資料庫的建立方式見 [SQLite 本機預覽](docs/sqlite-development.md)。

建立或更新資料庫：

```powershell
dotnet ef database update `
  --project src/ApprovalFlow.Infrastructure `
  --startup-project src/ApprovalFlow.Web `
  --context ApprovalFlowDbContext
```

產生新的 Migration：

```powershell
dotnet ef migrations add MigrationName `
  --project src/ApprovalFlow.Infrastructure `
  --startup-project src/ApprovalFlow.Web `
  --context ApprovalFlowDbContext `
  --output-dir Persistence/Migrations
```

## 啟動 API

```powershell
.\deploy\Start-SqlitePreview.ps1
```

新 SQLite 資料庫的首位管理員是員工編號 `112011`；初次登入將密碼留白，系統會先要求設定個人密碼（至少 12 個字元）。不會自動匯入公司人員；可在管理介面建立本機測試人員。

可用端點：

- `GET /health/live`：應用程式存活檢查
- `GET /health/ready`：資料庫連線及目前資料庫種類檢查
- `GET /api/system/info`：服務版本與環境
- `GET /api/auth/csrf`：取得登入及 API 寫入操作所需的 CSRF Token
- `GET /api/auth/session`：查詢目前登入及首次改密碼狀態
- `POST /api/auth/login`、`POST /api/auth/change-password`、`POST /api/auth/logout`：本機登入、首登設定密碼及登出
- `GET /api/request-types`：第一版表單類型，需要登入
- `GET /api/me`：取得目前本機登入者
- `GET /api/users/directory`：搜尋啟用中的同仁，可依 ID／姓名／Email／部門查詢並排除自己
- `GET /api/workflows/available`：取得指定表單可選擇的已發布簽核流程
- `GET/POST /api/admin/workflows`：管理員查詢或建立流程定義與第一個草稿版本
- `GET /api/admin/workflows/fields`：取得指定表單可用於流程條件的公開欄位
- `POST /api/admin/workflows/{id}/versions`：以既有流程建立新草稿版本
- `POST /api/admin/workflows/{id}/versions/{versionId}/publish`：發布版本並退役前一個版本
- `POST /api/admin/workflows/{id}/disable`：停用流程，不影響既有案件快照
- `GET/POST/PUT /api/admin/organization-units`：部門管理，需要 `ApprovalFlow.Admin`
- `GET/POST/PUT /api/admin/users`：使用者、主管、部門與狀態管理，需要 `ApprovalFlow.Admin`
- `POST/GET/PUT /api/leave-requests`：建立、讀取與更新請假草稿
- `POST/GET/PUT /api/purchase-requests`：建立、讀取與更新請購草稿
- `POST/GET/DELETE /api/requests/{id}/attachments`：附件管理
- `POST /api/requests/{id}/submit`：驗證內容並產生實際簽核關卡
- `GET /api/requests/mine`：依類型、狀態、建立時間與關鍵字查詢登入者自己的申請
- `GET /api/requests/mine/export`：使用相同資料範圍與條件匯出 Excel 可開啟的 CSV
- `GET /api/tasks/inbox`：登入者目前可處理的待辦
- `GET /api/tasks/completed`：登入者已執行過的簽核工作
- `POST /api/tasks/{id}/approve`：同意並啟用下一關，最後一關完成案件
- `POST /api/tasks/{id}/return`：退回申請人補件
- `POST /api/tasks/{id}/reject`：駁回並終止流程
- `POST /api/tasks/{id}/delegate`：轉簽給另一位啟用中的使用者
- `GET /api/requests/{id}/timeline`：依輪次取得完整簽核歷程
- `GET /api/admin/email-notifications`：管理員查詢待寄、成功及失敗通知
- `POST /api/admin/email-notifications/{id}/retry`：管理員重新排程通知
- `GET /api/admin/attachment-scans`：管理員查詢附件掃描狀態
- `POST /api/admin/attachment-scans/{id}/rescan`：管理員重新排程附件掃描
- `GET /api/admin/audit-logs`：管理員依事件、目標、操作者與時間查詢稽核紀錄

目前使用本機員工編號／密碼。未來 Microsoft Entra App Registration 的規劃請參考 [Entra ID 設定指南](docs/entra-id-setup.md)。

Microsoft Graph `Mail.Send`、寄件信箱、IIS 環境變數及重送操作請參考 [Email 通知設定指南](docs/email-notifications.md)。開發環境預設 `Email:Enabled=false`，不會連線或寄出郵件。

附件會先進入隔離區，只有 `Clean` 才能下載或送出表單。正式 ClamAV、Windows Service、IIS 環境變數、EICAR 驗證及管理員重掃操作請參考 [附件安全設定指南](docs/attachment-security.md)。預設 `Development` 掃描器只能用於本機測試。

組織／使用者異動、通知重送、附件重掃及簽核決策會留下不可由 API 修改的稽核紀錄。查詢參數、事件名稱與資料保存原則請參考 [稽核紀錄與管理查詢](docs/audit-logging.md)。

「我的申請」固定限制為登入者自己的案件，可用類型、狀態、建立時間及關鍵字篩選；完整參數與回傳摘要請參考 [我的申請與條件查詢](docs/my-requests-query.md)。

CSV 匯出同樣限制為登入者自己的案件，單次最多 10,000 筆，並具備試算表公式注入防護；請參考 [我的申請報表匯出](docs/request-export.md)。

正式操作畫面已包含工作台、我的申請、待辦／已辦、案件時間軸、簽核操作、請假／請購完整編輯、同仁搜尋、附件安全狀態與手機版。本機登入、預覽、前端建置及瀏覽器測試方式請參考 [正式操作畫面](docs/frontend-ui.md)。

簽核流程已改為管理員可設定的版本化流程；表單可選擇允許的已發布流程，條件以通用欄位、運算子及比較值表示，送出後保存流程版本與實際關卡快照。設定方式與擴充新表單欄位請參考 [可設定簽核流程](docs/configurable-workflows.md)。

草稿更新、附件新增／刪除及送出必須在 `If-Match` Header 提供 API 回傳的 Base64 `rowVersion`。簽核工作、人員／部門、附件掃描及通知重送的版本檢查共用相同規則：

| 情況 | HTTP | `code` |
| --- | --- | --- |
| 未提供 `If-Match` | 428 | `version_required` |
| 空值、非法 Base64、非 8 位元組、弱 ETag、萬用字元或多版本 | 422 | `invalid_version` |
| 提供舊版本，或讀取後存檔時發生 EF 並行衝突 | 409 | `concurrency_conflict` |

回應採 Problem Details。版本衝突包含 `reloadRequired: true` 與可顯示的 `detail`，提示重新載入、確認最新內容後再操作。可傳 `If-Match: "{base64-row-version}"`；保留未加引號的單一 Base64 值相容性。此規則適用於已使用 RowVersion 的端點，流程／表單設定發布的並行保護另列路線圖 C02。

未捕捉的 `DbUpdateConcurrencyException` 由共用例外處理器轉成相同 409，不洩漏資料庫例外內容，也不自動覆寫或重試。每個命令的單次 `SaveChangesAsync` 使用 EF 的資料庫交易；整合檢查已驗證動態草稿競爭修改保留勝出內容，競爭送出會回復申請、流程、工作與待寄通知。

同意、退回、駁回與轉簽四個命令必須同時提供工作項目的 `If-Match` 與單一、最長 100 字元的 `Idempotency-Key`。Key 以操作者為範圍；相同 Key 的相同內容回放已保存的成功結果，不重複建立動作、轉簽工作、稽核或通知。退回與駁回必須填寫 `comment`，所有意見上限 1,000 字元；退回後重新送出會保留舊輪次，並從退回者所在關卡開始新一輪。

命令內容以 SHA-256 摘要比對，包含工作 ID、動作、正規化意見與轉簽對象；意見去除頭尾空白，空白意見視為 `null`。摘要不含 `If-Match`，成功命令回放時也不再次要求舊版本仍為最新版本。同 Key 改變內容、工作或動作回傳 409／`idempotency_conflict`。回放保存第一次成功時的 `taskStatus`、`requestStatus`、`nextTaskId` 與 `rowVersion`，僅將 `replayed` 設為 `true`；案件之後的進度應另行重新查詢。

狀態異動、動作、稽核、通知與結果快照使用同一交易提交；即使快照寫入失敗，也不留下部分成功資料。Migration `20261021032008_ApprovalCommandReceipts` 新增 nullable 摘要／快照欄位，保留既有紀錄。舊紀錄缺少快照時回傳 409／`idempotency_legacy`，提示重新載入確認，不以目前狀態推算歷史結果；已有快照時禁止直接執行該 Migration 的 Down 以免丟失重試依據。

前端在第一次送出前將操作存入同一瀏覽器分頁的 `sessionStorage`。網路或伺服器結果不明時保留原內容及 Key，重開視窗／重新整理後，可從待辦頁的「尚未確認的操作」繼續確認，即使原工作已不在待辦中。成功確認或明確的驗證／版本拒絕才結束這次操作。分頁關閉或清除瀏覽器暫存會失去前端重試入口；伺服器成功結果仍留存於資料庫。這套結果回放目前適用於上述四個簽核命令。

API 由同源 HttpOnly Cookie 維持登入，所有寫入請求都需帶頁面取得的 `X-CSRF-TOKEN`，不再使用前端 Bearer Token。簽核命令範例：

```http
POST /api/tasks/{taskId}/approve
If-Match: "{base64-row-version}"
Idempotency-Key: approve-{unique-value}
X-CSRF-TOKEN: {csrf-token}
Content-Type: application/json

{ "comment": "同意" }
```

轉簽範例：

```json
{
  "delegateUserId": "00000000-0000-0000-0000-000000000000",
  "comment": "請協助代簽"
}
```

第一版請假時數以台北時區、週一至週五、09:00–12:00 與 13:00–18:00 計算，排除午休與週末。公司國定假日與特殊班別日曆尚待後續擴充。

## 下一階段

目前已完成路線圖 B01、B02、B04～B06、C01～C04、D01～D08 的實作與核心驗收；B03 Entra 整合保留日後規劃。出勤／人事表單及手機 App 正進行需求規劃，詳見 [整體計畫](docs/attendance-system-plan.md) 和 [手機 App 專案紀錄](Attendance.Mobile/PROJECT_LOG.md)。

### 案件權限與狀態

下列規則由 API 執行，管理員身分需同時具備登入角色及資料庫 `IsSystemAdministrator`，單有角色宣告不足以讀取別人的案件。

| 操作 | 申請人 | 簽核人 | 管理員 | 無關人員 |
| --- | --- | --- | --- | --- |
| 讀取草稿 | 可 | 不可 | 可 | 不可 |
| 讀取已送出、退回或結案案件／歷程 | 可 | 有該案件指派紀錄者可 | 可 | 不可 |
| 修改草稿／退回案件、管理其附件 | 可 | 不可 | 不可代改 | 不可 |
| 送出草稿／退回案件 | 資料完整且路線合法時可 | 不可 | 不可代送 | 不可 |
| 同意、退回、駁回、轉簽 | 不可簽自己的案件 | 僅目前指派且 Pending 的工作 | 只有本人被指派且非申請人時可 | 不可 |

簽核工作另須同時符合案件及流程仍為 `InReview`、工作輪次等於流程目前輪次；Waiting、舊輪次與已結案工作不可處理，也不出現在待辦。有效版本下，無權操作回傳 403，錯誤狀態回傳 409。成功命令的同一 Key 回放依 B05 規則回傳歷史成功結果，不再次異動案件。

送出前檢查簽核人、工作代理人目前啟用且人員資料已確認；同意前再次檢查下一關簽核人，若已停用、待確認或為申請人，回傳 422 並保留目前工作。人員仍可先啟用，再由本人完成首次密碼設定。

停用、待確認或尚未完成首次密碼設定的人員不能使用一般案件 API。Cookie 每次 API 要求均核對資料庫的 `AuthenticationVersion`；密碼設定／重設、停用與待確認狀態改變會更新版本，舊 Cookie 即使在重新啟用或重新設定密碼後仍失效。首次設定用的 Cookie 也不能再覆寫已設定密碼。登入失效時，登入／CSRF／登出入口可清除舊 Cookie 轉為匿名，一般 API 回傳 401。

Migration `20261021130642_AccountAuthenticationVersion` 新增登入版本欄位，不更改現有密碼或啟用狀態；既有 Cookie 缺少版本宣告，更新後需重新登入。有非初始登入版本資料時，Migration Down 會拒絕丟棄登入撤銷依據。

- 後續開發依 [後續開發計畫與進度追蹤](docs/implementation-roadmap.md) 進行，包含公司人員匯入、案件正確性、版本管理、管理後台與正式上線準備。
- 本機帳密登入、首登強制設定密碼與首位管理員開通已完成；其餘同仁仍停用，待確認在職名單及主管後由管理員啟用。

原始背景與 C# Product Backlog 可參考 [HTML 規劃報告](form-approval-system-report.html)；後續順序及完成狀態以開發計畫為準。

## 公司人員匯入預覽

A 階段第一步已提供本機匯入暫存工具。從專案根目錄執行：

```powershell
dotnet run --project src/ApprovalFlow.ImportPreview
```

此獨立工具目前僅支援 SQL Server LocalDB，不支援 SQLite。它預設唯讀比對 LocalDB，產生 `App_Data/personnel-import/preview.html` 與 JSON 暫存／歷史快照；`--apply` 會寫入 LocalDB。過去 LocalDB 的人員與組織資料不會自動出現在新的 SQLite 資料庫。

管理員登入後可在「人員與組織」設定部門主管、個人直屬主管及啟用帳號，也可重設為首次登入狀態。預覽模式使用示範資料，不會編輯公司名冊。`99008` 與稽核室行政歸屬保留待確認狀態。

人員及部門完整管理（D01）已加入新增本機人員、基本資料與部門編輯、組織階層及待確認處理；變更審核狀態或更正待確認編號需記錄原因，新帳號一律先停用。操作說明、API 與編號更正限制見 [人員與部門管理](docs/personnel-administration.md)。前後端建置成功，功能驗收待執行；本輪未變更公司資料。

參數、錯誤處理及預覽判讀請參考 [公司人員匯入預覽](docs/personnel-import-preview.md)。

## 動態表單設計器

系統現已支援混合式表單：請假／請購維持專用規則，管理員也能自行建立其他表單、發布版本，並把表單綁定至一或多個已發布簽核流程。動態申請會保存表單版本與流程版本快照，因此後續改版不影響歷史案件。

- 管理介面：表單庫、欄位畫布、欄位屬性、發布與流程綁定
- 欄位類型：單行文字、多行文字、數字、日期、日期時間、單選、是／否
- 使用介面：選擇表單、存草稿、選擇流程、送簽及案件詳情
- 後端：`FormDefinition`、`FormVersion`、`FormField`、`FormWorkflowBinding`、`DynamicFormData`
- Migration：`DynamicFormDesigner`
- 驗證：73 項單元測試與桌面／手機 Playwright smoke test 全數通過

完整設計與 API 請見 [動態表單設計器文件](docs/dynamic-form-designer.md)。
