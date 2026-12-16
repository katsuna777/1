using System.Globalization;

namespace ReysList;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, @"Local\ReysList.Desktop", out bool first);
        if (!first)
        {
            MessageBox.Show("РейсЛист уже открыт.", "РейсЛист");
            return;
        }

        bool demo = true;
        while (true)
        {
            using var login = new LoginForm(demo);
            if (login.ShowDialog() != DialogResult.OK) return;
            demo = login.SelectedStore!.Demo;
            using var main = new MainForm(login.SelectedStore, login.SelectedUser!);
            Application.Run(main);
            if (!main.SignOut) return;
        }
    }
}