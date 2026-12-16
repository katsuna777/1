namespace Gruz;
internal static class Program
{
    [STAThread]
    static void Main()
    {
        System.Globalization.CultureInfo.CurrentCulture = new("ru-RU");
        ApplicationConfiguration.Initialize(); Application.Run(new LoginForm());
    }
}

