namespace Attendance.Mobile;

internal static class PreviewExperience
{
	public static Task OpenApplicationAsync(string type) =>
		Shell.Current.GoToAsync($"application?type={Uri.EscapeDataString(type)}");

	public static Task ExplainPreviewAsync(Page page, string action) =>
		page.DisplayAlertAsync(
			$"預覽：{action}",
			"目前畫面使用範例資料，這個操作不會寫入正式出勤或簽核紀錄。安全登入與 API 串接完成後才會啟用正式操作。",
			"知道了");
}
