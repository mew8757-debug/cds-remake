using System.Diagnostics; using System.Windows; using System.Windows.Controls; using System.Windows.Controls.Primitives; using System.Windows.Input; using SkiaSharp;
namespace CdsDroid
{
    public enum Pad { A, B, X, Y, L1, R1, L2, R2, Select, Start, L3, R3, Up, Down, Left, Right }

    /// <summary>
    /// 패드 — 진짜 패드도 화면 속 가상 패드도 다 여기로 모인다. 부르는 쪽은 늘 게임 실(스레드)이다.
    /// 왼 막대는 커서(바다에서는 뱃머리), 십자 단추는 차림표 고르기, A 는 결정, B 는 취소다.
    /// </summary>
    public static class Pads
    {
        // ── 게임이 걸어 주는 것 ──
        /// <summary>바다·뭍을 다니는 중인지.</summary>
        public static Func<bool>? AtSea;
        /// <summary>뱃머리를 그 쪽(16방위, 북 0 에서 서쪽으로)으로 세운다.</summary>
        public static Action<int>? Steer;
        public static Action? Anchor, Command;
        /// <summary>글쇠를 받아야 할 창을 앞세운다 — 패드를 누를 때마다 먼저 부른다.</summary>
        public static Action? Front;
        /// <summary>바다에서 보는 크기를 바꾼다(+1 당김).</summary>
        public static Action<int>? Zoom;
        /// <summary>설정이 바뀌었다 — 적어 두라는 뜻.</summary>
        public static Action? Changed;

        // ── 처지 ──
        /// <summary>커서를 보일지 — 막대나 십자로 옮긴 뒤부터 손가락이 닿을 때까지.</summary>
        public static bool Pointer { get; private set; }
        internal static bool Busy => _lx != 0 || _ly != 0 || _rx != 0 || _ry != 0 || _rep != null || Hud.Busy;
        private static double _lx, _ly, _rx, _ry, _wheel; private static long _last; private static int _way = -1; private static readonly HashSet<Pad> Down = [];
        private static Pad? _rep; private static double _repDue; private static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

        /// <summary>막대. -1~1, 아래가 +.</summary>
        public static void Stick(bool left, double x, double y)
        {
            double r = Math.Sqrt(x * x + y * y); if (r < .18) x = y = 0; else { double k = Math.Min(1, (r - .18) / .8) / r; x *= k; y *= k; }
            if (left) { _lx = x; _ly = y; } else { _rx = x; _ry = y; } if (x != 0 || y != 0) Screen.Dirty = true;
        }
        /// <summary>패드가 뽑혔거나 앱이 뒤로 갔다 — 눌린 채로 남지 않게 다 뗀다.</summary>
        public static void Clear() { _lx = _ly = _rx = _ry = 0; _way = -1; _rep = null; foreach (var p in Down.ToArray()) Press(p, false); Hud.Clear(); }

