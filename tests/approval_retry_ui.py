import json
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect


with sync_playwright() as playwright:
    browser = playwright.chromium.launch(headless=True)
    for width in (1440, 390):
        context = browser.new_context(viewport={"width": width, "height": 1000})
        calls, errors = [], []
        actor, task = "test-actor", "test-task"

        def route_api(route):
            path = urlparse(route.request.url).path
            if path == "/api/auth/csrf":
                body = {"token": "test-token"}
            elif path == "/api/auth/session":
                body = {"authenticated": True, "requiresPasswordChange": False}
            elif path == "/api/me":
                body = {"id": actor, "displayName": "測試人員", "organizationUnitName": "測試部門", "isAdministrator": False}
            elif path == "/api/tasks/inbox":
                items = [] if calls else [{"taskId": task, "requestId": "test-request", "requestNo": "CHECK-001",
                    "requestType": "Leave", "taskStatus": "Pending", "requestStatus": "InReview",
                    "applicantName": "測試申請人", "round": 1, "sequence": 1,
                    "rowVersion": "AAAAAAAAAAE=", "createdAtUtc": "2026-10-21T01:00:00Z"}]
                body = {"items": items, "totalCount": len(items)}
            elif path == "/api/leave-requests/test-request":
                body = {"id": "test-request", "requestNo": "CHECK-001", "status": "InReview", "attachments": []}
            elif path == "/api/requests/test-request/timeline":
                body = {"rounds": []}
            elif path == f"/api/tasks/{task}/approve":
                calls.append({"key": route.request.headers["idempotency-key"], "body": route.request.post_data,
                              "version": route.request.headers["if-match"]})
                if len(calls) == 1:
                    route.abort("failed")
                    return
                body = {"replayed": True}
            else:
                body = {"items": [], "totalCount": 0}
            route.fulfill(status=200, content_type="application/json", body=json.dumps(body))

        context.route("**/api/**", route_api)
        page = context.new_page()
        page.on("pageerror", lambda error: errors.append(str(error)))
        page.goto("http://127.0.0.1:5101")
        page.wait_for_load_state("networkidle")
        page.locator('[data-view="inbox"]').click()
        page.locator(f'[data-task-id="{task}"]').click()
        page.locator('[data-approval-action="approve"]').click()
        page.locator("#approval-comment").fill("原始簽核內容")
        page.get_by_role("button", name="同意", exact=True).click()
        button = page.get_by_role("button", name="重試並確認結果")
        expect(button).to_be_enabled()
        expect(page.locator("#approval-comment")).to_have_value("原始簽核內容")
        expect(page.locator("#approval-comment")).to_be_disabled()
        assert len(calls) == 1
        page.reload()
        page.wait_for_load_state("networkidle")
        page.locator('[data-view="inbox"]').click()
        page.locator("[data-recover-approval]").click()
        page.get_by_role("button", name="重試並確認結果").click()
        expect(page.locator("[data-recover-approval]")).to_have_count(0)
        assert len(calls) == 2 and calls[0] == calls[1]
        assert page.evaluate("key => sessionStorage.getItem(key)", f"approvalflow:approval:{actor}:{task}") is None
        assert not errors, errors
        context.close()
    browser.close()
print("PASS: desktop/mobile uncertain approval recovers after reload with unchanged key, body and version; acknowledged result clears pending operation.")
