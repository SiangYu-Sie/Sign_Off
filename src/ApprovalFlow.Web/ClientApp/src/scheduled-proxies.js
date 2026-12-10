export function mountScheduledProxies({ root, api, preview, escapeHtml: e, toast }) {
  let busy = false, ticket = 0, page = 1, list, people;
  const alive = () => root.isConnected;
  const labels = { Active: '生效中', Scheduled: '尚未開始', Expired: '已到期', Cancelled: '已取消' };
  async function load() {
    if (busy || !alive()) return;
    const current = ++ticket;
    root.innerHTML = '<p role="status">正在讀取期間代理…</p>';
    try {
      const results = preview ? [{ items: [], page: 1, pageSize: 20, totalCount: 0 }, []]
        : await Promise.all([api(`/api/admin/scheduled-proxies?page=${page}`), api('/api/admin/users')]);
      if (!alive() || current !== ticket) return;
      [list, people] = results;
      if (page > 1 && !list.items.length) { page--; await load(); return; }
      render();
    } catch (error) {
      if (!alive() || current !== ticket) return;
      root.innerHTML = `<p role="alert">讀取失敗：${e(error.message)}</p><button type="button" class="button button-quiet" data-proxy-reload>重新讀取</button>`;
      root.querySelector('[data-proxy-reload]').onclick = load;
    }
  }
  function render() {
    const eligible = people.filter(x => x.isActive && !x.personnelReviewRequired && !x.isOffboarded);
    const options = '<option value="">請選擇人員</option>' + eligible.map(x => `<option value="${e(x.id)}">${e(x.employeeNumber ?? '')} ${e(x.displayName)}</option>`).join('');
    root.innerHTML = `<header class="ops-heading"><h2>期間代理</h2><p>以台北日期計算，起始日與截止日均包含在內。只在關卡啟用時套用一層代理；既有待辦不自動轉移，代理到期或取消也不收回已交付工作。</p>
      <p>同一人的代理期間不可重疊，重疊期間不可形成代理循環。代理人是申請人或已失效時，保留原簽核人。原簽核人可檢視案件，只有當前指派人能簽核。</p>
      ${preview ? '<p class="ops-notice">示範模式：此處不建立代理設定。</p>' : ''}</header>
      <section class="timing-section"><h3>新增期間代理</h3><form id="scheduled-proxy-form">
        <div class="timing-grid"><div class="field"><label for="proxy-principal">原簽核人</label><select id="proxy-principal" name="principalId" required>${options}</select></div>
          <div class="field"><label for="proxy-recipient">代理人</label><select id="proxy-recipient" name="proxyId" required>${options}</select></div>
          <div class="field"><label for="proxy-start">起始日（台北）</label><input type="date" id="proxy-start" name="startDate" required></div>
          <div class="field"><label for="proxy-end">截止日（含當日）</label><input type="date" id="proxy-end" name="endDate" required></div></div>
        <div class="field"><label for="proxy-reason">設定原因</label><textarea id="proxy-reason" name="reason" maxlength="500" rows="2" required></textarea></div>
        <div class="timing-actions"><button type="submit" class="button button-primary" ${preview ? 'disabled' : ''}>建立代理設定</button>
          <button type="button" class="button button-quiet" data-proxy-reload>重新載入</button></div></form></section>
      <p role="status" class="timing-message" aria-live="polite"></p>
      <section class="timing-section"><h3>代理紀錄</h3><p>共 ${list.totalCount} 筆。設定建立後保留紀錄；修改日期或人員時，先取消原設定再建立新設定。</p>
        <div class="ops-table-scroll" role="region" aria-label="期間代理紀錄" tabindex="0"><table class="ops-table"><thead><tr><th>原簽核人</th><th>代理人</th><th>台北日期</th><th>狀態與原因</th><th>操作</th></tr></thead><tbody>
          ${list.items.map(x => `<tr><td>${e(x.principalName)}</td><td>${e(x.proxyName)}</td><td>${e(x.startDate)} 至 ${e(x.endDate)}</td>
            <td>${e(labels[x.status] ?? x.status)}<br>${e(x.reason)}${x.cancellationReason ? `<br>取消原因：${e(x.cancellationReason)}` : ''}</td>
            <td>${x.status === 'Active' || x.status === 'Scheduled' ? `<button type="button" class="button button-quiet" data-cancel-proxy="${e(x.id)}">取消設定</button>` : '—'}</td></tr>`).join('') || '<tr><td colspan="5">目前沒有代理紀錄。</td></tr>'}
        </tbody></table></div><div class="timing-actions"><button type="button" class="button button-quiet" data-proxy-prev ${page === 1 ? 'disabled' : ''}>上一頁</button>
          <span>第 ${page} / ${Math.max(1, Math.ceil(list.totalCount / list.pageSize))} 頁</span>
          <button type="button" class="button button-quiet" data-proxy-next ${page * list.pageSize >= list.totalCount ? 'disabled' : ''}>下一頁</button></div>
        <div data-proxy-cancel-slot></div></section>`;
    root.querySelector('[data-proxy-reload]').onclick = load;
    root.querySelector('[data-proxy-prev]').onclick = () => { if (!busy && page > 1) { page--; load(); } };
    root.querySelector('[data-proxy-next]').onclick = () => { if (!busy && page * list.pageSize < list.totalCount) { page++; load(); } };
    root.querySelector('#scheduled-proxy-form').onsubmit = event => {
      event.preventDefault();
      const form = event.currentTarget;
      if (!form.reportValidity() || preview || busy || root.dataset.stale === 'true') return;
      const body = Object.fromEntries(new FormData(form)); body.reason = body.reason.trim();
      if (!body.reason || body.principalId === body.proxyId || body.startDate > body.endDate) {
        root.querySelector('[role="status"]').textContent = '請選擇不同人員、有效日期範圍並填寫原因。'; return;
      }
      write('/api/admin/scheduled-proxies', body);
    };
    root.querySelectorAll('[data-cancel-proxy]').forEach(button => { button.onclick = () => {
      if (busy || root.dataset.stale === 'true') return;
      const entry = list.items.find(x => x.id === button.dataset.cancelProxy);
      const slot = root.querySelector('[data-proxy-cancel-slot]');
      slot.innerHTML = `<form id="cancel-proxy-form" class="timing-section"><h4>取消 ${e(entry.principalName)} → ${e(entry.proxyName)} 的代理設定</h4>
        <p>已交付工作會繼續由目前指派人處理。</p><div class="field"><label for="proxy-cancel-reason">取消原因</label><textarea id="proxy-cancel-reason" name="reason" required maxlength="500" rows="2"></textarea></div>
        <button type="submit" class="button button-primary">確認取消代理設定</button></form>`;
      slot.querySelector('textarea').focus();
      slot.querySelector('form').onsubmit = event => { event.preventDefault(); const form = event.currentTarget;
        if (busy || root.dataset.stale === 'true' || !form.reportValidity()) return;
        write(`/api/admin/scheduled-proxies/${entry.id}/cancel`, { reason: form.elements.reason.value.trim() }, entry.rowVersion);
      };
    }; });
    delete root.dataset.stale;
  }
  async function write(path, body, version) {
    busy = true;
    const controls = [...root.querySelectorAll('button,input,select,textarea')]; controls.forEach(x => { x.disabled = true; });
    root.querySelector('[role="status"]').textContent = '正在儲存…';
    let succeeded = false;
    try {
      await api(path, { method: 'POST', headers: { 'Content-Type': 'application/json', ...(version ? { 'If-Match': `"${version}"` } : {}) }, body: JSON.stringify(body) });
      succeeded = true; toast('代理設定已儲存');
    } catch (error) {
      if (!alive()) return;
      root.dataset.stale = 'true';
      root.querySelector('[role="status"]').textContent = `${error.message}。已保留輸入；請重新載入確認結果後再操作。`;
      controls.forEach(x => { x.disabled = false; }); root.querySelectorAll('[type="submit"],[data-cancel-proxy]').forEach(x => { x.disabled = true; });
    } finally { busy = false; }
    if (succeeded && alive()) { page = 1; await load(); }
  }
  load();
  return { refresh: load, get busy() { return busy; } };
}
