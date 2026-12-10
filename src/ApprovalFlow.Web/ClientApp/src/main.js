import "./styles.css";
import { ApprovalOperationStore } from "./approval-operations.js";
import { loadPersonnelAdmin } from "./personnel-admin.js";
import { loadAttendanceView } from "./attendance.js";
import "./attendance.css";
import { loadAttendanceAdmin } from "./attendance-admin.js";
import "./attendance-admin.css";
import { loadOperationsAdmin } from "./operations-admin.js";
import "./operations-admin.css";
import { newPageState, paginationMarkup, bindPagination, readListPage } from "./list-pagination.js";
import "./list-pagination.css";
import { mountRequestLifecycle } from "./request-lifecycle.js";
import "./request-lifecycle.css";
import "./redesign.css";

let operationsAdmin = null;

const elements = {
  boot: document.querySelector("#boot-screen"),
  welcome: document.querySelector("#welcome-screen"),
  welcomeAction: document.querySelector("#welcome-action"),
  app: document.querySelector("#app-shell"),
  root: document.querySelector("#view-root"),
  title: document.querySelector("#page-title"),
  kicker: document.querySelector("#page-kicker"),
  inboxCount: document.querySelector("#nav-inbox-count"),
  userName: document.querySelector("#user-name"),
  userDepartment: document.querySelector("#user-department"),
  userAvatar: document.querySelector("#user-avatar"),
  clock: document.querySelector("#taipei-clock"),
  toastRegion: document.querySelector("#toast-region"),
  modalRoot: document.querySelector("#modal-root")
};

const state = {
  config: null,
  auth: null,
  account: null,
  token: null,
  csrfToken: null,
  preview: false,
  me: null,
  inbox: [],
  completed: [],
  requests: [],
  inboxTotal: 0,
  dashboard: { inbox: [], requests: [], inboxTotal: 0, attendance: null },
  pages: { requests: newPageState(), inbox: newPageState(), completed: newPageState() },
  editorWorkflows: [],
  formDefinitions: [],
  availableForms: [],
  activeView: "dashboard",
  requestFilters: {
    keyword: "",
    requestType: "",
    status: ""
  }
};

const viewMeta = {
  dashboard: ["", "工作台"],
  attendance: ["", "出勤紀錄"],
  "attendance-admin": ["", "人資作業"],
  inbox: ["", "待我簽核"],
  requests: ["", "我的申請"],
  completed: ["", "已辦紀錄"],
  workflows: ["", "簽核流程"],
  forms: ["", "表單設計"],
  personnel: ["", "人員與組織"],
  operations: ["", "系統維運"],
  detail: ["", "案件詳情"]
};

const demo = {
  completed: [],
  me: {
    id: "00000000-0000-0000-0000-000000000101",
    displayName: "林雅婷",
    email: "yating.lin@example.com",
    organizationUnitName: "產品設計部"
  },
  directory: [
    {
      id: "00000000-0000-0000-0000-000000000201",
      displayName: "王思涵",
      email: "sihan.wang@example.com",
      organizationUnitName: "產品設計部"
    },
    {
      id: "00000000-0000-0000-0000-000000000202",
      displayName: "陳冠宇",
      email: "guanyu.chen@example.com",
      organizationUnitName: "資訊部"
    },
    {
      id: "00000000-0000-0000-0000-000000000203",
      displayName: "周美玲",
      email: "meiling.zhou@example.com",
      organizationUnitName: "行政管理部"
    }
  ],
  workflows: {
    Leave: [
      {
        id: "70000000-0000-0000-0000-000000000001",
        code: "LEAVE-STANDARD",
        name: "請假標準流程",
        formType: "Leave",
        description: "依序由直屬主管與部門主管簽核",
        isDefault: true,
        publishedVersion: 1,
        steps: [
          { sequence: 1, name: "直屬主管", assigneeType: "DirectManager" },
          { sequence: 2, name: "部門主管", assigneeType: "DepartmentManager" }
        ]
      }
    ],
    Purchase: [
      {
        id: "70000000-0000-0000-0000-000000000002",
        code: "PURCHASE-STANDARD",
        name: "請購標準流程",
        formType: "Purchase",
        description: "依表單欄位條件決定是否加入最高組織主管",
        isDefault: true,
        publishedVersion: 1,
        steps: [
          { sequence: 1, name: "直屬主管", assigneeType: "DirectManager" },
          { sequence: 2, name: "部門主管", assigneeType: "DepartmentManager" },
          {
            sequence: 3,
            name: "最高組織主管",
            assigneeType: "RootOrganizationManager",
            conditionSummary: "請購總額 > 50000"
          }
        ]
      }
    ]
  },
  inbox: [
    {
      id: "10000000-0000-0000-0000-000000000001",
      requestId: "20000000-0000-0000-0000-000000000001",
      requestNo: "PUR-20260725-A34D9",
      requestType: "Purchase",
      requestStatus: "InReview",
      applicantName: "陳冠宇",
      round: 1,
      sequence: 1,
      stepName: "直屬主管",
      status: "Pending",
      createdAtUtc: "2026-07-25T01:22:00Z",
      dueAtUtc: "2026-07-28T01:22:00Z",
      rowVersion: "AAAAAAAAB9E="
    },
    {
      id: "10000000-0000-0000-0000-000000000002",
      requestId: "20000000-0000-0000-0000-000000000002",
      requestNo: "LEV-20260724-C108A",
      requestType: "Leave",
      requestStatus: "InReview",
      applicantName: "王思涵",
      round: 1,
      sequence: 2,
      stepName: "部門主管",
      status: "Pending",
      createdAtUtc: "2026-07-24T06:10:00Z",
      dueAtUtc: "2026-07-27T06:10:00Z",
      rowVersion: "AAAAAAAAB9I="
    }
  ],
  requests: [
    {
      id: "30000000-0000-0000-0000-000000000001",
      requestNo: "LEV-20260725-F92A1",
      requestType: "Leave",
      status: "InReview",
      version: 1,
      departmentName: "產品設計部",
      description: "家庭照護",
      totalAmount: null,
      createdAtUtc: "2026-07-25T02:15:00Z",
      updatedAtUtc: "2026-07-25T02:24:00Z",
      submittedAtUtc: "2026-07-25T02:24:00Z",
      rowVersion: "AAAAAAAAB8E="
    },
    {
      id: "30000000-0000-0000-0000-000000000002",
      requestNo: "PUR-20260722-E10C3",
      requestType: "Purchase",
      status: "Returned",
      version: 2,
      departmentName: "產品設計部",
      description: "使用者研究設備",
      totalAmount: 42800,
      createdAtUtc: "2026-07-22T03:08:00Z",
      updatedAtUtc: "2026-07-24T08:42:00Z",
      submittedAtUtc: "2026-07-22T04:02:00Z",
      rowVersion: "AAAAAAAAB8I="
    },
    {
      id: "30000000-0000-0000-0000-000000000003",
      requestNo: "PUR-20260711-A73B2",
      requestType: "Purchase",
      status: "Approved",
      version: 1,
      departmentName: "產品設計部",
      description: "會議室顯示器",
      totalAmount: 72000,
      createdAtUtc: "2026-07-11T05:12:00Z",
      updatedAtUtc: "2026-07-15T07:30:00Z",
      submittedAtUtc: "2026-07-11T05:45:00Z",
      rowVersion: "AAAAAAAAB8M="
    }
  ]
};

async function initialize() {
  startClock();
  bindShellEvents();

  try {
    await refreshCsrfToken();
    const response = await fetch("/api/auth/session");
    if (response.status === 401) {
      showWelcomeLogin("登入狀態已失效，請重新登入。");
      return;
    }
    if (!response.ok) throw new Error("無法讀取登入狀態。");
    const session = await response.json();
    if (session.authenticated && session.requiresPasswordChange) {
      showFirstPasswordChange();
    } else if (session.authenticated) {
      await enterApplication();
    } else {
      showWelcomeLogin();
    }
  } catch (error) {
    console.error(error);
    showWelcomeError(error);
  }
}

function showWelcomeLogin(errorMessage = "") {
  elements.boot.hidden = true;
  elements.welcome.hidden = false;
  elements.welcomeAction.innerHTML = `
    <form id="login-form" class="login-form">
      <div class="field"><label for="login-employee">員工編號</label><input id="login-employee" name="employeeNumber" autocomplete="username" required autofocus></div>
      <div class="field"><label for="login-password">密碼</label><input id="login-password" name="password" type="password" autocomplete="current-password"></div>
      <p class="login-hint">第一次登入請將密碼留白，登入後立即設定個人密碼。</p>
      <p class="login-error" role="alert">${escapeHtml(errorMessage)}</p>
      <button class="button button-teal" type="submit">登入 <span aria-hidden="true">→</span></button>
      <button class="button button-quiet" type="button" id="preview-button">使用示範資料預覽</button>
    </form>
  `;
  document.querySelector("#login-form").addEventListener("submit", async event => {
    event.preventDefault();
    const body = Object.fromEntries(new FormData(event.currentTarget));
    const button = event.currentTarget.querySelector('[type="submit"]');
    button.disabled = true;
    try {
      const result = await api("/api/auth/login", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
      await refreshCsrfToken();
      if (result.requiresPasswordChange) showFirstPasswordChange();
      else await enterApplication();
    } catch {
      showWelcomeLogin("員工編號或密碼錯誤，或帳號尚未啟用。");
    }
  });
  document.querySelector("#preview-button").addEventListener("click", async () => {
    state.preview = true;
    state.me = demo.me;
    state.inbox = demo.inbox;
    state.requests = demo.requests;
    state.completed = demo.completed;
    applyDashboardData({ items: demo.inbox.slice(0, 5), totalCount: demo.inbox.length },
      { items: demo.requests.slice(0, 5), totalCount: demo.requests.length },
      { fromDate: todayTaipeiKey(), toDate: todayTaipeiKey(), suggestedNextType: "ClockOut",
        events: [{ id: "preview-attendance-event", type: "ClockIn", occurredAtUtc: new Date().toISOString(), source: "Preview", replayed: false }] });
    showApplication();
    renderDashboard();
  });
}

function showFirstPasswordChange(errorMessage = "") {
  elements.boot.hidden = true;
  elements.welcome.hidden = false;
  elements.welcomeAction.innerHTML = `
    <form id="first-password-form" class="login-form">
      <h2>設定你的登入密碼</h2>
      <p>設定完成前，其他簽核功能會保持鎖定。密碼至少 12 個字元。</p>
      <div class="field"><label for="new-password">新密碼</label><input id="new-password" name="newPassword" type="password" autocomplete="new-password" minlength="12" maxlength="128" required autofocus></div>
      <div class="field"><label for="confirm-password">再次輸入新密碼</label><input id="confirm-password" name="confirmPassword" type="password" autocomplete="new-password" minlength="12" maxlength="128" required></div>
      <p class="login-error" role="alert">${escapeHtml(errorMessage)}</p>
      <button class="button button-teal" type="submit">儲存並進入系統</button>
      <button class="button button-quiet" id="first-password-logout" type="button">稍後設定，先登出</button>
    </form>`;
  document.querySelector("#first-password-logout").addEventListener("click", async () => {
    try { await api("/api/auth/logout", { method: "POST" }); window.location.reload(); }
    catch (error) { showFirstPasswordChange(error.message); }
  });
  document.querySelector("#first-password-form").addEventListener("submit", async event => {
    event.preventDefault();
    const button = event.currentTarget.querySelector('[type="submit"]');
    button.disabled = true;
    try {
      await api("/api/auth/change-password", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(Object.fromEntries(new FormData(event.currentTarget))) });
      await refreshCsrfToken();
      await enterApplication();
    } catch (error) {
      showFirstPasswordChange(error.message);
    }
  });
}

function showWelcomeError(error) {
  elements.boot.hidden = true;
  elements.welcome.hidden = false;
  elements.welcomeAction.innerHTML = `
    <div class="config-card">
      <strong>登入服務目前無法啟動</strong>
      <p>${escapeHtml(error?.message ?? "請檢查網路連線後重試。")}</p>
      <button class="button button-quiet" id="retry-startup">重新載入</button>
    </div>
  `;
  document.querySelector("#retry-startup").addEventListener("click", () => {
    window.location.reload();
  });
}

async function refreshCsrfToken() {
  // ASP.NET binds request tokens to the current identity. Signing in (including
  // first-password setup) invalidates the token obtained while anonymous.
  state.csrfToken = null;
  const response = await fetch("/api/auth/csrf", { credentials: "same-origin", cache: "no-store" });
  if (!response.ok) throw new Error("無法啟動登入保護，請重新載入頁面。");
  state.csrfToken = (await response.json()).token;
}

async function enterApplication() {
  try {
    const today = todayTaipeiKey();
    const [me, inbox, requests, attendance] = await Promise.all([
      api("/api/me"),
      api("/api/tasks/inbox?page=1&pageSize=5"),
      api("/api/requests/mine?page=1&pageSize=5"),
      api("/api/attendance/me?fromDate=" + today + "&toDate=" + today)
    ]);
    state.me = me;
    applyDashboardData(inbox, requests, attendance);
    showApplication();
    renderDashboard();
  } catch (error) {
    console.error(error);
    showWelcomeError(error);
  }
}

function showApplication() {
  elements.boot.hidden = true;
  elements.welcome.hidden = true;
  elements.app.hidden = false;
  // 登入頁在窄螢幕會把頁面捲動（登入按鈕在視窗下方），切換進應用程式時
  // 捲動位置會被保留，導致置頂導覽蓋住工作台打卡面板頂部；進站時捲回頂部。
  window.scrollTo(0, 0);
  elements.userName.textContent = state.me.displayName;
  elements.userDepartment.textContent =
    state.me.organizationUnitName ?? "尚未設定部門";
  elements.userAvatar.textContent = initials(state.me.displayName);
  elements.inboxCount.textContent = String(state.inboxTotal);
  document.querySelector('[data-view="personnel"]').hidden = !state.preview && !state.me.isAdministrator;
  document.querySelector('[data-view="operations"]').hidden = !state.preview && !state.me.isAdministrator;
  document.querySelector('[data-view="attendance-admin"]').hidden = !state.preview
    && !state.me.isAdministrator && !state.me.isHumanResources;
}

function bindShellEvents() {
  document.querySelectorAll("[data-view]").forEach((button) => {
    button.addEventListener("click", () => {
      navigate(button.dataset.view);
      document.querySelectorAll(".header-menu[open]").forEach((menu) => menu.open = false);
    });
  });
  document.querySelectorAll("[data-compose]").forEach((button) => {
    button.addEventListener("click", () => {
      openCompose(button.dataset.compose);
      document.querySelectorAll(".header-menu[open]").forEach((menu) => menu.open = false);
    });
  });
  document
    .querySelector("#refresh-button")
    .addEventListener("click", refreshActiveView);
  document.querySelector("#sign-out-button").addEventListener("click", signOut);
}

async function signOut() {
  if (state.preview) {
    window.location.reload();
    return;
  }
  try {
    await api("/api/auth/logout", { method: "POST" });
    window.location.reload();
  } catch (error) { toast(error.message, true); }
}

function navigate(view) {
  if (['personnel', 'operations'].includes(view) && !state.preview && !state.me?.isAdministrator) {
    toast('需要系統管理員權限。', true); return;
  }
  if (view === 'attendance-admin' && !state.preview && !state.me?.isAdministrator && !state.me?.isHumanResources) {
    toast('需要 HR 出勤管理權限。', true); return;
  }
  state.activeView = view;
  // 切換檢視時捲回頂部，避免上一個檢視的捲動位置被保留，
  // 導致置頂導覽蓋住新檢視上方內容（例如工作台打卡面板）。
  window.scrollTo(0, 0);
  document.querySelectorAll(".header-menu").forEach((menu) => {
    menu.classList.toggle("has-active", Boolean(menu.querySelector('[data-view="' + view + '"]')));
  });
  document.querySelectorAll("[data-view]").forEach((button) => {
    button.classList.toggle("is-active", button.dataset.view === view);
  });
  const [kicker, title] = viewMeta[view] ?? viewMeta.dashboard;
  elements.kicker.textContent = kicker;
  elements.kicker.hidden = !kicker;
  elements.title.textContent = title;
  elements.root.style.animation = "none";
  requestAnimationFrame(() => {
    elements.root.style.animation = "";
  });

  if (view === "dashboard") loadDashboard();
  if (view === "attendance") loadAttendanceView({ root: elements.root, api, preview: state.preview, toast, escapeHtml, renderError, openForm: openAttendanceForm });
  if (view === "attendance-admin") loadAttendanceAdmin({ root: elements.root, api, preview: state.preview, toast, escapeHtml, renderError });
  if (view === "inbox") loadInbox();
  if (view === "requests") loadRequests();
  if (view === "completed") loadCompleted();
  if (view === "workflows") loadWorkflowDesigner();
  if (view === "forms") loadFormStudio();
  if (view === "personnel") loadPersonnelAdmin({ root: elements.root, api, preview: state.preview, toast, escapeHtml, renderError, currentUserId: state.me?.id });
  if (view === "operations") operationsAdmin = loadOperationsAdmin({ root: elements.root, api, preview: state.preview, toast, escapeHtml, formatTaipei });
  document.querySelector("#workspace").focus({ preventScroll: true });
}

