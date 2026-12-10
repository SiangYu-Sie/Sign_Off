import { mountApprovalTiming } from './approval-timing.js';
import { mountScheduledProxies } from './scheduled-proxies.js';

const modes = {
  email: { title: 'Email 通知', endpoint: 'email-notifications', action: 'retry', actionLabel: '重新排程通知',
    statuses: [['Pending', '等待寄送'], ['Processing', '寄送處理中'], ['Sent', '已交付寄送服務'], ['Failed', '寄送失敗'], ['Cancelled', '已停止寄送']] },
  scans: { title: '附件掃描', endpoint: 'attachment-scans', action: 'rescan', actionLabel: '重新掃描附件',
    statuses: [['Pending', '等待掃描'], ['Scanning', '掃描中'], ['Clean', '通過掃描'], ['Infected', '已隔離'], ['Error', '掃描失敗']] },
  audit: { title: '稽核紀錄', endpoint: 'audit-logs' },
  timing: { title: '簽核期限' },
  proxies: { title: '期間代理' }
};

const eventNames = {
  'ApprovalTimingSettings.Updated': '修改簽核期限設定',
  'ScheduledApprovalProxy.Created': '建立期間代理', 'ScheduledApprovalProxy.Cancelled': '取消期間代理',
  'ApprovalTask.ScheduledProxyEvaluated': '關卡期間代理判定',
  'UserProfile.Created': '新增人員', 'UserProfile.Updated': '修改人員資料',
  'UserProfile.ManagerChanged': '修改直屬主管', 'UserProfile.OrganizationChanged': '調整所屬部門',
  'UserProfile.StatusChanged': '變更帳號狀態', 'UserProfile.Offboarded': '停用與交接',
  'UserProfile.PasswordReset': '重設首次登入', 'UserProfile.IdentityBound': '綁定登入身分',
  'OrganizationUnit.Created': '新增部門', 'OrganizationUnit.Updated': '修改部門資料',
  'OrganizationUnit.ManagerChanged': '修改部門主管', 'EmailNotification.Retried': '重新排程通知',
  'Attachment.RescanScheduled': '重新排程掃描', 'Request.Submitted': '送出申請',
  'Request.DraftDeleted': '刪除未送出草稿', 'Request.Withdrawn': '撤回案件',
  'ApprovalTask.Approve': '同意簽核', 'ApprovalTask.Return': '退回補件',
  'ApprovalTask.Reject': '駁回申請', 'ApprovalTask.Delegate': '轉簽',
  'WorkflowDefinition.Created': '新增簽核流程', 'WorkflowVersion.Created': '建立流程草稿',
  'WorkflowVersion.Published': '發布流程版本', 'WorkflowDefinition.Disabled': '停用簽核流程'
};
const entityNames = { UserProfile: '人員', OrganizationUnit: '部門', FormRequest: '申請案件',
  ApprovalTask: '簽核工作', Attachment: '附件', EmailNotification: 'Email 通知',
  WorkflowDefinition: '簽核流程', WorkflowVersion: '流程版本', FormDefinition: '表單', FormVersion: '表單版本' };
const guidPattern = '[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}';

