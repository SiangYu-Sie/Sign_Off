from pathlib import Path
from playwright.sync_api import sync_playwright


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "App_Data" / "personnel-import"
OUTPUT.mkdir(parents=True, exist_ok=True)

with sync_playwright() as playwright:
    browser = playwright.chromium.launch(headless=True)
    try:
        errors = []
        login_page = browser.new_page(viewport={"width": 1200, "height": 900})
        login_page.on("pageerror", lambda error: errors.append(str(error)))
        login_page.goto("http://127.0.0.1:5101")
        login_page.wait_for_load_state("networkidle")
        login_page.locator("#login-employee").fill("112011")
        login_page.locator("#login-password").fill("")
        login_page.get_by_role("button", name="登入").click()
        login_page.locator("#first-password-form").wait_for()
        assert "設定你的登入密碼" in login_page.locator("#first-password-form").inner_text()
        blocked = login_page.evaluate("async () => (await fetch('/api/me')).status")
        assert blocked == 403
        invalid_password = login_page.evaluate("""async () => {
          const { token } = await (await fetch('/api/auth/csrf')).json();
          return (await fetch('/api/auth/change-password', {
            method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
            body: JSON.stringify({ newPassword: 'short', confirmPassword: 'short' })
          })).status;
        }""")
        assert invalid_password == 400
        login_page.close()

        for name, viewport in [("desktop", {"width": 1440, "height": 1000}),
                               ("mobile", {"width": 390, "height": 844})]:
            page = browser.new_page(viewport=viewport)
            page.on("pageerror", lambda error: errors.append(str(error)))
            page.goto("http://127.0.0.1:5101")
            page.wait_for_load_state("networkidle")
            page.get_by_role("button", name="使用示範資料預覽").click()
            page.locator('[data-view="personnel"]').click()
            page.locator("#personnel-result-count").wait_for()
            assert page.locator("#personnel-result-count").inner_text() == "顯示 3 / 3 筆"
            page.locator("#personnel-scope").select_option("review")
            assert page.locator(".personnel-table tbody tr").count() == 1
            assert "99008" in page.locator(".personnel-table").inner_text()
            page.locator("#personnel-scope").select_option("all")
            page.locator("#personnel-search").fill("100001")
            assert page.locator(".personnel-table tbody tr").count() == 1
            page.get_by_role("button", name="設定主管與帳號", exact=True).click()
            assert page.locator("#personnel-manager option[value='person-a']").count() == 0
            assert page.locator("#personnel-manager option[value='person-c']").count() == 0
            page.locator("#personnel-manager").select_option("person-b")
            page.get_by_role("button", name="儲存主管", exact=True).click()
            page.locator("#personnel-result-count").wait_for()
            page.locator("#personnel-search").fill("100001")
            assert "示範同仁乙" in page.locator(".personnel-table tbody").inner_text()
            page.get_by_role("button", name="設定主管與帳號", exact=True).click()
            assert "本機登入" in page.locator(".personnel-identity").inner_text()
            page.get_by_role("button", name="啟用帳號", exact=True).click()
            page.locator("#personnel-result-count").wait_for()
            page.locator("#personnel-search").fill("100001")
            assert "首次登入待設定密碼" in page.locator(".personnel-table tbody").inner_text()
            page.screenshot(path=str(OUTPUT / f"personnel-admin-{name}.png"), full_page=True)
            page.get_by_role("button", name="部門與主管", exact=True).click()
            page.locator("#personnel-search").fill("")
            assert page.locator(".personnel-table tbody tr").count() == 2
            page.get_by_role("button", name="設定部門主管", exact=True).first.click()
            page.locator("#personnel-manager").select_option("person-b")
            page.get_by_role("button", name="儲存主管", exact=True).click()
            page.locator("#personnel-result-count").wait_for()
            assert "示範同仁乙" in page.locator(".personnel-table tbody").inner_text()
            assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth")
            page.close()
        assert not errors, errors
    finally:
        browser.close()
print("PASS: blank-password first login is gated by mandatory password setup; personnel management desktop/mobile search, manager settings, and activation.")
