export async function mountRequestLifecycle({ root, request, api, preview, escapeHtml: e, toast, onComplete, onReload, onPreviewAction }) {
  if (!request?.id || !['Draft', 'InReview', 'Returned'].includes(request.status)) return;
  const panel = document.createElement('section');
  panel.className = 'panel request-lifecycle';
  panel.setAttribute('aria-label', '案件操作');
  panel.innerHTML = '<p role="status">正在確認可用的案件操作…</p>';
  root.append(panel);
  let busy = false;
  let stale = false;
  const disableEdits = () => root.querySelectorAll('#save-draft, #submit-request, #save-dynamic, #submit-dynamic, #attachment-input, [data-delete-attachment], [data-approval-action]')
    .forEach(control => { control.disabled = true; });
  const reloadMarkup = '<button class="button button-quiet" type="button" data-lifecycle-reload>重新載入案件</button><button class="button button-quiet" type="button" data-lifecycle-list>返回申請列表</button>';
  const bindReload = () => {
    panel.querySelector('[data-lifecycle-reload]')?.addEventListener('click', onReload);
    panel.querySelector('[data-lifecycle-list]')?.addEventListener('click', onComplete);
  };
  try {
    const capability = preview ? { rowVersion: request.rowVersion,
      canDeleteDraft: request.status === 'Draft', canWithdraw: ['InReview', 'Returned'].includes(request.status) }
      : await api(`/api/requests/${encodeURIComponent(request.id)}/lifecycle`);
    if (!panel.isConnected) return;
    if (capability.rowVersion !== request.rowVersion) {
      disableEdits();
      panel.innerHTML = `<h3>案件狀態已更新</h3><p>請先重新載入最新內容，再進行刪除或撤回。</p>${reloadMarkup}`;
      bindReload(); return;
    }
    if (!capability.canDeleteDraft && !capability.canWithdraw) { panel.remove(); return; }
    const deleting = capability.canDeleteDraft;
    const action = deleting ? 'delete-draft' : 'withdraw';
    const title = deleting ? '刪除未送出草稿' : '撤回案件';
    panel.innerHTML = `<h3>${title}</h3><p>${deleting
      ? '刪除後會從一般清單移除，資料與附件仍保留。本操作不儲存編輯器內尚未儲存的內容。'
      : '撤回後，本案結束並保留所有簽核紀錄，未完成工作不再需要處理；如需申請，請另建新案件。尚未儲存的修改不會一併儲存。'}</p>
      ${preview ? '<p>示範模式：操作只影響預覽資料。</p>' : ''}
      <form><div class="field"><label for="lifecycle-reason">${deleting ? '刪除' : '撤回'}原因</label>
        <textarea id="lifecycle-reason" name="reason" rows="3" maxlength="500" required></textarea></div>
        <button class="button button-quiet" type="submit">${deleting ? '刪除此草稿' : '撤回並結束案件'}</button>
        <p role="status" class="lifecycle-message"></p><div data-lifecycle-recovery></div>
      </form>`;
    panel.querySelector('form').addEventListener('submit', async event => {
      event.preventDefault();
      if (busy || stale || !panel.isConnected || !event.target.reportValidity()) return;
      const reason = event.target.elements.reason.value.trim();
      const message = panel.querySelector('[role="status"]');
      if (!reason) { message.textContent = '請填寫原因。'; return; }
      busy = true;
      const controls = [...root.querySelectorAll('button, input, select, textarea')].map(control => [control, control.disabled]);
      controls.forEach(([control]) => { control.disabled = true; });
      message.textContent = '正在處理…';
      let succeeded = false;
      try {
        if (preview) onPreviewAction(request.id, action);
        else await api(`/api/requests/${encodeURIComponent(request.id)}/${action}`, { method: 'POST',
          headers: { 'Content-Type': 'application/json', 'If-Match': `"${request.rowVersion}"` }, body: JSON.stringify({ reason }) });
        succeeded = true;
        stale = true;
        toast(preview ? '預覽：案件操作已模擬完成，未寫入資料庫' : deleting ? '草稿已刪除' : '案件已撤回，歷程已保留');
        if (panel.isConnected) onComplete();
      } catch (error) {
        stale = true;
        if (panel.isConnected) {
          message.textContent = `${error.message}。請先重新載入案件確認狀態，再進行操作。`;
          panel.querySelector('[data-lifecycle-recovery]').innerHTML = reloadMarkup;
          bindReload();
        }
        toast(error.message, true);
      } finally {
        busy = false;
        controls.forEach(([control, disabled]) => { if (control.isConnected) control.disabled = disabled; });
        if (panel.isConnected && stale) {
          // An uncertain or completed mutation invalidates the whole editor's snapshot.
          disableEdits();
          panel.querySelector('button[type="submit"]').disabled = true;
          if (succeeded) message.textContent = '操作已完成，請返回申請列表查看結果。';
        }
      }
    });
  } catch (error) {
    if (!panel.isConnected) return;
    panel.innerHTML = `<h3>目前無法確認案件操作</h3><p>${e(error.message)}</p>${reloadMarkup}`;
    bindReload();
  }
}