async function refreshActiveView() {
  const button = document.querySelector("#refresh-button");
  button.disabled = true;
  try {
    if (state.activeView === "operations") {
      if (await operationsAdmin?.refresh()) toast("內容已更新");
      return;
    }
    if (['requests', 'inbox', 'completed'].includes(state.activeView)) {
      if (await loadPersonalList(state.activeView)) toast("內容已更新");
      return;
    }
    if (state.activeView === "dashboard") {
      if (await loadDashboard()) toast("內容已更新");
      return;
    } else {
      navigate(state.activeView);
    }
    toast("內容已更新");
  } catch (error) {
    toast(error.message, true);
  } finally {
    button.disabled = false;
  }
}

function applyDashboardData(inbox, requests, attendance = state.dashboard.attendance) {
  state.dashboard = { inbox: inbox.items ?? [], requests: requests.items ?? [], inboxTotal: inbox.totalCount, attendance };
  state.inboxTotal = inbox.totalCount;
  elements.inboxCount.textContent = String(state.inboxTotal);
}

async function loadDashboard() {
  setLoading();
  const owner = elements.root.firstElementChild;
  try {
    const today = todayTaipeiKey();
    const [inbox, requests, attendance] = state.preview
      ? [
          { items: demo.inbox.slice(0, 5), totalCount: demo.inbox.length },
          { items: demo.requests.slice(0, 5), totalCount: demo.requests.length },
          state.dashboard.attendance
        ]
      : await Promise.all([
          api('/api/tasks/inbox?page=1&pageSize=5'),
          api('/api/requests/mine?page=1&pageSize=5'),
          api('/api/attendance/me?fromDate=' + today + '&toDate=' + today)
        ]);
    if (!owner.isConnected || state.activeView !== 'dashboard') return false;
    applyDashboardData(inbox, requests, attendance);
    renderDashboard();
    return true;
  } catch (error) {
    if (owner.isConnected && state.activeView === 'dashboard') renderError(error, loadDashboard);
    return false;
  }
}

function renderDashboard() {
  setPageMeta("", "工作台");
  const dateLabel = new Intl.DateTimeFormat("zh-TW", {
    timeZone: "Asia/Taipei", year: "numeric", month: "long", day: "numeric", weekday: "long"
  }).format(new Date());
  const attendance = state.dashboard.attendance ?? { suggestedNextType: "ClockIn", events: [] };
  const events = [...(attendance.events ?? [])].sort((a, b) =>
    new Date(a.occurredAtUtc) - new Date(b.occurredAtUtc));
  const last = events.at(-1);
  const nextType = attendance.suggestedNextType === "ClockOut" ? "ClockOut" : "ClockIn";
  const nextLabel = nextType === "ClockOut" ? "下班打卡" : "上班打卡";
  const timeline = events.map((event) => {
    const parts = new Intl.DateTimeFormat("en-GB", {
      timeZone: "Asia/Taipei", hour: "2-digit", minute: "2-digit", hour12: false
    }).formatToParts(new Date(event.occurredAtUtc));
    const part = Object.fromEntries(parts.map((item) => [item.type, item.value]));
    const minutes = Number(part.hour) * 60 + Number(part.minute);
    const position = Math.max(4, Math.min(96, ((minutes - 8 * 60) / (10 * 60)) * 100));
    const timeText = formatTaipei(event.occurredAtUtc).split(" ").at(-1);
    return "<span class='punch-event' style='left:" + position + "%' title='" +
      escapeAttribute(formatTaipei(event.occurredAtUtc)) + "'><strong>" +
      escapeHtml(typeLabel(event.type)) + "</strong><time>" + escapeHtml(timeText) + "</time></span>";
  }).join("");

  elements.root.innerHTML =
    "<div class='dashboard-dayline'><strong>" + escapeHtml(dateLabel) + "</strong><span>今天的工作與出勤</span>" +
      (state.preview ? "<span class='preview-stamp'>示範資料</span>" : "") + "</div>" +
    "<div class='dashboard-main-grid'><div class='dashboard-left'>" +
      "<section class='panel punch-panel'><div class='punch-panel-top'><div><h2>今日出勤</h2>" +
        "<p>以伺服器記錄為準，顯示台北時間</p></div>" +
        "<button class='text-button' type='button' data-go='attendance'>完整出勤紀錄 →</button></div>" +
        "<div class='punch-live'><span class='punch-dot' aria-hidden='true'></span><div class='punch-live-copy'>" +
          "<strong>" + (last ? "最近紀錄：" + escapeHtml(typeLabel(last.type)) : "今天尚無打卡紀錄") + "</strong>" +
          "<span>" + (last ? escapeHtml(formatTaipei(last.occurredAtUtc)) : "完成打卡後，事件會顯示在下方") + "</span></div></div>" +
        "<div class='punch-actions'><button class='button button-primary' type='button' data-dashboard-punch='" + nextType + "'>" + nextLabel + "</button>" +
          "<span class='punch-ruler-note'>公司採固定日班；目前只保存打卡事件。</span></div>" +
        "<div class='punch-ruler' aria-label='今日打卡事件時間軸'><div class='punch-ruler-labels'>" +
          "<span>08:00</span><span>10:00</span><span>12:00</span><span>14:00</span><span>16:00</span><span>18:00</span></div>" +
          "<div class='punch-ruler-events'>" + (timeline || "<span class='punch-ruler-note'>目前沒有今日打卡事件</span>") + "</div></div>" +
        (state.preview ? "<p class='attendance-preview-note'>示範資料預覽：打卡按鈕不會寫入資料庫。</p>" : "") +
      "</section>" +
      "<section class='panel dashboard-tasks'><header class='panel-header'><div><h2>接下來要處理</h2>" +
        "<p>依目前送達順序列出待你決定的案件</p></div><button class='text-button' type='button' data-go='inbox'>查看全部 " +
        state.dashboard.inboxTotal + " 筆 →</button></header>" + dashboardTaskTable(state.dashboard.inbox) + "</section></div>" +
      "<aside class='dashboard-right'><section class='panel day-context'><h2>出勤規則</h2>" +
        "<strong>固定日班</strong><p>人資不需要逐人維護排班。</p>" +
        "<p class='context-rule'>目前列出已有打卡但上下班未配對的紀錄；整日未打卡不在目前判定範圍。</p></section>" +
        "<section class='panel dashboard-requests'><header class='panel-header'><div><h2>我的申請</h2><p>最近更新的案件</p></div>" +
          "<button class='text-button' type='button' data-go='requests'>全部 →</button></header>" + requestRows(state.dashboard.requests) + "</section>" +
        "<section class='panel dashboard-create'><header class='panel-header'><div><h2>開始申請</h2><p>選擇要辦理的事項</p></div></header>" +
          "<div class='dashboard-create-list'><button type='button' data-compose='leave'>請假申請 <span>→</span></button>" +
          "<button type='button' data-attendance-form='ATTENDANCE-OVERTIME'>加班申請 <span>→</span></button>" +
          "<button type='button' data-attendance-form='ATTENDANCE-TRAVEL'>出差申請 <span>→</span></button>" +
          "<button type='button' data-attendance-form='ATTENDANCE-PUNCH-CORRECTION'>漏打卡／出勤更正 <span>→</span></button></div></section></aside></div>";

  elements.root.querySelectorAll("[data-go]").forEach((button) =>
    button.addEventListener("click", () => navigate(button.dataset.go)));
  elements.root.querySelectorAll("[data-compose]").forEach((button) =>
    button.addEventListener("click", () => openCompose(button.dataset.compose)));
  elements.root.querySelectorAll("[data-attendance-form]").forEach((button) =>
    button.addEventListener("click", () => openAttendanceForm(button.dataset.attendanceForm)));
  elements.root.querySelector("[data-dashboard-punch]")?.addEventListener("click", recordDashboardPunch);
  elements.root.querySelectorAll("[data-dashboard-task]").forEach((row) => {
    const open = () => {
      const task = state.dashboard.inbox.find((item) => (item.taskId ?? item.id) === row.dataset.dashboardTask);
      if (task) openDetail(task.requestId, task.requestType, task);
    };
    row.addEventListener("click", open);
    row.addEventListener("keydown", (event) => {
      if (event.key === "Enter" || event.key === " ") { event.preventDefault(); open(); }
    });
  });
  bindRequestRows();
}

function dashboardTaskTable(tasks) {
  if (!tasks.length) return emptyState("目前沒有待簽案件", "新的簽核工作送達後會列在這裡。");
  return "<div class='table-scroll'><table class='dashboard-task-table'><thead><tr><th>申請內容</th><th>目前關卡</th>" +
    "<th>送達時間</th><th>期限</th><th></th></tr></thead><tbody>" + tasks.map((task) => {
      const due = task.dueAtUtc ? formatTaipei(task.dueAtUtc) : "未設定";
      const overdue = task.dueAtUtc && new Date(task.dueAtUtc) < new Date();
      return "<tr tabindex='0' data-dashboard-task='" + escapeAttribute(task.taskId ?? task.id) + "'>" +
        "<td><strong>" + escapeHtml(typeLabel(task.requestType)) + "</strong><small>" + escapeHtml(task.applicantName) +
          " · " + escapeHtml(task.requestNo) + "</small></td><td>" + escapeHtml(task.stepName ?? ("第 " + task.sequence + " 關")) +
        "</td><td>" + escapeHtml(formatTaipeiDate(task.createdAtUtc)) + "</td><td class='" + (overdue ? "due-soon" : "") +
        "'>" + escapeHtml(due) + "</td><td class='go-cell'>檢視 →</td></tr>";
    }).join("") + "</tbody></table></div>";
}

async function recordDashboardPunch(event) {
  const button = event.currentTarget;
  const type = button.dataset.dashboardPunch;
  if (state.preview || button.disabled) return;
  button.disabled = true;
  try {
    const result = await api("/api/attendance/punches", {
      method: "POST",
      headers: { "Content-Type": "application/json", "Idempotency-Key": crypto.randomUUID() },
      body: JSON.stringify({ type })
    });
    toast(typeLabel(result.type) + "已記錄：" + formatTaipei(result.occurredAtUtc));
    await loadDashboard();
  } catch (error) {
    button.disabled = false;
    toast(error.message, true);
  }
}
async function loadRequests() {
  return loadPersonalList('requests');
}

async function loadPersonalList(view) {
  setLoading();
  const owner = elements.root.firstElementChild;
  const paging = { ...state.pages[view] };
  const filters = view === 'requests' ? { ...state.requestFilters } : {};
  try {
    const path = view === 'requests' ? '/api/requests/mine' : `/api/tasks/${view}`;
    const previewRows = !state.preview ? null : view === 'requests' ? filterDemoRequests()
      : view === 'inbox' ? demo.inbox : demo.completed;
    const response = await readListPage(api, path, paging, filters, previewRows);
    if (!owner.isConnected || state.activeView !== view) return false;
    Object.assign(state.pages[view], { page: response.page, pageSize: response.pageSize, totalCount: response.totalCount });
    state[view] = response.items ?? [];
    if (view === 'requests') renderRequests();
    else {
      if (view === 'inbox') {
        state.inboxTotal = response.totalCount;
        elements.inboxCount.textContent = String(state.inboxTotal);
      }
      renderTaskList(state[view], view === 'completed');
      if (view === 'inbox') renderPendingApprovals();
    }
    return true;
  } catch (error) {
    if (owner.isConnected && state.activeView === view) renderError(error, () => loadPersonalList(view));
    return false;
  }
}

function renderRequests() {
  elements.root.innerHTML = `
    <form class="filter-bar" id="request-filter">
      <div class="field">
        <label for="filter-keyword">單號或內容關鍵字</label>
        <input id="filter-keyword" name="keyword" maxlength="100" value="${escapeAttribute(state.requestFilters.keyword)}" placeholder="例如：筆電、家庭照護" />
      </div>
      <div class="field">
        <label for="filter-type">表單類型</label>
        <select id="filter-type" name="requestType">
          ${options(
            [
              ["", "全部類型"],
              ["Leave", "請假"],
              ["Purchase", "請購"],
              ["Dynamic", "自訂表單"]
            ],
            state.requestFilters.requestType
          )}
        </select>
      </div>
      <div class="field">
        <label for="filter-status">目前狀態</label>
        <select id="filter-status" name="status">
          ${options(
            [
              ["", "全部狀態"],
              ["Draft", "草稿"],
              ["InReview", "簽核中"],
              ["Returned", "退回"],
              ["Approved", "已核准"],
              ["Rejected", "已駁回"],
              ["Cancelled", "已撤回"]
            ],
            state.requestFilters.status
          )}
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
          <p>共 ${state.pages.requests.totalCount} 筆符合條件；本頁 ${state.requests.length} 筆</p>
        </div>
      </header>
      ${requestRows(state.requests)}
      ${paginationMarkup(state.pages.requests, state.requests.length)}
    </section>
  `;
  document.querySelector("#request-filter").addEventListener("submit", (event) => {
    event.preventDefault();
    if (!event.currentTarget.reportValidity()) return;
    const data = new FormData(event.currentTarget);
    state.requestFilters = {
      keyword: String(data.get("keyword") ?? "").trim(),
      requestType: String(data.get("requestType") ?? ""),
      status: String(data.get("status") ?? "")
    };
    state.pages.requests.page = 1;
    loadRequests();
  });
  document
    .querySelector("#export-requests")
    .addEventListener("click", exportRequests);
  bindRequestRows();
  bindPagination(elements.root, state.pages.requests, loadRequests);
}

function filterDemoRequests() {
  const keyword = state.requestFilters.keyword.toLocaleLowerCase("zh-Hant");
  return demo.requests.filter(
    (item) =>
      (!state.requestFilters.requestType ||
        item.requestType === state.requestFilters.requestType) &&
      (!state.requestFilters.status || item.status === state.requestFilters.status) &&
      (!keyword ||
        item.requestNo.toLocaleLowerCase().includes(keyword) ||
        item.description?.toLocaleLowerCase().includes(keyword))
  );
}

async function exportRequests() {
  if (state.preview) {
    toast("預覽模式不會下載測試資料");
    return;
  }
  try {
    const params = new URLSearchParams();
    Object.entries(state.requestFilters).forEach(([key, value]) => {
      if (value) params.set(key, value);
    });
    const response = await apiRaw(`/api/requests/mine/export?${params}`);
    const blob = await response.blob();
    const disposition = response.headers.get("content-disposition") ?? "";
    const encodedName = disposition.match(/filename\*=UTF-8''([^;]+)/i)?.[1];
    const fileName = encodedName
      ? decodeURIComponent(encodedName)
      : `approval-requests-${new Date().toISOString().slice(0, 10)}.csv`;
    const link = document.createElement("a");
    link.href = URL.createObjectURL(blob);
    link.download = fileName;
    link.click();
    URL.revokeObjectURL(link.href);
    toast("報表已匯出");
  } catch (error) {
    toast(error.message, true);
  }
}

async function loadInbox() {
  return loadPersonalList('inbox');
}

async function loadCompleted() {
  return loadPersonalList('completed');
}

function renderTaskList(tasks, completed) {
  const paging = state.pages[completed ? 'completed' : 'inbox'];
  const heading = completed ? "已辦紀錄" : "等待你的決定";
  const taskMarkup = tasks.length
    ? '<ul class="task-list">' + tasks.map(taskRow).join("") + '</ul>'
    : emptyState(completed ? "目前沒有已辦紀錄" : "目前沒有待處理項目",
        completed ? "完成簽核後，紀錄會出現在這裡。" : "所有案件都已處理完畢，可以回到工作台。");

  if (completed) {
    elements.root.innerHTML = '<section class="panel table-panel"><header class="panel-header"><div>' +
      '<h2 class="list-result-heading" tabindex="-1">' + heading + '</h2><p>你已完成的簽核工作</p></div>' +
      '<span class="status status-approved">共 ' + paging.totalCount + ' 筆</span></header>' +
      taskMarkup + paginationMarkup(paging, tasks.length) + '</section>';
    elements.root.querySelectorAll("[data-task-id]").forEach((row) => {
      const open = () => {
        const task = tasks.find((item) => (item.taskId ?? item.id) === row.dataset.taskId);
        if (task) openDetail(task.requestId, task.requestType, task);
      };
      row.addEventListener("click", open);
      row.addEventListener("keydown", (event) => {
        if (["Enter", " "].includes(event.key)) { event.preventDefault(); open(); }
      });
    });
  } else {
    elements.root.innerHTML = '<section class="panel table-panel approval-queue-panel">' +
      '<header class="panel-header"><div><h2 class="list-result-heading" tabindex="-1">待我簽核</h2>' +
      '<p>選取案件後，在右側檢視申請內容與實際簽核路線</p></div>' +
      '<span class="status">共 ' + paging.totalCount + ' 筆</span></header>' +
      '<div class="approval-split"><div class="approval-queue">' + taskMarkup +
      paginationMarkup(paging, tasks.length) + '</div><div id="approval-detail-slot" class="approval-detail-slot">' +
      (tasks.length ? '<div class="loading-state">正在載入申請內容…</div>' :
        '<div class="empty-state"><strong>目前沒有待簽案件</strong><p>新送達的簽核會出現在這裡。</p></div>') +
      '</div></div></section>';
    elements.root.querySelectorAll("[data-task-id]").forEach((row) => {
      const open = () => {
        const task = tasks.find((item) => (item.taskId ?? item.id) === row.dataset.taskId);
        if (!task) return;
        elements.root.querySelectorAll("[data-task-id]").forEach((item) =>
          item.classList.toggle("is-selected", item === row));
        openDetail(task.requestId, task.requestType, task, elements.root.querySelector("#approval-detail-slot"));
      };
      row.addEventListener("click", open);
      row.addEventListener("keydown", (event) => {
        if (["Enter", " "].includes(event.key)) { event.preventDefault(); open(); }
      });
    });
    if (tasks.length) elements.root.querySelector("[data-task-id]")?.click();
  }
  bindPagination(elements.root, paging, completed ? loadCompleted : loadInbox);
}
function requestRows(requests) {
  if (!requests.length) {
    return emptyState(
      "目前沒有符合條件的申請",
      "調整篩選條件，或從右側建立第一張表單。"
    );
  }
  return `<ul class="request-list">${requests
    .map(
      (item) => `
        <li class="request-row" tabindex="0" data-request-id="${item.id}" data-request-type="${item.requestType}" data-request-status="${item.status}">
          <span class="type-stamp">${item.requestType === "Leave" ? "休" : item.requestType === "Dynamic" ? "單" : "購"}</span>
          <div class="row-main">
            <strong>${escapeHtml(item.description || item.requestNo)}</strong>
            <small>${escapeHtml(item.requestNo)} · ${escapeHtml(item.departmentName ?? "")}</small>
          </div>
          <span class="status ${statusClass(item.status)}">${statusLabel(item.status)}</span>
          <time class="row-meta">${formatTaipeiDate(item.updatedAtUtc)}</time>
        </li>
      `
    )
    .join("")}</ul>`;
}

