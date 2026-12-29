using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SkiaSharp;
namespace CdsDroid
{
    /// <summary>화면에 얹힌 한 장 — 창이거나 뜬 판(Popup·말풍선)이다. 윈도의 HWND 하나에 해당한다.</summary>
    internal sealed class Surface
    {
        internal UIElement Root; internal Window? Window; internal Popup? Popup; internal double X, Y, Scale = 1; internal bool Showing; internal PresentationSource? Source; internal nint Handle = ++_next; private static nint _next = 0x1000; internal Surface? Under;
        internal void Put(UIElement e) { Root = e; if (e.VisualParent != null) e.VisualParent.Orphan(e); e.Surface = this; e.InheritAll(); e.Connect(true); Screen.LayoutDirty = Screen.Dirty = true; }
        internal void Drop() { if (Root == null) return; var r = Root; if (r.Surface == this) { r.Connect(false); r.Surface = null; } } internal Rect Box => new(X, Y, Root.RenderSize.Width * Scale, Root.RenderSize.Height * Scale);
    }

    /// <summary>한 장에 드는 시간(ms)을 갈래로 잰다.</summary>
    public static class Speed
    {
        public static double Map, Paint, Push; private static double _logic, _layout, _from; private static int _n; private static long _bytes; private static int _gc; public static string Line { get; private set; } = ""; public static bool Show; public static Action<string>? Log; private static int _log;
        internal static void Add(double logic, double layout, double now)
        {
            _logic += logic; _layout += layout; _n++; if (now - _from < 2000) return; if (_from > 0) { long b = GC.GetAllocatedBytesForCurrentThread(); int g = GC.CollectionCount(0); Line = $"{_n * 1000 / (now - _from):0}fps · 셈 {_logic / _n:0.0} · 지도 {Map / _n:0.0} · 배치 {_layout / _n:0.0} · 그림 {Paint / _n:0.0} · 내보냄 {Push / _n:0.0} · {(b - _bytes) / 1024.0 / _n:0}KB · GC {g - _gc}"; _bytes = b; _gc = g; if (++_log % 15 == 1) Log?.Invoke("[속도] " + Line); }
            _from = now; _n = 0; _logic = _layout = Map = Paint = Push = 0;
        }
    }
    /// <summary>창들을 한 화면에 포개 그리고 손·글쇠를 나눠 준다 — 폰에는 창 관리자가 없어 이것이 대신한다.</summary>
    public static class Screen
    {
        public static double Width { get; private set; } = 1200; public static double Height { get; private set; } = 675; public static double PixelScale { get; private set; } = 1; public static int PixelWidth { get; private set; } = 1200; public static int PixelHeight { get; private set; } = 675;
        public static bool Dirty { get; set; } = true; internal static bool LayoutDirty = true; internal static readonly List<Surface> Windows = [], Popups = [];
        private static double _want = 480;
        /// <summary>세로로 몇 칸을 담을지. 작을수록 글자가 크다.</summary>
        public static double WantHeight { get => _want; set { _want = Math.Clamp(value, 360, 1400); Resize(PixelWidth, PixelHeight); } }
        public static void Resize(int w, int h) { if (w <= 0 || h <= 0) return; PixelWidth = w; PixelHeight = h; PixelScale = Math.Min(h / _want, w / (_want * 16 / 9)); /* 펼친 폴드처럼 네모난 화면은 폭에 맞춘다 — 넓은 창들이 들어가야 한다 */ Width = w / PixelScale; Height = h / PixelScale; foreach (var s in Windows) { s.Root.InvalidateMeasure(); s.Window!.Refit(); } LayoutDirty = Dirty = true; }

