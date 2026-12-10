namespace Attendance.Mobile;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		Routing.RegisterRoute("application", typeof(ApplicationFormPage));
	}
}
