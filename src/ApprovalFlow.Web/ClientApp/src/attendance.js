const taipeiDateParts = new Intl.DateTimeFormat("en-CA", {
  timeZone: "Asia/Taipei",
  year: "numeric",
  month: "2-digit",
  day: "2-digit"
});

export async function loadAttendanceView({ root, api, preview, toast, escapeHtml: e, renderError, openForm }) {
  root.innerHTML = '<div class="loading-state">正在載入出勤紀錄…</div>';
  const owner = root.firstElementChild;
  const toDate = taipeiDateKey(new Date());
  const fromDate = shiftDate(toDate, -6);

  let overview;
  try {
    overview = preview
      ? {
          fromDate,
          toDate,
          suggestedNextType: "ClockIn",
          events: [{ id: "preview-attendance-event", type: "ClockIn", occurredAtUtc: new Date().toISOString(), source: "Preview", replayed: false }]
        }
      : await api(`/api/attendance/me?fromDate=${encodeURIComponent(fromDate)}&toDate=${encodeURIComponent(toDate)}`);
  } catch (error) {
    if (owner.isConnected) renderError(error, () => loadAttendanceView({ root, api, preview, toast, escapeHtml: e, renderError, openForm }));
    return;
  }
  if (!owner.isConnected) return;

  function render(data, start = fromDate, end = toDate) {
    const events = [...(data.events ?? [])].sort((a, b) => new Date(b.occurredAtUtc) - new Date(a.occurredAtUtc));
    const last = events[0];
    root.innerHTML = `
      <section class="panel attendance-hero">
        <div class="attendance-heading">
          <div><p class="eyebrow">ATTENDANCE / TODAY</p><h2>出勤與打卡</h2></div>
          <span class="attendance-time-note">時間以伺服器記錄，畫面顯示台北時間</span>
        </div>
        <div class="attendance-status" aria-live="polite">
          <span class="attendance-status-dot" aria-hidden="true"></span>
          <div><strong>${last ? `最近紀錄：${typeLabel(last.type)}` : "目前沒有打卡紀錄"}</strong>
            <span>${last ? e(formatTaipei(last.occurredAtUtc)) : "每次打卡都會留下新的紀錄"}</span></div>
        </div>
        <div class="attendance-punch-actions">
          <button class="button button-primary" type="button" data-punch="ClockIn" ${preview ? "disabled" : ""}>上班打卡</button>
          <button class="button button-quiet" type="button" data-punch="ClockOut" ${preview ? "disabled" : ""}>下班打卡</button>
        </div>
        <p class="attendance-policy-note">目前保存原始打卡事件；固定日班的上下班時間及工時判定依公司制度確認後啟用。</p>
        ${preview ? '<p class="attendance-preview-note">示範資料預覽：不會送出或保存打卡。</p>' : ""}
        <p class="attendance-action-message" role="status"></p>
      </section>
      <section class="panel attendance-request-panel">
        <div class="attendance-heading"><div><p class="eyebrow">PEOPLE / REQUESTS</p><h2>差勤申請</h2></div>
          <span class="attendance-time-note">送出後依申請人直屬主管簽核</span></div>
        <div class="attendance-request-actions">
          <button class="button button-quiet" type="button" data-attendance-form="Leave">請假申請</button>
          <button class="button button-quiet" type="button" data-attendance-form="ATTENDANCE-OVERTIME">加班申請</button>
          <button class="button button-quiet" type="button" data-attendance-form="ATTENDANCE-TRAVEL">出差申請</button>
          <button class="button button-quiet" type="button" data-attendance-form="ATTENDANCE-PUNCH-CORRECTION">漏打卡／出勤更正</button>
        </div>
      </section>
      <section class="panel attendance-history-panel">
        <div class="attendance-heading">
          <div><p class="eyebrow">PUNCH HISTORY</p><h2>打卡紀錄</h2></div>
          <form class="attendance-filters" id="attendance-filter-form">
            <div class="field"><label for="attendance-from">開始日期</label><input id="attendance-from" name="fromDate" type="date" value="${e(start)}" required></div>
            <div class="field"><label for="attendance-to">結束日期</label><input id="attendance-to" name="toDate" type="date" value="${e(end)}" required></div>
            <button class="button button-quiet" type="submit">查詢</button>
          </form>
        </div>
        <div class="attendance-table-scroll">
          <table class="attendance-table"><thead><tr><th scope="col">打卡時間（台北）</th><th scope="col">事件</th><th scope="col">來源</th></tr></thead>
          <tbody>${events.map(event => `<tr><td>${e(formatTaipei(event.occurredAtUtc))}</td><td><span class="attendance-type attendance-type-${e(event.type.toLowerCase())}">${e(typeLabel(event.type))}</span></td><td>${e(event.source)}</td></tr>`).join("")}</tbody></table>
          ${events.length ? "" : '<p class="attendance-empty">此日期範圍沒有打卡紀錄。</p>'}
        </div>
      </section>`;

    root.querySelectorAll("[data-punch]").forEach(button => button.addEventListener("click", async () => {
      if (preview || button.disabled) return;
      const buttons = [...root.querySelectorAll("[data-punch]")];
      buttons.forEach(item => { item.disabled = true; });
      const message = root.querySelector(".attendance-action-message");
      try {
        const result = await api("/api/attendance/punches", {
          method: "POST",
          headers: { "Content-Type": "application/json", "Idempotency-Key": crypto.randomUUID() },
          body: JSON.stringify({ type: button.dataset.punch })
        });
        message.textContent = `${typeLabel(result.type)}已記錄：${formatTaipei(result.occurredAtUtc)}`;
        toast(message.textContent);
        await loadAttendanceView({ root, api, preview, toast, escapeHtml: e, renderError, openForm });
      } catch (error) {
        message.textContent = error.message;
        buttons.forEach(item => { item.disabled = false; });
      }
    }));

    root.querySelectorAll("[data-attendance-form]").forEach(button => button.addEventListener("click", () =>
      openForm(button.dataset.attendanceForm)));

    root.querySelector("#attendance-filter-form").addEventListener("submit", async event => {
      event.preventDefault();
      const form = event.currentTarget;
      const button = form.querySelector('[type="submit"]');
      const nextStart = form.elements.fromDate.value;
      const nextEnd = form.elements.toDate.value;
      button.disabled = true;
      try {
        const next = preview
          ? { fromDate: nextStart, toDate: nextEnd, suggestedNextType: data.suggestedNextType, events: data.events.filter(item => inRange(item.occurredAtUtc, nextStart, nextEnd)) }
          : await api(`/api/attendance/me?fromDate=${encodeURIComponent(nextStart)}&toDate=${encodeURIComponent(nextEnd)}`);
        render(next, nextStart, nextEnd);
      } catch (error) {
        root.querySelector(".attendance-action-message").textContent = error.message;
        button.disabled = false;
      }
    });
  }

  render(overview);
}

function typeLabel(type) {
  return type === "ClockOut" ? "下班打卡" : "上班打卡";
}

function formatTaipei(value) {
  return new Intl.DateTimeFormat("zh-TW", {
    timeZone: "Asia/Taipei", year: "numeric", month: "2-digit", day: "2-digit",
    hour: "2-digit", minute: "2-digit", hour12: false
  }).format(new Date(value));
}

function taipeiDateKey(date) {
  const parts = Object.fromEntries(taipeiDateParts.formatToParts(date).map(item => [item.type, item.value]));
  return `${parts.year}-${parts.month}-${parts.day}`;
}

function shiftDate(dateKey, days) {
  const date = new Date(`${dateKey}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

function inRange(value, fromDate, toDate) {
  const date = taipeiDateKey(new Date(value));
  return date >= fromDate && date <= toDate;
}
