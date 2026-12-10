# 出勤與手機 App 專案紀錄

本紀錄保存跨對話決策、規劃、建置與驗收狀態。每輪更新標明未執行事項和依據，避免把提案誤認為已核准制度或完成程式。

## 2026-11-08：啟動規劃與手機專案骨架

### 使用者需求

- 在既有表單簽核系統加入出勤系統，並規劃人事表單。
- 建立獨立的手機 App 專案資料夾。
- 記錄兩個部分的規劃、建置、測試和與使用者溝通過程。

### 既有前提

- 2026-10-28，使用者確認可先用 SQLite 本機開發；回公司只建立空 SQL Server 資料表，不移轉 SQLite 資料。
- ApprovalFlow API 有請假、請購、動態表單、簽核、人員、組織及主管資料；沒有班表／打卡／工時彙總領域。
- 現有 API 使用 HttpOnly Cookie 和 CSRF，尚無行動 App 登入契約。
- 目前工作環境安裝 .NET MAUI workload；Windows 可做 Android，iOS 建置與測試仍需 Mac。

### 本輪決定與假設

- 新 App 置於 `Attendance.Mobile/`，與 `src/ApprovalFlow.Web` 分開；暫用 .NET MAUI／Android+iOS，等平台需求確認後再定案。
- App 透過 HTTPS API，不直接存取資料庫。
- 打卡線上優先；離線打卡尚未決策，初版不假設成功。
- 定位預設只在按打卡時請求，不做背景追蹤；地理圍籬及座標保存政策待公司確認。
- 正式假別、特休、班別、工時與加班規則須由 HR／公司確認，不能由程式自行推定。

### 建立與驗收狀態

- 已建立 `Attendance.Mobile/src/Attendance.Mobile/` 的 .NET MAUI .NET 10 原生跨平台起始專案。
- 建立命令：`dotnet new maui --name Attendance.Mobile --output Attendance.Mobile\src\Attendance.Mobile --framework net10.0 --no-restore --applicationId com.example.approvalflow.attendance.dev`；模板成功建立。ApplicationId 為佔位值。
- 起始畫面標示目前只是骨架，不會冒充已可登入、打卡或連線。
- 已新增 [人事表單、出勤系統與手機 App 規劃](../docs/attendance-system-plan.md)、[決策紀錄](docs/decisions.md) 與測試策略。
- 本輪未執行 restore、build、單元測試、API 測試或真機測試。程式仍無出勤功能；建立骨架不代表產品驗收完成。
- 查核參考：勞動基準法第 30 條出勤紀錄規定、勞動部 2026 請假權益說明、Microsoft .NET MAUI 10 支援平台／定位權限文件；連結與日期記於規劃文件。

### 待使用者／公司確認

Android 是否為唯一必要平台；出勤硬體／定位／地理圍籬；輪班與加班制度；假別與額度；Entra 或本機登入；手機 VPN／API 網路；離線打卡；HR 隱私與保存政策。詳見整體計畫的「尚待確認」。

## 後續紀錄格式

每輪追加日期、使用者確認、實作範圍、SQL／SQLite migration、建置命令與結果、測試項目／結果、尚未驗收及下一個決策。測試失敗也記錄原因與修正版本；不記錄密碼、token、真實健康資料或定位座標。

## 2026-11-08：確認電腦版亦納入

使用者追問「電腦版的簽核系統去加入人事的這些功能呢？」確認人事與出勤功能要加入現有電腦版系統，不只規劃手機 App。已把整體方案更新為雙用戶端：既有 Web 負責完整申請、主管／HR 管理、班表、異常處理及報表；手機 App 負責個人打卡、個人查詢、申請與快速簽核。兩者共用同一套 API、規則、權限和資料庫。同步更新整體計畫、決策 D-010 和 Web 測試策略；尚未建置或測試任何出勤功能。

## 2026-11-08：確認先 Web、後 App