function bindRequestRows() {
  elements.root.querySelectorAll("[data-request-id]").forEach((row) => {
    const open = () => {
      if (["Draft", "Returned"].includes(row.dataset.requestStatus)) {
        openEditor(row.dataset.requestId, row.dataset.requestType);
        return;
      }
      openDetail(row.dataset.requestId, row.dataset.requestType, null);
    };
    row.addEventListener("click", open);
    row.addEventListener("keydown", (event) => {
      if (event.key === "Enter" || event.key === " ") {
        event.preventDefault();
        open();
      }
    });
  });
}

function taskRow(task) {
  return `
    <li class="task-row" tabindex="0" data-task-id="${task.taskId ?? task.id}">
      <span class="task-sequence">${String(task.sequence).padStart(2, "0")}</span>
      <div class="row-main">
        <strong>${escapeHtml(task.applicantName)} · ${typeLabel(task.requestType)}</strong>
        <small>${escapeHtml(task.requestNo)} · 第 ${task.round} 輪第 ${task.sequence} 關</small>
      </div>
      <time class="row-meta">送達 ${formatTaipeiDate(task.createdAtUtc)}</time>
    </li>
  `;
}

async function openDetail(requestId, requestType, task, target = elements.root) {
  const inline = target !== elements.root;
  if (!inline) {
    state.activeView = "detail";
    setPageMeta("", task ? "簽核詳情" : "申請詳情");
    setLoading();
  } else {
    target.innerHTML = '<div class="loading-state">正在載入申請內容…</div>';
  }
  try {
    let request;
    let timeline;
    if (state.preview) {
      request = buildDemoDetail(requestId, requestType);
      timeline = buildDemoTimeline(request, task);
    } else {
      [request, timeline] = await Promise.all([
        api(
          requestType === "Leave"
            ? `/api/leave-requests/${requestId}`
            : requestType === "Dynamic"
              ? `/api/dynamic-requests/${requestId}`
              : `/api/purchase-requests/${requestId}`
        ),
        api(`/api/requests/${requestId}/timeline`)
      ]);
    }
    renderDetail(request, requestType, timeline, task, target);
  } catch (error) {
    if (!inline) renderError(error, () => openDetail(requestId, requestType, task));
    else {
      target.innerHTML = '<div class="error-state"><strong>無法載入此案件</strong><p>' +
        escapeHtml(error.message) + '</p><button class="button button-quiet" data-retry-detail>重試</button></div>';
      target.querySelector("[data-retry-detail]").addEventListener("click", () =>
        openDetail(requestId, requestType, task, target));
    }
  }
}

function renderDetail(request, requestType, timeline, task, target = elements.root) {
  const isLeave = requestType === "Leave";
  const isDynamic = requestType === "Dynamic";
  const attachments = request.attachments ?? [];
  const actualTask = timeline.rounds?.flatMap(round => round.tasks)
    .find(item => (item.taskId ?? item.id) === (task?.taskId ?? task?.id));
  const canAct = task && request.status === 'InReview' && (timeline.requestStatus ?? timeline.status) === 'InReview'
    && (state.preview ? (task.taskStatus ?? task.status) === 'Pending'
      : actualTask?.status === 'Pending' && actualTask.assigneeId === state.me.id && timeline.currentRound === task.round);
  target.innerHTML = `
    <div class="detail-layout">
      <div class="detail-stack">
        <section class="panel detail-summary">
          <div class="detail-identity">
            <div>
              <p class="eyebrow">${isLeave ? "LEAVE REQUEST" : isDynamic ? `${escapeHtml(request.formCode)} / CUSTOM FORM` : "PURCHASE REQUEST"}</p>
              <h2>${escapeHtml(request.requestNo)}</h2>
            </div>
            <span class="status ${statusClass(request.status)}">${statusLabel(request.status)}</span>
          </div>
          <div class="detail-grid">
            ${
              isLeave
                ? leaveDetailFields(request)
                : isDynamic
                  ? dynamicDetailFields(request)
                  : purchaseDetailFields(request)
            }
            <div class="detail-item full">
              <small>附件</small>
              <p>${
                attachments.length
                  ? attachments
                      .map(
                        (file) =>
                          `${escapeHtml(file.fileName)}（${escapeHtml(file.scanStatus)}）`
                      )
                      .join("、")
                  : "沒有附件"
              }</p>
            </div>
          </div>
        </section>
        <section class="panel timeline">
          <header class="panel-header" style="padding:0 0 20px;margin-bottom:22px">
            <div><h2>簽核路線</h2><p>每一輪的實際人員與決定</p></div>
          </header>
          ${timelineMarkup(timeline)}
        </section>
      </div>
      ${
        canAct
          ? actionPanel(task)
          : `<aside class="panel action-panel">
              <header class="panel-header"><h3>案件狀態</h3></header>
              <div class="action-panel-body">
                <p class="action-note">這個畫面目前是唯讀。只有正在等待你處理的工作會顯示簽核按鈕。</p>
                <button class="button button-quiet" id="back-to-list">返回列表</button>
              </div>
            </aside>`
      }
    </div>
  `;
  target.querySelector("#back-to-list")?.addEventListener("click", () => {
    navigate(task ? "completed" : "requests");
  });
  target.querySelectorAll("[data-approval-action]").forEach((button) => {
    button.addEventListener("click", () => {
      openApprovalModal(task, button.dataset.approvalAction);
    });
  });
  if (target === elements.root) attachLifecycle(request, requestType);
}

function attachLifecycle(request, requestType) {
  mountRequestLifecycle({ root: elements.root, request, api, preview: state.preview, escapeHtml, toast,
    onComplete: () => navigate('requests'),
    onReload: () => ['Draft', 'Returned'].includes(request.status)
      ? openEditor(request.id, requestType) : openDetail(request.id, requestType, null),
    onPreviewAction: (id, action) => {
      const index = demo.requests.findIndex(row => row.id === id);
      if (index < 0) return;
      if (action === 'delete-draft') demo.requests.splice(index, 1);
      else { demo.requests[index].status = 'Cancelled'; demo.requests[index].updatedAtUtc = new Date().toISOString(); }
    }
  });
}

function dynamicDetailFields(request) {
  const values = Object.entries(request.values ?? {});
  const fields = request.fields ?? [];
  const fieldByKey = new Map(fields.map(field => [field.key, field]));
  return `
    <div class="detail-item full"><small>表單</small>
      <strong>${escapeHtml(request.formName)} · v${request.formVersion}</strong></div>
    ${values.map(([key, value]) => `
      <div class="detail-item"><small>${escapeHtml(fieldByKey.get(key)?.label ?? key)}</small>
        <strong>${escapeHtml(
          typeof value === "boolean" ? (value ? "是" : "否")
            : key === "punchtype" ? ({ ClockIn: "上班打卡", ClockOut: "下班打卡" }[value] ?? value ?? "—")
              : fieldByKey.get(key)?.fieldType === "DateTime" && value ? formatTaipei(value)
                : value ?? "—"
        )}</strong></div>`).join("")}`;
}

function leaveDetailFields(request) {
  return `
    <div class="detail-item"><small>假別</small><strong>${escapeHtml(request.leaveType ?? "尚未填寫")}</strong></div>
    <div class="detail-item"><small>請假時數</small><strong>${request.leaveHours ?? "—"} 小時</strong></div>
    <div class="detail-item"><small>開始時間</small><strong>${formatTaipei(request.startAt)}</strong></div>
    <div class="detail-item"><small>結束時間</small><strong>${formatTaipei(request.endAt)}</strong></div>
    <div class="detail-item full"><small>請假事由</small><p>${escapeHtml(request.reason ?? "尚未填寫")}</p></div>
  `;
}

function purchaseDetailFields(request) {
  return `
    <div class="detail-item full"><small>用途說明</small><p>${escapeHtml(request.purpose ?? "尚未填寫")}</p></div>
    <div class="detail-item"><small>需求日期</small><strong>${escapeHtml(request.requiredDate ?? "—")}</strong></div>
    <div class="detail-item"><small>建議供應商</small><strong>${escapeHtml(request.vendorName ?? "—")}</strong></div>
    <div class="detail-item"><small>總金額</small><strong>NT$ ${formatMoney(request.totalAmount)}</strong></div>
    <div class="detail-item"><small>流程判斷</small><strong>依送出時的流程版本與欄位條件</strong></div>
    <div class="detail-item full"><small>採購明細</small><p>${
      request.items?.length
        ? request.items
            .map(
              (item) =>
                `${escapeHtml(item.name)} × ${item.quantity} ${escapeHtml(item.unit)}`
            )
            .join("、")
        : "尚未建立明細"
    }</p></div>
  `;
}

function timelineMarkup(timeline) {
  const withdrawal = timeline.withdrawal ? `<section class="withdrawal-record"><h3>案件已撤回並結束</h3>
    <p>${escapeHtml(timeline.withdrawal.actorName)} · ${formatTaipei(timeline.withdrawal.occurredAtUtc)}</p>
    <p>${escapeHtml(timeline.withdrawal.reason)}</p><p>原簽核紀錄保留，未完成工作已取消；重新申請請另建案件。</p></section>` : '';
  if (!timeline.rounds?.length) {
    return withdrawal + emptyState("尚未產生簽核路線", "草稿送出後，實際關卡會顯示在這裡。");
  }
  const tasksById = new Map(timeline.rounds.flatMap((round) => round.tasks)
    .map((task) => [task.taskId ?? task.id, task]));
  const rounds = timeline.rounds
    .map(
      (round) => `
        <div class="timeline-round">
          <h3>ROUND ${String(round.round).padStart(2, "0")} / 第 ${round.round} 輪</h3>
          ${round.tasks
            .map(
              (task) => `
                <div class="timeline-item ${timelineState(task.status)}">
                  <span class="timeline-dot"></span>
                  <div class="timeline-copy">
                    <strong>第 ${task.sequence} 關 · ${escapeHtml(
                      task.stepName ?? "簽核"
                    )}</strong>
                    <small>${escapeHtml(task.assigneeName)} · ${task.actions?.some(x => x.actionType === 'HandOff') ? '已交接' : task.status === 'Cancelled' ? '工作已取消' : statusLabel(task.status)}${
                      task.completedAtUtc ? ` · ${formatTaipei(task.completedAtUtc)}` : ""
                    }</small>
                      ${task.scheduledProxySettingId ? `<p>${task.scheduledProxyDecision === 'Applied'
                          ? `期間代理：原簽核人為 ${escapeHtml(task.scheduledProxyOriginalUserName)}`
                          : task.scheduledProxyDecision === 'ApplicantSkipped' ? '代理人為申請人，保留原簽核人。' : '代理人已失效，保留原簽核人。'}</p>` : ''}
                      ${task.status === 'Waiting' ? '<p>尚未輪到，啟用後起算期限。</p>' : task.dueAtUtc
                        ? `<p>${task.activatedAtUtc ? `啟用：${formatTaipei(task.activatedAtUtc)} · ` : ''}期限：${formatTaipei(task.dueAtUtc)}</p>` : ''}
                      ${task.delegatedFromTaskId ? `<p>由 ${escapeHtml(
                      tasksById.get(task.delegatedFromTaskId)?.assigneeName ?? "上一位簽核人"
                    )} ${tasksById.get(task.delegatedFromTaskId)?.actions?.some(x => x.actionType === 'HandOff') ? '交接' : '轉簽'}</p>` : ""}
                    ${(task.taskId ?? task.id) === timeline.lastReturnedTaskId ? "<p>最近一次退回補件的關卡</p>" : ""}
                    ${task.resubmittedFromTaskId ? `<p>${task.restartedForConditionChange
                      ? "流程條件內容變更，從第一關重新簽核" : "補件重送，回原關卡續簽（如已正式交接，由接手人承接）"}</p>` : ""}
                    ${(task.actions ?? [])
                      .map(
                        (action) =>
                          `<p>${actionLabel(action.actionType)} · ${escapeHtml(
                            action.actorName
                          )}${action.principalName ? ` → ${escapeHtml(action.principalName)}` : ''}${action.comment ? `：「${escapeHtml(action.comment)}」` : ""}</p>`
                      )
                      .join("")}
                  </div>
                </div>
              `
            )
            .join("")}
        </div>
      `
    )
    .join("");
  return `
    ${
      timeline.workflowName
        ? `<div class="workflow-snapshot">
            <span>流程快照</span>
            <strong>${escapeHtml(timeline.workflowName)} · v${
              timeline.workflowVersion
            }</strong>
          </div>`
        : ""
    }
    ${withdrawal}
    ${timeline.assigneeHandoffs?.length ? `<details class="workflow-snapshot"><summary>正式交接紀錄（${timeline.assigneeHandoffs.length}）</summary>${timeline.assigneeHandoffs.map(item =>
      `<p>${escapeHtml(item.previousUserName)} → ${escapeHtml(item.successorUserName)} · ${escapeHtml(item.actorName)} · ${formatTaipei(item.createdAtUtc)}<br>${escapeHtml(item.reason)}</p>`).join('')}</details>` : ''}
    ${rounds}
  `;
}

function actionPanel(task) {
  return `
    <aside class="panel action-panel">
      <header class="panel-header">
        <div><h3>做出決定</h3><p>${escapeHtml(
          task.stepName ?? `第 ${task.sequence} 關`
        )} · 第 ${task.round} 輪</p></div>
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
  `;
}

function renderPendingApprovals() {
  if (state.preview) return;
  try {
    const operations = new ApprovalOperationStore(sessionStorage).list(state.me.id);
    if (!operations.length) return;
    elements.root.insertAdjacentHTML("afterbegin", `<section class="panel">
      <h2>尚未確認的操作</h2><p>上次簽核可能已完成，請確認結果後再進行其他處理。</p>
      ${operations.map((operation, index) => `<button class="button button-quiet" data-recover-approval="${index}">確認第 ${index + 1} 筆操作結果</button>`).join("")}
    </section>`);
    elements.root.querySelectorAll("[data-recover-approval]").forEach(button => {
      button.addEventListener("click", () => {
        const operation = operations[Number(button.dataset.recoverApproval)];
        openApprovalModal({ id: operation.taskId, rowVersion: operation.rowVersion }, operation.action);
      });
    });
  } catch (error) { toast(`無法讀取重試資料：${error.message}`, true); }
}

