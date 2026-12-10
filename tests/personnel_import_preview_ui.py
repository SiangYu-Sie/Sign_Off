"""Run after generating App_Data/personnel-import/preview.html from the real sources."""
from pathlib import Path
import json

from playwright.sync_api import sync_playwright


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "App_Data" / "personnel-import"
snapshot = json.loads((OUTPUT / "personnel-staging.json").read_text(encoding="utf-8-sig"))
assert len(snapshot["people"]) == 55
assert len(snapshot["organizations"]) == 21
assert sum(n["directMemberCount"] for n in snapshot["organizations"]) == 55
assert snapshot["databaseCompared"] is True
assert len({p["employeeNumber"] for p in snapshot["people"]}) == 55
assert len({p["email"].lower() for p in snapshot["people"]}) == 55
assert all(p["organizationCode"] for p in snapshot["people"])
assert not any(i["severity"] == "Error" for p in snapshot["people"] for i in p["issues"])
five_digit = next(p for p in snapshot["people"] if p["sourceRow"] == 24)
assert five_digit["employeeNumber"] == "99008"
assert any(i["code"] == "EmployeeNumberFormat" for i in five_digit["issues"])
assert all(p["organizationName"] == "營業部" for p in snapshot["people"] if p["sourceDepartment"] == "業務部")
assert all(p["organizationName"] == "營業處" for p in snapshot["people"] if p["sourceDepartment"] == "業務處")
assert not any("phone" in k.lower() for p in snapshot["people"] for k in p)

with sync_playwright() as playwright:
    browser = playwright.chromium.launch(headless=True)
    try:
        errors = []
        for name, viewport in [("desktop", {"width": 1440, "height": 1000}),
                               ("mobile", {"width": 390, "height": 844})]:
            page = browser.new_page(viewport=viewport)
            page.on("pageerror", lambda error: errors.append(str(error)))
            page.goto((OUTPUT / "preview.html").as_uri())
            page.wait_for_load_state("networkidle")
            assert page.locator("#people tr").count() == 55
            assert page.locator("#result-count").inner_text() == "顯示 55 / 55 人"
            page.screenshot(path=str(OUTPUT / f"preview-{name}.png"))
            page.locator("#status").select_option("attention")
            assert page.locator("#people tr:visible").count() == 1
            assert "99008" in page.locator("#people tr:visible").inner_text()
            page.locator("#status").select_option("all")
            page.locator("#search").fill("99008")
            assert page.locator("#people tr:visible").count() == 1
            page.locator("#search").fill("no-such-person-123")
            assert page.locator("#people tr:visible").count() == 0
            assert page.locator("#empty").is_visible()
            page.locator("#search").fill("")
            assert page.locator("#people tr:visible").count() == 55
            assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth")
            page.close()
        assert not errors, errors
    finally:
        browser.close()
print("PASS: 55 people / 21 organizations; mappings, source row, desktop/mobile filters and page layout.")
