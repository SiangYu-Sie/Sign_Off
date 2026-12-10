# 我的申請報表匯出

登入使用者可將自己建立的申請匯出為 UTF-8 CSV。檔案包含 BOM，可直接使用 Microsoft Excel 開啟。

```http
GET /api/requests/mine/export
Authorization: Bearer {access-token}
```

## 篩選條件

匯出與 `GET /api/requests/mine` 共用相同條件：

- `requestType`
- `status`
- `createdFrom`
- `createdTo`
- `keyword`

範例：

```http
GET /api/requests/mine/export?requestType=Purchase&status=Approved&createdFrom=2026-07-01T00:00:00%2B08:00&createdTo=2026-07-31T23:59:59%2B08:00
Authorization: Bearer {access-token}
```

## 欄位

- 申請單號
- 表單類型
- 狀態
- 版本
- 部門
- 內容摘要
- 請購總金額
- 建立時間、更新時間及送出時間（UTC）

## 安全與限制

- API 固定以目前登入者的 `ApplicantId` 限制資料，不接受指定其他申請人。
- 單次最多匯出 10,000 筆；超過時回傳 `413 Payload Too Large`，呼叫端應縮小日期或其他篩選範圍。
- 文字欄位會依 RFC 4180 慣例處理逗號、雙引號及換行。
- 可能被試算表解讀為公式的儲存格會加上文字前置符號，以降低 CSV Formula Injection 風險。
- 金額使用固定小數點格式，時間使用 UTC ISO 8601 格式。
