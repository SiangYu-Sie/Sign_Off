# Microsoft 365 Email 通知設定

ApprovalFlow 使用資料庫 Outbox 與 Microsoft Graph `sendMail`。簽核交易只建立待寄通知，背景服務再取得應用程式權杖並寄送；Graph 暫時失敗不會回滾簽核結果。

## 1. Microsoft Entra 設定

1. 建立專用 App Registration，或使用已核准的 ApprovalFlow 機密用戶端應用程式。
2. 在 **API permissions** 加入 Microsoft Graph 的 **Application permission**：`Mail.Send`。
3. 由租戶管理員執行 **Grant admin consent**。
4. 建立專用寄件信箱，例如 `approvalflow@company.com`。
5. 在 Exchange Online 限制此應用程式只能存取專用寄件信箱，避免 `Mail.Send` 可作用於不必要的信箱。
6. 建立 Client Secret。正式環境更建議改用憑證或受控身分；目前版本先支援 Client Secret。

Microsoft 官方參考：

- [Microsoft Graph user: sendMail](https://learn.microsoft.com/en-us/graph/api/user-sendmail?view=graph-rest-1.0)
- [OAuth 2.0 client credentials flow](https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-client-creds-grant-flow)
- [Microsoft Graph permissions reference](https://learn.microsoft.com/en-us/graph/permissions-reference)

## 2. Windows Server／IIS 設定

不要將真正的 Client Secret 寫入 `appsettings.json` 或版本控制。透過 IIS 應用程式集區環境變數或受保護的部署設定提供：

```text
Email__Enabled=true
Email__TenantId={Microsoft Entra tenant GUID}
Email__ClientId={App Registration client GUID}
Email__ClientSecret={secret value}
Email__SenderUserId=approvalflow@company.com
Email__PollIntervalSeconds=15
Email__BatchSize=10
Email__MaxAttempts=5
```

設定完成後重新啟動 ApprovalFlow 的 IIS Application Pool。

## 3. 寄送與重試規則

- 送出申請：通知第一位簽核人。
- 同意：通知下一位簽核人；最後一關通知申請人已核准。
- 退回／駁回：通知申請人並包含原因。
- 轉簽：通知新的簽核人。
- 撤回：停止舊的等待／失敗通知，通知申請人與已啟用且資料已確認的原指派簽核人；依人員 ID 去重。寄送前及失敗重試時再次檢查案件，已寄出或正在外部寄送的通知無法保證收回。詳見[案件撤回規則](request-lifecycle.md)。
- 預設最多嘗試 5 次，間隔約為 1、2、4、8、16 分鐘。
- 背景程序中斷時，處理鎖定超過 5 分鐘的通知可由其他執行個體接手。
- Microsoft Graph 已接受但應用程式尚未寫回 `Sent` 前若程序中斷，可能產生重複通知；這是外部寄信服務採至少一次傳遞時的已知邊界。

## 4. 管理 API

管理員可從「系統維運 → Email 通知」查詢及重新排程，操作說明見[維運管理](operations-administration.md)。目前本機登入使用 Cookie／CSRF，並核對資料庫中的管理員資格。

需要 `ApprovalFlow.Admin` App Role：

```http
GET /api/admin/email-notifications?status=Failed&page=1&pageSize=20
```

重新排程失敗或等待中的通知：

```http
POST /api/admin/email-notifications/{id}/retry
Authorization: Bearer {admin-access-token}
If-Match: "{base64-row-version}"
```

通知狀態：

- `Pending`：等待背景工作或下一次重試。
- `Processing`：已由背景工作租用處理。
- `Sent`：Graph 已接受寄送。
- `Failed`：已達最大嘗試次數，等待管理員重送。
- `Cancelled`：案件撤回、草稿刪除，或催簽對應關卡／收件人已失效後停止寄送；不能重新排程。寄送中的舊通知由背景工作依案件狀態停止後續重試。

## 5. 上線檢查

1. 確認寄件信箱可登入 Exchange Online 且未被停用。
2. 確認 `Mail.Send` 為 Application 權限並完成管理員同意。
3. 用測試申請觸發通知。
4. 管理 API 中應依序看到 `Pending`、`Processing`、`Sent`。
5. 暫時提供錯誤 Secret，確認通知最後進入 `Failed` 且不影響簽核結果。
6. 修正 Secret 後使用管理 API 重送並確認成功。

## 6. 逾期催簽與升級通知（D07）

管理員在「系統維運 → 簽核期限」啟用自動催簽、設定間隔（1～720 小時），並選擇是否啟用升級通知。兩個開關預設關閉；升級須先啟用催簽。設定與期限政策一起在案件首次送出時保存，修改設定只影響之後首次送出的案件。舊快照未含升級欄位時視為關閉，沒有期限政策快照的舊案件不自動催簽。

背景程序每分鐘檢查仍在簽核中的當輪 Pending 工作。超過到期時間後排程第一封 `ApprovalOverdue`；後續以到期時間為基準，每個間隔最多建立一封。已有 Pending／Processing 催簽時不堆積，伺服器停機後只補當前區間，不補寄所有錯過的區間。失敗通知仍可依既有重試流程處理；若已排程更新區間的催簽，舊區間不能再由管理員重試。

依使用者確認，逾期達一個催簽間隔後，排程 `ApprovalEscalated` 通知目前簽核人的有效直屬主管；沒有有效主管、主管是本人或申請人時，改通知有效系統管理員，排除簽核人及申請人。停用、已交接停用及資料待確認人員均不列入。每個工作最多排程一輪升級通知；當下無有效收件人時會在下次輪詢重新尋找。主管變更後舊通知會停止，不額外重開已排程的升級輪次。內容只含案件編號、關卡及到期時間，不授予案件閱讀或簽核權限。

工作資料列鎖與通知複合唯一索引共同防止多個排程程序重複建立同一通知。寄送與重試前再次核對工作、案件、輪次、收件人資格及 Email。完成、退回、轉簽、交接、撤回或收件人失效後，未寄出的舊催簽會取消；轉簽／交接的替代工作依保留期限另行排程。已交付外部寄送的信無法收回，外部寄送中斷仍有前述至少一次傳遞的限制。

`Email:Enabled=false` 時仍可建立及檢視催簽佇列，但不會寄出；設定頁會顯示此狀態。需要應用程式持續執行背景工作；IIS 的常駐設定及正式郵件服務仍須部署驗收。正式環境勿以測試方式啟用公司寄送。

第 22 個 Migration `20261024100201_ApprovalReminderOutbox` 新增通知的工作 ID、區間編號、外鍵及唯一索引；不修改既有期限政策或郵件內容。有催簽歷史時會拒絕向下遷移丟失去重資料，應以遷移前備份還原。