使用者指定第一階段先修改既有電腦版，再進行 App。已將路線調整為 Web／共用 API → Web 驗收 → 手機 App，並在決策表記為 D-011。已盤點目前 Web 導覽、請假／請購、自訂表單、人員與系統維運頁面，以及 API 的 endpoint 註冊。

使用者選擇「依建議完整範圍」：員工打卡及出勤查詢、請假／加班／出差／補卡申請、主管簽核、HR 班別／排班管理、異常清單及匯出；第一階段不做自動計薪。已記為 D-012。實作採垂直切片，先建立共用出勤 API 與電腦版員工操作，再接 HR 管理及差勤表單，完成 Web 驗收後才做 App。公司工時／假別規則不寫死，資料模型及畫面需可設定。後續每次 build/test 紀錄在本檔。

## 2026-11-08：Web 第一階段建置與本機驗收

### 已交付

- W1：員工可在既有 Web 打卡及查詢本人出勤；後端採伺服器收件時間、冪等鍵及稽核。
- W2：HR 可維護班別與員工排班，並受 HR 角色權限限制。
- W3：沿用既有請假流程，加入加班、出差及補卡動態表單和直屬主管簽核。三種內建表單／流程在資料庫完成 migration 後以冪等方式初始化，不覆寫管理員已有定義。補卡核准新增有冪等鍵的更正事件，保留原始打卡。
- W4：HR 可檢視日期期間內的未配對打卡事件，依員工／部門篩選並匯出異常及打卡明細 CSV。
- Web 設定頁加入「出勤異常」管理入口；桌機及窄螢幕瀏覽器操作均有驗收。

### 建置及測試結果

- Debug 及 Release solution build 通過，0 警告、0 錯誤。Release 曾因舊靜態資產索引出現 Vite hash 錯誤；清理 Release Web 專案後重新建置成功，後續驗收通過。
- SQLite 核心/API acceptance 通過：涵蓋初始化器重跑、打卡冪等／權限／日期、HR 班別排班、migration 及既有流程回歸。
- 真實瀏覽器 acceptance 通過桌機和窄螢幕流程：加班／出差／補卡表單、主管簽核、核准更正事件、HR 異常與 CSV 匯出；既有人員管理、流程設計及角色隔離回歸也通過。
- SQL Server 與 SQLite EF 模型均回報沒有待新增 migration。公司 SQL Server 尚未實際建置或端到端測試。
- 瀏覽器驗收測試曾發現內建動態欄位鍵值會正規化為小寫；已修正程式與選取器並重跑通過。切換 HR 頁籤時也修正 UI 驗收的非同步等待，避免在撤回操作尚未結束時切換造成競態。

### 限制及接續工作

- 異常清單列出期間內未配對打卡；沒有事件的日期須有核准的工作日曆／完整預期班表才能判斷缺卡，目前不自行猜測。跨日配對只套用於有效跨夜班指派。
- 第一階段沒有自動計薪、日結工時計算、假別額度帳本或依完整工作日曆偵測整日未打卡。
- 公司 HR 制度、公司 SQL Server 空結構建置、登入／網路整合及公司 UAT 尚未完成。SQLite 本機資料不移轉到公司環境。
- 接續先用既有預覽資料庫供使用者檢視；本機預覽位於 `http://localhost:5100`，資料檔為 `App_Data/approvalflow.db`。完成 Web 本機驗收並經使用者檢視確認後，再開始原生 Android／iOS App；公司制度及正式 UAT 是上線前工作，不代表已完成。前一輪建立的 MAUI 骨架仍未實作出勤功能。
- 啟動預覽時發現 SQLite `__EFMigrationsLock` 留有 2026-10-28 過期鎖列，且沒有其他 ApprovalFlow Web 程序在使用資料庫。停止卡住的預覽程序後，只刪除該筆鎖表控制列，未重設或刪除業務資料；SQLite migration 完成，重新啟動健康檢查通過。

對應文件：[Web 第一階段實作與驗收](../docs/attendance-web-phase1.md)、[整體規劃](../docs/attendance-system-plan.md)、[決策紀錄](docs/decisions.md)。

