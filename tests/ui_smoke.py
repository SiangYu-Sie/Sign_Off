from pathlib import Path

from playwright.sync_api import sync_playwright


BASE_URL = "http://127.0.0.1:5099"
ARTIFACTS = Path(__file__).parent / "ui-artifacts"
ARTIFACTS.mkdir(exist_ok=True)


def enter_preview(page):
    page.goto(BASE_URL)
    page.wait_for_load_state("networkidle")
    page.get_by_role("button", name="使用示範資料預覽").click()
    page.get_by_role("heading", name="今日工作台").wait_for()


with sync_playwright() as playwright:
    browser = playwright.chromium.launch(headless=True)
    console_errors = []

    desktop = browser.new_context(viewport={"width": 1440, "height": 980})
    page = desktop.new_page()
    page.on(
        "console",
        lambda message: console_errors.append(message.text)
        if message.type == "error"
        else None,
    )

    enter_preview(page)
    assert page.locator("#nav-inbox-count").inner_text() == "2"
    page.wait_for_timeout(400)
    page.screenshot(path=ARTIFACTS / "dashboard-desktop.png", full_page=True)

    page.get_by_role("button", name="流程設定").click()
    page.locator("#page-title").filter(has_text="流程設定").wait_for()
    assert page.locator(".workflow-card").count() == 2
    page.screenshot(path=ARTIFACTS / "workflow-library-desktop.png", full_page=True)
    page.get_by_role("button", name="建立流程").click()
    page.locator("#workflow-builder").wait_for()
    page.locator("#workflow-code").fill("LEAVE-LONG")
    page.locator("#workflow-name").fill("長假加簽流程")
    page.locator("#workflow-description").fill("請假時數達門檻時加入最高組織主管")
    page.get_by_role("button", name="＋ 新增關卡").click()
    assert page.locator("[data-workflow-step]").count() == 2
    workflow_step = page.locator("[data-workflow-step]").last
    workflow_step.locator("[name='stepName']").fill("長假複核")
    workflow_step.locator("[name='assigneeType']").select_option(
        "RootOrganizationManager"
    )
    workflow_step.locator("[name='conditionField']").select_option("leave.hours")
    workflow_step.locator("[name='conditionOperator']").select_option("GreaterThan")
    workflow_step.locator("[name='conditionValue']").fill("24")
    page.screenshot(path=ARTIFACTS / "workflow-builder-desktop.png", full_page=True)
    page.get_by_role("button", name="儲存並發布").click()
    page.locator("#page-title").filter(has_text="流程設定").wait_for()

    page.locator("[data-view='forms']").click()
    page.locator(".form-definition-card").wait_for()
    assert page.locator(".form-definition-card").count() == 1
    page.screenshot(path=ARTIFACTS / "form-library-desktop.png", full_page=True)
    page.locator("#new-form-definition").click()
    page.locator("#form-builder").wait_for()
    form_builder = page.locator("#form-builder")
    form_builder.locator("[name='code']").fill("EQUIPMENT-BORROW")
    form_builder.locator("[name='name']").fill("設備借用申請")
    form_builder.locator("[name='description']").fill("借用共用設備前填寫，並留下歸還日期。")
    page.locator("[data-add-form-field='Date']").first.click()
    assert page.locator("[data-form-field]").count() == 2
    second_field = page.locator("[data-form-field]").last
    second_field.locator("[name='fieldLabel']").fill("歸還日期")
    second_field.locator("[name='fieldKey']").fill("returnDate")
    second_field.locator("[name='fieldRequired']").check()
    second_field.locator("[name='fieldWorkflow']").check()
    page.screenshot(path=ARTIFACTS / "form-builder-desktop.png", full_page=True)
    page.locator("#cancel-form-builder").click()
    page.locator("[data-fill-form]").click()
    page.locator("#dynamic-request-editor").wait_for()
    page.locator("[name='workDate']").fill("2026-08-03")
    page.locator("[name='location']").fill("台北市")
    page.locator("[name='plan']").fill("完成季度規劃與跨部門線上會議。")
    assert page.locator(".dynamic-form-guide li").count() == 3
    page.screenshot(
        path=ARTIFACTS / "dynamic-form-editor-desktop.png",
        full_page=True,
    )
    page.locator("#cancel-dynamic").click()

    page.get_by_role("button", name="我的申請").click()
    page.locator("#page-title").filter(has_text="我的申請").wait_for()
    page.locator("#filter-status").select_option("Returned")
    page.get_by_role("button", name="套用篩選").click()
    assert page.locator("[data-request-id]").count() == 1
    assert "使用者研究設備" in page.locator("[data-request-id]").inner_text()

    page.locator("[data-request-id]").click()
    page.locator("#request-editor").wait_for()
    page.locator("#page-title").filter(has_text="編輯申請").wait_for()
    assert page.locator("#workflow-definition option").count() == 1
    assert "請購標準流程" in page.locator("#workflow-definition").inner_text()
    assert page.locator("[data-item-row]").count() == 2
    page.get_by_role("button", name="＋ 新增一筆").click()
    assert page.locator("[data-item-row]").count() == 3
    new_item = page.locator("[data-item-row]").last
    new_item.locator("[name='itemName']").fill("可攜式錄音設備")
    new_item.locator("[name='itemSpecification']").fill("雙聲道、USB-C")
    new_item.locator("[name='itemQuantity']").fill("1")
    new_item.locator("[name='itemUnit']").fill("組")
    new_item.locator("[name='itemUnitPrice']").fill("10000")
    assert "52,800" in page.locator("#editor-metric").inner_text()
    assert "依流程條件判斷" in page.locator("#editor-metric-label").inner_text()
    page.screenshot(path=ARTIFACTS / "purchase-editor-desktop.png", full_page=True)
    page.get_by_role("button", name="返回申請列表").click()

    page.locator("#filter-status").select_option("Approved")
    page.get_by_role("button", name="套用篩選").click()
    page.locator("[data-request-id]").click()
    page.locator("#page-title").filter(has_text="申請詳情").wait_for()
    assert page.get_by_text("簽核路線", exact=True).is_visible()
    page.screenshot(path=ARTIFACTS / "request-detail-desktop.png", full_page=True)

    page.get_by_role("button", name="我的待辦").click()
    page.locator("[data-task-id]").first.click()
    page.locator("#page-title").filter(has_text="簽核詳情").wait_for()
    page.get_by_role("button", name="同意並送下一關").click()
    page.get_by_role("heading", name="同意這筆申請").wait_for()
    page.get_by_role("button", name="取消").click()
    assert page.locator(".modal-backdrop").count() == 0

    page.get_by_role("button", name="轉簽", exact=True).click()
    page.get_by_role("heading", name="轉簽給另一位同仁").wait_for()
    delegate_options = page.locator("#delegate-user-id option")
    assert delegate_options.count() == 4
    assert "王思涵" in delegate_options.nth(1).inner_text()
    page.get_by_role("button", name="取消").click()

    page.locator("[data-compose='leave']").click()
    page.locator("#request-editor").wait_for()
    page.locator("#leave-type").select_option("Annual")
    page.locator("#leave-start").fill("2026-07-27T09:00")
    page.locator("#leave-end").fill("2026-07-27T18:00")
    page.locator("#leave-reason").fill("家庭照護與就醫陪同")
    page.locator("#delegate-search").focus()
    page.locator("[data-person-id]").filter(has_text="王思涵").click()
    assert page.locator("#editor-metric").inner_text() == "8 小時"
    assert "必要內容已填寫" in page.locator("#completion-copy").inner_text()
    page.screenshot(path=ARTIFACTS / "leave-editor-desktop.png", full_page=True)

    page.get_by_role("button", name="儲存草稿").click()
    page.locator("#attachment-input").wait_for()
    page.locator("#attachment-input").set_input_files(
        {
            "name": "leave-proof.pdf",
            "mimeType": "application/pdf",
            "buffer": b"%PDF-1.4 preview",
        }
    )
    page.get_by_text("leave-proof.pdf").wait_for()
    assert page.locator(".scan-clean").inner_text() == "安全"
    page.get_by_role("button", name="確認並送出").click()
    page.locator("#page-title").filter(has_text="我的申請").wait_for()
    desktop.close()

    mobile = browser.new_context(viewport={"width": 390, "height": 844})
    mobile_page = mobile.new_page()
    enter_preview(mobile_page)
    assert mobile_page.locator(".main-nav").is_visible()
    mobile_page.wait_for_timeout(400)
    mobile_page.screenshot(
        path=ARTIFACTS / "dashboard-mobile.png",
        full_page=True,
    )
    mobile_page.locator("[data-compose-card='leave']").click()
    mobile_page.locator("#request-editor").wait_for()
    mobile_page.screenshot(
        path=ARTIFACTS / "leave-editor-mobile.png",
        full_page=True,
    )
    mobile_page.locator("[data-view='forms']").click()
    mobile_page.locator(".form-definition-card").wait_for()
    mobile_page.locator("[data-fill-form]").click()
    mobile_page.locator("#dynamic-request-editor").wait_for()
    mobile_page.screenshot(
        path=ARTIFACTS / "dynamic-form-editor-mobile.png",
        full_page=True,
    )
    mobile.close()

    browser.close()

    if console_errors:
        raise AssertionError(f"Browser console errors: {console_errors}")

print("UI smoke test passed")
