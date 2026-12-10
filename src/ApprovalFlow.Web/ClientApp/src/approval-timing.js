export function mountApprovalTiming({ root, api, preview, escapeHtml: e, toast }) {
  let settings;
  let busy = false;
  let ticket = 0;
  const alive = () => root.isConnected;
  const defaults = { deadlineDays: 3, useWorkingDays: false, workingDays: [1, 2, 3, 4, 5], dateOverrides: [],
    remindersEnabled: false, reminderIntervalHours: 24 };
  const days = ['週日', '週一', '週二', '週三', '週四', '週五', '週六'];

  async function load() {
    if (busy || !alive()) return false;
    const current = ++ticket;
    root.innerHTML = '<p role="status">正在讀取簽核期限設定…</p>';
    try {
      const result = preview ? structuredClone(defaults) : await api('/api/admin/approval-timing');
      if (!alive() || current !== ticket) return false;
      settings = result;
      render(); return true;
    } catch (error) {
      if (!alive() || current !== ticket) return false;
      root.innerHTML = `<p role="alert">讀取失敗：${e(error.message)}</p><button type="button" class="button button-quiet" data-timing-reload>重新讀取</button>`;
      root.querySelector('[data-timing-reload]').addEventListener('click', load);
      return false;
    }
  }

  function overrideRow(item = {}) {
    return `<div class="timing-date-row" data-timing-date>
      <label class="field">日期<input name="date" aria-label="例外日期" type="date" required value="${e(item.date ?? '')}"></label>
      <label class="field">當日類型<select name="isWorkingDay" aria-label="例外日期類型"><option value="false" ${!item.isWorkingDay ? 'selected' : ''}>休假日</option><option value="true" ${item.isWorkingDay ? 'selected' : ''}>工作日</option></select></label>
      <label class="field">說明<input name="reason" aria-label="例外日期說明" required maxlength="100" value="${e(item.reason ?? '')}" placeholder="例如：公司休假或補班"></label>
      <button class="button button-quiet" type="button" data-remove-date>移除此日期</button></div>`;
  }

  function render() {
    root.innerHTML = `<header class="ops-heading"><h2>簽核期限與工作日</h2>
      <p>每一關輪到簽核人時才開始計時。新設定只適用於之後首次送出的案件；既有案件及退回重送沿用首次送出的規則。</p>
      <p>轉簽及人員交接保留原期限，退回重送重新起算。日期與時間以台北時區計算。</p>
      ${preview ? '<p class="ops-notice">示範模式：不會修改正式設定。</p>' : ''}</header>
      <form id="approval-timing-form">
        <section class="timing-section"><h3>每關處理期限</h3><div class="timing-grid">
          <div class="field"><label for="timing-days">期限天數</label><input id="timing-days" name="deadlineDays" type="number" min="1" max="365" step="1" required value="${settings.deadlineDays}"></div>
          <div class="field"><label for="timing-mode">計算方式</label><select id="timing-mode" name="useWorkingDays"><option value="false" ${!settings.useWorkingDays ? 'selected' : ''}>日曆日</option><option value="true" ${settings.useWorkingDays ? 'selected' : ''}>工作日</option></select></div>
        </div><p class="ops-hint">日曆日以每 24 小時計算。工作日不計啟用當天，依以下日曆向後數滿指定天數，到期時刻與啟用時刻相同。</p></section>
        <section class="timing-section"><h3>工作日日曆</h3><p>工作日模式會略過休假日。這份日曆只用於簽核期限，不影響請假時數。</p>
          <fieldset class="timing-weekdays"><legend>每週工作日（至少一天）</legend>${days.map((name, value) => `<label><input type="checkbox" name="workingDays" value="${value}" ${settings.workingDays.includes(value) ? 'checked' : ''}>${name}</label>`).join('')}</fieldset>
          <h4>例外日期</h4><p class="ops-hint">個別日期優先於每週設定。不會自動載入國定假日；日曆日模式不使用這些例外。</p>
          <div data-timing-dates>${settings.dateOverrides.map(overrideRow).join('')}</div>
          <p data-no-dates ${settings.dateOverrides.length ? 'hidden' : ''}>目前沒有例外日期。</p>
          <button class="button button-quiet" type="button" data-add-date>新增例外日期</button>
        </section>
        <section class="timing-section"><h3>逾期催簽設定</h3><p>逾期後建立第一封催簽，之後依間隔提醒；已有等待寄出的催簽時不再堆積。關卡結束或轉簽後，尚未寄出的舊催簽會停止。</p>
          ${!settings.emailDeliveryEnabled ? '<p class="ops-notice">目前 Email 寄送關閉：催簽會進入通知佇列，啟用 Email 寄送後才會寄出。</p>' : ''}
          <label class="timing-check"><input type="checkbox" name="remindersEnabled" ${settings.remindersEnabled ? 'checked' : ''}>自動催簽</label>
          <div class="field"><label for="timing-reminder-hours">催簽間隔（小時）</label><input id="timing-reminder-hours" name="reminderIntervalHours" type="number" min="1" max="720" step="1" required value="${settings.reminderIntervalHours}"></div>
          <label class="timing-check"><input type="checkbox" name="escalationsEnabled" ${settings.escalationsEnabled ? 'checked' : ''}>逾期升級通知</label>
          <p class="ops-hint">需先啟用催簽。逾期達一個催簽間隔後通知目前簽核人的直屬主管一次；無有效主管時改通知有效管理員，排除簽核人本人及申請人。只提供案件編號、關卡與期限，不授予案件閱讀或簽核權限。</p>
        </section>
        <section class="timing-section"><h3>儲存設定</h3><div class="field"><label for="timing-change-reason">變更原因</label><textarea id="timing-change-reason" name="changeReason" rows="3" maxlength="500" required></textarea></div>
          <p role="status" class="timing-message" aria-live="polite"></p>
          <div class="timing-actions"><button class="button button-primary" type="submit">儲存期限設定</button><button class="button button-quiet" type="button" data-timing-reload>重新載入設定</button></div>
        </section>
      </form>`;
    const form = root.querySelector('form');
    const empty = () => { root.querySelector('[data-no-dates]').hidden = !!form.querySelector('[data-timing-date]'); };
    const bindRemove = () => form.querySelectorAll('[data-remove-date]').forEach(button => { button.onclick = () => { button.closest('[data-timing-date]').remove(); empty(); }; });
    bindRemove();
    root.querySelector('[data-add-date]').addEventListener('click', () => {
      if (form.querySelectorAll('[data-timing-date]').length >= 1000) { toast('例外日期最多 1,000 筆。', true); return; }
      const container = root.querySelector('[data-timing-dates]');
      container.insertAdjacentHTML('beforeend', overrideRow()); bindRemove(); empty();
      container.lastElementChild.querySelector('input').focus();
    });
    root.querySelector('[data-timing-reload]').addEventListener('click', load);
    form.addEventListener('submit', async event => {
      event.preventDefault();
      if (busy || !alive() || !form.reportValidity() || form.dataset.stale === 'true') return;
      const values = form.elements;
      const body = { deadlineDays: Number(values.deadlineDays.value), useWorkingDays: values.useWorkingDays.value === 'true',
        workingDays: [...form.querySelectorAll('[name="workingDays"]:checked')].map(x => Number(x.value)),
        dateOverrides: [...form.querySelectorAll('[data-timing-date]')].map(row => ({ date: row.querySelector('[name="date"]').value,
          isWorkingDay: row.querySelector('[name="isWorkingDay"]').value === 'true', reason: row.querySelector('[name="reason"]').value.trim() })),
        remindersEnabled: values.remindersEnabled.checked, reminderIntervalHours: Number(values.reminderIntervalHours.value),
        escalationsEnabled: values.escalationsEnabled.checked, changeReason: values.changeReason.value.trim() };
      const message = form.querySelector('[role="status"]');
      if (body.escalationsEnabled && !body.remindersEnabled) { message.textContent = '啟用升級通知前須先啟用催簽。'; return; }
      if (!body.workingDays.length) { message.textContent = '每週工作日至少勾選一天。'; return; }
      if (!body.changeReason || body.dateOverrides.some(x => !x.reason)) { message.textContent = '請填寫變更原因及每個例外日期的說明。'; return; }
      if (new Set(body.dateOverrides.map(x => x.date)).size !== body.dateOverrides.length) { message.textContent = '例外日期不可重複。'; return; }
      busy = true;
      const controls = [...form.querySelectorAll('button, input, select, textarea')]; controls.forEach(x => { x.disabled = true; });
      message.textContent = '正在儲存…';
      try {
        const result = preview ? { ...body } : await api('/api/admin/approval-timing', { method: 'PUT',
          headers: { 'Content-Type': 'application/json', 'If-Match': `"${settings.rowVersion}"` }, body: JSON.stringify(body) });
        if (!alive()) return;
        settings = result;
        render();
        root.querySelector('[role="status"]').textContent = preview ? '預覽：設定已模擬儲存。' : '設定已儲存，之後首次送出的案件會套用新規則。';
      } catch (error) {
        if (!alive()) return;
        // Uncertain writes and stale snapshots require an explicit reload, preserving the user's input.
        form.dataset.stale = 'true';
        message.textContent = `${error.message}。請先複製要保留的內容，再重新載入設定確認結果。`;
        controls.forEach(x => { x.disabled = false; });
        form.querySelector('[type="submit"]').disabled = true;
      } finally { busy = false; }
    });
  }
  load();
  return { refresh: load, get busy() { return busy; } };
}