async function openApprovalModal(task, action) {
  task = { ...task, id: task.taskId ?? task.id };
  let operationStore, pending = null;
  if (!state.preview) {
    try {
      operationStore = new ApprovalOperationStore(sessionStorage);
      pending = operationStore.read(state.me.id, task.id);
      if (pending) action = pending.action;
    } catch (error) {
      toast(`無法讀取重試資料：${error.message}`, true);
      return;
    }
  }
  const restoredBody = pending ? JSON.parse(pending.bodyJson) : {};
  const labels = {
    approve: ["同意這筆申請", "同意"],
    return: ["退回申請人補件", "退回補件"],
    reject: ["駁回並終止流程", "確認駁回"],
    delegate: ["轉簽給另一位同仁", "確認轉簽"]
  };
  const requiresComment = action === "return" || action === "reject";
  const requiresDelegate = action === "delegate";
  let directory = [];
  if (requiresDelegate && !pending) {
    try {
      directory = state.preview
        ? demo.directory
        : await api("/api/users/directory?limit=30");
    } catch (error) {
      toast(`無法載入轉簽對象：${error.message}`, true);
      return;
    }
  }
  openModal({
    title: labels[action][0],
    body: `
      ${pending ? '<p role="status">上一次操作尚未確認結果，請重試以確認處理結果。重試會沿用原本內容。</p>' : ""}
      ${
        requiresDelegate
          ? `<div class="field">
              <label for="delegate-user-id">轉簽對象</label>
              <select id="delegate-user-id" name="delegateUserId" required ${pending ? "disabled" : ""}>
                <option value="">請選擇同仁</option>
                ${pending && !directory.some(person => person.id === restoredBody.delegateUserId)
                  ? `<option value="${escapeAttribute(restoredBody.delegateUserId)}" selected>原轉簽對象</option>` : ""}
                ${directory
                  .map(
                    (person) =>
                      `<option value="${escapeAttribute(person.id)}" ${person.id === restoredBody.delegateUserId ? "selected" : ""}>${escapeHtml(
                        person.displayName
                      )}｜${escapeHtml(person.organizationUnitName)}｜${escapeHtml(
                        person.email
                      )}</option>`
                  )
                  .join("")}
              </select>
              <small>僅列出目前啟用中的同仁。</small>
            </div>`
          : ""
      }
      <div class="field">
        <label for="approval-comment">簽核意見${requiresComment ? "（必填）" : "（選填）"}</label>
        <textarea id="approval-comment" name="comment" maxlength="1000" ${pending ? "disabled" : ""} ${requiresComment ? "required" : ""} placeholder="${
          requiresComment ? "請清楚說明原因" : "補充你的判斷依據"
        }">${escapeHtml(restoredBody.comment ?? "")}</textarea>
      </div>
    `,
    confirmLabel: pending ? "重試並確認結果" : labels[action][1],
    danger: action === "reject",
    onConfirm: async (form, confirmButton) => {
      if (!form.reportValidity()) return false;
      if (state.preview) {
        closeModal();
        toast(`預覽：已執行「${labels[action][1]}」`);
        return true;
      }
      confirmButton.disabled = true;
      const data = new FormData(form);
      const body =
        action === "delegate"
          ? {
              delegateUserId: data.get("delegateUserId"),
              comment: data.get("comment") || null
            }
          : { comment: data.get("comment") || null };
      try {
        pending = operationStore.begin(state.me.id, task.id, action, body, task.rowVersion);
        form.querySelectorAll("textarea, select").forEach(input => { input.disabled = true; });
        await api(`/api/tasks/${task.id}/${pending.action}`, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            "If-Match": `"${pending.rowVersion}"`,
            "Idempotency-Key": pending.key
          },
          body: pending.bodyJson
        });
        operationStore.complete(state.me.id, task.id);
        pending = null;
        closeModal();
        toast(`已${labels[action][1]}`);
        navigate("inbox");
        return true;
      } catch (error) {
        const rejected = [422, 428].includes(error.status)
          || (error.status === 409 && error.code === "concurrency_conflict");
        if (rejected) {
          operationStore.complete(state.me.id, task.id);
          pending = null;
          form.querySelectorAll("textarea, select").forEach(input => { input.disabled = false; });
        }
        toast(pending ? `結果尚未確認：${error.message}。請重試以確認原操作結果。` : error.message, true);
        confirmButton.textContent = pending ? "重試並確認結果" : labels[action][1];
        confirmButton.disabled = false;
        return false;
      }
    }
  });
}

async function loadWorkflowDesigner() {
  setLoading();
  try {
    const definitions = state.preview
      ? [...demo.workflows.Leave, ...demo.workflows.Purchase].map((workflow) => ({
          ...workflow,
          isActive: true,
          isSelectable: true,
          versions: [
            {
              id: `version-${workflow.id}`,
              versionNumber: workflow.publishedVersion,
              status: "Published",
              steps: workflow.steps
            }
          ]
        }))
      : await api("/api/admin/workflows/");
    renderWorkflowList(definitions);
  } catch (error) {
    renderError(error, loadWorkflowDesigner);
  }
}

function renderWorkflowList(definitions) {
  elements.root.innerHTML = `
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
        ${
          definitions.length
            ? definitions.map(workflowDefinitionCard).join("")
            : `<div class="empty-state panel">
                <strong>還沒有流程</strong>
                <p>建立第一條可重用的簽核路線，再發布給表單使用。</p>
              </div>`
        }
      </div>
    </section>
  `;
  document.querySelector("#new-workflow").addEventListener("click", () => {
    openWorkflowBuilder();
  });
  document.querySelectorAll("[data-edit-workflow]").forEach((button) => {
    button.addEventListener("click", () => {
      const definition = definitions.find(
        (item) => item.id === button.dataset.editWorkflow
      );
      openWorkflowBuilder(definition);
    });
  });
  document.querySelectorAll("[data-publish-workflow]").forEach((button) => {
    button.addEventListener("click", async () => {
      button.disabled = true;
      const definition = definitions.find((item) => item.id === button.dataset.publishWorkflow);
      try {
        if (!state.preview) await api(`/api/admin/workflows/${definition.id}/versions/${button.dataset.version}/publish`, {
          method: "POST", headers: definitionHeaders(definition.rowVersion)
        });
        toast("流程已發布");
        navigate("workflows");
      } catch (error) {
        toast(error.message, true);
        if (!showDefinitionReload(elements.root, error, "workflows")) button.disabled = false;
      }
    });
  });
}

function workflowDefinitionCard(definition) {
  const latest = definition.versions?.[0];
  const version = definition.versions
    ?.filter((item) => item.status === "Published")
    .sort((a, b) => b.versionNumber - a.versionNumber)[0] ??
    definition.versions?.[0];
  const steps = version?.steps ?? [];
  return `
    <article class="panel workflow-card">
      <header>
        <div>
          <span>${escapeHtml(definition.formType)}</span>
          <h3>${escapeHtml(definition.name)}</h3>
          <p>${escapeHtml(definition.code)} · ${
            version ? `v${version.versionNumber} ${statusLabel(version.status)}` : "尚未發布"
          }</p>
        </div>
        <div class="workflow-flags">
          ${definition.isDefault ? "<b>預設</b>" : ""}
          ${definition.isSelectable ? "<b>可選</b>" : ""}
          ${definition.isActive === false ? "<b>停用</b>" : ""}
        </div>
      </header>
      <div class="route-blueprint">
        ${steps
          .map(
            (step, index) => `
              ${index ? "<i></i>" : ""}
              <div>
                <small>${String(step.sequence).padStart(2, "0")}</small>
                <strong>${escapeHtml(step.name)}</strong>
                <span>${assigneeTypeLabel(step.assigneeType)}</span>
                ${
                  step.conditionSummary || step.conditions?.length
                    ? `<em>條件進入</em>`
                    : ""
                }
              </div>`
          )
          .join("")}
      </div>
      <footer>
        <p>${escapeHtml(definition.description ?? "尚未填寫流程說明")}</p>
        ${latest?.status === "Draft" ? `<button class="text-button" data-publish-workflow="${definition.id}" data-version="${latest.id}">發布草稿 v${latest.versionNumber}</button>` : ""}
        <button class="text-button" data-edit-workflow="${definition.id}">建立新版本 →</button>
      </footer>
    </article>
  `;
}

async function openWorkflowBuilder(definition = null, formTypeOverride = null) {
  setPageMeta(
    "DESIGN / 簽核路線設計",
    definition ? "建立流程新版本" : "建立簽核流程"
  );
  setLoading();
  try {
    if (!state.formDefinitions.length) {
      state.formDefinitions = state.preview
        ? previewForms()
        : await api("/api/admin/forms/");
    }
    const latest = definition?.versions
      ?.slice()
      .sort((a, b) => b.versionNumber - a.versionNumber)[0];
    const formType = formTypeOverride ?? definition?.formType ?? "Leave";
    const [fields, directory] = state.preview
      ? [demoWorkflowFields(formType), demo.directory]
      : await Promise.all([
          api(`/api/admin/workflows/fields?formType=${encodeURIComponent(formType)}`),
          api("/api/users/directory?limit=30")
        ]);
    const steps = latest?.steps?.length
      ? latest.steps
      : [
          {
            name: "直屬主管",
            assigneeType: "DirectManager",
            assigneeUserId: null,
            conditions: []
          }
        ];
    renderWorkflowBuilder(definition, formType, fields, directory, steps);
  } catch (error) {
    renderError(error, () => openWorkflowBuilder(definition, formTypeOverride));
  }
}

function renderWorkflowBuilder(definition, formType, fields, directory, initialSteps) {
  elements.root.innerHTML = `
    <form class="workflow-builder" id="workflow-builder">
      <section class="panel workflow-builder-meta">
        <div class="sheet-heading">
          <div>
            <p class="eyebrow">WORKFLOW BLUEPRINT / 流程藍圖</p>
            <h2>${definition ? "以目前版本建立新版本" : "建立一條可重用路線"}</h2>
            <p>關卡條件以表單欄位為來源；發布後，既有案件仍保留原版本快照。</p>
          </div>
          <span class="status status-draft">草稿</span>
        </div>
        <div class="sheet-section sheet-grid">
          <div class="field">
            <label for="workflow-code">流程代碼</label>
            <input id="workflow-code" name="code" required maxlength="40"
              ${definition ? "readonly" : ""}
              value="${escapeAttribute(definition?.code ?? "")}" placeholder="LEAVE-SPECIAL" />
          </div>
          <div class="field">
            <label for="workflow-name">流程名稱</label>
            <input id="workflow-name" name="name" required maxlength="120"
              value="${escapeAttribute(definition?.name ?? "")}" placeholder="特殊請假流程" />
          </div>
          <div class="field">
            <label for="workflow-form-type">適用表單</label>
            <select id="workflow-form-type" name="formType" ${definition ? "disabled" : ""}>
              ${options([
                ["Leave", "請假申請"],
                ["Purchase", "請購申請"],
                ...state.formDefinitions
                  .filter((form) => form.isActive && form.versions.some((v) => v.status === "Published"))
                  .map((form) => [form.code, `自訂｜${form.name}`])
              ], formType)}
            </select>
          </div>
          <div class="workflow-toggles">
            <label><input type="checkbox" name="isDefault" ${
              definition?.isDefault ? "checked" : ""
            } /> 作為此表單預設流程</label>
            <label><input type="checkbox" name="isSelectable" ${
              definition?.isSelectable !== false ? "checked" : ""
            } /> 允許系統整合指定此流程</label>
          </div>
          <div class="field full">
            <label for="workflow-description">流程說明</label>
            <textarea id="workflow-description" name="description" maxlength="500"
              placeholder="流程用途或適用情況">${escapeHtml(
                definition?.description ?? ""
              )}</textarea>
          </div>
        </div>
      </section>

      <section class="panel workflow-canvas">
        <header class="panel-header">
          <div><h3>簽核關卡</h3><p>由上到下依序執行；未符合條件的關卡會自動略過。</p></div>
          <button class="text-button" type="button" id="add-workflow-step">＋ 新增關卡</button>
        </header>
        <div id="workflow-step-list">
          ${initialSteps
            .map((step, index) =>
              workflowStepBuilderRow(step, index, fields, directory)
            )
            .join("")}
        </div>
      </section>

      <footer class="editor-footer panel">
        <button class="button button-quiet" type="button" id="cancel-workflow">返回流程庫</button>
        <button class="button button-teal" type="submit">儲存並發布</button>
      </footer>
    </form>
  `;
  bindWorkflowBuilder(definition, fields, directory);
}

function workflowStepBuilderRow(step, index, fields, directory) {
  const condition = step.conditions?.[0] ?? null;
  return `
    <div class="workflow-step-editor" data-workflow-step>
      <div class="workflow-step-order">${String(index + 1).padStart(2, "0")}</div>
      <div class="workflow-step-fields">
        <div class="field">
          <label>關卡名稱</label>
          <input name="stepName" required maxlength="120"
            value="${escapeAttribute(step.name ?? "")}" placeholder="例如：人資複核" />
        </div>
        <div class="field">
          <label>簽核人規則</label>
          <select name="assigneeType">
            ${options(
              [
                ["DirectManager", "申請人的直屬主管"],
                ["DepartmentManager", "申請部門主管"],
                ["RootOrganizationManager", "最高組織主管"],
                ["SpecificUser", "指定同仁"]
              ],
              step.assigneeType ?? "DirectManager"
            )}
          </select>
        </div>
        <div class="field">
          <label>指定同仁（僅指定同仁規則）</label>
          <select name="assigneeUserId">
            <option value="">請選擇同仁</option>
            ${directory
              .map(
                (person) =>
                  `<option value="${person.id}" ${
                    person.id === step.assigneeUserId ? "selected" : ""
                  }>${escapeHtml(person.displayName)}｜${escapeHtml(
                    person.organizationUnitName
                  )}</option>`
              )
              .join("")}
          </select>
        </div>
      </div>
      <div class="workflow-condition-row">
        <span>進入條件</span>
        <select name="conditionField">
          <option value="">永遠進入此關卡</option>
          ${fields
            .map(
              (field) =>
                `<option value="${field.key}" ${
                  field.key === condition?.fieldKey ? "selected" : ""
                }>${escapeHtml(field.displayName)}</option>`
            )
            .join("")}
        </select>
        <select name="conditionOperator">
          ${options(
            [
              ["Equals", "="],
              ["NotEquals", "≠"],
              ["GreaterThan", ">"],
              ["GreaterThanOrEqual", "≥"],
              ["LessThan", "<"],
              ["LessThanOrEqual", "≤"],
              ["Contains", "包含"],
              ["IsEmpty", "為空"],
              ["IsNotEmpty", "不為空"]
            ],
            condition?.operator ?? "Equals"
          )}
        </select>
        <input name="conditionValue" value="${escapeAttribute(
          condition?.comparisonValue ?? ""
        )}" placeholder="比較值" />
      </div>
      <button type="button" class="remove-workflow-step" data-remove-workflow-step
        aria-label="移除關卡">×</button>
    </div>
  `;
}

function bindWorkflowBuilder(definition, fields, directory) {
  const form = document.querySelector("#workflow-builder");
  const list = document.querySelector("#workflow-step-list");
  document.querySelector("#cancel-workflow").addEventListener("click", () => {
    navigate("workflows");
  });
  document.querySelector("#workflow-form-type")?.addEventListener("change", (event) => {
    openWorkflowBuilder(null, event.currentTarget.value);
  });
  document.querySelector("#add-workflow-step").addEventListener("click", () => {
    const index = list.querySelectorAll("[data-workflow-step]").length;
    list.insertAdjacentHTML(
      "beforeend",
      workflowStepBuilderRow(
        {
          name: "",
          assigneeType: "DepartmentManager",
          conditions: []
        },
        index,
        fields,
        directory
      )
    );
    bindWorkflowStepRemoveButtons();
    bindWorkflowConditionControls();
  });
  bindWorkflowStepRemoveButtons();
  bindWorkflowConditionControls();
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    const button = form.querySelector("[type='submit']");
    button.disabled = true;
    let savedDraft = false;
    try {
      const payload = readWorkflowBuilder(form, definition);
      if (state.preview) {
        toast("預覽：流程新版本已發布");
        navigate("workflows");
        return;
      }
      const saved = definition
        ? await api(`/api/admin/workflows/${definition.id}/versions`, {
            method: "POST",
            headers: { "Content-Type": "application/json", ...definitionHeaders(definition.rowVersion) },
            body: JSON.stringify(payload)
          })
        : await api("/api/admin/workflows/", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(payload)
          });
      savedDraft = true;
      const workflowId = definition?.id ?? saved.id;
      const version = definition
        ? saved
        : saved.versions.sort((a, b) => b.versionNumber - a.versionNumber)[0];
      await api(
        `/api/admin/workflows/${workflowId}/versions/${version.id}/publish`,
        { method: "POST", headers: definitionHeaders(version.definitionRowVersion ?? saved.rowVersion) }
      );
      toast("流程已發布");
      navigate("workflows");
    } catch (error) {
      toast(error.message, true);
      if (!showDefinitionReload(form, error, "workflows", savedDraft)) button.disabled = false;
    }
  });
}

function bindWorkflowStepRemoveButtons() {
  document.querySelectorAll("[data-remove-workflow-step]").forEach((button) => {
    button.onclick = () => {
      const rows = document.querySelectorAll("[data-workflow-step]");
      if (rows.length === 1) {
        toast("流程至少需要一個關卡", true);
        return;
      }
      button.closest("[data-workflow-step]").remove();
      document.querySelectorAll(".workflow-step-order").forEach((order, index) => {
        order.textContent = String(index + 1).padStart(2, "0");
      });
    };
  });
}

function bindWorkflowConditionControls() {
  document.querySelectorAll("[data-workflow-step]").forEach((row) => {
    const field = row.querySelector("[name='conditionField']");
    const operator = row.querySelector("[name='conditionOperator']");
    const value = row.querySelector("[name='conditionValue']");
    const update = () => {
      const unconditional = !field.value;
      operator.disabled = unconditional;
      value.disabled =
        unconditional || ["IsEmpty", "IsNotEmpty"].includes(operator.value);
      row.querySelector(".workflow-condition-row")
        .classList.toggle("is-unconditional", unconditional);
    };
    field.onchange = update;
    operator.onchange = update;
    update();
  });
}

function readWorkflowBuilder(form, definition) {
  const steps = [...form.querySelectorAll("[data-workflow-step]")].map((row) => {
    const fieldKey = row.querySelector("[name='conditionField']").value;
    const operator = row.querySelector("[name='conditionOperator']").value;
    return {
      name: row.querySelector("[name='stepName']").value.trim(),
      assigneeType: row.querySelector("[name='assigneeType']").value,
      assigneeUserId:
        row.querySelector("[name='assigneeUserId']").value || null,
      conditions: fieldKey
        ? [
            {
              fieldKey,
              operator,
              comparisonValue: ["IsEmpty", "IsNotEmpty"].includes(operator)
                ? null
                : row.querySelector("[name='conditionValue']").value.trim()
            }
          ]
        : []
    };
  });
  return {
    ...(definition
      ? {}
      : {
          code: form.querySelector("[name='code']").value.trim(),
          formType: form.querySelector("[name='formType']").value
        }),
    name: form.querySelector("[name='name']").value.trim(),
    description:
      form.querySelector("[name='description']").value.trim() || null,
    isDefault: form.querySelector("[name='isDefault']").checked,
    isSelectable: form.querySelector("[name='isSelectable']").checked,
    steps
  };
}

