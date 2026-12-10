using System.Net;
using System.Text;
using ApprovalFlow.Application.PersonnelImport;

namespace ApprovalFlow.ImportPreview;

public static class PreviewHtmlRenderer
{
    public static string Render(PersonnelImportPreview preview)
    {
        static string E(string? text) => WebUtility.HtmlEncode(text ?? "—");
        static string Change(string value) => value switch
        {
            "New" => "新增暫存", "Updated" => "暫存有異動", "Unchanged" => "暫存未變更",
            "Conflict" => "資料衝突", "Review" => "需比對現有資料", _ => value
        };
        static string IssueList(IEnumerable<PersonnelImportIssue> issues) => string.Join("",
            issues.Select(i => $"<li class='{(i.Severity == "Error" ? "error" : i.Severity == "Warning" ? "warning" : "")}'>{E(i.Message)}</li>"));
        var html = new StringBuilder("""
            <!doctype html><html lang="zh-Hant"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <title>公司人員匯入預覽 · ApprovalFlow</title>
            <style>
            :root{color-scheme:light;font-family:"Segoe UI","Microsoft JhengHei",sans-serif;color:#23312c;background:#f5f5f0}
            *{box-sizing:border-box}body{margin:0}main{max-width:1400px;margin:auto;padding:40px 24px}
            header{border-bottom:3px solid #355e4d;padding-bottom:22px}h1{font-size:30px;margin:8px 0 12px}
            h2{font-size:21px;margin:0 0 14px}p{line-height:1.7;margin:8px 0}small,.muted{color:#5e6c65}
            section{margin-top:28px;background:white;padding:24px;border:1px solid #d7ddd6;border-radius:8px}
            .summary{display:flex;flex-wrap:wrap;gap:12px;padding-top:20px}.summary div{flex:1;min-width:150px;background:#e8eee7;padding:16px}
            .summary strong{display:block;font-size:28px}.error{color:#a02727}.warning{color:#805519}li{margin:6px 0;line-height:1.6}
            label{display:block;margin:12px 0 7px}input,select{font:inherit;padding:10px;border:1px solid #869b90;border-radius:4px;max-width:100%}
            input{width:340px}button{font:inherit;padding:8px 15px;background:#355e4d;color:white;border:0;border-radius:4px;cursor:pointer}
            .filters{display:flex;gap:16px;flex-wrap:wrap;align-items:end}.scroll{overflow:auto;margin-top:16px}
            table{border-collapse:collapse;width:100%;font-size:14px}caption{text-align:left;padding:8px 0;color:#5e6c65}
            th{background:#edf1ec;text-align:left;white-space:nowrap}td,th{padding:12px;border-bottom:1px solid #dfe5de;vertical-align:top}
            td ul{padding-left:18px;margin:0;min-width:200px}td.identifier{white-space:nowrap}code{overflow-wrap:anywhere;font-size:12px}
            .tag{display:inline-block;padding:3px 7px;background:#eef2ed;white-space:nowrap}footer{margin-top:24px;color:#5e6c65;font-size:13px}
            @media(max-width:600px){main{padding:20px 12px}section{padding:16px}h1{font-size:25px}.summary div{min-width:120px}}
            @media print{.filters,button{display:none}body{background:white}main{max-width:none;padding:0}.scroll{overflow:visible}table{font-size:10px}section{break-inside:auto}thead{display:table-header-group}}
            </style></head><body><main><header><small>ApprovalFlow / 公司人員資料</small><h1>匯入預覽</h1>
            <p>部門及人員先暫存，主管可之後在系統設定。此頁沒有執行匯入或修改帳號的功能。</p>
            """);
        var warningPeople = preview.People.Count(x => x.Issues.Any(i => i.Severity is "Warning" or "Error"));
        html.Append($"<div class='summary'><div><strong>{preview.People.Count}</strong>人員</div><div><strong>{preview.Organizations.Count}</strong>組織節點</div><div><strong>{warningPeople}</strong>人員待確認</div><div><strong>{preview.People.Count(x => x.Change == "Updated")}</strong>相較前次暫存有異動</div></div></header>");
        html.Append($"<section><h2>本次資料狀態</h2><p>資料庫：{(preview.DatabaseCompared ? "已完成唯讀比對" : "尚未比對（離線模式）")}；目前結果尚未套用。主管、Entra 帳號配對與在職狀態仍待設定或確認。</p><ul>{IssueList(preview.Issues)}</ul>");
        html.Append($"<p class='muted'>人員來源：{E(preview.SourceFile)}／{E(preview.SourceSheet)}；組織來源：{E(preview.OrganizationSourceFile)}。已略過 {preview.SkippedNonPersonnelRows} 列非人員內容。</p>");
        html.Append($"<p class='muted'>新增 {preview.People.Count(x => x.Change == "New")}、異動 {preview.People.Count(x => x.Change == "Updated")}、未變更 {preview.People.Count(x => x.Change == "Unchanged")}、衝突 {preview.People.Count(x => x.Change == "Conflict")}；此統計比較前次暫存，並非已寫入資料庫的結果。</p></section>");
        html.Append("<section><h2>組織階層與名稱對照</h2><p class='muted'>顯示名稱暫採組織圖；業務處對應營業處、業務部對應營業部，已依確認結果合併對照。人數為直接所屬，不含下層單位。</p><div class='scroll'><table><thead><tr><th scope='col'>組織</th><th scope='col'>上層</th><th scope='col'>代碼草案</th><th scope='col'>來源別名</th><th scope='col'>人數</th><th scope='col'>比對／待確認</th></tr></thead><tbody>");
        foreach (var node in preview.Organizations)
            html.Append($"<tr><td>{E(node.Name)}</td><td>{E(node.ParentName)}</td><td>{E(node.Code)}</td><td>{E(string.Join("、", node.Aliases))}</td><td>{node.DirectMemberCount}</td><td>{E(node.Status == "New" ? "預計新增組織" : Change(node.Status))}<ul>{IssueList(node.Issues)}</ul></td></tr>");
        html.Append("</tbody></table></div></section><section><h2>人員暫存清單</h2><div class='filters'><div><label for='search'>搜尋姓名、員工編號、Email 或部門</label><input id='search' type='search' placeholder='輸入關鍵字'></div><div><label for='status'>顯示範圍</label><select id='status'><option value='all'>全部人員</option><option value='attention'>待確認／衝突</option><option value='Conflict'>資料衝突</option><option value='Updated'>暫存有異動</option></select></div><button type='button' id='print'>列印預覽</button></div><p id='result-count' aria-live='polite'></p><div class='scroll'><table><caption>來源列號可回查 Excel；未保存私人電話或公務機。</caption><thead><tr><th scope='col'>來源列</th><th scope='col'>員工編號</th><th scope='col'>姓名</th><th scope='col'>來源部門／對應組織</th><th scope='col'>Email</th><th scope='col'>分機</th><th scope='col'>工作地</th><th scope='col'>暫存差異</th><th scope='col'>待確認</th></tr></thead><tbody id='people'>");
        foreach (var row in preview.People)
        {
            var attention = row.Issues.Any(i => i.Severity is "Warning" or "Error");
            html.Append($"<tr data-change='{E(row.Change)}' data-attention='{(attention ? "yes" : "no")}'><td>{row.SourceRow}</td><td class='identifier'>{E(row.EmployeeNumber)}</td><td class='identifier'>{E(row.DisplayName)}</td><td>{E(row.SourceDepartment)}<br><small>{E(row.OrganizationName)}</small></td><td>{E(row.Email)}</td><td>{E(row.Extension)}</td><td>{E(row.WorkLocation)}</td><td><span class='tag'>{Change(row.Change)}</span></td><td><ul>{IssueList(row.Issues)}</ul></td></tr>");
        }
        html.Append($"</tbody></table><p id='empty' hidden>沒有符合條件的人員。</p></div></section><footer><p>產生時間（UTC）：{preview.GeneratedAtUtc:yyyy-MM-dd HH:mm:ss}。預覽保存在本機，不會透過此頁向外傳送資料。</p><details><summary>來源指紋</summary><p>通訊錄 SHA-256：<code>{E(preview.SourceSha256)}</code></p><p>組織圖 SHA-256：<code>{E(preview.OrganizationSourceSha256)}</code></p><p>對照設定 SHA-256：<code>{E(preview.OrganizationMapSha256)}</code></p></details></footer>");
        html.Append("""
            </main><script>
            const search = document.querySelector('#search');
            const status = document.querySelector('#status');
            const rows = [...document.querySelectorAll('#people tr')];
            function filter() {
              const key = search.value.trim().toLocaleLowerCase();
              let visible = 0;
              for (const row of rows) {
                const matchesStatus = status.value === 'all' || (status.value === 'attention' ? row.dataset.attention === 'yes' : row.dataset.change === status.value);
                row.hidden = !matchesStatus || !row.textContent.toLocaleLowerCase().includes(key);
                if (!row.hidden) visible++;
              }
              document.querySelector('#result-count').textContent = `顯示 ${visible} / ${rows.length} 人`;
              document.querySelector('#empty').hidden = visible > 0;
            }
            search.addEventListener('input', filter);
            status.addEventListener('change', filter);
            document.querySelector('#print').addEventListener('click', () => window.print());
            filter();
            </script></body></html>
            """);
        return html.ToString();
    }
}
