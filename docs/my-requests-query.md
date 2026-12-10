# 我的申請與條件查詢

登入使用者可透過 `GET /api/requests/mine` 查詢自己建立的請假、請購及自訂表單申請。API 固定以目前登入者的 `ApplicantId` 限制資料範圍，不接受由呼叫端指定其他申請人。

本機前端使用既有 Cookie 登入，已提供總筆數、每頁 20／50／100 筆、前後頁及指定頁碼，並保留已套用篩選。詳見[個人清單分頁與工作台統計](personal-list-pagination.md)。

## 基本查詢

```http
GET /api/requests/mine?page=1&pageSize=20
Authorization: Bearer {access-token}
```

結果依最後更新時間由新到舊排序，摘要包含：

- 申請 ID、單號、表單類型及狀態
- 版本、部門、建立／更新／送出時間
- 請假事由或請購用途
- 請購總金額
- 供後續更新使用的 Base64 `rowVersion`

## 篩選條件

- `requestType`：`Leave`、`Purchase` 或 `Dynamic`
- `status`：`Draft`、`InReview`、`Returned`、`Approved`、`Rejected` 或 `Cancelled`
- `createdFrom`、`createdTo`：ISO 8601 建立時間範圍，會轉換為 UTC
- `keyword`：搜尋單號、請假事由、請購用途或供應商；最長 100 字元
- `page`、`pageSize`：頁碼及每頁筆數；每頁最多 100 筆

範例：

```http
GET /api/requests/mine?requestType=Purchase&status=Approved&createdFrom=2026-07-01T00:00:00%2B08:00&createdTo=2026-07-31T23:59:59%2B08:00&keyword=筆電&page=1&pageSize=20
Authorization: Bearer {access-token}
```

未知的類型或狀態、反向日期區間及過長關鍵字會回傳 `422 Unprocessable Entity`。

相同篩選條件亦可用於 CSV 報表；請參考 [我的申請報表匯出](request-export.md)。