function demoWorkflowFields(formType) {
  const dynamicForm = previewForms().find((form) => form.code === formType);
  if (dynamicForm) {
    return dynamicForm.versions[0].fields
      .filter((field) => field.isWorkflowReadable)
      .map((field) => ({ key: field.key, displayName: field.label }));
  }
  return formType === "Leave"
    ? [
        { key: "leave.type", displayName: "假別" },
        { key: "leave.hours", displayName: "請假時數" },
        { key: "leave.startAt", displayName: "開始時間" },
        { key: "leave.endAt", displayName: "結束時間" }
      ]
    : [
        { key: "purchase.totalAmount", displayName: "請購總額" },
        { key: "purchase.requiredDate", displayName: "需求日期" },
        { key: "purchase.vendorName", displayName: "建議供應商" }
      ];
}

function assigneeTypeLabel(type) {
  return (
    {
      DirectManager: "直屬主管",
      DepartmentManager: "部門主管",
      RootOrganizationManager: "最高組織主管",
      SpecificUser: "指定同仁"
    }[type] ?? type
  );
}

function openCompose(type) {
  if (type === "dynamic") {
    openAvailableForms();
    return;
  }
  openEditor(null, type === "leave" ? "Leave" : "Purchase");
}

async function openAttendanceForm(code) {
  if (code === "Leave") {
    openEditor(null, "Leave");
    return;
  }
  try {
    state.availableForms = state.preview
      ? previewForms().map((form) => ({ ...form, publishedVersion: form.versions[0].versionNumber, fields: form.versions[0].fields }))
      : await api("/api/forms/available");
    const form = state.availableForms.find((item) => item.code === code);
    if (!form) throw new Error("此差勤表單目前不可用，請聯絡系統管理員。");
    openDynamicEditor(form);
  } catch (error) {
    toast(error.message, true);
  }
}

async function openEditor(requestId, requestType) {
  if (requestType === "Dynamic") {
    await openDynamicRequest(requestId);
    return;
  }
  state.activeView = "detail";
  setPageMeta(
    `EDIT / ${requestType === "Leave" ? "請假表單" : "請購表單"}`,
    requestId ? "編輯申請" : `建立${requestType === "Leave" ? "請假" : "請購"}單`
  );
  setLoading();
  try {
    let request = null;
    let directory = demo.directory;
    state.editorWorkflows = state.preview ? demo.workflows[requestType] : [];
    if (requestId) {
      request = state.preview
        ? buildDemoDetail(requestId, requestType)
        : await api(
            requestType === "Leave"
              ? `/api/leave-requests/${requestId}`
              : `/api/purchase-requests/${requestId}`
          );
    }
    if (!state.preview) {
      [directory, state.editorWorkflows] = await Promise.all([
        api("/api/users/directory?limit=20"),
        api(`/api/workflows/available?formType=${requestType}`)
      ]);
      if (
        requestType === "Leave" &&
        request?.delegateUserId &&
        !directory.some((person) => person.id === request.delegateUserId)
      ) {
        const selected = await api(
          `/api/users/directory?id=${encodeURIComponent(request.delegateUserId)}&limit=1`
        );
        directory = [...selected, ...directory];
      }
    }
    renderEditor(request, requestType, directory);
  } catch (error) {
    renderError(error, () => openEditor(requestId, requestType));
  }
}

function renderEditor(request, requestType, directory) {
  const isLeave = requestType === "Leave";
  const editable = !request || ["Draft", "Returned"].includes(request.status);
  if (!editable) {
    openDetail(request.id, requestType, null);
    return;
  }
  const selectedDelegate = directory.find(
    (person) => person.id === request?.delegateUserId
  );
  const items =
    request?.items?.length
      ? request.items
      : [{ name: "", specification: "", quantity: 1, unit: "個", unitPrice: 0 }];
  const configuredWorkflow = request?.workflowDefinitionId
    ? state.editorWorkflows.find(workflow => workflow.id === request.workflowDefinitionId)
    : state.editorWorkflows.find(workflow => workflow.isDefault && workflow.isActive !== false);
  const workflowRouteReady = Boolean(configuredWorkflow);

  elements.root.innerHTML = `
    <div class="editor-layout">
      <form class="panel form-sheet" id="request-editor"
        data-request-id="${request?.id ?? ""}"
        data-request-type="${requestType}"
        data-row-version="${request?.rowVersion ?? ""}">
        <div class="sheet-heading">
          <div>
            <p class="eyebrow">${isLeave ? "LEAVE / 請假申請" : "PURCHASE / 請購申請"}</p>
            <h2>${escapeHtml(request?.requestNo ?? "尚未建立單號")}</h2>
            <p>申請人 ${escapeHtml(state.me.displayName)} · ${escapeHtml(state.me.organizationUnitName)}</p>
          </div>
          <span class="status ${statusClass(request?.status ?? "Draft")}">${statusLabel(request?.status ?? "Draft")}</span>
        </div>

        <ol class="form-route" aria-label="表單完成步驟">
          <li class="is-current"><span>01</span>填寫內容</li>
          <li class="${request?.id ? "is-current" : ""}"><span>02</span>附件安全</li>
          <li><span>03</span>確認送出</li>
        </ol>

        ${workflowEditorFields(request)}
        ${isLeave ? leaveEditorFields(request, selectedDelegate) : purchaseEditorFields(request, items)}

        <section class="sheet-section" id="attachment-section">
          <div class="section-title">
            <div><span>03</span><h3>附件</h3></div>
            <p>PDF、JPG 或 PNG；單檔最多 10 MB</p>
          </div>
          ${attachmentEditor(request)}
        </section>

        <footer class="editor-footer">
          <button class="button button-quiet" type="button" id="cancel-editor">返回申請列表</button>
          <div>
            <button class="button button-quiet" type="button" id="save-draft">儲存草稿</button>
            <button class="button button-teal" type="button" id="submit-request" ${workflowRouteReady ? "" : "disabled"}>確認並送出</button>
          </div>
        </footer>
      </form>

      <aside class="editor-aside">
        <section class="panel completion-card">
          <p class="eyebrow">FORM CHECK / 表單檢查</p>
          <strong id="editor-metric">${isLeave ? "0 小時" : "NT$ 0"}</strong>
          <p id="editor-metric-label">${isLeave ? "預估請假時數" : "請購明細總額"}</p>
          <div class="completion-track"><i id="completion-bar"></i></div>
          <small id="completion-copy">填寫內容後會即時檢查完成度</small>
        </section>
        <section class="panel editor-help">
          <h3>簽核路線</h3>
          <p>送出後由系統依表單預設流程派送；申請人不需要選擇簽核流程。</p>
        </section>
      </aside>
    </div>
  `;

  const form = document.querySelector("#request-editor");
  bindEditorEvents(form, request, requestType, directory);
  updateEditorSummary(form, requestType);
  attachLifecycle(request, requestType);
}

function workflowEditorFields(request) {
  const workflows = state.editorWorkflows;
  const selected = request?.workflowDefinitionId
    ? workflows.find(workflow => workflow.id === request.workflowDefinitionId)
    : workflows.find(workflow => workflow.isDefault && workflow.isActive !== false);
  return `
    <section class="sheet-section workflow-choice">
      <div class="section-title">
        <div><span>00</span><h3>簽核路線</h3></div>
        <p>系統依管理員設定自動派送</p>
      </div>
      <input type="hidden" name="workflowDefinitionId" value="${escapeAttribute(request?.workflowDefinitionId ?? "")}">
      ${selected
        ? `<div class="workflow-route-preview" id="workflow-route-preview">${workflowRoutePreview(selected)}</div>`
        : `<div class="upload-gate"><strong>尚未設定預設簽核流程</strong><p>請聯絡管理員完成表單設定後再送出；申請人不需自行選擇流程。</p></div>`}
    </section>
  `;
}

function workflowRoutePreview(workflow) {
  if (!workflow) return "";
  return `
    <strong>${escapeHtml(workflow.name)}</strong>
    <small>${escapeHtml(workflow.description ?? "送出時依表單內容解析實際關卡")}</small>
    <div class="workflow-route-line">
      ${workflow.steps
        .map(
          (step, index) => `
            ${index ? "<i></i>" : ""}
            <span title="${escapeAttribute(step.conditionSummary ?? "固定關卡")}">
              <b>${String(step.sequence).padStart(2, "0")}</b>
              ${escapeHtml(step.name)}
              ${step.conditionSummary ? "<em>條件</em>" : ""}
            </span>`
        )
        .join("")}
    </div>
  `;
}

function leaveEditorFields(request, selectedDelegate) {
  return `
    <section class="sheet-section">
      <div class="section-title">
        <div><span>01</span><h3>請假內容</h3></div>
        <p>草稿可以先不完整，送出前會再次檢查</p>
      </div>
      <div class="sheet-grid">
        <div class="field">
          <label for="leave-type">假別</label>
          <select id="leave-type" name="leaveType">
            ${options(
              [
                ["", "請選擇假別"],
                ["Annual", "特休"],
                ["Personal", "事假"],
                ["Sick", "病假"],
                ["Official", "公假"],
                ["Marriage", "婚假"],
                ["Bereavement", "喪假"]
              ],
              request?.leaveType ?? ""
            )}
          </select>
        </div>
        <div class="field">
          <label for="delegate-search">工作代理人</label>
          <div class="people-picker">
            <input id="delegate-search" autocomplete="off"
              value="${escapeAttribute(selectedDelegate?.displayName ?? "")}"
              placeholder="輸入姓名、Email 或部門" />
            <input type="hidden" name="delegateUserId" value="${escapeAttribute(request?.delegateUserId ?? "")}" />
            <div class="people-results" id="delegate-results" hidden></div>
          </div>
        </div>
        <div class="field">
          <label for="leave-start">開始時間（台北）</label>
          <input id="leave-start" type="datetime-local" name="startAt"
            value="${escapeAttribute(toTaipeiInput(request?.startAt))}" />
        </div>
        <div class="field">
          <label for="leave-end">結束時間（台北）</label>
          <input id="leave-end" type="datetime-local" name="endAt"
            value="${escapeAttribute(toTaipeiInput(request?.endAt))}" />
        </div>
        <div class="field full">
          <label for="leave-reason">請假事由</label>
          <textarea id="leave-reason" name="reason" maxlength="500"
            placeholder="請說明交接安排與必要資訊">${escapeHtml(request?.reason ?? "")}</textarea>
        </div>
      </div>
    </section>
  `;
}

function purchaseEditorFields(request, items) {
  return `
    <section class="sheet-section">
      <div class="section-title">
        <div><span>01</span><h3>請購用途</h3></div>
        <p>說明需要採購什麼，以及何時需要</p>
      </div>
      <div class="sheet-grid">
        <div class="field full">
          <label for="purchase-purpose">用途說明</label>
          <textarea id="purchase-purpose" name="purpose" maxlength="500"
            placeholder="例如：使用者研究訪談與行動測試">${escapeHtml(request?.purpose ?? "")}</textarea>
        </div>
        <div class="field">
          <label for="purchase-date">需求日期</label>
          <input id="purchase-date" type="date" name="requiredDate"
            value="${escapeAttribute(request?.requiredDate ?? "")}" />
        </div>
        <div class="field">
          <label for="purchase-vendor">建議供應商</label>
          <input id="purchase-vendor" name="vendorName" maxlength="200"
            value="${escapeAttribute(request?.vendorName ?? "")}" />
        </div>
      </div>
    </section>
    <section class="sheet-section">
      <div class="section-title">
        <div><span>02</span><h3>採購明細</h3></div>
        <button class="text-button" type="button" id="add-purchase-item">＋ 新增一筆</button>
      </div>
      <div class="purchase-items" id="purchase-items">
        ${items.map((item, index) => purchaseItemRow(item, index)).join("")}
      </div>
    </section>
  `;
}

function purchaseItemRow(item, index) {
  return `
    <div class="purchase-item" data-item-row>
      <div class="item-number">${String(index + 1).padStart(2, "0")}</div>
      <div class="field item-name">
        <label>品名</label>
        <input name="itemName" maxlength="200" value="${escapeAttribute(item.name ?? "")}" />
      </div>
      <div class="field item-spec">
        <label>規格</label>
        <input name="itemSpecification" maxlength="500" value="${escapeAttribute(item.specification ?? "")}" />
      </div>
      <div class="field item-quantity">
        <label>數量</label>
        <input name="itemQuantity" type="number" min="0.01" step="0.01" value="${item.quantity ?? 1}" />
      </div>
      <div class="field item-unit">
        <label>單位</label>
        <input name="itemUnit" maxlength="20" value="${escapeAttribute(item.unit ?? "個")}" />
      </div>
      <div class="field item-price">
        <label>預估單價</label>
        <input name="itemUnitPrice" type="number" min="0" step="1" value="${item.unitPrice ?? 0}" />
      </div>
      <div class="item-total">
        <small>小計</small>
        <strong data-line-total>NT$ ${formatMoney((item.quantity ?? 0) * (item.unitPrice ?? 0))}</strong>
      </div>
      <button class="remove-item" type="button" data-remove-item aria-label="刪除此明細">×</button>
    </div>
  `;
}

function attachmentEditor(request) {
  if (!request?.id) {
    return `
      <div class="upload-gate">
        <strong>先儲存草稿，再加入附件</strong>
        <p>建立單號後即可上傳，系統會自動進行安全掃描。</p>
      </div>
    `;
  }
  const attachments = request.attachments ?? [];
  return `
    <label class="drop-zone" for="attachment-input">
      <input id="attachment-input" type="file" multiple accept=".pdf,.jpg,.jpeg,.png" />
      <span>＋</span>
      <strong>選擇附件</strong>
      <small>可一次選取多個檔案</small>
    </label>
    <div class="attachment-list">
      ${
        attachments.length
          ? attachments
              .map(
                (file) => `
                  <div class="attachment-row">
                    <span class="file-mark">${file.contentType === "application/pdf" ? "PDF" : "IMG"}</span>
                    <div>
                      <strong>${escapeHtml(file.fileName)}</strong>
                      <small>${formatFileSize(file.size)} · ${scanLabel(file.scanStatus)}</small>
                    </div>
                    <span class="scan-status scan-${file.scanStatus.toLowerCase()}">${scanLabel(file.scanStatus)}</span>
                    <button type="button" data-delete-attachment="${file.id}" aria-label="刪除附件">×</button>
                  </div>
                `
              )
              .join("")
          : `<p class="attachment-empty">目前沒有附件</p>`
      }
    </div>
  `;
}

function bindEditorEvents(form, request, requestType, directory) {
  document.querySelector("#cancel-editor").addEventListener("click", () => {
    navigate("requests");
  });
  document.querySelector("#save-draft").addEventListener("click", async (event) => {
    event.currentTarget.disabled = true;
    try {
      await saveEditor(form, requestType, directory, true);
    } finally {
      event.currentTarget.disabled = false;
    }
  });
  document.querySelector("#submit-request").addEventListener("click", async (event) => {
    event.currentTarget.disabled = true;
    try {
      await submitEditor(form, requestType, directory);
    } finally {
      event.currentTarget.disabled = false;
    }
  });

  form.addEventListener("input", () => updateEditorSummary(form, requestType));
  if (requestType === "Leave") {
    bindPeoplePicker(form, directory);
  } else {
    bindPurchaseItems(form);
  }

  document.querySelector("#attachment-input")?.addEventListener("change", async (event) => {
    const files = [...event.currentTarget.files];
    if (!files.length) return;
    await uploadEditorAttachments(form, requestType, directory, files);
  });
  document.querySelectorAll("[data-delete-attachment]").forEach((button) => {
    button.addEventListener("click", async () => {
      await deleteEditorAttachment(
        form,
        requestType,
        directory,
        button.dataset.deleteAttachment
      );
    });
  });
}

function bindPeoplePicker(form, initialDirectory) {
  const input = form.querySelector("#delegate-search");
  const hidden = form.querySelector("[name='delegateUserId']");
  const results = form.querySelector("#delegate-results");
  let timer;
  const renderPeople = (people) => {
    results.innerHTML = people.length
      ? people
          .map(
            (person) => `
              <button type="button" data-person-id="${person.id}" data-person-name="${escapeAttribute(person.displayName)}">
                <span>${escapeHtml(person.displayName)}</span>
                <small>${escapeHtml(person.organizationUnitName)} · ${escapeHtml(person.email)}</small>
              </button>
            `
          )
          .join("")
      : `<p>找不到符合的啟用中同仁</p>`;
    results.hidden = false;
    results.querySelectorAll("[data-person-id]").forEach((button) => {
      button.addEventListener("click", () => {
        hidden.value = button.dataset.personId;
        input.value = button.dataset.personName;
        results.hidden = true;
        updateEditorSummary(form, "Leave");
      });
    });
  };
  input.addEventListener("focus", () => renderPeople(initialDirectory));
  input.addEventListener("input", () => {
    hidden.value = "";
    clearTimeout(timer);
    timer = setTimeout(async () => {
      const keyword = input.value.trim();
      const people = state.preview
        ? demo.directory.filter((person) =>
            `${person.displayName} ${person.email} ${person.organizationUnitName}`
              .toLocaleLowerCase()
              .includes(keyword.toLocaleLowerCase())
          )
        : await api(
            `/api/users/directory?keyword=${encodeURIComponent(keyword)}&limit=20`
          );
      renderPeople(people);
    }, 220);
  });
  document.addEventListener("click", (event) => {
    if (!event.target.closest(".people-picker")) results.hidden = true;
  });
}

