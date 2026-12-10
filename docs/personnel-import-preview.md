# 公司人員匯入與主管設定（A 階段）

先以檔案暫存核對公司員工編號、姓名、部門、Email、分機及工作地，再以明確的本機套用操作建立未配對人員。預設命令仍為唯讀；`--apply` 目前僅允許寫入本機 `(localdb)\MSSQLLocalDB` 的 `ApprovalFlow` 資料庫。

2026-10-20 已完成本機初次套用：21 個組織、55 位人員。2026-10-21 已切換為本機員工編號／密碼登入，並開通首位管理員 `112011`；其餘 54 人仍停用，待公司確認在職狀態後由管理員啟用。`99008` 保留原值並標示待確認；稽核室上層保持空值，標示行政歸屬待確認。再次套用結果為新增 0、更新 0、未變更 55。

## 產生預覽

在專案根目錄執行：

```powershell
dotnet run --project src/ApprovalFlow.ImportPreview
```

預設讀取：

- `公司成員/TLS通訊錄+座位表261006.xlsx` 的 `大量先進智能` 工作表。
- `docs/import/company-organization-map.json`：由已確認目前適用的組織圖人工整理的 21 個節點，並保留已確認的營業／業務別名。
- 與通訊錄同目錄、由對照檔指定的組織圖 PDF，用來保存來源指紋。工具不重新解讀 PDF 連線；若圖面改版，須先核對及更新對照檔。
- `(localdb)\MSSQLLocalDB` 的 `ApprovalFlow` 資料庫，僅查詢 `Users` 及 `OrganizationUnits`，不呼叫 Migration、SaveChanges 或身分同步。

輸出至 `App_Data/personnel-import/`（位於 Git 忽略範圍，不由網站公開提供）：

| 檔案 | 用途 |
| --- | --- |
| `preview.html` | 可直接以瀏覽器開啟的預覽，支援搜尋、待確認篩選及列印 |
| `personnel-staging.json` | 通過資料檢查的最新暫存基準；不是已匯入的帳號清單 |
| `history/preview-*.json` | 每次完整預覽的獨立快照，包括資料驗證失敗的結果 |

來源檔案不被修改。快照記錄來源列號、三個 SHA-256 指紋、產生時間、資料庫是否已比對及待確認原因。私人電話與公務機不寫入預覽或暫存模型。

## 預覽結果如何判讀

- 「新增暫存／暫存有異動／暫存未變更」比較前次有效暫存，不能解讀為資料庫新增或更新結果。第一次全部為新增；相同來源再次執行應為未變更。
- 工具以員工編號比對前次暫存，Email 只用來找可能對應的現有帳號。相同 Email 不會自動合併身分，也不會覆寫 Object ID。
- 重複編號、重複 Email、未知部門、不合法 Email 等會標示衝突，產生報告與歷史快照，但不取代有效暫存基準。
- 檔案、資料庫或來源結構讀取失敗時結束執行，不以空資料冒充成功。
- 前次有、本次缺席的人員會提示數量，可由歷史快照追查；不自動停用。
- `99008` 保留五碼原值並提示確認，絕不自行補零。文字員工編號保留前導零；數值欄位採 Excel 儲存原值，不推測遺失的前導零。
- 稽核室上層暫按總經理室顯示並標示待確認；組織代碼為草案。名稱先採組織圖的「營業處／營業部」，同時保留通訊錄原名稱。
- 主管、Entra 配對及在職狀態是後續待設定事項，不因這些缺漏捏造資料或啟用帳號。

Excel 解析範圍為具備指定表頭的連續人員表；可略過表後地址與備註。若人員列中斷後又出現員工編號或 Email，工具拒絕執行並提示來源列號，避免靜默遺漏。檔案版型改動時應先確認解析結果。

## 指定來源與離線模式

