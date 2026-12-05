using Velopack;

namespace VRCBoxerCoach;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Must run before anything else. It handles Velopack's install/uninstall hooks and
        // applies an update downloaded during the previous run (auto-apply on startup is on by default).
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
