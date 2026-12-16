using System.Globalization;
using WellControl.Services;
using WellControl.Ui;

namespace WellControl;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
        ApplicationConfiguration.Initialize();

        try
        {
            var context = new DemoContext();
            while (true)
            {
                using var login = new LoginForm(context);
                if (login.ShowDialog() != DialogResult.OK || login.Workspace is not { } workspace) return;
                using var main = new MainForm(workspace);
                main.ShowDialog();
                workspace.Session.End();
                if (!main.ReturnToLogin) return;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(Errors.Message(ex), DemoContext.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
