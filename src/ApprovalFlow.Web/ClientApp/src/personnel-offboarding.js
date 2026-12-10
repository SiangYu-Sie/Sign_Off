export async function openOffboarding({ editor, row, users, units, api, preview, escapeHtml: e, save }) {
  if (editor.dataset.busy === 'true' || editor.dataset.stale === 'true') return;
  editor.querySelector('#personnel-offboarding')?.remove();
  editor.insertAdjacentHTML('beforeend', '<section id="personnel-offboarding" class="personnel-section" aria-live="polite">正在盤點停用影響…</section>');
  const panel = editor.querySelector('#personnel-offboarding');
  try {
    const impact = preview ? {
      userId: row.id, displayName: row.displayName, isActive: row.isActive, rowVersion: '', previewHash: 'preview', tasks: [],
      directReports: users.filter(x => x.managerId === row.id).map(x => ({ id: x.id, label: x.displayName })),
      departments: units.filter(x => x.managerId === row.id).map(x => ({ id: x.id, label: x.name })),
      publishedWorkflows: [], unfinishedWorkflows: []
    } : await api(`/api/admin/users/${row.id}/deactivation-preview`);
    if (!panel.isConnected) return;
    const needsSuccessor = impact.tasks.length + impact.directReports.length + impact.departments.length + impact.unfinishedWorkflows.length > 0;
    const blocked = impact.publishedWorkflows.length > 0 || impact.tasks.some(x => !x.canHandOff) || impact.hasInconsistentCases;
    const applicants = new Set([...impact.tasks, ...impact.unfinishedWorkflows].map(x => x.applicantId));
    const candidates = users.filter(x => x.id !== row.id && x.isActive && !x.personnelReviewRequired && !applicants.has(x.id));
    const references = (title, items) => `<details><summary>${title}（${items.length}）</summary>${items.length
      ? `<ul>${items.map(item => `<li>${e(item.label)}</li>`).join('')}</ul>` : '<p>無相關引用。</p>'}</details>`;
    panel.innerHTML = `<h4>停用與交接：${e(impact.displayName)}</h4>
      <p>先確認本次影響，再指定接手人及填寫原因。資料若在盤點後變更，必須重新盤點。</p>
      <p>本次交接會承接未結案案件保存的主管職責，退回重送也會交由接手人；原指派與交接原因仍保留於簽核歷程。</p>
      <details ${impact.tasks.length ? 'open' : ''}><summary>待處理及尚未輪到的工作（${impact.tasks.length}）</summary>${impact.tasks.length
        ? `<ul>${impact.tasks.map(task => `<li>${e(task.requestNo)} · 第 ${task.round} 輪 · ${e(task.stepName)} · ${task.status === 'Pending' ? '待處理' : '尚未輪到'}${task.canHandOff ? '' : '（案件狀態不一致，需先處理）'}</li>`).join('')}</ul>` : '<p>沒有未完成工作。</p>'}</details>
      ${references('直屬部屬', impact.directReports)}${references('部門主管引用', impact.departments)}
      ${references('尚未結案案件的原指派', impact.unfinishedWorkflows)}${references('正式流程中的指定人員', impact.publishedWorkflows)}
      ${impact.publishedWorkflows.length ? '<p class="personnel-notice">正式流程仍指定此人。請先發布修正版或停用該流程，再重新盤點。</p>' : ''}
      ${impact.tasks.some(x => !x.canHandOff) || impact.hasInconsistentCases ? '<p class="personnel-notice">部分未完成工作與案件狀態不一致，完成資料確認前不能停用。</p>' : ''}
      <form id="personnel-offboarding-form">
        <div class="field"><label for="offboarding-successor">接手人${needsSuccessor ? '（必選）' : '（目前無引用，可不選）'}</label>
        <select id="offboarding-successor" name="successorUserId" ${needsSuccessor ? 'required' : ''}><option value="">請選擇</option>${candidates.map(user => `<option value="${e(user.id)}">${e(user.employeeNumber ?? '')} ${e(user.displayName)} · ${e(user.organizationUnitName)}</option>`).join('')}</select></div>
        <p>接手人須已啟用、資料已確認，且不能是受影響案件的申請人。主管交接不得形成循環關係。</p>
        <div class="field"><label for="offboarding-reason">停用／交接原因</label><textarea id="offboarding-reason" name="reason" rows="3" maxlength="500" required></textarea></div>
        <button class="button button-primary" type="submit" ${blocked ? 'disabled' : ''}>${needsSuccessor ? '交接並' : ''}${impact.isActive ? '停用帳號' : '完成盤點交接'}</button>
        <button class="button button-quiet" type="button" data-offboarding-refresh>重新盤點</button>
        <p class="personnel-form-message" role="status"></p>
      </form>`;
    panel.querySelector('[data-offboarding-refresh]').addEventListener('click', () => openOffboarding({ editor, row, users, units, api, preview, escapeHtml: e, save }));
    panel.querySelector('form').addEventListener('submit', async event => {
      event.preventDefault();
      if (blocked || !event.target.reportValidity()) return;
      const body = { successorUserId: event.target.elements.successorUserId.value || null,
        reason: event.target.elements.reason.value.trim(), previewHash: impact.previewHash };
      if (!body.reason) { event.target.querySelector('[role="status"]').textContent = '請填寫停用／交接原因。'; return; }
      await save(event.target, async () => {
        if (preview) {
          row.isActive = false;
          row.isOffboarded = true;
          users.filter(x => x.managerId === row.id).forEach(x => { x.managerId = body.successorUserId; });
          units.filter(x => x.managerId === row.id).forEach(x => { x.managerId = body.successorUserId; });
          return;
        }
        await api(`/api/admin/users/${row.id}/deactivate`, { method: 'POST',
          headers: { 'Content-Type': 'application/json', 'If-Match': `"${impact.rowVersion}"` }, body: JSON.stringify(body) });
      });
    });
    panel.querySelector('h4').setAttribute('tabindex', '-1');
    panel.querySelector('h4').focus({ preventScroll: true });
    panel.scrollIntoView({ block: 'nearest' });
  } catch (error) {
    if (panel.isConnected) panel.textContent = `盤點失敗：${error.message}。請重新開啟停用與交接。`;
  }
}
