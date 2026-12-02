using System.Windows;

namespace ConsoleApp2;

public partial class App : Application
{
    protected override void OnExit(ExitEventArgs e)
    {
        RetroAudioEngine.StopAll();
        base.OnExit(e);
    }
}
