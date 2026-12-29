using System.IO.Compression; using System.Net.Http; using Android.Content; using CdsHelper.Support.Local.Helpers;
namespace CdsDroid.App;

/// <summary>게임이 실행 파일 옆에서 찾는 자료 — APK 안의 묶음을 풀고, 큰 그림들은 원래 배포 자리에서 받는다.</summary>
internal static class Data
{
    private const string From = "https://github.com/Kyeongrok/cds-helper/releases/download/map-assets/";
    private static readonly string[] Files = ["WORLD.CDSX", "DK4WORLD.DAT", "DK4CHIP.G1T", "CITYCG.CDSX", "DISCOVER.CDSX", "MPCG.CDSX", "EVANIME.CDSX", "WAVES.CDSX", "ITEM.CDSX", "MALE.CDSX", "LANDDATA.CDSX", "OCEAN.CDSX", "EVSTILL.CDSX", "FIGHTER.CDSX", "FEMALE.CDSX", "ENC.CDSX", "TRAMP.CDSX", "MISC.CDSX", "SHIPSTIL.CDSX", "BOOKSHEL.CDSX", "MPEFFECT.CDSX", "CLOUD.CDSX", "CITYFRM.CDSX"];
    private static string Dir => AppContext.BaseDirectory;

    internal static void Unpack(Context c, Action<string, int> say)
    {
        Directory.CreateDirectory(Dir); string mark = Path.Combine(Dir, "data.txt"), now; using (var r = new StreamReader(c.Assets!.Open("data.txt"))) now = r.ReadToEnd().Trim(); if (File.Exists(mark) && File.ReadAllText(mark).Trim() == now) return;
        // 묶음은 되감을 수 있어야 하므로 파일로 한 번 옮긴다
        string temp = Path.Combine(c.CacheDir!.AbsolutePath, "data.zip"); say("게임 자료를 푸는 중입니다", 0); using (var i = c.Assets.Open("data.zip")) using (var o = File.Create(temp)) i.CopyTo(o);
        using (var z = ZipFile.OpenRead(temp)) { int n = 0; foreach (var e in z.Entries) { string to = Path.Combine(Dir, e.FullName); Directory.CreateDirectory(Path.GetDirectoryName(to)!); e.ExtractToFile(to, true); if (++n % 25 == 0) say("게임 자료를 푸는 중입니다", n * 1000 / z.Entries.Count); } }
        File.Delete(temp); File.WriteAllText(mark, now);
    }

    internal static void Download(Action<string, int> say)
    {
        var left = Files.Where(f => new FileInfo(Path.Combine(Dir, f)) is not { Exists: true, Length: > 0 }).ToArray();
        if (left.Length > 0)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) }; http.DefaultRequestHeaders.UserAgent.ParseAdd("CdsDroid"); int at = 0; long got = 0;
            foreach (var f in left)
            {
                at++; string to = Path.Combine(Dir, f), part = to + ".part";
                for (int turn = 1; ; turn++)
                    try
                    {
                        using var r = http.SendAsync(new HttpRequestMessage(HttpMethod.Get, From + f), HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult(); r.EnsureSuccessStatusCode(); long all = r.Content.Headers.ContentLength ?? 0, n = 0;
                        using (var i = r.Content.ReadAsStreamAsync().GetAwaiter().GetResult()) using (var o = File.Create(part)) { var b = new byte[1 << 16]; int k; long told = 0; while ((k = i.Read(b)) > 0) { o.Write(b, 0, k); n += k; if (n - told > 200_000) { told = n; say($"처음 한 번만 그림 자료를 받습니다 ({at}/{left.Length}) · {(got + n) / 1048576.0:0.0}MB", (int)(1000.0 * (at - 1 + (all > 0 ? (double)n / all : 0)) / left.Length)); } } }
                        if (all > 0 && n != all) throw new IOException($"{f} 을(를) 끝까지 받지 못했습니다"); File.Move(part, to, true); got += n; break;
                    }
                    catch (Exception e) when (turn < 3 && e is HttpRequestException or IOException or Java.IO.IOException or TaskCanceledException) { Thread.Sleep(1200 * turn); }
            }
        }
        // 같은 것을 두 이름으로 찾는다 — 윈도와 달리 여기서는 대소문자가 다르면 딴 파일이다
        string low = Path.Combine(Dir, "world.cdsx"); if (!File.Exists(low)) File.Copy(Path.Combine(Dir, "WORLD.CDSX"), low);
    }
}

/// <summary>저장 묶음을 밖으로 내고 들인다. PC 판의 %APPDATA%\CdsHelper 를 압축한 것도 받는다.</summary>
internal static class Saves
{
    private static bool Skip(string rel) => rel.StartsWith("bgm", StringComparison.OrdinalIgnoreCase) || rel.StartsWith("movie", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);
    internal static void Export()
    {
        string root = UserDataFolder.Roaming; if (!Directory.Exists(root) || !Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Any()) { AndroidHost.Toast("아직 저장한 것이 없습니다"); return; }
        string temp = Path.Combine(Android.App.Application.Context.CacheDir!.AbsolutePath, $"cds3-save-{DateTime.Now:yyyyMMdd-HHmm}.zip");
        using (var z = new ZipArchive(File.Create(temp), ZipArchiveMode.Create)) foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) { string rel = Path.GetRelativePath(root, f).Replace('\\', '/'); if (!Skip(rel)) z.CreateEntryFromFile(f, rel); }
        Platform.Host.PickFile("저장 내보내기", "", true, Path.GetFileName(temp), p => { if (p == null) return; File.Copy(temp, p, true); File.Delete(temp); Platform.Host.SaveDone(p); });
    }
    internal static void Import() => Platform.Host.PickFile("저장 가져오기", "", false, null, p =>
    {
        if (p == null) return;
        try
        {
            string root = Path.GetFullPath(UserDataFolder.Roaming) + "/"; int n = 0; using (var z = ZipFile.OpenRead(p))
            {
                var all = z.Entries.Where(e => e.Name.Length > 0).Select(e => (E: e, N: e.FullName.Replace('\\', '/'))).ToArray(); string head = all.Length > 0 && all.All(x => x.N.StartsWith("CdsHelper/", StringComparison.OrdinalIgnoreCase)) ? "CdsHelper/" : "";
                if (!all.Any(x => x.N.EndsWith(".json", StringComparison.OrdinalIgnoreCase))) { AndroidHost.Toast("저장 묶음이 아닙니다"); return; }
                foreach (var (e, name) in all) { string to = Path.GetFullPath(Path.Combine(root, name[head.Length..])); if (!to.StartsWith(root, StringComparison.Ordinal) || Skip(name[head.Length..])) continue; Directory.CreateDirectory(Path.GetDirectoryName(to)!); e.ExtractToFile(to, true); n++; }
            }
            AndroidHost.Toast($"파일 {n}개를 들였습니다. 앱을 닫습니다 — 다시 켜 주세요"); new Android.OS.Handler(Android.OS.Looper.MainLooper!).PostDelayed(MainActivity.Kill, 1800);
        }
        catch (Exception e) { AndroidHost.Write("[들이기] " + e); AndroidHost.Toast("가져오지 못했습니다: " + e.Message); }
    });
}