export function loadOperationsAdmin({ root, api, preview, toast, escapeHtml: e, formatTaipei }) {
  root.innerHTML = '<section class="ops-admin panel" aria-label="系統維運"></section>';
  const surface = root.firstElementChild;
  const states = Object.fromEntries(Object.keys(modes).map(key => [key, { page: 1, pageSize: 20, filters: {} }]));
  const samples = preview ? demoRecords() : null;
  let mode = 'email';
  let generation = 0;
  let writing = false;
  let mustReload = false;
  let rows = [];
  let timing = null;
  const alive = () => surface.isConnected && root.contains(surface);
  // SQL DateTime values without a suffix still represent UTC in these contracts.
  const time = value => value ? formatTaipei(/[zZ]$|[+-]\d{2}:\d{2}$/.test(value) ? value : `${value}Z`) : '—';
  const field = (name, label, type = 'text', extra = '') => `<div class="field"><label for="ops-${name}">${label}</label>
    <input id="ops-${name}" name="${name}" type="${type}" ${extra}></div>`;
  const status = row => mode === 'scans' ? row.scanStatus : row.status;
  const statusLabel = value => modes[mode].statuses?.find(([key]) => key === value)?.[1] ?? value;
  const eligible = row => mode === 'email' ? ['Pending', 'Failed'].includes(row.status)
    : mode === 'scans' && ['Pending', 'Infected', 'Error'].includes(row.scanStatus);
  const stateMarkup = value => {
    const tone = ['Failed', 'Error', 'Infected'].includes(value) ? 'error'
      : ['Sent', 'Clean'].includes(value) ? 'success' : 'pending';
    return `<span class="ops-state" data-tone="${tone}">${e(statusLabel(value))}</span>`;
  };

  function frame() {
    generation++;
    const config = modes[mode];
    const tabs = `<nav class="ops-tabs" aria-label="維運清單">${Object.entries(modes).map(([key, value]) =>
      `<button class="button ${key === mode ? 'button-primary' : 'button-quiet'}" type="button" data-ops-mode="${key}" aria-pressed="${key === mode}">${value.title}</button>`).join('')}</nav>
      `;
    if (mode === 'timing' || mode === 'proxies') {
      surface.innerHTML = tabs + '<div data-timing-surface></div>';
      timing = (mode === 'timing' ? mountApprovalTiming : mountScheduledProxies)({ root: surface.querySelector('[data-timing-surface]'), api, preview, escapeHtml: e, toast });
      bindTabs(); return;
    }
    surface.innerHTML = `${tabs}
      <header class="ops-heading"><h2>${config.title}</h2><p>${mode === 'email'
        ? '查詢通知排程及寄送結果。重新排程後等待背景工作；寄送服務須已啟用，排程成功不代表完成寄送。'
        : mode === 'scans' ? '查詢附件掃描結果。重新掃描期間仍依掃描狀態限制下載與送出。'
          : '查詢人員異動、發布與簽核操作。稽核紀錄僅供閱讀。'}</p>
        ${preview ? '<p class="ops-notice">示範資料預覽：本頁操作不會寄信、掃描檔案或寫入資料庫。</p>' : ''}</header>
      <form class="ops-filters" id="ops-query-form">${mode === 'audit'
        ? `${field('eventType', '事件名稱', 'text', 'maxlength="100" list="ops-event-names" placeholder="全部事件"')}
          <datalist id="ops-event-names">${Object.entries(eventNames).map(([key, label]) => `<option value="${key}">${label}</option>`).join('')}</datalist>
          ${field('entityType', '目標類型', 'text', 'maxlength="100" list="ops-entity-names" placeholder="全部類型"')}
          <datalist id="ops-entity-names">${Object.entries(entityNames).map(([key, label]) => `<option value="${key}">${label}</option>`).join('')}</datalist>
          ${field('entityId', '目標識別碼', 'text', 'maxlength="200"')}
          ${field('actorId', '操作者 ID', 'text', `pattern="${guidPattern}" maxlength="36" aria-describedby="ops-actor-hint"`)}
          ${field('from', '開始時間（台北）', 'datetime-local', 'min="0001-01-01T00:00" max="9999-12-31T23:59"')}${field('to', '結束時間（台北）', 'datetime-local', 'min="0001-01-01T00:00" max="9999-12-31T23:59"')}`
        : `<div class="field"><label for="ops-status">狀態</label><select id="ops-status" name="status"><option value="">全部狀態</option>${config.statuses.map(([key, label]) => `<option value="${key}">${label}</option>`).join('')}</select></div>`}
        <div class="field"><label for="ops-page-size">每頁筆數</label><select id="ops-page-size" name="pageSize">${[20, 50, 100].map(n => `<option value="${n}">${n} 筆</option>`).join('')}</select></div>
        <div class="ops-filter-actions"><button class="button button-primary" type="submit">查詢</button><button class="button button-quiet" type="button" data-ops-clear>清除條件</button></div>
      </form>${mode === 'audit' ? '<p class="ops-hint" id="ops-actor-hint">事件名稱與目標類型使用完整名稱比對；可從紀錄明細選擇操作者。</p>' : ''}
      <p class="ops-message" role="status" aria-live="polite"></p><div class="ops-results" aria-busy="false"></div><div class="ops-detail-slot"></div>`;
    const current = states[mode];
    for (const [name, value] of Object.entries(current.filters)) surface.querySelector('form').elements[name].value = value;
    surface.querySelector('form').elements.pageSize.value = current.pageSize;
    surface.querySelector('form').addEventListener('submit', event => { event.preventDefault(); applyFilters(); });
    surface.querySelector('[data-ops-clear]').addEventListener('click', () => {
      if (writing) return;
      states[mode] = { page: 1, pageSize: 20, filters: {} };
      frame(); query();
    });
    bindTabs();
  }

  function bindTabs() {
    surface.querySelectorAll('[data-ops-mode]').forEach(button => button.addEventListener('click', () => {
      if (writing || timing?.busy || mode === button.dataset.opsMode) return;
      mode = button.dataset.opsMode;
      frame(); query();
    }));
  }

  async function applyFilters() {
    if (writing || !alive()) return false;
    const form = surface.querySelector('form');
    if (!form.reportValidity()) return false;
    const values = Object.fromEntries([...new FormData(form)].map(([key, value]) => [key, String(value).trim()]));
    const pageSize = Number(values.pageSize);
    delete values.pageSize;
    if (mode === 'audit' && values.from && values.to && values.from > values.to) {
      surface.querySelector('.ops-message').textContent = '開始時間不可晚於結束時間。';
      form.elements.to.focus();
      return false;
    }
    const current = states[mode];
    if (JSON.stringify(current.filters) !== JSON.stringify(values) || current.pageSize !== pageSize) current.page = 1;
    current.filters = values;
    current.pageSize = pageSize;
    return query();
  }

  async function query() {
    if (!alive() || mode === 'timing' || mode === 'proxies') return false;
    const ticket = ++generation;
    const selectedMode = mode;
    const current = states[mode];
    const config = modes[mode];
    const results = surface.querySelector('.ops-results');
    surface.querySelector('.ops-detail-slot').innerHTML = '';
    surface.querySelector('.ops-message').textContent = '正在讀取清單…';
    results.setAttribute('aria-busy', 'true');
    results.innerHTML = '<div class="loading-state"><div class="loading-line" aria-label="載入中"></div></div>';
    const params = new URLSearchParams({ page: current.page, pageSize: current.pageSize });
    try {
      for (const [key, value] of Object.entries(current.filters)) {
        if (!value) continue;
        if (key === 'from' || key === 'to') params.set(`${key}Utc`, new Date(`${value}+08:00`).toISOString());
        else params.set(key, value);
      }
      const response = preview ? demoPage(samples[mode], mode, current)
        : await api(`/api/admin/${config.endpoint}?${params}`);
      if (!alive() || ticket !== generation || mode !== selectedMode) return false;
      const maxPage = Math.max(1, Math.ceil(response.totalCount / current.pageSize));
      if (current.page > maxPage) { current.page = maxPage; return query(); }
      rows = response.items;
      mustReload = false;
      surface.querySelector('.ops-message').textContent = `共 ${response.totalCount} 筆；第 ${current.page} / ${maxPage} 頁。時間均為台北時間。`;
      renderRows(response, maxPage);
      return true;
    } catch (error) {
      if (!alive() || ticket !== generation) return false;
      rows = [];
      mustReload = true;
      surface.querySelector('.ops-message').textContent = `讀取失敗：${error.message}`;
      results.innerHTML = '<div class="empty-state"><strong>目前無法讀取清單</strong><p>查詢條件已保留，請重新讀取。</p><button class="button button-quiet" type="button" data-ops-reload>重新讀取</button></div>';
      results.querySelector('[data-ops-reload]').addEventListener('click', query);
      return false;
    } finally {
      if (alive() && ticket === generation) results.setAttribute('aria-busy', 'false');
    }
  }

  function renderRows(response, maxPage) {
    const current = states[mode];
    const headers = mode === 'email' ? ['主旨／收件者', '寄送狀態', '嘗試次數', '下次排程／建立時間', '操作']
      : mode === 'scans' ? ['檔案', '掃描狀態', '嘗試次數', '下次掃描／建立時間', '操作']
        : ['時間', '操作者', '事件', '目標', '操作'];
    const cells = row => mode === 'audit'
      ? `<td>${e(time(row.createdAtUtc))}</td><td>${e(row.actorDisplayName ?? (row.actorId ? '未命名人員' : '系統／未記錄人員'))}</td>
         <td><strong>${e(eventNames[row.eventType] ?? row.eventType)}</strong><small>${e(row.eventType)}</small></td>
         <td>${e(entityNames[row.entityType] ?? row.entityType)}<small>${e(row.entityId)}</small></td>`
      : `<td><strong>${e(mode === 'email' ? row.subject : row.fileName)}</strong><small>${e(mode === 'email' ? row.recipientEmail : `${new Intl.NumberFormat('zh-TW').format(row.size)} 位元組`)}</small></td>
         <td>${stateMarkup(status(row))}</td><td>${mode === 'email' ? row.attemptCount : row.scanAttemptCount}</td>
         <td>${e(['Pending', 'Failed', 'Error', 'Infected'].includes(status(row)) ? time(mode === 'email' ? row.nextAttemptAtUtc : row.nextScanAtUtc) : '—')}<small>建立：${e(time(row.createdAtUtc))}</small></td>`;
    const start = response.totalCount ? (current.page - 1) * current.pageSize + 1 : 0;
    surface.querySelector('.ops-results').innerHTML = `${rows.length ? `<div class="ops-table-scroll" role="region" aria-label="${modes[mode].title}清單" tabindex="0"><table class="ops-table"><thead><tr>${headers.map(text => `<th scope="col">${text}</th>`).join('')}</tr></thead><tbody>${rows.map(row =>
      `<tr>${cells(row)}<td><button class="text-button" type="button" data-open-row="${e(row.id)}" aria-expanded="false" aria-controls="ops-record-detail">查看明細</button></td></tr>`).join('')}</tbody></table></div>`
      : '<div class="empty-state" tabindex="-1"><strong>沒有符合條件的紀錄</strong><p>可調整查詢條件，或稍後重新整理。</p></div>'}
      <nav class="ops-pagination" aria-label="清單分頁"><span>顯示 ${start}–${start ? start + rows.length - 1 : 0} / ${response.totalCount} 筆</span><div>
        <button class="button button-quiet" type="button" data-ops-page="${current.page - 1}" ${current.page <= 1 ? 'disabled' : ''}>上一頁</button>
        <span>第 ${current.page} / ${maxPage} 頁</span><button class="button button-quiet" type="button" data-ops-page="${current.page + 1}" ${current.page >= maxPage ? 'disabled' : ''}>下一頁</button></div></nav>`;
    surface.querySelectorAll('[data-open-row]').forEach(button => button.addEventListener('click', () => {
      if (!writing) showDetail(rows.find(row => row.id === button.dataset.openRow));
    }));
    surface.querySelectorAll('[data-ops-page]').forEach(button => button.addEventListener('click', async () => {
      if (writing) return;
      current.page = Number(button.dataset.opsPage);
      if (await query()) surface.querySelector('.ops-table-scroll, .empty-state')?.focus({ preventScroll: true });
    }));
  }

  function showDetail(row) {
    if (!row) return;
    surface.querySelectorAll('[data-open-row]').forEach(button => button.setAttribute('aria-expanded', String(button.dataset.openRow === row.id)));
    const pair = (label, value) => `<div><dt>${label}</dt><dd>${e(value ?? '—')}</dd></div>`;
    const audit = mode === 'audit';
    const common = pair('紀錄識別碼', row.id) + pair('建立時間', time(row.createdAtUtc));
    let payload = row.payloadJson;
    if (audit) { try { payload = JSON.stringify(JSON.parse(payload), null, 2); } catch { /* Retain original text. */ } }
    const content = audit ? `${pair('操作者', row.actorDisplayName)}${pair('操作者 ID', row.actorId)}
      ${pair('事件', row.eventType)}${pair('目標類型', row.entityType)}${pair('目標識別碼', row.entityId)}${pair('來源 IP', row.ipAddress)}`
      : mode === 'email' ? `${pair('收件者', row.recipientEmail)}${pair('主旨', row.subject)}${pair('通知類型', row.templateKey)}
        ${pair('嘗試次數', row.attemptCount)}${pair('下次排程', row.status === 'Cancelled' ? '—' : time(row.nextAttemptAtUtc))}${pair('交付寄送服務時間', time(row.sentAtUtc))}${pair('最近錯誤', row.lastError)}`
        : `${pair('檔名', row.fileName)}${pair('檔案類型', row.contentType)}${pair('大小', `${row.size} 位元組`)}${pair('SHA-256', row.sha256)}
          ${pair('嘗試次數', row.scanAttemptCount)}${pair('下次掃描', time(row.nextScanAtUtc))}${pair('掃描完成時間', time(row.scannedAtUtc))}${pair('掃描結果', row.scanDetail)}`;
    const slot = surface.querySelector('.ops-detail-slot');
    slot.innerHTML = `<section class="ops-detail" id="ops-record-detail" aria-labelledby="ops-detail-title"><header><h3 id="ops-detail-title" tabindex="-1">紀錄明細</h3>
      <button class="text-button" type="button" data-ops-close>關閉明細</button></header>
      ${!audit ? `<p>${stateMarkup(status(row))}</p>` : ''}<dl class="ops-facts">${common}${content}${!audit ? pair('關聯案件 ID', row.requestId) : ''}</dl>
      ${audit ? `<h4>異動內容</h4><pre class="ops-payload">${e(payload)}</pre><div class="ops-detail-actions">${row.actorId ? '<button class="button button-quiet" type="button" data-filter-actor>查詢此操作者</button>' : ''}<button class="button button-quiet" type="button" data-filter-entity>查詢此目標</button></div>`
        : `<div class="ops-detail-actions"><p>${mode === 'email' ? '僅等待中或失敗的通知可重排；重排會將嘗試次數歸零，交由背景工作處理。'
          : '僅等待、隔離或失敗的附件可重掃；不會直接將附件改為通過或開放下載。'}</p>
          <button class="button button-primary" type="button" data-ops-write ${!eligible(row) || mustReload ? 'disabled' : ''}>${modes[mode].actionLabel}</button>
          <p class="ops-action-message" role="status">${mustReload ? '請先重新整理清單，確認最新狀態。' : ''}</p></div>`}</section>`;
    slot.querySelector('[data-ops-close]').addEventListener('click', () => {
      slot.innerHTML = '';
      const button = [...surface.querySelectorAll('[data-open-row]')].find(item => item.dataset.openRow === row.id);
      button?.setAttribute('aria-expanded', 'false'); button?.focus();
    });
    slot.querySelector('[data-filter-actor]')?.addEventListener('click', () => {
      surface.querySelector('form').elements.actorId.value = row.actorId; applyFilters();
    });
    slot.querySelector('[data-filter-entity]')?.addEventListener('click', () => {
      const form = surface.querySelector('form');
      form.elements.entityType.value = row.entityType; form.elements.entityId.value = row.entityId; applyFilters();
    });
    slot.querySelector('[data-ops-write]')?.addEventListener('click', () => write(row));
    slot.querySelector('h3').focus({ preventScroll: true });
    slot.scrollIntoView({ block: 'nearest' });
  }

  async function write(row) {
    if (writing || mustReload || !alive() || !eligible(row)) return;
    writing = true;
    const selectedMode = mode;
    const config = modes[mode];
    const controls = [...surface.querySelectorAll('button, input, select')].map(control => [control, control.disabled]);
    controls.forEach(([control]) => { control.disabled = true; });
    const message = surface.querySelector('.ops-action-message');
    message.textContent = '正在排程…';
    try {
      if (preview) {
        if (mode === 'email') Object.assign(row, { status: 'Pending', attemptCount: 0, lastError: null, nextAttemptAtUtc: new Date().toISOString() });
        else Object.assign(row, { scanStatus: 'Pending', scanAttemptCount: 0, scanDetail: null, scannedAtUtc: null, nextScanAtUtc: new Date().toISOString() });
      } else await api(`/api/admin/${config.endpoint}/${encodeURIComponent(row.id)}/${config.action}`, {
        method: 'POST', headers: { 'If-Match': `"${row.rowVersion}"` }
      });
      toast(preview ? '預覽：已模擬排程，未寫入資料庫' : '已排入背景工作，請稍後重新整理查看結果');
      if (alive() && mode === selectedMode) {
        await query();
        surface.querySelector('button[type="submit"]')?.focus({ preventScroll: true });
      }
    } catch (error) {
      mustReload = true;
      if (alive()) message.textContent = `${error.message}。請先重新整理清單，確認最新狀態後再操作。`;
      toast(error.message, true);
    } finally {
      writing = false;
      controls.forEach(([control, disabled]) => { if (control.isConnected) control.disabled = disabled; });
      if (alive() && mustReload) surface.querySelector('[data-ops-write]')?.setAttribute('disabled', '');
    }
  }

  frame();
  query();
  return { refresh: () => mode === 'timing' || mode === 'proxies' ? timing.refresh() : applyFilters() };
}