## 2026-11-08：全站電腦版高保真初稿

- 使用者確認要重新設計整個電腦版簽核與出勤工作流程，並表示由我全盤設計；交付方式選擇先看高保真視覺稿。已建立產品事實紀錄 `PRODUCT.md`，並把 Impeccable 建置偏好設為 comp-first。
- 設計方向暫名「工作日調度台」：水平任務導覽、員工工作台的打卡時間軸、主管待簽清單與案件詳情並排、差勤表單內顯示直屬主管簽核路線、HR 排班表格和異常／CSV 操作。使用淺中性色、森林綠、黃銅色及磚紅狀態色；不延用舊深藍側欄與舊卡片版面。
- 已產生五個主要場景：工作台、主管簽核、加班申請、HR 排班、HR 出勤異常；圖片與詳細設計原則見 [全站重新設計提案](../docs/ui-redesign/README.md)，生成提示及素材來源記於 `.impeccable/mocks/decision/*.prompt.md`。
- 設計稿只作為介面提案。示意資料不代表真實人員、部門、班別或公司政策；工作日時間軸保留上／下班打卡，不加入未納入目前 API 的休息打卡。簽核路線維持既有直屬主管流程。
- 初稿校對修正兩項不符合已知事實的內容：移除生成出的具體人名／部門並改用示範值、刪除未納入第一階段的休息打卡事件；簽核到期時間改為每關 3 個日曆日的已確認預設。其他班別、地點、事件日期仍只屬明示的示範內容。
- 此步只建立視覺稿及設計紀錄，沒有改寫正式 Web UI；`http://localhost:5100` 仍顯示之前的舊介面。下一步需先依使用者對新設計稿的回饋收斂，再重做全站介面並執行桌機／窄螢幕瀏覽器驗收。

## 2026-11-08：使用者退回沿用舊介面的設計

使用者檢視預覽後指出，我為何根據「捷報」的設計去做；原系統有問題，使用者要我重新設計，不是照抄。這項回饋正確：我先前把「修改既有網頁」誤解為沿用專案現有的深藍側欄、卡片版面和導覽，再在上面加入新功能，沒有完成設計工作。

使用者確認重設範圍為整個電腦版簽核與出勤工作流程，而不是只改出勤頁，並表示由我全盤設計。先前通過的建置及瀏覽器測試只證明 API／功能流程可用；舊畫面不視為已驗收，Web 第一階段在新設計完成前不標記為最終交付。下一輪須重新建立資訊架構、頁面組成、互動及視覺系統，維持產品功能和資料流程，不把舊版視覺當作設計依據。使用者未提供逐條問題清單，因此以全站任務盤點設計改善，不將推測歸因於使用者。交付方式已確認為先看高保真視覺稿，再進入互動實作。

## 2026-11-08：套用全站新設計並完成本機驗收

