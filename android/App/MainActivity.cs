using System.Collections.Concurrent; using System.IO.Compression; using System.Runtime.InteropServices;
using Android.App; using Android.Content; using Android.Content.PM; using Android.Graphics; using Android.OS; using Android.Runtime; using Android.Views; using Android.Widget;
using CdsHelper.Support.Local.Helpers; using Dsp = System.Windows.Threading.Dispatcher; using Prio = System.Windows.Threading.DispatcherPriority; using Path = System.IO.Path;
namespace CdsDroid.App;

/// <summary>
/// 화면 하나짜리 앱. 자료를 풀고 받은 뒤 게임 실(스레드)을 띄우고, 손가락 · 패드 · 글쇠를 그 실로 넘긴다.
/// 게임은 제 실에서만 돈다 — 여기(UI 실)에서는 게임 물건을 바로 만지지 않는다.
/// </summary>
[Activity(Name = "io.github.cdsremake.android.MainActivity", MainLauncher = true, Exported = true, Theme = "@android:style/Theme.Black.NoTitleBar.Fullscreen", ScreenOrientation = ScreenOrientation.SensorLandscape, LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation | ConfigChanges.UiMode | ConfigChanges.Density | ConfigChanges.FontScale | ConfigChanges.Locale | ConfigChanges.LayoutDirection)]
[IntentFilter([Intent.ActionMain], Categories = ["android.intent.category.LEANBACK_LAUNCHER"])]
public sealed class MainActivity : Activity, ISurfaceHolderCallback, Android.Hardware.Input.InputManager.IInputDeviceListener
{
    [DllImport("android")] private static extern nint ANativeWindow_fromSurface(nint env, nint surface);
    [DllImport("android")] private static extern void ANativeWindow_release(nint window);
    internal static MainActivity? Now; private static Thread? _game; private static bool _run; private static nint _window; private static int _w, _h; private static readonly object Gate = new();
    private SurfaceView _view = null!; private LinearLayout _wait = null!; private TextView _say = null!; private ProgressBar _bar = null!; private Button _again = null!; private static bool _preparing, _ready;

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state); Now = this; Window!.AddFlags(WindowManagerFlags.KeepScreenOn); if (Build.VERSION.SdkInt >= BuildVersionCodes.P) Window.Attributes!.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
        var root = new FrameLayout(this); _view = new SurfaceView(this) { Focusable = true, FocusableInTouchMode = true }; _view.Holder!.AddCallback(this); _view.Holder.SetFormat(Format.Rgba8888); root.AddView(_view, new FrameLayout.LayoutParams(-1, -1));
        float d = Resources!.DisplayMetrics!.Density; _wait = new LinearLayout(this) { Orientation = Orientation.Vertical }; _wait.SetGravity(GravityFlags.Center); _wait.SetBackgroundColor(Color.Rgb(0x24, 0x12, 0x10)); int pad = (int)(32 * d); _wait.SetPadding(pad, pad, pad, pad);
        TextView T(string s, float size) { var t = new TextView(this) { Text = s, TextSize = size, Gravity = GravityFlags.Center }; t.SetTextColor(Color.Rgb(0xF0, 0xDC, 0xB0)); return t; }
        _wait.AddView(T("대항해시대3", 26)); _say = T("준비하는 중입니다", 15); _say.SetPadding(0, (int)(18 * d), 0, (int)(12 * d)); _wait.AddView(_say); _bar = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = 1000 }; _wait.AddView(_bar, new LinearLayout.LayoutParams((int)(320 * d), -2)); _again = new Button(this) { Text = "다시 시도", Visibility = ViewStates.Gone }; _again.Click += (_, _) => Prepare(); _wait.AddView(_again, new LinearLayout.LayoutParams(-2, -2));
        root.AddView(_wait, new FrameLayout.LayoutParams(-1, -1)); SetContentView(root); root.SetOnApplyWindowInsetsListener(new Insets(e => { var c = Build.VERSION.SdkInt >= BuildVersionCodes.P ? e.DisplayCutout : null; int l = c?.SafeInsetLeft ?? 0, r = c?.SafeInsetRight ?? 0; Post(() => { Hud.InsetLeft = l; Hud.InsetRight = r; Screen.Dirty = true; }); }));
        ((Android.Hardware.Input.InputManager)GetSystemService(InputService)!).RegisterInputDeviceListener(this, null); Immerse(); if (_ready) { _wait.Visibility = ViewStates.Gone; Launch(); } else Prepare();
    }
    private void Immerse()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R) { Window!.SetDecorFitsSystemWindows(false); if (Window.InsetsController is { } c) { c.Hide(WindowInsets.Type.SystemBars()); c.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe; } }
        else Window!.DecorView.SystemUiVisibility = (StatusBarVisibility)(SystemUiFlags.ImmersiveSticky | SystemUiFlags.Fullscreen | SystemUiFlags.HideNavigation | SystemUiFlags.LayoutStable | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation);
    }
    public override void OnWindowFocusChanged(bool on) { base.OnWindowFocusChanged(on); if (on) Immerse(); else Post(Hud.TouchCancel); }

    // ── 자료 ──
    private void Say(string s, int per) => RunOnUiThread(() => { _say.Text = s; _bar.Indeterminate = per < 0; if (per >= 0) _bar.Progress = per; });
    private void Prepare()
    {
        if (_preparing) return; _preparing = true; _again.Visibility = ViewStates.Gone; _bar.Visibility = ViewStates.Visible;
        new Thread(() =>
        {
            try { Data.Unpack(this, Say); Data.Download(Say); _ready = true; RunOnUiThread(() => { _wait.Visibility = ViewStates.Gone; _view.RequestFocus(); Launch(); }); }
            catch (Exception e) { AndroidHost.Write("[준비] " + e); RunOnUiThread(() => { _say.Text = (e is System.Net.Http.HttpRequestException or IOException or TaskCanceledException ? "게임 자료를 받지 못했습니다. 인터넷 연결과 남은 저장 공간을 살펴 주세요.\n" : "준비하다가 멈췄습니다.\n") + e.Message; _bar.Visibility = ViewStates.Gone; _again.Visibility = ViewStates.Visible; _again.RequestFocus(); }); }
            finally { _preparing = false; }
        }).Start();
    }

    // ── 게임 실 ──
    private void Launch()
    {
        lock (Gate) { if (_run || !_ready || _window == 0) return; _run = true; }
        _game = new Thread(Game, 32 << 20) { Name = "game" }; _game.Start(); ScanPads();
    }
    private static void Game()
    {
        try
        {
            Android.OS.Process.SetThreadPriority(Android.OS.ThreadPriority.Display); Platform.Host = new AndroidHost(); using (var s = typeof(CdsDroid.Game.GameApp).Assembly.GetManifestResourceStream("res/Fonts/RIDIBatang.otf")!) { var b = new byte[s.Length]; s.ReadExactly(b); Platform.AddFont("RIDIBatang", b, true); Hud.Font(b); }
            Platform.Attach(); Prefs.Load(Now!); Gl.Start(); lock (Gate) { if (_window != 0) { Gl.Attach(_window, _w, _h); Screen.Resize(_w, _h); } else Screen.Paused = true; }
            AndroidHost.Write($"[시작] {Build.Manufacturer} {Build.Model} · Android {Build.VERSION.Release} · {Gl.Name} · 텍스처 자리 {Gl.MaxUnits} · {_w}x{_h}"); Screen.Begin = Gl.Begin; Screen.End = Gl.End; Pads.Changed = Prefs.Save; GlHost.Eased = Prefs.Save; Speed.Log = AndroidHost.Write;
            Hud.Extra.Add(("저장 내보내기", Saves.Export)); Hud.Extra.Add(("저장 가져오기", Saves.Import)); Hud.Extra.Add(("기록 복사", () => { Platform.Host.SetClipboard(AndroidHost.Tail()); AndroidHost.Toast("기록을 복사했습니다"); }));
            new CdsDroid.Game.GameApp().Run();
        }
        catch (Exception e) { AndroidHost.Write("[멈춤] " + e); var a = Now; a?.RunOnUiThread(() => new AlertDialog.Builder(a).SetTitle("게임이 멈췄습니다")!.SetMessage(e.ToString())!.SetCancelable(false)!.SetPositiveButton("기록 복사하고 닫기", (_, _) => { new AndroidHost().SetClipboard(AndroidHost.Tail()); Kill(); })!.Show()); }
    }
    internal static void Kill() { Now?.FinishAndRemoveTask(); new Handler(Looper.MainLooper!).PostDelayed(() => Android.OS.Process.KillProcess(Android.OS.Process.MyPid()), 250); }
    /// <summary>게임 실에 일을 맡긴다. 아직 안 떴으면 버린다.</summary>
    internal static void Post(Action a) { if (_run && Dsp.Main is { } d) d.BeginInvoke(Prio.Send, () => { try { a(); } catch (Exception e) { AndroidHost.Write("[입력] " + e); } }); }

    public void SurfaceCreated(ISurfaceHolder holder) { }
    public void SurfaceChanged(ISurfaceHolder holder, Format format, int w, int h)
    {
        if (w <= 0 || h <= 0) return; nint next = ANativeWindow_fromSurface(JNIEnv.Handle, holder.Surface!.Handle), old; lock (Gate) { old = _window; _window = next; _w = w; _h = h; }
        if (!_run) { if (old != 0) ANativeWindow_release(old); Launch(); return; }
        Wait(() => { lock (Gate) { if (_window != next) return; Gl.Attach(next, w, h); } Screen.Resize(w, h); Screen.Paused = _back; }); if (old != 0) ANativeWindow_release(old);
    }
    /// <summary>이 함수가 돌아가면 화면이 사라진다 — 게임이 손을 뗄 때까지 기다린다.</summary>
    public void SurfaceDestroyed(ISurfaceHolder holder)
    {
        nint old; lock (Gate) { old = _window; _window = 0; } if (_run) Wait(() => { lock (Gate) if (_window != 0) return; Screen.Paused = true; Gl.Detach(); }); if (old != 0) ANativeWindow_release(old);
    }
    private static void Wait(Action a) { using var done = new ManualResetEventSlim(); bool gone = false; Post(() => { try { a(); } finally { lock (Gate) if (!gone) done.Set(); } }); if (Dsp.Main == null) return; done.Wait(3500); lock (Gate) gone = true; }

    private static bool _back;
    protected override void OnPause() { base.OnPause(); _back = true; Media.Sleep(true); Post(() => { Hud.TouchCancel(); Screen.Paused = true; }); }
    protected override void OnResume() { base.OnResume(); Now = this; _back = false; Media.Sleep(false); Immerse(); Post(() => { lock (Gate) Screen.Paused = _window == 0; Screen.Dirty = true; }); ScanPads(); }
    protected override void OnDestroy() { ((Android.Hardware.Input.InputManager)GetSystemService(InputService)!).UnregisterInputDeviceListener(this); if (Now == this) Now = null; base.OnDestroy(); if (IsFinishing) Android.OS.Process.KillProcess(Android.OS.Process.MyPid()); }

    // ── 손가락 ──
    private readonly record struct Ev(int Kind, int Id, float X, float Y); private static readonly List<Ev> Evs = []; private static bool _posted;
    private static void Put(Ev e)
    {
        lock (Evs) { if (e.Kind == 1) for (int i = Evs.Count - 1; i >= 0 && Evs[i].Kind == 1; i--) if (Evs[i].Id == e.Id) { Evs[i] = e; return; } Evs.Add(e); if (_posted) return; _posted = true; }
        Post(() => { while (true) { Ev[] l; lock (Evs) { if (Evs.Count == 0) { _posted = false; return; } l = [.. Evs]; Evs.Clear(); _posted = false; } foreach (var v in l) switch (v.Kind) { case 0: Hud.TouchDown(v.Id, v.X, v.Y); break; case 1: Hud.TouchMove(v.Id, v.X, v.Y); break; case 2: Hud.TouchUp(v.Id, v.X, v.Y); break; default: Hud.TouchCancel(); break; } } });
    }
    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e == null || !_run) return base.OnTouchEvent(e); int i = e.ActionIndex;
        switch (e.ActionMasked) { case MotionEventActions.Down or MotionEventActions.PointerDown: Put(new(0, e.GetPointerId(i), e.GetX(i), e.GetY(i))); break; case MotionEventActions.Move: for (int k = 0; k < e.PointerCount; k++) Put(new(1, e.GetPointerId(k), e.GetX(k), e.GetY(k))); break; case MotionEventActions.Up or MotionEventActions.PointerUp: Put(new(2, e.GetPointerId(i), e.GetX(i), e.GetY(i))); break; case MotionEventActions.Cancel: Put(new(3, 0, 0, 0)); break; }
        return true;
    }

    // ── 패드 ──
    private static bool IsPad(InputDevice? d) => d is { IsVirtual: false } && ((d.Sources & InputSourceType.Gamepad) == InputSourceType.Gamepad || (d.Sources & InputSourceType.Joystick) == InputSourceType.Joystick) && (d.GetMotionRange(Axis.X) != null || d.HasKeys((int)Keycode.ButtonA)[0]);
    private static void ScanPads() { bool any = (InputDevice.GetDeviceIds() ?? []).Any(i => IsPad(InputDevice.GetDevice(i))); Post(() => { if (Hud.HasPad && !any) Pads.Clear(); Hud.HasPad = any; }); }
    public void OnInputDeviceAdded(int id) => ScanPads(); public void OnInputDeviceChanged(int id) => ScanPads(); public void OnInputDeviceRemoved(int id) => ScanPads();
    private static Pad? Map(Keycode k) => k switch
    {
        Keycode.ButtonA or Keycode.DpadCenter => Pad.A, Keycode.ButtonB or Keycode.Back => Pad.B, Keycode.ButtonX => Pad.X, Keycode.ButtonY => Pad.Y, Keycode.ButtonL1 => Pad.L1, Keycode.ButtonR1 => Pad.R1, Keycode.ButtonL2 => Pad.L2, Keycode.ButtonR2 => Pad.R2,
        Keycode.ButtonThumbl => Pad.L3, Keycode.ButtonThumbr => Pad.R3, Keycode.ButtonStart or Keycode.Menu => Pad.Start, Keycode.ButtonSelect or Keycode.ButtonMode => Pad.Select, Keycode.DpadUp => Pad.Up, Keycode.DpadDown => Pad.Down, Keycode.DpadLeft => Pad.Left, Keycode.DpadRight => Pad.Right, _ => null,
    };
    private static System.Windows.Input.Key Board(Keycode k) => k switch
    {
        >= Keycode.A and <= Keycode.Z => System.Windows.Input.Key.A + (k - Keycode.A), >= Keycode.Num0 and <= Keycode.Num9 => System.Windows.Input.Key.D0 + (k - Keycode.Num0), >= Keycode.Numpad0 and <= Keycode.Numpad9 => System.Windows.Input.Key.NumPad0 + (k - Keycode.Numpad0), >= Keycode.F1 and <= Keycode.F12 => System.Windows.Input.Key.F1 + (k - Keycode.F1),
        Keycode.Enter or Keycode.NumpadEnter => System.Windows.Input.Key.Enter, Keycode.Escape => System.Windows.Input.Key.Escape, Keycode.Space => System.Windows.Input.Key.Space, Keycode.Tab => System.Windows.Input.Key.Tab, Keycode.Del => System.Windows.Input.Key.Back, Keycode.ForwardDel => System.Windows.Input.Key.Delete, Keycode.PageUp => System.Windows.Input.Key.PageUp, Keycode.PageDown => System.Windows.Input.Key.PageDown, Keycode.MoveHome => System.Windows.Input.Key.Home, Keycode.MoveEnd => System.Windows.Input.Key.End,
        Keycode.ShiftLeft => System.Windows.Input.Key.LeftShift, Keycode.ShiftRight => System.Windows.Input.Key.RightShift, Keycode.CtrlLeft => System.Windows.Input.Key.LeftCtrl, Keycode.CtrlRight => System.Windows.Input.Key.RightCtrl, _ => System.Windows.Input.Key.None,
    };
    public override bool DispatchKeyEvent(KeyEvent? e)
    {
        if (e == null || !_run || e.Action is not (KeyEventActions.Down or KeyEventActions.Up)) return base.DispatchKeyEvent(e); bool down = e.Action == KeyEventActions.Down; var k = e.KeyCode;
        // 진짜 자판의 방향키는 글쇠로, 패드·리모컨의 방향 단추는 패드로
        bool board = (e.Source & InputSourceType.Keyboard) == InputSourceType.Keyboard && (e.Source & InputSourceType.Gamepad) != InputSourceType.Gamepad && e.Device?.KeyboardType == InputKeyboardType.Alphabetic && k is Keycode.DpadUp or Keycode.DpadDown or Keycode.DpadLeft or Keycode.DpadRight && !IsPad(e.Device);
        if (!board && Map(k) is { } p) { if (e.RepeatCount == 0) Post(() => Pads.Press(p, down)); return true; }
        var w = board ? k switch { Keycode.DpadUp => System.Windows.Input.Key.Up, Keycode.DpadDown => System.Windows.Input.Key.Down, Keycode.DpadLeft => System.Windows.Input.Key.Left, _ => System.Windows.Input.Key.Right } : Board(k); if (w == System.Windows.Input.Key.None) return base.DispatchKeyEvent(e);
        bool again = e.RepeatCount > 0; Post(() => { if (down) Screen.KeyDown(w, again); else Screen.KeyUp(w); }); return true;
    }
    private float _lx, _ly, _rx, _ry; private bool _hl, _hr, _hu, _hd, _t2l, _t2r;
    public override bool DispatchGenericMotionEvent(MotionEvent? e)
    {
        if (e == null || !_run) return base.DispatchGenericMotionEvent(e);
        if ((e.Source & InputSourceType.Joystick) == InputSourceType.Joystick && e.ActionMasked == MotionEventActions.Move)
        {
            float A(Axis a) => e.GetAxisValue(a); var d = e.Device; bool rz = d?.GetMotionRange(Axis.Rz) != null; float lx = A(Axis.X), ly = A(Axis.Y), rx = rz ? A(Axis.Z) : A(Axis.Rx), ry = rz ? A(Axis.Rz) : A(Axis.Ry);
            if (lx != _lx || ly != _ly) { _lx = lx; _ly = ly; Post(() => Pads.Stick(true, lx, ly)); } if (rx != _rx || ry != _ry) { _rx = rx; _ry = ry; Post(() => Pads.Stick(false, rx, ry)); }
            void B(ref bool was, bool on, Pad p) { if (was == on) return; was = on; Post(() => Pads.Press(p, on)); } float hx = A(Axis.HatX), hy = A(Axis.HatY); B(ref _hl, hx < -.5f, Pad.Left); B(ref _hr, hx > .5f, Pad.Right); B(ref _hu, hy < -.5f, Pad.Up); B(ref _hd, hy > .5f, Pad.Down);
            B(ref _t2l, Math.Max(A(Axis.Ltrigger), A(Axis.Brake)) > .5f, Pad.L2); B(ref _t2r, Math.Max(A(Axis.Rtrigger), A(Axis.Gas)) > .5f, Pad.R2); return true;
        }
        if ((e.Source & InputSourceType.Mouse) == InputSourceType.Mouse)
        {
            float x = e.GetX(), y = e.GetY(); if (e.ActionMasked == MotionEventActions.HoverMove) { Post(() => Screen.MoveTo(new(x / Screen.PixelScale, y / Screen.PixelScale))); return true; }
            if (e.ActionMasked == MotionEventActions.Scroll) { int s = Math.Sign(e.GetAxisValue(Axis.Vscroll)) * 120; if (s != 0) Post(() => Screen.Wheel(s)); return true; }
        }
        return base.DispatchGenericMotionEvent(e);
    }

    // ── 파일 고르기 ──
    private static Action<int, Intent?>? _picked; internal void Ask(Intent i, Action<Intent?> done) => RunOnUiThread(() => { try { _picked = (r, d) => done(r == (int)Result.Ok ? d : null); StartActivityForResult(i, 7); } catch (Exception e) { _picked = null; AndroidHost.Write("[파일] " + e); done(null); } });
    protected override void OnActivityResult(int code, Result r, Intent? d) { base.OnActivityResult(code, r, d); if (code != 7) return; var p = _picked; _picked = null; p?.Invoke((int)r, d); }
}

