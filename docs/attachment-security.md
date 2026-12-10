# 附件安全掃描與隔離設定

ApprovalFlow 上傳附件後先寫入 `quarantine/`，背景工作掃描為 `Clean` 才移至 `clean/`。未通過掃描的附件不可下載，也不可隨表單送出。

## 掃描狀態

- `Pending`：等待掃描或下一次重試。
- `Scanning`：背景工作已取得 5 分鐘處理租約。
- `Clean`：掃描完成，檔案已移至 `clean/`，可依表單權限下載。
- `Infected`：發現病毒、EICAR 測試碼或不符副檔名的檔案簽章；保留在隔離區。
- `Error`：已達最大掃描次數，等待管理員重排。

掃描器或檔案系統暫時失敗時，預設最多嘗試 5 次，約於 1、2、4、8、16 分鐘後重試。

## 開發模式

`appsettings.json` 預設：

```json
{
  "Antivirus": {
    "Enabled": true,
    "Mode": "Development"
  }
}
```

開發檢查器只驗證 PDF、PNG、JPEG 的檔案魔術碼，並偵測 EICAR 測試字串。它只供本機流程測試，不能視為正式防毒產品。

## Windows Server／ClamAV

正式環境建議安裝 ClamAV，使用 `freshclam` 更新病毒碼，並讓 `clamd` 以 Windows Service 執行。ClamAV 官方文件指出 TCP 介面沒有加密或驗證，因此只能綁定 `127.0.0.1` 或由防火牆限制於受信任網段，不可直接暴露至一般公司網路或網際網路。

`clamd.conf` 至少確認：

```text
TCPSocket 3310
TCPAddr 127.0.0.1
StreamMaxLength 25M
```

ApprovalFlow 使用 `zINSTREAM`，以 4-byte big-endian 長度分塊傳送檔案，最後傳送零長度區塊。`StreamMaxLength` 必須高於系統允許的最大附件大小。

官方參考：

- [ClamD Protocol](https://docs.clamav.net/manual/Usage/ClamdProtocol.html)
- [ClamAV Configuration](https://docs.clamav.net/manual/Usage/Configuration.html)
- [Running ClamAV Services](https://docs.clamav.net/manual/Usage/Services.html)
- [ClamAV Scanning](https://docs.clamav.net/manual/Usage/Scanning.html)

## IIS 環境變數

```text
Antivirus__Enabled=true
Antivirus__Mode=ClamAv
Antivirus__ClamAvHost=127.0.0.1
Antivirus__ClamAvPort=3310
Antivirus__ConnectTimeoutSeconds=10
Antivirus__ScanTimeoutSeconds=60
Antivirus__PollIntervalSeconds=10
Antivirus__BatchSize=5
Antivirus__MaxAttempts=5
```

變更後重新啟動 ApprovalFlow Application Pool。

## 管理 API

管理員可從「系統維運 → 附件掃描」查詢及重新掃描，操作說明見[維運管理](operations-administration.md)。畫面不提供解除隔離或繞過掃描的操作；目前本機使用 Cookie／CSRF 與資料庫管理員授權。

需要 `ApprovalFlow.Admin` App Role：

```http
GET /api/admin/attachment-scans?status=Infected&page=1&pageSize=20
```

重新排程 `Pending`、`Infected` 或 `Error` 附件：

```http
POST /api/admin/attachment-scans/{attachmentId}/rescan
Authorization: Bearer {admin-access-token}
If-Match: "{base64-row-version}"
```

乾淨或正在掃描的附件不可重排。一般使用者不會看到病毒名稱或掃描器內部錯誤。

## 上線驗證

1. 執行 `freshclam` 並確認病毒碼更新成功。
2. 啟動 `clamd`，確認只監聽本機或受信任介面。
3. 上傳正常 PDF，確認狀態變成 `Clean` 並可下載。
4. 上傳官方 EICAR 測試檔，確認狀態變成 `Infected` 且無法下載。
5. 停止 `clamd`，確認附件重試後進入 `Error`，且表單仍無法送出。
6. 恢復 `clamd`，由管理 API 重排並確認成功。
7. 確認 `quarantine/` 與 `clean/` 目錄只允許 IIS Application Pool 身分及系統管理員存取。
