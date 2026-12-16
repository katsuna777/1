using System.Globalization;

namespace RemControl;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
        string connectionString = args is ["--connection", var cs] ? cs
            : Environment.GetEnvironmentVariable("REMCONTROL_MYSQL") ?? MySqlRepository.DefaultConnectionString;
        Application.Run(new MainForm(connectionString));
    }
}