function bindPurchaseItems(form) {
  const container = form.querySelector("#purchase-items");
  form.querySelector("#add-purchase-item").addEventListener("click", () => {
    const index = container.querySelectorAll("[data-item-row]").length;
    container.insertAdjacentHTML(
      "beforeend",
      purchaseItemRow(
        { name: "", specification: "", quantity: 1, unit: "個", unitPrice: 0 },
        index
      )
    );
    bindRemoveButtons(form);
    updateEditorSummary(form, "Purchase");
  });
  bindRemoveButtons(form);
}

function bindRemoveButtons(form) {
  const rows = form.querySelectorAll("[data-item-row]");
  rows.forEach((row) => {
    row.querySelector("[data-remove-item]").onclick = () => {
      if (form.querySelectorAll("[data-item-row]").length === 1) {
        toast("請購單至少保留一筆明細", true);
        return;
      }
      row.remove();
      form.querySelectorAll(".item-number").forEach((number, index) => {
        number.textContent = String(index + 1).padStart(2, "0");
      });
      updateEditorSummary(form, "Purchase");
    };
  });
}

function updateEditorSummary(form, requestType) {
  const completionBar = document.querySelector("#completion-bar");
  const completionCopy = document.querySelector("#completion-copy");
  const metric = document.querySelector("#editor-metric");
  if (!completionBar || !metric) return;

  let completed = 0;
  let total = 0;
  if (requestType === "Leave") {
    const values = [
      form.leaveType.value,
      form.startAt.value,
      form.endAt.value,
      form.reason.value.trim(),
      form.delegateUserId.value
    ];
    completed = values.filter(Boolean).length;
    total = values.length;
    metric.textContent = `${calculateLeaveHours(
      form.startAt.value,
      form.endAt.value
    )} 小時`;
  } else {
    const rows = [...form.querySelectorAll("[data-item-row]")];
    const totalAmount = rows.reduce((sum, row) => {
      const quantity = Number(row.querySelector("[name='itemQuantity']").value) || 0;
      const price = Number(row.querySelector("[name='itemUnitPrice']").value) || 0;
      const line = quantity * price;
      row.querySelector("[data-line-total]").textContent = `NT$ ${formatMoney(line)}`;
      return sum + line;
    }, 0);
    metric.textContent = `NT$ ${formatMoney(totalAmount)}`;
    const values = [
      form.purpose.value.trim(),
      form.requiredDate.value,
      rows.length &&
        rows.every(
          (row) =>
            row.querySelector("[name='itemName']").value.trim() &&
            row.querySelector("[name='itemSpecification']").value.trim() &&
            Number(row.querySelector("[name='itemQuantity']").value) > 0 &&
            row.querySelector("[name='itemUnit']").value.trim() &&
            Number(row.querySelector("[name='itemUnitPrice']").value) >= 0
        )
    ];
    completed = values.filter(Boolean).length;
    total = values.length;
    document.querySelector("#editor-metric-label").textContent =
      "請購明細總額（送出時依流程條件判斷）";
  }
  const percent = Math.round((completed / total) * 100);
  completionBar.style.width = `${percent}%`;
  completionCopy.textContent =
    percent === 100 ? "必要內容已填寫，可進行送出檢查" : `必要內容完成 ${percent}%`;
}

function readEditorBody(form, requestType) {
  if (requestType === "Leave") {
    return {
      leaveType: form.leaveType.value || null,
      startAt: taipeiOffsetValue(form.startAt.value),
      endAt: taipeiOffsetValue(form.endAt.value),
      reason: form.reason.value.trim() || null,
      delegateUserId: form.delegateUserId.value || null,
      workflowDefinitionId: form.workflowDefinitionId?.value || null
    };
  }
  return {
    purpose: form.purpose.value.trim() || null,
    requiredDate: form.requiredDate.value || null,
    vendorName: form.vendorName.value.trim() || null,
    workflowDefinitionId: form.workflowDefinitionId?.value || null,
    items: [...form.querySelectorAll("[data-item-row]")].map((row) => ({
      name: row.querySelector("[name='itemName']").value.trim(),
      specification: row.querySelector("[name='itemSpecification']").value.trim(),
      quantity: Number(row.querySelector("[name='itemQuantity']").value),
      unit: row.querySelector("[name='itemUnit']").value.trim(),
      unitPrice: Number(row.querySelector("[name='itemUnitPrice']").value)
    }))
  };
}

async function saveEditor(form, requestType, directory, showSuccess) {
  if (state.preview) {
    const preview = previewRequestFromEditor(form, requestType);
    preview.id ||= crypto.randomUUID();
    preview.requestNo ||= `${requestType === "Leave" ? "LEV" : "PUR"}-PREVIEW`;
    preview.status = "Draft";
    preview.rowVersion = "AAAAAAAAPRE=";
    if (showSuccess) toast("預覽：草稿已儲存");
    renderEditor(preview, requestType, directory);
    return preview;
  }

  const id = form.dataset.requestId;
  const body = readEditorBody(form, requestType);
  const path = requestType === "Leave" ? "/api/leave-requests" : "/api/purchase-requests";
  const response = await api(id ? `${path}/${id}` : `${path}/`, {
    method: id ? "PUT" : "POST",
    headers: {
      "Content-Type": "application/json",
      ...(id ? { "If-Match": `"${form.dataset.rowVersion}"` } : {})
    },
    body: JSON.stringify(body)
  });
  if (showSuccess) toast("草稿已儲存");
  renderEditor(response, requestType, directory);
  return response;
}

function previewRequestFromEditor(form, requestType) {
  const body = readEditorBody(form, requestType);
  return {
    id: form.dataset.requestId,
    requestNo: form.querySelector(".sheet-heading h2").textContent,
    status: "Draft",
    version: 1,
    ...body,
    leaveHours:
      requestType === "Leave"
        ? calculateLeaveHours(form.startAt.value, form.endAt.value)
        : undefined,
    totalAmount:
      requestType === "Purchase"
        ? body.items.reduce((sum, item) => sum + item.quantity * item.unitPrice, 0)
        : undefined,
    requiresGeneralManager:
      requestType === "Purchase"
        ? body.items.reduce((sum, item) => sum + item.quantity * item.unitPrice, 0) >
          50000
        : undefined,
    attachments: []
  };
}

async function submitEditor(form, requestType, directory) {
  if (!validateEditorForSubmit(form, requestType)) return;
  try {
    const saved = await saveEditor(form, requestType, directory, false);
    if (state.preview) {
      toast("預覽：申請已送出並建立簽核路線");
      navigate("requests");
      return;
    }
    await api(`/api/requests/${saved.id}/submit`, {
      method: "POST",
      headers: {
        "If-Match": `"${saved.rowVersion}"`
      }
    });
    toast("申請已送出");
    navigate("requests");
  } catch (error) {
    toast(error.message, true);
  }
}

function validateEditorForSubmit(form, requestType) {
  const body = readEditorBody(form, requestType);
  if (requestType === "Leave") {
    if (
      !body.leaveType ||
      !body.startAt ||
      !body.endAt ||
      !body.reason ||
      !body.delegateUserId
    ) {
      toast("請先填寫假別、起訖時間、事由與工作代理人", true);
      return false;
    }
    if (new Date(body.endAt) <= new Date(body.startAt)) {
      toast("結束時間必須晚於開始時間", true);
      return false;
    }
    return true;
  }
  if (
    !body.purpose ||
    !body.requiredDate ||
    !body.items.length ||
    body.items.some(
      (item) =>
        !item.name ||
        !item.specification ||
        !item.unit ||
        item.quantity <= 0 ||
        item.unitPrice < 0
    )
  ) {
    toast("請填寫用途、需求日期與完整採購明細", true);
    return false;
  }
  return true;
}

async function uploadEditorAttachments(form, requestType, directory, files) {
  const requestId = form.dataset.requestId;
  if (!requestId) {
    toast("請先儲存草稿再上傳附件", true);
    return;
  }
  if (state.preview) {
    const current = previewRequestFromEditor(form, requestType);
    current.id = requestId;
    current.requestNo = form.querySelector(".sheet-heading h2").textContent;
    current.rowVersion = form.dataset.rowVersion;
    current.attachments = files.map((file) => ({
      id: crypto.randomUUID(),
      fileName: file.name,
      contentType: file.type || "application/octet-stream",
      size: file.size,
      scanStatus: "Clean"
    }));
    toast(`預覽：${files.length} 個附件已通過安全掃描`);
    renderEditor(current, requestType, directory);
    return;
  }
  try {
    let current = {
      id: requestId,
      rowVersion: form.dataset.rowVersion
    };
    for (const file of files) {
      const data = new FormData();
      data.append("file", file);
      await api(`/api/requests/${requestId}/attachments`, {
        method: "POST",
        headers: { "If-Match": `"${current.rowVersion}"` },
        body: data
      });
      current = await api(
        requestType === "Leave"
          ? `/api/leave-requests/${requestId}`
          : `/api/purchase-requests/${requestId}`
      );
    }
    toast(`${files.length} 個附件已加入，正在進行安全掃描`);
    renderEditor(current, requestType, directory);
  } catch (error) {
    toast(error.message, true);
  }
}

async function deleteEditorAttachment(
  form,
  requestType,
  directory,
  attachmentId
) {
  if (state.preview) {
    toast("預覽：附件已刪除");
    return;
  }
  try {
    const requestId = form.dataset.requestId;
    await api(`/api/requests/${requestId}/attachments/${attachmentId}`, {
      method: "DELETE",
      headers: { "If-Match": `"${form.dataset.rowVersion}"` }
    });
    const current = await api(
      requestType === "Leave"
        ? `/api/leave-requests/${requestId}`
        : `/api/purchase-requests/${requestId}`
    );
    toast("附件已刪除");
    renderEditor(current, requestType, directory);
  } catch (error) {
    toast(error.message, true);
  }
}

function taipeiOffsetValue(value) {
  return value ? `${value}:00+08:00` : null;
}

