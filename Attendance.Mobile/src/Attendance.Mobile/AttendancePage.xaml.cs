namespace Attendance.Mobile;

public partial class AttendancePage : ContentPage
{
	public AttendancePage()
	{
		InitializeComponent();
	}

	private async void OnClockInClicked(object? sender, EventArgs e) =>
		await PreviewExperience.ExplainPreviewAsync(this, "上班打卡");

	private async void OnClockOutClicked(object? sender, EventArgs e) =>
		await PreviewExperience.ExplainPreviewAsync(this, "下班打卡");
}