- 使用者看過高保真方向後要求直接套用。已把「工作日調度台」實作至電腦版全站，重新安排為水平任務導覽、每日工作台、併排待簽清單／案件詳情、員工出勤與申請、HR 班別排班和異常管理；人員、流程、表單及系統管理沿用同一套視覺語言。設計方向與實際驗收圖見 [工作日調度台](../docs/ui-redesign/README.md)。
- 新增共同設計 token 與響應式版面，桌機維持分欄工作區，窄螢幕改為單欄並可橫向瀏覽導覽。動態表單詳情從已發布表單版本取欄位標籤，並將補卡日期時間和打卡類型轉成易讀顯示。
- 保留既有 API、Cookie／CSRF、角色權限、簽核及 SQLite 預覽資料。未加入自動計薪、日結工時計算、假別額度帳或未核准的整日缺卡判定。
- `npm run build`：通過。`dotnet build ApprovalFlow.sln --no-restore -m:1 -v quiet`：成功，0 警告、0 錯誤。
- `dotnet run --project tests/ApprovalFlow.IntegrationChecks/ApprovalFlow.IntegrationChecks.csproj --no-build -- --ui-check --sqlite`：桌機及 390px 窄螢幕瀏覽器驗收通過，涵蓋差勤申請與主管簽核、補卡核准更正、HR 班別／排班／異常／CSV，以及表單、人員、權限隔離等回歸。
- 測試曾因表格中先前已取消的排班列使「已取消」字串斷言過早成立；驗收已改為鎖定本輪建立的班別列並等待取消表單收起，重跑通過。這是測試選取範圍問題，未發現 HR 頁籤切換的產品故障。
- 瀏覽器畫面存於 `tests/ui-artifacts/acceptance/`：`dashboard-desktop.png`、`approval-queue-desktop.png`、`approval-queue-mobile.png`、`attendance-exceptions-desktop.png` 與 `attendance-exceptions-mobile.png`。
- 驗收後已重啟 `http://localhost:5100` 新版預覽，`/health/ready` 回報 SQLite ready；仍使用原 `App_Data/approvalflow.db`，未重設既有預覽資料。
- 公司差勤政策、SQL Server 空資料表建置及公司 UAT 尚未完成。原生 App 尚未開始，按先 Web 後 App 的既定決策處理。

## 2026-11-08：人資改為固定日班異常管理

- 使用者確認公司沒有逐人排班需求，全員採固定日班；人資作業只需出勤異常。另確認異常先只列出已有打卡但上下班未配對的紀錄，不列出整日未打卡。
- 已將 HR 畫面改為單一「出勤異常」工作區，移除班別／排班分頁、表單及操作；保留日期、員工／部門篩選、異常清單、異常 CSV 與打卡明細 CSV。工作台及個人出勤說明同步改為固定日班語意。
- 固定上下班時間及工作日／假日規則尚未提供，因此目前不推算遲到、早退或整日缺卡。舊流程紀錄中曾建置的排班畫面驗收已被此決策取代；新驗收會確認 HR 畫面不顯示排班管理。
- 已更新 [決策紀錄](docs/decisions.md)、[Web 第一階段](../docs/attendance-web-phase1.md)、[整體規劃](../docs/attendance-system-plan.md) 與[設計紀錄](../docs/ui-redesign/README.md)。
- `npm run build`：通過。`dotnet build ApprovalFlow.sln --no-restore -m:1 -v quiet`：成功，0 警告、0 錯誤。
- SQLite 瀏覽器驗收重跑通過桌機及 390px 窄螢幕；確認 HR 頁沒有班別／排班分頁或表單，並驗證日期、員工／部門篩選、未配對異常及兩種 CSV。表單、人員、主管簽核及角色隔離回歸也通過。
- Impeccable `detect --json` 對主要頁面與樣式回傳 `[]`。新版 HR 異常截圖已更新到 `tests/ui-artifacts/acceptance/attendance-exceptions-{desktop,mobile}.png`。
- 預覽重新載入後仍使用原 SQLite 資料庫；本輪未清除或重設預覽資料。

## 2026-11-08 申請表單自動派送簽核流程
- 溝通紀錄：使用者指出申請表單為何還需要選流程。原畫面沿用可供申請人選擇多條路線的通用能力，讓一般員工承擔了流程判斷，增加誤選風險。
- 決策：申請人只選要填的表單；一般請假、請購及人事動態表單一律依管理員在流程／表單設定中的預設流程自動派送。
- 畫面：移除申請者的流程下拉選單，改為唯讀顯示預設簽核路線；未設定可用預設流程時，提示聯絡管理員並停用送出。既有草稿保留已指定的流程。
- 相容處理：標準表單流程 API 會同時提供「預設流程」及允許明確指定的流程，確保預設流程即使不開放明確指定仍可在畫面預覽。
- 管理端的「允許系統整合指定此流程」只供特殊整合情境；一般申請者不再選流程。
- 建置結果：`npm run build` 成功；停止預覽服務排除 DLL 檔案鎖後，`dotnet build ApprovalFlow.sln --no-restore -m:1 -v quiet` 成功（0 警告、0 錯誤）。已使用原 SQLite 資料庫重新啟動預覽，`/health/ready` 回報 SQLite ready。

