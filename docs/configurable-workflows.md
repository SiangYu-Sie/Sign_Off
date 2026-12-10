# 可設定簽核流程

ApprovalFlow 的簽核引擎不認識「金額」、「假別」等特定業務概念。流程條件統一使用：

```text
FieldKey + Operator + ComparisonValue
```

例如預設請購流程的額外關卡條件是：

```text
purchase.totalAmount GreaterThan 50000
```

這只是 Migration 建立的預設流程條件，可由管理員建立新版本替換；不是寫死在簽核引擎中的規則。

## 資料結構

- `WorkflowDefinition`：穩定的流程代碼、名稱、適用表單、預設及可選狀態。
- `WorkflowVersion`：草稿、已發布或已退役的不可覆寫版本。
- `WorkflowStep`：關卡順序、顯示名稱及簽核人規則。
- `WorkflowCondition`：表單欄位、通用運算子與比較值。
- `FormRequest.SelectedWorkflowDefinitionId`：草稿選擇的流程。
- `WorkflowInstance`：送出時使用的流程定義、版本及名稱快照。
- `ApprovalTask.StepName`：解析後每個實際關卡的名稱快照。

## 簽核人規則

- `DirectManager`：申請人的直屬主管。
- `DepartmentManager`：申請部門主管。
- `RootOrganizationManager`：組織樹最上層部門的主管。
- `SpecificUser`：指定啟用中的同仁。

若同一人重複出現在路線中，或簽核人就是申請人，解析器會略過重複關卡。符合條件的關卡若找不到簽核人，送出會回傳驗證錯誤，不會建立不完整流程。

## 通用運算子

目前支援：

- `Equals`、`NotEquals`
- `GreaterThan`、`GreaterThanOrEqual`
- `LessThan`、`LessThanOrEqual`
- `Contains`
- `IsEmpty`、`IsNotEmpty`

同一關卡的多個條件使用 AND；全部成立才進入該關卡。

## 已註冊表單欄位

請假：

- `leave.type`
- `leave.hours`
- `leave.startAt`
- `leave.endAt`

請購：

- `purchase.totalAmount`
- `purchase.requiredDate`
- `purchase.vendorName`

新增表單時，應在 `WorkflowFieldCatalog` 註冊可公開給流程使用的欄位，並在 `FormWorkflowFieldValues` 提供案件值。流程解析器本身不需修改。

## 版本與案件快照

C03 已加入共用條件檢查，建立草稿及發布時均檢查欄位、運算子與比較值。發布動態流程時也檢查仍可能首次送出的舊表單草稿；不相容回傳 422 與具體版本／關卡／欄位。無公開欄位的正式表單仍可建立不帶條件的流程。是／否欄位不提供「包含」，日期依欄位型別判斷，一般文字不再猜測為日期。完整規則及發布鎖定方式見 [動態表單設計器](dynamic-form-designer.md)。本輪已建置，尚未執行功能驗收。

管理員編輯既有流程時會建立新草稿版本，再明確發布。發布新版本後：

- 新送出的案件使用最新已發布版本。
- 已送出的案件保留原 `WorkflowVersionId`。
- 退回補件後重新送出仍使用原流程版本；條件欄位未變更時回原關卡原簽核人續簽，條件欄位有變更時重新判斷並從第一關開始。
- 停用流程不影響已送出的案件。

### 退回重送政策（C04，2026-10-22 使用者確認）

D02 正式交接例外（同日使用者確認）：管理員明確停用並交接時，接手人承接未結案案件的原主管職責。原快照不改寫，另存交接鏈並於重送時解析；一般主管異動及個別轉簽仍沿用以下政策。詳見[停用前盤點與交接](personnel-offboarding.md)。

1. 轉簽後退回，一般補件回到原關卡原本指定的簽核人；不由轉簽接手者續簽。
2. 主管異動時沿用首次送出時的直屬、部門及最上層主管快照；條件改變而新增適用的主管關卡，同樣使用這份首次快照。當時未設定的主管不會事後自動補成現任主管。
3. 已鎖定流程版本的任一條件引用欄位，相較上一次送出有變更時，重新判斷條件並由第一個符合條件的關卡開始。即使條件結果恰好相同，仍重新簽核；未引用的說明等欄位改動不觸發整輪重簽。

執行機制：

- 工作保存 `WorkflowStepId`，指向案件鎖定流程版本的實際關卡 ID；執行序號僅供顯示及順序控制，不再用來猜測退回位置。
- 轉簽工作保存 `DelegatedFromTaskId`，沿用關卡名稱、ID、序號、輪次與期限；退回時保存 `LastReturnedTaskId`。多次轉簽以來源鏈找回原關卡工作，檢查同案件、同輪次、同關卡及無循環。
- 首次送出捕捉主管指派；每次送出保存流程條件值的 SHA-256 摘要。鍵值排序、數字標準化，日期依已鎖定欄位型別轉換。沒有流程條件的流程，不因未被引用的欄位改動而整輪重簽。
- 原關卡續簽以關卡 ID 定位，核對原指派人；條件變更則採完整的新路線。重送首個工作保存 `ResubmittedFromTaskId` 及 `RestartedForConditionChange`，多輪關聯可追溯。
- 送出仍核對實際需要簽核的人員資格；原主管已停用或待確認時回傳 422，沒有符合關卡時亦回傳 422，不會自動替換主管或建立空流程。
- 工作、輪次、條件摘要、申請狀態、通知與 `Request.Submitted` 稽核在同一次 SaveChanges 交易提交；既有 RowVersion 保護併發重送。
- 時間軸顯示轉簽來源、最近退回工作，及本輪續簽或因條件變更重簽的原因。

