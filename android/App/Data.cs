using System.IO.Compression; using Android.Content; using CdsHelper.Support.Local.Helpers;
namespace CdsDroid.App;

/// <summary>게임이 실행 파일 옆에서 찾는 자료 — 모두 APK 안에 들어 있다. 인터넷을 쓰지 않는다.</summary>
internal static class Data
{
    private static string Dir => AppContext.BaseDirectory;

    internal static void Unpack(Context c, Action<string, int> say)
    {
        Directory.CreateDirectory(Dir); string mark = Path.Combine(Dir, "data.txt"), now; using (var r = new StreamReader(c.Assets!.Open("data.txt"))) now = r.ReadToEnd().Trim(); if (File.Exists(mark) && File.ReadAllText(mark).Trim() == now) return;
        // 묶음은 되감을 수 있어야 하므로 파일로 한 번 옮긴다
        string temp = Path.Combine(c.CacheDir!.AbsolutePath, "data.zip"); say("게임 자료를 푸는 중입니다", 0); using (var i = c.Assets.Open("data.zip")) using (var o = File.Create(temp)) i.CopyTo(o);
        using (var z = ZipFile.OpenRead(temp)) { int n = 0; foreach (var e in z.Entries) { string to = Path.Combine(Dir, e.FullName); Directory.CreateDirectory(Path.GetDirectoryName(to)!); e.ExtractToFile(to, true); if (++n % 25 == 0) say("게임 자료를 푸는 중입니다", n * 1000 / z.Entries.Count); } }
        File.Delete(temp); File.WriteAllText(mark, now);
    }

    /// <summary>
    /// PC 판이 켤 때 인터넷에서 받는 것(지도 · 그림 · 배경음악 · 동영상 · 큰 초상화)을 APK 에서 푼다. 꼴은 tools/extra.py 참고.
    /// 이미 같은 크기로 있는 것은 건너뛰므로, 도중에 멈췄거나 전에 받아 둔 것이 있으면 이어서 한다.
    /// </summary>
    internal static void UnpackExtra(Context c, Action<string, int> say)
    {
        string mark = Path.Combine(Dir, "extra.txt"), now; using (var r = new StreamReader(c.Assets!.Open("extra.txt"))) now = r.ReadToEnd().Trim();
        string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CdsHelper");
        if (!(File.Exists(mark) && File.ReadAllText(mark).Trim() == now))
        {
            using var s = c.Assets.Open("extra.bin", Android.Content.Res.Access.Streaming)!; var b = new byte[1 << 17];
            void Full(int n) { for (int at = 0; at < n;) { int k = s.Read(b, at, n - at); if (k <= 0) throw new IOException("앱 안의 자료가 잘려 있습니다. APK 를 다시 받아 설치해 주세요."); at += k; } }
            Full(8); if (b[0] != 'C' || b[1] != 'D' || b[2] != 'S' || b[3] != 'X') throw new IOException("앱 안의 자료를 읽지 못했습니다."); int count = BitConverter.ToInt32(b, 4); long done = 0;
            for (int f = 0; f < count; f++)
            {
                Full(4); int len = BitConverter.ToInt32(b, 0); Full(len); string name = System.Text.Encoding.UTF8.GetString(b, 0, len); Full(8); long size = BitConverter.ToInt64(b, 0), real = size; bool zip = name.StartsWith("z:"); if (zip) { name = name[2..]; Full(8); real = BitConverter.ToInt64(b, 0); size -= 8; }
                string to = name.StartsWith("base/") ? Path.Combine(Dir, name[5..]) : Path.Combine(local, name[6..]), part = to + ".part"; bool have = new FileInfo(to) is { Exists: true } i && i.Length == real;
                if (!have) Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                var packed = zip && !have ? new MemoryStream((int)size) : null;
                using (var o = have ? null : File.Create(part))
                {
                    for (long left = size; left > 0;) { int n = (int)Math.Min(left, b.Length); Full(n); if (packed != null) packed.Write(b, 0, n); else o?.Write(b, 0, n); left -= n; done += n; }
                    if (packed != null) { packed.Position = 0; using var z = new ZLibStream(packed, CompressionMode.Decompress); z.CopyTo(o!); }
                }
                if (!have && new FileInfo(part).Length != real) throw new IOException("앱 안의 자료가 잘려 있습니다. APK 를 다시 받아 설치해 주세요.");
                if (!have) File.Move(part, to, true); if (f % 6 == 0 || size > 1_000_000) say($"처음 한 번만 게임 자료를 푸는 중입니다 · {done / 1048576}MB", (int)((f + 1) * 1000L / count));
            }
            File.WriteAllText(mark, now);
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
                File.Delete(Path.Combine(root, CdsDroid.Game.GameApp.CityHdMark)); // 묶음에 들어 있으면 아래에서 다시 생긴다 — 옛 판의 설정이면 고화질 도시 그림을 다시 켜게
                foreach (var (e, name) in all) { string to = Path.GetFullPath(Path.Combine(root, name[head.Length..])); if (!to.StartsWith(root, StringComparison.Ordinal) || Skip(name[head.Length..])) continue; Directory.CreateDirectory(Path.GetDirectoryName(to)!); e.ExtractToFile(to, true); n++; }
            }
            AndroidHost.Toast($"파일 {n}개를 들였습니다. 앱을 닫습니다 — 다시 켜 주세요"); new Android.OS.Handler(Android.OS.Looper.MainLooper!).PostDelayed(MainActivity.Kill, 1800);
        }
        catch (Exception e) { AndroidHost.Write("[들이기] " + e); AndroidHost.Toast("가져오지 못했습니다: " + e.Message); }
    });
}
