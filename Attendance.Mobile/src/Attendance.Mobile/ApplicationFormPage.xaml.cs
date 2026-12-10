using System.Globalization;
using Microsoft.Maui.Controls.Shapes;

namespace Attendance.Mobile;

public partial class ApplicationFormPage : ContentPage, IQueryAttributable
{
	private readonly List<View> _requiredControls = [];
	private string _formType = "leave";

	public ApplicationFormPage()
	{
		InitializeComponent();
	}

	public void ApplyQueryAttributes(IDictionary<string, object> query)
	{
		if (query.TryGetValue("type", out var value))
			_formType = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "leave";

		BuildFields();
	}

	private void BuildFields()
	{
		FormFields.Children.Clear();
		_requiredControls.Clear();

		switch (_formType)
		{
			case "overtime":
				FormTitle.Text = "加班申請";
				FormDescription.Text = "填寫預計加班時段與工作內容。";
				AddDate("加班日期");
				AddTime("預計開始時間");
				AddTime("預計結束時間");
				AddText("工作內容與原因", "請說明預計完成的工作", multiline: true);
				break;
			case "travel":
				FormTitle.Text = "出差申請";
				FormDescription.Text = "填寫出差期間、地點與目的。";
				AddDate("開始日期");
				AddDate("結束日期");
				AddText("出差地點", "例如：台中客戶現場");
				AddText("出差目的與工作內容", "請說明目的", multiline: true);
				break;
			case "correction":
				FormTitle.Text = "補登打卡";
				FormDescription.Text = "選擇要更正的打卡時間與類型。";
				AddDate("應記錄日期");
				AddTime("應記錄時間");
				AddPicker("打卡類型", "請選擇", ["上班打卡", "下班打卡"]);
				AddText("更正原因", "請說明漏打卡原因", multiline: true);
				break;
			default:
				_formType = "leave";
				FormTitle.Text = "請假申請";
				FormDescription.Text = "選擇假別與期間，並填寫原因。";
				AddPicker("假別", "請選擇", ["特休", "事假", "病假", "家庭照顧假"]);
				AddDate("開始日期");
				AddDate("結束日期");
				AddText("請假原因", "請填寫原因", multiline: true);
				AddText("職務代理人", "請選擇或輸入代理人");
				break;
		}
	}

	private void AddPicker(string label, string title, IList<string> options)
	{
		var picker = new Picker { Title = title, ItemsSource = options.ToList(), BackgroundColor = Colors.Transparent };
		AddField(label, picker, required: true);
	}

	private void AddDate(string label)
	{
		var picker = new DatePicker { Date = DateTime.Today, BackgroundColor = Colors.Transparent };
		AddField(label, picker, required: false);
	}

	private void AddTime(string label)
	{
		var picker = new TimePicker { Time = new TimeSpan(18, 0, 0), BackgroundColor = Colors.Transparent };
		AddField(label, picker, required: false);
	}

	private void AddText(string label, string placeholder, bool multiline = false)
	{
		View control = multiline
			? new Editor { Placeholder = placeholder, AutoSize = EditorAutoSizeOption.TextChanges, BackgroundColor = Colors.Transparent }
			: new Entry { Placeholder = placeholder, BackgroundColor = Colors.Transparent };
		AddField(label, control, required: true);
	}

	private void AddField(string label, View control, bool required)
	{
		var container = new VerticalStackLayout { Spacing = 6 };
		container.Children.Add(new Label
		{
			Text = required ? $"{label} *" : label,
			FontFamily = "OpenSansSemibold",
			FontSize = 13,
			TextColor = (Color)Application.Current!.Resources["Ink"]
		});
		container.Children.Add(new Border
		{
			Content = control,
			BackgroundColor = (Color)Application.Current!.Resources["Paper"],
			Stroke = (Color)Application.Current!.Resources["Line"],
			StrokeThickness = 1,
			StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(13) },
			Padding = new Thickness(9, 2)
		});
		FormFields.Children.Add(container);
		if (required) _requiredControls.Add(control);
	}

	private async void OnBackClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");

	private async void OnSaveDraftClicked(object? sender, EventArgs e) =>
		await PreviewExperience.ExplainPreviewAsync(this, "儲存草稿");

	private async void OnSubmitClicked(object? sender, EventArgs e)
	{
		var hasMissingFields = _requiredControls.Any(control => control switch
		{
			Entry entry => string.IsNullOrWhiteSpace(entry.Text),
			Editor editor => string.IsNullOrWhiteSpace(editor.Text),
			Picker picker => picker.SelectedIndex < 0,
			_ => false
		});

		if (hasMissingFields)
		{
			await DisplayAlertAsync("資料尚未填完", "請先填寫標示星號的欄位。", "知道了");
			return;
		}

		await PreviewExperience.ExplainPreviewAsync(this, "送出申請");
	}
}
