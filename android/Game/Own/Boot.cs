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
    /// <summary>
    /// 고화질 도시 그림을 넣은 판을 처음 켤 때(또는 그 전 판의 저장을 들였을 때) 한 번만 켜 준다 — 뒤에 모드 창에서 끄면 끈 채로 둔다.
    /// 표시는 설정과 같은 자리에 두어 저장 내보내기 · 가져오기를 따라다니게 한다.
    /// </summary>
    private static void TurnOnCityHd()
    {
        string mark = UserDataFolder.Combine(CityHdMark); if (File.Exists(mark) || !Directory.Exists(CityUpscale.Folder)) return;
        try { GameSettings.CityPicUpscale = true; Directory.CreateDirectory(Path.GetDirectoryName(mark)!); File.WriteAllText(mark, "1"); } catch (Exception e) { Platform.Log("[도시 그림] " + e.Message); }
    }
    public const string CityHdMark = "city-hd.on";
    private void Begin()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); GameSettings.Load(); TurnOnCityHd(); CustomPacks.Use(GameSettings.CustomPack); Lang.InstallWpfHook(); WorldMapWindow.MazeGame = CdsHelper.Maze.MazeGame.Play;
        var w = new WorldMapWindow { WindowStartupLocation = WindowStartupLocation.CenterScreen }; MainWindow = w; OffscreenHarness.Attach(w); w.Show(); CrashReport.Start(typeof(GameApp).Assembly);
        Exit += (_, _) => w.NoteHero(); Shown?.Invoke(w);
    }
}
