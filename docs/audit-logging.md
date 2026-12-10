# 稽核紀錄與管理查詢

ApprovalFlow 會將管理異動與簽核決策寫入 `AuditLogs`。稽核紀錄與原始操作共用同一個資料庫交易；原始操作若失敗或發生樂觀鎖衝突，不會留下誤導性的成功紀錄。

## 已記錄事件

- `OrganizationUnit.Created`
- `OrganizationUnit.Updated`
- `UserProfile.Created`
- `UserProfile.Updated`：基本資料前後值、確認旗標與審核說明；更正員工編號時保留原編號。
- `UserProfile.ManagerChanged`
- `UserProfile.OrganizationChanged`
- `UserProfile.StatusChanged`
- `EmailNotification.Retried`
- `Attachment.RescanScheduled`
- `ApprovalTask.Approve`
- `ApprovalTask.Return`
- `ApprovalTask.Reject`
- `ApprovalTask.Delegate`
- `Request.Submitted`：首次送出及每輪重送，保存流程版本、輪次、來源退回工作、首關 ID、條件摘要及是否因條件變更重簽；不保存欄位原值。
- `Request.DraftDeleted`：僅限從未送出的本人草稿，保存操作原因、刪除時間及停止的通知 ID；案件與附件實體資料留存。
- `Request.Withdrawn`：保存撤回原因、流程／輪次、取消工作、停止通知及實際通知人員 ID；歷史簽核保持不變。

`OrganizationUnit.Updated` 亦保存行政歸屬待確認旗標及變更原因。新增本機人員不啟用帳號、不建立密碼或 Entra 綁定；確認狀態的變更與資料及稽核共同提交。

每筆紀錄包含操作者、事件類型、目標類型與識別碼、必要的前後狀態、來源 IP 及 UTC 時間。Payload 不保存 Email 本文、附件內容、簽核意見正文、Access Token 或 Client Secret。

## 管理員查詢 API

管理員可從「系統維運 → 稽核紀錄」查詢、分頁及閱讀明細，也可由明細套用操作者或目標條件。時間以台北時間輸入及顯示；不提供稽核編輯或刪除。詳見[維運管理](operations-administration.md)。目前本機使用 Cookie 與資料庫管理員授權。

需要 `ApprovalFlow.Admin` App Role：

```http
GET /api/admin/audit-logs?page=1&pageSize=20
Authorization: Bearer {admin-access-token}
```

可用篩選條件：

- `eventType`：完整事件名稱，例如 `UserProfile.StatusChanged`
- `entityType`：目標類型，例如 `UserProfile`
- `entityId`：目標識別碼
- `actorId`：操作者的 ApprovalFlow 使用者 ID
- `fromUtc`、`toUtc`：ISO 8601 UTC 時間範圍
- `page`、`pageSize`：頁碼及每頁筆數；每頁最多 100 筆

範例：

```http
GET /api/admin/audit-logs?eventType=UserProfile.StatusChanged&fromUtc=2026-07-01T00:00:00Z&toUtc=2026-07-31T23:59:59Z
Authorization: Bearer {admin-access-token}
```

## 維運原則

- 應限制資料庫帳號，不允許應用程式管理介面更新或刪除 `AuditLogs`。
- 正式環境應依公司法遵政策設定保存期限、備份及唯讀封存。
- 管理員查詢本身受 App Role 保護；一般使用者無法讀取稽核紀錄。
- 若操作 Token 尚未對應至系統中的 `UserProfile`，`ActorId` 可能為 `null`，但仍會保留事件、來源 IP 與時間。
