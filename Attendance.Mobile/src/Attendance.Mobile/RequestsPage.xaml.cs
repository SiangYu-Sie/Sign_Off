namespace Attendance.Mobile;

public partial class RequestsPage : ContentPage
{
	public RequestsPage()
	{
		InitializeComponent();
	}

	private async void OnLeaveClicked(object? sender, EventArgs e) => await PreviewExperience.OpenApplicationAsync("leave");
	private async void OnOvertimeClicked(object? sender, EventArgs e) => await PreviewExperience.OpenApplicationAsync("overtime");
	private async void OnTravelClicked(object? sender, EventArgs e) => await PreviewExperience.OpenApplicationAsync("travel");
	private async void OnCorrectionClicked(object? sender, EventArgs e) => await PreviewExperience.OpenApplicationAsync("correction");
}