```powershell
dotnet run --project src/ApprovalFlow.ImportPreview -- `
  --workbook "公司成員/TLS通訊錄+座位表261006.xlsx" `
  --organization-map "docs/import/company-organization-map.json" `
  --output "App_Data/personnel-import"
```

`--offline` 明確略過資料庫查詢，報告會標示尚未比對。資料庫連線失敗不會自動改成離線成功。

如確需比對其他資料庫，使用僅供此工具的環境變數 `APPROVALFLOW_PREVIEW_CONNECTION_STRING`，建議使用只有查詢權限的帳號，不將連線密碼寫進來源或輸出檔案。

結束碼：`0` 產生預覽且無資料衝突（仍可能有待確認警告）；`2` 產生衝突報告；`1` 檔案、結構、參數或資料庫讀取失敗。

## 套用本機資料庫

先套用新增的 `PersonnelImportAndAdministration` Migration，再執行匯入：

```powershell
dotnet ef database update --project src/ApprovalFlow.Infrastructure --startup-project src/ApprovalFlow.Web
dotnet run --project src/ApprovalFlow.ImportPreview
dotnet run --project src/ApprovalFlow.ImportPreview -- --apply
```

- 通訊錄、組織圖、對照檔的指紋必須與前次有效且已比對資料庫的預覽一致，否則先重產預覽。
- 實際套用時再次驗證來源、員工編號、Email 與現有資料；以 Serializable 資料庫交易套用整批，有衝突則回滾。
- 以員工編號辨識既有人員，相同 Email 卻對應其他帳號時拒絕自動合併。已綁定帳號的 Email 有變更時拒絕套用，需人工處理。
- 新增人員的 Entra Object ID 與密碼雜湊為 NULL、啟用狀態為 false，並標示首次登入需設定密碼；主管留空。待確認編號無法登入或啟用。
- 現有人員的主管、帳號綁定與啟用狀態不由重跑匯入覆寫；名冊中缺席者不自動停用。既有組織的主管與上層設定亦保留。
- 稽核室先建節點但不採用尚待確認的上層；`StructureReviewRequired=true`。其餘依組織圖建立上下層。
- 部門代碼草案採 `docs/import/company-organization-map.json` 中代碼，名稱採組織圖；後續變更需處理對照，不以新代碼重複建立同名單位。
- 每次套用在 `AuditLogs` 保存 `PersonnelImport.Applied`、批次 ID、來源指紋、來源列號、數量及本機操作者；最新結果另存 `apply-result.json`。重跑也有獨立批次紀錄。

Migration 新增員工編號（非空時唯一）、分機、工作地、資料待確認及管理用 RowVersion；Entra Object ID 改為可空且非空時唯一。既有人員可暫無員工編號，不會自動回填或猜測。存在未配對人員時禁止直接退回此 Migration，避免將多個 NULL 身分轉成空字串；需依備份／資料處理方案恢復。

## 本機帳密登入與人員管理畫面

登入帳號為員工編號。密碼以 ASP.NET Core `PasswordHasher` 雜湊儲存；登入使用 HttpOnly、SameSite Strict Cookie，寫入 API 使用 CSRF Token。連續五次密碼錯誤會暫停該帳號 15 分鐘，登入端點另有每分鐘 15 次的來源限制。

依使用者確認，初次登入以員工編號加空白密碼進入密碼設定頁；設定新密碼前，其他 API 都會拒絕。新密碼需 12–128 字元，且不能等於員工編號。此首登方式沒有第二項本人驗證，因此知道員工編號的人可先設定該帳號；目前僅管理員 `112011` 已啟用，其餘人員保持停用，需由管理員確認後逐一啟用。

本次 Migration 已在 LocalDB 加入本機密碼雜湊、首登旗標、登入錯誤計數、鎖定時間及系統管理員旗標。管理員開通命令僅可寫本機 `(localdb)\\MSSQLLocalDB` 的 `ApprovalFlow`，且只允許尚無系統管理員時執行：

```powershell
dotnet run --project src/ApprovalFlow.ImportPreview -- --bootstrap-local-admin 112011
```

此命令已執行；資料庫稽核記錄初始化操作。後續不要重複執行。管理員可在「人員與組織」確認資料後啟用同仁，或將已設定密碼者重設為首次登入狀態。

## 人員與主管管理畫面

管理員登入後，從左側「人員與組織」操作：

1. 在「人員與直屬主管」搜尋員工、部門或 Email，可篩選未設主管、未配對及資料待確認。
2. 按「設定主管與帳號」，選擇個人直屬主管，再按「儲存主管」；空白選擇代表清除。
3. 在「部門與主管」選擇單位，設定部門主管。
4. 未啟用但資料已確認的人員可以先被指定為主管；實際登入及簽核仍需管理員啟用。
5. 啟用帳號後，同仁第一次以員工編號及空白密碼登入，必須先設定自己的新密碼。

人員／部門主管設定、啟用及密碼重設操作需提交最新 `If-Match`，缺少回傳 428，過期回傳 409。個人主管不能是自己，也不能形成循環。修改均留下稽核紀錄。登入 `/api/me` 依 HttpOnly Cookie 中的本機人員 ID 識別，不以 Email 自動配對。

管理 API 要求 Cookie 含管理員角色，並即時確認資料庫中的該本機人員仍啟用、無待確認旗標且具有系統管理員旗標。一般登入者不能操作。

新增／擴充 API：

- `GET /api/admin/users`：含員工編號、分機、工作地、待確認旗標及 rowVersion。
- `GET /api/admin/organization-units`：含行政歸屬待確認旗標及 rowVersion。
- `PUT /api/admin/users/{id}/manager`：個人直屬主管。
- `PUT /api/admin/organization-units/{id}/manager`：部門主管。
- `POST /api/admin/users/{id}/reset-password`：清除密碼雜湊，要求下次空白密碼登入後設定新密碼。
- `PUT /api/admin/users/{id}/status`：確認員工編號及資料狀態後啟用或停用本機帳號。

目前 `99008` 的編號確認／更正與稽核室行政歸屬確認仍為待辦，沒有自動解除待確認旗標。

## 第一位管理員的開通

首位管理員 `112011` 已在本機 LocalDB 開通；登入頁輸入員工編號 `112011`，密碼留白，系統即要求設定至少 12 字元的新密碼。管理員設定密碼後會進入簽核系統。Entra App Registration 尚未建立，本階段不需要 Entra Object ID。

## 本次驗收範圍與後續

本次驗收：55 人、21 個組織節點、別名對照、`99008` 警告、重跑差異、重複與衝突檢查、來源追溯、LocalDB Migration、首位本機管理員開通、空白密碼首登與強制改密碼、桌面／手機人員管理畫面。帳號 `112011` 尚未完成個人密碼設定。

已增加可控套用、本機帳密驗證、首登強制改密碼、管理員初始化、員工欄位 Migration 及主管管理畫面。仍待補主管指派、全員在職確認及待確認資料處理；Entra 整合延後，不將 A 階段標記全部驗收完成。

驗證命令：

```powershell
dotnet build ApprovalFlow.sln --no-restore -m:1
dotnet test ApprovalFlow.sln --no-build -m:1
py tests/personnel_import_preview_ui.py
dotnet run --project tests/ApprovalFlow.IntegrationChecks --no-build
py tests/personnel_admin_ui.py
```

IntegrationChecks 使用 GUID 命名的獨立 LocalDB 測試資料庫並在結束時移除，驗證 Migration、匯入重跑／回滾、帳號隔離、HTTP 權限、版本、主管循環與稽核，不改動公司實際資料。管理 UI 測試需先啟動本機網站 `http://127.0.0.1:5101`，使用示範資料驗證桌面及手機操作；這不能代替公司 Entra 登入驗收。前端先 `npm run build`，完成後再建置 .NET，避免資產生成與建置同時變動。