        public static void Press(Pad p, bool down)
        {
            if (down ? !Down.Add(p) : !Down.Remove(p)) return; Screen.Dirty = true;
            if (Hud.MenuOpen) { if (down) Hud.MenuPad(p); if (p is Pad.Up or Pad.Down or Pad.Left or Pad.Right) Repeat(p, down); return; }
            bool sea = Sea; if (down && !sea && !Screen.HasMenu) Front?.Invoke();
            switch (p)
            {
                case Pad.Up or Pad.Down or Pad.Left or Pad.Right: if (down) Way(p); Repeat(p, down); break;
                case Pad.A:
                    if (sea && _downClick == false) { if (down) Anchor?.Invoke(); break; }
                    if (!Pointer && down) { if (!Key(System.Windows.Input.Key.Enter)) { Middle(); ShowPointer(); } break; }
                    if (down) { _downClick = true; ShowPointer(); Screen.MoveTo(Screen.Mouse); Screen.Button(MouseButton.Left, true); } else if (_downClick) { _downClick = false; Screen.Button(MouseButton.Left, false); } break;
                case Pad.B: if (down) { if (sea) Command?.Invoke(); else Key(System.Windows.Input.Key.Escape, true); } break;
                case Pad.X: if (down) { if (sea) Command?.Invoke(); else { if (!Pointer) Middle(); Screen.Button(MouseButton.Right, true); Screen.Button(MouseButton.Right, false); } } break;
                case Pad.Y: if (down) Key(System.Windows.Input.Key.R); break;
                case Pad.L1: if (down) { if (sea) Zoom?.Invoke(-1); else Screen.Tab(true); } break;
                case Pad.R1: if (down) { if (sea) Zoom?.Invoke(1); else Screen.Tab(false); } break;
                case Pad.L2: if (down) { if (sea) Key(System.Windows.Input.Key.D); else Key(System.Windows.Input.Key.PageUp); } break;
                case Pad.R2: if (down) { if (sea) Key(System.Windows.Input.Key.G); else Key(System.Windows.Input.Key.PageDown); } break;
                case Pad.L3: if (down) Key(System.Windows.Input.Key.Enter); break;
                case Pad.R3: if (down) Key(System.Windows.Input.Key.Space); break;
                case Pad.Select or Pad.Start: if (down) Hud.OpenMenu(); break;
            }
        }
        private static void Middle() { if (Screen.Active is { Surface: { } f }) Screen.MoveTo(new(f.Box.X + f.Box.Width / 2, f.Box.Y + f.Box.Height * .12)); }
        private static bool _downClick; private static Window? _on;
        private static bool Sea => AtSea?.Invoke() == true;
        private static void Repeat(Pad p, bool down) { if (down) { _rep = p; _repDue = Now + 380; } else if (_rep == p) _rep = null; }
        internal static bool Key(Key k, bool fall = true) { System.Windows.Threading.Dispatcher.Main.BeginInvoke(() => Screen.KeyUp(k)); return Screen.KeyDown(k, false, fall); }
        private static void ShowPointer() { if (Pointer) return; Pointer = true; Screen.Dirty = true; }
        internal static void Touched() { if (Pointer) { Pointer = false; Screen.Dirty = true; } }

        /// <summary>십자 단추 — 게임이 그 글쇠를 알면 맡기고(차림표), 모르면 커서를 그 쪽의 누를 자리로 옮긴다.</summary>
        private static void Way(Pad p)
        {
            var k = p switch { Pad.Up => System.Windows.Input.Key.Up, Pad.Down => System.Windows.Input.Key.Down, Pad.Left => System.Windows.Input.Key.Left, _ => System.Windows.Input.Key.Right };
            // 내려온 차림표(☰ 따위)는 글쇠를 모른다 — 커서로 줄을 옮긴다
            if (Screen.HasMenu || Screen.Active?.Focused is TextBoxBase && p is Pad.Up or Pad.Down) { Jump(p); return; }
            if (Key(k, false)) { if (Pointer) { Pointer = false; Screen.Dirty = true; } return; }
            Jump(p);
        }
        /// <summary>커서를 그 쪽에서 가장 가까운 누를 자리로.</summary>
        private static void Jump(Pad p)
        {
            ShowPointer(); var a = Screen.Mouse; Point? best = null; double low = double.MaxValue;
            foreach (var r in Screen.Spots()) { var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); double dx = c.X - a.X, dy = c.Y - a.Y, along = p switch { Pad.Left => -dx, Pad.Right => dx, Pad.Up => -dy, _ => dy }, side = Math.Abs(p is Pad.Left or Pad.Right ? dy : dx); if (along < 4) continue; double s = along + side * 2.2; if (s < low) { low = s; best = c; } }
            if (best is { } b) Screen.MoveTo(b);
        }

