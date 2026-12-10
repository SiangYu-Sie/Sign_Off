(function(){let e=document.createElement(`link`).relList;if(e&&e.supports&&e.supports(`modulepreload`))return;for(let e of document.querySelectorAll(`link[rel="modulepreload"]`))n(e);new MutationObserver(e=>{for(let t of e)if(t.type===`childList`)for(let e of t.addedNodes)e.tagName===`LINK`&&e.rel===`modulepreload`&&n(e)}).observe(document,{childList:!0,subtree:!0});function t(e){let t={};return e.integrity&&(t.integrity=e.integrity),e.referrerPolicy&&(t.referrerPolicy=e.referrerPolicy),t.credentials=e.crossOrigin===`use-credentials`?`include`:e.crossOrigin===`anonymous`?`omit`:`same-origin`,t}function n(e){if(e.ep)return;e.ep=!0;let n=t(e);fetch(e.href,n)}})();var e=class{constructor(e){this.storage=e}storageKey(e,t){return`approvalflow:approval:${e}:${t}`}read(e,t){let n=this.storage.getItem(this.storageKey(e,t));if(n===null)return null;let r=JSON.parse(n);if(r.actorId!==e||r.taskId!==t||![`approve`,`return`,`reject`,`delegate`].includes(r.action)||typeof r.key!=`string`||typeof r.bodyJson!=`string`||typeof r.rowVersion!=`string`)throw Error(`尚未確認的操作資料無法讀取，請先確認案件處理結果。`);return JSON.parse(r.bodyJson),r}begin(e,t,n,r,i){let a=this.read(e,t);if(a)return a;let o={actorId:e,taskId:t,action:n,bodyJson:JSON.stringify(r),rowVersion:i,key:`${n}-${crypto.randomUUID()}`};return this.storage.setItem(this.storageKey(e,t),JSON.stringify(o)),o}list(e){let t=`approvalflow:approval:${e}:`,n=[];for(let r=0;r<this.storage.length;r++){let i=this.storage.key(r);i?.startsWith(t)&&n.push(this.read(e,i.slice(t.length)))}return n}complete(e,t){this.storage.removeItem(this.storageKey(e,t))}};async function t({editor:e,row:n,users:r,units:i,api:a,preview:o,escapeHtml:s,save:c}){if(e.dataset.busy===`true`||e.dataset.stale===`true`)return;e.querySelector(`#personnel-offboarding`)?.remove(),e.insertAdjacentHTML(`beforeend`,`<section id="personnel-offboarding" class="personnel-section" aria-live="polite">正在盤點停用影響…</section>`);let l=e.querySelector(`#personnel-offboarding`);try{let u=o?{userId:n.id,displayName:n.displayName,isActive:n.isActive,rowVersion:``,previewHash:`preview`,tasks:[],directReports:r.filter(e=>e.managerId===n.id).map(e=>({id:e.id,label:e.displayName})),departments:i.filter(e=>e.managerId===n.id).map(e=>({id:e.id,label:e.name})),publishedWorkflows:[],unfinishedWorkflows:[]}:await a(`/api/admin/users/${n.id}/deactivation-preview`);if(!l.isConnected)return;let d=u.tasks.length+u.directReports.length+u.departments.length+u.unfinishedWorkflows.length>0,f=u.publishedWorkflows.length>0||u.tasks.some(e=>!e.canHandOff)||u.hasInconsistentCases,p=new Set([...u.tasks,...u.unfinishedWorkflows].map(e=>e.applicantId)),m=r.filter(e=>e.id!==n.id&&e.isActive&&!e.personnelReviewRequired&&!p.has(e.id)),h=(e,t)=>`<details><summary>${e}（${t.length}）</summary>${t.length?`<ul>${t.map(e=>`<li>${s(e.label)}</li>`).join(``)}</ul>`:`<p>無相關引用。</p>`}</details>`;l.innerHTML=`<h4>停用與交接：${s(u.displayName)}</h4>
      <p>先確認本次影響，再指定接手人及填寫原因。資料若在盤點後變更，必須重新盤點。</p>
      <p>本次交接會承接未結案案件保存的主管職責，退回重送也會交由接手人；原指派與交接原因仍保留於簽核歷程。</p>
      <details ${u.tasks.length?`open`:``}><summary>待處理及尚未輪到的工作（${u.tasks.length}）</summary>${u.tasks.length?`<ul>${u.tasks.map(e=>`<li>${s(e.requestNo)} · 第 ${e.round} 輪 · ${s(e.stepName)} · ${e.status===`Pending`?`待處理`:`尚未輪到`}${e.canHandOff?``:`（案件狀態不一致，需先處理）`}</li>`).join(``)}</ul>`:`<p>沒有未完成工作。</p>`}</details>
      ${h(`直屬部屬`,u.directReports)}${h(`部門主管引用`,u.departments)}
      ${h(`尚未結案案件的原指派`,u.unfinishedWorkflows)}${h(`正式流程中的指定人員`,u.publishedWorkflows)}
      ${u.publishedWorkflows.length?`<p class="personnel-notice">正式流程仍指定此人。請先發布修正版或停用該流程，再重新盤點。</p>`:``}
      ${u.tasks.some(e=>!e.canHandOff)||u.hasInconsistentCases?`<p class="personnel-notice">部分未完成工作與案件狀態不一致，完成資料確認前不能停用。</p>`:``}
      <form id="personnel-offboarding-form">
        <div class="field"><label for="offboarding-successor">接手人${d?`（必選）`:`（目前無引用，可不選）`}</label>
        <select id="offboarding-successor" name="successorUserId" ${d?`required`:``}><option value="">請選擇</option>${m.map(e=>`<option value="${s(e.id)}">${s(e.employeeNumber??``)} ${s(e.displayName)} · ${s(e.organizationUnitName)}</option>`).join(``)}</select></div>
        <p>接手人須已啟用、資料已確認，且不能是受影響案件的申請人。主管交接不得形成循環關係。</p>
        <div class="field"><label for="offboarding-reason">停用／交接原因</label><textarea id="offboarding-reason" name="reason" rows="3" maxlength="500" required></textarea></div>
        <button class="button button-primary" type="submit" ${f?`disabled`:``}>${d?`交接並`:``}${u.isActive?`停用帳號`:`完成盤點交接`}</button>
        <button class="button button-quiet" type="button" data-offboarding-refresh>重新盤點</button>
        <p class="personnel-form-message" role="status"></p>
      </form>`,l.querySelector(`[data-offboarding-refresh]`).addEventListener(`click`,()=>t({editor:e,row:n,users:r,units:i,api:a,preview:o,escapeHtml:s,save:c})),l.querySelector(`form`).addEventListener(`submit`,async e=>{if(e.preventDefault(),f||!e.target.reportValidity())return;let t={successorUserId:e.target.elements.successorUserId.value||null,reason:e.target.elements.reason.value.trim(),previewHash:u.previewHash};t.reason?await c(e.target,async()=>{o?(n.isActive=!1,n.isOffboarded=!0,r.filter(e=>e.managerId===n.id).forEach(e=>{e.managerId=t.successorUserId}),i.filter(e=>e.managerId===n.id).forEach(e=>{e.managerId=t.successorUserId})):await a(`/api/admin/users/${n.id}/deactivate`,{method:`POST`,headers:{"Content-Type":`application/json`,"If-Match":`"${u.rowVersion}"`},body:JSON.stringify(t)})}):e.target.querySelector(`[role="status"]`).textContent=`請填寫停用／交接原因。`}),l.querySelector(`h4`).setAttribute(`tabindex`,`-1`),l.querySelector(`h4`).focus({preventScroll:!0}),l.scrollIntoView({block:`nearest`})}catch(e){l.isConnected&&(l.textContent=`盤點失敗：${e.message}。請重新開啟停用與交接。`)}}var n=[{id:`org-root`,code:`TLS-GM`,name:`總經理室`,parentId:null,managerId:null,managerName:null},{id:`org-demo`,code:`DEMO`,name:`示範部門`,parentId:`org-root`,managerId:null,managerName:null}],r=[{id:`person-a`,employeeNumber:`100001`,displayName:`示範同仁甲`,email:`a@example.com`,organizationUnitId:`org-demo`,organizationUnitName:`示範部門`,managerId:null,isActive:!1,mustChangePassword:!0,isHumanResources:!1},{id:`person-b`,employeeNumber:`100002`,displayName:`示範同仁乙`,email:`b@example.com`,organizationUnitId:`org-root`,organizationUnitName:`總經理室`,managerId:null,isActive:!0,mustChangePassword:!1,isSystemAdministrator:!0},{id:`person-c`,employeeNumber:`99008`,displayName:`待確認示範人員`,email:`c@example.com`,organizationUnitId:`org-demo`,organizationUnitName:`示範部門`,managerId:null,isActive:!1,mustChangePassword:!0,personnelReviewRequired:!0}];async function i({root:e,api:a,preview:o,toast:s,escapeHtml:c,renderError:l,currentUserId:u=null,initialMode:d=`people`,initialKeyword:f=``,initialScope:p=`all`}){let m=d,h=f,g=p,_=!1,v=()=>i({root:e,api:a,preview:o,toast:s,escapeHtml:c,renderError:l,currentUserId:u,initialMode:m,initialKeyword:h,initialScope:g});e.innerHTML=`<div class="loading-state">正在載入部門與人員…</div>`;let y=e.firstElementChild,ee=!1;try{let[i,l]=o?[n,r]:await Promise.all([a(`/api/admin/organization-units`),a(`/api/admin/users`)]);if(!y.isConnected)return;ee=!0;let d=e=>l.find(t=>t.id===e)?.displayName??`尚未設定`,f=e=>e.isOffboarded?`已停用並交接`:e.personnelReviewRequired?`資料待確認`:e.isActive?e.mustChangePassword?`首次登入待設定密碼`:`可登入`:`未啟用`;function p(){e.innerHTML=`
        <section class="panel personnel-intro">
          <h2>人員與組織管理</h2>
          <p>先確認人員與部門資料，再安排主管及啟用帳號。新帳號首次以員工編號及空白密碼登入，接著必須設定個人密碼。</p>
          ${o?`<p class="personnel-notice">介面預覽：使用示範資料，操作不會寫入公司資料庫。</p>`:``}
          <p class="personnel-summary">${l.length} 位人員 · ${i.length} 個組織 · ${l.filter(e=>e.personnelReviewRequired).length} 位資料待確認 · ${i.filter(e=>e.structureReviewRequired).length} 個組織歸屬待確認</p>
        </section>
        <section class="panel personnel-panel">
          <div class="personnel-toolbar">
            <div class="personnel-tabs" role="group" aria-label="設定類別">
              <button class="button ${m===`people`?`button-primary`:`button-quiet`}" data-personnel-tab="people">人員與直屬主管</button>
              <button class="button ${m===`units`?`button-primary`:`button-quiet`}" data-personnel-tab="units">部門與主管</button>
            </div>
            <div class="personnel-actions"><button class="button button-primary" id="personnel-new">${m===`people`?`新增人員`:`新增部門`}</button><button class="text-button" id="personnel-reload">重新載入</button></div>
          </div>
          <div class="personnel-filters">
            <div class="field"><label for="personnel-search">搜尋姓名、編號、Email 或部門</label><input id="personnel-search" type="search" value="${c(h)}" placeholder="輸入關鍵字"></div>
            <div class="field"><label for="personnel-scope">資料狀態</label><select id="personnel-scope"><option value="all">全部${m===`people`?`人員`:`組織`}</option><option value="review">資料待確認</option>${m===`people`?`<option value="missing">未設定直屬主管</option><option value="disabled">未啟用</option><option value="password">待設定密碼</option>`:``}</select></div>
          </div>
          <p id="personnel-result-count" aria-live="polite"></p>
          <div id="personnel-table" class="personnel-table-scroll"></div>
          <div id="personnel-editor" aria-live="polite"></div>
        </section>`,e.querySelectorAll(`[data-personnel-tab]`).forEach(e=>e.addEventListener(`click`,()=>{_||(m=e.dataset.personnelTab,g=`all`,p())})),e.querySelector(`#personnel-reload`).addEventListener(`click`,()=>{_||v()}),e.querySelector(`#personnel-new`).addEventListener(`click`,()=>te(null,m===`units`)),e.querySelector(`#personnel-search`).addEventListener(`input`,e=>{h=e.target.value,b()});let t=e.querySelector(`#personnel-scope`);t&&(t.value=g,t.addEventListener(`change`,()=>{g=t.value,b()})),b()}function b(){let t=h.trim().toLocaleLowerCase(),n=(m===`people`?l:i).filter(e=>[e.displayName,e.employeeNumber,e.email,e.organizationUnitName,e.name,e.code].some(e=>String(e??``).toLocaleLowerCase().includes(t))&&(g===`all`||g===`missing`&&!e.managerId||g===`review`&&(m===`people`?e.personnelReviewRequired:e.structureReviewRequired)||g===`disabled`&&!e.isActive||g===`password`&&e.mustChangePassword));e.querySelector(`#personnel-result-count`).textContent=`顯示 ${n.length} / ${m===`people`?l.length:i.length} 筆`,e.querySelector(`#personnel-table`).innerHTML=`<table class="personnel-table"><thead><tr>${(m===`people`?[`員工編號／姓名`,`部門／Email`,`直屬主管`,`資料狀態`,`操作`]:[`部門`,`上層組織`,`部門主管`,`資料狀態`,`操作`]).map(e=>`<th scope="col">${e}</th>`).join(``)}</tr></thead><tbody>${n.map(e=>m===`people`?`
      <tr><td>${c(e.employeeNumber??`未建編號`)}<br><strong>${c(e.displayName)}</strong></td><td>${c(e.organizationUnitName)}<br><small>${c(e.email)}</small></td><td>${c(d(e.managerId))}</td><td>${c(f(e))}${e.isHumanResources?` · HR 出勤管理`:``}</td><td><button class="text-button" data-edit-person="${c(e.id)}">編輯人員</button></td></tr>`:`
        <tr><td><strong>${c(e.name)}</strong><br><small>${c(e.code)}</small></td><td>${c(i.find(t=>t.id===e.parentId)?.name??`未設定／最上層`)}</td><td>${c(d(e.managerId))}</td><td>${e.structureReviewRequired?`行政歸屬待確認`:`已建立`}</td><td><button class="text-button" data-edit-unit="${c(e.id)}">編輯部門</button></td></tr>`).join(``)}</tbody></table>${n.length?``:`<p class="personnel-empty">沒有符合條件的資料，請調整搜尋或篩選。</p>`}`,e.querySelectorAll(`[data-edit-person]`).forEach(e=>e.addEventListener(`click`,()=>te(l.find(t=>t.id===e.dataset.editPerson),!1))),e.querySelectorAll(`[data-edit-unit]`).forEach(e=>e.addEventListener(`click`,()=>te(i.find(t=>t.id===e.dataset.editUnit),!0)))}function te(n,r){if(_){s(`正在儲存，請稍候`);return}let d=!n;n??=r?{code:``,name:``,parentId:null,managerId:null,structureReviewRequired:!1}:{employeeNumber:``,displayName:``,email:``,organizationUnitId:i[0]?.id??``,personnelReviewRequired:!1,isActive:!1};let p=e.querySelector(`#personnel-editor`);delete p.dataset.stale;let m=l.filter(e=>(r||e.id!==n.id)&&!e.personnelReviewRequired&&!e.isOffboarded&&(e.isActive||!e.entraObjectId)),h=n.managerId&&!m.some(e=>e.id===n.managerId);p.innerHTML=`
        <div class="personnel-editor"><div class="personnel-editor-heading"><h3 tabindex="-1">${d?r?`新增部門`:`新增人員`:c(r?n.name:n.displayName)}</h3><button class="text-button" type="button" id="personnel-cancel">關閉編輯</button></div>
          ${d?``:`<p>基本資料、主管與帳號分開儲存，請依序完成；每次儲存後會載入最新資料。</p>`}
          ${ne(n,r,d)}
          ${d?``:`<form id="personnel-manager-form" class="personnel-section"><h4>${r?`部門主管`:`直屬主管`}</h4><div class="field"><label for="personnel-manager">選擇主管</label><select id="personnel-manager" name="managerId"><option value="">尚未設定</option>${h?`<option value="${c(n.managerId)}" selected disabled>目前主管不可再指派，請改選或清除</option>`:``}${m.map(e=>`<option value="${c(e.id)}" ${e.id===n.managerId?`selected`:``}>${c(e.employeeNumber??``)} ${c(e.displayName)} · ${c(e.organizationUnitName)}</option>`).join(``)}</select></div>
          <p>清除選擇會移除主管設定。主管資料需已確認；未啟用的人員也可先安排。</p><button class="button button-primary" type="submit">儲存主管</button><p class="personnel-form-message" role="status"></p></form>`}
          ${!r&&!d?`<div class="personnel-identity"><h4>本機登入</h4><p>${c(f(n))}${n.isSystemAdministrator?` · 系統管理員`:``}</p>${n.personnelReviewRequired?`<p>人員資料待確認，確認前不能啟用。</p>`:``}${!n.personnelReviewRequired||n.isActive?`<button class="button button-quiet" id="personnel-toggle-status" ${n.id===u?`disabled`:``}>${n.isActive?`停用帳號`:`啟用帳號`}</button>`:``}${!n.personnelReviewRequired&&n.isActive&&!n.mustChangePassword?`<button class="button button-quiet" id="personnel-reset-password">重設為首次登入</button>`:``}<p role="status"></p></div>`:``}
          ${!r&&!d?`<form id="personnel-hr-role-form" class="personnel-section"><h4>HR 出勤管理權限</h4><label class="personnel-inline-check"><input type="checkbox" name="isHumanResources" ${n.isHumanResources?`checked`:``} ${!n.isHumanResources&&(!n.isActive||n.isOffboarded||n.personnelReviewRequired||n.mustChangePassword)?`disabled`:``}>可管理班別、排班及出勤異常</label><p>不會取得人員、流程或系統設定權限。授權後該同仁須重新登入；撤權會立即使舊登入失效。</p><div class="field"><label for="personnel-hr-reason">變更原因</label><input id="personnel-hr-reason" name="changeReason" maxlength="500" required></div><button class="button button-quiet" type="submit">儲存 HR 權限</button><p role="status"></p></form>`:``}
        </div>`,r||d||n.isActive||n.id===u||(p.querySelector(`.personnel-identity`).insertAdjacentHTML(`beforeend`,`<button class="button button-quiet" id="personnel-offboarding-open" type="button">盤點交接</button>`),p.querySelector(`#personnel-offboarding-open`).addEventListener(`click`,()=>t({editor:p,row:n,users:l,units:i,api:a,preview:o,escapeHtml:c,save:C}))),p.querySelector(`h3`).focus({preventScroll:!0}),p.scrollIntoView({block:`nearest`}),p.querySelector(`#personnel-cancel`).addEventListener(`click`,()=>{p.innerHTML=``,e.querySelector(`#personnel-new`).focus()}),x(p,n,r,d),p.querySelector(`#personnel-manager-form`)?.addEventListener(`submit`,async e=>{e.preventDefault();let t=e.target.elements.managerId.value||null;await C(e.target,async()=>{o?n.managerId=t:await a(`/api/admin/${r?`organization-units`:`users`}/${n.id}/manager`,S(n,{managerId:t}))})}),p.querySelector(`#personnel-toggle-status`)?.addEventListener(`click`,async e=>{n.isActive?await t({editor:p,row:n,users:l,units:i,api:a,preview:o,escapeHtml:c,save:C}):await C(e.target.parentElement,async()=>{o?(n.isActive=!0,n.isOffboarded=!1):await a(`/api/admin/users/${n.id}/status`,S(n,{isActive:!n.isActive}))})}),p.querySelector(`#personnel-reset-password`)?.addEventListener(`click`,async e=>{await C(e.target.parentElement,async()=>{o?n.mustChangePassword=!0:await a(`/api/admin/users/${n.id}/reset-password`,S(n,{},`POST`))})}),p.querySelector(`#personnel-hr-role-form`)?.addEventListener(`submit`,async e=>{e.preventDefault();let t=e.currentTarget,r=t.elements.isHumanResources.checked;await C(t,async()=>{o?n.isHumanResources=r:await a(`/api/admin/users/${n.id}/human-resources-role`,S(n,{isHumanResources:r,changeReason:t.elements.changeReason.value.trim()}))})})}function ne(e,t,n){let r=(e,t,n,r,i=``)=>`<div class="field"><label for="profile-${e}">${t}</label><input id="profile-${e}" name="${e}" value="${c(n??``)}" maxlength="${r}" ${i}></div>`,a=e.personnelReviewRequired&&!e.isActive&&!e.isSystemAdministrator&&!e.entraObjectId&&e.mustChangePassword,o=i.filter(t=>{let n=t,r=new Set;for(;n;){if(n.id===e.id||r.has(n.id))return!1;if(r.add(n.id),!n.parentId)return!0;n=i.find(e=>e.id===n.parentId)}return!1}),s=t?e.structureReviewRequired:e.personnelReviewRequired;return`<form id="personnel-profile-form"><h4>基本資料</h4><div class="personnel-profile-grid">${t?`
        ${r(`code`,`部門代碼`,e.code,30,`required`)}
        ${r(`name`,`部門名稱`,e.name,100,`required`)}
        <div class="field full"><label for="profile-parentId">上層組織</label><select id="profile-parentId" name="parentId"><option value="">最上層組織</option>${e.parentId&&!o.some(t=>t.id===e.parentId)?`<option value="${c(e.parentId)}" selected disabled>原上層組織不可使用，請改選</option>`:``}${o.map(t=>`<option value="${c(t.id)}" ${t.id===e.parentId?`selected`:``}>${c(t.code)} · ${c(t.name)}</option>`).join(``)}</select><small>不提供自己或下層部門，避免形成循環。</small></div>`:`
        ${r(`employeeNumber`,`員工編號`,e.employeeNumber,30,`required ${!n&&!a?`readonly`:``}`)}
        ${r(`displayName`,`姓名`,e.displayName,100,`required autocomplete="name"`)}
        <div class="field"><label for="profile-organizationUnitId">所屬部門</label><select id="profile-organizationUnitId" name="organizationUnitId" required><option value="">請選擇部門</option>${i.map(t=>`<option value="${c(t.id)}" ${t.id===e.organizationUnitId?`selected`:``}>${c(t.code)} · ${c(t.name)}${t.structureReviewRequired?`（歸屬待確認）`:``}</option>`).join(``)}</select></div>
        ${r(`email`,`Email`,e.email,256,`required type="email" autocomplete="email"`)}
        ${r(`extension`,`分機`,e.extension,30,`type="text"`)}
        ${r(`workLocation`,`工作地點`,e.workLocation,100)}
        <p class="full personnel-hint">${n?`新帳號先保持停用，新增後再設定主管及啟用。`:a?`此人員尚待確認；若更正員工編號，請填寫審核說明。`:`員工編號是登入識別，不隨一般基本資料編輯變更。`}</p>`}
        <fieldset class="personnel-review full"><legend>資料確認</legend>
          <label for="profile-reviewRequired"><input id="profile-reviewRequired" name="reviewRequired" type="checkbox" ${s?`checked`:``} ${!t&&e.id===u?`disabled`:``}>${t?`行政歸屬仍待確認`:`人員資料仍待確認`}</label>
          <p>${t?`確認上層組織及部門資料後，取消勾選並說明確認依據。`:`資料待確認者不能登入或簽核。取消勾選表示資料已確認，帳號啟用仍需另行操作。`}</p>
          ${n?``:`<div class="field"><label for="profile-reviewNote">審核說明（變更確認狀態或更正編號時必填）</label><textarea id="profile-reviewNote" name="reviewNote" rows="3" maxlength="500"></textarea></div>`}
        </fieldset></div>
        <div class="personnel-form-actions"><button class="button button-primary" type="submit">${n?t?`新增部門`:`新增停用帳號`:`儲存基本資料`}</button></div><p class="personnel-form-message" role="status"></p></form>`}function x(e,t,n,r){let s=e.querySelector(`#personnel-profile-form`),c=s.elements.reviewRequired,u=()=>{s.elements.reviewNote&&(s.elements.reviewNote.required=c.checked!==!!(n?t.structureReviewRequired:t.personnelReviewRequired)||!n&&s.elements.employeeNumber.value.trim()!==t.employeeNumber)};s.addEventListener(`input`,u),s.addEventListener(`submit`,async e=>{if(e.preventDefault(),u(),!s.reportValidity())return;let d=new FormData(s),f=e=>String(d.get(e)??``).trim(),p=n?{code:f(`code`),name:f(`name`),parentId:s.elements.parentId.value||null,managerId:t.managerId??null,structureReviewRequired:c.checked,reviewNote:f(`reviewNote`)||null}:{employeeNumber:f(`employeeNumber`),displayName:f(`displayName`),email:f(`email`),organizationUnitId:f(`organizationUnitId`),extension:f(`extension`)||null,workLocation:f(`workLocation`)||null,personnelReviewRequired:c.checked,reviewNote:f(`reviewNote`)||null};await C(s,async()=>{o?(Object.assign(t,p),r&&(t.id=`preview-${Date.now()}`,(n?i:l).push(t)),l.forEach(e=>{e.organizationUnitName=i.find(t=>t.id===e.organizationUnitId)?.name??``})):await a(n?`/api/admin/organization-units${r?``:`/${t.id}`}`:r?`/api/admin/users/local`:`/api/admin/users/${t.id}`,r?{method:`POST`,headers:{"Content-Type":`application/json`},body:JSON.stringify(p)}:S(t,p))})})}function S(e,t,n=`PUT`){return{method:n,headers:{"Content-Type":`application/json`,"If-Match":`"${e.rowVersion}"`},body:JSON.stringify(t)}}async function C(t,n){let r=e.querySelector(`#personnel-editor`);if(r.dataset.busy===`true`||r.dataset.stale===`true`)return;_=!0,r.dataset.busy=`true`;let i=[...r.querySelectorAll(`button, input, select, textarea`)].map(e=>[e,e.disabled]);i.forEach(([e])=>{e.disabled=!0});let a=t.querySelector(`[role="status"]`);a&&(a.textContent=`正在儲存…`);try{await n(),s(o?`預覽：設定已變更，未寫入資料庫`:`設定已儲存`),r.isConnected&&await v()}catch(e){a&&(a.textContent=e.message),[`concurrency_conflict`,`version_required`,`invalid_version`].includes(e.code)&&(r.dataset.stale=`true`,r.insertAdjacentHTML(`afterbegin`,`<div class="personnel-notice" role="alert"><p>資料已更新。請先複製需要保留的編輯內容，再載入最新資料。</p><button class="button button-quiet" type="button" data-personnel-latest>載入最新資料</button></div>`),r.querySelector(`[data-personnel-latest]`).addEventListener(`click`,v)),s(e.message,!0)}finally{_=!1,r.dataset.busy=`false`,i.forEach(([e,t])=>{e.disabled=t}),r.dataset.stale===`true`&&r.querySelectorAll(`button[type="submit"], #personnel-toggle-status, #personnel-reset-password`).forEach(e=>{e.disabled=!0})}}p()}catch(e){(ee||y.isConnected)&&l(e,v)}}var a=new Intl.DateTimeFormat(`en-CA`,{timeZone:`Asia/Taipei`,year:`numeric`,month:`2-digit`,day:`2-digit`});async function o({root:e,api:t,preview:n,toast:r,escapeHtml:i,renderError:a,openForm:f}){e.innerHTML=`<div class="loading-state">正在載入出勤紀錄…</div>`;let p=e.firstElementChild,m=l(new Date),h=u(m,-6),g;try{g=n?{fromDate:h,toDate:m,suggestedNextType:`ClockIn`,events:[{id:`preview-attendance-event`,type:`ClockIn`,occurredAtUtc:new Date().toISOString(),source:`Preview`,replayed:!1}]}:await t(`/api/attendance/me?fromDate=${encodeURIComponent(h)}&toDate=${encodeURIComponent(m)}`)}catch(s){p.isConnected&&a(s,()=>o({root:e,api:t,preview:n,toast:r,escapeHtml:i,renderError:a,openForm:f}));return}if(!p.isConnected)return;function _(l,u=h,p=m){let g=[...l.events??[]].sort((e,t)=>new Date(t.occurredAtUtc)-new Date(e.occurredAtUtc)),v=g[0];e.innerHTML=`
      <section class="panel attendance-hero">
        <div class="attendance-heading">
          <div><p class="eyebrow">ATTENDANCE / TODAY</p><h2>出勤與打卡</h2></div>
          <span class="attendance-time-note">時間以伺服器記錄，畫面顯示台北時間</span>
        </div>
        <div class="attendance-status" aria-live="polite">
          <span class="attendance-status-dot" aria-hidden="true"></span>
          <div><strong>${v?`最近紀錄：${s(v.type)}`:`目前沒有打卡紀錄`}</strong>
            <span>${v?i(c(v.occurredAtUtc)):`每次打卡都會留下新的紀錄`}</span></div>
        </div>
        <div class="attendance-punch-actions">
          <button class="button button-primary" type="button" data-punch="ClockIn" ${n?`disabled`:``}>上班打卡</button>
          <button class="button button-quiet" type="button" data-punch="ClockOut" ${n?`disabled`:``}>下班打卡</button>
        </div>
        <p class="attendance-policy-note">目前保存原始打卡事件；固定日班的上下班時間及工時判定依公司制度確認後啟用。</p>
        ${n?`<p class="attendance-preview-note">示範資料預覽：不會送出或保存打卡。</p>`:``}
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
            <div class="field"><label for="attendance-from">開始日期</label><input id="attendance-from" name="fromDate" type="date" value="${i(u)}" required></div>
            <div class="field"><label for="attendance-to">結束日期</label><input id="attendance-to" name="toDate" type="date" value="${i(p)}" required></div>
            <button class="button button-quiet" type="submit">查詢</button>
          </form>
        </div>
        <div class="attendance-table-scroll">
          <table class="attendance-table"><thead><tr><th scope="col">打卡時間（台北）</th><th scope="col">事件</th><th scope="col">來源</th></tr></thead>
          <tbody>${g.map(e=>`<tr><td>${i(c(e.occurredAtUtc))}</td><td><span class="attendance-type attendance-type-${i(e.type.toLowerCase())}">${i(s(e.type))}</span></td><td>${i(e.source)}</td></tr>`).join(``)}</tbody></table>
          ${g.length?``:`<p class="attendance-empty">此日期範圍沒有打卡紀錄。</p>`}
        </div>
      </section>`,e.querySelectorAll(`[data-punch]`).forEach(l=>l.addEventListener(`click`,async()=>{if(n||l.disabled)return;let u=[...e.querySelectorAll(`[data-punch]`)];u.forEach(e=>{e.disabled=!0});let d=e.querySelector(`.attendance-action-message`);try{let u=await t(`/api/attendance/punches`,{method:`POST`,headers:{"Content-Type":`application/json`,"Idempotency-Key":crypto.randomUUID()},body:JSON.stringify({type:l.dataset.punch})});d.textContent=`${s(u.type)}已記錄：${c(u.occurredAtUtc)}`,r(d.textContent),await o({root:e,api:t,preview:n,toast:r,escapeHtml:i,renderError:a,openForm:f})}catch(e){d.textContent=e.message,u.forEach(e=>{e.disabled=!1})}})),e.querySelectorAll(`[data-attendance-form]`).forEach(e=>e.addEventListener(`click`,()=>f(e.dataset.attendanceForm))),e.querySelector(`#attendance-filter-form`).addEventListener(`submit`,async r=>{r.preventDefault();let i=r.currentTarget,a=i.querySelector(`[type="submit"]`),o=i.elements.fromDate.value,s=i.elements.toDate.value;a.disabled=!0;try{_(n?{fromDate:o,toDate:s,suggestedNextType:l.suggestedNextType,events:l.events.filter(e=>d(e.occurredAtUtc,o,s))}:await t(`/api/attendance/me?fromDate=${encodeURIComponent(o)}&toDate=${encodeURIComponent(s)}`),o,s)}catch(t){e.querySelector(`.attendance-action-message`).textContent=t.message,a.disabled=!1}})}_(g)}function s(e){return e===`ClockOut`?`下班打卡`:`上班打卡`}function c(e){return new Intl.DateTimeFormat(`zh-TW`,{timeZone:`Asia/Taipei`,year:`numeric`,month:`2-digit`,day:`2-digit`,hour:`2-digit`,minute:`2-digit`,hour12:!1}).format(new Date(e))}function l(e){let t=Object.fromEntries(a.formatToParts(e).map(e=>[e.type,e.value]));return`${t.year}-${t.month}-${t.day}`}function u(e,t){let n=new Date(`${e}T00:00:00Z`);return n.setUTCDate(n.getUTCDate()+t),n.toISOString().slice(0,10)}function d(e,t,n){let r=l(new Date(e));return r>=t&&r<=n}var f=()=>new Intl.DateTimeFormat(`en-CA`,{timeZone:`Asia/Taipei`}).format(new Date),p=(e,t)=>{let n=new Date(`${e}T00:00:00Z`);return n.setUTCDate(n.getUTCDate()+t),n.toISOString().slice(0,10)};async function m({root:e,api:t,preview:n,toast:r,escapeHtml:i,renderError:a}){let o=f(),s=p(o,-30),c=o,l=``;e.innerHTML=`
    <section class="panel attendance-admin-intro">
      <div><p class="eyebrow">HR / ATTENDANCE</p><h2>出勤異常</h2>
        <p>公司採固定日班，這裡集中檢視已有打卡紀錄但上下班未配對的日期。</p></div>
      ${n?`<p class="personnel-notice">介面預覽：使用示範資料，操作不會寫入資料庫。</p>`:``}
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
    </section>`;let u=e.firstElementChild;e.querySelector(`[data-attendance-admin-reload]`).addEventListener(`click`,d),await d();async function d(){let o=e.querySelector(`#attendance-admin-content`);if(o){o.innerHTML=`<div class="loading-state">正在載入出勤異常…</div>`;try{let e=n?[{employeeNumber:`100001`,employeeName:`示範同仁甲`,departmentName:`示範部門`,date:c,clockInCount:1,clockOutCount:0,issue:`缺少下班打卡`,firstEventAtTaipei:`${c} 09:02`,lastEventAtTaipei:`${c} 09:02`,sources:`Web`}]:await t(`/api/hr/attendance/exceptions?fromDate=${s}&toDate=${c}&keyword=${encodeURIComponent(l)}`);if(!u.isConnected||!o.isConnected)return;o.innerHTML=`
        <form id="attendance-exception-filter" class="attendance-admin-filter">
          <div class="field"><label for="attendance-exception-from">開始日期</label><input id="attendance-exception-from" name="fromDate" type="date" value="${i(s)}" required></div>
          <div class="field"><label for="attendance-exception-to">結束日期</label><input id="attendance-exception-to" name="toDate" type="date" value="${i(c)}" required></div>
          <div class="field"><label for="attendance-exception-keyword">員工／部門</label><input id="attendance-exception-keyword" name="keyword" maxlength="100" value="${i(l)}" placeholder="姓名、員工編號或部門"></div>
          <button class="button button-primary" type="submit">查詢</button>
        </form>
        <div class="attendance-admin-export-actions attendance-exception-export-actions">
          <button class="button button-quiet" type="button" data-exception-export ${n?`disabled`:``}>匯出異常</button>
          <button class="button button-primary" type="button" data-punch-export ${n?`disabled`:``}>匯出打卡明細</button>
          <span class="attendance-exception-count">${e.length?`共 ${e.length} 筆`:`目前沒有符合條件的異常`}</span>
        </div>
        <div class="attendance-admin-table-scroll"><table class="attendance-admin-table"><thead><tr><th>日期</th><th>員工</th><th>部門</th><th>異常</th><th>上班／下班筆數</th><th>打卡時間（台北）</th><th>來源</th></tr></thead>
          <tbody>${e.map(e=>`<tr><td>${i(e.date)}</td><td><strong>${i(e.employeeNumber)} · ${i(e.employeeName)}</strong></td><td>${i(e.departmentName)}</td><td><span class="attendance-exception-badge">${i(e.issue)}</span></td><td>${e.clockInCount}／${e.clockOutCount}</td><td>${i(e.firstEventAtTaipei)}${e.firstEventAtTaipei===e.lastEventAtTaipei?``:` – ${i(e.lastEventAtTaipei)}`}</td><td>${i(e.sources)}</td></tr>`).join(``)}</tbody>
        </table>${e.length?``:`<p class="attendance-admin-empty">此日期範圍沒有未配對的打卡紀錄。</p>`}</div>`,o.querySelector(`#attendance-exception-filter`).addEventListener(`submit`,async e=>{e.preventDefault();let t=e.currentTarget;t.elements.toDate.value<t.elements.fromDate.value?r(`結束日期不可早於開始日期。`,!0):(s=t.elements.fromDate.value,c=t.elements.toDate.value,l=t.elements.keyword.value.trim(),await d())}),o.querySelector(`[data-exception-export]`).addEventListener(`click`,()=>{n||window.location.assign(`/api/hr/attendance/exceptions/export?fromDate=${s}&toDate=${c}&keyword=${encodeURIComponent(l)}`)}),o.querySelector(`[data-punch-export]`).addEventListener(`click`,()=>{n||window.location.assign(`/api/hr/attendance/punches/export?fromDate=${s}&toDate=${c}&keyword=${encodeURIComponent(l)}`)})}catch(e){o.isConnected&&a(e,d)}}}}function h({root:e,api:t,preview:n,escapeHtml:r,toast:i}){let a,o=!1,s=0,c=()=>e.isConnected,l={deadlineDays:3,useWorkingDays:!1,workingDays:[1,2,3,4,5],dateOverrides:[],remindersEnabled:!1,reminderIntervalHours:24},u=[`週日`,`週一`,`週二`,`週三`,`週四`,`週五`,`週六`];async function d(){if(o||!c())return!1;let i=++s;e.innerHTML=`<p role="status">正在讀取簽核期限設定…</p>`;try{let e=n?structuredClone(l):await t(`/api/admin/approval-timing`);return!c()||i!==s?!1:(a=e,p(),!0)}catch(t){return!c()||i!==s||(e.innerHTML=`<p role="alert">讀取失敗：${r(t.message)}</p><button type="button" class="button button-quiet" data-timing-reload>重新讀取</button>`,e.querySelector(`[data-timing-reload]`).addEventListener(`click`,d)),!1}}function f(e={}){return`<div class="timing-date-row" data-timing-date>
      <label class="field">日期<input name="date" aria-label="例外日期" type="date" required value="${r(e.date??``)}"></label>
      <label class="field">當日類型<select name="isWorkingDay" aria-label="例外日期類型"><option value="false" ${e.isWorkingDay?``:`selected`}>休假日</option><option value="true" ${e.isWorkingDay?`selected`:``}>工作日</option></select></label>
      <label class="field">說明<input name="reason" aria-label="例外日期說明" required maxlength="100" value="${r(e.reason??``)}" placeholder="例如：公司休假或補班"></label>
      <button class="button button-quiet" type="button" data-remove-date>移除此日期</button></div>`}function p(){e.innerHTML=`<header class="ops-heading"><h2>簽核期限與工作日</h2>
      <p>每一關輪到簽核人時才開始計時。新設定只適用於之後首次送出的案件；既有案件及退回重送沿用首次送出的規則。</p>
      <p>轉簽及人員交接保留原期限，退回重送重新起算。日期與時間以台北時區計算。</p>
      ${n?`<p class="ops-notice">示範模式：不會修改正式設定。</p>`:``}</header>
      <form id="approval-timing-form">
        <section class="timing-section"><h3>每關處理期限</h3><div class="timing-grid">
          <div class="field"><label for="timing-days">期限天數</label><input id="timing-days" name="deadlineDays" type="number" min="1" max="365" step="1" required value="${a.deadlineDays}"></div>
          <div class="field"><label for="timing-mode">計算方式</label><select id="timing-mode" name="useWorkingDays"><option value="false" ${a.useWorkingDays?``:`selected`}>日曆日</option><option value="true" ${a.useWorkingDays?`selected`:``}>工作日</option></select></div>
        </div><p class="ops-hint">日曆日以每 24 小時計算。工作日不計啟用當天，依以下日曆向後數滿指定天數，到期時刻與啟用時刻相同。</p></section>
        <section class="timing-section"><h3>工作日日曆</h3><p>工作日模式會略過休假日。這份日曆只用於簽核期限，不影響請假時數。</p>
          <fieldset class="timing-weekdays"><legend>每週工作日（至少一天）</legend>${u.map((e,t)=>`<label><input type="checkbox" name="workingDays" value="${t}" ${a.workingDays.includes(t)?`checked`:``}>${e}</label>`).join(``)}</fieldset>
          <h4>例外日期</h4><p class="ops-hint">個別日期優先於每週設定。不會自動載入國定假日；日曆日模式不使用這些例外。</p>
          <div data-timing-dates>${a.dateOverrides.map(f).join(``)}</div>
          <p data-no-dates ${a.dateOverrides.length?`hidden`:``}>目前沒有例外日期。</p>
          <button class="button button-quiet" type="button" data-add-date>新增例外日期</button>
        </section>
        <section class="timing-section"><h3>逾期催簽設定</h3><p>逾期後建立第一封催簽，之後依間隔提醒；已有等待寄出的催簽時不再堆積。關卡結束或轉簽後，尚未寄出的舊催簽會停止。</p>
          ${a.emailDeliveryEnabled?``:`<p class="ops-notice">目前 Email 寄送關閉：催簽會進入通知佇列，啟用 Email 寄送後才會寄出。</p>`}
          <label class="timing-check"><input type="checkbox" name="remindersEnabled" ${a.remindersEnabled?`checked`:``}>自動催簽</label>
          <div class="field"><label for="timing-reminder-hours">催簽間隔（小時）</label><input id="timing-reminder-hours" name="reminderIntervalHours" type="number" min="1" max="720" step="1" required value="${a.reminderIntervalHours}"></div>
          <label class="timing-check"><input type="checkbox" name="escalationsEnabled" ${a.escalationsEnabled?`checked`:``}>逾期升級通知</label>
          <p class="ops-hint">需先啟用催簽。逾期達一個催簽間隔後通知目前簽核人的直屬主管一次；無有效主管時改通知有效管理員，排除簽核人本人及申請人。只提供案件編號、關卡與期限，不授予案件閱讀或簽核權限。</p>
        </section>
        <section class="timing-section"><h3>儲存設定</h3><div class="field"><label for="timing-change-reason">變更原因</label><textarea id="timing-change-reason" name="changeReason" rows="3" maxlength="500" required></textarea></div>
          <p role="status" class="timing-message" aria-live="polite"></p>
          <div class="timing-actions"><button class="button button-primary" type="submit">儲存期限設定</button><button class="button button-quiet" type="button" data-timing-reload>重新載入設定</button></div>
        </section>
      </form>`;let r=e.querySelector(`form`),s=()=>{e.querySelector(`[data-no-dates]`).hidden=!!r.querySelector(`[data-timing-date]`)},l=()=>r.querySelectorAll(`[data-remove-date]`).forEach(e=>{e.onclick=()=>{e.closest(`[data-timing-date]`).remove(),s()}});l(),e.querySelector(`[data-add-date]`).addEventListener(`click`,()=>{if(r.querySelectorAll(`[data-timing-date]`).length>=1e3){i(`例外日期最多 1,000 筆。`,!0);return}let t=e.querySelector(`[data-timing-dates]`);t.insertAdjacentHTML(`beforeend`,f()),l(),s(),t.lastElementChild.querySelector(`input`).focus()}),e.querySelector(`[data-timing-reload]`).addEventListener(`click`,d),r.addEventListener(`submit`,async i=>{if(i.preventDefault(),o||!c()||!r.reportValidity()||r.dataset.stale===`true`)return;let s=r.elements,l={deadlineDays:Number(s.deadlineDays.value),useWorkingDays:s.useWorkingDays.value===`true`,workingDays:[...r.querySelectorAll(`[name="workingDays"]:checked`)].map(e=>Number(e.value)),dateOverrides:[...r.querySelectorAll(`[data-timing-date]`)].map(e=>({date:e.querySelector(`[name="date"]`).value,isWorkingDay:e.querySelector(`[name="isWorkingDay"]`).value===`true`,reason:e.querySelector(`[name="reason"]`).value.trim()})),remindersEnabled:s.remindersEnabled.checked,reminderIntervalHours:Number(s.reminderIntervalHours.value),escalationsEnabled:s.escalationsEnabled.checked,changeReason:s.changeReason.value.trim()},u=r.querySelector(`[role="status"]`);if(l.escalationsEnabled&&!l.remindersEnabled){u.textContent=`啟用升級通知前須先啟用催簽。`;return}if(!l.workingDays.length){u.textContent=`每週工作日至少勾選一天。`;return}if(!l.changeReason||l.dateOverrides.some(e=>!e.reason)){u.textContent=`請填寫變更原因及每個例外日期的說明。`;return}if(new Set(l.dateOverrides.map(e=>e.date)).size!==l.dateOverrides.length){u.textContent=`例外日期不可重複。`;return}o=!0;let d=[...r.querySelectorAll(`button, input, select, textarea`)];d.forEach(e=>{e.disabled=!0}),u.textContent=`正在儲存…`;try{let r=n?{...l}:await t(`/api/admin/approval-timing`,{method:`PUT`,headers:{"Content-Type":`application/json`,"If-Match":`"${a.rowVersion}"`},body:JSON.stringify(l)});if(!c())return;a=r,p(),e.querySelector(`[role="status"]`).textContent=n?`預覽：設定已模擬儲存。`:`設定已儲存，之後首次送出的案件會套用新規則。`}catch(e){if(!c())return;r.dataset.stale=`true`,u.textContent=`${e.message}。請先複製要保留的內容，再重新載入設定確認結果。`,d.forEach(e=>{e.disabled=!1}),r.querySelector(`[type="submit"]`).disabled=!0}finally{o=!1}})}return d(),{refresh:d,get busy(){return o}}}function g({root:e,api:t,preview:n,escapeHtml:r,toast:i}){let a=!1,o=0,s=1,c,l,u=()=>e.isConnected,d={Active:`生效中`,Scheduled:`尚未開始`,Expired:`已到期`,Cancelled:`已取消`};async function f(){if(a||!u())return;let i=++o;e.innerHTML=`<p role="status">正在讀取期間代理…</p>`;try{let e=n?[{items:[],page:1,pageSize:20,totalCount:0},[]]:await Promise.all([t(`/api/admin/scheduled-proxies?page=${s}`),t(`/api/admin/users`)]);if(!u()||i!==o)return;if([c,l]=e,s>1&&!c.items.length){s--,await f();return}p()}catch(t){if(!u()||i!==o)return;e.innerHTML=`<p role="alert">讀取失敗：${r(t.message)}</p><button type="button" class="button button-quiet" data-proxy-reload>重新讀取</button>`,e.querySelector(`[data-proxy-reload]`).onclick=f}}function p(){let t=`<option value="">請選擇人員</option>`+l.filter(e=>e.isActive&&!e.personnelReviewRequired&&!e.isOffboarded).map(e=>`<option value="${r(e.id)}">${r(e.employeeNumber??``)} ${r(e.displayName)}</option>`).join(``);e.innerHTML=`<header class="ops-heading"><h2>期間代理</h2><p>以台北日期計算，起始日與截止日均包含在內。只在關卡啟用時套用一層代理；既有待辦不自動轉移，代理到期或取消也不收回已交付工作。</p>
      <p>同一人的代理期間不可重疊，重疊期間不可形成代理循環。代理人是申請人或已失效時，保留原簽核人。原簽核人可檢視案件，只有當前指派人能簽核。</p>
      ${n?`<p class="ops-notice">示範模式：此處不建立代理設定。</p>`:``}</header>
      <section class="timing-section"><h3>新增期間代理</h3><form id="scheduled-proxy-form">
        <div class="timing-grid"><div class="field"><label for="proxy-principal">原簽核人</label><select id="proxy-principal" name="principalId" required>${t}</select></div>
          <div class="field"><label for="proxy-recipient">代理人</label><select id="proxy-recipient" name="proxyId" required>${t}</select></div>
          <div class="field"><label for="proxy-start">起始日（台北）</label><input type="date" id="proxy-start" name="startDate" required></div>
          <div class="field"><label for="proxy-end">截止日（含當日）</label><input type="date" id="proxy-end" name="endDate" required></div></div>
        <div class="field"><label for="proxy-reason">設定原因</label><textarea id="proxy-reason" name="reason" maxlength="500" rows="2" required></textarea></div>
        <div class="timing-actions"><button type="submit" class="button button-primary" ${n?`disabled`:``}>建立代理設定</button>
          <button type="button" class="button button-quiet" data-proxy-reload>重新載入</button></div></form></section>
      <p role="status" class="timing-message" aria-live="polite"></p>
      <section class="timing-section"><h3>代理紀錄</h3><p>共 ${c.totalCount} 筆。設定建立後保留紀錄；修改日期或人員時，先取消原設定再建立新設定。</p>
        <div class="ops-table-scroll" role="region" aria-label="期間代理紀錄" tabindex="0"><table class="ops-table"><thead><tr><th>原簽核人</th><th>代理人</th><th>台北日期</th><th>狀態與原因</th><th>操作</th></tr></thead><tbody>
          ${c.items.map(e=>`<tr><td>${r(e.principalName)}</td><td>${r(e.proxyName)}</td><td>${r(e.startDate)} 至 ${r(e.endDate)}</td>
            <td>${r(d[e.status]??e.status)}<br>${r(e.reason)}${e.cancellationReason?`<br>取消原因：${r(e.cancellationReason)}`:``}</td>
            <td>${e.status===`Active`||e.status===`Scheduled`?`<button type="button" class="button button-quiet" data-cancel-proxy="${r(e.id)}">取消設定</button>`:`—`}</td></tr>`).join(``)||`<tr><td colspan="5">目前沒有代理紀錄。</td></tr>`}
        </tbody></table></div><div class="timing-actions"><button type="button" class="button button-quiet" data-proxy-prev ${s===1?`disabled`:``}>上一頁</button>
          <span>第 ${s} / ${Math.max(1,Math.ceil(c.totalCount/c.pageSize))} 頁</span>
          <button type="button" class="button button-quiet" data-proxy-next ${s*c.pageSize>=c.totalCount?`disabled`:``}>下一頁</button></div>
        <div data-proxy-cancel-slot></div></section>`,e.querySelector(`[data-proxy-reload]`).onclick=f,e.querySelector(`[data-proxy-prev]`).onclick=()=>{!a&&s>1&&(s--,f())},e.querySelector(`[data-proxy-next]`).onclick=()=>{!a&&s*c.pageSize<c.totalCount&&(s++,f())},e.querySelector(`#scheduled-proxy-form`).onsubmit=t=>{t.preventDefault();let r=t.currentTarget;if(!r.reportValidity()||n||a||e.dataset.stale===`true`)return;let i=Object.fromEntries(new FormData(r));i.reason=i.reason.trim(),!i.reason||i.principalId===i.proxyId||i.startDate>i.endDate?e.querySelector(`[role="status"]`).textContent=`請選擇不同人員、有效日期範圍並填寫原因。`:m(`/api/admin/scheduled-proxies`,i)},e.querySelectorAll(`[data-cancel-proxy]`).forEach(t=>{t.onclick=()=>{if(a||e.dataset.stale===`true`)return;let n=c.items.find(e=>e.id===t.dataset.cancelProxy),i=e.querySelector(`[data-proxy-cancel-slot]`);i.innerHTML=`<form id="cancel-proxy-form" class="timing-section"><h4>取消 ${r(n.principalName)} → ${r(n.proxyName)} 的代理設定</h4>
        <p>已交付工作會繼續由目前指派人處理。</p><div class="field"><label for="proxy-cancel-reason">取消原因</label><textarea id="proxy-cancel-reason" name="reason" required maxlength="500" rows="2"></textarea></div>
        <button type="submit" class="button button-primary">確認取消代理設定</button></form>`,i.querySelector(`textarea`).focus(),i.querySelector(`form`).onsubmit=t=>{t.preventDefault();let r=t.currentTarget;!a&&e.dataset.stale!==`true`&&r.reportValidity()&&m(`/api/admin/scheduled-proxies/${n.id}/cancel`,{reason:r.elements.reason.value.trim()},n.rowVersion)}}}),delete e.dataset.stale}async function m(n,r,o){a=!0;let c=[...e.querySelectorAll(`button,input,select,textarea`)];c.forEach(e=>{e.disabled=!0}),e.querySelector(`[role="status"]`).textContent=`正在儲存…`;let l=!1;try{await t(n,{method:`POST`,headers:{"Content-Type":`application/json`,...o?{"If-Match":`"${o}"`}:{}},body:JSON.stringify(r)}),l=!0,i(`代理設定已儲存`)}catch(t){if(!u())return;e.dataset.stale=`true`,e.querySelector(`[role="status"]`).textContent=`${t.message}。已保留輸入；請重新載入確認結果後再操作。`,c.forEach(e=>{e.disabled=!1}),e.querySelectorAll(`[type="submit"],[data-cancel-proxy]`).forEach(e=>{e.disabled=!0})}finally{a=!1}l&&u()&&(s=1,await f())}return f(),{refresh:f,get busy(){return a}}}var _={email:{title:`Email 通知`,endpoint:`email-notifications`,action:`retry`,actionLabel:`重新排程通知`,statuses:[[`Pending`,`等待寄送`],[`Processing`,`寄送處理中`],[`Sent`,`已交付寄送服務`],[`Failed`,`寄送失敗`],[`Cancelled`,`已停止寄送`]]},scans:{title:`附件掃描`,endpoint:`attachment-scans`,action:`rescan`,actionLabel:`重新掃描附件`,statuses:[[`Pending`,`等待掃描`],[`Scanning`,`掃描中`],[`Clean`,`通過掃描`],[`Infected`,`已隔離`],[`Error`,`掃描失敗`]]},audit:{title:`稽核紀錄`,endpoint:`audit-logs`},timing:{title:`簽核期限`},proxies:{title:`期間代理`}},v={"ApprovalTimingSettings.Updated":`修改簽核期限設定`,"ScheduledApprovalProxy.Created":`建立期間代理`,"ScheduledApprovalProxy.Cancelled":`取消期間代理`,"ApprovalTask.ScheduledProxyEvaluated":`關卡期間代理判定`,"UserProfile.Created":`新增人員`,"UserProfile.Updated":`修改人員資料`,"UserProfile.ManagerChanged":`修改直屬主管`,"UserProfile.OrganizationChanged":`調整所屬部門`,"UserProfile.StatusChanged":`變更帳號狀態`,"UserProfile.Offboarded":`停用與交接`,"UserProfile.PasswordReset":`重設首次登入`,"UserProfile.IdentityBound":`綁定登入身分`,"OrganizationUnit.Created":`新增部門`,"OrganizationUnit.Updated":`修改部門資料`,"OrganizationUnit.ManagerChanged":`修改部門主管`,"EmailNotification.Retried":`重新排程通知`,"Attachment.RescanScheduled":`重新排程掃描`,"Request.Submitted":`送出申請`,"Request.DraftDeleted":`刪除未送出草稿`,"Request.Withdrawn":`撤回案件`,"ApprovalTask.Approve":`同意簽核`,"ApprovalTask.Return":`退回補件`,"ApprovalTask.Reject":`駁回申請`,"ApprovalTask.Delegate":`轉簽`,"WorkflowDefinition.Created":`新增簽核流程`,"WorkflowVersion.Created":`建立流程草稿`,"WorkflowVersion.Published":`發布流程版本`,"WorkflowDefinition.Disabled":`停用簽核流程`},y={UserProfile:`人員`,OrganizationUnit:`部門`,FormRequest:`申請案件`,ApprovalTask:`簽核工作`,Attachment:`附件`,EmailNotification:`Email 通知`,WorkflowDefinition:`簽核流程`,WorkflowVersion:`流程版本`,FormDefinition:`表單`,FormVersion:`表單版本`},ee=`[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}`;function b({root:e,api:t,preview:n,toast:r,escapeHtml:i,formatTaipei:a}){e.innerHTML=`<section class="ops-admin panel" aria-label="系統維運"></section>`;let o=e.firstElementChild,s=Object.fromEntries(Object.keys(_).map(e=>[e,{page:1,pageSize:20,filters:{}}])),c=n?te():null,l=`email`,u=0,d=!1,f=!1,p=[],m=null,b=()=>o.isConnected&&e.contains(o),x=e=>e?a(/[zZ]$|[+-]\d{2}:\d{2}$/.test(e)?e:`${e}Z`):`—`,S=(e,t,n=`text`,r=``)=>`<div class="field"><label for="ops-${e}">${t}</label>
    <input id="ops-${e}" name="${e}" type="${n}" ${r}></div>`,C=e=>l===`scans`?e.scanStatus:e.status,re=e=>_[l].statuses?.find(([t])=>t===e)?.[1]??e,ie=e=>l===`email`?[`Pending`,`Failed`].includes(e.status):l===`scans`&&[`Pending`,`Infected`,`Error`].includes(e.scanStatus),w=e=>`<span class="ops-state" data-tone="${[`Failed`,`Error`,`Infected`].includes(e)?`error`:[`Sent`,`Clean`].includes(e)?`success`:`pending`}">${i(re(e))}</span>`;function T(){u++;let e=_[l],a=`<nav class="ops-tabs" aria-label="維運清單">${Object.entries(_).map(([e,t])=>`<button class="button ${e===l?`button-primary`:`button-quiet`}" type="button" data-ops-mode="${e}" aria-pressed="${e===l}">${t.title}</button>`).join(``)}</nav>
      `;if(l===`timing`||l===`proxies`){o.innerHTML=a+`<div data-timing-surface></div>`,m=(l===`timing`?h:g)({root:o.querySelector(`[data-timing-surface]`),api:t,preview:n,escapeHtml:i,toast:r}),E();return}o.innerHTML=`${a}
      <header class="ops-heading"><h2>${e.title}</h2><p>${l===`email`?`查詢通知排程及寄送結果。重新排程後等待背景工作；寄送服務須已啟用，排程成功不代表完成寄送。`:l===`scans`?`查詢附件掃描結果。重新掃描期間仍依掃描狀態限制下載與送出。`:`查詢人員異動、發布與簽核操作。稽核紀錄僅供閱讀。`}</p>
        ${n?`<p class="ops-notice">示範資料預覽：本頁操作不會寄信、掃描檔案或寫入資料庫。</p>`:``}</header>
      <form class="ops-filters" id="ops-query-form">${l===`audit`?`${S(`eventType`,`事件名稱`,`text`,`maxlength="100" list="ops-event-names" placeholder="全部事件"`)}
          <datalist id="ops-event-names">${Object.entries(v).map(([e,t])=>`<option value="${e}">${t}</option>`).join(``)}</datalist>
          ${S(`entityType`,`目標類型`,`text`,`maxlength="100" list="ops-entity-names" placeholder="全部類型"`)}
          <datalist id="ops-entity-names">${Object.entries(y).map(([e,t])=>`<option value="${e}">${t}</option>`).join(``)}</datalist>
          ${S(`entityId`,`目標識別碼`,`text`,`maxlength="200"`)}
          ${S(`actorId`,`操作者 ID`,`text`,`pattern="${ee}" maxlength="36" aria-describedby="ops-actor-hint"`)}
          ${S(`from`,`開始時間（台北）`,`datetime-local`,`min="0001-01-01T00:00" max="9999-12-31T23:59"`)}${S(`to`,`結束時間（台北）`,`datetime-local`,`min="0001-01-01T00:00" max="9999-12-31T23:59"`)}`:`<div class="field"><label for="ops-status">狀態</label><select id="ops-status" name="status"><option value="">全部狀態</option>${e.statuses.map(([e,t])=>`<option value="${e}">${t}</option>`).join(``)}</select></div>`}
        <div class="field"><label for="ops-page-size">每頁筆數</label><select id="ops-page-size" name="pageSize">${[20,50,100].map(e=>`<option value="${e}">${e} 筆</option>`).join(``)}</select></div>
        <div class="ops-filter-actions"><button class="button button-primary" type="submit">查詢</button><button class="button button-quiet" type="button" data-ops-clear>清除條件</button></div>
      </form>${l===`audit`?`<p class="ops-hint" id="ops-actor-hint">事件名稱與目標類型使用完整名稱比對；可從紀錄明細選擇操作者。</p>`:``}
      <p class="ops-message" role="status" aria-live="polite"></p><div class="ops-results" aria-busy="false"></div><div class="ops-detail-slot"></div>`;let c=s[l];for(let[e,t]of Object.entries(c.filters))o.querySelector(`form`).elements[e].value=t;o.querySelector(`form`).elements.pageSize.value=c.pageSize,o.querySelector(`form`).addEventListener(`submit`,e=>{e.preventDefault(),D()}),o.querySelector(`[data-ops-clear]`).addEventListener(`click`,()=>{d||(s[l]={page:1,pageSize:20,filters:{}},T(),O())}),E()}function E(){o.querySelectorAll(`[data-ops-mode]`).forEach(e=>e.addEventListener(`click`,()=>{d||m?.busy||l===e.dataset.opsMode||(l=e.dataset.opsMode,T(),O())}))}async function D(){if(d||!b())return!1;let e=o.querySelector(`form`);if(!e.reportValidity())return!1;let t=Object.fromEntries([...new FormData(e)].map(([e,t])=>[e,String(t).trim()])),n=Number(t.pageSize);if(delete t.pageSize,l===`audit`&&t.from&&t.to&&t.from>t.to)return o.querySelector(`.ops-message`).textContent=`開始時間不可晚於結束時間。`,e.elements.to.focus(),!1;let r=s[l];return(JSON.stringify(r.filters)!==JSON.stringify(t)||r.pageSize!==n)&&(r.page=1),r.filters=t,r.pageSize=n,O()}async function O(){if(!b()||l===`timing`||l===`proxies`)return!1;let e=++u,r=l,i=s[l],a=_[l],d=o.querySelector(`.ops-results`);o.querySelector(`.ops-detail-slot`).innerHTML=``,o.querySelector(`.ops-message`).textContent=`正在讀取清單…`,d.setAttribute(`aria-busy`,`true`),d.innerHTML=`<div class="loading-state"><div class="loading-line" aria-label="載入中"></div></div>`;let m=new URLSearchParams({page:i.page,pageSize:i.pageSize});try{for(let[e,t]of Object.entries(i.filters))t&&(e===`from`||e===`to`?m.set(`${e}Utc`,new Date(`${t}+08:00`).toISOString()):m.set(e,t));let s=n?ne(c[l],l,i):await t(`/api/admin/${a.endpoint}?${m}`);if(!b()||e!==u||l!==r)return!1;let d=Math.max(1,Math.ceil(s.totalCount/i.pageSize));return i.page>d?(i.page=d,O()):(p=s.items,f=!1,o.querySelector(`.ops-message`).textContent=`共 ${s.totalCount} 筆；第 ${i.page} / ${d} 頁。時間均為台北時間。`,ae(s,d),!0)}catch(t){return!b()||e!==u||(p=[],f=!0,o.querySelector(`.ops-message`).textContent=`讀取失敗：${t.message}`,d.innerHTML=`<div class="empty-state"><strong>目前無法讀取清單</strong><p>查詢條件已保留，請重新讀取。</p><button class="button button-quiet" type="button" data-ops-reload>重新讀取</button></div>`,d.querySelector(`[data-ops-reload]`).addEventListener(`click`,O)),!1}finally{b()&&e===u&&d.setAttribute(`aria-busy`,`false`)}}function ae(e,t){let n=s[l],r=l===`email`?[`主旨／收件者`,`寄送狀態`,`嘗試次數`,`下次排程／建立時間`,`操作`]:l===`scans`?[`檔案`,`掃描狀態`,`嘗試次數`,`下次掃描／建立時間`,`操作`]:[`時間`,`操作者`,`事件`,`目標`,`操作`],a=e=>l===`audit`?`<td>${i(x(e.createdAtUtc))}</td><td>${i(e.actorDisplayName??(e.actorId?`未命名人員`:`系統／未記錄人員`))}</td>
         <td><strong>${i(v[e.eventType]??e.eventType)}</strong><small>${i(e.eventType)}</small></td>
         <td>${i(y[e.entityType]??e.entityType)}<small>${i(e.entityId)}</small></td>`:`<td><strong>${i(l===`email`?e.subject:e.fileName)}</strong><small>${i(l===`email`?e.recipientEmail:`${new Intl.NumberFormat(`zh-TW`).format(e.size)} 位元組`)}</small></td>
         <td>${w(C(e))}</td><td>${l===`email`?e.attemptCount:e.scanAttemptCount}</td>
         <td>${i([`Pending`,`Failed`,`Error`,`Infected`].includes(C(e))?x(l===`email`?e.nextAttemptAtUtc:e.nextScanAtUtc):`—`)}<small>建立：${i(x(e.createdAtUtc))}</small></td>`,c=e.totalCount?(n.page-1)*n.pageSize+1:0;o.querySelector(`.ops-results`).innerHTML=`${p.length?`<div class="ops-table-scroll" role="region" aria-label="${_[l].title}清單" tabindex="0"><table class="ops-table"><thead><tr>${r.map(e=>`<th scope="col">${e}</th>`).join(``)}</tr></thead><tbody>${p.map(e=>`<tr>${a(e)}<td><button class="text-button" type="button" data-open-row="${i(e.id)}" aria-expanded="false" aria-controls="ops-record-detail">查看明細</button></td></tr>`).join(``)}</tbody></table></div>`:`<div class="empty-state" tabindex="-1"><strong>沒有符合條件的紀錄</strong><p>可調整查詢條件，或稍後重新整理。</p></div>`}
      <nav class="ops-pagination" aria-label="清單分頁"><span>顯示 ${c}–${c?c+p.length-1:0} / ${e.totalCount} 筆</span><div>
        <button class="button button-quiet" type="button" data-ops-page="${n.page-1}" ${n.page<=1?`disabled`:``}>上一頁</button>
        <span>第 ${n.page} / ${t} 頁</span><button class="button button-quiet" type="button" data-ops-page="${n.page+1}" ${n.page>=t?`disabled`:``}>下一頁</button></div></nav>`,o.querySelectorAll(`[data-open-row]`).forEach(e=>e.addEventListener(`click`,()=>{d||k(p.find(t=>t.id===e.dataset.openRow))})),o.querySelectorAll(`[data-ops-page]`).forEach(e=>e.addEventListener(`click`,async()=>{d||(n.page=Number(e.dataset.opsPage),await O()&&o.querySelector(`.ops-table-scroll, .empty-state`)?.focus({preventScroll:!0}))}))}function k(e){if(!e)return;o.querySelectorAll(`[data-open-row]`).forEach(t=>t.setAttribute(`aria-expanded`,String(t.dataset.openRow===e.id)));let t=(e,t)=>`<div><dt>${e}</dt><dd>${i(t??`—`)}</dd></div>`,n=l===`audit`,r=t(`紀錄識別碼`,e.id)+t(`建立時間`,x(e.createdAtUtc)),a=e.payloadJson;if(n)try{a=JSON.stringify(JSON.parse(a),null,2)}catch{}let s=n?`${t(`操作者`,e.actorDisplayName)}${t(`操作者 ID`,e.actorId)}
      ${t(`事件`,e.eventType)}${t(`目標類型`,e.entityType)}${t(`目標識別碼`,e.entityId)}${t(`來源 IP`,e.ipAddress)}`:l===`email`?`${t(`收件者`,e.recipientEmail)}${t(`主旨`,e.subject)}${t(`通知類型`,e.templateKey)}
        ${t(`嘗試次數`,e.attemptCount)}${t(`下次排程`,e.status===`Cancelled`?`—`:x(e.nextAttemptAtUtc))}${t(`交付寄送服務時間`,x(e.sentAtUtc))}${t(`最近錯誤`,e.lastError)}`:`${t(`檔名`,e.fileName)}${t(`檔案類型`,e.contentType)}${t(`大小`,`${e.size} 位元組`)}${t(`SHA-256`,e.sha256)}
          ${t(`嘗試次數`,e.scanAttemptCount)}${t(`下次掃描`,x(e.nextScanAtUtc))}${t(`掃描完成時間`,x(e.scannedAtUtc))}${t(`掃描結果`,e.scanDetail)}`,c=o.querySelector(`.ops-detail-slot`);c.innerHTML=`<section class="ops-detail" id="ops-record-detail" aria-labelledby="ops-detail-title"><header><h3 id="ops-detail-title" tabindex="-1">紀錄明細</h3>
      <button class="text-button" type="button" data-ops-close>關閉明細</button></header>
      ${n?``:`<p>${w(C(e))}</p>`}<dl class="ops-facts">${r}${s}${n?``:t(`關聯案件 ID`,e.requestId)}</dl>
      ${n?`<h4>異動內容</h4><pre class="ops-payload">${i(a)}</pre><div class="ops-detail-actions">${e.actorId?`<button class="button button-quiet" type="button" data-filter-actor>查詢此操作者</button>`:``}<button class="button button-quiet" type="button" data-filter-entity>查詢此目標</button></div>`:`<div class="ops-detail-actions"><p>${l===`email`?`僅等待中或失敗的通知可重排；重排會將嘗試次數歸零，交由背景工作處理。`:`僅等待、隔離或失敗的附件可重掃；不會直接將附件改為通過或開放下載。`}</p>
          <button class="button button-primary" type="button" data-ops-write ${!ie(e)||f?`disabled`:``}>${_[l].actionLabel}</button>
          <p class="ops-action-message" role="status">${f?`請先重新整理清單，確認最新狀態。`:``}</p></div>`}</section>`,c.querySelector(`[data-ops-close]`).addEventListener(`click`,()=>{c.innerHTML=``;let t=[...o.querySelectorAll(`[data-open-row]`)].find(t=>t.dataset.openRow===e.id);t?.setAttribute(`aria-expanded`,`false`),t?.focus()}),c.querySelector(`[data-filter-actor]`)?.addEventListener(`click`,()=>{o.querySelector(`form`).elements.actorId.value=e.actorId,D()}),c.querySelector(`[data-filter-entity]`)?.addEventListener(`click`,()=>{let t=o.querySelector(`form`);t.elements.entityType.value=e.entityType,t.elements.entityId.value=e.entityId,D()}),c.querySelector(`[data-ops-write]`)?.addEventListener(`click`,()=>A(e)),c.querySelector(`h3`).focus({preventScroll:!0}),c.scrollIntoView({block:`nearest`})}async function A(e){if(d||f||!b()||!ie(e))return;d=!0;let i=l,a=_[l],s=[...o.querySelectorAll(`button, input, select`)].map(e=>[e,e.disabled]);s.forEach(([e])=>{e.disabled=!0});let c=o.querySelector(`.ops-action-message`);c.textContent=`正在排程…`;try{n?l===`email`?Object.assign(e,{status:`Pending`,attemptCount:0,lastError:null,nextAttemptAtUtc:new Date().toISOString()}):Object.assign(e,{scanStatus:`Pending`,scanAttemptCount:0,scanDetail:null,scannedAtUtc:null,nextScanAtUtc:new Date().toISOString()}):await t(`/api/admin/${a.endpoint}/${encodeURIComponent(e.id)}/${a.action}`,{method:`POST`,headers:{"If-Match":`"${e.rowVersion}"`}}),r(n?`預覽：已模擬排程，未寫入資料庫`:`已排入背景工作，請稍後重新整理查看結果`),b()&&l===i&&(await O(),o.querySelector(`button[type="submit"]`)?.focus({preventScroll:!0}))}catch(e){f=!0,b()&&(c.textContent=`${e.message}。請先重新整理清單，確認最新狀態後再操作。`),r(e.message,!0)}finally{d=!1,s.forEach(([e,t])=>{e.isConnected&&(e.disabled=t)}),b()&&f&&o.querySelector(`[data-ops-write]`)?.setAttribute(`disabled`,``)}}return T(),O(),{refresh:()=>l===`timing`||l===`proxies`?m.refresh():D()}}function te(){let e=`2026-10-22T01:30:00Z`;return{email:[`Failed`,`Pending`,`Processing`,`Sent`].map((t,n)=>({id:`demo-mail-${n}`,requestId:null,recipientEmail:`colleague@example.com`,subject:`示範：簽核工作通知`,templateKey:`AwaitingApproval`,status:t,attemptCount:t===`Failed`?5:1,nextAttemptAtUtc:e,createdAtUtc:e,sentAtUtc:t===`Sent`?e:null,lastError:t===`Failed`?`示範：寄送服務暫時無法連線。`:null})),scans:[`Error`,`Infected`,`Pending`,`Scanning`,`Clean`].map((t,n)=>({id:`demo-file-${n}`,requestId:`demo-request`,fileName:`示範附件.pdf`,contentType:`application/pdf`,size:2048,sha256:`0`.repeat(64),scanStatus:t,scanAttemptCount:t===`Error`?5:1,nextScanAtUtc:e,scannedAtUtc:[`Clean`,`Infected`].includes(t)?e:null,scanDetail:t===`Error`?`示範：掃描服務暫時無法連線。`:null,createdAtUtc:e})),audit:[{id:`demo-audit`,actorId:`00000000-0000-0000-0000-000000000001`,actorDisplayName:`示範管理員`,eventType:`UserProfile.StatusChanged`,entityType:`UserProfile`,entityId:`demo-person`,payloadJson:JSON.stringify({previousIsActive:!1,currentIsActive:!0}),ipAddress:`127.0.0.1`,createdAtUtc:e}]}}function ne(e,t,{page:n,pageSize:r,filters:i}){let a=e.filter(e=>Object.entries(i).every(([n,r])=>{if(!r)return!0;if(n===`from`||n===`to`){let t=new Date(`${r}+08:00`).getTime();return n===`from`?new Date(e.createdAtUtc).getTime()>=t:new Date(e.createdAtUtc).getTime()<=t}return(n===`status`&&t===`scans`?e.scanStatus:e[n])===r}));return{page:n,pageSize:r,totalCount:a.length,items:a.slice((n-1)*r,n*r)}}function x(){return{page:1,pageSize:20,totalCount:0}}function S({page:e,pageSize:t,totalCount:n},r){let i=Math.max(1,Math.ceil(n/t)),a=n?(e-1)*t+1:0;return`<nav class="list-pagination" aria-label="清單分頁">
    <span>顯示 ${a}–${a?a+r-1:0} / ${n} 筆</span>
    <div><label>每頁筆數 <select data-list-size aria-label="每頁筆數">${[20,50,100].map(e=>`<option value="${e}" ${e===t?`selected`:``}>${e} 筆</option>`).join(``)}</select></label>
    <button class="button button-quiet" type="button" data-list-page="${e-1}" ${e<=1?`disabled`:``}>上一頁</button>
    <form data-list-jump><label>第 <input type="number" name="page" aria-label="前往頁碼" min="1" max="${i}" step="1" required value="${e}"> / ${i} 頁</label>
    <button class="button button-quiet" type="submit">前往</button></form>
    <button class="button button-quiet" type="button" data-list-page="${e+1}" ${e>=i?`disabled`:``}>下一頁</button></div>
  </nav>`}function C(e,t,n){let r=async r=>{t.page=r,await n()&&e.querySelector(`.list-result-heading`)?.focus({preventScroll:!0})};e.querySelectorAll(`[data-list-page]`).forEach(e=>e.addEventListener(`click`,()=>r(Number(e.dataset.listPage)))),e.querySelector(`[data-list-size]`).addEventListener(`change`,e=>{t.pageSize=Number(e.target.value),r(1)}),e.querySelector(`[data-list-jump]`).addEventListener(`submit`,e=>{e.preventDefault(),e.target.reportValidity()&&r(Number(e.target.elements.page.value))})}async function re(e,t,n,r={},i=null){let a=n.page,o=n.pageSize,s=new URLSearchParams({pageSize:o});for(Object.entries(r).forEach(([e,t])=>{t&&s.set(e,t)});;){s.set(`page`,a);let n=i?{totalCount:i.length,items:i.slice((a-1)*o,a*o)}:await e(`${t}?${s}`),r=Math.max(1,Math.ceil(n.totalCount/o));if(a>r)a=r;else return{...n,page:a,pageSize:o}}}async function ie({root:e,request:t,api:n,preview:r,escapeHtml:i,toast:a,onComplete:o,onReload:s,onPreviewAction:c}){if(!t?.id||![`Draft`,`InReview`,`Returned`].includes(t.status))return;let l=document.createElement(`section`);l.className=`panel request-lifecycle`,l.setAttribute(`aria-label`,`案件操作`),l.innerHTML=`<p role="status">正在確認可用的案件操作…</p>`,e.append(l);let u=!1,d=!1,f=()=>e.querySelectorAll(`#save-draft, #submit-request, #save-dynamic, #submit-dynamic, #attachment-input, [data-delete-attachment], [data-approval-action]`).forEach(e=>{e.disabled=!0}),p=`<button class="button button-quiet" type="button" data-lifecycle-reload>重新載入案件</button><button class="button button-quiet" type="button" data-lifecycle-list>返回申請列表</button>`,m=()=>{l.querySelector(`[data-lifecycle-reload]`)?.addEventListener(`click`,s),l.querySelector(`[data-lifecycle-list]`)?.addEventListener(`click`,o)};try{let i=r?{rowVersion:t.rowVersion,canDeleteDraft:t.status===`Draft`,canWithdraw:[`InReview`,`Returned`].includes(t.status)}:await n(`/api/requests/${encodeURIComponent(t.id)}/lifecycle`);if(!l.isConnected)return;if(i.rowVersion!==t.rowVersion){f(),l.innerHTML=`<h3>案件狀態已更新</h3><p>請先重新載入最新內容，再進行刪除或撤回。</p>${p}`,m();return}if(!i.canDeleteDraft&&!i.canWithdraw){l.remove();return}let s=i.canDeleteDraft,h=s?`delete-draft`:`withdraw`;l.innerHTML=`<h3>${s?`刪除未送出草稿`:`撤回案件`}</h3><p>${s?`刪除後會從一般清單移除，資料與附件仍保留。本操作不儲存編輯器內尚未儲存的內容。`:`撤回後，本案結束並保留所有簽核紀錄，未完成工作不再需要處理；如需申請，請另建新案件。尚未儲存的修改不會一併儲存。`}</p>
      ${r?`<p>示範模式：操作只影響預覽資料。</p>`:``}
      <form><div class="field"><label for="lifecycle-reason">${s?`刪除`:`撤回`}原因</label>
        <textarea id="lifecycle-reason" name="reason" rows="3" maxlength="500" required></textarea></div>
        <button class="button button-quiet" type="submit">${s?`刪除此草稿`:`撤回並結束案件`}</button>
        <p role="status" class="lifecycle-message"></p><div data-lifecycle-recovery></div>
      </form>`,l.querySelector(`form`).addEventListener(`submit`,async i=>{if(i.preventDefault(),u||d||!l.isConnected||!i.target.reportValidity())return;let g=i.target.elements.reason.value.trim(),_=l.querySelector(`[role="status"]`);if(!g){_.textContent=`請填寫原因。`;return}u=!0;let v=[...e.querySelectorAll(`button, input, select, textarea`)].map(e=>[e,e.disabled]);v.forEach(([e])=>{e.disabled=!0}),_.textContent=`正在處理…`;let y=!1;try{r?c(t.id,h):await n(`/api/requests/${encodeURIComponent(t.id)}/${h}`,{method:`POST`,headers:{"Content-Type":`application/json`,"If-Match":`"${t.rowVersion}"`},body:JSON.stringify({reason:g})}),y=!0,d=!0,a(r?`預覽：案件操作已模擬完成，未寫入資料庫`:s?`草稿已刪除`:`案件已撤回，歷程已保留`),l.isConnected&&o()}catch(e){d=!0,l.isConnected&&(_.textContent=`${e.message}。請先重新載入案件確認狀態，再進行操作。`,l.querySelector(`[data-lifecycle-recovery]`).innerHTML=p,m()),a(e.message,!0)}finally{u=!1,v.forEach(([e,t])=>{e.isConnected&&(e.disabled=t)}),l.isConnected&&d&&(f(),l.querySelector(`button[type="submit"]`).disabled=!0,y&&(_.textContent=`操作已完成，請返回申請列表查看結果。`))}})}catch(e){if(!l.isConnected)return;l.innerHTML=`<h3>目前無法確認案件操作</h3><p>${i(e.message)}</p>${p}`,m()}}var w=null,T={boot:document.querySelector(`#boot-screen`),welcome:document.querySelector(`#welcome-screen`),welcomeAction:document.querySelector(`#welcome-action`),app:document.querySelector(`#app-shell`),root:document.querySelector(`#view-root`),title:document.querySelector(`#page-title`),kicker:document.querySelector(`#page-kicker`),inboxCount:document.querySelector(`#nav-inbox-count`),userName:document.querySelector(`#user-name`),userDepartment:document.querySelector(`#user-department`),userAvatar:document.querySelector(`#user-avatar`),clock:document.querySelector(`#taipei-clock`),toastRegion:document.querySelector(`#toast-region`),modalRoot:document.querySelector(`#modal-root`)},E={config:null,auth:null,account:null,token:null,csrfToken:null,preview:!1,me:null,inbox:[],completed:[],requests:[],inboxTotal:0,dashboard:{inbox:[],requests:[],inboxTotal:0,attendance:null},pages:{requests:x(),inbox:x(),completed:x()},editorWorkflows:[],formDefinitions:[],availableForms:[],activeView:`dashboard`,requestFilters:{keyword:``,requestType:``,status:``}},D={dashboard:[``,`工作台`],attendance:[``,`出勤紀錄`],"attendance-admin":[``,`人資作業`],inbox:[``,`待我簽核`],requests:[``,`我的申請`],completed:[``,`已辦紀錄`],workflows:[``,`簽核流程`],forms:[``,`表單設計`],personnel:[``,`人員與組織`],operations:[``,`系統維運`],detail:[``,`案件詳情`]},O={completed:[],me:{id:`00000000-0000-0000-0000-000000000101`,displayName:`林雅婷`,email:`yating.lin@example.com`,organizationUnitName:`產品設計部`},directory:[{id:`00000000-0000-0000-0000-000000000201`,displayName:`王思涵`,email:`sihan.wang@example.com`,organizationUnitName:`產品設計部`},{id:`00000000-0000-0000-0000-000000000202`,displayName:`陳冠宇`,email:`guanyu.chen@example.com`,organizationUnitName:`資訊部`},{id:`00000000-0000-0000-0000-000000000203`,displayName:`周美玲`,email:`meiling.zhou@example.com`,organizationUnitName:`行政管理部`}],workflows:{Leave:[{id:`70000000-0000-0000-0000-000000000001`,code:`LEAVE-STANDARD`,name:`請假標準流程`,formType:`Leave`,description:`依序由直屬主管與部門主管簽核`,isDefault:!0,publishedVersion:1,steps:[{sequence:1,name:`直屬主管`,assigneeType:`DirectManager`},{sequence:2,name:`部門主管`,assigneeType:`DepartmentManager`}]}],Purchase:[{id:`70000000-0000-0000-0000-000000000002`,code:`PURCHASE-STANDARD`,name:`請購標準流程`,formType:`Purchase`,description:`依表單欄位條件決定是否加入最高組織主管`,isDefault:!0,publishedVersion:1,steps:[{sequence:1,name:`直屬主管`,assigneeType:`DirectManager`},{sequence:2,name:`部門主管`,assigneeType:`DepartmentManager`},{sequence:3,name:`最高組織主管`,assigneeType:`RootOrganizationManager`,conditionSummary:`請購總額 > 50000`}]}]},inbox:[{id:`10000000-0000-0000-0000-000000000001`,requestId:`20000000-0000-0000-0000-000000000001`,requestNo:`PUR-20260725-A34D9`,requestType:`Purchase`,requestStatus:`InReview`,applicantName:`陳冠宇`,round:1,sequence:1,stepName:`直屬主管`,status:`Pending`,createdAtUtc:`2026-07-25T01:22:00Z`,dueAtUtc:`2026-07-28T01:22:00Z`,rowVersion:`AAAAAAAAB9E=`},{id:`10000000-0000-0000-0000-000000000002`,requestId:`20000000-0000-0000-0000-000000000002`,requestNo:`LEV-20260724-C108A`,requestType:`Leave`,requestStatus:`InReview`,applicantName:`王思涵`,round:1,sequence:2,stepName:`部門主管`,status:`Pending`,createdAtUtc:`2026-07-24T06:10:00Z`,dueAtUtc:`2026-07-27T06:10:00Z`,rowVersion:`AAAAAAAAB9I=`}],requests:[{id:`30000000-0000-0000-0000-000000000001`,requestNo:`LEV-20260725-F92A1`,requestType:`Leave`,status:`InReview`,version:1,departmentName:`產品設計部`,description:`家庭照護`,totalAmount:null,createdAtUtc:`2026-07-25T02:15:00Z`,updatedAtUtc:`2026-07-25T02:24:00Z`,submittedAtUtc:`2026-07-25T02:24:00Z`,rowVersion:`AAAAAAAAB8E=`},{id:`30000000-0000-0000-0000-000000000002`,requestNo:`PUR-20260722-E10C3`,requestType:`Purchase`,status:`Returned`,version:2,departmentName:`產品設計部`,description:`使用者研究設備`,totalAmount:42800,createdAtUtc:`2026-07-22T03:08:00Z`,updatedAtUtc:`2026-07-24T08:42:00Z`,submittedAtUtc:`2026-07-22T04:02:00Z`,rowVersion:`AAAAAAAAB8I=`},{id:`30000000-0000-0000-0000-000000000003`,requestNo:`PUR-20260711-A73B2`,requestType:`Purchase`,status:`Approved`,version:1,departmentName:`產品設計部`,description:`會議室顯示器`,totalAmount:72e3,createdAtUtc:`2026-07-11T05:12:00Z`,updatedAtUtc:`2026-07-15T07:30:00Z`,submittedAtUtc:`2026-07-11T05:45:00Z`,rowVersion:`AAAAAAAAB8M=`}]};async function ae(){jt(),ue();try{await se();let e=await fetch(`/api/auth/session`);if(e.status===401){k(`登入狀態已失效，請重新登入。`);return}if(!e.ok)throw Error(`無法讀取登入狀態。`);let t=await e.json();t.authenticated&&t.requiresPasswordChange?A():t.authenticated?await ce():k()}catch(e){console.error(e),oe(e)}}function k(e=``){T.boot.hidden=!0,T.welcome.hidden=!1,T.welcomeAction.innerHTML=`
    <form id="login-form" class="login-form">
      <div class="field"><label for="login-employee">員工編號</label><input id="login-employee" name="employeeNumber" autocomplete="username" required autofocus></div>
      <div class="field"><label for="login-password">密碼</label><input id="login-password" name="password" type="password" autocomplete="current-password"></div>
      <p class="login-hint">第一次登入請將密碼留白，登入後立即設定個人密碼。</p>
      <p class="login-error" role="alert">${Y(e)}</p>
      <button class="button button-teal" type="submit">登入 <span aria-hidden="true">→</span></button>
      <button class="button button-quiet" type="button" id="preview-button">使用示範資料預覽</button>
    </form>
  `,document.querySelector(`#login-form`).addEventListener(`submit`,async e=>{e.preventDefault();let t=Object.fromEntries(new FormData(e.currentTarget)),n=e.currentTarget.querySelector(`[type="submit"]`);n.disabled=!0;try{let e=await z(`/api/auth/login`,{method:`POST`,headers:{"Content-Type":`application/json`},body:JSON.stringify(t)});await se(),e.requiresPasswordChange?A():await ce()}catch{k(`員工編號或密碼錯誤，或帳號尚未啟用。`)}}),document.querySelector(`#preview-button`).addEventListener(`click`,async()=>{E.preview=!0,E.me=O.me,E.inbox=O.inbox,E.requests=O.requests,E.completed=O.completed,pe({items:O.inbox.slice(0,5),totalCount:O.inbox.length},{items:O.requests.slice(0,5),totalCount:O.requests.length},{fromDate:Ot(),toDate:Ot(),suggestedNextType:`ClockOut`,events:[{id:`preview-attendance-event`,type:`ClockIn`,occurredAtUtc:new Date().toISOString(),source:`Preview`,replayed:!1}]}),le(),me()})}function A(e=``){T.boot.hidden=!0,T.welcome.hidden=!1,T.welcomeAction.innerHTML=`
    <form id="first-password-form" class="login-form">
      <h2>設定你的登入密碼</h2>
      <p>設定完成前，其他簽核功能會保持鎖定。密碼至少 12 個字元。</p>
      <div class="field"><label for="new-password">新密碼</label><input id="new-password" name="newPassword" type="password" autocomplete="new-password" minlength="12" maxlength="128" required autofocus></div>
      <div class="field"><label for="confirm-password">再次輸入新密碼</label><input id="confirm-password" name="confirmPassword" type="password" autocomplete="new-password" minlength="12" maxlength="128" required></div>
      <p class="login-error" role="alert">${Y(e)}</p>
      <button class="button button-teal" type="submit">儲存並進入系統</button>
      <button class="button button-quiet" id="first-password-logout" type="button">稍後設定，先登出</button>
    </form>`,document.querySelector(`#first-password-logout`).addEventListener(`click`,async()=>{try{await z(`/api/auth/logout`,{method:`POST`}),window.location.reload()}catch(e){A(e.message)}}),document.querySelector(`#first-password-form`).addEventListener(`submit`,async e=>{e.preventDefault();let t=e.currentTarget.querySelector(`[type="submit"]`);t.disabled=!0;try{await z(`/api/auth/change-password`,{method:`POST`,headers:{"Content-Type":`application/json`},body:JSON.stringify(Object.fromEntries(new FormData(e.currentTarget)))}),await se(),await ce()}catch(e){A(e.message)}})}function oe(e){T.boot.hidden=!0,T.welcome.hidden=!1,T.welcomeAction.innerHTML=`
    <div class="config-card">
      <strong>登入服務目前無法啟動</strong>
      <p>${Y(e?.message??`請檢查網路連線後重試。`)}</p>
      <button class="button button-quiet" id="retry-startup">重新載入</button>
    </div>
  `,document.querySelector(`#retry-startup`).addEventListener(`click`,()=>{window.location.reload()})}async function se(){E.csrfToken=null;let e=await fetch(`/api/auth/csrf`,{credentials:`same-origin`,cache:`no-store`});if(!e.ok)throw Error(`無法啟動登入保護，請重新載入頁面。`);E.csrfToken=(await e.json()).token}async function ce(){try{let e=Ot(),[t,n,r,i]=await Promise.all([z(`/api/me`),z(`/api/tasks/inbox?page=1&pageSize=5`),z(`/api/requests/mine?page=1&pageSize=5`),z(`/api/attendance/me?fromDate=`+e+`&toDate=`+e)]);E.me=t,pe(n,r,i),le(),me()}catch(e){console.error(e),oe(e)}}function le(){T.boot.hidden=!0,T.welcome.hidden=!0,T.app.hidden=!1,T.userName.textContent=E.me.displayName,T.userDepartment.textContent=E.me.organizationUnitName??`尚未設定部門`,T.userAvatar.textContent=Dt(E.me.displayName),T.inboxCount.textContent=String(E.inboxTotal),document.querySelector(`[data-view="personnel"]`).hidden=!E.preview&&!E.me.isAdministrator,document.querySelector(`[data-view="operations"]`).hidden=!E.preview&&!E.me.isAdministrator,document.querySelector(`[data-view="attendance-admin"]`).hidden=!E.preview&&!E.me.isAdministrator&&!E.me.isHumanResources}function ue(){document.querySelectorAll(`[data-view]`).forEach(e=>{e.addEventListener(`click`,()=>{j(e.dataset.view),document.querySelectorAll(`.header-menu[open]`).forEach(e=>e.open=!1)})}),document.querySelectorAll(`[data-compose]`).forEach(e=>{e.addEventListener(`click`,()=>{qe(e.dataset.compose),document.querySelectorAll(`.header-menu[open]`).forEach(e=>e.open=!1)})}),document.querySelector(`#refresh-button`).addEventListener(`click`,fe),document.querySelector(`#sign-out-button`).addEventListener(`click`,de)}async function de(){if(E.preview)window.location.reload();else try{await z(`/api/auth/logout`,{method:`POST`}),window.location.reload()}catch(e){W(e.message,!0)}}function j(e){if([`personnel`,`operations`].includes(e)&&!E.preview&&!E.me?.isAdministrator){W(`需要系統管理員權限。`,!0);return}if(e===`attendance-admin`&&!E.preview&&!E.me?.isAdministrator&&!E.me?.isHumanResources){W(`需要 HR 出勤管理權限。`,!0);return}E.activeView=e,document.querySelectorAll(`.header-menu`).forEach(t=>{t.classList.toggle(`has-active`,!!t.querySelector(`[data-view="`+e+`"]`))}),document.querySelectorAll(`[data-view]`).forEach(t=>{t.classList.toggle(`is-active`,t.dataset.view===e)});let[t,n]=D[e]??D.dashboard;T.kicker.textContent=t,T.kicker.hidden=!t,T.title.textContent=n,T.root.style.animation=`none`,requestAnimationFrame(()=>{T.root.style.animation=``}),e===`dashboard`&&M(),e===`attendance`&&o({root:T.root,api:z,preview:E.preview,toast:W,escapeHtml:Y,renderError:H,openForm:Je}),e===`attendance-admin`&&m({root:T.root,api:z,preview:E.preview,toast:W,escapeHtml:Y,renderError:H}),e===`inbox`&&xe(),e===`requests`&&_e(),e===`completed`&&Se(),e===`workflows`&&Ie(),e===`forms`&&Nt(),e===`personnel`&&i({root:T.root,api:z,preview:E.preview,toast:W,escapeHtml:Y,renderError:H,currentUserId:E.me?.id}),e===`operations`&&(w=b({root:T.root,api:z,preview:E.preview,toast:W,escapeHtml:Y,formatTaipei:J})),document.querySelector(`#workspace`).focus({preventScroll:!0})}async function fe(){let e=document.querySelector(`#refresh-button`);e.disabled=!0;try{if(E.activeView===`operations`){await w?.refresh()&&W(`內容已更新`);return}if([`requests`,`inbox`,`completed`].includes(E.activeView)){await N(E.activeView)&&W(`內容已更新`);return}if(E.activeView===`dashboard`){await M()&&W(`內容已更新`);return}j(E.activeView),W(`內容已更新`)}catch(e){W(e.message,!0)}finally{e.disabled=!1}}function pe(e,t,n=E.dashboard.attendance){E.dashboard={inbox:e.items??[],requests:t.items??[],inboxTotal:e.totalCount,attendance:n},E.inboxTotal=e.totalCount,T.inboxCount.textContent=String(E.inboxTotal)}async function M(){V();let e=T.root.firstElementChild;try{let t=Ot(),[n,r,i]=E.preview?[{items:O.inbox.slice(0,5),totalCount:O.inbox.length},{items:O.requests.slice(0,5),totalCount:O.requests.length},E.dashboard.attendance]:await Promise.all([z(`/api/tasks/inbox?page=1&pageSize=5`),z(`/api/requests/mine?page=1&pageSize=5`),z(`/api/attendance/me?fromDate=`+t+`&toDate=`+t)]);return!e.isConnected||E.activeView!==`dashboard`?!1:(pe(n,r,i),me(),!0)}catch(t){return e.isConnected&&E.activeView===`dashboard`&&H(t,M),!1}}function me(){B(``,`工作台`);let e=new Intl.DateTimeFormat(`zh-TW`,{timeZone:`Asia/Taipei`,year:`numeric`,month:`long`,day:`numeric`,weekday:`long`}).format(new Date),t=E.dashboard.attendance??{suggestedNextType:`ClockIn`,events:[]},n=[...t.events??[]].sort((e,t)=>new Date(e.occurredAtUtc)-new Date(t.occurredAtUtc)),r=n.at(-1),i=t.suggestedNextType===`ClockOut`?`ClockOut`:`ClockIn`,a=i===`ClockOut`?`下班打卡`:`上班打卡`,o=n.map(e=>{let t=new Intl.DateTimeFormat(`en-GB`,{timeZone:`Asia/Taipei`,hour:`2-digit`,minute:`2-digit`,hour12:!1}).formatToParts(new Date(e.occurredAtUtc)),n=Object.fromEntries(t.map(e=>[e.type,e.value])),r=Number(n.hour)*60+Number(n.minute),i=Math.max(4,Math.min(96,(r-480)/600*100)),a=J(e.occurredAtUtc).split(` `).at(-1);return`<span class='punch-event' style='left:`+i+`%' title='`+X(J(e.occurredAtUtc))+`'><strong>`+Y(K(e.type))+`</strong><time>`+Y(a)+`</time></span>`}).join(``);T.root.innerHTML=`<div class='dashboard-dayline'><strong>`+Y(e)+`</strong><span>今天的工作與出勤</span>`+(E.preview?`<span class='preview-stamp'>示範資料</span>`:``)+`</div><div class='dashboard-main-grid'><div class='dashboard-left'><section class='panel punch-panel'><div class='punch-panel-top'><div><h2>今日出勤</h2><p>以伺服器記錄為準，顯示台北時間</p></div><button class='text-button' type='button' data-go='attendance'>完整出勤紀錄 →</button></div><div class='punch-live'><span class='punch-dot' aria-hidden='true'></span><div class='punch-live-copy'><strong>`+(r?`最近紀錄：`+Y(K(r.type)):`今天尚無打卡紀錄`)+`</strong><span>`+(r?Y(J(r.occurredAtUtc)):`完成打卡後，事件會顯示在下方`)+`</span></div></div><div class='punch-actions'><button class='button button-primary' type='button' data-dashboard-punch='`+i+`'>`+a+`</button><span class='punch-ruler-note'>公司採固定日班；目前只保存打卡事件。</span></div><div class='punch-ruler' aria-label='今日打卡事件時間軸'><div class='punch-ruler-labels'><span>08:00</span><span>10:00</span><span>12:00</span><span>14:00</span><span>16:00</span><span>18:00</span></div><div class='punch-ruler-events'>`+(o||`<span class='punch-ruler-note'>目前沒有今日打卡事件</span>`)+`</div></div>`+(E.preview?`<p class='attendance-preview-note'>示範資料預覽：打卡按鈕不會寫入資料庫。</p>`:``)+`</section><section class='panel dashboard-tasks'><header class='panel-header'><div><h2>接下來要處理</h2><p>依目前送達順序列出待你決定的案件</p></div><button class='text-button' type='button' data-go='inbox'>查看全部 `+E.dashboard.inboxTotal+` 筆 →</button></header>`+he(E.dashboard.inbox)+`</section></div><aside class='dashboard-right'><section class='panel day-context'><h2>出勤規則</h2><strong>固定日班</strong><p>人資不需要逐人維護排班。</p><p class='context-rule'>目前列出已有打卡但上下班未配對的紀錄；整日未打卡不在目前判定範圍。</p></section><section class='panel dashboard-requests'><header class='panel-header'><div><h2>我的申請</h2><p>最近更新的案件</p></div><button class='text-button' type='button' data-go='requests'>全部 →</button></header>`+we(E.dashboard.requests)+`</section><section class='panel dashboard-create'><header class='panel-header'><div><h2>開始申請</h2><p>選擇要辦理的事項</p></div></header><div class='dashboard-create-list'><button type='button' data-compose='leave'>請假申請 <span>→</span></button><button type='button' data-attendance-form='ATTENDANCE-OVERTIME'>加班申請 <span>→</span></button><button type='button' data-attendance-form='ATTENDANCE-TRAVEL'>出差申請 <span>→</span></button><button type='button' data-attendance-form='ATTENDANCE-PUNCH-CORRECTION'>漏打卡／出勤更正 <span>→</span></button></div></section></aside></div>`,T.root.querySelectorAll(`[data-go]`).forEach(e=>e.addEventListener(`click`,()=>j(e.dataset.go))),T.root.querySelectorAll(`[data-compose]`).forEach(e=>e.addEventListener(`click`,()=>qe(e.dataset.compose))),T.root.querySelectorAll(`[data-attendance-form]`).forEach(e=>e.addEventListener(`click`,()=>Je(e.dataset.attendanceForm))),T.root.querySelector(`[data-dashboard-punch]`)?.addEventListener(`click`,ge),T.root.querySelectorAll(`[data-dashboard-task]`).forEach(e=>{let t=()=>{let t=E.dashboard.inbox.find(t=>(t.taskId??t.id)===e.dataset.dashboardTask);t&&P(t.requestId,t.requestType,t)};e.addEventListener(`click`,t),e.addEventListener(`keydown`,e=>{(e.key===`Enter`||e.key===` `)&&(e.preventDefault(),t())})}),Te()}function he(e){return e.length?`<div class='table-scroll'><table class='dashboard-task-table'><thead><tr><th>申請內容</th><th>目前關卡</th><th>送達時間</th><th>期限</th><th></th></tr></thead><tbody>`+e.map(e=>{let t=e.dueAtUtc?J(e.dueAtUtc):`未設定`,n=e.dueAtUtc&&new Date(e.dueAtUtc)<new Date;return`<tr tabindex='0' data-dashboard-task='`+X(e.taskId??e.id)+`'><td><strong>`+Y(K(e.requestType))+`</strong><small>`+Y(e.applicantName)+` · `+Y(e.requestNo)+`</small></td><td>`+Y(e.stepName??`第 `+e.sequence+` 關`)+`</td><td>`+Y(kt(e.createdAtUtc))+`</td><td class='`+(n?`due-soon`:``)+`'>`+Y(t)+`</td><td class='go-cell'>檢視 →</td></tr>`}).join(``)+`</tbody></table></div>`:U(`目前沒有待簽案件`,`新的簽核工作送達後會列在這裡。`)}async function ge(e){let t=e.currentTarget,n=t.dataset.dashboardPunch;if(!(E.preview||t.disabled)){t.disabled=!0;try{let e=await z(`/api/attendance/punches`,{method:`POST`,headers:{"Content-Type":`application/json`,"Idempotency-Key":crypto.randomUUID()},body:JSON.stringify({type:n})});W(K(e.type)+`已記錄：`+J(e.occurredAtUtc)),await M()}catch(e){t.disabled=!1,W(e.message,!0)}}}async function _e(){return N(`requests`)}async function N(e){V();let t=T.root.firstElementChild,n={...E.pages[e]},r=e===`requests`?{...E.requestFilters}:{};try{let i=await re(z,e===`requests`?`/api/requests/mine`:`/api/tasks/${e}`,n,r,E.preview?e===`requests`?ye():e===`inbox`?O.inbox:O.completed:null);return!t.isConnected||E.activeView!==e?!1:(Object.assign(E.pages[e],{page:i.page,pageSize:i.pageSize,totalCount:i.totalCount}),E[e]=i.items??[],e===`requests`?ve():(e===`inbox`&&(E.inboxTotal=i.totalCount,T.inboxCount.textContent=String(E.inboxTotal)),Ce(E[e],e===`completed`),e===`inbox`&&Pe()),!0)}catch(n){return t.isConnected&&E.activeView===e&&H(n,()=>N(e)),!1}}function ve(){T.root.innerHTML=`
    <form class="filter-bar" id="request-filter">
      <div class="field">
        <label for="filter-keyword">單號或內容關鍵字</label>
        <input id="filter-keyword" name="keyword" maxlength="100" value="${X(E.requestFilters.keyword)}" placeholder="例如：筆電、家庭照護" />
      </div>
      <div class="field">
        <label for="filter-type">表單類型</label>
        <select id="filter-type" name="requestType">
          ${G([[``,`全部類型`],[`Leave`,`請假`],[`Purchase`,`請購`],[`Dynamic`,`自訂表單`]],E.requestFilters.requestType)}
        </select>
      </div>
      <div class="field">
        <label for="filter-status">目前狀態</label>
        <select id="filter-status" name="status">
          ${G([[``,`全部狀態`],[`Draft`,`草稿`],[`InReview`,`簽核中`],[`Returned`,`退回`],[`Approved`,`已核准`],[`Rejected`,`已駁回`],[`Cancelled`,`已撤回`]],E.requestFilters.status)}
        </select>
      </div>
      <div class="field-actions">
        <button class="button button-teal" type="submit">套用篩選</button>
        <button class="button button-quiet" type="button" id="export-requests">匯出 CSV</button>
      </div>
    </form>
    <p class="request-filter-summary">CSV 依已套用條件匯出全部結果，不受目前頁碼限制。</p>
    <section class="panel table-panel">
      <header class="panel-header">
        <div>
          <h2 class="list-result-heading" tabindex="-1">我的申請</h2>
          <p>共 ${E.pages.requests.totalCount} 筆符合條件；本頁 ${E.requests.length} 筆</p>
        </div>
      </header>
      ${we(E.requests)}
      ${S(E.pages.requests,E.requests.length)}
    </section>
  `,document.querySelector(`#request-filter`).addEventListener(`submit`,e=>{if(e.preventDefault(),!e.currentTarget.reportValidity())return;let t=new FormData(e.currentTarget);E.requestFilters={keyword:String(t.get(`keyword`)??``).trim(),requestType:String(t.get(`requestType`)??``),status:String(t.get(`status`)??``)},E.pages.requests.page=1,_e()}),document.querySelector(`#export-requests`).addEventListener(`click`,be),Te(),C(T.root,E.pages.requests,_e)}function ye(){let e=E.requestFilters.keyword.toLocaleLowerCase(`zh-Hant`);return O.requests.filter(t=>(!E.requestFilters.requestType||t.requestType===E.requestFilters.requestType)&&(!E.requestFilters.status||t.status===E.requestFilters.status)&&(!e||t.requestNo.toLocaleLowerCase().includes(e)||t.description?.toLocaleLowerCase().includes(e)))}async function be(){if(E.preview)W(`預覽模式不會下載測試資料`);else try{let e=new URLSearchParams;Object.entries(E.requestFilters).forEach(([t,n])=>{n&&e.set(t,n)});let t=await St(`/api/requests/mine/export?${e}`),n=await t.blob(),r=(t.headers.get(`content-disposition`)??``).match(/filename\*=UTF-8''([^;]+)/i)?.[1],i=r?decodeURIComponent(r):`approval-requests-${new Date().toISOString().slice(0,10)}.csv`,a=document.createElement(`a`);a.href=URL.createObjectURL(n),a.download=i,a.click(),URL.revokeObjectURL(a.href),W(`報表已匯出`)}catch(e){W(e.message,!0)}}async function xe(){return N(`inbox`)}async function Se(){return N(`completed`)}function Ce(e,t){let n=E.pages[t?`completed`:`inbox`],r=t?`已辦紀錄`:`等待你的決定`,i=e.length?`<ul class="task-list">`+e.map(Ee).join(``)+`</ul>`:U(t?`目前沒有已辦紀錄`:`目前沒有待處理項目`,t?`完成簽核後，紀錄會出現在這裡。`:`所有案件都已處理完畢，可以回到工作台。`);t?(T.root.innerHTML=`<section class="panel table-panel"><header class="panel-header"><div><h2 class="list-result-heading" tabindex="-1">`+r+`</h2><p>你已完成的簽核工作</p></div><span class="status status-approved">共 `+n.totalCount+` 筆</span></header>`+i+S(n,e.length)+`</section>`,T.root.querySelectorAll(`[data-task-id]`).forEach(t=>{let n=()=>{let n=e.find(e=>(e.taskId??e.id)===t.dataset.taskId);n&&P(n.requestId,n.requestType,n)};t.addEventListener(`click`,n),t.addEventListener(`keydown`,e=>{[`Enter`,` `].includes(e.key)&&(e.preventDefault(),n())})})):(T.root.innerHTML=`<section class="panel table-panel approval-queue-panel"><header class="panel-header"><div><h2 class="list-result-heading" tabindex="-1">待我簽核</h2><p>選取案件後，在右側檢視申請內容與實際簽核路線</p></div><span class="status">共 `+n.totalCount+` 筆</span></header><div class="approval-split"><div class="approval-queue">`+i+S(n,e.length)+`</div><div id="approval-detail-slot" class="approval-detail-slot">`+(e.length?`<div class="loading-state">正在載入申請內容…</div>`:`<div class="empty-state"><strong>目前沒有待簽案件</strong><p>新送達的簽核會出現在這裡。</p></div>`)+`</div></div></section>`,T.root.querySelectorAll(`[data-task-id]`).forEach(t=>{let n=()=>{let n=e.find(e=>(e.taskId??e.id)===t.dataset.taskId);n&&(T.root.querySelectorAll(`[data-task-id]`).forEach(e=>e.classList.toggle(`is-selected`,e===t)),P(n.requestId,n.requestType,n,T.root.querySelector(`#approval-detail-slot`)))};t.addEventListener(`click`,n),t.addEventListener(`keydown`,e=>{[`Enter`,` `].includes(e.key)&&(e.preventDefault(),n())})}),e.length&&T.root.querySelector(`[data-task-id]`)?.click()),C(T.root,n,t?Se:xe)}function we(e){return e.length?`<ul class="request-list">${e.map(e=>`
        <li class="request-row" tabindex="0" data-request-id="${e.id}" data-request-type="${e.requestType}" data-request-status="${e.status}">
          <span class="type-stamp">${e.requestType===`Leave`?`休`:e.requestType===`Dynamic`?`單`:`購`}</span>
          <div class="row-main">
            <strong>${Y(e.description||e.requestNo)}</strong>
            <small>${Y(e.requestNo)} · ${Y(e.departmentName??``)}</small>
          </div>
          <span class="status ${Tt(e.status)}">${q(e.status)}</span>
          <time class="row-meta">${kt(e.updatedAtUtc)}</time>
        </li>
      `).join(``)}</ul>`:U(`目前沒有符合條件的申請`,`調整篩選條件，或從右側建立第一張表單。`)}function Te(){T.root.querySelectorAll(`[data-request-id]`).forEach(e=>{let t=()=>{[`Draft`,`Returned`].includes(e.dataset.requestStatus)?I(e.dataset.requestId,e.dataset.requestType):P(e.dataset.requestId,e.dataset.requestType,null)};e.addEventListener(`click`,t),e.addEventListener(`keydown`,e=>{(e.key===`Enter`||e.key===` `)&&(e.preventDefault(),t())})})}function Ee(e){return`
    <li class="task-row" tabindex="0" data-task-id="${e.taskId??e.id}">
      <span class="task-sequence">${String(e.sequence).padStart(2,`0`)}</span>
      <div class="row-main">
        <strong>${Y(e.applicantName)} · ${K(e.requestType)}</strong>
        <small>${Y(e.requestNo)} · 第 ${e.round} 輪第 ${e.sequence} 關</small>
      </div>
      <time class="row-meta">送達 ${kt(e.createdAtUtc)}</time>
    </li>
  `}async function P(e,t,n,r=T.root){let i=r!==T.root;i?r.innerHTML=`<div class="loading-state">正在載入申請內容…</div>`:(E.activeView=`detail`,B(``,n?`簽核詳情`:`申請詳情`),V());try{let i,a;E.preview?(i=bt(e,t),a=xt(i,n)):[i,a]=await Promise.all([z(t===`Leave`?`/api/leave-requests/${e}`:t===`Dynamic`?`/api/dynamic-requests/${e}`:`/api/purchase-requests/${e}`),z(`/api/requests/${e}/timeline`)]),De(i,t,a,n,r)}catch(a){i?(r.innerHTML=`<div class="error-state"><strong>無法載入此案件</strong><p>`+Y(a.message)+`</p><button class="button button-quiet" data-retry-detail>重試</button></div>`,r.querySelector(`[data-retry-detail]`).addEventListener(`click`,()=>P(e,t,n,r))):H(a,()=>P(e,t,n))}}function De(e,t,n,r,i=T.root){let a=t===`Leave`,o=t===`Dynamic`,s=e.attachments??[],c=n.rounds?.flatMap(e=>e.tasks).find(e=>(e.taskId??e.id)===(r?.taskId??r?.id)),l=r&&e.status===`InReview`&&(n.requestStatus??n.status)===`InReview`&&(E.preview?(r.taskStatus??r.status)===`Pending`:c?.status===`Pending`&&c.assigneeId===E.me.id&&n.currentRound===r.round);i.innerHTML=`
    <div class="detail-layout">
      <div class="detail-stack">
        <section class="panel detail-summary">
          <div class="detail-identity">
            <div>
              <p class="eyebrow">${a?`LEAVE REQUEST`:o?`${Y(e.formCode)} / CUSTOM FORM`:`PURCHASE REQUEST`}</p>
              <h2>${Y(e.requestNo)}</h2>
            </div>
            <span class="status ${Tt(e.status)}">${q(e.status)}</span>
          </div>
          <div class="detail-grid">
            ${a?Ae(e):o?ke(e):je(e)}
            <div class="detail-item full">
              <small>附件</small>
              <p>${s.length?s.map(e=>`${Y(e.fileName)}（${Y(e.scanStatus)}）`).join(`、`):`沒有附件`}</p>
            </div>
          </div>
        </section>
        <section class="panel timeline">
          <header class="panel-header" style="padding:0 0 20px;margin-bottom:22px">
            <div><h2>簽核路線</h2><p>每一輪的實際人員與決定</p></div>
          </header>
          ${Me(n)}
        </section>
      </div>
      ${l?Ne(r):`<aside class="panel action-panel">
              <header class="panel-header"><h3>案件狀態</h3></header>
              <div class="action-panel-body">
                <p class="action-note">這個畫面目前是唯讀。只有正在等待你處理的工作會顯示簽核按鈕。</p>
                <button class="button button-quiet" id="back-to-list">返回列表</button>
              </div>
            </aside>`}
    </div>
  `,i.querySelector(`#back-to-list`)?.addEventListener(`click`,()=>{j(r?`completed`:`requests`)}),i.querySelectorAll(`[data-approval-action]`).forEach(e=>{e.addEventListener(`click`,()=>{Fe(r,e.dataset.approvalAction)})}),i===T.root&&Oe(e,t)}function Oe(e,t){ie({root:T.root,request:e,api:z,preview:E.preview,escapeHtml:Y,toast:W,onComplete:()=>j(`requests`),onReload:()=>[`Draft`,`Returned`].includes(e.status)?I(e.id,t):P(e.id,t,null),onPreviewAction:(e,t)=>{let n=O.requests.findIndex(t=>t.id===e);n<0||(t===`delete-draft`?O.requests.splice(n,1):(O.requests[n].status=`Cancelled`,O.requests[n].updatedAtUtc=new Date().toISOString()))}})}function ke(e){let t=Object.entries(e.values??{}),n=e.fields??[],r=new Map(n.map(e=>[e.key,e]));return`
    <div class="detail-item full"><small>表單</small>
      <strong>${Y(e.formName)} · v${e.formVersion}</strong></div>
    ${t.map(([e,t])=>`
      <div class="detail-item"><small>${Y(r.get(e)?.label??e)}</small>
        <strong>${Y(typeof t==`boolean`?t?`是`:`否`:e===`punchtype`?{ClockIn:`上班打卡`,ClockOut:`下班打卡`}[t]??t??`—`:r.get(e)?.fieldType===`DateTime`&&t?J(t):t??`—`)}</strong></div>`).join(``)}`}function Ae(e){return`
    <div class="detail-item"><small>假別</small><strong>${Y(e.leaveType??`尚未填寫`)}</strong></div>
    <div class="detail-item"><small>請假時數</small><strong>${e.leaveHours??`—`} 小時</strong></div>
    <div class="detail-item"><small>開始時間</small><strong>${J(e.startAt)}</strong></div>
    <div class="detail-item"><small>結束時間</small><strong>${J(e.endAt)}</strong></div>
    <div class="detail-item full"><small>請假事由</small><p>${Y(e.reason??`尚未填寫`)}</p></div>
  `}function je(e){return`
    <div class="detail-item full"><small>用途說明</small><p>${Y(e.purpose??`尚未填寫`)}</p></div>
    <div class="detail-item"><small>需求日期</small><strong>${Y(e.requiredDate??`—`)}</strong></div>
    <div class="detail-item"><small>建議供應商</small><strong>${Y(e.vendorName??`—`)}</strong></div>
    <div class="detail-item"><small>總金額</small><strong>NT$ ${At(e.totalAmount)}</strong></div>
    <div class="detail-item"><small>流程判斷</small><strong>依送出時的流程版本與欄位條件</strong></div>
    <div class="detail-item full"><small>採購明細</small><p>${e.items?.length?e.items.map(e=>`${Y(e.name)} × ${e.quantity} ${Y(e.unit)}`).join(`、`):`尚未建立明細`}</p></div>
  `}function Me(e){let t=e.withdrawal?`<section class="withdrawal-record"><h3>案件已撤回並結束</h3>
    <p>${Y(e.withdrawal.actorName)} · ${J(e.withdrawal.occurredAtUtc)}</p>
    <p>${Y(e.withdrawal.reason)}</p><p>原簽核紀錄保留，未完成工作已取消；重新申請請另建案件。</p></section>`:``;if(!e.rounds?.length)return t+U(`尚未產生簽核路線`,`草稿送出後，實際關卡會顯示在這裡。`);let n=new Map(e.rounds.flatMap(e=>e.tasks).map(e=>[e.taskId??e.id,e])),r=e.rounds.map(t=>`
        <div class="timeline-round">
          <h3>ROUND ${String(t.round).padStart(2,`0`)} / 第 ${t.round} 輪</h3>
          ${t.tasks.map(t=>`
                <div class="timeline-item ${Et(t.status)}">
                  <span class="timeline-dot"></span>
                  <div class="timeline-copy">
                    <strong>第 ${t.sequence} 關 · ${Y(t.stepName??`簽核`)}</strong>
                    <small>${Y(t.assigneeName)} · ${t.actions?.some(e=>e.actionType===`HandOff`)?`已交接`:t.status===`Cancelled`?`工作已取消`:q(t.status)}${t.completedAtUtc?` · ${J(t.completedAtUtc)}`:``}</small>
                      ${t.scheduledProxySettingId?`<p>${t.scheduledProxyDecision===`Applied`?`期間代理：原簽核人為 ${Y(t.scheduledProxyOriginalUserName)}`:t.scheduledProxyDecision===`ApplicantSkipped`?`代理人為申請人，保留原簽核人。`:`代理人已失效，保留原簽核人。`}</p>`:``}
                      ${t.status===`Waiting`?`<p>尚未輪到，啟用後起算期限。</p>`:t.dueAtUtc?`<p>${t.activatedAtUtc?`啟用：${J(t.activatedAtUtc)} · `:``}期限：${J(t.dueAtUtc)}</p>`:``}
                      ${t.delegatedFromTaskId?`<p>由 ${Y(n.get(t.delegatedFromTaskId)?.assigneeName??`上一位簽核人`)} ${n.get(t.delegatedFromTaskId)?.actions?.some(e=>e.actionType===`HandOff`)?`交接`:`轉簽`}</p>`:``}
                    ${(t.taskId??t.id)===e.lastReturnedTaskId?`<p>最近一次退回補件的關卡</p>`:``}
                    ${t.resubmittedFromTaskId?`<p>${t.restartedForConditionChange?`流程條件內容變更，從第一關重新簽核`:`補件重送，回原關卡續簽（如已正式交接，由接手人承接）`}</p>`:``}
                    ${(t.actions??[]).map(e=>`<p>${wt(e.actionType)} · ${Y(e.actorName)}${e.principalName?` → ${Y(e.principalName)}`:``}${e.comment?`：「${Y(e.comment)}」`:``}</p>`).join(``)}
                  </div>
                </div>
              `).join(``)}
        </div>
      `).join(``);return`
    ${e.workflowName?`<div class="workflow-snapshot">
            <span>流程快照</span>
            <strong>${Y(e.workflowName)} · v${e.workflowVersion}</strong>
          </div>`:``}
    ${t}
    ${e.assigneeHandoffs?.length?`<details class="workflow-snapshot"><summary>正式交接紀錄（${e.assigneeHandoffs.length}）</summary>${e.assigneeHandoffs.map(e=>`<p>${Y(e.previousUserName)} → ${Y(e.successorUserName)} · ${Y(e.actorName)} · ${J(e.createdAtUtc)}<br>${Y(e.reason)}</p>`).join(``)}</details>`:``}
    ${r}
  `}function Ne(e){return`
    <aside class="panel action-panel">
      <header class="panel-header">
        <div><h3>做出決定</h3><p>${Y(e.stepName??`第 ${e.sequence} 關`)} · 第 ${e.round} 輪</p></div>
      </header>
      <div class="action-panel-body">
        <p class="action-note">送出後會立即更新流程並通知下一位關係人。退回與駁回必須填寫原因。</p>
        <div class="action-grid">
          <button class="button button-teal" data-approval-action="approve">同意並送下一關</button>
          <button class="button button-amber" data-approval-action="return">退回補件</button>
          <button class="button button-danger" data-approval-action="reject">駁回</button>
          <button class="button button-quiet" data-approval-action="delegate">轉簽</button>
        </div>
      </div>
    </aside>
  `}function Pe(){if(!E.preview)try{let t=new e(sessionStorage).list(E.me.id);if(!t.length)return;T.root.insertAdjacentHTML(`afterbegin`,`<section class="panel">
      <h2>尚未確認的操作</h2><p>上次簽核可能已完成，請確認結果後再進行其他處理。</p>
      ${t.map((e,t)=>`<button class="button button-quiet" data-recover-approval="${t}">確認第 ${t+1} 筆操作結果</button>`).join(``)}
    </section>`),T.root.querySelectorAll(`[data-recover-approval]`).forEach(e=>{e.addEventListener(`click`,()=>{let n=t[Number(e.dataset.recoverApproval)];Fe({id:n.taskId,rowVersion:n.rowVersion},n.action)})})}catch(e){W(`無法讀取重試資料：${e.message}`,!0)}}async function Fe(t,n){t={...t,id:t.taskId??t.id};let r,i=null;if(!E.preview)try{r=new e(sessionStorage),i=r.read(E.me.id,t.id),i&&(n=i.action)}catch(e){W(`無法讀取重試資料：${e.message}`,!0);return}let a=i?JSON.parse(i.bodyJson):{},o={approve:[`同意這筆申請`,`同意`],return:[`退回申請人補件`,`退回補件`],reject:[`駁回並終止流程`,`確認駁回`],delegate:[`轉簽給另一位同仁`,`確認轉簽`]},s=n===`return`||n===`reject`,c=n===`delegate`,l=[];if(c&&!i)try{l=E.preview?O.directory:await z(`/api/users/directory?limit=30`)}catch(e){W(`無法載入轉簽對象：${e.message}`,!0);return}_t({title:o[n][0],body:`
      ${i?`<p role="status">上一次操作尚未確認結果，請重試以確認處理結果。重試會沿用原本內容。</p>`:``}
      ${c?`<div class="field">
              <label for="delegate-user-id">轉簽對象</label>
              <select id="delegate-user-id" name="delegateUserId" required ${i?`disabled`:``}>
                <option value="">請選擇同仁</option>
                ${i&&!l.some(e=>e.id===a.delegateUserId)?`<option value="${X(a.delegateUserId)}" selected>原轉簽對象</option>`:``}
                ${l.map(e=>`<option value="${X(e.id)}" ${e.id===a.delegateUserId?`selected`:``}>${Y(e.displayName)}｜${Y(e.organizationUnitName)}｜${Y(e.email)}</option>`).join(``)}
              </select>
              <small>僅列出目前啟用中的同仁。</small>
            </div>`:``}
      <div class="field">
        <label for="approval-comment">簽核意見${s?`（必填）`:`（選填）`}</label>
        <textarea id="approval-comment" name="comment" maxlength="1000" ${i?`disabled`:``} ${s?`required`:``} placeholder="${s?`請清楚說明原因`:`補充你的判斷依據`}">${Y(a.comment??``)}</textarea>
      </div>
    `,confirmLabel:i?`重試並確認結果`:o[n][1],danger:n===`reject`,onConfirm:async(e,a)=>{if(!e.reportValidity())return!1;if(E.preview)return yt(),W(`預覽：已執行「${o[n][1]}」`),!0;a.disabled=!0;let s=new FormData(e),c=n===`delegate`?{delegateUserId:s.get(`delegateUserId`),comment:s.get(`comment`)||null}:{comment:s.get(`comment`)||null};try{return i=r.begin(E.me.id,t.id,n,c,t.rowVersion),e.querySelectorAll(`textarea, select`).forEach(e=>{e.disabled=!0}),await z(`/api/tasks/${t.id}/${i.action}`,{method:`POST`,headers:{"Content-Type":`application/json`,"If-Match":`"${i.rowVersion}"`,"Idempotency-Key":i.key},body:i.bodyJson}),r.complete(E.me.id,t.id),i=null,yt(),W(`已${o[n][1]}`),j(`inbox`),!0}catch(s){return([422,428].includes(s.status)||s.status===409&&s.code===`concurrency_conflict`)&&(r.complete(E.me.id,t.id),i=null,e.querySelectorAll(`textarea, select`).forEach(e=>{e.disabled=!1})),W(i?`結果尚未確認：${s.message}。請重試以確認原操作結果。`:s.message,!0),a.textContent=i?`重試並確認結果`:o[n][1],a.disabled=!1,!1}}})}async function Ie(){V();try{Le(E.preview?[...O.workflows.Leave,...O.workflows.Purchase].map(e=>({...e,isActive:!0,isSelectable:!0,versions:[{id:`version-${e.id}`,versionNumber:e.publishedVersion,status:`Published`,steps:e.steps}]})):await z(`/api/admin/workflows/`))}catch(e){H(e,Ie)}}function Le(e){T.root.innerHTML=`
    <section class="workflow-studio">
      <header class="workflow-studio-head">
        <div>
          <p class="eyebrow">ROUTE LIBRARY / 路線庫</p>
          <h2>讓表單選擇路線，<br />讓路線讀懂欄位。</h2>
          <p>流程條件只使用表單公開的欄位，不把金額、假別或其他業務規則寫死在簽核引擎裡。</p>
        </div>
        <button class="button button-teal" id="new-workflow">建立流程</button>
      </header>
      <div class="workflow-library">
        ${e.length?e.map(Re).join(``):`<div class="empty-state panel">
                <strong>還沒有流程</strong>
                <p>建立第一條可重用的簽核路線，再發布給表單使用。</p>
              </div>`}
      </div>
    </section>
  `,document.querySelector(`#new-workflow`).addEventListener(`click`,()=>{F()}),document.querySelectorAll(`[data-edit-workflow]`).forEach(t=>{t.addEventListener(`click`,()=>{F(e.find(e=>e.id===t.dataset.editWorkflow))})}),document.querySelectorAll(`[data-publish-workflow]`).forEach(t=>{t.addEventListener(`click`,async()=>{t.disabled=!0;let n=e.find(e=>e.id===t.dataset.publishWorkflow);try{E.preview||await z(`/api/admin/workflows/${n.id}/versions/${t.dataset.version}/publish`,{method:`POST`,headers:Q(n.rowVersion)}),W(`流程已發布`),j(`workflows`)}catch(e){W(e.message,!0),Ht(T.root,e,`workflows`)||(t.disabled=!1)}})})}function Re(e){let t=e.versions?.[0],n=e.versions?.filter(e=>e.status===`Published`).sort((e,t)=>t.versionNumber-e.versionNumber)[0]??e.versions?.[0],r=n?.steps??[];return`
    <article class="panel workflow-card">
      <header>
        <div>
          <span>${Y(e.formType)}</span>
          <h3>${Y(e.name)}</h3>
          <p>${Y(e.code)} · ${n?`v${n.versionNumber} ${q(n.status)}`:`尚未發布`}</p>
        </div>
        <div class="workflow-flags">
          ${e.isDefault?`<b>預設</b>`:``}
          ${e.isSelectable?`<b>可選</b>`:``}
          ${e.isActive===!1?`<b>停用</b>`:``}
        </div>
      </header>
      <div class="route-blueprint">
        ${r.map((e,t)=>`
              ${t?`<i></i>`:``}
              <div>
                <small>${String(e.sequence).padStart(2,`0`)}</small>
                <strong>${Y(e.name)}</strong>
                <span>${Ke(e.assigneeType)}</span>
                ${e.conditionSummary||e.conditions?.length?`<em>條件進入</em>`:``}
              </div>`).join(``)}
      </div>
      <footer>
        <p>${Y(e.description??`尚未填寫流程說明`)}</p>
        ${t?.status===`Draft`?`<button class="text-button" data-publish-workflow="${e.id}" data-version="${t.id}">發布草稿 v${t.versionNumber}</button>`:``}
        <button class="text-button" data-edit-workflow="${e.id}">建立新版本 →</button>
      </footer>
    </article>
  `}async function F(e=null,t=null){B(`DESIGN / 簽核路線設計`,e?`建立流程新版本`:`建立簽核流程`),V();try{E.formDefinitions.length||(E.formDefinitions=E.preview?Z():await z(`/api/admin/forms/`));let n=e?.versions?.slice().sort((e,t)=>t.versionNumber-e.versionNumber)[0],r=t??e?.formType??`Leave`,[i,a]=E.preview?[Ge(r),O.directory]:await Promise.all([z(`/api/admin/workflows/fields?formType=${encodeURIComponent(r)}`),z(`/api/users/directory?limit=30`)]);ze(e,r,i,a,n?.steps?.length?n.steps:[{name:`直屬主管`,assigneeType:`DirectManager`,assigneeUserId:null,conditions:[]}])}catch(n){H(n,()=>F(e,t))}}function ze(e,t,n,r,i){T.root.innerHTML=`
    <form class="workflow-builder" id="workflow-builder">
      <section class="panel workflow-builder-meta">
        <div class="sheet-heading">
          <div>
            <p class="eyebrow">WORKFLOW BLUEPRINT / 流程藍圖</p>
            <h2>${e?`以目前版本建立新版本`:`建立一條可重用路線`}</h2>
            <p>關卡條件以表單欄位為來源；發布後，既有案件仍保留原版本快照。</p>
          </div>
          <span class="status status-draft">草稿</span>
        </div>
        <div class="sheet-section sheet-grid">
          <div class="field">
            <label for="workflow-code">流程代碼</label>
            <input id="workflow-code" name="code" required maxlength="40"
              ${e?`readonly`:``}
              value="${X(e?.code??``)}" placeholder="LEAVE-SPECIAL" />
          </div>
          <div class="field">
            <label for="workflow-name">流程名稱</label>
            <input id="workflow-name" name="name" required maxlength="120"
              value="${X(e?.name??``)}" placeholder="特殊請假流程" />
          </div>
          <div class="field">
            <label for="workflow-form-type">適用表單</label>
            <select id="workflow-form-type" name="formType" ${e?`disabled`:``}>
              ${G([[`Leave`,`請假申請`],[`Purchase`,`請購申請`],...E.formDefinitions.filter(e=>e.isActive&&e.versions.some(e=>e.status===`Published`)).map(e=>[e.code,`自訂｜${e.name}`])],t)}
            </select>
          </div>
          <div class="workflow-toggles">
            <label><input type="checkbox" name="isDefault" ${e?.isDefault?`checked`:``} /> 作為此表單預設流程</label>
            <label><input type="checkbox" name="isSelectable" ${e?.isSelectable===!1?``:`checked`} /> 允許系統整合指定此流程</label>
          </div>
          <div class="field full">
            <label for="workflow-description">流程說明</label>
            <textarea id="workflow-description" name="description" maxlength="500"
              placeholder="流程用途或適用情況">${Y(e?.description??``)}</textarea>
          </div>
        </div>
      </section>

      <section class="panel workflow-canvas">
        <header class="panel-header">
          <div><h3>簽核關卡</h3><p>由上到下依序執行；未符合條件的關卡會自動略過。</p></div>
          <button class="text-button" type="button" id="add-workflow-step">＋ 新增關卡</button>
        </header>
        <div id="workflow-step-list">
          ${i.map((e,t)=>Be(e,t,n,r)).join(``)}
        </div>
      </section>

      <footer class="editor-footer panel">
        <button class="button button-quiet" type="button" id="cancel-workflow">返回流程庫</button>
        <button class="button button-teal" type="submit">儲存並發布</button>
      </footer>
    </form>
  `,Ve(e,n,r)}function Be(e,t,n,r){let i=e.conditions?.[0]??null;return`
    <div class="workflow-step-editor" data-workflow-step>
      <div class="workflow-step-order">${String(t+1).padStart(2,`0`)}</div>
      <div class="workflow-step-fields">
        <div class="field">
          <label>關卡名稱</label>
          <input name="stepName" required maxlength="120"
            value="${X(e.name??``)}" placeholder="例如：人資複核" />
        </div>
        <div class="field">
          <label>簽核人規則</label>
          <select name="assigneeType">
            ${G([[`DirectManager`,`申請人的直屬主管`],[`DepartmentManager`,`申請部門主管`],[`RootOrganizationManager`,`最高組織主管`],[`SpecificUser`,`指定同仁`]],e.assigneeType??`DirectManager`)}
          </select>
        </div>
        <div class="field">
          <label>指定同仁（僅指定同仁規則）</label>
          <select name="assigneeUserId">
            <option value="">請選擇同仁</option>
            ${r.map(t=>`<option value="${t.id}" ${t.id===e.assigneeUserId?`selected`:``}>${Y(t.displayName)}｜${Y(t.organizationUnitName)}</option>`).join(``)}
          </select>
        </div>
      </div>
      <div class="workflow-condition-row">
        <span>進入條件</span>
        <select name="conditionField">
          <option value="">永遠進入此關卡</option>
          ${n.map(e=>`<option value="${e.key}" ${e.key===i?.fieldKey?`selected`:``}>${Y(e.displayName)}</option>`).join(``)}
        </select>
        <select name="conditionOperator">
          ${G([[`Equals`,`=`],[`NotEquals`,`≠`],[`GreaterThan`,`>`],[`GreaterThanOrEqual`,`≥`],[`LessThan`,`<`],[`LessThanOrEqual`,`≤`],[`Contains`,`包含`],[`IsEmpty`,`為空`],[`IsNotEmpty`,`不為空`]],i?.operator??`Equals`)}
        </select>
        <input name="conditionValue" value="${X(i?.comparisonValue??``)}" placeholder="比較值" />
      </div>
      <button type="button" class="remove-workflow-step" data-remove-workflow-step
        aria-label="移除關卡">×</button>
    </div>
  `}function Ve(e,t,n){let r=document.querySelector(`#workflow-builder`),i=document.querySelector(`#workflow-step-list`);document.querySelector(`#cancel-workflow`).addEventListener(`click`,()=>{j(`workflows`)}),document.querySelector(`#workflow-form-type`)?.addEventListener(`change`,e=>{F(null,e.currentTarget.value)}),document.querySelector(`#add-workflow-step`).addEventListener(`click`,()=>{let e=i.querySelectorAll(`[data-workflow-step]`).length;i.insertAdjacentHTML(`beforeend`,Be({name:``,assigneeType:`DepartmentManager`,conditions:[]},e,t,n)),He(),Ue()}),He(),Ue(),r.addEventListener(`submit`,async t=>{if(t.preventDefault(),!r.reportValidity())return;let n=r.querySelector(`[type='submit']`);n.disabled=!0;let i=!1;try{let t=We(r,e);if(E.preview){W(`預覽：流程新版本已發布`),j(`workflows`);return}let n=e?await z(`/api/admin/workflows/${e.id}/versions`,{method:`POST`,headers:{"Content-Type":`application/json`,...Q(e.rowVersion)},body:JSON.stringify(t)}):await z(`/api/admin/workflows/`,{method:`POST`,headers:{"Content-Type":`application/json`},body:JSON.stringify(t)});i=!0;let a=e?.id??n.id,o=e?n:n.versions.sort((e,t)=>t.versionNumber-e.versionNumber)[0];await z(`/api/admin/workflows/${a}/versions/${o.id}/publish`,{method:`POST`,headers:Q(o.definitionRowVersion??n.rowVersion)}),W(`流程已發布`),j(`workflows`)}catch(e){W(e.message,!0),Ht(r,e,`workflows`,i)||(n.disabled=!1)}})}function He(){document.querySelectorAll(`[data-remove-workflow-step]`).forEach(e=>{e.onclick=()=>{document.querySelectorAll(`[data-workflow-step]`).length===1?W(`流程至少需要一個關卡`,!0):(e.closest(`[data-workflow-step]`).remove(),document.querySelectorAll(`.workflow-step-order`).forEach((e,t)=>{e.textContent=String(t+1).padStart(2,`0`)}))}})}function Ue(){document.querySelectorAll(`[data-workflow-step]`).forEach(e=>{let t=e.querySelector(`[name='conditionField']`),n=e.querySelector(`[name='conditionOperator']`),r=e.querySelector(`[name='conditionValue']`),i=()=>{let i=!t.value;n.disabled=i,r.disabled=i||[`IsEmpty`,`IsNotEmpty`].includes(n.value),e.querySelector(`.workflow-condition-row`).classList.toggle(`is-unconditional`,i)};t.onchange=i,n.onchange=i,i()})}function We(e,t){let n=[...e.querySelectorAll(`[data-workflow-step]`)].map(e=>{let t=e.querySelector(`[name='conditionField']`).value,n=e.querySelector(`[name='conditionOperator']`).value;return{name:e.querySelector(`[name='stepName']`).value.trim(),assigneeType:e.querySelector(`[name='assigneeType']`).value,assigneeUserId:e.querySelector(`[name='assigneeUserId']`).value||null,conditions:t?[{fieldKey:t,operator:n,comparisonValue:[`IsEmpty`,`IsNotEmpty`].includes(n)?null:e.querySelector(`[name='conditionValue']`).value.trim()}]:[]}});return{...t?{}:{code:e.querySelector(`[name='code']`).value.trim(),formType:e.querySelector(`[name='formType']`).value},name:e.querySelector(`[name='name']`).value.trim(),description:e.querySelector(`[name='description']`).value.trim()||null,isDefault:e.querySelector(`[name='isDefault']`).checked,isSelectable:e.querySelector(`[name='isSelectable']`).checked,steps:n}}function Ge(e){let t=Z().find(t=>t.code===e);return t?t.versions[0].fields.filter(e=>e.isWorkflowReadable).map(e=>({key:e.key,displayName:e.label})):e===`Leave`?[{key:`leave.type`,displayName:`假別`},{key:`leave.hours`,displayName:`請假時數`},{key:`leave.startAt`,displayName:`開始時間`},{key:`leave.endAt`,displayName:`結束時間`}]:[{key:`purchase.totalAmount`,displayName:`請購總額`},{key:`purchase.requiredDate`,displayName:`需求日期`},{key:`purchase.vendorName`,displayName:`建議供應商`}]}function Ke(e){return{DirectManager:`直屬主管`,DepartmentManager:`部門主管`,RootOrganizationManager:`最高組織主管`,SpecificUser:`指定同仁`}[e]??e}function qe(e){e===`dynamic`?Ut():I(null,e===`leave`?`Leave`:`Purchase`)}async function Je(e){if(e===`Leave`)I(null,`Leave`);else try{E.availableForms=E.preview?Z().map(e=>({...e,publishedVersion:e.versions[0].versionNumber,fields:e.versions[0].fields})):await z(`/api/forms/available`);let t=E.availableForms.find(t=>t.code===e);if(!t)throw Error(`此差勤表單目前不可用，請聯絡系統管理員。`);$(t)}catch(e){W(e.message,!0)}}async function I(e,t){if(t===`Dynamic`)await Wt(e);else{E.activeView=`detail`,B(`EDIT / ${t===`Leave`?`請假表單`:`請購表單`}`,e?`編輯申請`:`建立${t===`Leave`?`請假`:`請購`}單`),V();try{let n=null,r=O.directory;E.editorWorkflows=E.preview?O.workflows[t]:[],e&&(n=E.preview?bt(e,t):await z(t===`Leave`?`/api/leave-requests/${e}`:`/api/purchase-requests/${e}`)),E.preview||([r,E.editorWorkflows]=await Promise.all([z(`/api/users/directory?limit=20`),z(`/api/workflows/available?formType=${t}`)]),t===`Leave`&&n?.delegateUserId&&!r.some(e=>e.id===n.delegateUserId)&&(r=[...await z(`/api/users/directory?id=${encodeURIComponent(n.delegateUserId)}&limit=1`),...r])),L(n,t,r)}catch(n){H(n,()=>I(e,t))}}}function L(e,t,n){let r=t===`Leave`;if(e&&![`Draft`,`Returned`].includes(e.status)){P(e.id,t,null);return}let i=n.find(t=>t.id===e?.delegateUserId),a=e?.items?.length?e.items:[{name:``,specification:``,quantity:1,unit:`個`,unitPrice:0}],o=!!(e?.workflowDefinitionId?E.editorWorkflows.find(t=>t.id===e.workflowDefinitionId):E.editorWorkflows.find(e=>e.isDefault&&e.isActive!==!1));T.root.innerHTML=`
    <div class="editor-layout">
      <form class="panel form-sheet" id="request-editor"
        data-request-id="${e?.id??``}"
        data-request-type="${t}"
        data-row-version="${e?.rowVersion??``}">
        <div class="sheet-heading">
          <div>
            <p class="eyebrow">${r?`LEAVE / 請假申請`:`PURCHASE / 請購申請`}</p>
            <h2>${Y(e?.requestNo??`尚未建立單號`)}</h2>
            <p>申請人 ${Y(E.me.displayName)} · ${Y(E.me.organizationUnitName)}</p>
          </div>
          <span class="status ${Tt(e?.status??`Draft`)}">${q(e?.status??`Draft`)}</span>
        </div>

        <ol class="form-route" aria-label="表單完成步驟">
          <li class="is-current"><span>01</span>填寫內容</li>
          <li class="${e?.id?`is-current`:``}"><span>02</span>附件安全</li>
          <li><span>03</span>確認送出</li>
        </ol>

        ${Ye(e)}
        ${r?Ze(e,i):Qe(e,a)}

        <section class="sheet-section" id="attachment-section">
          <div class="section-title">
            <div><span>03</span><h3>附件</h3></div>
            <p>PDF、JPG 或 PNG；單檔最多 10 MB</p>
          </div>
          ${et(e)}
        </section>

        <footer class="editor-footer">
          <button class="button button-quiet" type="button" id="cancel-editor">返回申請列表</button>
          <div>
            <button class="button button-quiet" type="button" id="save-draft">儲存草稿</button>
            <button class="button button-teal" type="button" id="submit-request" ${o?``:`disabled`}>確認並送出</button>
          </div>
        </footer>
      </form>

      <aside class="editor-aside">
        <section class="panel completion-card">
          <p class="eyebrow">FORM CHECK / 表單檢查</p>
          <strong id="editor-metric">${r?`0 小時`:`NT$ 0`}</strong>
          <p id="editor-metric-label">${r?`預估請假時數`:`請購明細總額`}</p>
          <div class="completion-track"><i id="completion-bar"></i></div>
          <small id="completion-copy">填寫內容後會即時檢查完成度</small>
        </section>
        <section class="panel editor-help">
          <h3>簽核路線</h3>
          <p>送出後由系統依表單預設流程派送；申請人不需要選擇簽核流程。</p>
        </section>
      </aside>
    </div>
  `;let s=document.querySelector(`#request-editor`);tt(s,e,t,n),R(s,t),Oe(e,t)}function Ye(e){let t=E.editorWorkflows,n=e?.workflowDefinitionId?t.find(t=>t.id===e.workflowDefinitionId):t.find(e=>e.isDefault&&e.isActive!==!1);return`
    <section class="sheet-section workflow-choice">
      <div class="section-title">
        <div><span>00</span><h3>簽核路線</h3></div>
        <p>系統依管理員設定自動派送</p>
      </div>
      <input type="hidden" name="workflowDefinitionId" value="${X(e?.workflowDefinitionId??``)}">
      ${n?`<div class="workflow-route-preview" id="workflow-route-preview">${Xe(n)}</div>`:`<div class="upload-gate"><strong>尚未設定預設簽核流程</strong><p>請聯絡管理員完成表單設定後再送出；申請人不需自行選擇流程。</p></div>`}
    </section>
  `}function Xe(e){return e?`
    <strong>${Y(e.name)}</strong>
    <small>${Y(e.description??`送出時依表單內容解析實際關卡`)}</small>
    <div class="workflow-route-line">
      ${e.steps.map((e,t)=>`
            ${t?`<i></i>`:``}
            <span title="${X(e.conditionSummary??`固定關卡`)}">
              <b>${String(e.sequence).padStart(2,`0`)}</b>
              ${Y(e.name)}
              ${e.conditionSummary?`<em>條件</em>`:``}
            </span>`).join(``)}
    </div>
  `:``}function Ze(e,t){return`
    <section class="sheet-section">
      <div class="section-title">
        <div><span>01</span><h3>請假內容</h3></div>
        <p>草稿可以先不完整，送出前會再次檢查</p>
      </div>
      <div class="sheet-grid">
        <div class="field">
          <label for="leave-type">假別</label>
          <select id="leave-type" name="leaveType">
            ${G([[``,`請選擇假別`],[`Annual`,`特休`],[`Personal`,`事假`],[`Sick`,`病假`],[`Official`,`公假`],[`Marriage`,`婚假`],[`Bereavement`,`喪假`]],e?.leaveType??``)}
          </select>
        </div>
        <div class="field">
          <label for="delegate-search">工作代理人</label>
          <div class="people-picker">
            <input id="delegate-search" autocomplete="off"
              value="${X(t?.displayName??``)}"
              placeholder="輸入姓名、Email 或部門" />
            <input type="hidden" name="delegateUserId" value="${X(e?.delegateUserId??``)}" />
            <div class="people-results" id="delegate-results" hidden></div>
          </div>
        </div>
        <div class="field">
          <label for="leave-start">開始時間（台北）</label>
          <input id="leave-start" type="datetime-local" name="startAt"
            value="${X(pt(e?.startAt))}" />
        </div>
        <div class="field">
          <label for="leave-end">結束時間（台北）</label>
          <input id="leave-end" type="datetime-local" name="endAt"
            value="${X(pt(e?.endAt))}" />
        </div>
        <div class="field full">
          <label for="leave-reason">請假事由</label>
          <textarea id="leave-reason" name="reason" maxlength="500"
            placeholder="請說明交接安排與必要資訊">${Y(e?.reason??``)}</textarea>
        </div>
      </div>
    </section>
  `}function Qe(e,t){return`
    <section class="sheet-section">
      <div class="section-title">
        <div><span>01</span><h3>請購用途</h3></div>
        <p>說明需要採購什麼，以及何時需要</p>
      </div>
      <div class="sheet-grid">
        <div class="field full">
          <label for="purchase-purpose">用途說明</label>
          <textarea id="purchase-purpose" name="purpose" maxlength="500"
            placeholder="例如：使用者研究訪談與行動測試">${Y(e?.purpose??``)}</textarea>
        </div>
        <div class="field">
          <label for="purchase-date">需求日期</label>
          <input id="purchase-date" type="date" name="requiredDate"
            value="${X(e?.requiredDate??``)}" />
        </div>
        <div class="field">
          <label for="purchase-vendor">建議供應商</label>
          <input id="purchase-vendor" name="vendorName" maxlength="200"
            value="${X(e?.vendorName??``)}" />
        </div>
      </div>
    </section>
    <section class="sheet-section">
      <div class="section-title">
        <div><span>02</span><h3>採購明細</h3></div>
        <button class="text-button" type="button" id="add-purchase-item">＋ 新增一筆</button>
      </div>
      <div class="purchase-items" id="purchase-items">
        ${t.map((e,t)=>$e(e,t)).join(``)}
      </div>
    </section>
  `}function $e(e,t){return`
    <div class="purchase-item" data-item-row>
      <div class="item-number">${String(t+1).padStart(2,`0`)}</div>
      <div class="field item-name">
        <label>品名</label>
        <input name="itemName" maxlength="200" value="${X(e.name??``)}" />
      </div>
      <div class="field item-spec">
        <label>規格</label>
        <input name="itemSpecification" maxlength="500" value="${X(e.specification??``)}" />
      </div>
      <div class="field item-quantity">
        <label>數量</label>
        <input name="itemQuantity" type="number" min="0.01" step="0.01" value="${e.quantity??1}" />
      </div>
      <div class="field item-unit">
        <label>單位</label>
        <input name="itemUnit" maxlength="20" value="${X(e.unit??`個`)}" />
      </div>
      <div class="field item-price">
        <label>預估單價</label>
        <input name="itemUnitPrice" type="number" min="0" step="1" value="${e.unitPrice??0}" />
      </div>
      <div class="item-total">
        <small>小計</small>
        <strong data-line-total>NT$ ${At((e.quantity??0)*(e.unitPrice??0))}</strong>
      </div>
      <button class="remove-item" type="button" data-remove-item aria-label="刪除此明細">×</button>
    </div>
  `}function et(e){if(!e?.id)return`
      <div class="upload-gate">
        <strong>先儲存草稿，再加入附件</strong>
        <p>建立單號後即可上傳，系統會自動進行安全掃描。</p>
      </div>
    `;let t=e.attachments??[];return`
    <label class="drop-zone" for="attachment-input">
      <input id="attachment-input" type="file" multiple accept=".pdf,.jpg,.jpeg,.png" />
      <span>＋</span>
      <strong>選擇附件</strong>
      <small>可一次選取多個檔案</small>
    </label>
    <div class="attachment-list">
      ${t.length?t.map(e=>`
                  <div class="attachment-row">
                    <span class="file-mark">${e.contentType===`application/pdf`?`PDF`:`IMG`}</span>
                    <div>
                      <strong>${Y(e.fileName)}</strong>
                      <small>${ht(e.size)} · ${gt(e.scanStatus)}</small>
                    </div>
                    <span class="scan-status scan-${e.scanStatus.toLowerCase()}">${gt(e.scanStatus)}</span>
                    <button type="button" data-delete-attachment="${e.id}" aria-label="刪除附件">×</button>
                  </div>
                `).join(``):`<p class="attachment-empty">目前沒有附件</p>`}
    </div>
  `}function tt(e,t,n,r){document.querySelector(`#cancel-editor`).addEventListener(`click`,()=>{j(`requests`)}),document.querySelector(`#save-draft`).addEventListener(`click`,async t=>{t.currentTarget.disabled=!0;try{await ot(e,n,r,!0)}finally{t.currentTarget.disabled=!1}}),document.querySelector(`#submit-request`).addEventListener(`click`,async t=>{t.currentTarget.disabled=!0;try{await ct(e,n,r)}finally{t.currentTarget.disabled=!1}}),e.addEventListener(`input`,()=>R(e,n)),n===`Leave`?nt(e,r):rt(e),document.querySelector(`#attachment-input`)?.addEventListener(`change`,async t=>{let i=[...t.currentTarget.files];i.length&&await ut(e,n,r,i)}),document.querySelectorAll(`[data-delete-attachment]`).forEach(t=>{t.addEventListener(`click`,async()=>{await dt(e,n,r,t.dataset.deleteAttachment)})})}function nt(e,t){let n=e.querySelector(`#delegate-search`),r=e.querySelector(`[name='delegateUserId']`),i=e.querySelector(`#delegate-results`),a,o=t=>{i.innerHTML=t.length?t.map(e=>`
              <button type="button" data-person-id="${e.id}" data-person-name="${X(e.displayName)}">
                <span>${Y(e.displayName)}</span>
                <small>${Y(e.organizationUnitName)} · ${Y(e.email)}</small>
              </button>
            `).join(``):`<p>找不到符合的啟用中同仁</p>`,i.hidden=!1,i.querySelectorAll(`[data-person-id]`).forEach(t=>{t.addEventListener(`click`,()=>{r.value=t.dataset.personId,n.value=t.dataset.personName,i.hidden=!0,R(e,`Leave`)})})};n.addEventListener(`focus`,()=>o(t)),n.addEventListener(`input`,()=>{r.value=``,clearTimeout(a),a=setTimeout(async()=>{let e=n.value.trim(),t=E.preview?O.directory.filter(t=>`${t.displayName} ${t.email} ${t.organizationUnitName}`.toLocaleLowerCase().includes(e.toLocaleLowerCase())):await z(`/api/users/directory?keyword=${encodeURIComponent(e)}&limit=20`);o(t)},220)}),document.addEventListener(`click`,e=>{e.target.closest(`.people-picker`)||(i.hidden=!0)})}function rt(e){let t=e.querySelector(`#purchase-items`);e.querySelector(`#add-purchase-item`).addEventListener(`click`,()=>{let n=t.querySelectorAll(`[data-item-row]`).length;t.insertAdjacentHTML(`beforeend`,$e({name:``,specification:``,quantity:1,unit:`個`,unitPrice:0},n)),it(e),R(e,`Purchase`)}),it(e)}function it(e){e.querySelectorAll(`[data-item-row]`).forEach(t=>{t.querySelector(`[data-remove-item]`).onclick=()=>{e.querySelectorAll(`[data-item-row]`).length===1?W(`請購單至少保留一筆明細`,!0):(t.remove(),e.querySelectorAll(`.item-number`).forEach((e,t)=>{e.textContent=String(t+1).padStart(2,`0`)}),R(e,`Purchase`))}})}function R(e,t){let n=document.querySelector(`#completion-bar`),r=document.querySelector(`#completion-copy`),i=document.querySelector(`#editor-metric`);if(!n||!i)return;let a=0,o=0;if(t===`Leave`){let t=[e.leaveType.value,e.startAt.value,e.endAt.value,e.reason.value.trim(),e.delegateUserId.value];a=t.filter(Boolean).length,o=t.length,i.textContent=`${mt(e.startAt.value,e.endAt.value)} 小時`}else{let t=[...e.querySelectorAll(`[data-item-row]`)];i.textContent=`NT$ ${At(t.reduce((e,t)=>{let n=(Number(t.querySelector(`[name='itemQuantity']`).value)||0)*(Number(t.querySelector(`[name='itemUnitPrice']`).value)||0);return t.querySelector(`[data-line-total]`).textContent=`NT$ ${At(n)}`,e+n},0))}`;let n=[e.purpose.value.trim(),e.requiredDate.value,t.length&&t.every(e=>e.querySelector(`[name='itemName']`).value.trim()&&e.querySelector(`[name='itemSpecification']`).value.trim()&&Number(e.querySelector(`[name='itemQuantity']`).value)>0&&e.querySelector(`[name='itemUnit']`).value.trim()&&Number(e.querySelector(`[name='itemUnitPrice']`).value)>=0)];a=n.filter(Boolean).length,o=n.length,document.querySelector(`#editor-metric-label`).textContent=`請購明細總額（送出時依流程條件判斷）`}let s=Math.round(a/o*100);n.style.width=`${s}%`,r.textContent=s===100?`必要內容已填寫，可進行送出檢查`:`必要內容完成 ${s}%`}function at(e,t){return t===`Leave`?{leaveType:e.leaveType.value||null,startAt:ft(e.startAt.value),endAt:ft(e.endAt.value),reason:e.reason.value.trim()||null,delegateUserId:e.delegateUserId.value||null,workflowDefinitionId:e.workflowDefinitionId?.value||null}:{purpose:e.purpose.value.trim()||null,requiredDate:e.requiredDate.value||null,vendorName:e.vendorName.value.trim()||null,workflowDefinitionId:e.workflowDefinitionId?.value||null,items:[...e.querySelectorAll(`[data-item-row]`)].map(e=>({name:e.querySelector(`[name='itemName']`).value.trim(),specification:e.querySelector(`[name='itemSpecification']`).value.trim(),quantity:Number(e.querySelector(`[name='itemQuantity']`).value),unit:e.querySelector(`[name='itemUnit']`).value.trim(),unitPrice:Number(e.querySelector(`[name='itemUnitPrice']`).value)}))}}async function ot(e,t,n,r){if(E.preview){let i=st(e,t);return i.id||=crypto.randomUUID(),i.requestNo||=`${t===`Leave`?`LEV`:`PUR`}-PREVIEW`,i.status=`Draft`,i.rowVersion=`AAAAAAAAPRE=`,r&&W(`預覽：草稿已儲存`),L(i,t,n),i}let i=e.dataset.requestId,a=at(e,t),o=t===`Leave`?`/api/leave-requests`:`/api/purchase-requests`,s=await z(i?`${o}/${i}`:`${o}/`,{method:i?`PUT`:`POST`,headers:{"Content-Type":`application/json`,...i?{"If-Match":`"${e.dataset.rowVersion}"`}:{}},body:JSON.stringify(a)});return r&&W(`草稿已儲存`),L(s,t,n),s}function st(e,t){let n=at(e,t);return{id:e.dataset.requestId,requestNo:e.querySelector(`.sheet-heading h2`).textContent,status:`Draft`,version:1,...n,leaveHours:t===`Leave`?mt(e.startAt.value,e.endAt.value):void 0,totalAmount:t===`Purchase`?n.items.reduce((e,t)=>e+t.quantity*t.unitPrice,0):void 0,requiresGeneralManager:t===`Purchase`?n.items.reduce((e,t)=>e+t.quantity*t.unitPrice,0)>5e4:void 0,attachments:[]}}async function ct(e,t,n){if(lt(e,t))try{let r=await ot(e,t,n,!1);if(E.preview){W(`預覽：申請已送出並建立簽核路線`),j(`requests`);return}await z(`/api/requests/${r.id}/submit`,{method:`POST`,headers:{"If-Match":`"${r.rowVersion}"`}}),W(`申請已送出`),j(`requests`)}catch(e){W(e.message,!0)}}function lt(e,t){let n=at(e,t);return t===`Leave`?!n.leaveType||!n.startAt||!n.endAt||!n.reason||!n.delegateUserId?(W(`請先填寫假別、起訖時間、事由與工作代理人`,!0),!1):new Date(n.endAt)<=new Date(n.startAt)?(W(`結束時間必須晚於開始時間`,!0),!1):!0:!n.purpose||!n.requiredDate||!n.items.length||n.items.some(e=>!e.name||!e.specification||!e.unit||e.quantity<=0||e.unitPrice<0)?(W(`請填寫用途、需求日期與完整採購明細`,!0),!1):!0}async function ut(e,t,n,r){let i=e.dataset.requestId;if(!i)W(`請先儲存草稿再上傳附件`,!0);else if(E.preview){let a=st(e,t);a.id=i,a.requestNo=e.querySelector(`.sheet-heading h2`).textContent,a.rowVersion=e.dataset.rowVersion,a.attachments=r.map(e=>({id:crypto.randomUUID(),fileName:e.name,contentType:e.type||`application/octet-stream`,size:e.size,scanStatus:`Clean`})),W(`預覽：${r.length} 個附件已通過安全掃描`),L(a,t,n)}else try{let a={id:i,rowVersion:e.dataset.rowVersion};for(let e of r){let n=new FormData;n.append(`file`,e),await z(`/api/requests/${i}/attachments`,{method:`POST`,headers:{"If-Match":`"${a.rowVersion}"`},body:n}),a=await z(t===`Leave`?`/api/leave-requests/${i}`:`/api/purchase-requests/${i}`)}W(`${r.length} 個附件已加入，正在進行安全掃描`),L(a,t,n)}catch(e){W(e.message,!0)}}async function dt(e,t,n,r){if(E.preview)W(`預覽：附件已刪除`);else try{let i=e.dataset.requestId;await z(`/api/requests/${i}/attachments/${r}`,{method:`DELETE`,headers:{"If-Match":`"${e.dataset.rowVersion}"`}});let a=await z(t===`Leave`?`/api/leave-requests/${i}`:`/api/purchase-requests/${i}`);W(`附件已刪除`),L(a,t,n)}catch(e){W(e.message,!0)}}function ft(e){return e?`${e}:00+08:00`:null}function pt(e){if(!e)return``;let t=new Intl.DateTimeFormat(`en-CA`,{timeZone:`Asia/Taipei`,year:`numeric`,month:`2-digit`,day:`2-digit`,hour:`2-digit`,minute:`2-digit`,hourCycle:`h23`}).formatToParts(new Date(e)).reduce((e,t)=>({...e,[t.type]:t.value}),{});return`${t.year}-${t.month}-${t.day}T${t.hour}:${t.minute}`}function mt(e,t){if(!e||!t)return 0;let n=new Date(`${e}:00+08:00`),r=new Date(`${t}:00+08:00`);if(r<=n)return 0;let i=0,a=new Date(n);for(a.setMinutes(Math.ceil(a.getMinutes()/30)*30,0,0);a<r;){let e=(a.getUTCHours()+8)%24,t=new Date(a.getTime()+288e5).getUTCDay();t>=1&&t<=5&&(e>=9&&e<12||e>=13&&e<18)&&(i+=.5),a.setMinutes(a.getMinutes()+30)}return i}function ht(e){return e<1048576?`${Math.max(1,Math.round(e/1024))} KB`:`${(e/1024/1024).toFixed(1)} MB`}function gt(e){return{Pending:`等待掃描`,Scanning:`掃描中`,Clean:`安全`,Infected:`偵測到風險`,Error:`掃描失敗`}[e]??e}function _t({title:e,body:t,confirmLabel:n,danger:r=!1,onConfirm:i}){T.modalRoot.innerHTML=`
    <div class="modal-backdrop" role="presentation">
      <section class="modal" role="dialog" aria-modal="true" aria-labelledby="modal-title">
        <header class="modal-header">
          <div><p class="eyebrow">CONFIRM / 確認操作</p><h2 id="modal-title">${Y(e)}</h2></div>
          <button class="icon-button" id="modal-close" aria-label="關閉">×</button>
        </header>
        <form id="modal-form">
          <div class="modal-body">${t}</div>
          <footer class="modal-footer">
            <button class="button button-quiet" type="button" id="modal-cancel">取消</button>
            <button class="button ${r?`button-danger`:`button-teal`}" type="submit">${Y(n)}</button>
          </footer>
        </form>
      </section>
    </div>
  `;let a=document.querySelector(`#modal-form`),o=()=>yt();document.querySelector(`#modal-close`).addEventListener(`click`,o),document.querySelector(`#modal-cancel`).addEventListener(`click`,o),document.querySelector(`.modal-backdrop`).addEventListener(`click`,e=>{e.target===e.currentTarget&&o()}),a.addEventListener(`submit`,async e=>{e.preventDefault(),await i(a,a.querySelector(`[type='submit']`))}),document.addEventListener(`keydown`,vt,{once:!0}),requestAnimationFrame(()=>{a.querySelector(`input, select, textarea, button`)?.focus()})}function vt(e){e.key===`Escape`&&yt()}function yt(){T.modalRoot.innerHTML=``}function bt(e,t){let n=O.requests.find(t=>t.id===e);return t===`Leave`?{id:e,requestNo:n?.requestNo??`LEV-20260724-C108A`,status:n?.status??`InReview`,rowVersion:n?.rowVersion??`AAAAAAAAB9I=`,leaveType:`Annual`,startAt:`2026-07-29T01:00:00Z`,endAt:`2026-07-29T10:00:00Z`,leaveHours:8,reason:n?.description??`家庭照護`,delegateUserId:O.directory[0].id,workflowDefinitionId:O.workflows.Leave[0].id,attachments:[]}:{id:e,requestNo:n?.requestNo??`PUR-20260725-A34D9`,status:n?.status??`InReview`,rowVersion:n?.rowVersion??`AAAAAAAAB9E=`,purpose:n?.description??`研究訪談用筆電`,requiredDate:`2026-08-15`,vendorName:`範例資訊有限公司`,totalAmount:n?.totalAmount??42800,requiresGeneralManager:(n?.totalAmount??42800)>5e4,workflowDefinitionId:O.workflows.Purchase[0].id,items:[{name:`筆記型電腦`,specification:`14 吋、16 GB 記憶體`,quantity:1,unit:`台`,unitPrice:36800},{name:`擴充基座`,specification:`USB-C 雙螢幕輸出`,quantity:1,unit:`組`,unitPrice:6e3}],attachments:[{id:`40000000-0000-0000-0000-000000000001`,fileName:`報價單.pdf`,contentType:`application/pdf`,size:248320,scanStatus:`Clean`}]}}function xt(e,t){return{requestId:e.id,requestNo:e.requestNo,requestType:t?.requestType??`Purchase`,status:e.status,workflowName:t?.requestType===`Leave`?`請假標準流程`:`請購標準流程`,workflowVersion:1,currentRound:1,rounds:[{round:1,tasks:[{id:`t-1`,sequence:1,stepName:`直屬主管`,assigneeName:t?E.me.displayName:`張志明`,status:t?`Pending`:`Approved`,createdAtUtc:`2026-07-25T01:22:00Z`,completedAtUtc:t?null:`2026-07-25T02:12:00Z`,actions:t?[]:[{actionType:`Approve`,actorName:`張志明`,comment:`預算與用途合理`}]},{id:`t-2`,sequence:2,stepName:`部門主管`,assigneeName:`周美玲`,status:`Waiting`,actions:[]}]}]}}async function z(e,t={}){let n=await St(e,t);return n.status===204?null:n.json()}async function St(e,t={}){let n=new Headers(t.headers??{}),r=(t.method??`GET`).toUpperCase();!E.preview&&![`GET`,`HEAD`,`OPTIONS`,`TRACE`].includes(r)&&E.csrfToken&&n.set(`X-CSRF-TOKEN`,E.csrfToken);let i=await fetch(e,{...t,headers:n,credentials:`same-origin`});if(!i.ok){let e=null;try{e=await i.clone().json()}catch{}let t=Error(await Ct(i));throw t.status=i.status,t.code=e?.code,t.errors=e?.errors,t}return i}async function Ct(e){try{let t=await e.json();if(t.errors)return Object.values(t.errors).flat().join(` `);if(t.detail)return t.detail;if(t.title)return t.title;if(t.message)return t.message}catch{}return`操作未完成（HTTP ${e.status}）`}function B(e,t){T.kicker.textContent=e,T.kicker.hidden=!e,T.title.textContent=t}function V(){T.root.innerHTML=`
    <div class="loading-state">
      <div class="loading-line" aria-label="載入中"></div>
    </div>
  `}function H(e,t){console.error(e),T.root.innerHTML=`
    <div class="error-state">
      <strong>這個畫面目前無法載入</strong>
      <p>${Y(e.message)}</p>
      <button class="button button-quiet" id="retry-view">再試一次</button>
    </div>
  `,document.querySelector(`#retry-view`).addEventListener(`click`,t)}function U(e,t){return`
    <div class="empty-state">
      <strong>${Y(e)}</strong>
      <p>${Y(t)}</p>
    </div>
  `}function W(e,t=!1){let n=document.createElement(`div`);n.className=`toast${t?` is-error`:``}`,n.textContent=e,T.toastRegion.append(n),window.setTimeout(()=>n.remove(),4200)}function G(e,t){return e.map(([e,n])=>`<option value="${X(e)}" ${e===t?`selected`:``}>${Y(n)}</option>`).join(``)}function K(e){return{Leave:`請假申請`,Purchase:`請購申請`,Dynamic:`自訂表單`}[e]??e}function q(e){return{Draft:`草稿`,InReview:`簽核中`,Returned:`退回補件`,Approved:`已核准`,Rejected:`已駁回`,Cancelled:`已撤回`,Pending:`待處理`,Waiting:`等待中`,Completed:`已完成`,Delegated:`已轉簽`}[e]??e}function wt(e){return{Approve:`同意`,Return:`退回`,Reject:`駁回`,Delegate:`轉簽`,HandOff:`管理員交接`}[e]??e}function Tt(e){return e===`Approved`||e===`Completed`?`status-approved`:e===`Returned`?`status-returned`:e===`Rejected`?`status-rejected`:e===`Draft`?`status-draft`:``}function Et(e){return[`Approved`,`Rejected`,`Returned`,`Delegated`,`Completed`].includes(e)?`is-complete`:e===`Pending`?`is-current`:``}function Dt(e){return Array.from(e??`—`).filter(e=>e.trim()).slice(-2).join(``)}function J(e){return e?new Intl.DateTimeFormat(`zh-TW`,{timeZone:`Asia/Taipei`,year:`numeric`,month:`2-digit`,day:`2-digit`,hour:`2-digit`,minute:`2-digit`,hour12:!1}).format(new Date(e)):`—`}function Ot(){let e=Object.fromEntries(new Intl.DateTimeFormat(`en-CA`,{timeZone:`Asia/Taipei`,year:`numeric`,month:`2-digit`,day:`2-digit`}).formatToParts(new Date).map(e=>[e.type,e.value]));return e.year+`-`+e.month+`-`+e.day}function kt(e){return e?new Intl.DateTimeFormat(`zh-TW`,{timeZone:`Asia/Taipei`,month:`2-digit`,day:`2-digit`}).format(new Date(e)):`—`}function At(e){return e==null?`—`:new Intl.NumberFormat(`zh-TW`,{maximumFractionDigits:2}).format(e)}function jt(){let e=()=>{T.clock.textContent=new Intl.DateTimeFormat(`zh-TW`,{timeZone:`Asia/Taipei`,month:`2-digit`,day:`2-digit`,weekday:`short`,hour:`2-digit`,minute:`2-digit`,hour12:!1}).format(new Date)};e(),window.setInterval(e,3e4)}function Y(e){return String(e??``).replaceAll(`&`,`&amp;`).replaceAll(`<`,`&lt;`).replaceAll(`>`,`&gt;`).replaceAll(`"`,`&quot;`).replaceAll(`'`,`&#039;`)}function X(e){return Y(e)}var Mt=[[`ShortText`,`單行文字`],[`LongText`,`多行文字`],[`Number`,`數字`],[`Date`,`日期`],[`DateTime`,`日期與時間`],[`SingleChoice`,`單選`],[`YesNo`,`是／否`]];function Z(){let e={id:`80000000-0000-0000-0000-000000000001`,code:`REMOTE-WORK`,name:`遠端工作申請`,description:`申請特定日期於公司外工作，並留下聯絡與工作安排。`,isActive:!0,versions:[{id:`81000000-0000-0000-0000-000000000001`,versionNumber:2,status:`Published`,fields:[{key:`workDate`,label:`遠端日期`,fieldType:`Date`,isRequired:!0,isWorkflowReadable:!0,options:[]},{key:`location`,label:`工作地點`,fieldType:`ShortText`,isRequired:!0,isWorkflowReadable:!1,options:[]},{key:`plan`,label:`工作計畫`,fieldType:`LongText`,isRequired:!0,isWorkflowReadable:!1,options:[]}]}],workflows:[{workflowDefinitionId:`70000000-0000-0000-0000-000000000003`,workflowName:`遠端工作標準流程`,isDefault:!0,isSelectable:!0}]},t=(e,t)=>({workflowDefinitionId:e,workflowName:t,isDefault:!0,isSelectable:!0});return[...[{code:`ATTENDANCE-OVERTIME`,name:`加班申請`,description:`填寫預計加班時段與工作內容，由直屬主管簽核。`,workflow:t(`70000000-0000-0000-0000-000000000041`,`加班申請主管簽核`),fields:[[`startat`,`預計開始時間`,`DateTime`,`請依台灣時間填寫。`],[`endat`,`預計結束時間`,`DateTime`,`請依台灣時間填寫。`],[`reason`,`工作內容與原因`,`LongText`,`核准不代表實際出勤或核算時數。`]]},{code:`ATTENDANCE-TRAVEL`,name:`出差申請`,description:`填寫出差期間、地點與目的，由直屬主管簽核。`,workflow:t(`70000000-0000-0000-0000-000000000042`,`出差申請主管簽核`),fields:[[`startdate`,`開始日期`,`Date`],[`enddate`,`結束日期`,`Date`],[`destination`,`出差地點`,`ShortText`],[`purpose`,`出差目的與工作內容`,`LongText`]]},{code:`ATTENDANCE-PUNCH-CORRECTION`,name:`漏打卡／出勤更正`,description:`申請補登一筆漏打卡紀錄；核准後新增更正事件，原始打卡不會被覆寫。`,workflow:t(`70000000-0000-0000-0000-000000000043`,`漏打卡更正主管簽核`),fields:[[`occurredat`,`應記錄時間`,`DateTime`,`請依台灣時間填寫。`],[`punchtype`,`打卡類型`,`SingleChoice`,null,[`ClockIn`,`ClockOut`]],[`reason`,`更正原因`,`LongText`]]}].map((e,t)=>({id:`80000000-0000-0000-0000-00000000000${t+2}`,code:e.code,name:e.name,description:e.description,isActive:!0,versions:[{id:`81000000-0000-0000-0000-00000000000${t+2}`,versionNumber:1,status:`Published`,fields:e.fields.map(([e,t,n,r,i],a)=>({key:e,label:t,fieldType:n,isRequired:!0,isWorkflowReadable:!1,helpText:r,options:i??[],sequence:a+1}))}],workflows:[e.workflow]})),e]}async function Nt(){V();try{E.formDefinitions=E.preview?Z():await z(`/api/admin/forms/`),Pt()}catch(e){H(e,Nt)}}function Pt(){T.root.innerHTML=`
    <section class="form-studio">
      <header class="form-studio-head">
        <div>
          <p class="eyebrow">FORM LIBRARY / 表單庫</p>
          <h2>把申請需求做成可重複使用的表單</h2>
          <p>欄位、必填規則與簽核流程各自版本化；已送出的案件永遠保留當時版本。</p>
        </div>
        <button class="button button-teal" id="new-form-definition">建立表單</button>
      </header>
      <div class="form-library">
        ${E.formDefinitions.length?E.formDefinitions.map(Ft).join(``):U(`尚未建立自訂表單`,`先建立第一份表單，發布後即可提供同仁填寫。`)}
      </div>
    </section>`,document.querySelector(`#new-form-definition`).addEventListener(`click`,()=>It()),document.querySelectorAll(`[data-edit-form]`).forEach(e=>{e.addEventListener(`click`,()=>It(E.formDefinitions.find(t=>t.id===e.dataset.editForm)))}),document.querySelectorAll(`[data-fill-form]`).forEach(e=>{e.addEventListener(`click`,()=>$(E.formDefinitions.find(t=>t.id===e.dataset.fillForm)))}),document.querySelectorAll(`[data-publish-form]`).forEach(e=>{e.addEventListener(`click`,async()=>{e.disabled=!0;try{let t=E.formDefinitions.find(t=>t.id===e.dataset.publishForm);E.preview||await z(`/api/admin/forms/${e.dataset.publishForm}/versions/${e.dataset.version}/publish`,{method:`POST`,headers:Q(t.rowVersion)}),W(`表單已發布`),j(`forms`)}catch(t){W(t.message,!0),Ht(T.root,t,`forms`)||(e.disabled=!1)}})})}function Ft(e){let t=e.versions.find(e=>e.status===`Published`),n=e.versions[0];return`
    <article class="panel form-definition-card">
      <div class="form-card-index">${Y(e.code)}</div>
      <div class="form-card-body">
        <div class="form-card-title">
          <div><h3>${Y(e.name)}</h3>
          <p>${Y(e.description??`尚未提供說明`)}</p></div>
          <span class="status ${t?`status-approved`:`status-draft`}">
            ${t?`已發布 v${t.versionNumber}`:`草稿`}
          </span>
        </div>
        <div class="form-schema-strip">
          ${(t??n)?.fields?.slice(0,5).map(e=>`<span><i>${qt(e.fieldType)}</i>${Y(e.label)}</span>`).join(``)??``}
        </div>
        <div class="form-card-meta">
          <span>${(t??n)?.fields?.length??0} 個欄位</span>
          <span>${e.workflows.length} 條流程</span>
          <span>版本 ${e.versions.length}</span>
          ${n?.status===`Draft`?`<span>待發布 v${n.versionNumber}：${Y(n.name??e.name)}</span>`:``}
        </div>
        <footer>
          ${t?`<button class="text-button" data-fill-form="${e.id}">填寫表單 →</button>`:`<span></span>`}
          ${n?.status===`Draft`?`<button class="text-button" data-publish-form="${e.id}" data-version="${n.id}">發布草稿 v${n.versionNumber}</button>`:``}
          <button class="text-button" data-edit-form="${e.id}">建立新版本 →</button>
        </footer>
      </div>
    </article>`}async function It(e=null){E.activeView=`forms`,B(`FORM CANVAS / 表單畫布`,e?`建立新版本`:`建立表單`),V();try{let t=e?.code,n=t&&!E.preview?await z(`/api/admin/workflows/?formType=${encodeURIComponent(t)}`):[],r=e?.versions?.[0]?.fields??[{key:`subject`,label:`申請主旨`,fieldType:`ShortText`,isRequired:!0,isWorkflowReadable:!1,helpText:``,options:[]}],i=e?.versions?.[0];Lt(e&&i?{...e,name:i.name??e.name,description:Object.hasOwn(i,`description`)?i.description:e.description,workflows:i.workflows??e.workflows}:e,r,n)}catch(t){H(t,()=>It(e))}}function Lt(e,t,n){T.root.innerHTML=`
    <form id="form-builder" class="form-builder">
      <section class="panel form-builder-meta">
        <div>
          <p class="eyebrow">FORM IDENTITY / 表單識別</p>
          <h2>${e?`以既有版本建立新稿`:`命名這份表單`}</h2>
        </div>
        <div class="sheet-grid">
          <div class="field"><label>表單代碼</label>
            <input name="code" maxlength="40" required pattern="[A-Za-z][A-Za-z0-9-]+"
              ${e?`readonly`:``} value="${X(e?.code??``)}"
              placeholder="REMOTE-WORK" /></div>
          <div class="field"><label>表單名稱</label>
            <input name="name" maxlength="120" required
              value="${X(e?.name??``)}" placeholder="遠端工作申請" /></div>
          <div class="field full"><label>使用說明</label>
            <textarea name="description" maxlength="500"
              placeholder="讓填表人知道何時使用這份表單。">${Y(e?.description??``)}</textarea></div>
        </div>
      </section>
      <div class="form-workbench">
        <aside class="panel field-toolbox">
          <p class="eyebrow">FIELD KIT / 欄位工具</p>
          <h3>加入欄位</h3>
          ${Mt.map(([e,t])=>`<button type="button" data-add-form-field="${e}">
              <i>${qt(e)}</i><span>${t}<small>${Jt(e)}</small></span>
            </button>`).join(``)}
        </aside>
        <section class="panel form-canvas">
          <div class="canvas-ruler"><span>A4 / LIVE PREVIEW</span><i></i></div>
          <header>
            <small>${Y(e?.code??`NEW-FORM`)}</small>
            <h2 id="canvas-form-name">${Y(e?.name??`未命名表單`)}</h2>
            <p>請依序完成下列欄位。</p>
          </header>
          <div id="form-field-canvas">
            ${t.map((e,t)=>Rt(e,t)).join(``)}
          </div>
          <button type="button" class="canvas-add" data-add-form-field="ShortText">＋ 在表尾加入欄位</button>
        </section>
        <aside class="panel form-release-panel">
          <p class="eyebrow">RELEASE / 發布設定</p>
          <h3>這份表單走哪些流程？</h3>
          ${e?n.length?`<div class="workflow-binding-list">${n.map(t=>`<label><input type="checkbox" name="workflowIds" value="${t.id}"
                    ${e.workflows.some(e=>e.workflowDefinitionId===t.id)?`checked`:``} />
                    <span>${Y(t.name)}<small>${t.code}</small></span></label>`).join(``)}</div>
                <label class="default-workflow-field">預設流程
                  <select name="defaultWorkflowId"><option value="">不指定</option>
                    ${n.map(t=>`<option value="${t.id}" ${e.workflows.some(e=>e.workflowDefinitionId===t.id&&e.isDefault)?`selected`:``}>${Y(t.name)}</option>`).join(``)}
                  </select></label>`:`<div class="release-note"><strong>尚無適用流程</strong><p>先發布表單，再到流程設定建立適用「${Y(e.code)}」的流程；之後回來建立新版本即可綁定。</p></div>`:`<div class="release-note"><strong>先取得表單代碼</strong><p>第一次發布後，流程設計器就能讀取標記為「可供流程判斷」的欄位。</p></div>`}
          <div class="version-safety"><span>◉</span><p><strong>版本快照已開啟</strong><small>發布不會覆蓋歷史案件。</small></p></div>
        </aside>
      </div>
      <footer class="form-builder-actions">
        <button type="button" class="button button-quiet" id="cancel-form-builder">返回表單庫</button>
        <button type="submit" name="releaseAction" value="draft" class="button button-quiet">儲存草稿</button>
        <button type="submit" name="releaseAction" value="publish" class="button button-teal">儲存並發布</button>
      </footer>
    </form>`,zt(e)}function Rt(e,t){return`
    <article class="form-field-editor" data-form-field>
      <div class="field-grip" title="欄位順序">${String(t+1).padStart(2,`0`)}</div>
      <div class="field-editor-main">
        <div class="field-editor-line">
          <input name="fieldLabel" required maxlength="120" value="${X(e.label)}" aria-label="欄位名稱" />
          <select name="fieldType" aria-label="欄位類型">${G(Mt,e.fieldType)}</select>
          <button type="button" data-remove-form-field aria-label="移除欄位">×</button>
        </div>
        <div class="field-editor-settings">
          <label>鍵值 <input name="fieldKey" required value="${X(e.key)}"
            pattern="[A-Za-z][A-Za-z0-9_]*" /></label>
          <label>提示 <input name="fieldHelp" maxlength="300" value="${X(e.helpText??``)}" /></label>
          <label class="field-check"><input type="checkbox" name="fieldRequired" ${e.isRequired?`checked`:``} /> 必填</label>
          <label class="field-check"><input type="checkbox" name="fieldWorkflow" ${e.isWorkflowReadable?`checked`:``} /> 可供流程判斷</label>
        </div>
        <div class="choice-options ${e.fieldType===`SingleChoice`?``:`is-hidden`}">
          <label>選項（每行一個）<textarea name="fieldOptions">${Y((e.options??[]).join(`
`))}</textarea></label>
        </div>
      </div>
    </article>`}function zt(e){let t=document.querySelector(`#form-builder`),n=document.querySelector(`#form-field-canvas`);t.name.addEventListener(`input`,()=>{document.querySelector(`#canvas-form-name`).textContent=t.name.value||`未命名表單`}),document.querySelector(`#cancel-form-builder`).addEventListener(`click`,()=>j(`forms`)),document.querySelectorAll(`[data-add-form-field]`).forEach(e=>{e.addEventListener(`click`,()=>{let t=e.dataset.addFormField,r=n.querySelectorAll(`[data-form-field]`).length;n.insertAdjacentHTML(`beforeend`,Rt({key:`field${r+1}`,label:`新欄位`,fieldType:t,isRequired:!1,isWorkflowReadable:!1,helpText:``,options:t===`SingleChoice`?[`選項一`,`選項二`]:[]},r)),Bt(n)})}),Bt(n),t.addEventListener(`submit`,async n=>{n.preventDefault();let r=n.submitter?.value!==`draft`,i=[...t.querySelectorAll(`[type='submit']`)];i.forEach(e=>{e.disabled=!0});let a=!1;try{let n=Vt(t);if(E.preview){W(r?`預覽模式：表單已發布`:`預覽模式：草稿已儲存`),j(`forms`);return}let i=e?await z(`/api/admin/forms/${e.id}/versions`,{method:`POST`,headers:{"Content-Type":`application/json`,...Q(e.rowVersion)},body:JSON.stringify(n)}):await z(`/api/admin/forms/`,{method:`POST`,headers:{"Content-Type":`application/json`},body:JSON.stringify(n)});a=!0;let o=e?.id??i.id,s=e?i:i.versions.find(e=>e.status===`Draft`);r&&await z(`/api/admin/forms/${o}/versions/${s.id}/publish`,{method:`POST`,headers:Q(s.definitionRowVersion??i.rowVersion)}),W(r?`表單已發布`:`草稿已儲存，正式表單維持原版本`),j(`forms`)}catch(e){W(e.message,!0),Ht(t,e,`forms`,a)}finally{i.forEach(e=>{e.disabled=t.dataset.definitionReloadRequired===`true`})}})}function Bt(e){e.querySelectorAll(`[data-form-field]`).forEach(t=>{t.querySelector(`[data-remove-form-field]`).onclick=()=>{e.querySelectorAll(`[data-form-field]`).length===1?W(`表單至少需要一個欄位。`,!0):(t.remove(),e.querySelectorAll(`.field-grip`).forEach((e,t)=>{e.textContent=String(t+1).padStart(2,`0`)}))},t.querySelector(`[name='fieldType']`).onchange=e=>{t.querySelector(`.choice-options`).classList.toggle(`is-hidden`,e.currentTarget.value!==`SingleChoice`)}})}function Vt(e){let t=[...e.querySelectorAll(`[name='workflowIds']:checked`)].map(e=>e.value);return{code:e.code.value.trim().toUpperCase(),name:e.name.value.trim(),description:e.description.value.trim()||null,fields:[...e.querySelectorAll(`[data-form-field]`)].map(e=>({key:e.querySelector(`[name='fieldKey']`).value.trim(),label:e.querySelector(`[name='fieldLabel']`).value.trim(),fieldType:e.querySelector(`[name='fieldType']`).value,isRequired:e.querySelector(`[name='fieldRequired']`).checked,isWorkflowReadable:e.querySelector(`[name='fieldWorkflow']`).checked,helpText:e.querySelector(`[name='fieldHelp']`).value.trim()||null,options:e.querySelector(`[name='fieldType']`).value===`SingleChoice`?e.querySelector(`[name='fieldOptions']`).value.split(`
`).map(e=>e.trim()).filter(Boolean):[]})),workflowDefinitionIds:t,defaultWorkflowDefinitionId:e.defaultWorkflowId?.value||null}}function Q(e){return e?{"If-Match":`"${e}"`}:{}}function Ht(e,t,n,r=!1){if(e.querySelector(`[data-compatibility-errors]`)?.remove(),t.code===`workflow_incompatible`){let n=Object.values(t.errors??{}).flat();e.insertAdjacentHTML(`afterbegin`,`<section class="panel" data-compatibility-errors role="alert">
      <h3>表單與簽核流程不相容</h3>
      <ul>${n.map(e=>`<li>${Y(e)}</li>`).join(``)}</ul>
      <p>請修正欄位或條件；表單如需改用不同欄位型別，可建立另一條相容流程後重新綁定。</p>
    </section>`)}return!r&&![`concurrency_conflict`,`version_required`,`invalid_version`].includes(t.code)?!1:(e.dataset.definitionReloadRequired=`true`,e.querySelector(`[data-definition-reload]`)||(e.insertAdjacentHTML(`afterbegin`,`<section class="panel" data-definition-reload role="alert">
      <p>${r?`草稿已儲存，發布尚未確認。請返回列表確認版本狀態，再決定是否發布。`:`設定已更新，請先複製需要保留的編輯內容，再載入最新資料後操作。`}</p>
      <button type="button" class="button button-quiet">返回並載入最新設定</button>
    </section>`),e.querySelector(`[data-definition-reload] button`).addEventListener(`click`,()=>j(n))),!0)}async function Ut(){E.activeView=`forms`,B(`AVAILABLE FORMS / 可用表單`,`選擇自訂表單`),V();try{E.availableForms=E.preview?Z().map(e=>({...e,publishedVersion:e.versions[0].versionNumber,fields:e.versions[0].fields})):await z(`/api/forms/available`),T.root.innerHTML=`
      <section class="available-forms">
        <header><p class="eyebrow">START A REQUEST / 建立申請</p>
          <h2>選擇要填寫的表單</h2><p>每張表單都已連接發布中的簽核流程。</p></header>
        <div class="form-library">
          ${E.availableForms.map(e=>`
            <button class="panel available-form-card" data-open-dynamic="${e.id}">
              <span>${Y(e.code)}</span><h3>${Y(e.name)}</h3>
              <p>${Y(e.description??``)}</p>
              <footer><small>${e.fields.length} 個欄位 · v${e.publishedVersion}</small><b>開始填寫 →</b></footer>
            </button>`).join(``)}
        </div>
      </section>`,document.querySelectorAll(`[data-open-dynamic]`).forEach(e=>e.addEventListener(`click`,()=>$(E.availableForms.find(t=>t.id===e.dataset.openDynamic))))}catch(e){H(e,Ut)}}async function Wt(e){V();try{if(E.preview){let e=Z()[0];$(e);return}$(null,await z(`/api/dynamic-requests/${e}`))}catch(t){H(t,()=>Wt(e))}}function $(e,t=null){if(t&&![`Draft`,`Returned`].includes(t.status)){P(t.id,`Dynamic`,null);return}if(t)e={id:t.formDefinitionId,code:t.formCode,name:t.formName,description:t.description,formVersionId:t.formVersionId,publishedVersion:t.formVersion,fields:t.fields,workflows:t.workflows};else if(e.versions){let t=e.versions.find(e=>e.status===`Published`);t&&(e={...e,...t,id:e.id,name:t.name??e.name,description:Object.hasOwn(t,`description`)?t.description:e.description,workflows:t.workflows??e.workflows,formVersionId:t.id,publishedVersion:t.versionNumber})}E.activeView=`detail`,B(`FORM / ${e.code}`,e.name);let n=e.fields??e.versions?.find(e=>e.status===`Published`)?.fields??[],r=e.workflows??[],i=t?.workflowDefinitionId?r.find(e=>e.workflowDefinitionId===t.workflowDefinitionId):r.find(e=>e.isDefault&&e.isAvailable!==!1),a=!!(i&&i.isAvailable!==!1);T.root.innerHTML=`
    <div class="dynamic-editor-layout">
      <form class="panel dynamic-form-sheet" id="dynamic-request-editor"
        data-id="${t?.id??``}" data-row-version="${t?.rowVersion??``}">
        <header class="dynamic-form-head">
          <div><p class="eyebrow">${Y(e.code)} / v${e.publishedVersion??t?.formVersion??``}</p>
          <h2>${Y(e.name)}</h2>
          <p>${Y(e.description??`請完成以下欄位。`)}</p></div>
          <span class="status status-draft">${q(t?.status??`Draft`)}</span>
        </header>
        <div class="dynamic-field-list">
          ${n.map((e,n)=>Gt(e,t?.values?.[e.key],n)).join(``)}
        </div>
        <section class="dynamic-workflow-choice">
          <div><p class="eyebrow">APPROVAL ROUTE / 簽核路線</p><h3>系統依表單設定自動派送</h3></div>
          <input type="hidden" name="workflowDefinitionId" value="${X(t?.workflowDefinitionId??``)}">
          ${i&&i.isAvailable!==!1?`<div class="dynamic-workflow-summary"><span>本表單預設流程</span><strong>${Y(i.workflowName)}</strong><small>申請人無須挑選，送出後依此流程開始簽核。</small></div>`:`<p class="field-error">${t?.workflowDefinitionId?`此草稿原指定的簽核流程目前無法使用，請聯絡管理員確認流程設定。`:`管理員尚未設定可用的預設簽核流程，請聯絡管理員完成設定後再送出。`}</p>`}
        </section>
        <footer class="editor-footer">
          <button type="button" class="button button-quiet" id="cancel-dynamic">返回表單列表</button>
          <div><button type="button" class="button button-quiet" id="save-dynamic">儲存草稿</button>
          <button type="button" class="button button-teal" id="submit-dynamic" ${a?``:`disabled`}>送出申請</button></div>
        </footer>
      </form>
      <aside class="panel dynamic-form-guide">
        <p class="eyebrow">FORM MAP / 欄位地圖</p><strong>${n.length}</strong><span>個欄位</span>
        <ol>${n.map((e,t)=>`<li><span>${String(t+1).padStart(2,`0`)}</span>${Y(e.label)}${e.isRequired?`<b>必填</b>`:``}</li>`).join(``)}</ol>
      </aside>
    </div>`;let o=document.querySelector(`#dynamic-request-editor`);document.querySelector(`#cancel-dynamic`).addEventListener(`click`,Ut),document.querySelector(`#save-dynamic`).addEventListener(`click`,()=>Kt(o,e,n,!1)),document.querySelector(`#submit-dynamic`).addEventListener(`click`,()=>Kt(o,e,n,!0)),Oe(t,`Dynamic`)}function Gt(e,t,n){let r=e.isRequired?`required`:``,i=e.fieldType===`DateTime`&&typeof t==`string`?t.slice(0,16):t??``,a;if(e.fieldType===`LongText`)a=`<textarea name="${X(e.key)}" maxlength="4000" ${r}>${Y(i)}</textarea>`;else if(e.fieldType===`SingleChoice`)a=`<select name="${X(e.key)}" ${r}><option value="">請選擇</option>${(e.options??[]).map(t=>`<option value="${X(t)}" ${t===i?`selected`:``}>${Y(e.key===`punchtype`?{ClockIn:`上班打卡`,ClockOut:`下班打卡`}[t]??t:t)}</option>`).join(``)}</select>`;else if(e.fieldType===`YesNo`)a=`<select name="${X(e.key)}" ${r}>
      <option value="">請選擇</option><option value="true" ${i===!0?`selected`:``}>是</option>
      <option value="false" ${i===!1?`selected`:``}>否</option></select>`;else{let t={Number:`number`,Date:`date`,DateTime:`datetime-local`}[e.fieldType]??`text`,n=e.fieldType===`ShortText`?`maxlength="200"`:e.fieldType===`Number`?`step="any"`:``;a=`<input type="${t}" name="${X(e.key)}" value="${X(i)}" ${n} ${r} />`}return`<div class="dynamic-field">
    <span>${String(n+1).padStart(2,`0`)}</span>
    <label>${Y(e.label)}${e.isRequired?`<b>*</b>`:``}
      ${a}<small>${Y(e.helpText??``)}</small></label>
  </div>`}async function Kt(e,t,n,r){if(r&&!e.reportValidity())return;let i=document.querySelector(r?`#submit-dynamic`:`#save-dynamic`);i.disabled=!0;try{let i={};n.forEach(n=>{let r=e.elements[n.key].value;i[n.key]=n.fieldType===`Number`?r===``?null:Number(r):n.fieldType===`DateTime`&&t.code?.startsWith(`ATTENDANCE-`)?r?`${r}:00+08:00`:null:n.fieldType===`YesNo`?r===``?null:r===`true`:r||null});let a={formDefinitionId:t.id,formVersionId:t.formVersionId??null,workflowDefinitionId:e.workflowDefinitionId?.value||null,values:i};if(E.preview){W(r?`預覽模式：申請已送出`:`預覽模式：草稿已儲存`),r&&j(`requests`);return}let o=e.dataset.id,s=await z(o?`/api/dynamic-requests/${o}`:`/api/dynamic-requests/`,{method:o?`PUT`:`POST`,headers:{"Content-Type":`application/json`,...o?{"If-Match":`"${e.dataset.rowVersion}"`}:{}},body:JSON.stringify(a)});r?(await z(`/api/requests/${s.id}/submit`,{method:`POST`,headers:{"If-Match":`"${s.rowVersion}"`}}),W(`申請已送出`),j(`requests`)):(W(`草稿已儲存`),$(t,s))}catch(e){W(e.message,!0)}finally{i.disabled=!1}}function qt(e){return{ShortText:`Aa`,LongText:`¶`,Number:`12`,Date:`日`,DateTime:`時`,SingleChoice:`◉`,YesNo:`✓`}[e]??`＋`}function Jt(e){return{ShortText:`姓名、主旨、地點`,LongText:`原因、說明、備註`,Number:`數量、金額、分數`,Date:`單一日期`,DateTime:`日期與時間`,SingleChoice:`固定選項擇一`,YesNo:`布林條件`}[e]??``}ae();
//# sourceMappingURL=index-CXY6Xyga.js.map