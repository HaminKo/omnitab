using System;
using System.Windows;

namespace OmniTab;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Console.WriteLine("OmniTab: nothing to show yet.");
        Shutdown();
    }
}
