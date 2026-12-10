const todayKey = () => new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Taipei" }).format(new Date());
const shiftDate = (key, days) => {
  const date = new Date(`${key}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
};

export async function loadAttendanceAdmin({ root, api, preview, toast, escapeHtml: e, renderError }) {
  const today = todayKey();
  let fromDate = shiftDate(today, -30);
  let toDate = today;
  let keyword = "";

  root.innerHTML = `
    <section class="panel attendance-admin-intro">
      <div><p class="eyebrow">HR / ATTENDANCE</p><h2>出勤異常</h2>
        <p>公司採固定日班，這裡集中檢視已有打卡紀錄但上下班未配對的日期。</p></div>
      ${preview ? '<p class="personnel-notice">介面預覽：使用示範資料，操作不會寫入資料庫。</p>' : ""}
      <p class="attendance-policy-callout">目前不列出整日沒有打卡的日期；只依實際收到的打卡紀錄找出未配對情況。</p>
    </section>
    <section class="panel attendance-admin-panel">
      <div class="attendance-admin-section-heading">
        <div><h3>未配對打卡</h3><p>依日期與員工／部門篩選，並匯出異常或打卡明細。</p></div>
        <div class="attendance-admin-export-actions">
          <button class="button button-quiet" type="button" data-attendance-admin-reload>重新載入</button>
        </div>
      </div>
      <div id="attendance-admin-content"></div>
    </section>`;

  const owner = root.firstElementChild;
  root.querySelector("[data-attendance-admin-reload]").addEventListener("click", renderExceptions);
  await renderExceptions();

  async function renderExceptions() {
    const content = root.querySelector("#attendance-admin-content");
    if (!content) return;
    content.innerHTML = '<div class="loading-state">正在載入出勤異常…</div>';
    try {
      const exceptions = preview
        ? [{ employeeNumber: "100001", employeeName: "示範同仁甲", departmentName: "示範部門", date: toDate,
          clockInCount: 1, clockOutCount: 0, issue: "缺少下班打卡", firstEventAtTaipei: `${toDate} 09:02`, lastEventAtTaipei: `${toDate} 09:02`, sources: "Web" }]
        : await api(`/api/hr/attendance/exceptions?fromDate=${fromDate}&toDate=${toDate}&keyword=${encodeURIComponent(keyword)}`);
      if (!owner.isConnected || !content.isConnected) return;
      content.innerHTML = `
        <form id="attendance-exception-filter" class="attendance-admin-filter">
          <div class="field"><label for="attendance-exception-from">開始日期</label><input id="attendance-exception-from" name="fromDate" type="date" value="${e(fromDate)}" required></div>
          <div class="field"><label for="attendance-exception-to">結束日期</label><input id="attendance-exception-to" name="toDate" type="date" value="${e(toDate)}" required></div>
          <div class="field"><label for="attendance-exception-keyword">員工／部門</label><input id="attendance-exception-keyword" name="keyword" maxlength="100" value="${e(keyword)}" placeholder="姓名、員工編號或部門"></div>
          <button class="button button-primary" type="submit">查詢</button>
        </form>
        <div class="attendance-admin-export-actions attendance-exception-export-actions">
          <button class="button button-quiet" type="button" data-exception-export ${preview ? "disabled" : ""}>匯出異常</button>
          <button class="button button-primary" type="button" data-punch-export ${preview ? "disabled" : ""}>匯出打卡明細</button>
          <span class="attendance-exception-count">${exceptions.length ? `共 ${exceptions.length} 筆` : "目前沒有符合條件的異常"}</span>
        </div>
        <div class="attendance-admin-table-scroll"><table class="attendance-admin-table"><thead><tr><th>日期</th><th>員工</th><th>部門</th><th>異常</th><th>上班／下班筆數</th><th>打卡時間（台北）</th><th>來源</th></tr></thead>
          <tbody>${exceptions.map(row => `<tr><td>${e(row.date)}</td><td><strong>${e(row.employeeNumber)} · ${e(row.employeeName)}</strong></td><td>${e(row.departmentName)}</td><td><span class="attendance-exception-badge">${e(row.issue)}</span></td><td>${row.clockInCount}／${row.clockOutCount}</td><td>${e(row.firstEventAtTaipei)}${row.firstEventAtTaipei === row.lastEventAtTaipei ? "" : ` – ${e(row.lastEventAtTaipei)}`}</td><td>${e(row.sources)}</td></tr>`).join("")}</tbody>
        </table>${exceptions.length ? "" : '<p class="attendance-admin-empty">此日期範圍沒有未配對的打卡紀錄。</p>'}</div>`;

      content.querySelector("#attendance-exception-filter").addEventListener("submit", async event => {
        event.preventDefault();
        const form = event.currentTarget;
        if (form.elements.toDate.value < form.elements.fromDate.value) {
          toast("結束日期不可早於開始日期。", true);
          return;
        }
        fromDate = form.elements.fromDate.value;
        toDate = form.elements.toDate.value;
        keyword = form.elements.keyword.value.trim();
        await renderExceptions();
      });
      content.querySelector("[data-exception-export]").addEventListener("click", () => {
        if (!preview) window.location.assign(`/api/hr/attendance/exceptions/export?fromDate=${fromDate}&toDate=${toDate}&keyword=${encodeURIComponent(keyword)}`);
      });
      content.querySelector("[data-punch-export]").addEventListener("click", () => {
        if (!preview) window.location.assign(`/api/hr/attendance/punches/export?fromDate=${fromDate}&toDate=${toDate}&keyword=${encodeURIComponent(keyword)}`);
      });
    } catch (error) {
      if (content.isConnected) renderError(error, renderExceptions);
    }
  }
}
