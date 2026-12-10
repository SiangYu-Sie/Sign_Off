import { openOffboarding } from './personnel-offboarding.js';

const demoUnits = [
  { id: "org-root", code: "TLS-GM", name: "總經理室", parentId: null, managerId: null, managerName: null },
  { id: "org-demo", code: "DEMO", name: "示範部門", parentId: "org-root", managerId: null, managerName: null }
];
const demoUsers = [
  { id: "person-a", employeeNumber: "100001", displayName: "示範同仁甲", email: "a@example.com", organizationUnitId: "org-demo", organizationUnitName: "示範部門", managerId: null, isActive: false, mustChangePassword: true, isHumanResources: false },
  { id: "person-b", employeeNumber: "100002", displayName: "示範同仁乙", email: "b@example.com", organizationUnitId: "org-root", organizationUnitName: "總經理室", managerId: null, isActive: true, mustChangePassword: false, isSystemAdministrator: true },
  { id: "person-c", employeeNumber: "99008", displayName: "待確認示範人員", email: "c@example.com", organizationUnitId: "org-demo", organizationUnitName: "示範部門", managerId: null, isActive: false, mustChangePassword: true, personnelReviewRequired: true }
];

export async function loadPersonnelAdmin({ root, api, preview, toast, escapeHtml: e, renderError,
  currentUserId = null, initialMode = "people", initialKeyword = "", initialScope = "all" }) {
  let mode = initialMode;
  let keyword = initialKeyword;
  let scope = initialScope;
  let saving = false;
  const reload = () => loadPersonnelAdmin({ root, api, preview, toast, escapeHtml: e, renderError,
    currentUserId, initialMode: mode, initialKeyword: keyword, initialScope: scope });
  root.innerHTML = '<div class="loading-state">正在載入部門與人員…</div>';
  const loading = root.firstElementChild;
  let ownsView = false;
  try {
    const [units, users] = preview ? [demoUnits, demoUsers] : await Promise.all([
      api("/api/admin/organization-units"), api("/api/admin/users")
    ]);
    if (!loading.isConnected) return;
    ownsView = true;
    const managerName = (id) => users.find(x => x.id === id)?.displayName ?? "尚未設定";
    const status = (user) => user.isOffboarded ? "已停用並交接" : user.personnelReviewRequired ? "資料待確認" : !user.isActive ? "未啟用" : user.mustChangePassword ? "首次登入待設定密碼" : "可登入";

    function render() {
      root.innerHTML = `
        <section class="panel personnel-intro">
          <h2>人員與組織管理</h2>
          <p>先確認人員與部門資料，再安排主管及啟用帳號。新帳號首次以員工編號及空白密碼登入，接著必須設定個人密碼。</p>
          ${preview ? '<p class="personnel-notice">介面預覽：使用示範資料，操作不會寫入公司資料庫。</p>' : ''}
          <p class="personnel-summary">${users.length} 位人員 · ${units.length} 個組織 · ${users.filter(x => x.personnelReviewRequired).length} 位資料待確認 · ${units.filter(x => x.structureReviewRequired).length} 個組織歸屬待確認</p>
        </section>
        <section class="panel personnel-panel">
          <div class="personnel-toolbar">
            <div class="personnel-tabs" role="group" aria-label="設定類別">
              <button class="button ${mode === 'people' ? 'button-primary' : 'button-quiet'}" data-personnel-tab="people">人員與直屬主管</button>
              <button class="button ${mode === 'units' ? 'button-primary' : 'button-quiet'}" data-personnel-tab="units">部門與主管</button>
            </div>
            <div class="personnel-actions"><button class="button button-primary" id="personnel-new">${mode === 'people' ? '新增人員' : '新增部門'}</button><button class="text-button" id="personnel-reload">重新載入</button></div>
          </div>
          <div class="personnel-filters">
            <div class="field"><label for="personnel-search">搜尋姓名、編號、Email 或部門</label><input id="personnel-search" type="search" value="${e(keyword)}" placeholder="輸入關鍵字"></div>
            <div class="field"><label for="personnel-scope">資料狀態</label><select id="personnel-scope"><option value="all">全部${mode === 'people' ? '人員' : '組織'}</option><option value="review">資料待確認</option>${mode === 'people' ? '<option value="missing">未設定直屬主管</option><option value="disabled">未啟用</option><option value="password">待設定密碼</option>' : ''}</select></div>
          </div>
          <p id="personnel-result-count" aria-live="polite"></p>
          <div id="personnel-table" class="personnel-table-scroll"></div>
          <div id="personnel-editor" aria-live="polite"></div>
        </section>`;
      root.querySelectorAll("[data-personnel-tab]").forEach(button => button.addEventListener("click", () => {
        if (saving) return;
        mode = button.dataset.personnelTab; scope = "all"; render();
      }));
      root.querySelector("#personnel-reload").addEventListener("click", () => { if (!saving) reload(); });
      root.querySelector("#personnel-new").addEventListener("click", () => edit(null, mode === "units"));
      root.querySelector("#personnel-search").addEventListener("input", event => { keyword = event.target.value; renderTable(); });
      const filter = root.querySelector("#personnel-scope");
      if (filter) {
        filter.value = scope;
        filter.addEventListener("change", () => { scope = filter.value; renderTable(); });
      }
      renderTable();
    }

    function renderTable() {
      const query = keyword.trim().toLocaleLowerCase();
      const records = (mode === "people" ? users : units).filter(row =>
        [row.displayName, row.employeeNumber, row.email, row.organizationUnitName, row.name, row.code]
          .some(value => String(value ?? "").toLocaleLowerCase().includes(query))
        && (scope === "all" || scope === "missing" && !row.managerId
          || scope === "review" && (mode === "people" ? row.personnelReviewRequired : row.structureReviewRequired) || scope === "disabled" && !row.isActive
          || scope === "password" && row.mustChangePassword));
      root.querySelector("#personnel-result-count").textContent = `顯示 ${records.length} / ${mode === "people" ? users.length : units.length} 筆`;
      root.querySelector("#personnel-table").innerHTML = `<table class="personnel-table"><thead><tr>${(mode === 'people' ? ['員工編號／姓名', '部門／Email', '直屬主管', '資料狀態', '操作'] : ['部門', '上層組織', '部門主管', '資料狀態', '操作']).map(text => `<th scope="col">${text}</th>`).join('')}</tr></thead><tbody>${records.map(row => mode === 'people' ? `
      <tr><td>${e(row.employeeNumber ?? '未建編號')}<br><strong>${e(row.displayName)}</strong></td><td>${e(row.organizationUnitName)}<br><small>${e(row.email)}</small></td><td>${e(managerName(row.managerId))}</td><td>${e(status(row))}${row.isHumanResources ? ' · HR 出勤管理' : ''}</td><td><button class="text-button" data-edit-person="${e(row.id)}">編輯人員</button></td></tr>` : `
        <tr><td><strong>${e(row.name)}</strong><br><small>${e(row.code)}</small></td><td>${e(units.find(x => x.id === row.parentId)?.name ?? '未設定／最上層')}</td><td>${e(managerName(row.managerId))}</td><td>${row.structureReviewRequired ? '行政歸屬待確認' : '已建立'}</td><td><button class="text-button" data-edit-unit="${e(row.id)}">編輯部門</button></td></tr>`).join('')}</tbody></table>${records.length ? '' : '<p class="personnel-empty">沒有符合條件的資料，請調整搜尋或篩選。</p>'}`;
      root.querySelectorAll("[data-edit-person]").forEach(button => button.addEventListener("click", () => edit(users.find(x => x.id === button.dataset.editPerson), false)));
      root.querySelectorAll("[data-edit-unit]").forEach(button => button.addEventListener("click", () => edit(units.find(x => x.id === button.dataset.editUnit), true)));
    }

    function edit(row, unit) {
      if (saving) { toast('正在儲存，請稍候'); return; }
      const isNew = !row;
      row ??= unit ? { code: '', name: '', parentId: null, managerId: null, structureReviewRequired: false }
        : { employeeNumber: '', displayName: '', email: '', organizationUnitId: units[0]?.id ?? '', personnelReviewRequired: false, isActive: false };
      const editor = root.querySelector("#personnel-editor");
      delete editor.dataset.stale;
      const options = users.filter(x => (unit || x.id !== row.id) && !x.personnelReviewRequired && !x.isOffboarded && (x.isActive || !x.entraObjectId));
      const currentUnavailable = row.managerId && !options.some(x => x.id === row.managerId);
      editor.innerHTML = `
        <div class="personnel-editor"><div class="personnel-editor-heading"><h3 tabindex="-1">${isNew ? (unit ? '新增部門' : '新增人員') : e(unit ? row.name : row.displayName)}</h3><button class="text-button" type="button" id="personnel-cancel">關閉編輯</button></div>
          ${!isNew ? '<p>基本資料、主管與帳號分開儲存，請依序完成；每次儲存後會載入最新資料。</p>' : ''}
          ${profileMarkup(row, unit, isNew)}
          ${!isNew ? `<form id="personnel-manager-form" class="personnel-section"><h4>${unit ? '部門主管' : '直屬主管'}</h4><div class="field"><label for="personnel-manager">選擇主管</label><select id="personnel-manager" name="managerId"><option value="">尚未設定</option>${currentUnavailable ? `<option value="${e(row.managerId)}" selected disabled>目前主管不可再指派，請改選或清除</option>` : ''}${options.map(x => `<option value="${e(x.id)}" ${x.id === row.managerId ? 'selected' : ''}>${e(x.employeeNumber ?? '')} ${e(x.displayName)} · ${e(x.organizationUnitName)}</option>`).join('')}</select></div>
          <p>清除選擇會移除主管設定。主管資料需已確認；未啟用的人員也可先安排。</p><button class="button button-primary" type="submit">儲存主管</button><p class="personnel-form-message" role="status"></p></form>` : ''}
          ${!unit && !isNew ? `<div class="personnel-identity"><h4>本機登入</h4><p>${e(status(row))}${row.isSystemAdministrator ? ' · 系統管理員' : ''}</p>${row.personnelReviewRequired ? '<p>人員資料待確認，確認前不能啟用。</p>' : ''}${!row.personnelReviewRequired || row.isActive ? `<button class="button button-quiet" id="personnel-toggle-status" ${row.id === currentUserId ? 'disabled' : ''}>${row.isActive ? '停用帳號' : '啟用帳號'}</button>` : ''}${!row.personnelReviewRequired && row.isActive && !row.mustChangePassword ? '<button class="button button-quiet" id="personnel-reset-password">重設為首次登入</button>' : ''}<p role="status"></p></div>` : ''}
          ${!unit && !isNew ? `<form id="personnel-hr-role-form" class="personnel-section"><h4>HR 出勤管理權限</h4><label class="personnel-inline-check"><input type="checkbox" name="isHumanResources" ${row.isHumanResources ? 'checked' : ''} ${!row.isHumanResources && (!row.isActive || row.isOffboarded || row.personnelReviewRequired || row.mustChangePassword) ? 'disabled' : ''}>可管理班別、排班及出勤異常</label><p>不會取得人員、流程或系統設定權限。授權後該同仁須重新登入；撤權會立即使舊登入失效。</p><div class="field"><label for="personnel-hr-reason">變更原因</label><input id="personnel-hr-reason" name="changeReason" maxlength="500" required></div><button class="button button-quiet" type="submit">儲存 HR 權限</button><p role="status"></p></form>` : ''}
        </div>`;
      if (!unit && !isNew && !row.isActive && row.id !== currentUserId) {
        editor.querySelector('.personnel-identity').insertAdjacentHTML('beforeend',
          '<button class="button button-quiet" id="personnel-offboarding-open" type="button">盤點交接</button>');
        editor.querySelector('#personnel-offboarding-open').addEventListener('click', () =>
          openOffboarding({ editor, row, users, units, api, preview, escapeHtml: e, save }));
      }
      editor.querySelector("h3").focus({ preventScroll: true });
      editor.scrollIntoView({ block: "nearest" });
      editor.querySelector("#personnel-cancel").addEventListener("click", () => { editor.innerHTML = ''; root.querySelector('#personnel-new').focus(); });
      bindProfile(editor, row, unit, isNew);
      editor.querySelector("#personnel-manager-form")?.addEventListener("submit", async event => {
        event.preventDefault();
        const managerId = event.target.elements.managerId.value || null;
        await save(event.target, async () => {
          if (preview) { row.managerId = managerId; return; }
          await api(`/api/admin/${unit ? 'organization-units' : 'users'}/${row.id}/manager`, command(row, { managerId }));
        });
      });
      editor.querySelector("#personnel-toggle-status")?.addEventListener("click", async event => {
        if (row.isActive) {
          await openOffboarding({ editor, row, users, units, api, preview, escapeHtml: e, save });
          return;
        }
        await save(event.target.parentElement, async () => {
          if (preview) { row.isActive = true; row.isOffboarded = false; return; }
          await api(`/api/admin/users/${row.id}/status`, command(row, { isActive: !row.isActive }));
        });
      });
      editor.querySelector("#personnel-reset-password")?.addEventListener("click", async event => {
        await save(event.target.parentElement, async () => {
          if (preview) { row.mustChangePassword = true; return; }
          await api(`/api/admin/users/${row.id}/reset-password`, command(row, {}, 'POST'));
        });
      });
      editor.querySelector("#personnel-hr-role-form")?.addEventListener("submit", async event => {
        event.preventDefault();
        const form = event.currentTarget;
        const isHumanResources = form.elements.isHumanResources.checked;
        await save(form, async () => {
          if (preview) { row.isHumanResources = isHumanResources; return; }
          await api(`/api/admin/users/${row.id}/human-resources-role`, command(row, {
            isHumanResources, changeReason: form.elements.changeReason.value.trim()
          }));
        });
      });
    }

    function profileMarkup(row, unit, isNew) {
      const input = (key, label, value, max, extra = '') => `<div class="field"><label for="profile-${key}">${label}</label><input id="profile-${key}" name="${key}" value="${e(value ?? '')}" maxlength="${max}" ${extra}></div>`;
      const correctionAllowed = row.personnelReviewRequired && !row.isActive && !row.isSystemAdministrator && !row.entraObjectId && row.mustChangePassword;
      const parents = units.filter(candidate => {
        let cursor = candidate;
        const seen = new Set();
        while (cursor) {
          if (cursor.id === row.id || seen.has(cursor.id)) return false;
          seen.add(cursor.id);
          if (!cursor.parentId) return true;
          cursor = units.find(item => item.id === cursor.parentId);
        }
        return false;
      });
      const review = unit ? row.structureReviewRequired : row.personnelReviewRequired;
      return `<form id="personnel-profile-form"><h4>基本資料</h4><div class="personnel-profile-grid">${unit ? `
        ${input('code', '部門代碼', row.code, 30, 'required')}
        ${input('name', '部門名稱', row.name, 100, 'required')}
        <div class="field full"><label for="profile-parentId">上層組織</label><select id="profile-parentId" name="parentId"><option value="">最上層組織</option>${row.parentId && !parents.some(x => x.id === row.parentId) ? `<option value="${e(row.parentId)}" selected disabled>原上層組織不可使用，請改選</option>` : ''}${parents.map(x => `<option value="${e(x.id)}" ${x.id === row.parentId ? 'selected' : ''}>${e(x.code)} · ${e(x.name)}</option>`).join('')}</select><small>不提供自己或下層部門，避免形成循環。</small></div>` : `
        ${input('employeeNumber', '員工編號', row.employeeNumber, 30, `required ${!isNew && !correctionAllowed ? 'readonly' : ''}`)}
        ${input('displayName', '姓名', row.displayName, 100, 'required autocomplete="name"')}
        <div class="field"><label for="profile-organizationUnitId">所屬部門</label><select id="profile-organizationUnitId" name="organizationUnitId" required><option value="">請選擇部門</option>${units.map(x => `<option value="${e(x.id)}" ${x.id === row.organizationUnitId ? 'selected' : ''}>${e(x.code)} · ${e(x.name)}${x.structureReviewRequired ? '（歸屬待確認）' : ''}</option>`).join('')}</select></div>
        ${input('email', 'Email', row.email, 256, 'required type="email" autocomplete="email"')}
        ${input('extension', '分機', row.extension, 30, 'type="text"')}
        ${input('workLocation', '工作地點', row.workLocation, 100)}
        <p class="full personnel-hint">${isNew ? '新帳號先保持停用，新增後再設定主管及啟用。' : correctionAllowed ? '此人員尚待確認；若更正員工編號，請填寫審核說明。' : '員工編號是登入識別，不隨一般基本資料編輯變更。'}</p>`}
        <fieldset class="personnel-review full"><legend>資料確認</legend>
          <label for="profile-reviewRequired"><input id="profile-reviewRequired" name="reviewRequired" type="checkbox" ${review ? 'checked' : ''} ${!unit && row.id === currentUserId ? 'disabled' : ''}>${unit ? '行政歸屬仍待確認' : '人員資料仍待確認'}</label>
          <p>${unit ? '確認上層組織及部門資料後，取消勾選並說明確認依據。' : '資料待確認者不能登入或簽核。取消勾選表示資料已確認，帳號啟用仍需另行操作。'}</p>
          ${!isNew ? '<div class="field"><label for="profile-reviewNote">審核說明（變更確認狀態或更正編號時必填）</label><textarea id="profile-reviewNote" name="reviewNote" rows="3" maxlength="500"></textarea></div>' : ''}
        </fieldset></div>
        <div class="personnel-form-actions"><button class="button button-primary" type="submit">${isNew ? (unit ? '新增部門' : '新增停用帳號') : '儲存基本資料'}</button></div><p class="personnel-form-message" role="status"></p></form>`;
    }

    function bindProfile(editor, row, unit, isNew) {
      const form = editor.querySelector('#personnel-profile-form');
      const reviewInput = form.elements.reviewRequired;
      const updateReviewNote = () => {
        if (form.elements.reviewNote) form.elements.reviewNote.required = reviewInput.checked !== Boolean(unit ? row.structureReviewRequired : row.personnelReviewRequired)
          || (!unit && form.elements.employeeNumber.value.trim() !== row.employeeNumber);
      };
      form.addEventListener('input', updateReviewNote);
      form.addEventListener('submit', async event => {
        event.preventDefault();
        updateReviewNote();
        if (!form.reportValidity()) return;
        const data = new FormData(form);
        const value = key => String(data.get(key) ?? '').trim();
        const payload = unit ? {
          code: value('code'), name: value('name'), parentId: form.elements.parentId.value || null,
          managerId: row.managerId ?? null, structureReviewRequired: reviewInput.checked,
          reviewNote: value('reviewNote') || null
        } : {
          employeeNumber: value('employeeNumber'), displayName: value('displayName'), email: value('email'),
          organizationUnitId: value('organizationUnitId'), extension: value('extension') || null,
          workLocation: value('workLocation') || null, personnelReviewRequired: reviewInput.checked,
          reviewNote: value('reviewNote') || null
        };
        await save(form, async () => {
          if (preview) {
            Object.assign(row, payload);
            if (isNew) { row.id = `preview-${Date.now()}`; (unit ? units : users).push(row); }
            users.forEach(person => { person.organizationUnitName = units.find(item => item.id === person.organizationUnitId)?.name ?? ''; });
            return;
          }
          const path = unit ? `/api/admin/organization-units${isNew ? '' : `/${row.id}`}`
            : isNew ? '/api/admin/users/local' : `/api/admin/users/${row.id}`;
          await api(path, isNew ? { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) } : command(row, payload));
        });
      });
    }

    function command(row, body, method = 'PUT') {
      return { method, headers: { 'Content-Type': 'application/json', 'If-Match': `"${row.rowVersion}"` }, body: JSON.stringify(body) };
    }
    async function save(form, action) {
      const editor = root.querySelector('#personnel-editor');
      if (editor.dataset.busy === 'true' || editor.dataset.stale === 'true') return;
      saving = true;
      editor.dataset.busy = 'true';
      const controls = [...editor.querySelectorAll('button, input, select, textarea')].map(control => [control, control.disabled]);
      controls.forEach(([control]) => { control.disabled = true; });
      const message = form.querySelector('[role="status"]');
      if (message) message.textContent = '正在儲存…';
      try { await action(); toast(preview ? '預覽：設定已變更，未寫入資料庫' : '設定已儲存'); if (editor.isConnected) await reload(); }
      catch (error) {
        if (message) message.textContent = error.message;
        if (['concurrency_conflict', 'version_required', 'invalid_version'].includes(error.code)) {
          editor.dataset.stale = 'true';
          editor.insertAdjacentHTML('afterbegin', '<div class="personnel-notice" role="alert"><p>資料已更新。請先複製需要保留的編輯內容，再載入最新資料。</p><button class="button button-quiet" type="button" data-personnel-latest>載入最新資料</button></div>');
          editor.querySelector('[data-personnel-latest]').addEventListener('click', reload);
        }
        toast(error.message, true);
      } finally {
        saving = false;
        editor.dataset.busy = 'false';
        controls.forEach(([control, disabled]) => { control.disabled = disabled; });
        if (editor.dataset.stale === 'true') editor.querySelectorAll('button[type="submit"], #personnel-toggle-status, #personnel-reset-password').forEach(button => { button.disabled = true; });
      }
    }
    render();
  } catch (error) { if (ownsView || loading.isConnected) renderError(error, reload); }
}