        /// <summary>한 장마다 — 막대로 커서를 밀고, 되풀이를 낸다.</summary>
        internal static void Tick()
        {
            long n = Stopwatch.GetTimestamp(); double dt = Math.Min(.05, (n - _last) / (double)Stopwatch.Frequency); _last = n; Hud.Tick(); if (Screen.Active != _on) { _on = Screen.Active; if (Pointer && _lx == 0 && _ly == 0 && !_downClick) { Pointer = false; Screen.Dirty = true; } }
            if (_rep is { } r && Now >= _repDue) { _repDue = Now + 95; if (Hud.MenuOpen) Hud.MenuPad(r); else Way(r); }
            if (Hud.MenuOpen) return;
            if (_lx != 0 || _ly != 0)
            {
                if (Sea)
                {
                    // 화면 위(북)가 0, 서쪽으로 돈다
                    int way = (int)Math.Round(Math.Atan2(-_lx, -_ly) / (Math.PI / 8)); way = (way % 16 + 16) % 16; if (way != _way) { _way = way; Steer?.Invoke(way); } if (Pointer) { Pointer = false; Screen.Dirty = true; }
                }
                else
                {
                    _way = -1; ShowPointer(); double m = Math.Sqrt(_lx * _lx + _ly * _ly), v = Screen.Height * (1.05 * m * m + .12) * dt * Speed; var a = Screen.Mouse; Screen.MoveTo(new(Math.Clamp(a.X + _lx / m * v, 0, Screen.Width - 1), Math.Clamp(a.Y + _ly / m * v, 0, Screen.Height - 1))); Screen.Dirty = true;
                }
            }
            else _way = -1;
            if (_ry != 0) { _wheel -= _ry * dt * 1500; while (Math.Abs(_wheel) >= 120) { int s = Math.Sign(_wheel); _wheel -= s * 120; if (Sea) Zoom?.Invoke(s); else Screen.Wheel(s * 120); } Screen.Dirty = true; } else _wheel = 0;
        }
        public static double Speed = 1;

