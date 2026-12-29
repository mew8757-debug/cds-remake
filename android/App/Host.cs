using Android.App; using Android.Content; using Android.Graphics; using Android.Media; using Android.OS; using Android.Text; using Android.Views; using Android.Widget; using SkiaSharp; using Path = System.IO.Path; using Uri = System.Uri;
namespace CdsDroid.App;

/// <summary>게임이 기기에 맡기는 일들.</summary>
internal sealed class AndroidHost : NoHost
{
    private static readonly object LogGate = new(); private static string LogPath => Path.Combine(Application.Context.FilesDir!.AbsolutePath, "log.txt");
    internal static void Write(string s) { Android.Util.Log.Info("CDS", s); lock (LogGate) try { var f = new FileInfo(LogPath); if (f.Exists && f.Length > 400_000) f.MoveTo(LogPath + ".old", true); File.AppendAllText(LogPath, $"{DateTime.Now:MM-dd HH:mm:ss} {s}\n"); } catch (IOException) { } }
    internal static string Tail() { lock (LogGate) { var s = File.Exists(LogPath) ? File.ReadAllText(LogPath) : ""; return s.Length > 60_000 ? s[^60_000..] : s; } }
    private static void Ui(Action<MainActivity> a) { if (MainActivity.Now is { } m) m.RunOnUiThread(() => a(m)); }
    internal static void Toast(string s) => Ui(a => Android.Widget.Toast.MakeText(a, s, ToastLength.Long)!.Show());
    public override void Log(string s) => Write(s);
    public override IMedia OpenMedia(Uri u, bool video) => new Media(u, video);
    public override void OpenUrl(string u) => Ui(a => { try { a.StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(u))); } catch (ActivityNotFoundException) { Toast("열 수 있는 앱이 없습니다"); } });
    public override void Buzz() => Ui(a => a.Window!.DecorView.PerformHapticFeedback(FeedbackConstants.VirtualKey));
    public override void Quit() => MainActivity.Kill();
    private static Android.Content.ClipboardManager Clip => (Android.Content.ClipboardManager)Application.Context.GetSystemService(Context.ClipboardService)!; private static string? _clip;
    public override void SetClipboard(string s) { _clip = s; Ui(_ => Clip.PrimaryClip = ClipData.NewPlainText("CDS", s)); }
    public override string? GetClipboard() { try { return Clip.PrimaryClip is { ItemCount: > 0 } c ? c.GetItemAt(0)!.CoerceToText(Application.Context) : _clip; } catch (Exception) { return _clip; } }

    public override void EditText(string now, bool lines, bool secret, int max, Action<string?> done) => Ui(a =>
    {
        var e = new EditText(a) { Text = now, ImeOptions = Android.Views.InputMethods.ImeAction.Done | (Android.Views.InputMethods.ImeAction)Android.Views.InputMethods.ImeFlags.NoExtractUi }; e.InputType = InputTypes.ClassText | (secret ? InputTypes.TextVariationPassword : 0) | (lines ? InputTypes.TextFlagMultiLine : InputTypes.TextFlagNoSuggestions); if (max > 0) e.SetFilters([new InputFilterLengthFilter(max)]); e.SetSelection(e.Text!.Length); e.SelectAll();
        bool told = false; void Tell(string? s) { if (told) return; told = true; done(s); } var d = new AlertDialog.Builder(a).SetView(e)!.SetPositiveButton("확인", (_, _) => Tell(e.Text))!.SetNegativeButton("취소", (_, _) => Tell(null))!.Create()!;
        d.DismissEvent += (_, _) => { Tell(null); a.OnWindowFocusChanged(true); }; e.EditorAction += (_, x) => { if (lines) { x.Handled = false; return; } Tell(e.Text); d.Dismiss(); }; d.Window!.SetSoftInputMode(SoftInput.StateAlwaysVisible); d.Show(); e.RequestFocus();
    });

    // ── 파일 ──
    private static readonly Dictionary<string, Android.Net.Uri> Out = [];
    public override void PickFile(string title, string filter, bool save, string? name, Action<string?> done)
    {
        if (MainActivity.Now is not { } a) { done(null); return; } var i = new Intent(save ? Intent.ActionCreateDocument : Intent.ActionOpenDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType("*/*"); if (save) i.PutExtra(Intent.ExtraTitle, string.IsNullOrEmpty(name) ? "파일" : name);
        a.Ask(i, d =>
        {
            if (d?.Data is not { } u) { done(null); return; } string dir = Path.Combine(a.CacheDir!.AbsolutePath, "pick"); Directory.CreateDirectory(dir); string n = "파일"; using (var c = a.ContentResolver!.Query(u, null, null, null, null)) if (c != null && c.MoveToFirst()) { int k = c.GetColumnIndex(Android.Provider.IOpenableColumns.DisplayName); if (k >= 0) n = c.GetString(k) ?? n; } string to = Path.Combine(dir, Path.GetFileName(n));
            if (save) { lock (Out) Out[to] = u; done(to); return; }
            new Thread(() => { try { using (var s = a.ContentResolver.OpenInputStream(u)!) using (var o = File.Create(to)) s.CopyTo(o); done(to); } catch (Exception e) { Write("[파일] " + e); done(null); } }).Start();
        });
    }
    public override void SaveDone(string path)
    {
        Android.Net.Uri? u; lock (Out) { if (!Out.Remove(path, out u)) return; } if (!File.Exists(path)) return;
        try { using (var i = File.OpenRead(path)) using (var o = Application.Context.ContentResolver!.OpenOutputStream(u, "wt")!) i.CopyTo(o); File.Delete(path); Toast("저장했습니다"); } catch (Exception e) { Write("[저장] " + e); Toast("저장하지 못했습니다: " + e.Message); }
    }

    // ── 효과음 ── 한 번에 하나, 새 소리가 앞 소리를 끊는다(원본의 PlaySound 와 같다)
    private AudioTrack? _track; private static readonly AudioAttributes Game = new AudioAttributes.Builder().SetUsage(AudioUsageKind.Game)!.SetContentType(AudioContentType.Sonification)!.Build()!;
    public override void PlaySound(byte[]? wav)
    {
        try
        {
            if (_track is { } was) { _track = null; try { was.Stop(); } catch (Java.Lang.IllegalStateException) { } was.Release(); } if (wav == null || Wav(wav) is not { } w || w.Pcm.Length == 0) return;
            var t = new AudioTrack.Builder().SetAudioAttributes(Game)!.SetAudioFormat(new AudioFormat.Builder().SetEncoding(Encoding.Pcm16bit)!.SetSampleRate(w.Rate)!.SetChannelMask(w.Channels == 1 ? ChannelOut.Mono : ChannelOut.Stereo)!.Build()!)!.SetTransferMode(AudioTrackMode.Static)!.SetBufferSizeInBytes(w.Pcm.Length * 2)!.Build(); t.Write(w.Pcm, 0, w.Pcm.Length); t.Play(); _track = t;
        }
        catch (Exception e) { Write("[효과음] " + e.Message); }
    }
    private static (short[] Pcm, int Rate, int Channels)? Wav(byte[] b)
    {
        if (b.Length < 44 || BitConverter.ToUInt32(b, 0) != 0x46464952) return null; int p = 12, ch = 1, rate = 22050, bits = 8, tag = 1;
        while (p + 8 <= b.Length) { uint id = BitConverter.ToUInt32(b, p); int n = Math.Min(BitConverter.ToInt32(b, p + 4), b.Length - p - 8); if (n < 0) return null; p += 8; if (id == 0x20746D66) { tag = BitConverter.ToUInt16(b, p); ch = BitConverter.ToUInt16(b, p + 2); rate = BitConverter.ToInt32(b, p + 4); bits = BitConverter.ToUInt16(b, p + 14); } else if (id == 0x61746164) { if (tag != 1 && tag != 0xFFFE || bits is not (8 or 16) || ch is not (1 or 2)) { Write($"[효과음] 모르는 꼴 {tag}/{bits}/{ch}"); return null; } short[] s; if (bits == 16) { s = new short[n / 2]; Buffer.BlockCopy(b, p, s, 0, n & ~1); } else { s = new short[n]; for (int i = 0; i < n; i++) s[i] = (short)((b[p + i] - 128) << 8); } return (s, rate, ch); } p += n + (n & 1); }
        return null;
    }
}