        // ── 배치 ──
        private static bool _laying; private static readonly List<(FrameworkElement E, Size Was)> Sizes = []; private static readonly List<FrameworkElement> Loads = []; internal static EventHandler? LayoutUpdated;
        internal static void QueueSize(FrameworkElement e, Size was) { int i = Sizes.FindIndex(s => s.E == e); if (i < 0) Sizes.Add((e, was)); } internal static void QueueLoaded(FrameworkElement e) { if (!Loads.Contains(e)) Loads.Add(e); LayoutDirty = true; } internal static void Forget(FrameworkElement e) { Loads.Remove(e); foreach (var s in Windows) if (s.Window!.Focused == e) s.Window.Focused = null; if (Captured == e) Capture(null); }
        /// <summary>배치나 그리기 도중에 창을 띄우고 기다리면, 기다리는 동안에도 새 창은 배치되고 그려져야 한다.</summary>
        internal static (bool, bool) Nest() { var was = (_laying, _in); _laying = _in = false; LayoutDirty = Dirty = true; return was; } internal static void Unnest((bool L, bool I) was) { (_laying, _in) = was; LayoutDirty = Dirty = true; }
        internal static void Layout()
        {
            if (_laying || !LayoutDirty && Loads.Count == 0) return; _laying = true;
            try
            {
                for (int round = 0; round < 24 && (LayoutDirty || Sizes.Count > 0 || Loads.Count > 0); round++)
                {
                    LayoutDirty = false; foreach (var s in Windows.ToArray()) if (s.Showing) s.Window!.Fit(); foreach (var s in Popups.ToArray()) { s.Root.Measure(new(Width, Height)); s.Root.Arrange(new(s.Root.DesiredSize)); Place(s); }
                    if (Sizes.Count > 0) { var l = Sizes.ToArray(); Sizes.Clear(); foreach (var (e, was) in l) if (e.Connected && was != e.RenderSize) { e.HasSize = true; e.RaiseEvent(new SizeChangedEventArgs(was, e.RenderSize) { Source = e }); if (e is Window w) w.Sized(); } if (LayoutDirty) continue; }
                    if (Loads.Count > 0) { var l = Loads.Where(e => Root(e)?.Showing == true).ToArray(); if (l.Length == 0) break; foreach (var e in l) Loads.Remove(e); _laying = false; /* 여기서 또 창을 띄우고 기다릴 수 있다 — 그 창도 배치되고 Loaded 를 받아야 한다 */ try { foreach (var e in l) if (e.Connected && !e.IsLoaded) { e.IsLoaded = true; e.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent, e)); } } finally { _laying = true; } }
                }
                LayoutUpdated?.Invoke(null, EventArgs.Empty);
            }
            finally { _laying = false; }
        }
        private static Surface? Root(UIElement e) => e.Top.Surface;

        // ── 그림 ──
        /// <summary>한 장을 받아 그리고 내보내는 쪽(EGL). 없으면 아무것도 안 그린다.</summary>
        public static Func<SKCanvas?>? Begin; public static Action? End; public static Action<SKCanvas>? Overlay; public static Action? Tick; public static bool Paused; public static double FrameMs = 1000.0 / 60; private static readonly Stopwatch Clock = Stopwatch.StartNew(); private static double _due; private static bool _in;
        internal static double Frame()
        {
            if (Paused || _in) return 250; double now = Clock.Elapsed.TotalMilliseconds; bool live = CompositionTarget.Subs != null || Clocks.Any || Dirty || LayoutDirty; Tick?.Invoke(); Pads.Tick(); live |= Dirty; if (!live && !Dirty) return Pads.Busy ? 8 : 250; if (now < _due) return _due - now; _due = Math.Max(now, _due + FrameMs); if (_due < now + 1) _due = now + 1;
            double t0 = Clock.Elapsed.TotalMilliseconds, had = Speed.Map; _in = true; try { Clocks.Tick(); var subs = CompositionTarget.Subs; if (subs != null) { var e = new RenderingEventArgs(TimeSpan.FromMilliseconds(now)); foreach (EventHandler h in subs.GetInvocationList()) try { h(null, e); } catch (Exception ex) { Dispatcher.Main.Report(ex); } } } finally { _in = false; } double t1 = Clock.Elapsed.TotalMilliseconds; Layout(); double t2 = Clock.Elapsed.TotalMilliseconds; if (Dirty) { Draw(); Speed.Add(t1 - t0 - (Speed.Map - had), t2 - t1, now); } return 1;
        }
        /// <summary>지금 곧바로 한 장 내보낸다 — 오래 걸리는 일 앞에서 쪽지를 보일 때.</summary>
        public static void Flush() { Layout(); Draw(); }
        public static void Draw() { if (Begin?.Invoke() is not { } c) return; Dirty = false; double a = Clock.Elapsed.TotalMilliseconds; Paint(c); double b = Clock.Elapsed.TotalMilliseconds; End?.Invoke(); Speed.Paint += b - a; Speed.Push += Clock.Elapsed.TotalMilliseconds - b; }
        public static void Paint(SKCanvas c)
        {
            c.Clear(SKColors.Black); c.Save(); c.Scale((float)PixelScale); foreach (var s in Windows) One(s); foreach (var s in Popups) One(s); if (Tip != null && _tip != null) One(_tip); c.Restore(); Hud.Draw(c); Pads.Draw(c); Overlay?.Invoke(c);
            void One(Surface s) { if (!s.Showing) return; c.Save(); c.Translate((float)(Math.Round(s.X * PixelScale) / PixelScale), (float)(Math.Round(s.Y * PixelScale) / PixelScale)); if (s.Scale != 1) c.Scale((float)s.Scale); try { s.Root.Render(c, false); } catch (Exception ex) { Platform.Log("[그리기] " + ex); } c.Restore(); }
        }

        // ── 창 차례 ──
        internal static Window? Active; private static readonly List<Window> Modals = []; internal static bool Usable(Window w) => Modals.Count == 0 || w == Modals[^1] || w.OwnedBy(Modals[^1]) || w.Live?.Invoke() == true; internal static void Modal(Window w, bool on) { if (on) Modals.Add(w); else Modals.Remove(w); }
        internal static void Raise(Window w) { var set = Windows.Where(s => s.Window == w || s.Window!.OwnedBy(w)).ToArray(); foreach (var s in set) Windows.Remove(s); Windows.AddRange(set); Order(); } internal static void Order() { var l = Windows.OrderBy(s => s.Window!.TopmostAll ? 1 : 0).ToArray(); Windows.Clear(); Windows.AddRange(l); Dirty = true; }
        /// <summary>그 창을 딴 창 바로 위에 놓는다(SetWindowPos 대신).</summary>
        public static void RaiseWindow(Window w) => Raise(w);
        public static IReadOnlyList<Window> TopFirst => [.. Windows.Where(s => s.Showing).Reverse().Select(s => s.Window!)];
        internal static bool Activate(Window w) { if (w.Surface is not { Showing: true } || !Usable(w)) return false; if (Active == w) { return true; } var was = Active; Active = w; Raise(w); if (was != null) { if (was.Focused is { } f) f.RaiseEvent(new KeyboardFocusChangedEventArgs(f, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent }); was.NoteActive(false); } if (Active != w) return false; w.NoteActive(true); if (Active == w) (w.Focused ?? w).RaiseEvent(new KeyboardFocusChangedEventArgs(null, w.Focused ?? w) { RoutedEvent = Keyboard.GotKeyboardFocusEvent }); return true; }
        internal static void Gone(Window w) { if (Active != w) return; Active = null; w.NoteActive(false); if (Active != null) return; for (var o = w.OwnerWindow; o != null; o = o.OwnerWindow) if (o.Surface is { Showing: true } && Usable(o)) { Activate(o); return; } for (int i = Windows.Count - 1; i >= 0; i--) if (Windows[i].Showing && Windows[i].Window!.ShowActivated && Usable(Windows[i].Window!)) { Activate(Windows[i].Window!); return; } }
        internal static bool ShowFocus; internal static void SetFocus(Window w, UIElement? e) { var was = w.Focused; if (was == e) return; w.Focused = e; bool on = Active == w; if (was != null) { was.RaiseEvent(new RoutedEventArgs(FocusManager.LostFocusEvent, was)); if (on) { was.SetValue(UIElement.IsKeyboardFocusedProperty, false); was.RaiseEvent(new KeyboardFocusChangedEventArgs(was, e) { RoutedEvent = Keyboard.LostKeyboardFocusEvent }); } } if (e != null && w.Focused == e) { e.RaiseEvent(new RoutedEventArgs(FocusManager.GotFocusEvent, e)); if (on) { e.SetValue(UIElement.IsKeyboardFocusedProperty, true); e.RaiseEvent(new KeyboardFocusChangedEventArgs(was, e) { RoutedEvent = Keyboard.GotKeyboardFocusEvent }); } } Dirty = true; }

        // ── 뜬 판 ──
        internal static Popup? JustClosed; internal static UIElement? KeyTo; internal static Surface Open(Popup p) { var s = new Surface { Popup = p, Showing = true }; Popups.Add(s); s.Put(p.Child!); Layout(); Dirty = true; return s; } internal static void Close(Surface s) { Popups.Remove(s); s.Showing = false; s.Drop(); Dirty = true; Rehit(); }
        internal static void Place(Surface s)
        {
            if (s.Popup is not { } p) return; double w = s.Root.RenderSize.Width, h = s.Root.RenderSize.Height, ox = p.HorizontalOffset, oy = p.VerticalOffset; Rect t; var at = p.PlacementTarget ?? p.VisualParent; if (at?.Top.Surface is { } ts) { var a = at.PointToScreen(default); s.Scale = 1; t = p.PlacementRectangle.IsEmpty ? new(a.X, a.Y, at.RenderSize.Width * ts.Scale, at.RenderSize.Height * ts.Scale) : new(a.X + p.PlacementRectangle.X, a.Y + p.PlacementRectangle.Y, p.PlacementRectangle.Width, p.PlacementRectangle.Height); } else t = new(Mouse.X, Mouse.Y, 0, 0); double x, y;
            switch (p.Placement) { case PlacementMode.Bottom: x = t.X; y = t.Bottom; if (y + h > Height && t.Y - h >= 0) y = t.Y - h; break; case PlacementMode.Top: x = t.X; y = t.Y - h; if (y < 0) y = t.Bottom; break; case PlacementMode.Right: x = t.Right; y = t.Y; if (x + w > Width && t.X - w >= 0) x = t.X - w; break; case PlacementMode.Left: x = t.X - w; y = t.Y; if (x < 0) x = t.Right; break; case PlacementMode.Center: x = t.X + (t.Width - w) / 2; y = t.Y + (t.Height - h) / 2; break; case PlacementMode.Relative or PlacementMode.RelativePoint: x = t.X; y = t.Y; break; case PlacementMode.Absolute or PlacementMode.AbsolutePoint: x = y = 0; break; default: if (!_popAt.TryGetValue(p, out var m)) _popAt.Add(p, m = new[] { Mouse.X, Mouse.Y + (p.Placement == PlacementMode.Mouse ? 16 : 0) }); if (!ReferenceEquals(p.S, s)) { m[0] = Mouse.X; m[1] = Mouse.Y; } x = m[0]; y = m[1]; break; }
            s.X = Math.Max(0, Math.Min(x + ox, Width - w)); s.Y = Math.Max(0, Math.Min(y + oy, Height - h)); Dirty = true;
        }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Popup, double[]> _popAt = [];

        // ── 말풍선 ──
        internal static ToolTip? Tip; private static Surface? _tip; private static UIElement? _tipFor; private static DispatcherTimer? _tipWait; public static bool TipsOn = true;
        internal static void ShowTip(ToolTip t, UIElement? on) { HideTip(); if (t.Content == null) return; Tip = t; _tip = new Surface { Showing = true }; if (t is FrameworkElement f && on != null) f.LogicalParent = on; _tip.Put(t); t.Measure(new(Math.Min(Width, 560), Height)); t.Arrange(new(t.DesiredSize)); Layout(); double w = t.RenderSize.Width, h = t.RenderSize.Height; double x = Mouse.X + t.HorizontalOffset, y = Mouse.Y + t.VerticalOffset + 4; if (t.Placement != PlacementMode.Mouse && on != null) { var a = on.PointToScreen(default); switch (t.Placement) { case PlacementMode.Right: x = a.X + on.RenderSize.Width + t.HorizontalOffset; y = a.Y + t.VerticalOffset; break; case PlacementMode.Left: x = a.X - w + t.HorizontalOffset; y = a.Y + t.VerticalOffset; break; case PlacementMode.Top: x = a.X + t.HorizontalOffset; y = a.Y - h + t.VerticalOffset; break; case PlacementMode.Bottom: x = a.X + t.HorizontalOffset; y = a.Y + on.RenderSize.Height + t.VerticalOffset; break; } } if (x + w > Width) x = Math.Max(0, Mouse.X - w - 8); if (y + h > Height) y = Math.Max(0, Mouse.Y - h - 8); _tip.X = x; _tip.Y = y; Dirty = true; t.Note(true); }
        internal static void HideTip() { if (Tip is not { } t) return; Tip = null; _tip!.Drop(); t.LogicalParent = null; _tip = null; Dirty = true; t.Note(false); }
        private static void TipFor(UIElement? over) { FrameworkElement? on = null; if (_byTouch || !TipsOn) over = null; for (DependencyObject? d = over; d != null; d = (d as UIElement)?.Up) if (d is FrameworkElement { ToolTip: not null and not "" } f) { on = f; break; } if (on == _tipFor) return; _tipFor = on; HideTip(); _tipWait?.Stop(); if (on == null) return; _tipWait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, ToolTipService.GetInitialShowDelay(on))) }; _tipWait.Tick += (_, _) => { _tipWait!.Stop(); if (_tipFor != on || !on.IsVisible) return; var t = on.ToolTip as ToolTip ?? new ToolTip { Content = on.ToolTip }; on.RaiseTip(); ShowTip(t, on); }; _tipWait.Start(); }

        // ── 손 ──
        public static Point Mouse { get; private set; } = new(-9, -9); internal static UIElement? Over, Captured; private static readonly List<UIElement> In = []; private static bool _byTouch = true; public static bool ByTouch => _byTouch;
        internal static UIElement? HitAt(Point p, out Surface? on) { foreach (var l in new[] { Popups, Windows }) for (int i = l.Count - 1; i >= 0; i--) { var s = l[i]; if (!s.Showing) continue; if (s.Window is { } w && (!Usable(w) || (p.Y - s.Y) / s.Scale > w.PassBelow)) continue; var m = s.Root.LocalMatrix; if (!m.HasInverse) continue; m.Invert(); if (s.Root.Hit(m.Transform(new Point((p.X - s.X) / s.Scale, (p.Y - s.Y) / s.Scale))) is { } h) { on = s; return h; } } on = null; return null; }
        internal static UIElement? Alive(UIElement? e) { for (var u = e; u != null; u = u.Up as UIElement) if (u.IsEnabled) return u; return null; }
        internal static void Capture(UIElement? e) { var was = Captured; if (was == e) return; Captured = e; was?.RaiseEvent(new MouseEventArgs { RoutedEvent = System.Windows.Input.Mouse.LostMouseCaptureEvent, Source = was }); if (e == null) Rehit(); }
        private static bool _rehit; internal static void Rehit() { if (_rehit) return; _rehit = true; Dispatcher.Main.BeginInvoke(DispatcherPriority.Input, () => { _rehit = false; Layout(); SetOver(HitAt(Mouse, out _)); }); }
        private static void SetOver(UIElement? now) { now = Alive(now); if (Captured != null && (now == null || !now.IsDescendantOf(Captured))) now = Captured; Over = now; var chain = new List<UIElement>(); for (DependencyObject? d = now; d != null; d = (d as UIElement)?.RouteUp) if (d is UIElement u) chain.Add(u); foreach (var u in In.Where(u => !chain.Contains(u)).ToArray()) { In.Remove(u); u.SetValue(UIElement.IsMouseOverProperty, false); u.RaiseEvent(new MouseEventArgs { RoutedEvent = System.Windows.Input.Mouse.MouseLeaveEvent, Source = u }); } chain.Reverse(); foreach (var u in chain) if (!In.Contains(u)) { In.Add(u); u.SetValue(UIElement.IsMouseOverProperty, true); u.RaiseEvent(new MouseEventArgs { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent, Source = u }); } TipFor(now); }
        private static void Send(UIElement? to, RoutedEventArgs pre, RoutedEvent main) { if (to == null) return; to.RaiseEvent(pre); pre.RoutedEvent = main; to.RaiseEvent(pre); }
        public static Cursor Cursor { get { if (System.Windows.Input.Mouse.OverrideCursor is { } o) return o; for (DependencyObject? d = Over; d != null; d = (d as UIElement)?.Up) if (d is FrameworkElement f && f.HasOwn(FrameworkElement.CursorProperty) && f.Cursor is { } c) return c; return Cursors.Arrow; } }
        public static void MoveTo(Point p, bool touch = false) { _byTouch = touch; Layout(); Mouse = p; SetOver(HitAt(p, out _)); Send(Captured ?? Over, new MouseEventArgs { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseMoveEvent }, System.Windows.Input.Mouse.MouseMoveEvent); }
        private static long _lastDown; private static Point _downAt; private static int _clicks; private static MouseButton _lastButton;
        public static void Button(MouseButton b, bool down)
        {
            Layout(); var st = down ? MouseButtonState.Pressed : MouseButtonState.Released; if (b == MouseButton.Left) System.Windows.Input.Mouse.LeftButton = st; else if (b == MouseButton.Right) System.Windows.Input.Mouse.RightButton = st; else System.Windows.Input.Mouse.MiddleButton = st; if (down) { long t = Environment.TickCount64; _clicks = t - _lastDown < 450 && _lastButton == b && (Mouse - _downAt).Length < 12 ? _clicks + 1 : 1; _lastDown = t; _downAt = Mouse; _lastButton = b; HideTip(); ShowFocus = false; }
            var hit = HitAt(Mouse, out var on); if (down) { JustClosed = null; foreach (var s in Popups.ToArray().Reverse()) if (s.Popup is { StaysOpen: false } p && s != on && !Chained(on, p)) { p.IsOpen = false; JustClosed = p; } if (on?.Window is { } w && w.Activates) Activate(w); hit = HitAt(Mouse, out on); } SetOver(hit); var to = Captured ?? Over; var a = new MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, b) { ClickCount = _clicks, RoutedEvent = down ? System.Windows.Input.Mouse.PreviewMouseDownEvent : System.Windows.Input.Mouse.PreviewMouseUpEvent }; Send(to, a, down ? System.Windows.Input.Mouse.MouseDownEvent : System.Windows.Input.Mouse.MouseUpEvent); Dirty = true;
            if (!down && b == MouseButton.Right && !a.Handled) for (DependencyObject? d = to; d != null; d = (d as UIElement)?.Up) if (d is FrameworkElement { ContextMenu: { } m } f) { m.PlacementTarget = null; m.Placement = PlacementMode.MousePoint; m.IsOpen = true; break; }
            static bool Chained(Surface? on, Popup p) { for (var q = on?.Popup; q != null; q = q.Chain) if (q == p) return true; return false; }
        }
        public static void Wheel(int delta) { Layout(); SetOver(HitAt(Mouse, out _)); Send(Captured ?? Over, new MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseWheelEvent }, System.Windows.Input.Mouse.MouseWheelEvent); }

        // ── 글쇠 ──
        /// <summary>글쇠 하나. fall 이 거짓이면 창이 모르는 글쇠를 초점 옮기기 따위로 받아 주지 않는다. 누가 썼으면 참.</summary>
        public static bool KeyDown(Key k, bool repeat = false, bool fall = true)
        {
            lock (Keyboard.Down) Keyboard.Down.Add(k); Layout(); ShowFocus = true; if (Active == null) { var t = Windows.LastOrDefault(s => s.Showing && s.Window!.ShowActivated && Usable(s.Window!)); if (t != null) Activate(t.Window!); if (Active == null) return false; } var w = Active; UIElement to = KeyTo is { IsVisible: true } p ? p : w.Focused is { IsVisible: true } f ? f : w; if (KeyTo == null) foreach (var s in Popups.ToArray().Reverse()) if (k == Key.Escape && s.Popup is { StaysOpen: false } q) { q.IsOpen = false; return true; } var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w), Environment.TickCount, k) { IsRepeat = repeat, RoutedEvent = Keyboard.PreviewKeyDownEvent }; Send(to, e, Keyboard.KeyDownEvent); Dirty = true; if (e.Handled || Active != w) return true; if (!fall) return false;
            switch (k) { case Key.Tab: Tab(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); break; case Key.Enter: Find(w, b => b.IsDefault)?.DoClick(); break; case Key.Escape: Find(w, b => b.IsCancel)?.DoClick(); break; case Key.Left or Key.Right or Key.Up or Key.Down: Arrow(w, k); break; }
            return false;
        }
        public static void KeyUp(Key k) { lock (Keyboard.Down) Keyboard.Down.Remove(k); if (Active is not { } w) return; Send(KeyTo ?? w.Focused ?? w, new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w), Environment.TickCount, k) { IsDown = false, RoutedEvent = Keyboard.PreviewKeyUpEvent }, Keyboard.KeyUpEvent); }
        public static void Text(string t) { if (Active?.Focused is TextBoxBase b) b.Type(t); }
        private static Button? Find(UIElement u, Func<Button, bool> f) { if (!u.IsVisible) return null; if (u is Button b && b.IsEnabled && f(b)) return b; for (int i = 0; i < u.KidCount; i++) if (Find(u.Kid(i), f) is { } r) return r; return null; }
        private static List<UIElement> Stops(Window w) { var l = new List<UIElement>(); void W(UIElement u) { if (!u.IsVisible || !u.IsEnabled) return; if (u.Focusable && u is not Window and not ScrollViewer && (u is not Control c || c.IsTabStop)) l.Add(u); for (int i = 0; i < u.KidCount; i++) W(u.Kid(i)); } W(w); return l; }
        /// <summary>맨 위 창에서 누를 수 있는 자리들(화면 자리) — 패드의 십자 단추가 건너다닌다.</summary>
        internal static bool HasMenu => KeyTo == null && Popups.Any(s => s.Showing && s.Popup is { StaysOpen: false });
        internal static List<Rect> Spots()
        {
            Layout(); var l = new List<Rect>(); var on = Popups.LastOrDefault(s => s.Showing && s.Popup is { StaysOpen: false }) ?? (Active?.Surface); if (on != null) W(on.Root, on); foreach (var s in Windows) if (s.Showing && s != on && s.Window!.OwnedBy(on?.Window!) && Usable(s.Window!)) W(s.Root, s); return l;
            void W(UIElement u, Surface s) { if (!u.IsVisible || !u.IsEnabled || !u.IsHitTestVisible) return; if (u is ButtonBase or TextBoxBase or ListBoxItem or ComboBox or Slider || u is not Window && (u.Listens(UIElement.MouseLeftButtonUpEvent) || u.Listens(UIElement.MouseLeftButtonDownEvent)) && u.RenderSize.Width < 420) { var m = u.ToTop; var b = m.Bounds(new(u.RenderSize)); var r = new Rect(s.X + b.X * s.Scale, s.Y + b.Y * s.Scale, b.Width * s.Scale, b.Height * s.Scale); var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); if (r.Width > 3 && r.Height > 3 && c.X >= 0 && c.Y >= 0 && c.X < Width && c.Y < Height && HitAt(c, out _) is { } h && (h == u || h.IsDescendantOf(u))) l.Add(r); if (u is ButtonBase or TextBoxBase or ComboBox or Slider) return; } for (int i = 0; i < u.KidCount; i++) if (u.Kid(i) is { } k) W(k, s); }
        }
        internal static void Tab(bool back) { if (Active is not { } w) return; var l = Stops(w); if (l.Count == 0) return; int i = w.Focused == null ? -1 : l.IndexOf(w.Focused); i = i < 0 ? back ? l.Count - 1 : 0 : (i + (back ? l.Count - 1 : 1)) % l.Count; l[i].Focus(); (l[i] as FrameworkElement)?.BringIntoView(); }
        private static void Arrow(Window w, Key k) { var l = Stops(w); if (l.Count == 0) return; if (w.Focused == null || !l.Contains(w.Focused)) { l[0].Focus(); (l[0] as FrameworkElement)?.BringIntoView(); return; } Rect B(UIElement u) { var m = u.ToTop; return m.Bounds(new(u.RenderSize)); } var a = B(w.Focused); UIElement? best = null; double low = double.MaxValue; foreach (var u in l) { if (u == w.Focused) continue; var b = B(u); double dx = b.X + b.Width / 2 - a.X - a.Width / 2, dy = b.Y + b.Height / 2 - a.Y - a.Height / 2, along = k == Key.Left ? -dx : k == Key.Right ? dx : k == Key.Up ? -dy : dy, side = k is Key.Left or Key.Right ? Gap(a.Y, a.Bottom, b.Y, b.Bottom) : Gap(a.X, a.Right, b.X, b.Right); if (along <= 2) continue; double s = along + side * 4; if (s < low) { low = s; best = u; } } static double Gap(double a, double b, double c, double d) => Math.Max(0, Math.Max(c - b, a - d)); if (best == null) return; best.Focus(); (best as FrameworkElement)?.BringIntoView(); }

        // ── 터치 ──
        private enum T { None, Wait, Press, Pan, Wheel, Pinch, Dead } private static T _t; private static Point _t0, _tl, _t2; private static ScrollViewer? _pan; private static DispatcherTimer? _hold; private static double _pinch, _acc; private static long _t0ms; private static bool _two; private static Vector _v; private static long _vt;
        private static bool HasWheel(UIElement? u, out Window? w) { bool has = false; w = null; for (DependencyObject? d = u; d != null; d = (d as UIElement)?.Up) if (d is UIElement e) { if (e.Listens(System.Windows.Input.Mouse.MouseWheelEvent) || e.Listens(System.Windows.Input.Mouse.PreviewMouseWheelEvent)) has = true; w = e as Window ?? w; if (e is Window) break; } return has; }
        public static void TouchDown(Point p)
        {
            StopFling(); _two = false; _t0 = _tl = p; _t0ms = Environment.TickCount64; MoveTo(p, true); _pan = null; bool bar = false, wheel = false; bool right = false; for (DependencyObject? d = Over; d != null; d = (d as UIElement)?.Up) { if (d is RangeBase or GridSplitter) bar = true; if (d is ScrollViewer s && _pan == null && !bar) { if (s.OnBar(s.PointFromScreen(p))) bar = true; else if (s.CanPan) _pan = s; } if (d is UIElement u && (u.Listens(UIElement.MouseRightButtonUpEvent) || u.Listens(UIElement.MouseRightButtonDownEvent) || d is FrameworkElement { ContextMenu: not null })) right = true; if (d is Window) break; }
            if (_pan == null && HasWheel(Over, out var w) && w != Application.Current?.MainWindow) wheel = true; bool main = Over != null && Window.GetWindow(Over) == Application.Current?.MainWindow; if (!bar && (_pan != null || wheel)) _t = T.Wait; else { _t = T.Press; Button(MouseButton.Left, true); } _acc = 0; _v = default; if (right && !main) { _hold ??= Hold(); _hold.Stop(); _hold.Start(); }
        }
        private static DispatcherTimer Hold() { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) }; t.Tick += (_, _) => { t.Stop(); if (_t is not (T.Wait or T.Press)) return; if (_t == T.Press) { if (Captured != null && Captured is not ButtonBase) return; Capture(null); System.Windows.Input.Mouse.LeftButton = MouseButtonState.Released; } _t = T.Dead; Platform.Host.Buzz(); Button(MouseButton.Right, true); Button(MouseButton.Right, false); }; return t; }
        public static void TouchMove(Point p)
        {
            var d = p - _tl; if (_t == T.Dead || _t == T.None) return; if ((p - _t0).Length > 10) _hold?.Stop(); if (_t == T.Wait && (p - _t0).Length > 10) { _t = _pan != null ? T.Pan : T.Wheel; } if (_t == T.Pan) { _pan!.Pan(new(d.X / PanScale, d.Y / PanScale)); long now = Stopwatch.GetTimestamp(); double dt = (now - _vt) / (double)Stopwatch.Frequency; if (dt > 0) { var v = new Vector(d.X / dt, d.Y / dt); _v = dt > .1 ? v : new(_v.X * .6 + v.X * .4, _v.Y * .6 + v.Y * .4); } _vt = now; _tl = p; } else if (_t == T.Wheel) { _acc += d.Y; _tl = p; while (Math.Abs(_acc) >= 22) { int s = Math.Sign(_acc); _acc -= s * 22; Wheel(s * 120); } } else if (_t == T.Press) { _tl = p; MoveTo(p, true); }
        }
        private static double PanScale => _pan?.Top.Surface?.Scale ?? 1;
        public static void TouchUp(Point p) { _hold?.Stop(); var t = _t; _t = T.None; if (_two) { _two = false; return; } if (t == T.Wait) { Button(MouseButton.Left, true); Button(MouseButton.Left, false); } else if (t == T.Press) Button(MouseButton.Left, false); else if (t == T.Pan && (Stopwatch.GetTimestamp() - _vt) / (double)Stopwatch.Frequency < .06 && _v.Length > 200) Fling(); }
        private static DispatcherTimer? _fling; private static void StopFling() => _fling?.Stop(); private static void Fling() { var s = _pan!; var v = _v; long at = Stopwatch.GetTimestamp(); _fling?.Stop(); _fling = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) }; var f = _fling; f.Tick += (_, _) => { long n = Stopwatch.GetTimestamp(); double dt = (n - at) / (double)Stopwatch.Frequency; at = n; double k = Math.Exp(-3.2 * dt); s.Pan(new(v.X * dt, v.Y * dt)); v = new(v.X * k, v.Y * k); if (v.Length < 30 || !s.IsVisible) f.Stop(); }; f.Start(); }
        /// <summary>두 손가락 — 톡 치면 오른쪽 단추, 벌리고 오므리면 굴림대(확대·축소)다.</summary>
        public static void Touch2Down(Point a, Point b) { _hold?.Stop(); if (_t == T.Press) { Capture(null); System.Windows.Input.Mouse.LeftButton = MouseButtonState.Released; } _two = true; _t = T.Pinch; _pinch = (a - b).Length; _t2 = a; _t0ms = Environment.TickCount64; _acc = 0; } public static void Touch2Move(Point a, Point b) { if (_t != T.Pinch) return; double n = (a - b).Length; _acc += n - _pinch; _pinch = n; while (Math.Abs(_acc) >= 40) { int s = Math.Sign(_acc); _acc -= s * 40; _t0ms = 0; Wheel(s * 120); } } public static void Touch2Up() { if (_t != T.Pinch) return; _t = T.Dead; if (Environment.TickCount64 - _t0ms < 350) { Button(MouseButton.Right, true); Button(MouseButton.Right, false); } }
        public static void TouchCancel() { _hold?.Stop(); if (_t == T.Press) { Capture(null); System.Windows.Input.Mouse.LeftButton = MouseButtonState.Released; } _t = T.None; }
    }

    public interface IMedia : IDisposable { int Width { get; } int Height { get; } TimeSpan Position { get; set; } TimeSpan Duration { get; } double Volume { get; set; } Action? Opened { get; set; } Action? Ended { get; set; } Action<Exception>? Failed { get; set; } Action? Frame { get; set; } void Play(); void Pause(); void Stop(); SKImage? Current(); }
    /// <summary>기기에 맡기는 일들.</summary>
    public interface IHost { void Log(string s); IMedia OpenMedia(Uri u, bool video); void EditText(string now, bool lines, bool secret, int max, Action<string?> done); void PlaySound(byte[]? wav); void SetClipboard(string s); string? GetClipboard(); void OpenUrl(string u); void Buzz(); void Quit(); void PickFile(string title, string filter, bool save, string? name, Action<string?> done); void SaveDone(string path); }
    public class NoHost : IHost
    {
        public virtual void Log(string s) => Console.Error.WriteLine(s); public virtual IMedia OpenMedia(Uri u, bool video) => new Silent(); public virtual void EditText(string now, bool lines, bool secret, int max, Action<string?> done) => done(null); private string? _c; public virtual void PlaySound(byte[]? wav) { } public virtual void SetClipboard(string s) => _c = s; public virtual string? GetClipboard() => _c; public virtual void OpenUrl(string u) => Log("열기: " + u); public virtual void Buzz() { } public virtual void Quit() { } public virtual void PickFile(string title, string filter, bool save, string? name, Action<string?> done) => done(null); public virtual void SaveDone(string path) { }
        private sealed class Silent : IMedia { private Timer? _t; public int Width => 0; public int Height => 0; public TimeSpan Position { get; set; } public TimeSpan Duration => TimeSpan.FromSeconds(1); public double Volume { get; set; } public Action? Opened { get; set; } public Action? Ended { get; set; } public Action<Exception>? Failed { get; set; } public Action? Frame { get; set; } public void Play() { _t = new(_ => Ended?.Invoke(), null, 1000, -1); } public void Pause() { } public void Stop() => _t?.Dispose(); public SKImage? Current() => null; public void Dispose() => _t?.Dispose(); }
    }
    public static class Platform
    {
        public static IHost Host = new NoHost(); public static void Log(string s) => Host.Log(s);
        /// <summary>실행 파일에 담긴 자원(pack://) — 이름의 마지막 토막으로 찾는다.</summary>
        public static byte[] ReadResource(string pack) { int i = pack.IndexOf(";component/", StringComparison.Ordinal); string path = i >= 0 ? pack[(i + 11)..] : pack[(pack.IndexOf(",,,/", StringComparison.Ordinal) + 4)..]; path = Uri.UnescapeDataString(path); foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { if (a.IsDynamic) continue; using var s = a.GetManifestResourceStream("res/" + path); if (s == null) continue; var b = new byte[s.Length]; s.ReadExactly(b); return b; } throw new IOException("자원을 못 찾았습니다: " + path); }
        public static void AddFont(string name, byte[] data, bool fallback = false) { System.Windows.Media.Fonts.AddFile(name, data); if (fallback) System.Windows.Media.Fonts.AddFallback(data); }
        public static void Attach() { foreach (var f in new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.MyDocuments }) Environment.GetFolderPath(f, Environment.SpecialFolderOption.Create); Dispatcher.Main ??= Dispatcher.CurrentDispatcher; if (!UriParser.IsKnownScheme("pack")) UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1); }
        /// <summary>기기의 파일 고르기를 띄우고 답이 올 때까지 게임을 돌리며 기다린다.</summary>
        internal static string? Pick(string t, string f, bool save, string? name) { string? r = null; var fr = new DispatcherFrame(); var d = Dispatcher.CurrentDispatcher; Host.PickFile(t, f, save, name, s => d.BeginInvoke(() => { r = s; fr.Continue = false; })); Dispatcher.PushFrame(fr); return r; }
    }
}