        // ── 커서 ──
        internal static void Draw(SKCanvas c)
        {
            if (!Pointer) return; float s = (float)Math.Max(1, Math.Min(Screen.PixelWidth, Screen.PixelHeight) / 520.0), x = (float)(Screen.Mouse.X * Screen.PixelScale), y = (float)(Screen.Mouse.Y * Screen.PixelScale);
            using var p = new SKPath(); foreach (var (i, q) in new[] { (0f, 0f), (0f, 21f), (5f, 16.5f), (8.3f, 24f), (12.3f, 22.3f), (9f, 15f), (15.5f, 14.7f) }.Index()) if (i == 0) p.MoveTo(x + q.Item1 * s, y + q.Item2 * s); else p.LineTo(x + q.Item1 * s, y + q.Item2 * s); p.Close();
            using var line = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.6f * s, StrokeJoin = SKStrokeJoin.Round, Color = new(0x2A, 0x12, 0x10) }; using var fill = new SKPaint { IsAntialias = true, Color = new(0xFF, 0xF3, 0xD0) }; c.DrawPath(p, line); c.DrawPath(p, fill);
        }
    }

    /// <summary>화면에 덧그리는 것 — 가상 패드와 빠른 메뉴. 자리는 모두 진짜 화소다.</summary>
    public static class Hud
    {
        // ── 설정 ──
        /// <summary>가상 패드: 0 저절로(진짜 패드가 없을 때만) · 1 늘 · 2 끔.</summary>
        public static int Mode; public static bool HasPad { get => _has; set { if (_has == value) return; _has = value; Clear(); Screen.Dirty = true; } } private static bool _has;
        public static double Size = 1, Alpha = .55; public static bool Shown => !_hide && Wanted; private static bool Wanted => Mode == 1 || Mode == 0 && !_has; private static bool _hide;
        /// <summary>가장자리에서 못 쓰는 너비(카메라 구멍).</summary>
        public static int InsetLeft, InsetRight;
        /// <summary>빠른 메뉴에 덧붙이는 줄(기기 쪽 일).</summary>
        public static readonly List<(string Name, Action Run)> Extra = [];
        private static SKTypeface? _face; public static void Font(byte[] data) { _face = SKTypeface.FromData(SKData.CreateCopy(data)); }

        // ── 가상 패드 ──
        private readonly record struct Key(Pad? P, SKPoint C, float R, string T);
        private static readonly List<Key> Keys = []; private static SKPoint _stick; private static float _stickR, _u; private static (int W, int H, double S, int L, int R) _for;
        private static readonly Dictionary<int, Pad> Held = []; private static int _stickId = -1; private static SKPoint _knob; private static int _menuId = -1;
        internal static bool Busy => _stickId >= 0 || Held.Count > 0;
        private static void Build()
        {
            var k = (Screen.PixelWidth, Screen.PixelHeight, Size, InsetLeft, InsetRight); if (_for == k) return; _for = k; Keys.Clear(); float w = Screen.PixelWidth, h = Screen.PixelHeight; _u = (float)(Math.Min(h, w * 9 / 16) / 100 * Size); float u = _u, l = InsetLeft, r = w - InsetRight;
            _stickR = 14 * u; _stick = new(l + 19 * u, h - 21 * u); float cx = r - 19 * u, cy = h - 21 * u, g = 10.2f * u, b = 5.9f * u;
            Keys.Add(new(Pad.A, new(cx, cy + g), b, "A")); Keys.Add(new(Pad.B, new(cx + g, cy), b, "B")); Keys.Add(new(Pad.X, new(cx - g, cy), b, "X")); Keys.Add(new(Pad.Y, new(cx, cy - g), b, "Y"));
            float dx = l + 15 * u, dy = h - 55 * u, d = 7.2f * u, q = 4.7f * u; Keys.Add(new(Pad.Up, new(dx, dy - d), q, "▲")); Keys.Add(new(Pad.Down, new(dx, dy + d), q, "▼")); Keys.Add(new(Pad.Left, new(dx - d, dy), q, "◀")); Keys.Add(new(Pad.Right, new(dx + d, dy), q, "▶"));
            Keys.Add(new(Pad.L1, new(r - 26 * u, h - 49 * u), q, "L")); Keys.Add(new(Pad.R1, new(r - 11 * u, h - 49 * u), q, "R"));
        }
        /// <summary>작은 메뉴 단추 — 늘 떠 있다(가상 패드를 껐어도 다시 켤 길).</summary>
        private static Key MenuKey { get { float u = Math.Min(Screen.PixelHeight, Screen.PixelWidth * 9 / 16) / 100f; return new(Pad.Start, new(Screen.PixelWidth - InsetRight - 8 * u, 18 * u), 4.6f * u, "≡"); } }
        /// <summary>한 번에 숨기고 꺼내는 단추 — 창이 패드 밑에 깔렸을 때.</summary>
        private static Key HideKey { get { var m = MenuKey; return new(null, new(m.C.X - m.R * 2.7f, m.C.Y), m.R, "+"); } }
        internal static void Clear() { Held.Clear(); if (_stickId >= 0) { _stickId = -1; Pads.Stick(true, 0, 0); } _menuId = -1; }
        internal static void Tick() { }

        private static bool Down(int id, float x, float y)
        {
            if (MenuOpen) { _menuId = id; _menuAt = _menuFrom = new(x, y); _moved = false; return true; }
            static float D(SKPoint a, float x, float y) => (float)Math.Sqrt((a.X - x) * (a.X - x) + (a.Y - y) * (a.Y - y)); var m = MenuKey; if (D(m.C, x, y) < m.R * 1.35f) { Platform.Host.Buzz(); OpenMenu(); return true; } m = HideKey; if (Wanted && D(m.C, x, y) < m.R * 1.3f) { Platform.Host.Buzz(); Clear(); _hide = !_hide; Screen.Dirty = true; return true; }
            if (!Shown) return false; Build(); if (_stickId < 0 && D(_stick, x, y) < _stickR * 1.25f) { _stickId = id; Move(id, x, y); return true; }
            Key? best = null; float low = float.MaxValue; foreach (var k in Keys) { float d = D(k.C, x, y); if (d < k.R * 1.3f && d < low) { low = d; best = k; } } if (best == null)
            {
                // 단추 사이 빈틈 — 뒤의 바다까지 새면 그 창이 글쇠를 가져가 십자 단추가 멎는다. 십자는 가까운 쪽으로 치고, 한가운데와 ABXY 사이는 삼킨다
                SKPoint Mid(Pad a, Pad b) { var m = Keys.First(k => k.P == a).C; var n = Keys.First(k => k.P == b).C; return new((m.X + n.X) / 2, (m.Y + n.Y) / 2); }
                var cross = Mid(Pad.Left, Pad.Right); float from = D(cross, x, y); if (from < 11.9f * _u) { if (from < 2.4f * _u) return true; foreach (var k in Keys) if (k.P >= Pad.Up) { float d = D(k.C, x, y); if (d < low) { low = d; best = k; } } } else if (D(Mid(Pad.X, Pad.B), x, y) < 10.2f * _u) return true;
            }
            if (best is not { P: { } p }) return false; if (Held.Remove(id, out var left)) Pads.Press(left, false); if (Held.ContainsValue(p)) return true; Held[id] = p; Platform.Host.Buzz(); Pads.Press(p, true); return true;
        }
        private static bool Move(int id, float x, float y)
        {
            if (id == _menuId) { MenuDrag(x, y); return true; } if (id == _stickId) { float dx = (x - _stick.X) / (_stickR * .8f), dy = (y - _stick.Y) / (_stickR * .8f), r = (float)Math.Sqrt(dx * dx + dy * dy); if (r > 1) { dx /= r; dy /= r; } _knob = new(dx, dy); Pads.Stick(true, dx, dy); Screen.Dirty = true; return true; }
            if (!Held.TryGetValue(id, out var p)) return false;
            // 십자 단추는 손가락을 미끄러뜨려 옮길 수 있다
            if (p >= Pad.Up) foreach (var k in Keys) if (k.P is { } q && q >= Pad.Up && q != p && Math.Abs(k.C.X - x) < k.R && Math.Abs(k.C.Y - y) < k.R) { Held[id] = q; Pads.Press(p, false); Pads.Press(q, true); break; }
            return true;
        }
        private static bool Up(int id, float x, float y) { if (id == _menuId) { _menuId = -1; if (!_moved) MenuTap(x, y); return true; } if (id == _stickId) { _stickId = -1; Pads.Stick(true, 0, 0); Screen.Dirty = true; return true; } if (Held.Remove(id, out var p)) { Pads.Press(p, false); return true; } return MenuOpen; }

        // ── 손가락 나누기 ── 패드에 닿은 것은 패드로, 나머지는 게임으로
        private static readonly List<(int Id, Point P)> Fingers = [];
        private static Point L(float x, float y) => new(x / Screen.PixelScale, y / Screen.PixelScale);
        public static void TouchDown(int id, float x, float y) { if (Down(id, x, y)) return; Pads.Touched(); Fingers.Add((id, L(x, y))); if (Fingers.Count == 1) Screen.TouchDown(Fingers[0].P); else if (Fingers.Count == 2) Screen.Touch2Down(Fingers[0].P, Fingers[1].P); }
        public static void TouchMove(int id, float x, float y) { if (Move(id, x, y)) return; int i = Fingers.FindIndex(f => f.Id == id); if (i < 0) return; Fingers[i] = (id, L(x, y)); if (Fingers.Count == 1) Screen.TouchMove(Fingers[0].P); else if (Fingers.Count == 2) Screen.Touch2Move(Fingers[0].P, Fingers[1].P); }
        public static void TouchUp(int id, float x, float y) { bool pad = Up(id, x, y); int i = Fingers.FindIndex(f => f.Id == id); if (i < 0) return; if (!pad) Fingers[i] = (id, L(x, y)); if (Fingers.Count >= 2) Screen.Touch2Up(); else Screen.TouchUp(Fingers[i].P); Fingers.RemoveAt(i); }
        private static readonly List<(int Kind, int Id, float X, float Y)> Queue = []; private static bool _posted;
        /// <summary>
        /// 손가락 하나의 소식(0 닿음 · 1 움직임 · 2 뗌 · 3 그만)을 줄에 세운다. 어느 실에서 불러도 된다.
        /// 한 번에 <b>하나씩만</b> 꺼낸다 — 닿음이 창 끌기나 대화 상자를 열면 그 안에서 고리가 도는데,
        /// 묶어서 꺼내면 같은 묶음의 뗌이 바깥에 갇혀 쪽지가 손에 붙거나 단추가 눌린 채로 남는다.
        /// </summary>
        public static void Feed(int kind, int id, float x, float y, Action<Action> post)
        {
            lock (Queue) { if (kind == 1) for (int i = Queue.Count - 1; i >= 0 && Queue[i].Kind == 1; i--) if (Queue[i].Id == id) { Queue[i] = (kind, id, x, y); return; } Queue.Add((kind, id, x, y)); if (_posted) return; _posted = true; }
            post(Next);
            void Next()
            {
                (int Kind, int Id, float X, float Y) v; bool more; lock (Queue) { if (Queue.Count == 0) { _posted = false; return; } v = Queue[0]; Queue.RemoveAt(0); _posted = more = Queue.Count > 0; }
                if (more) post(Next); switch (v.Kind) { case 0: TouchDown(v.Id, v.X, v.Y); break; case 1: TouchMove(v.Id, v.X, v.Y); break; case 2: TouchUp(v.Id, v.X, v.Y); break; default: TouchCancel(); break; }
            }
        }
        public static void TouchCancel() { Pads.Clear(); Fingers.Clear(); Screen.TouchCancel(); }

        // ── 빠른 메뉴 ──
        internal static bool MenuOpen { get; private set; } private static int _pick; private static SKPoint _menuAt, _menuFrom; private static bool _moved; private static float _scroll; private static readonly List<(SKRect R, int I)> Cells = []; private static float _most;
        private readonly record struct Item(string Name, string? Value, Action<int> Run, bool Stay);
        private static List<Item> _items = [];
        public static void OpenMenu() { if (MenuOpen) { Close(); return; } Clear(); Screen.TouchCancel(); _pick = 0; _scroll = 0; MenuOpen = true; Fill(); Screen.Dirty = true; }
        public static void Close() { MenuOpen = false; Screen.Dirty = true; }
        private static void Fill()
        {
            Item K(string n, System.Windows.Input.Key k) => new(n, null, _ => Pads.Key(k), false); double Step(double v, int d, double by, double lo, double hi) => Math.Round(d == 0 ? v + by > hi + .001 ? lo : v + by : Math.Clamp(v + d * by, lo, hi), 2);
            _items =
            [
                K("저장", System.Windows.Input.Key.V), K("발견물 지도", System.Windows.Input.Key.D), K("실시간 지도", System.Windows.Input.Key.G), K("네비게이션", System.Windows.Input.Key.R),
                K("소지품", System.Windows.Input.Key.I), K("힌트", System.Windows.Input.Key.H), K("인물", System.Windows.Input.Key.X), K("주인공", System.Windows.Input.Key.C),
                K("후원자", System.Windows.Input.Key.P), K("교역품", System.Windows.Input.Key.T), K("계약", System.Windows.Input.Key.Q), K("모드 설정", System.Windows.Input.Key.M),
                new("가상 패드", Mode switch { 0 => "자동", 1 => "항상", _ => "끔" }, d => { Mode = (Mode + (d < 0 ? 2 : 1)) % 3; Set(); }, true),
                new("패드 크기", $"{Size * 100:0}%", d => { Size = Step(Size, d, .1, .7, 1.4); Set(); }, true),
                new("패드 진하기", $"{Alpha * 100:0}%", d => { Alpha = Step(Alpha, d, .1, .25, .95); Set(); }, true),
                new("화면 배율", $"{48000 / Screen.WantHeight:0}%", d => { double z = Step(480 / Screen.WantHeight, d, .1, .6, 1.3); Screen.WantHeight = 480 / z; Set(); }, true),
                new("지도 화질", GlHost.Level switch { 0 => "자동", 1 => "곱게", _ => "빠르게" }, d => { GlHost.Level = (GlHost.Level + (d < 0 ? 2 : 1)) % 3; GlHost.Ease = 1; Set(); }, true),
                new("속도 표시", Speed.Show ? "켬" : "끔", _ => { Speed.Show = !Speed.Show; Set(); }, true),
                new("커서 빠르기", $"{Pads.Speed * 100:0}%", d => { Pads.Speed = Step(Pads.Speed, d, .2, .4, 2); Set(); }, true),
            ];
            foreach (var (n, run) in Extra) _items.Add(new(n, null, _ => run(), false));
        }
        private static void Set() { Pads.Changed?.Invoke(); Fill(); Screen.Dirty = true; }
        private const int Cols = 4;
        internal static void MenuPad(Pad p)
        {
            int n = _items.Count; Screen.Dirty = true;
            switch (p)
            {
                case Pad.B or Pad.Start or Pad.Select: Close(); break; case Pad.A: Run(_pick, 0); break; case Pad.L1: if (_items[_pick].Stay) Run(_pick, -1); break; case Pad.R1: if (_items[_pick].Stay) Run(_pick, 1); break;
                case Pad.Left: _pick = (_pick + n - 1) % n; break; case Pad.Right: _pick = (_pick + 1) % n; break; case Pad.Up: _pick = _pick >= Cols ? _pick - Cols : _pick; break; case Pad.Down: _pick = Math.Min(n - 1, _pick + Cols); break;
            }
            _follow = true;
        }
        private static bool _follow;
        private static void Run(int i, int d) { var it = _items[i]; if (!it.Stay) { Close(); System.Windows.Threading.Dispatcher.Main.BeginInvoke(() => it.Run(0)); } else it.Run(d); }
        private static void MenuTap(float x, float y) { foreach (var (r, i) in Cells) if (r.Contains(x, y)) { _pick = i; Run(i, 0); return; } Close(); }
        private static void MenuDrag(float x, float y) { if (!_moved && Math.Abs(y - _menuFrom.Y) + Math.Abs(x - _menuFrom.X) < 12) return; _moved = true; _scroll = Math.Clamp(_scroll - (y - _menuAt.Y), 0, _most); _menuAt = new(x, y); Screen.Dirty = true; }

        // ── 그림 ──
        private static void Label(SKCanvas c, string s, float x, float y, float size, SKColor col, SKTextAlign al = SKTextAlign.Center) { using var f = new SKFont(_face ?? SKTypeface.Default, size); using var p = new SKPaint { IsAntialias = true, Color = col }; var m = f.Metrics; c.DrawText(s, x, y - (m.Ascent + m.Descent) / 2, al, f, p); }
        internal static void Draw(SKCanvas c)
        { if (Speed.Show) { float k = Screen.PixelHeight / 100f, x = Screen.PixelWidth / 2f; using (var p = new SKPaint { Color = new SKColor(0, 0, 0, 170) }) c.DrawRect(x - 62 * k, 0, 124 * k, 4.4f * k, p); Label(c, Speed.Line, x, 2.2f * k, 2.8f * k, SKColors.White); }
            Build(); byte a = (byte)(Alpha * 255); var ink = new SKColor(0x24, 0x12, 0x10); var gold = new SKColor(0xE8, 0xD2, 0xA0); using var body = new SKPaint { IsAntialias = true }; using var rim = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(1.5f, _u * .35f) };
            void Round(SKPoint at, float r, string t, bool on, byte al) { body.Color = (on ? gold : ink).WithAlpha((byte)(al * .75)); rim.Color = gold.WithAlpha(al); c.DrawCircle(at, r, body); c.DrawCircle(at, r, rim); if (t is "▲" or "▼" or "◀" or "▶") { float q = r * .42f; (float X, float Y) v = t switch { "▲" => (0, -1), "▼" => (0, 1), "◀" => (-1, 0), _ => (1, 0) }; using var tri = new SKPath(); tri.MoveTo(at.X + v.X * q, at.Y + v.Y * q); tri.LineTo(at.X - v.X * q * .6f + v.Y * q, at.Y - v.Y * q * .6f + v.X * q); tri.LineTo(at.X - v.X * q * .6f - v.Y * q, at.Y - v.Y * q * .6f - v.X * q); tri.Close(); body.Color = (on ? ink : gold).WithAlpha(al); c.DrawPath(tri, body); } else if (t == "≡") { rim.Color = (on ? ink : gold).WithAlpha(al); for (int i = -1; i <= 1; i++) c.DrawLine(at.X - r * .45f, at.Y + i * r * .32f, at.X + r * .45f, at.Y + i * r * .32f, rim); } else if (t != "") Label(c, t, at.X, at.Y, r * 1.0f, (on ? ink : gold).WithAlpha(al)); }
            if (Shown && !MenuOpen) { Round(_stick, _stickR, "", false, (byte)(a * .8)); var k = _stickId >= 0 ? _knob : default; Round(new(_stick.X + k.X * _stickR * .6f, _stick.Y + k.Y * _stickR * .6f), _stickR * .45f, "", _stickId >= 0, a); foreach (var e in Keys) Round(e.C, e.R, e.T, e.P is { } p && Held.ContainsValue(p), a); }
            var m = MenuKey; if (!MenuOpen) { Round(m.C, m.R, m.T, false, (byte)Math.Max(90, a * .8)); if (Wanted) { m = HideKey; Round(m.C, m.R, "", false, (byte)Math.Max(90, a * .8)); body.Color = gold.WithAlpha((byte)Math.Max(90, a * .8)); float q = m.R * .16f; c.DrawRect(m.C.X - m.R * .55f, m.C.Y - q, m.R * .8f, q * 2, body); c.DrawRect(m.C.X - m.R * .15f - q, m.C.Y - m.R * .4f, q * 2, m.R * .8f, body); c.DrawCircle(m.C.X + m.R * .5f, m.C.Y - q, q * 1.1f, body); if (_hide) { rim.Color = body.Color; c.DrawLine(m.C.X - m.R * .6f, m.C.Y + m.R * .6f, m.C.X + m.R * .6f, m.C.Y - m.R * .6f, rim); } } } else DrawMenu(c, ink, gold);
        }
        private static void DrawMenu(SKCanvas c, SKColor ink, SKColor gold)
        {
            float w = Screen.PixelWidth, h = Screen.PixelHeight, u = Math.Min(w, h) / 100f; using var p = new SKPaint { IsAntialias = true, Color = new(0, 0, 0, 150) }; c.DrawRect(0, 0, w, h, p); float bw = Math.Min(w * .94f, 150 * u), gap = 2 * u, cw = (bw - gap * (Cols + 1)) / Cols; int rows = (_items.Count + Cols - 1) / Cols; float head = 11 * u, ch = Math.Clamp((h * .94f - head - gap) / rows - gap, 10.5f * u, 14 * u), full = rows * (ch + gap) + gap, view = Math.Min(full, h * .94f - head), x0 = (w - bw) / 2, y0 = (h - head - view) / 2; _most = full - view; _scroll = Math.Clamp(_scroll, 0, _most);
            if (_follow) { _follow = false; float t = _pick / Cols * (ch + gap); if (t < _scroll) _scroll = t; else if (t + ch + 2 * gap > _scroll + view) _scroll = t + ch + 2 * gap - view; }
            p.Color = new(0x30, 0x18, 0x16, 245); c.DrawRoundRect(x0, y0, bw, head + view, 2 * u, 2 * u, p); p.Style = SKPaintStyle.Stroke; p.StrokeWidth = .4f * u; p.Color = gold; c.DrawRoundRect(x0, y0, bw, head + view, 2 * u, 2 * u, p); p.Style = SKPaintStyle.Fill; Label(c, "빠른 메뉴", x0 + 4 * u, y0 + head / 2, 5 * u, gold, SKTextAlign.Left); Label(c, Pads.Pointer || _has ? "A 고르기 · B 닫기 · L/R 값 바꾸기" : "바깥을 누르면 닫힙니다", x0 + bw - 4 * u, y0 + head / 2, 3.4f * u, gold.WithAlpha(170), SKTextAlign.Right);
            Cells.Clear(); c.Save(); c.ClipRect(new(x0, y0 + head, x0 + bw, y0 + head + view)); for (int i = 0; i < _items.Count; i++) { var it = _items[i]; float x = x0 + gap + i % Cols * (cw + gap), y = y0 + head + gap / 2 + i / Cols * (ch + gap) - _scroll; var r = new SKRect(x, y, x + cw, y + ch); Cells.Add((r, i)); bool on = i == _pick; p.Color = on ? gold : it.Stay ? new(0x4A, 0x30, 0x2A) : new(0x5E, 0x38, 0x2E); c.DrawRoundRect(r, 1.4f * u, 1.4f * u, p); var col = on ? ink : gold; if (it.Value == null) Label(c, it.Name, r.MidX, r.MidY, 4.6f * u, col); else { Label(c, it.Name, r.MidX, r.MidY - 2.8f * u, 3.9f * u, col); Label(c, it.Value, r.MidX, r.MidY + 3 * u, 4.2f * u, col); } } c.Restore();
        }
    }
}