/// <summary>배경음악과 동영상. 동영상은 GL 텍스처로 받아 그대로 그린다.</summary>
internal sealed class Media : Java.Lang.Object, IMedia, SurfaceTexture.IOnFrameAvailableListener
{
    private static readonly List<Media> All = []; private static bool _asleep; internal static void Sleep(bool on) { _asleep = on; Media[] l; lock (All) l = [.. All]; foreach (var m in l) m.Nap(on); }
    private MediaPlayer? _p; private bool _open, _want, _napping; private double _v = 1; private TimeSpan? _seek; private SurfaceTexture? _st; private Surface? _to; private uint _tex; private SKImage? _img; private GRBackendTexture? _back; private volatile int _new; private readonly object _gate = new();
    public int Width { get; private set; } public int Height { get; private set; } public Action? Opened { get; set; } public Action? Ended { get; set; } public Action<Exception>? Failed { get; set; } public Action? Frame { get; set; }
    private readonly Uri _uri; private readonly bool _video; private bool _told; private int _again; private long _broke, _at;
    internal Media(Uri u, bool video)
    {
        _uri = u; _video = video; lock (All) All.Add(this);
        try { if (video) { _tex = Gl.NewTexture(); _st = new SurfaceTexture((int)_tex); _st.SetOnFrameAvailableListener(this, new Handler(Looper.MainLooper!)); _to = new Surface(_st); } Open(); }
        catch (Exception e) { AndroidHost.Write("[재생] " + e); new Handler(Looper.MainLooper!).Post(() => Failed?.Invoke(e)); }
    }
    private void Open()
    {
        var p = new MediaPlayer(); lock (_gate) { _p = p; _open = false; } p.SetAudioAttributes(new AudioAttributes.Builder().SetUsage(AudioUsageKind.Game)!.SetContentType(_video ? AudioContentType.Movie : AudioContentType.Music)!.Build());
        p.Prepared += (_, _) => { lock (_gate) { if (_p != p) return; _open = true; Width = p.VideoWidth; Height = p.VideoHeight; Vol(); if (_seek is { } s) p.SeekTo((int)s.TotalMilliseconds); if (_want) if (_asleep) _napping = true; else p.Start(); } if (_told) return; _told = true; Opened?.Invoke(); };
        p.Completion += (_, _) => { lock (_gate) if (_p != p) return; _want = false; Ended?.Invoke(); };
        p.Error += (_, e) => { e.Handled = true; Broke(p, $"{e.What}/{e.Extra}"); };
        if (_to != null) p.SetSurface(_to); p.SetDataSource(_uri.IsFile ? _uri.LocalPath : _uri.ToString()); p.PrepareAsync();
    }
    /// <summary>틀다가 끊겼다 — 소리 장치나 디코더가 잠깐 죽은 것이면 그 자리에서 다시 연다. 거듭 안 되면 그제야 알린다.</summary>
    private void Broke(MediaPlayer p, string why)
    {
        lock (_gate) { if (_p != p) return; _p = null; if (_open) _seek = TimeSpan.FromMilliseconds(_at); _open = false; } try { p.Release(); } catch (Java.Lang.Exception) { }
        long now = System.Environment.TickCount64; if (now - _broke > 60_000) _again = 0; _broke = now; AndroidHost.Write($"[재생] {Path.GetFileName(_uri.LocalPath)} {why} — {_again + 1}번째 끊김, {_at / 1000}초 자리");
        if (++_again <= 4) new Handler(Looper.MainLooper!).PostDelayed(() => { bool shut; lock (All) shut = !All.Contains(this); if (shut) return; try { Open(); } catch (Exception e) { AndroidHost.Write("[재생] " + e); Failed?.Invoke(e); } }, 300 * _again);
        else Failed?.Invoke(new IOException($"재생하지 못했습니다 ({why})"));
    }
    private static readonly System.Threading.Timer Mark = new(_ => { Media[] l; lock (All) l = [.. All]; foreach (var m in l) m.Do(p => { if (p.IsPlaying) m._at = p.CurrentPosition; }); }, null, 1000, 1000);
    public void OnFrameAvailable(SurfaceTexture? s) { Interlocked.Increment(ref _new); Frame?.Invoke(); }
    private void Do(Action<MediaPlayer> a) { lock (_gate) if (_p != null && _open) try { a(_p); } catch (Java.Lang.IllegalStateException e) { AndroidHost.Write("[재생] " + e.Message); } }
    private void Vol() { float v = (float)(_v <= 0 ? 0 : Math.Pow(_v, 1.6)); _p?.SetVolume(v, v); }
    public double Volume { get => _v; set { _v = Math.Clamp(value, 0, 1); Do(_ => Vol()); } }
    public TimeSpan Position { get { double t = 0; Do(p => t = p.CurrentPosition); return TimeSpan.FromMilliseconds(t); } set { _seek = value; _at = (long)value.TotalMilliseconds; Do(p => p.SeekTo((int)value.TotalMilliseconds)); } }
    public TimeSpan Duration { get { double t = 0; Do(p => t = p.Duration); return TimeSpan.FromMilliseconds(Math.Max(0, t)); } }
    public void Play() { _want = true; Do(p => { if (_asleep) _napping = true; else p.Start(); }); }
    public void Pause() { _want = false; _napping = false; Do(p => { if (p.IsPlaying) p.Pause(); }); }
    public void Stop() { _want = false; _napping = false; _seek = null; _at = 0; Do(p => { if (p.IsPlaying) p.Pause(); p.SeekTo(0); }); }
    private void Nap(bool on) => Do(p => { if (on) { if (p.IsPlaying) { p.Pause(); _napping = true; } } else if (_napping) { _napping = false; p.Start(); } });
    /// <summary>지금 장면. 게임 실에서만 부른다.</summary>
    public SKImage? Current()
    {
        if (_st == null || Width <= 0) return null; if (_new == 0) return _img; Interlocked.Exchange(ref _new, 0);
        try { _st.UpdateTexImage(); } catch (Java.Lang.Exception e) { AndroidHost.Write("[동영상] " + e.Message); return _img; }
        // 바깥(OES) 텍스처를 Skia 가 바로 그린다
        Gl.Skia!.ResetContext(); _img?.Dispose(); _back ??= new GRBackendTexture(Width, Height, false, new GRGlTextureInfo(0x8D65, _tex, 0x8058)); return _img = SKImage.FromTexture(Gl.Skia, _back, GRSurfaceOrigin.TopLeft, SKColorType.Rgba8888, SKAlphaType.Opaque);
    }
    void IDisposable.Dispose() => Close();
    private void Close()
    {
        lock (All) All.Remove(this); MediaPlayer? p; lock (_gate) { p = _p; _p = null; _open = false; } if (p != null) { p.Release(); p.Dispose(); } _img?.Dispose(); _img = null; _back?.Dispose(); _back = null; _to?.Release(); _to = null; _st?.Release(); _st = null; if (_tex != 0) { Gl.FreeTexture(_tex); _tex = 0; }
    }
}
