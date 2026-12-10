# Windows IIS 部署準備

此流程產出可供檢查的 Release 檔案，不會設定 IIS、安裝執行階段、修改公司資料庫或啟用公司寄信。部署目標為單一 Windows IIS 主機、SQL Server 及 ClamAV。多主機、異機金鑰復原及公司正式服務連線仍需另外驗收。

本機 SQLite 僅供 Development 預覽，Production 會拒絕使用 SQLite。發佈腳本明確以 SQL Server 的 `ApprovalFlowDbContext` 產生 migration SQL；依目前需求，公司新資料庫只建立結構與系統預設，不匯入 SQLite 的使用資料。詳細切換步驟見 [SQLite 本機預覽](sqlite-development.md)。

## 產出部署檔

在專案根目錄執行：

```powershell
.\deploy\Publish-Release.ps1 -ReleaseName '20261025-reviewed'
```

需要專案 `global.json` 指定的 .NET SDK、Node/npm 及 dotnet-ef。腳本在 `artifacts/releases/<名稱>/` 建立新資料夾，拒絕覆寫既有版本。NuGet 採 lock files 還原並稽核直接／間接相依；npm 依 package-lock 稽核後由 Release publish 執行 `npm ci` 和前端建置。已知弱點或稽核查詢失敗會中止。

完成內容為 `app/`、`migrations.sql`、不含密碼的設定範例、稽核結果、本文件與檔案 SHA256 清單 `release-manifest.json`。只有最後產出 manifest 的版本才算完整；失敗留下的部分產物不應部署。清單用於傳輸與檔案核對，沒有數位簽章。套件稽核代表執行當下已知資料，部署前仍應再執行。

移轉 SQL 使用 EF 的分批指令輸出，附上 filtered index 所需連線選項，以單一外層交易涵蓋所有移轉，避免舊移轉在新增欄位同批使用時提前解析失敗。執行工具須支援 `GO`（例如 SSMS 或 sqlcmd），並在失敗時中止；使用 sqlcmd 時加 `-b -f 65001 -d <明確資料庫>`。新產物仍須經 DBA 檢閱與資料庫演練。

## 主機與設定

1. IIS 安裝後再安裝已修補的 **.NET 10 Hosting Bundle（至少 10.0.13，部署時以最新可用修補版為準）**。此為 framework-dependent 發佈，不能只複製 DLL 而省略 Hosting Bundle。檢查 `dotnet --list-runtimes`；SDK 或 NuGet 更新不等於目標主機已更新。
2. 為應用建立專用集區，使用 No Managed Code、64 位元、單一 worker process；啟用 AlwaysRunning、網站 Preload，關閉閒置逾時。部署完成後仍須驗證離峰／回收後背景掃毒、通知及催簽持續執行。
3. IIS 僅設定 HTTPS binding 與有效憑證；HTTP 在 IIS 層轉到 HTTPS。`ASPNETCORE_ENVIRONMENT=Production`。應用程式不自動建立網站或 HTTP 轉向規則。
4. `app/` 給集區身分讀取／執行權；附件與金鑰目錄另外存放，給該身分必要的讀寫／建立權，限制其他帳號存取。不得放在網站、wwwroot 或版本替換資料夾內。
5. 複製範例為伺服器的 `appsettings.Production.json`，填入真實主機名；也可使用環境變數覆蓋。發佈流程不打包開發機的 Production 設定檔。密碼與 Graph secret 使用伺服器受保護設定，勿提交到專案或清單。

必要值：

| 設定 | 要求 |
| --- | --- |
| `ConnectionStrings__ApprovalFlow` | 真實 SQL Server／資料庫；禁止 LocalDB／AttachDBFilename；Encrypt=true、TrustServerCertificate=false，SQL 憑證須受信任且名稱正確 |
| `AllowedHosts` | 實際網站主機名，分號分隔，不使用萬用字元 |
| `Attachments__RootPath` | 版本資料夾外的絕對附件路徑 |
| `DataProtection__KeyPath` | 版本資料夾外的絕對金鑰路徑 |
| `Antivirus__Enabled`／`Antivirus__Mode` | true／ClamAv；實際 daemon 可連線且病毒碼已更新 |
| `Email__Enabled` | 預設 false，待寄件信箱與 Graph 寄送驗收後明確開啟 |

Production 設定不完整會在啟動時拒絕執行，錯誤訊息不列出連線字串。程式另確認實際載入 Pkcs 10.0.13 以上。程式在單機 Windows 使用固定 application name、外部 key ring 與 machine DPAPI 保護 Cookie／CSRF 金鑰；請保留既有金鑰以支援版本替換，不能隨便複製到另一部電腦後視為已完成還原。

## 資料庫與版本替換

1. 在停寫的維護期間保存舊程式、原設定及同一時間點的 SQL Server 備份、完整附件與 key ring。先完成實際還原演練；單純 VERIFYONLY 不能證明附件與資料庫一致或異機可還原。
2. 由 DBA 檢閱 `migrations.sql`，對正確且已建立的目標資料庫執行，記錄目前與目標 Migration。本版目標為 `20261024101307_ScheduledApprovalProxies`（23 個）。SQL 包含歷史種子與保護條件，不應用搜尋取代或手動跳過失敗段。這份檔案只處理 schema，沒有封裝現有 55 位公司人員或公司案件；既有資料移轉需另外以停寫備份／還原與附件複製驗證筆數，新資料庫需完成管理員與名冊開通後才可使用。
3. 使用部署帳號執行 schema 變更；網站執行帳號只給實際讀寫權，不授予 schema 修改。此應用不在啟動時自動 migrate。套用 SQL 時停止所有應用實例，SQL script 與 EF 執行階段 migration lock 不等價。
4. 集區停止後，將程式切換到新版本資料夾，保留伺服器設定與外部資料路徑，再啟動。避免直接覆寫正在執行的 DLL。
5. HTTPS 檢查 `/health/live` 與 `/health/ready`、實際登入／CSRF、本人與管理權限、三種表單送簽、時間軸、代理、掃毒後附件下載，以及 Email 開啟前後的排程狀態。readiness 成功只代表資料庫可連線，不證明 schema、ClamAV、信箱或備份完整。

## 回復與待驗收

有寫入資料後若需回復，先停止所有寫入／背景程序，由維護人員依 schema 相容性決定還原原程式或恢復整組 SQL、附件、設定與金鑰。多個歷史 migration 明確禁止丟棄已有簽核歷史，不能直接執行資料破壞性的向下 migration。外部已寄出的郵件無法收回。

目前尚待正式主機位置、HTTPS 網域與憑證、SQL 執行身分、檔案 ACL、Hosting Bundle 更新、ClamAV 實機掃描、公司寄信、停寫備份／實際還原演練與 UAT。部署準備完成不代表以上項目已驗收。

官方依據：[Microsoft .NET 修補公告](https://github.com/dotnet/announcements/issues/468)、[IIS 託管](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0)、[Data Protection 設定與 ACL](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0)、[EF migration 部署](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying)。
