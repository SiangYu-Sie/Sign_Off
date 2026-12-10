# E01 套件修補與部署準備

日期：2026-10-25。完成範圍為應用套件修補、Production 設定檢查、Release 產物、資料庫移轉 SQL 與部署操作文件；尚未安裝正式主機或執行公司資料移轉。

## 修補與相依來源

`dotnet nuget why` 確認舊鏈為 EF Core SqlServer 10.0.10 → Microsoft.Data.SqlClient 6.1.1 → System.Security.Cryptography.Pkcs 9.0.4。Infrastructure 明確引用 Pkcs **10.0.13**，讓所有使用端取得修補檔；未更換 EF Core／SQL provider 版本或壓掉弱點警告。Microsoft 公告的兩個漏洞為 [CVE-2026-70162](https://github.com/dotnet/announcements/issues/454) 與 [CVE-2026-84008](https://github.com/dotnet/announcements/issues/468)。

前端稽核另發現 Vite、nanoid、source-map-js 三個弱點套件節點；更新為 Vite **8.3.5**、nanoid **3.3.20**、source-map-js **1.2.2**。保留精確版本及 package-lock，NuGet 新增各專案 lock files，發佈採 locked restore；NuGet 稽核包含間接相依，稽核失敗或 NU1901～NU1904 弱點警告會阻擋建置。專案本機 dotnet-ef 固定為 10.0.10，與 EF runtime 一致。

本輪 NuGet／npm 稽核皆為 **0 筆已知弱點**，僅代表執行當下套件資料。本機已安裝的 .NET／ASP.NET Core 最高仍為 10.0.12，尚未替整部電腦或正式主機更新執行階段；上線須更新 Hosting Bundle 至至少 10.0.13，並於部署當時確認最新修補。Release 成品的實際啟動日誌已確認載入 Pkcs 10.0.13 的 Windows runtime DLL。

## Production 行為

Production 啟動時拒絕未明確設定的 SQL Server／資料庫、LocalDB、附加資料檔、不安全 SQL 憑證設定、萬用 AllowedHosts、位於程式內或相對路徑的附件／金鑰、Development／停用掃毒及不完整的已啟用 Email。Graph tenant/client 零 GUID 也會被拒絕，錯誤不列出連線字串。

Windows 單機 Production 的 Cookie／CSRF key ring 使用固定 application name、外部持久化目錄及 machine DPAPI。金鑰 ACL、實際產生／重新啟動、異機還原仍須在部署主機驗證。設定範本不含真實秘密，發佈不包含開發機的 Development／Production 設定檔。未設定的 Production 成品已實際驗證會在啟動服務前拒絕執行。

## 發佈與 SQL 檢查

腳本為 `deploy/Publish-Release.ps1`，操作文件為 [Windows IIS 部署準備](production-deployment.md)。本輪可交付版本為 **`artifacts/releases/20261025-e01-ready/`**，含 app、設定範本、稽核、SQL、文件與 77 個檔案的 SHA256 清單；清單核對成功。先前失敗候選版的清單已改名並標記 DO-NOT-DEPLOY，未刪除其診斷資料。

檢查發現並修正：

1. 原 Release target 太晚重建前端，導致靜態檔案清單仍指向舊檔名。改到 PrepareForBuild 前執行並刷新 Content 項目，Release publish 成功。
2. sqlcmd 的預設 QUOTED_IDENTIFIER 不符合 filtered indexes 需求。部署 SQL 明確設定所需 SET 選項。
3. 原 idempotent script 在同批新增欄位後立即引用，發生 WorkflowName 提前解析錯誤。EF 使用分批輸出，另加單一外層交易；不更動既有 migration 或放棄交易。

以 SQL Server LocalDB 獨立臨時資料庫執行 ready 版本的整份 SQL，確認 23 個 migration 與最後 ID 完整，再把期限改成 9 天並重跑整份 SQL，確認自訂設定保留。臨時資料庫已清除；沒有對現有公司 ApprovalFlow 執行這份 SQL。仍須 DBA 對正式 SQL Server 版本、權限、資料量與維護窗口驗收。

## 驗證及限制

- Debug 建置 0 警告／0 錯誤，Release publish 成功。
- 135 項單元測試與 368 項核心整合斷言通過，另含 Production 設定安全檢查及舊資料移轉檢查。
- 使用 Release DLL／wwwroot 而非開發輸出，透過獨立資料庫與真實 Cookie／CSRF 進行桌機、手機及首次登入驗收。這項 UI 驗收以 Development 模式隔離資料；不代表正式 HTTPS／IIS 設定已驗收。
- 無新增 schema migration、公司資料異動、IIS 安裝、執行階段安裝或公司寄信。正式部署、單機 key ring 持續性、ClamAV、郵件、停寫備份／實際還原、監控與 UAT 仍待後續工作。

記錄：`App_Data/e01-dependency-path.log`、`e01-audit-before.json`、`e01-unit.log`、`e01-final-build.log`、`e01-final-integration.log`、`e01-publish-ready.log`、`e01-ready-ui.log`、`e01-production-rejection.log`、`e01-migration-script-check.log`、`e01-manifest-check.log`。最後稽核結果也封裝在 ready 版本中。
