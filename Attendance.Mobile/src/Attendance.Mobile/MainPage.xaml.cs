using System.Globalization;

namespace Attendance.Mobile;

public partial class MainPage : ContentPage
{
	public MainPage()
	{
		InitializeComponent();
		TodayLabel.Text = DateTime.Today.ToString("yyyy/MM/dd dddd", CultureInfo.GetCultureInfo("zh-TW"));
	}

	private async void OnAttendanceClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//main/attendance");
	private async void OnRequestsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//main/requests");
	private async void OnApprovalsClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//main/approvals");
	private async void OnLeaveClicked(object? sender, EventArgs e) => await PreviewExperience.OpenApplicationAsync("leave");
	private async void OnOvertimeClicked(object? sender, EventArgs e) => await PreviewExperience.OpenApplicationAsync("overtime");
	private async void OnTravelClicked(object? sender, EventArgs e) => await PreviewExperience.OpenApplicationAsync("travel");
	private async void OnCorrectionClicked(object? sender, EventArgs e) => await PreviewExperience.OpenApplicationAsync("correction");
}