## 2026-11-08：手機 App 首輪 Android 預覽

- 使用者確認暫停網頁工作並開始 App。依既定方向以獨立的 `Attendance.Mobile/` 建置 .NET MAUI 原生 App；iOS 待 macOS 工具鏈可用時驗證。
- 已完成四個分頁：首頁摘要、出勤軌跡與未配對異常、請假／加班／出差／補卡表單、主管待辦。一般申請人不選簽核流程；畫面保留管理端預設路線的概念。
- 安全邊界：所有內容是範例資料；打卡、表單送出及簽核按鈕只顯示預覽提示，不寫本機正式資料或伺服器。沒有登入、API 呼叫、GPS 權限或背景定位。正式 App 登入沿用 D-005 的 Entra OIDC Authorization Code + PKCE 決策；現有 API 尚未支援原生 App Bearer 驗證，完成前不可啟用正式資料操作。
- Android 套件還原成功。直接從含中文的工作區路徑建置時，Android 資源打包工具回報 AAPT2265；改由 `%TEMP%\ApprovalFlowMobilePreview` ASCII Junction 指向同一工作區後建置成功。已新增 `build-android.ps1` 固定此建置方式並輸出 APK。
- 驗證：`Attendance.Mobile/build-android.ps1` 成功，0 警告、0 錯誤；`Attendance.Mobile/artifacts/Attendance.Mobile-preview.apk` 已產生。APK 與 MAUI 建置輸出檔 SHA-256 一致：`46D456443AAB2A66441B8E7DED69D2DFCFB9B1BBCD74FD9110479DC1F6BA6B96`。
- 限制：此環境沒有連線 Android 裝置或可用 AVD，尚未做安裝及互動煙霧測試；XAML/C# 編譯與 APK 封裝已通過。iOS 尚未建置。
- 文件已同步：[README](README.md)、[決策紀錄](docs/decisions.md)、[測試策略與結果](docs/testing-plan.md)。

## 2026-11-08：OPPO Android 16 真機啟動問題診斷與修正

- 使用者連接手機並授權 USB 偵錯後，ADB 讀到 OPPO CPH2699、Android 16／API 36、ARM64、1080×2400、約 7.2 GiB RAM。APK 的最低 API 21 且包含 ARM64，裝置規格相容；舊 APK 已安裝。
- 真機第一次啟動的 logcat 顯示 Debug APK 使用 .NET Fast Deployment，但單獨側載時沒有 IDE 額外推送的 managed assemblies，Mono runtime 因而中止。將建置腳本改成 Release APK，讓所有執行組件隨 APK 封裝。
- Release APK 第二次啟動抓到 XAML `XamlParseException`：`StaticResource not found for key Button`，位置在共用 `Styles.xaml`。一般 `Button` 樣式是隱含樣式，不能用字串鍵 `Button` 當 `BasedOn` 資源。已命名共用基礎樣式為 `BaseButton`，並讓一般、Outline、Quiet 樣式都明確以它為基礎。
- 修正後 `build-android.ps1` Release 建置成功（0 警告、0 錯誤、兩架構組件完成）；以 `adb install -r` 更新到使用者手機，再用 Android Activity 啟動。啟動 8 秒後程序仍存活且主畫面 Activity 在前景，近期 logcat 沒有啟動崩潰標記。
- 成功畫面截圖：`artifacts/device-startup.png`（手機當時顯示出勤頁）。Release APK SHA-256：`9D2275482E1059EA60B3469AB9FA27118054CFC46DF6E72067353B322D602DE0`。
- 已更新 [建置腳本](build-android.ps1)、[README](README.md)、[測試策略](docs/testing-plan.md)及[整體規劃](../docs/attendance-system-plan.md)。目前證實可安裝及啟動畫面；四分頁導覽、表單欄位及回退互動仍待完整驗收。iOS 尚未建置。
