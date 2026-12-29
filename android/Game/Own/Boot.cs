using System.IO; using System.Text; using System.Windows; using CdsDroid; using CdsHelper.Game.Local.Helpers; using CdsHelper.Game.Local.Settings; using CdsHelper.Game.UI.Testing; using CdsHelper.Game.UI.Views; using CdsHelper.Support.Local.Helpers;
namespace CdsDroid.Game;

/// <summary>CostaDelSol.Play/App.cs 의 자리 — 설치 · 자동 업데이트(Velopack) · 통계 보내기만 뺐다.</summary>
public sealed class GameApp : Application
{
    /// <summary>게임 창이 뜬 뒤 한 번.</summary>
    public static Action<WorldMapWindow>? Shown;
    public GameApp()
    {
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        DispatcherUnhandledException += (_, a) => { a.Handled = true; if (WorldMapWindow.ShuttingDown) return; Platform.Log("[오류] " + a.Exception); CrashReport.Report(a.Exception, fatal: false); };
        TaskScheduler.UnobservedTaskException += (_, a) => { Platform.Log("[뒤 일 오류] " + a.Exception); a.SetObserved(); };
        Startup += (_, _) => Begin();
    }
    private void Begin()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); GameSettings.Load(); CustomPacks.Use(GameSettings.CustomPack); Lang.InstallWpfHook(); WorldMapWindow.MazeGame = CdsHelper.Maze.MazeGame.Play;
        var w = new WorldMapWindow { WindowStartupLocation = WindowStartupLocation.CenterScreen }; MainWindow = w; OffscreenHarness.Attach(w); w.Show(); CrashReport.Start(typeof(GameApp).Assembly);
        Exit += (_, _) => w.NoteHero(); Shown?.Invoke(w);
    }
}
