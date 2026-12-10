# 出勤與簽核手機 App

獨立的 .NET MAUI 專案，目標為 Android 與 iOS。第一輪提供可安裝的 Android 互動預覽，包含首頁、出勤、申請與待辦四個分頁。

## 目前可預覽的功能

- 首頁：今日出勤摘要、快速申請入口、待簽提醒。
- 出勤：範例打卡軌跡與未配對打卡異常；不推算整日缺卡，也不使用 GPS。
- 申請：請假、加班、出差、補卡表單，含必要欄位檢查；流程由管理端預設，申請人不選流程。
- 待辦：範例案件檢視、同意與退回操作。
- 所有頁面顯示預覽資料；打卡、送出及簽核操作不會寫入伺服器或本機正式資料。

## 下載與執行

Android 預覽 APK：[`artifacts/Attendance.Mobile-preview.apk`](artifacts/Attendance.Mobile-preview.apk)

在 Android 測試機安裝此 APK 即可預覽。已在 OPPO CPH2699（Android 16、ARM64）安裝並成功啟動；啟動畫面截圖見 [`artifacts/device-startup.png`](artifacts/device-startup.png)。四個分頁及表單的完整操作仍待逐項驗收。

## 建置

Windows 工作區路徑含中文，Android 資源打包工具無法直接處理該路徑。請從專案根目錄執行下列指令；腳本會建立指向目前工作區的 ASCII 暫存 Junction，以 Release 模式封裝可單獨安裝的 APK，完成後複製到 `artifacts/`。Debug 快速部署 APK 缺少 IDE 部署時才會另外推送的組件，不可直接側載。

```powershell
.\Attendance.Mobile\build-android.ps1
```

目前已在 Windows／.NET MAUI 10 環境以 `net10.0-android` 建置成功，並在 Android 16 真機啟動確認。iOS 建置需要 macOS 與 Apple 簽章環境。

## 正式版前置工作

正式登入已決定採用 Entra OIDC Authorization Code + PKCE。現有 API 尚未提供原生 App 所需的 OIDC／Bearer 驗證，因此目前不登入、不連 API，也不寫入真實出勤或簽核資料。後續需先完成 API 身分驗證與權限驗證，再串接正式資料。

其他政策仍須依公司核准：打卡定位（目前不使用）、離線打卡、固定日班異常規則與正式 App 識別碼。

## 專案文件

- [整體規劃](../docs/attendance-system-plan.md)
- [決策紀錄](docs/decisions.md)
- [開發與溝通紀錄](PROJECT_LOG.md)
- [測試策略與執行結果](docs/testing-plan.md)