function toTaipeiInput(value) {
  if (!value) return "";
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Taipei",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23"
  })
    .formatToParts(new Date(value))
    .reduce((result, part) => ({ ...result, [part.type]: part.value }), {});
  return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`;
}

function calculateLeaveHours(startValue, endValue) {
  if (!startValue || !endValue) return 0;
  const start = new Date(`${startValue}:00+08:00`);
  const end = new Date(`${endValue}:00+08:00`);
  if (end <= start) return 0;
  let total = 0;
  const cursor = new Date(start);
  cursor.setMinutes(Math.ceil(cursor.getMinutes() / 30) * 30, 0, 0);
  while (cursor < end) {
    const taipeiHour = (cursor.getUTCHours() + 8) % 24;
    const taipeiDay = new Date(cursor.getTime() + 8 * 60 * 60 * 1000).getUTCDay();
    if (
      taipeiDay >= 1 &&
      taipeiDay <= 5 &&
      ((taipeiHour >= 9 && taipeiHour < 12) ||
        (taipeiHour >= 13 && taipeiHour < 18))
    ) {
      total += 0.5;
    }
    cursor.setMinutes(cursor.getMinutes() + 30);
  }
  return total;
}

function formatFileSize(bytes) {
  if (bytes < 1024 * 1024) return `${Math.max(1, Math.round(bytes / 1024))} KB`;
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

function scanLabel(status) {
  return (
    {
      Pending: "等待掃描",
      Scanning: "掃描中",
      Clean: "安全",
      Infected: "偵測到風險",
      Error: "掃描失敗"
    }[status] ?? status
  );
}

function openModal({ title, body, confirmLabel, danger = false, onConfirm }) {
  elements.modalRoot.innerHTML = `
    <div class="modal-backdrop" role="presentation">
      <section class="modal" role="dialog" aria-modal="true" aria-labelledby="modal-title">
        <header class="modal-header">
          <div><p class="eyebrow">CONFIRM / 確認操作</p><h2 id="modal-title">${escapeHtml(title)}</h2></div>
          <button class="icon-button" id="modal-close" aria-label="關閉">×</button>
        </header>
        <form id="modal-form">
          <div class="modal-body">${body}</div>
          <footer class="modal-footer">
            <button class="button button-quiet" type="button" id="modal-cancel">取消</button>
            <button class="button ${danger ? "button-danger" : "button-teal"}" type="submit">${escapeHtml(
              confirmLabel
            )}</button>
          </footer>
        </form>
      </section>
    </div>
  `;
  const form = document.querySelector("#modal-form");
  const close = () => closeModal();
  document.querySelector("#modal-close").addEventListener("click", close);
  document.querySelector("#modal-cancel").addEventListener("click", close);
  document.querySelector(".modal-backdrop").addEventListener("click", (event) => {
    if (event.target === event.currentTarget) close();
  });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    await onConfirm(form, form.querySelector("[type='submit']"));
  });
  document.addEventListener("keydown", escapeModal, { once: true });
  requestAnimationFrame(() => {
    form.querySelector("input, select, textarea, button")?.focus();
  });
}

function escapeModal(event) {
  if (event.key === "Escape") closeModal();
}

function closeModal() {
  elements.modalRoot.innerHTML = "";
}

function buildDemoDetail(requestId, requestType) {
  const summary = demo.requests.find((item) => item.id === requestId);
  if (requestType === "Leave") {
    return {
      id: requestId,
      requestNo: summary?.requestNo ?? "LEV-20260724-C108A",
      status: summary?.status ?? "InReview",
      rowVersion: summary?.rowVersion ?? "AAAAAAAAB9I=",
      leaveType: "Annual",
      startAt: "2026-07-29T01:00:00Z",
      endAt: "2026-07-29T10:00:00Z",
      leaveHours: 8,
      reason: summary?.description ?? "家庭照護",
      delegateUserId: demo.directory[0].id,
      workflowDefinitionId: demo.workflows.Leave[0].id,
      attachments: []
    };
  }
  return {
    id: requestId,
    requestNo: summary?.requestNo ?? "PUR-20260725-A34D9",
    status: summary?.status ?? "InReview",
    rowVersion: summary?.rowVersion ?? "AAAAAAAAB9E=",
    purpose: summary?.description ?? "研究訪談用筆電",
    requiredDate: "2026-08-15",
    vendorName: "範例資訊有限公司",
    totalAmount: summary?.totalAmount ?? 42800,
    requiresGeneralManager: (summary?.totalAmount ?? 42800) > 50000,
    workflowDefinitionId: demo.workflows.Purchase[0].id,
    items: [
      {
        name: "筆記型電腦",
        specification: "14 吋、16 GB 記憶體",
        quantity: 1,
        unit: "台",
        unitPrice: 36800
      },
      {
        name: "擴充基座",
        specification: "USB-C 雙螢幕輸出",
        quantity: 1,
        unit: "組",
        unitPrice: 6000
      }
    ],
    attachments: [
      {
        id: "40000000-0000-0000-0000-000000000001",
        fileName: "報價單.pdf",
        contentType: "application/pdf",
        size: 248320,
        scanStatus: "Clean"
      }
    ]
  };
}

function buildDemoTimeline(request, task) {
  return {
    requestId: request.id,
    requestNo: request.requestNo,
    requestType: task?.requestType ?? "Purchase",
    status: request.status,
    workflowName:
      task?.requestType === "Leave" ? "請假標準流程" : "請購標準流程",
    workflowVersion: 1,
    currentRound: 1,
    rounds: [
      {
        round: 1,
        tasks: [
          {
            id: "t-1",
            sequence: 1,
            stepName: "直屬主管",
            assigneeName: task ? state.me.displayName : "張志明",
            status: task ? "Pending" : "Approved",
            createdAtUtc: "2026-07-25T01:22:00Z",
            completedAtUtc: task ? null : "2026-07-25T02:12:00Z",
            actions: task
              ? []
              : [
                  {
                    actionType: "Approve",
                    actorName: "張志明",
                    comment: "預算與用途合理"
                  }
                ]
          },
          {
            id: "t-2",
            sequence: 2,
            stepName: "部門主管",
            assigneeName: "周美玲",
            status: "Waiting",
            actions: []
          }
        ]
      }
    ]
  };
}

async function api(path, options = {}) {
  const response = await apiRaw(path, options);
  if (response.status === 204) return null;
  return response.json();
}

async function apiRaw(path, options = {}) {
  const headers = new Headers(options.headers ?? {});
  const method = (options.method ?? "GET").toUpperCase();
  if (!state.preview && !["GET", "HEAD", "OPTIONS", "TRACE"].includes(method) && state.csrfToken)
    headers.set("X-CSRF-TOKEN", state.csrfToken);
  const response = await fetch(path, { ...options, headers, credentials: "same-origin" });
  if (!response.ok) {
    let problem = null;
    try { problem = await response.clone().json(); } catch { /* Non-JSON error response. */ }
    const error = new Error(await readApiError(response));
    error.status = response.status;
    error.code = problem?.code;
    error.errors = problem?.errors;
    throw error;
  }
  return response;
}

async function readApiError(response) {
  try {
    const body = await response.json();
    if (body.errors) {
      return Object.values(body.errors).flat().join(" ");
    }
    if (body.detail) return body.detail;
    if (body.title) return body.title;
    if (body.message) return body.message;
  } catch {
    // Fall through to the status-based message.
  }
  return `操作未完成（HTTP ${response.status}）`;
}

function setPageMeta(kicker, title) {
  elements.kicker.textContent = kicker;
  elements.kicker.hidden = !kicker;
  elements.title.textContent = title;
}

function setLoading() {
  elements.root.innerHTML = `
    <div class="loading-state">
      <div class="loading-line" aria-label="載入中"></div>
    </div>
  `;
}

function renderError(error, retry) {
  console.error(error);
  elements.root.innerHTML = `
    <div class="error-state">
      <strong>這個畫面目前無法載入</strong>
      <p>${escapeHtml(error.message)}</p>
      <button class="button button-quiet" id="retry-view">再試一次</button>
    </div>
  `;
  document.querySelector("#retry-view").addEventListener("click", retry);
}

function emptyState(title, message) {
  return `
    <div class="empty-state">
      <strong>${escapeHtml(title)}</strong>
      <p>${escapeHtml(message)}</p>
    </div>
  `;
}

function toast(message, isError = false) {
  const item = document.createElement("div");
  item.className = `toast${isError ? " is-error" : ""}`;
  item.textContent = message;
  elements.toastRegion.append(item);
  window.setTimeout(() => item.remove(), 4200);
}

function options(items, selected) {
  return items
    .map(
      ([value, label]) =>
        `<option value="${escapeAttribute(value)}" ${
          value === selected ? "selected" : ""
        }>${escapeHtml(label)}</option>`
    )
    .join("");
}

function typeLabel(type) {
  return { Leave: "請假申請", Purchase: "請購申請", Dynamic: "自訂表單" }[type] ?? type;
}

function statusLabel(status) {
  return (
    {
      Draft: "草稿",
      InReview: "簽核中",
      Returned: "退回補件",
      Approved: "已核准",
      Rejected: "已駁回",
      Cancelled: "已撤回",
      Pending: "待處理",
      Waiting: "等待中",
      Completed: "已完成",
      Delegated: "已轉簽"
    }[status] ?? status
  );
}

function actionLabel(action) {
  return (
    {
      Approve: "同意",
      Return: "退回",
      Reject: "駁回",
      Delegate: "轉簽",
      HandOff: "管理員交接"
    }[action] ?? action
  );
}

function statusClass(status) {
  if (status === "Approved" || status === "Completed") return "status-approved";
  if (status === "Returned") return "status-returned";
  if (status === "Rejected") return "status-rejected";
  if (status === "Draft") return "status-draft";
  return "";
}

function timelineState(status) {
  if (["Approved", "Rejected", "Returned", "Delegated", "Completed"].includes(status)) {
    return "is-complete";
  }
  if (status === "Pending") return "is-current";
  return "";
}

function initials(name) {
  return Array.from(name ?? "—")
    .filter((char) => char.trim())
    .slice(-2)
    .join("");
}

function formatTaipei(value) {
  if (!value) return "—";
  return new Intl.DateTimeFormat("zh-TW", {
    timeZone: "Asia/Taipei",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hour12: false
  }).format(new Date(value));
}

function todayTaipeiKey() {
  const parts = Object.fromEntries(new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Taipei", year: "numeric", month: "2-digit", day: "2-digit"
  }).formatToParts(new Date()).map((item) => [item.type, item.value]));
  return parts.year + "-" + parts.month + "-" + parts.day;
}

function formatTaipeiDate(value) {
  if (!value) return "—";
  return new Intl.DateTimeFormat("zh-TW", {
    timeZone: "Asia/Taipei",
    month: "2-digit",
    day: "2-digit"
  }).format(new Date(value));
}

function formatMoney(value) {
  if (value == null) return "—";
  return new Intl.NumberFormat("zh-TW", {
    maximumFractionDigits: 2
  }).format(value);
}

function startClock() {
  const update = () => {
    elements.clock.textContent = new Intl.DateTimeFormat("zh-TW", {
      timeZone: "Asia/Taipei",
      month: "2-digit",
      day: "2-digit",
      weekday: "short",
      hour: "2-digit",
      minute: "2-digit",
      hour12: false
    }).format(new Date());
  };
  update();
  window.setInterval(update, 30_000);
}

function escapeHtml(value) {
  return String(value ?? "")
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#039;");
}

function escapeAttribute(value) {
  return escapeHtml(value);
}

const formFieldTypes = [
  ["ShortText", "單行文字"],
  ["LongText", "多行文字"],
  ["Number", "數字"],
  ["Date", "日期"],
  ["DateTime", "日期與時間"],
  ["SingleChoice", "單選"],
  ["YesNo", "是／否"]
];

function previewForms() {
  const remoteWork = {
    id: "80000000-0000-0000-0000-000000000001",
    code: "REMOTE-WORK",
    name: "遠端工作申請",
    description: "申請特定日期於公司外工作，並留下聯絡與工作安排。",
    isActive: true,
    versions: [{
      id: "81000000-0000-0000-0000-000000000001",
      versionNumber: 2,
      status: "Published",
      fields: [
        { key: "workDate", label: "遠端日期", fieldType: "Date", isRequired: true, isWorkflowReadable: true, options: [] },
        { key: "location", label: "工作地點", fieldType: "ShortText", isRequired: true, isWorkflowReadable: false, options: [] },
        { key: "plan", label: "工作計畫", fieldType: "LongText", isRequired: true, isWorkflowReadable: false, options: [] }
      ]
    }],
    workflows: [{
      workflowDefinitionId: "70000000-0000-0000-0000-000000000003",
      workflowName: "遠端工作標準流程",
      isDefault: true,
      isSelectable: true
    }]
  };
  const supervisorWorkflow = (id, name) => ({ workflowDefinitionId: id, workflowName: name, isDefault: true, isSelectable: true });
  const previewAttendance = [
    { code: "ATTENDANCE-OVERTIME", name: "加班申請", description: "填寫預計加班時段與工作內容，由直屬主管簽核。", workflow: supervisorWorkflow("70000000-0000-0000-0000-000000000041", "加班申請主管簽核"), fields: [
      ["startat", "預計開始時間", "DateTime", "請依台灣時間填寫。"], ["endat", "預計結束時間", "DateTime", "請依台灣時間填寫。"], ["reason", "工作內容與原因", "LongText", "核准不代表實際出勤或核算時數。"]
    ] },
    { code: "ATTENDANCE-TRAVEL", name: "出差申請", description: "填寫出差期間、地點與目的，由直屬主管簽核。", workflow: supervisorWorkflow("70000000-0000-0000-0000-000000000042", "出差申請主管簽核"), fields: [
      ["startdate", "開始日期", "Date"], ["enddate", "結束日期", "Date"], ["destination", "出差地點", "ShortText"], ["purpose", "出差目的與工作內容", "LongText"]
    ] },
    { code: "ATTENDANCE-PUNCH-CORRECTION", name: "漏打卡／出勤更正", description: "申請補登一筆漏打卡紀錄；核准後新增更正事件，原始打卡不會被覆寫。", workflow: supervisorWorkflow("70000000-0000-0000-0000-000000000043", "漏打卡更正主管簽核"), fields: [
      ["occurredat", "應記錄時間", "DateTime", "請依台灣時間填寫。"], ["punchtype", "打卡類型", "SingleChoice", null, ["ClockIn", "ClockOut"]], ["reason", "更正原因", "LongText"]
    ] }
  ].map((item, index) => ({
    id: `80000000-0000-0000-0000-00000000000${index + 2}`,
    code: item.code, name: item.name, description: item.description, isActive: true,
    versions: [{ id: `81000000-0000-0000-0000-00000000000${index + 2}`, versionNumber: 1, status: "Published",
      fields: item.fields.map(([key, label, fieldType, helpText, options], sequence) => ({ key, label, fieldType, isRequired: true, isWorkflowReadable: false, helpText, options: options ?? [], sequence: sequence + 1 })) }],
    workflows: [item.workflow]
  }));
  return [...previewAttendance, remoteWork];
}

async function loadFormStudio() {
  setLoading();
  try {
    state.formDefinitions = state.preview
      ? previewForms()
      : await api("/api/admin/forms/");
    renderFormLibrary();
  } catch (error) {
    renderError(error, loadFormStudio);
  }
}

function renderFormLibrary() {
  elements.root.innerHTML = `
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
        ${state.formDefinitions.length
          ? state.formDefinitions.map(formDefinitionCard).join("")
          : emptyState("尚未建立自訂表單", "先建立第一份表單，發布後即可提供同仁填寫。")}
      </div>
    </section>`;
  document.querySelector("#new-form-definition").addEventListener(
    "click", () => openFormBuilder());
  document.querySelectorAll("[data-edit-form]").forEach((button) => {
    button.addEventListener("click", () => openFormBuilder(
      state.formDefinitions.find((x) => x.id === button.dataset.editForm)));
  });
  document.querySelectorAll("[data-fill-form]").forEach((button) => {
    button.addEventListener("click", () => openDynamicEditor(
      state.formDefinitions.find((x) => x.id === button.dataset.fillForm)));
  });
  document.querySelectorAll("[data-publish-form]").forEach((button) => {
    button.addEventListener("click", async () => {
      button.disabled = true;
      try {
        const definition = state.formDefinitions.find((item) => item.id === button.dataset.publishForm);
        if (!state.preview) await api(`/api/admin/forms/${button.dataset.publishForm}/versions/${button.dataset.version}/publish`, {
          method: "POST", headers: definitionHeaders(definition.rowVersion)
        });
        toast("表單已發布");
        navigate("forms");
      } catch (error) {
        toast(error.message, true);
        if (!showDefinitionReload(elements.root, error, "forms")) button.disabled = false;
      }
    });
  });
}

function formDefinitionCard(definition) {
  const published = definition.versions.find((x) => x.status === "Published");
  const latest = definition.versions[0];
  return `
    <article class="panel form-definition-card">
      <div class="form-card-index">${escapeHtml(definition.code)}</div>
      <div class="form-card-body">
        <div class="form-card-title">
          <div><h3>${escapeHtml(definition.name)}</h3>
          <p>${escapeHtml(definition.description ?? "尚未提供說明")}</p></div>
          <span class="status ${published ? "status-approved" : "status-draft"}">
            ${published ? `已發布 v${published.versionNumber}` : "草稿"}
          </span>
        </div>
        <div class="form-schema-strip">
          ${(published ?? latest)?.fields?.slice(0, 5).map((field) =>
            `<span><i>${fieldTypeGlyph(field.fieldType)}</i>${escapeHtml(field.label)}</span>`
          ).join("") ?? ""}
        </div>
        <div class="form-card-meta">
          <span>${(published ?? latest)?.fields?.length ?? 0} 個欄位</span>
          <span>${definition.workflows.length} 條流程</span>
          <span>版本 ${definition.versions.length}</span>
          ${latest?.status === "Draft" ? `<span>待發布 v${latest.versionNumber}：${escapeHtml(latest.name ?? definition.name)}</span>` : ""}
        </div>
        <footer>
          ${published ? `<button class="text-button" data-fill-form="${definition.id}">填寫表單 →</button>` : "<span></span>"}
          ${latest?.status === "Draft" ? `<button class="text-button" data-publish-form="${definition.id}" data-version="${latest.id}">發布草稿 v${latest.versionNumber}</button>` : ""}
          <button class="text-button" data-edit-form="${definition.id}">建立新版本 →</button>
        </footer>
      </div>
    </article>`;
}

async function openFormBuilder(definition = null) {
  state.activeView = "forms";
  setPageMeta("FORM CANVAS / 表單畫布", definition ? "建立新版本" : "建立表單");
  setLoading();
  try {
    const formType = definition?.code;
    const workflows = formType && !state.preview
      ? await api(`/api/admin/workflows/?formType=${encodeURIComponent(formType)}`)
      : [];
    const source = definition?.versions?.[0]?.fields ?? [
      { key: "subject", label: "申請主旨", fieldType: "ShortText", isRequired: true, isWorkflowReadable: false, helpText: "", options: [] }
    ];
    const latest = definition?.versions?.[0];
    const editorDefinition = definition && latest ? {
      ...definition,
      name: latest.name ?? definition.name,
      description: Object.hasOwn(latest, "description") ? latest.description : definition.description,
      workflows: latest.workflows ?? definition.workflows
    } : definition;
    renderFormBuilder(editorDefinition, source, workflows);
  } catch (error) {
    renderError(error, () => openFormBuilder(definition));
  }
}

function renderFormBuilder(definition, fields, workflows) {
  elements.root.innerHTML = `
    <form id="form-builder" class="form-builder">
      <section class="panel form-builder-meta">
        <div>
          <p class="eyebrow">FORM IDENTITY / 表單識別</p>
          <h2>${definition ? "以既有版本建立新稿" : "命名這份表單"}</h2>
        </div>
        <div class="sheet-grid">
          <div class="field"><label>表單代碼</label>
            <input name="code" maxlength="40" required pattern="[A-Za-z][A-Za-z0-9-]+"
              ${definition ? "readonly" : ""} value="${escapeAttribute(definition?.code ?? "")}"
              placeholder="REMOTE-WORK" /></div>
          <div class="field"><label>表單名稱</label>
            <input name="name" maxlength="120" required
              value="${escapeAttribute(definition?.name ?? "")}" placeholder="遠端工作申請" /></div>
          <div class="field full"><label>使用說明</label>
            <textarea name="description" maxlength="500"
              placeholder="讓填表人知道何時使用這份表單。">${escapeHtml(definition?.description ?? "")}</textarea></div>
        </div>
      </section>
      <div class="form-workbench">
        <aside class="panel field-toolbox">
          <p class="eyebrow">FIELD KIT / 欄位工具</p>
          <h3>加入欄位</h3>
          ${formFieldTypes.map(([type, label]) =>
            `<button type="button" data-add-form-field="${type}">
              <i>${fieldTypeGlyph(type)}</i><span>${label}<small>${fieldTypeHint(type)}</small></span>
            </button>`).join("")}
        </aside>
        <section class="panel form-canvas">
          <div class="canvas-ruler"><span>A4 / LIVE PREVIEW</span><i></i></div>
          <header>
            <small>${escapeHtml(definition?.code ?? "NEW-FORM")}</small>
            <h2 id="canvas-form-name">${escapeHtml(definition?.name ?? "未命名表單")}</h2>
            <p>請依序完成下列欄位。</p>
          </header>
          <div id="form-field-canvas">
            ${fields.map((field, index) => formFieldEditor(field, index)).join("")}
          </div>
          <button type="button" class="canvas-add" data-add-form-field="ShortText">＋ 在表尾加入欄位</button>
        </section>
        <aside class="panel form-release-panel">
          <p class="eyebrow">RELEASE / 發布設定</p>
          <h3>這份表單走哪些流程？</h3>
          ${definition
            ? workflows.length
              ? `<div class="workflow-binding-list">${workflows.map((workflow) =>
                  `<label><input type="checkbox" name="workflowIds" value="${workflow.id}"
                    ${definition.workflows.some((x) => x.workflowDefinitionId === workflow.id) ? "checked" : ""} />
                    <span>${escapeHtml(workflow.name)}<small>${workflow.code}</small></span></label>`
                ).join("")}</div>
                <label class="default-workflow-field">預設流程
                  <select name="defaultWorkflowId"><option value="">不指定</option>
                    ${workflows.map((x) => `<option value="${x.id}" ${
                      definition.workflows.some((b) => b.workflowDefinitionId === x.id && b.isDefault) ? "selected" : ""
                    }>${escapeHtml(x.name)}</option>`).join("")}
                  </select></label>`
              : `<div class="release-note"><strong>尚無適用流程</strong><p>先發布表單，再到流程設定建立適用「${escapeHtml(definition.code)}」的流程；之後回來建立新版本即可綁定。</p></div>`
            : `<div class="release-note"><strong>先取得表單代碼</strong><p>第一次發布後，流程設計器就能讀取標記為「可供流程判斷」的欄位。</p></div>`}
          <div class="version-safety"><span>◉</span><p><strong>版本快照已開啟</strong><small>發布不會覆蓋歷史案件。</small></p></div>
        </aside>
      </div>
      <footer class="form-builder-actions">
        <button type="button" class="button button-quiet" id="cancel-form-builder">返回表單庫</button>
        <button type="submit" name="releaseAction" value="draft" class="button button-quiet">儲存草稿</button>
        <button type="submit" name="releaseAction" value="publish" class="button button-teal">儲存並發布</button>
      </footer>
    </form>`;
  bindFormBuilder(definition);
}

function formFieldEditor(field, index) {
  return `
    <article class="form-field-editor" data-form-field>
      <div class="field-grip" title="欄位順序">${String(index + 1).padStart(2, "0")}</div>
      <div class="field-editor-main">
        <div class="field-editor-line">
          <input name="fieldLabel" required maxlength="120" value="${escapeAttribute(field.label)}" aria-label="欄位名稱" />
          <select name="fieldType" aria-label="欄位類型">${options(formFieldTypes, field.fieldType)}</select>
          <button type="button" data-remove-form-field aria-label="移除欄位">×</button>
        </div>
        <div class="field-editor-settings">
          <label>鍵值 <input name="fieldKey" required value="${escapeAttribute(field.key)}"
            pattern="[A-Za-z][A-Za-z0-9_]*" /></label>
          <label>提示 <input name="fieldHelp" maxlength="300" value="${escapeAttribute(field.helpText ?? "")}" /></label>
          <label class="field-check"><input type="checkbox" name="fieldRequired" ${field.isRequired ? "checked" : ""} /> 必填</label>
          <label class="field-check"><input type="checkbox" name="fieldWorkflow" ${field.isWorkflowReadable ? "checked" : ""} /> 可供流程判斷</label>
        </div>
        <div class="choice-options ${field.fieldType === "SingleChoice" ? "" : "is-hidden"}">
          <label>選項（每行一個）<textarea name="fieldOptions">${escapeHtml((field.options ?? []).join("\n"))}</textarea></label>
        </div>
      </div>
    </article>`;
}

function bindFormBuilder(definition) {
  const form = document.querySelector("#form-builder");
  const canvas = document.querySelector("#form-field-canvas");
  form.name.addEventListener("input", () => {
    document.querySelector("#canvas-form-name").textContent =
      form.name.value || "未命名表單";
  });
  document.querySelector("#cancel-form-builder").addEventListener(
    "click", () => navigate("forms"));
  document.querySelectorAll("[data-add-form-field]").forEach((button) => {
    button.addEventListener("click", () => {
      const type = button.dataset.addFormField;
      const index = canvas.querySelectorAll("[data-form-field]").length;
      canvas.insertAdjacentHTML("beforeend", formFieldEditor({
        key: `field${index + 1}`, label: "新欄位", fieldType: type,
        isRequired: false, isWorkflowReadable: false, helpText: "",
        options: type === "SingleChoice" ? ["選項一", "選項二"] : []
      }, index));
      bindFormFieldControls(canvas);
    });
  });
  bindFormFieldControls(canvas);
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const publish = event.submitter?.value !== "draft";
    const buttons = [...form.querySelectorAll("[type='submit']")];
    buttons.forEach((button) => { button.disabled = true; });
    let savedDraft = false;
    try {
      const payload = readFormBuilder(form);
      if (state.preview) {
        toast(publish ? "預覽模式：表單已發布" : "預覽模式：草稿已儲存");
        navigate("forms");
        return;
      }
      const saved = definition
        ? await api(`/api/admin/forms/${definition.id}/versions`, {
            method: "POST", headers: { "Content-Type": "application/json", ...definitionHeaders(definition.rowVersion) },
            body: JSON.stringify(payload)
          })
        : await api("/api/admin/forms/", {
            method: "POST", headers: { "Content-Type": "application/json" },
            body: JSON.stringify(payload)
          });
      savedDraft = true;
      const definitionId = definition?.id ?? saved.id;
      const version = definition
        ? saved
        : saved.versions.find((x) => x.status === "Draft");
      if (publish) await api(`/api/admin/forms/${definitionId}/versions/${version.id}/publish`, {
        method: "POST", headers: definitionHeaders(version.definitionRowVersion ?? saved.rowVersion)
      });
      toast(publish ? "表單已發布" : "草稿已儲存，正式表單維持原版本");
      navigate("forms");
    } catch (error) {
      toast(error.message, true);
      showDefinitionReload(form, error, "forms", savedDraft);
    } finally {
      buttons.forEach((button) => { button.disabled = form.dataset.definitionReloadRequired === "true"; });
    }
  });
}

function bindFormFieldControls(canvas) {
  canvas.querySelectorAll("[data-form-field]").forEach((row) => {
    row.querySelector("[data-remove-form-field]").onclick = () => {
      if (canvas.querySelectorAll("[data-form-field]").length === 1) {
        toast("表單至少需要一個欄位。", true);
        return;
      }
      row.remove();
      canvas.querySelectorAll(".field-grip").forEach((x, index) => {
        x.textContent = String(index + 1).padStart(2, "0");
      });
    };
    row.querySelector("[name='fieldType']").onchange = (event) => {
      row.querySelector(".choice-options").classList.toggle(
        "is-hidden", event.currentTarget.value !== "SingleChoice");
    };
  });
}

function readFormBuilder(form) {
  const workflowIds = [...form.querySelectorAll("[name='workflowIds']:checked")]
    .map((x) => x.value);
  return {
    code: form.code.value.trim().toUpperCase(),
    name: form.name.value.trim(),
    description: form.description.value.trim() || null,
    fields: [...form.querySelectorAll("[data-form-field]")].map((row) => ({
      key: row.querySelector("[name='fieldKey']").value.trim(),
      label: row.querySelector("[name='fieldLabel']").value.trim(),
      fieldType: row.querySelector("[name='fieldType']").value,
      isRequired: row.querySelector("[name='fieldRequired']").checked,
      isWorkflowReadable: row.querySelector("[name='fieldWorkflow']").checked,
      helpText: row.querySelector("[name='fieldHelp']").value.trim() || null,
      options: row.querySelector("[name='fieldType']").value === "SingleChoice"
        ? row.querySelector("[name='fieldOptions']").value.split("\n").map((x) => x.trim()).filter(Boolean)
        : []
    })),
    workflowDefinitionIds: workflowIds,
    defaultWorkflowDefinitionId:
      form.defaultWorkflowId?.value || null
  };
}

function definitionHeaders(rowVersion) {
  return rowVersion ? { "If-Match": `"${rowVersion}"` } : {};
}

function showDefinitionReload(container, error, view, savedDraft = false) {
  container.querySelector("[data-compatibility-errors]")?.remove();
  if (error.code === "workflow_incompatible") {
    const messages = Object.values(error.errors ?? {}).flat();
    container.insertAdjacentHTML("afterbegin", `<section class="panel" data-compatibility-errors role="alert">
      <h3>表單與簽核流程不相容</h3>
      <ul>${messages.map((message) => `<li>${escapeHtml(message)}</li>`).join("")}</ul>
      <p>請修正欄位或條件；表單如需改用不同欄位型別，可建立另一條相容流程後重新綁定。</p>
    </section>`);
  }
  if (!savedDraft && !["concurrency_conflict", "version_required", "invalid_version"].includes(error.code)) return false;
  container.dataset.definitionReloadRequired = "true";
  if (!container.querySelector("[data-definition-reload]")) {
    container.insertAdjacentHTML("afterbegin", `<section class="panel" data-definition-reload role="alert">
      <p>${savedDraft ? "草稿已儲存，發布尚未確認。請返回列表確認版本狀態，再決定是否發布。" : "設定已更新，請先複製需要保留的編輯內容，再載入最新資料後操作。"}</p>
      <button type="button" class="button button-quiet">返回並載入最新設定</button>
    </section>`);
    container.querySelector("[data-definition-reload] button").addEventListener("click", () => navigate(view));
  }
  return true;
}

async function openAvailableForms() {
  state.activeView = "forms";
  setPageMeta("AVAILABLE FORMS / 可用表單", "選擇自訂表單");
  setLoading();
  try {
    state.availableForms = state.preview
      ? previewForms().map((form) => ({
          ...form,
          publishedVersion: form.versions[0].versionNumber,
          fields: form.versions[0].fields
        }))
      : await api("/api/forms/available");
    elements.root.innerHTML = `
      <section class="available-forms">
        <header><p class="eyebrow">START A REQUEST / 建立申請</p>
          <h2>選擇要填寫的表單</h2><p>每張表單都已連接發布中的簽核流程。</p></header>
        <div class="form-library">
          ${state.availableForms.map((form) => `
            <button class="panel available-form-card" data-open-dynamic="${form.id}">
              <span>${escapeHtml(form.code)}</span><h3>${escapeHtml(form.name)}</h3>
              <p>${escapeHtml(form.description ?? "")}</p>
              <footer><small>${form.fields.length} 個欄位 · v${form.publishedVersion}</small><b>開始填寫 →</b></footer>
            </button>`).join("")}
        </div>
      </section>`;
    document.querySelectorAll("[data-open-dynamic]").forEach((button) =>
      button.addEventListener("click", () => openDynamicEditor(
        state.availableForms.find((x) => x.id === button.dataset.openDynamic))));
  } catch (error) {
    renderError(error, openAvailableForms);
  }
}

async function openDynamicRequest(requestId) {
  setLoading();
  try {
    if (state.preview) {
      const form = previewForms()[0];
      openDynamicEditor(form);
      return;
    }
    const request = await api(`/api/dynamic-requests/${requestId}`);
    openDynamicEditor(null, request);
  } catch (error) {
    renderError(error, () => openDynamicRequest(requestId));
  }
}

function openDynamicEditor(formDefinition, request = null) {
  if (request && !['Draft', 'Returned'].includes(request.status)) {
    openDetail(request.id, 'Dynamic', null); return;
  }
  if (request) {
    formDefinition = {
      id: request.formDefinitionId, code: request.formCode, name: request.formName,
      description: request.description, formVersionId: request.formVersionId,
      publishedVersion: request.formVersion, fields: request.fields, workflows: request.workflows
    };
  } else if (formDefinition.versions) {
    const published = formDefinition.versions.find((version) => version.status === "Published");
    if (published) formDefinition = {
      ...formDefinition, ...published, id: formDefinition.id,
      name: published.name ?? formDefinition.name,
      description: Object.hasOwn(published, "description") ? published.description : formDefinition.description,
      workflows: published.workflows ?? formDefinition.workflows,
      formVersionId: published.id, publishedVersion: published.versionNumber
    };
  }
  state.activeView = "detail";
  setPageMeta(`FORM / ${formDefinition.code}`, formDefinition.name);
  const fields = formDefinition.fields
    ?? formDefinition.versions?.find((x) => x.status === "Published")?.fields
    ?? [];
  const workflows = formDefinition.workflows ?? [];
  const selectedWorkflow = request?.workflowDefinitionId
    ? workflows.find((x) => x.workflowDefinitionId === request.workflowDefinitionId)
    : workflows.find((x) => x.isDefault && x.isAvailable !== false);
  const workflowRouteReady = Boolean(selectedWorkflow && selectedWorkflow.isAvailable !== false);
  elements.root.innerHTML = `
    <div class="dynamic-editor-layout">
      <form class="panel dynamic-form-sheet" id="dynamic-request-editor"
        data-id="${request?.id ?? ""}" data-row-version="${request?.rowVersion ?? ""}">
        <header class="dynamic-form-head">
          <div><p class="eyebrow">${escapeHtml(formDefinition.code)} / v${formDefinition.publishedVersion ?? request?.formVersion ?? ""}</p>
          <h2>${escapeHtml(formDefinition.name)}</h2>
          <p>${escapeHtml(formDefinition.description ?? "請完成以下欄位。")}</p></div>
          <span class="status status-draft">${statusLabel(request?.status ?? "Draft")}</span>
        </header>
        <div class="dynamic-field-list">
          ${fields.map((field, index) => dynamicInput(field, request?.values?.[field.key], index)).join("")}
        </div>
        <section class="dynamic-workflow-choice">
          <div><p class="eyebrow">APPROVAL ROUTE / 簽核路線</p><h3>系統依表單設定自動派送</h3></div>
          <input type="hidden" name="workflowDefinitionId" value="${escapeAttribute(request?.workflowDefinitionId ?? "")}">
          ${selectedWorkflow && selectedWorkflow.isAvailable !== false
            ? `<div class="dynamic-workflow-summary"><span>本表單預設流程</span><strong>${escapeHtml(selectedWorkflow.workflowName)}</strong><small>申請人無須挑選，送出後依此流程開始簽核。</small></div>`
            : `<p class="field-error">${request?.workflowDefinitionId
              ? "此草稿原指定的簽核流程目前無法使用，請聯絡管理員確認流程設定。"
              : "管理員尚未設定可用的預設簽核流程，請聯絡管理員完成設定後再送出。"}</p>`}
        </section>
        <footer class="editor-footer">
          <button type="button" class="button button-quiet" id="cancel-dynamic">返回表單列表</button>
          <div><button type="button" class="button button-quiet" id="save-dynamic">儲存草稿</button>
          <button type="button" class="button button-teal" id="submit-dynamic" ${workflowRouteReady ? "" : "disabled"}>送出申請</button></div>
        </footer>
      </form>
      <aside class="panel dynamic-form-guide">
        <p class="eyebrow">FORM MAP / 欄位地圖</p><strong>${fields.length}</strong><span>個欄位</span>
        <ol>${fields.map((field, index) =>
          `<li><span>${String(index + 1).padStart(2, "0")}</span>${escapeHtml(field.label)}${field.isRequired ? "<b>必填</b>" : ""}</li>`
        ).join("")}</ol>
      </aside>
    </div>`;
  const editor = document.querySelector("#dynamic-request-editor");
  document.querySelector("#cancel-dynamic").addEventListener("click", openAvailableForms);
  document.querySelector("#save-dynamic").addEventListener("click", () =>
    saveDynamicEditor(editor, formDefinition, fields, false));
  document.querySelector("#submit-dynamic").addEventListener("click", () =>
    saveDynamicEditor(editor, formDefinition, fields, true));
    attachLifecycle(request, 'Dynamic');
}

function dynamicInput(field, value, index) {
  const required = field.isRequired ? "required" : "";
  const normalized = field.fieldType === "DateTime" && typeof value === "string" ? value.slice(0, 16) : value ?? "";
  let control;
  if (field.fieldType === "LongText") {
    control = `<textarea name="${escapeAttribute(field.key)}" maxlength="4000" ${required}>${escapeHtml(normalized)}</textarea>`;
  } else if (field.fieldType === "SingleChoice") {
    control = `<select name="${escapeAttribute(field.key)}" ${required}><option value="">請選擇</option>${
      (field.options ?? []).map((option) => `<option value="${escapeAttribute(option)}" ${
        option === normalized ? "selected" : ""
      }>${escapeHtml(field.key === "punchtype" ? ({ ClockIn: "上班打卡", ClockOut: "下班打卡" }[option] ?? option) : option)}</option>`).join("")}</select>`;
  } else if (field.fieldType === "YesNo") {
    control = `<select name="${escapeAttribute(field.key)}" ${required}>
      <option value="">請選擇</option><option value="true" ${normalized === true ? "selected" : ""}>是</option>
      <option value="false" ${normalized === false ? "selected" : ""}>否</option></select>`;
  } else {
    const type = ({ Number: "number", Date: "date", DateTime: "datetime-local" })[field.fieldType] ?? "text";
    const constraints = field.fieldType === "ShortText" ? 'maxlength="200"' : field.fieldType === "Number" ? 'step="any"' : "";
    control = `<input type="${type}" name="${escapeAttribute(field.key)}" value="${escapeAttribute(normalized)}" ${constraints} ${required} />`;
  }
  return `<div class="dynamic-field">
    <span>${String(index + 1).padStart(2, "0")}</span>
    <label>${escapeHtml(field.label)}${field.isRequired ? "<b>*</b>" : ""}
      ${control}<small>${escapeHtml(field.helpText ?? "")}</small></label>
  </div>`;
}

async function saveDynamicEditor(editor, formDefinition, fields, submit) {
  if (submit && !editor.reportValidity()) return;
  const button = document.querySelector(submit ? "#submit-dynamic" : "#save-dynamic");
  button.disabled = true;
  try {
    const values = {};
    fields.forEach((field) => {
      const raw = editor.elements[field.key].value;
      values[field.key] = field.fieldType === "Number"
        ? (raw === "" ? null : Number(raw))
        : field.fieldType === "DateTime" && formDefinition.code?.startsWith("ATTENDANCE-")
          ? (raw ? `${raw}:00+08:00` : null)
        : field.fieldType === "YesNo"
          ? (raw === "" ? null : raw === "true")
          : (raw || null);
    });
    const body = {
      formDefinitionId: formDefinition.id,
      formVersionId: formDefinition.formVersionId ?? null,
      workflowDefinitionId: editor.workflowDefinitionId?.value || null,
      values
    };
    if (state.preview) {
      toast(submit ? "預覽模式：申請已送出" : "預覽模式：草稿已儲存");
      if (submit) navigate("requests");
      return;
    }
    const id = editor.dataset.id;
    const response = await api(id ? `/api/dynamic-requests/${id}` : "/api/dynamic-requests/", {
      method: id ? "PUT" : "POST",
      headers: {
        "Content-Type": "application/json",
        ...(id ? { "If-Match": `"${editor.dataset.rowVersion}"` } : {})
      },
      body: JSON.stringify(body)
    });
    if (submit) {
      await api(`/api/requests/${response.id}/submit`, {
        method: "POST", headers: { "If-Match": `"${response.rowVersion}"` }
      });
      toast("申請已送出");
      navigate("requests");
    } else {
      toast("草稿已儲存");
      openDynamicEditor(formDefinition, response);
    }
  } catch (error) {
    toast(error.message, true);
  } finally {
    button.disabled = false;
  }
}

function fieldTypeGlyph(type) {
  return ({ ShortText: "Aa", LongText: "¶", Number: "12", Date: "日",
    DateTime: "時", SingleChoice: "◉", YesNo: "✓" })[type] ?? "＋";
}

function fieldTypeHint(type) {
  return ({ ShortText: "姓名、主旨、地點", LongText: "原因、說明、備註",
    Number: "數量、金額、分數", Date: "單一日期", DateTime: "日期與時間",
    SingleChoice: "固定選項擇一", YesNo: "布林條件" })[type] ?? "";
}

initialize();