function demoRecords() {
  const createdAtUtc = '2026-10-22T01:30:00Z';
  return {
    email: ['Failed', 'Pending', 'Processing', 'Sent'].map((status, index) => ({ id: `demo-mail-${index}`, requestId: null,
      recipientEmail: 'colleague@example.com', subject: '示範：簽核工作通知', templateKey: 'AwaitingApproval', status,
      attemptCount: status === 'Failed' ? 5 : 1, nextAttemptAtUtc: createdAtUtc, createdAtUtc,
      sentAtUtc: status === 'Sent' ? createdAtUtc : null, lastError: status === 'Failed' ? '示範：寄送服務暫時無法連線。' : null })),
    scans: ['Error', 'Infected', 'Pending', 'Scanning', 'Clean'].map((scanStatus, index) => ({ id: `demo-file-${index}`,
      requestId: 'demo-request', fileName: '示範附件.pdf', contentType: 'application/pdf', size: 2048,
      sha256: '0'.repeat(64), scanStatus, scanAttemptCount: scanStatus === 'Error' ? 5 : 1,
      nextScanAtUtc: createdAtUtc, scannedAtUtc: ['Clean', 'Infected'].includes(scanStatus) ? createdAtUtc : null,
      scanDetail: scanStatus === 'Error' ? '示範：掃描服務暫時無法連線。' : null, createdAtUtc })),
    audit: [{ id: 'demo-audit', actorId: '00000000-0000-0000-0000-000000000001', actorDisplayName: '示範管理員',
      eventType: 'UserProfile.StatusChanged', entityType: 'UserProfile', entityId: 'demo-person',
      payloadJson: JSON.stringify({ previousIsActive: false, currentIsActive: true }), ipAddress: '127.0.0.1', createdAtUtc }]
  };
}

function demoPage(source, mode, { page, pageSize, filters }) {
  const records = source.filter(row => Object.entries(filters).every(([key, value]) => {
    if (!value) return true;
    if (key === 'from' || key === 'to') {
      const target = new Date(`${value}+08:00`).getTime();
      return key === 'from' ? new Date(row.createdAtUtc).getTime() >= target : new Date(row.createdAtUtc).getTime() <= target;
    }
    return (key === 'status' && mode === 'scans' ? row.scanStatus : row[key]) === value;
  }));
  return { page, pageSize, totalCount: records.length, items: records.slice((page - 1) * pageSize, page * pageSize) };
}
