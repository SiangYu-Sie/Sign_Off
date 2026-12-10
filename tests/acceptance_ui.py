"""Real cookie / CSRF / SQL Server checks. Run via IntegrationChecks --ui-check only."""
import json
import os
from datetime import datetime, timedelta, timezone
from pathlib import Path
from uuid import uuid4

from playwright.sync_api import sync_playwright, expect

BASE = os.environ["APPROVALFLOW_ACCEPTANCE_URL"]
assert BASE.startswith("http://127.0.0.1:"), "Use the disposable UI fixture runner"
ARTIFACTS = Path(__file__).parent / "ui-artifacts" / "acceptance"
ARTIFACTS.mkdir(parents=True, exist_ok=True)
PASSWORD = "Acceptance-password-2026"


def api(context, method, path, body=None, version=None, expected=200, extra_headers=None):
    headers = {}
    if method != "GET":
        csrf = context.request.get(BASE + "/api/auth/csrf").json()["token"]
        headers["X-CSRF-TOKEN"] = csrf
    if version:
        headers["If-Match"] = '"' + version + '"'
    if extra_headers:
        headers.update(extra_headers)
    response = context.request.fetch(BASE + path, method=method, data=body, headers=headers)
    assert response.status == expected, (method, path, response.status, response.text())
    return response.json() if response.body() else None


def login(page, employee="UI-ADMIN"):
    page.goto(BASE)
    page.wait_for_load_state("networkidle")
    page.locator("#login-employee").fill(employee)
    page.locator("#login-password").fill(PASSWORD)
    page.locator("#login-form button[type=submit]").click()
    expect(page.locator("#welcome-screen")).to_be_hidden()
    expect(page.locator("#page-title")).to_have_text("工作台")
    page.wait_for_load_state("networkidle")


def navigate(page, view):
    target = page.locator(f'[data-view="{view}"]')
    menu = target.locator("xpath=ancestor::details[contains(@class, 'header-menu')]")
    if menu.count() and not target.is_visible():
        menu.locator("summary").click()
    target.click()
    page.wait_for_load_state("networkidle")
    expect(page.locator("#view-root .loading-state")).to_have_count(0)


def screenshot_without_toasts(page, path):
    page.locator(".toast").evaluate_all("items => items.forEach(item => item.remove())")
    page.screenshot(path=path, full_page=True)


