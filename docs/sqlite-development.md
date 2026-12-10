# SQLite 本機預覽與公司 SQL Server

## 啟動

安裝專案所需的 .NET 10 SDK 與 Node.js，從專案根目錄執行：

```powershell
.\deploy\Start-SqlitePreview.ps1
```

腳本建置前端與應用程式，啟動 `http://localhost:5100` 並開啟瀏覽器。連接埠已有服務時可指定 `-Port 5101`；不自動開啟瀏覽器可加 `-NoBrowser`。第一次安裝套件可能需要網路。預覽使用 Development 設定，Email 停用。

新資料庫首次啟動會建立本機組織、管理員 `112011`、請假／請購預設流程與期限設定。第一次登入密碼留白，系統要求設定至少 12 字元的個人密碼；之後重啟會保留資料和密碼。已有使用者的資料庫不會重建管理員。公司人員、組織與舊案件不會自動匯入；請透過管理介面建立測試人員，並為實際測試設定合適的主管及簽核人。

資料庫位於 `App_Data/approvalflow.db`，附件位於 `App_Data/sqlite-attachments`。SQLite 是單機開發預覽用途，請勿放在共用網路磁碟或以外部程式同時寫入；應用程式自身的寫入鎖不能保護外部工具。執行中不要刪除資料庫或其 WAL 檔。備份前先停止所有使用該資料庫的應用程式，然後一併保存資料庫、若存在的 `approvalflow.db-wal`，以及附件目錄。

獨立工具 `ApprovalFlow.ImportPreview` 目前只支援 SQL Server LocalDB，不支援 SQLite；其 `--apply` 不會匯入 SQLite。

## 公司 SQL Server

SQLite 檔案不能直接當成 SQL Server 資料庫使用。依已確認需求，在公司建立新的空 SQL Server 資料庫，套用 SQL Server 專用 migration，只建立結構與必要系統預設，不搬移 SQLite 的帳號、案件或附件。既有資料庫不要覆蓋。

目前可使用已驗證的 `artifacts/releases/20261025-e01-ready/migrations.sql`；程式模型有後續變更時，以 `deploy/Publish-Release.ps1` 重新產生部署包與 SQL。由具備權限的人員檢視後，對新建的空資料庫執行，例如：

```powershell
sqlcmd -S "<伺服器>" -d "<空資料庫>" -E -b -f 65001 -i "artifacts/releases/20261025-e01-ready/migrations.sql"
```

正式環境只支援 SQL Server；IIS、連線設定及備份還原要求見 [IIS 部署說明](production-deployment.md)。目前尚未連線公司 SQL Server，實際建置與驗收需在公司執行。

## 維護 migration

SQL Server 使用 `ApprovalFlowDbContext` 和 `Persistence/Migrations`；SQLite 使用 `SqliteApprovalFlowDbContext` 和 `Persistence/SqliteMigrations`。共用模型變更時需分別為兩種資料庫產生並驗證 migration，命令須明確指定 context。例如：

```powershell
dotnet ef migrations add MigrationName --project src/ApprovalFlow.Infrastructure --startup-project src/ApprovalFlow.Web --context ApprovalFlowDbContext --output-dir Persistence/Migrations
dotnet ef migrations add MigrationName --project src/ApprovalFlow.Infrastructure --startup-project src/ApprovalFlow.Web --context SqliteApprovalFlowDbContext --output-dir Persistence/SqliteMigrations
```

本機 SQLite 會在啟動時套用自身 migration；SQL Server 腳本與資料庫操作請使用 SQL Server context。不要用刪除資料庫的方式更新既有資料。