internal sealed class Insets(Action<WindowInsets> a) : Java.Lang.Object, View.IOnApplyWindowInsetsListener { public WindowInsets OnApplyWindowInsets(View v, WindowInsets i) { a(i); return i; } }

/// <summary>패드 · 화면 설정.</summary>
internal static class Prefs
{
    private static ISharedPreferences P => Application.Context.GetSharedPreferences("pad", FileCreationMode.Private)!;
    internal static void Load(Activity a) { var p = P; Hud.Mode = p.GetInt("mode", 0); Hud.Size = p.GetFloat("size", 1); Hud.Alpha = p.GetFloat("alpha", .55f); Pads.Speed = p.GetFloat("speed", 1); GlHost.Level = p.GetInt("map", 0); GlHost.Ease = p.GetFloat("ease", 1); Screen.WantHeight = p.GetFloat("height", a.Resources!.Configuration!.SmallestScreenWidthDp >= 600 ? 600 : 480); }
    internal static void Save() => P.Edit()!.PutInt("mode", Hud.Mode)!.PutFloat("size", (float)Hud.Size)!.PutFloat("alpha", (float)Hud.Alpha)!.PutFloat("speed", (float)Pads.Speed)!.PutInt("map", GlHost.Level)!.PutFloat("ease", (float)GlHost.Ease)!.PutFloat("height", (float)Screen.WantHeight)!.Apply();
}