with sync_playwright() as p:
    browser = p.chromium.launch(headless=True)
    errors = []
    for label, viewport in [("desktop", {"width": 1440, "height": 1000}),
                            ("mobile", {"width": 390, "height": 844})]:
        context = browser.new_context(viewport=viewport)
        page = context.new_page()
        page.on("pageerror", lambda error: (errors.append(str(error)), print("PAGE ERROR:", error, flush=True)))
        login(page, "UI-ADMIN" if label == "desktop" else "UI-ADMIN-MOBILE")
        users = api(context, "GET", "/api/admin/users")
        manager = next(x for x in users if x["employeeNumber"] == "UI-MANAGER")
        admin = next(x for x in users if x["employeeNumber"] == "UI-ADMIN")
        code = "UI-" + label.upper()
        fields = [{"key": "amount", "label": "金額", "fieldType": "Number", "isRequired": True,
                   "isWorkflowReadable": True}]
        form = api(context, "POST", "/api/admin/forms", {"code": code, "name": code, "description": "版本隔離驗收", "fields": fields}, expected=201)
        form_id = form["id"]
        form = api(context, "POST", f'/api/admin/forms/{form_id}/versions/{form["versions"][0]["id"]}/publish', version=form["rowVersion"])
        flow = api(context, "POST", "/api/admin/workflows", {"code": code, "name": code, "formType": code,
                   "isDefault": False, "isSelectable": True,
                   "steps": [{"name": "核准", "assigneeType": "SpecificUser", "assigneeUserId": manager["id"], "conditions": []},
                             {"name": "複核", "assigneeType": "SpecificUser", "assigneeUserId": next(x for x in users if x["employeeNumber"] == "UI-USER")["id"], "conditions": []}]}, expected=201)
        flow = api(context, "POST", f'/api/admin/workflows/{flow["id"]}/versions/{flow["versions"][0]["id"]}/publish', version=flow["rowVersion"])
        version = api(context, "POST", f"/api/admin/forms/{form_id}/versions", {"name": code, "description": "版本隔離驗收",
                      "fields": fields, "workflowDefinitionIds": [flow["id"]], "defaultWorkflowDefinitionId": flow["id"]}, form["rowVersion"], 201)
        form = api(context, "POST", f'/api/admin/forms/{form_id}/versions/{version["id"]}/publish', version=version["definitionRowVersion"])
        draft_body = {"formDefinitionId": form_id, "workflowDefinitionId": flow["id"], "values": {"amount": 10}}
        drafts = [api(context, "POST", "/api/dynamic-requests", draft_body, expected=201) for _ in range(25)]

        # C01/C02: actual form designer creates a draft without changing the public catalog, then publishes it.
        navigate(page, "forms")
        page.locator(f'[data-edit-form="{form_id}"]').click()
        page.locator('#form-builder [name="name"]').fill(code + " 新版")
        page.locator('#form-builder [name="releaseAction"][value="draft"]').click()
        expect(page.locator(f'[data-publish-form="{form_id}"]')).to_be_visible()
        available = api(context, "GET", "/api/forms/available")
        assert next(x for x in available if x["id"] == form_id)["name"] == code
        page.locator(f'[data-publish-form="{form_id}"]').click()
        expect(page.locator(f'[data-publish-form="{form_id}"]')).to_have_count(0)
        available = api(context, "GET", "/api/forms/available")
        assert next(x for x in available if x["id"] == form_id)["name"] == code + " 新版"
        old = api(context, "GET", "/api/dynamic-requests/" + drafts[0]["id"])
        assert old["formName"] == code
        page.screenshot(path=ARTIFACTS / f"forms-{label}.png", full_page=True)

        # D04: real pagination, page-state restoration and CSV (the API suite checks CSV contents).
        navigate(page, "requests")
        page.locator("#filter-keyword").fill(code)
        page.get_by_role("button", name="套用篩選").click()
        expect(page.locator("[data-request-id]")).to_have_count(20)
        page.locator('[data-list-page="2"]').click()
        expect(page.locator("[data-request-id]")).to_have_count(5)
        page.screenshot(path=ARTIFACTS / f"pagination-{label}.png", full_page=True)
        navigate(page, "dashboard")
        screenshot_without_toasts(page, ARTIFACTS / f"dashboard-{label}.png")
        navigate(page, "requests")
        expect(page.locator('[aria-label="前往頁碼"]')).to_have_value("2")

        # D05: delete a real draft from its editor.
        target = page.locator("[data-request-id]").first.get_attribute("data-request-id")
        page.locator(f'[data-request-id="{target}"]').click()
        page.locator("#lifecycle-reason").fill("瀏覽器刪除草稿驗收")
        page.get_by_role("button", name="刪除此草稿", exact=True).click()
        expect(page.locator("#page-title")).to_have_text("我的申請")
        expect(page.locator("[data-request-id]")).to_have_count(4)
        api(context, "GET", "/api/dynamic-requests/" + target, expected=404)

        # Withdraw a submitted case, using real production assignment locking and CSRF.
        submitted = api(context, "POST", "/api/dynamic-requests", draft_body, expected=201)
        api(context, "POST", f'/api/requests/{submitted["id"]}/submit', version=submitted["rowVersion"])
        navigate(page, "dashboard")
        navigate(page, "requests")
        page.locator('[aria-label="前往頁碼"]').fill("1")
        page.locator('[data-list-jump] button').click()
        page.locator(f'[data-request-id="{submitted["id"]}"]').click()
        expect(page.get_by_text("尚未輪到，啟用後起算期限。", exact=True)).to_be_visible()
        page.locator("#lifecycle-reason").fill("瀏覽器撤回驗收")
        page.get_by_role("button", name="撤回並結束案件", exact=True).click()
        expect(page.locator("#page-title")).to_have_text("我的申請")
        timeline = api(context, "GET", f'/api/requests/{submitted["id"]}/timeline')
        assert timeline["requestStatus"] == "Cancelled"

        # W1: record both punches from the Web screen and verify the personal history.
        navigate(page, "attendance")
        before_punches = api(context, "GET", "/api/attendance/me")["events"]
        expect(page.locator("[data-punch='ClockIn']")).to_be_visible()
        page.locator("[data-punch='ClockIn']").click()
        expect(page.locator(".attendance-type-clockin")).to_have_count(1)
        page.locator("[data-punch='ClockOut']").click()
        expect(page.locator(".attendance-type-clockout")).to_have_count(1)
        own_attendance = api(context, "GET", "/api/attendance/me")
        assert len(own_attendance["events"]) == len(before_punches) + 2
        new_types = {event["type"] for event in own_attendance["events"][:2]}
        assert new_types == {"ClockOut", "ClockIn"}
        page.screenshot(path=ARTIFACTS / f"attendance-{label}.png", full_page=True)
        assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth"), "attendance page overflow"

        # W3: submit a missed-punch correction, approve it as the direct manager and verify the appended event.
        available_attendance_forms = api(context, "GET", "/api/forms/available")
        attendance_codes = {x["code"] for x in available_attendance_forms}
        assert {"ATTENDANCE-OVERTIME", "ATTENDANCE-TRAVEL", "ATTENDANCE-PUNCH-CORRECTION"} <= attendance_codes
        before_requests = api(context, "GET", "/api/requests/mine?page=1&pageSize=100")["items"]
        correction_now = datetime.now(timezone(timedelta(hours=8)))
        correction_time = (correction_now - timedelta(days=1)).replace(hour=10, minute=15, second=0, microsecond=0)
        navigate(page, "attendance")
        page.locator('[data-attendance-form="ATTENDANCE-PUNCH-CORRECTION"]').click()
        expect(page.locator("#dynamic-request-editor")).to_be_visible()
        page.locator('#dynamic-request-editor [name="occurredat"]').fill(correction_time.strftime("%Y-%m-%dT%H:%M"))
        page.locator('#dynamic-request-editor [name="punchtype"]').select_option("ClockIn")
        page.locator('#dynamic-request-editor [name="reason"]').fill("W3 瀏覽器驗收補登")
        page.locator("#submit-dynamic").click()
        expect(page.locator("#page-title")).to_have_text("我的申請")
        after_requests = api(context, "GET", "/api/requests/mine?page=1&pageSize=100")["items"]
        new_request = next(x for x in after_requests if x["id"] not in {r["id"] for r in before_requests})
        assert new_request["status"] == "InReview"
        manager_context = browser.new_context(viewport=viewport)
        manager_page = manager_context.new_page()
        login(manager_page, "UI-MANAGER")
        navigate(manager_page, "inbox")
        expect(manager_page.locator(".approval-split")).to_be_visible()
        expect(manager_page.locator("#approval-detail-slot .detail-summary")).to_be_visible()
        expect(manager_page.locator("#approval-detail-slot [data-approval-action]")).to_have_count(4)
        expect(manager_page.locator("#approval-detail-slot .detail-summary")).to_contain_text("應記錄時間")
        expect(manager_page.locator("#approval-detail-slot .detail-summary")).to_contain_text("打卡類型")
        expect(manager_page.locator("#approval-detail-slot .detail-summary")).to_contain_text("更正原因")
        screenshot_without_toasts(manager_page, ARTIFACTS / f"approval-queue-{label}.png")
        manager_tasks = api(manager_context, "GET", "/api/tasks/inbox")["items"]
        correction_task = next(x for x in manager_tasks if x["requestId"] == new_request["id"])
        api(manager_context, "POST", f'/api/tasks/{correction_task["taskId"]}/approve', {"comment": "W3 驗收核准"},
            correction_task["rowVersion"], extra_headers={"Idempotency-Key": str(uuid4())})
        corrected_events = api(context, "GET", "/api/attendance/me")["events"]
        assert any(x["source"] == "ApprovedCorrection" and x["type"] == "ClockIn" for x in corrected_events)
        manager_context.close()

        # W2: grant the minimum HR role and verify that HR only sees attendance exceptions.
        hr_number = "UI-HR" if label == "desktop" else "UI-HR-MOBILE"
        hr_user = next(x for x in api(context, "GET", "/api/admin/users") if x["employeeNumber"] == hr_number)
        navigate(page, "personnel")
        page.locator("#personnel-search").fill("UI-HR")
        page.locator(f'[data-edit-person="{hr_user["id"]}"]').click()
        hr_role_form = page.locator("#personnel-hr-role-form")
        if not hr_user["isHumanResources"]:
            hr_role_form.locator('[name="isHumanResources"]').check()
            hr_role_form.locator('[name="changeReason"]').fill("W2 瀏覽器驗收授權")
            hr_role_form.locator('button[type="submit"]').click()
            expect(page.locator(f'[data-edit-person="{hr_user["id"]}"]')).to_be_visible()
        for _ in range(40):
            saved_hr_user = next(x for x in api(context, "GET", "/api/admin/users") if x["id"] == hr_user["id"])
            if saved_hr_user["isHumanResources"]:
                break
            page.wait_for_timeout(100)
        assert saved_hr_user["isHumanResources"]

        hr_context = browser.new_context(viewport=viewport)
        hr_page = hr_context.new_page()
        hr_page.on("pageerror", lambda error: errors.append(str(error)))
        login(hr_page, hr_number)
        expect(hr_page.locator('[data-view="attendance-admin"]')).to_be_visible()
        navigate(hr_page, "attendance-admin")
        expect(hr_page.locator(".attendance-admin-intro h2")).to_have_text("出勤異常")
        expect(hr_page.locator(".attendance-admin-intro")).to_contain_text("固定日班")
        expect(hr_page.locator('[data-attendance-admin-tab]')).to_have_count(0)
        expect(hr_page.locator("#attendance-shift-form, #attendance-schedule-form")).to_have_count(0)
        expect(hr_page.locator("#attendance-exception-filter")).to_be_visible()
        exception_date = correction_time.date().isoformat()
        today_taipei = correction_now.date().isoformat()
        preview_exception_rows = api(hr_context, "GET", f"/api/hr/attendance/exceptions?fromDate={exception_date}&toDate={today_taipei}&keyword=UI-ADMIN")
        assert preview_exception_rows, preview_exception_rows
        hr_page.locator("#attendance-exception-from").fill(exception_date)
        hr_page.locator("#attendance-exception-to").fill(today_taipei)
        hr_page.locator("#attendance-exception-keyword").fill("UI-ADMIN")
        hr_page.locator('#attendance-exception-filter button[type="submit"]').click()
        expect(hr_page.locator(".attendance-admin-table")).to_contain_text("缺少下班打卡")
        exception_rows = api(hr_context, "GET", f"/api/hr/attendance/exceptions?fromDate={exception_date}&toDate={today_taipei}&keyword=UI-ADMIN")
        assert any(x["employeeNumber"] == "UI-ADMIN" and x["clockInCount"] == 1 and x["clockOutCount"] == 0 for x in exception_rows)
        exceptions_csv = hr_context.request.get(BASE + f"/api/hr/attendance/exceptions/export?fromDate={exception_date}&toDate={today_taipei}&keyword=UI-ADMIN")
        punches_csv = hr_context.request.get(BASE + f"/api/hr/attendance/punches/export?fromDate={exception_date}&toDate={today_taipei}&keyword=UI-ADMIN")
        assert exceptions_csv.status == 200 and "UI-ADMIN" in exceptions_csv.text() and "缺少下班打卡" in exceptions_csv.text()
        assert punches_csv.status == 200 and "ApprovedCorrection" in punches_csv.text()
        screenshot_without_toasts(hr_page, ARTIFACTS / f"attendance-exceptions-{label}.png")
        screenshot_without_toasts(hr_page, ARTIFACTS / f"attendance-admin-{label}.png")
        assert hr_page.evaluate("document.documentElement.scrollWidth <= window.innerWidth"), "attendance admin page overflow"
        hr_context.close()

        # D01: create a disabled account through the administration UI; update its basic data.
        navigate(page, "personnel")
        page.locator("#personnel-new").click()
        number = "UI-NEW-" + label
        page.locator("#profile-employeeNumber").fill(number)
        page.locator("#profile-displayName").fill("驗收新同仁")
        page.locator("#profile-email").fill(number + "@example.com")
        page.locator("#profile-organizationUnitId").select_option(admin["organizationUnitId"])
        page.locator("#profile-reviewRequired").uncheck()
        page.get_by_role("button", name="新增停用帳號").click()
        expect(page.locator("#personnel-editor #personnel-profile-form")).to_have_count(0)
        page.locator("#personnel-search").fill(number)
        expect(page.locator("[data-edit-person]")).to_have_count(1)
        new_person = next(x for x in api(context, "GET", "/api/admin/users") if x["employeeNumber"] == number)
        assert not new_person["isActive"]
        page.locator("[data-edit-person]").click()
        page.locator("#profile-extension").fill("123")
        page.get_by_role("button", name="儲存基本資料").click()
        expect(page.locator("#personnel-editor #personnel-profile-form")).to_have_count(0)
        page.locator("[data-edit-person]").click()
        page.locator("#personnel-offboarding-open").click()
        expect(page.locator("#personnel-offboarding-form")).to_be_visible()
        page.locator("#offboarding-reason").fill("空引用盤點驗收")
        page.locator('#personnel-offboarding-form button[type="submit"]').click()
        page.screenshot(path=ARTIFACTS / f"personnel-{label}.png", full_page=True)

        # D03: audit filters/detail and read-only scan list.
        navigate(page, "operations")
        page.locator('[data-ops-mode="audit"]').click()
        page.locator('[name="eventType"]').fill("Request.Withdrawn")
        page.locator('#ops-query-form button[type="submit"]').click()
        page.get_by_role("button", name="查看明細").first.click()
        expect(page.locator(".ops-detail-slot")).to_contain_text("Request.Withdrawn")
        page.screenshot(path=ARTIFACTS / f"audit-{label}.png", full_page=True)
        page.locator('[data-ops-mode="scans"]').click()
        expect(page.locator(".ops-results")).to_contain_text("沒有")
        assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth"), "page overflow"

        # D06: real settings writes, working-day exceptions, persistence and stale-version recovery.
        page.locator('[data-ops-mode="timing"]').click()
        expect(page.locator("#approval-timing-form")).to_be_visible()
        page.locator("#timing-days").fill("2")
        page.locator("#timing-mode").select_option("true")
        for button in page.locator("[data-remove-date]").all():
            button.click()
        page.locator("[data-add-date]").click()
        page.locator('[data-timing-date] [name="date"]').fill("2026-10-26")
        page.locator('[data-timing-date] [name="reason"]').fill("公司休假")
        page.locator("#timing-reminder-hours").fill("48")
        page.locator('[name="remindersEnabled"]').check()
        page.locator('[name="escalationsEnabled"]').check()
        page.locator("#timing-change-reason").fill("瀏覽器期限設定驗收")
        page.locator('#approval-timing-form button[type="submit"]').click()
        expect(page.locator(".timing-message")).to_contain_text("設定已儲存")
        saved = api(context, "GET", "/api/admin/approval-timing")
        assert saved["deadlineDays"] == 2 and saved["useWorkingDays"] and saved["dateOverrides"][0]["date"] == "2026-10-26"
        assert saved["reminderIntervalHours"] == 48 and saved["remindersEnabled"] and saved["automaticRemindersAvailable"]
        assert not saved["emailDeliveryEnabled"]
        assert saved["escalationsEnabled"]
        expect(page.get_by_text("目前 Email 寄送關閉：催簽會進入通知佇列，啟用 Email 寄送後才會寄出。", exact=True)).to_be_visible()
        page.screenshot(path=ARTIFACTS / f"timing-{label}.png", full_page=True)
        assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth"), "timing page overflow"
        api(context, "PUT", "/api/admin/approval-timing", {**saved, "deadlineDays": 4, "changeReason": "另一視窗更新"}, saved["rowVersion"])
        page.locator("#timing-change-reason").fill("舊版儲存應拒絕")
        page.locator('#approval-timing-form button[type="submit"]').click()
        expect(page.locator(".timing-message")).to_contain_text("重新載入設定")
        expect(page.locator('#approval-timing-form button[type="submit"]')).to_be_disabled()
        expect(page.locator("#timing-days")).to_have_value("2")
        page.locator("[data-timing-reload]").click()
        expect(page.locator("#timing-days")).to_have_value("4")

        # D08: create and cancel a dated proxy through the real administration UI.
        page.locator('[data-ops-mode="proxies"]').click()
        page.locator("#proxy-principal").select_option(manager["id"])
        page.locator("#proxy-recipient").select_option(admin["id"])
        page.locator("#proxy-start").fill("2030-01-01")
        page.locator("#proxy-end").fill("2030-01-02")
        proxy_reason = "瀏覽器期間代理 " + label
        page.locator("#proxy-reason").fill(proxy_reason)
        page.locator('#scheduled-proxy-form button[type="submit"]').click()
        expect(page.locator("#proxy-reason")).to_have_value("")
        expect(page.get_by_role("row").filter(has_text=proxy_reason)).to_have_count(1)
        entry = next(x for x in api(context, "GET", "/api/admin/scheduled-proxies")["items"] if x["reason"] == proxy_reason)
        assert entry["status"] == "Scheduled" and entry["proxyId"] == admin["id"]
        page.screenshot(path=ARTIFACTS / f"proxies-{label}.png", full_page=True)
        assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth"), "proxy page overflow"
        page.locator(f'[data-cancel-proxy="{entry["id"]}"]').click()
        api(context, "POST", f'/api/admin/scheduled-proxies/{entry["id"]}/cancel', {"reason": "另一管理員先取消"}, entry["rowVersion"], expected=204)
        page.locator("#proxy-cancel-reason").fill("舊版取消應拒絕")
        page.locator('#cancel-proxy-form button[type="submit"]').click()
        expect(page.locator(".timing-message")).to_contain_text("已保留輸入")
        expect(page.locator('#cancel-proxy-form button[type="submit"]')).to_be_disabled()
        expect(page.locator("#proxy-cancel-reason")).to_have_value("舊版取消應拒絕")
        page.locator("[data-proxy-reload]").click()
        expect(page.get_by_role("row").filter(has_text=proxy_reason)).to_contain_text("已取消")

        # A separate real user gets no admin navigation or direct API access.
        user_context = browser.new_context(viewport=viewport)
        user_page = user_context.new_page()
        user_page.on("pageerror", lambda error: errors.append(str(error)))
        login(user_page, "UI-USER")
        expect(user_page.locator('[data-view="personnel"]')).to_be_hidden()
        expect(user_page.locator('[data-view="operations"]')).to_be_hidden()
        expect(user_page.locator('[data-view="attendance-admin"]')).to_be_hidden()
        api(user_context, "GET", "/api/admin/users", expected=403)
        api(user_context, "GET", "/api/admin/approval-timing", expected=403)
        api(user_context, "GET", "/api/admin/scheduled-proxies", expected=403)
        api(user_context, "GET", "/api/hr/attendance/shifts", expected=403)
        user_context.close()
        context.close()
        print(f"PASS real browser {label}: overtime/travel/correction catalog, manager approval, correction event and HR exception/CSV export.")
        print(f"PASS: real browser {label}: version designer, pagination, deletion/withdrawal, personnel, offboarding, audit and role isolation.")
    first_context = browser.new_context()
    first_page = first_context.new_page()
    first_page.goto(BASE)
    first_page.locator("#login-employee").fill("UI-FIRST")
    first_page.locator('#login-form button[type="submit"]').click()
    first_page.locator("#new-password").fill(PASSWORD)
    first_page.locator("#confirm-password").fill(PASSWORD)
    first_page.locator('#first-password-form button[type="submit"]').click()
    expect(first_page.locator("#welcome-screen")).to_be_hidden()
    first_page.locator(".profile-menu > summary").click()
    first_page.locator("#sign-out-button").click()
    expect(first_page.locator("#login-employee")).to_be_visible()
    first_context.close()
    print("PASS: first login/password setup/logout refresh CSRF after identity changes.")
    browser.close()
    assert not errors, errors
    (ARTIFACTS / "result.json").write_text(json.dumps({"passed": True, "viewports": ["desktop", "mobile"], "pageErrors": errors}, indent=2), encoding="utf-8")