資料移轉：

- 第 17 個 `20261022131147_ApprovalTaskStepLineage` 加入關卡及轉簽關聯；只對目前退回輪次確實有唯一退回工作的資料補上退回指標。
- 第 18 個 `20261022131607_ApprovalResubmissionSnapshots` 加入原主管、條件摘要及重送關聯。
- 舊案件無法從執行序號或簽核人可靠還原關卡及原主管，不推測補值。缺快照／關卡來源的案件重送回傳 409，需人工確認資料；本機移轉前流程與工作皆 0 筆，無此類待處理案件。
- 有新的關聯或快照資料時禁止直接降版，以免丟失歷史；需還原移轉前備份。此輪已建置，功能、並行及故障回復驗收尚待執行。

## API

一般登入者：

- `GET /api/workflows/available?formType=Leave`
- `GET /api/workflows/available?formType=Purchase`

管理員：

- `GET /api/admin/workflows`
- `GET /api/admin/workflows/fields?formType={formType}`
- `POST /api/admin/workflows`
- `POST /api/admin/workflows/{id}/versions`
- `POST /api/admin/workflows/{id}/versions/{versionId}/publish`
- `POST /api/admin/workflows/{id}/disable`

管理 API 需要 `ApprovalFlow.Admin`。建立、發布及停用都會寫入稽核紀錄。

### 管理端版本檢查（C02）

- 查詢及建立定義的回應包含 `rowVersion`，新增版本、發布及停用皆須提供 `If-Match: "<rowVersion>"`；建立全新定義不需提供。
- 新版本回應中的 `definitionRowVersion` 為更新後的定義版本；建立後立即發布時改用這個值。子版本列表中的同名欄位代表回應當下的整份定義版本。
- 缺版本 428、格式錯誤 422、資料已更新 409，沿用共用 Problem Details 格式。前端不自動使用新版本覆蓋；保留畫面內容，提供重新載入入口。草稿已保存但發布未確認時，返回流程庫查閱版本狀態，可直接發布最新草稿。
- 新增版本、發布與停用先在交易內更新定義以核對 RowVersion，再寫入其餘資料。發布的舊版退役、新版發布、預設流程調整與稽核全部一併提交；任何步驟失敗即回復。先儲存退役狀態，避免正式版唯一索引與新版發布產生順序衝突。
- 第 16 個 Migration `20261022124627_DefinitionPublicationConcurrency` 加入兩種定義的 RowVersion 及 `UX_WorkflowVersions_Published`／`UX_FormVersions_Published` 唯一索引。每份定義最多一個正式版；既有重複正式版將阻擋移轉，需人工確認後處理。
- 特定版本／代碼唯一索引競爭及管理交易的死結回傳 409。預設流程的跨定義全域唯一性與流程名稱／選用設定的獨立版本快照，未包含在本輪範圍。

## 管理畫面

左側「流程設定」提供：

- 流程庫與已發布路線圖。
- 流程代碼、名稱、表單類型及說明。
- 預設流程與是否允許申請人選擇。
- 關卡新增／移除與簽核人規則。
- 表單欄位、運算子及比較值條件。
- 儲存新版本並發布。

請假與請購編輯器會列出該表單可選的已發布流程，並在送出前顯示路線與條件關卡。

## 期間代理（D08）

管理員從「系統維運 → 期間代理」建立原簽核人、代理人、起始日、截止日及原因。使用台北日期，兩個邊界日均包含在內。原簽核人及代理人在建立時須為啟用且資料已確認、未交接停用的人員。這是簽核工作的代理設定，與請假單的工作代理人欄位分開。

只在每一關啟用時套用一層代理；等待中的關卡仍保留原指派。既有 Pending 待辦不因新設定而轉移，代理到期或取消也不收回已交付工作。手動轉簽依明確指定的對象處理，不再套用期間代理。代理人若為本案申請人、停用、交接停用或資料待確認，保留有效原簽核人並在工作及稽核中記錄略過原因；原路線本身仍須通過既有資格檢查。

同一原簽核人的日期不可重疊，截止日當天也算重疊。循環檢查會沿代理關係求共同日期；A→B、B→C、C→A 只在三段期間確有交集時拒絕，前一代理已到期後才開始的反向代理可建立。設定異動在資料庫交易中取得跨執行個體鎖，避免同時新增互相繞過檢查；正式 API 另沿用人員指派鎖，協調送出、啟用關卡與人員異動。

原簽核人可檢視與自己相關的代理案件；只有實際指派人能簽核，不因原角色而獲得平行簽核權限。時間軸顯示原簽核人及套用／略過結果。代理人退回後，補件仍回到原關卡角色，並依重新啟用當下的有效設定決定實際簽核人；流程原主管快照及交接規則保持可追溯。

設定建立後不直接覆寫人員及日期；需要修改時，附原因取消原設定，再建立新設定。取消使用 `If-Match`，過期版本拒絕且介面保留輸入，重新載入確認後才能繼續。設定與套用決策都留下稽核，沒有刪除歷史的 API。管理清單每頁 20 筆並保留已到期／已取消紀錄。

- `GET /api/admin/scheduled-proxies?page=1&pageSize=20`
- `POST /api/admin/scheduled-proxies`：`principalId`、`proxyId`、`startDate`、`endDate`、`reason`。
- `POST /api/admin/scheduled-proxies/{id}/cancel`：`reason` 及 `If-Match`。

第 23 個 Migration `20261024101307_ScheduledApprovalProxies` 新增設定表與工作追溯欄位，既有工作不回填代理或改動指派。已有代理設定或套用歷史時拒絕向下移轉丟棄歷史，應由移轉前備份還原。
