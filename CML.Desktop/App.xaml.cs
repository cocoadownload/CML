using System.Windows;
using CML.Data;
using CML.Desktop.Services;
using CML.Desktop.Views;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop
{
    public partial class App : Application
    {
        public static DesktopServiceHostAnchor? CurrentHost { get; private set; }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            DispatcherUnhandledException += (_, args) =>
            {
                MessageBox.Show(
                    $"خطای غیرمنتظره:\n{args.Exception.Message}",
                    "خطای سامانه CML",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error,
                    MessageBoxResult.OK,
                    MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
                args.Handled = true;
            };

            DesktopServiceHost.Build();
            var themeManager = DesktopServiceHost.Services.GetRequiredService<DesktopThemeManager>();
            themeManager.LoadCachedTheme();

            string? dbStartupError = null;
            try
            {
                await DbInitializer.InitializeAsync(DesktopServiceHost.Services);
            }
            catch (Exception ex)
            {
                dbStartupError = ex.Message;
            }

            ShowAuthWindow(dbStartupError);
        }

        public static void ShowAuthWindow(string? initialDbWarning = null)
        {
            var authWin = new AuthWindow(initialDbWarning);
            Current.MainWindow = authWin;
            authWin.Show();
        }

        public static void TransitionToMainWindow()
        {
            var prev = Current.MainWindow;
            var mainWin = new MainWindow();
            Current.MainWindow = mainWin;
            mainWin.Show();
            prev?.Close();
        }

        public static void TransitionToAuthWindow()
        {
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            session.Logout();

            var prev = Current.MainWindow;
            var authWin = new AuthWindow();
            Current.MainWindow = authWin;
            authWin.Show();
            prev?.Close();
        }
    }

    public sealed class DesktopServiceHostAnchor { }
}
