namespace Attendance.Mobile;

public partial class ApprovalsPage : ContentPage
{
	public ApprovalsPage()
	{
		InitializeComponent();
	}

	private async void OnApproveClicked(object? sender, EventArgs e) =>
		await PreviewExperience.ExplainPreviewAsync(this, "核准");

	private async void OnReturnClicked(object? sender, EventArgs e) =>
		await PreviewExperience.ExplainPreviewAsync(this, "退回補件");
}
