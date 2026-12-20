using System.Windows;

namespace TimeLock.App;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        Theme.Apply(app);
        app.Run(new MainWindow());
    }
}
