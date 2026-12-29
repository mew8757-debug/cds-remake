#!/usr/bin/env python3
"""원본 게임 소스에서 윈도에 매인 몇 줄만 갈아 끼운 사본을 Game/Patched/ 에 만든다. 원본은 건드리지 않는다.
원본이 새 판으로 바뀌면 다시 돌린다 — 자리를 못 찾으면 멈추고 무엇을 못 찾았는지 알린다."""
import re, sys, pathlib, subprocess
here = pathlib.Path(__file__).resolve().parent; root = here.parents[1]; out = here.parent/'Game/Patched'; out.mkdir(exist_ok=True)
class F:
    def __init__(self, path): self.path = path; self.s = (root/path).read_text('utf-8-sig').replace('\r\n', '\n')
    def rep(self, a, b, n=1):
        if self.s.count(a) != n: sys.exit(f'{self.path}: {self.s.count(a)}번 나옴({n} 기대): {a}')
        self.s = self.s.replace(a, b); return self
    def cut(self, a, b, new, inc=True):
        i = self.s.find(a); j = self.s.find(b, i + len(a)) if i >= 0 else -1
        if i < 0 or j < 0: sys.exit(f'{self.path}: 토막을 못 찾음: {a if i < 0 else b}')
        self.s = self.s[:i] + new + self.s[j + (len(b) if inc else 0):]; return self
    def done(self): (out/pathlib.Path(self.path).name).write_text(self.s, 'utf-8')
V = 'CdsHelper.Game/UI/Views/'; H = 'CdsHelper.Game/Local/Helpers/'

# 지도 칸 — 자식 창 · 스왑체인 대신 GL 로 그린 그림을 품는다
f = F('CdsHelper.Game/UI/Rendering/WorldMapHost.cs')
f.rep('using Vortice.DXGI;\nusing Vortice.Direct3D11;\n', '').rep('public sealed class WorldMapHost : HwndHost', 'public sealed class WorldMapHost : CdsDroid.GlHost')
f.cut('    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]', '    private static extern void DragFinish(IntPtr drop);\n', '')
f.rep('    private IDXGISwapChain1? _swapChain;\n    private ID3D11RenderTargetView? _backBufferView;\n    private IntPtr _hwnd;\n', '')
f.cut('    protected override HandleRef BuildWindowCore(HandleRef hwndParent)', '        CompositionTarget.Rendering -= OnFrame;\n', '    public override void Dispose()\n    {\n        CompositionTarget.Rendering -= OnFrame;\n        base.Dispose();\n')
f.rep('        _backBufferView?.Dispose();\n        _swapChain?.Dispose();\n        _renderer.Dispose();', '        _renderer.Dispose();')
f.rep('        if (_hwnd != IntPtr.Zero) { DestroyWindow(_hwnd); _hwnd = IntPtr.Zero; }\n', '')
i = f.s.index('    private void EnsureSwapChain(int w, int h)'); j = f.s.index('    private void OnFrame(object? sender, EventArgs e)')
f.s = f.s[:i] + '''    private void EnsureSwapChain(int w, int h)
    {
        if (w <= 0 || h <= 0) return;
        _renderer.Super = Super;
        if (_renderer.EnsureTarget(w, h) || _pixelW != w || _pixelH != h) _dirty = true;
        _pixelW = w;
        _pixelH = h;
    }

''' + f.s[j:]
f.rep('if (!_ready || _hwnd == IntPtr.Zero) return;', 'if (!_ready || !IsVisible) return;').rep('        if (_backBufferView == null) return;\n', '        if (_pixelW <= 0) return;\n')
f.rep('''            _renderer.SeaTime = (float)now.TotalSeconds;
            _dirty = true;
''', '''            // 물결만 흐르는 동안은 서른 장이면 넉넉하다 — 배나 화면이 움직이면 기다리지 않는다
            if (_dirty || !TooSoon || origin != _drawnOrigin || rect != _drawnShip)
            {
                _renderer.SeaTime = (float)now.TotalSeconds;
                _dirty = true;
            }
''')
f.cut('        if (_presentFailed) return;', '        _drawnOrigin = origin;', '''        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        _renderer.Render(origin, (_cellsPerPixel, _cellsPerPixel), rect, overlay);
        CdsDroid.Speed.Map += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        if (_grab is { } grab)
        {
            _grab = null;
            var pixels = _renderer.ReadBack() ?? [];
            grab(pixels, pixels.Length > 0 ? _renderer.TargetWidth : 0, pixels.Length > 0 ? _renderer.TargetHeight : 0);
        }
        Present(_renderer.Picture);
        _drawnOrigin = origin;''')
f.done()

# 게임 창 — 창 앞뒤는 호환 계층이 안다
f = F(V + 'GameWindow.cs')
f.cut('            SetWindowPos(new System.Windows.Interop.WindowInteropHelper(box).Handle, IntPtr.Zero', ');', '            CdsDroid.Screen.RaiseWindow(box);')
f.rep('                         0x0001 | 0x0002 | 0x0010);   // NOSIZE · NOMOVE · NOACTIVATE, HWND_TOP\n', '') if '                         0x0001 | 0x0002 | 0x0010);   // NOSIZE' in f.s else None
f.rep('   // NOSIZE · NOMOVE · NOACTIVATE, HWND_TOP\n', '\n') if '   // NOSIZE · NOMOVE · NOACTIVATE, HWND_TOP\n' in f.s else None
f.cut('        var ours = new Dictionary<IntPtr, Window>();', '        return string.Join(" > ", parts);', '        return string.Join(" > ", CdsDroid.Screen.TopFirst.Select(w => $"{w.GetType().Name}({w.Left:0},{w.Top:0} {w.ActualWidth:0}x{w.ActualHeight:0}{(w.IsActive ? " 활성" : "")})"));')
f.cut('        if (Owner is { } owner)\n            SetWindowPos(', '// NOOWNERZORDER\n', '')
f.cut('    [System.Runtime.InteropServices.DllImport("user32.dll")]\n    private static extern IntPtr GetTopWindow', 'int cx, int cy, uint flags);\n', '')
f.done()

F(V + 'OverlayNotes.cs').cut('        const int hitTest = 0x0084', '            });\n        };\n', '        note.PassBelow = head;\n').done()

f = F(V + 'LandBattleScene.cs')
f.cut('        SourceInitialized += (_, _) =>\n', '?.AddHook(NoActivateWhileLive);\n', '')
f.cut('        box.Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>\n', '        });\n', '        Live = () => _boardLive;\n')
f.cut('    private IntPtr NoActivateWhileLive(', '    private static extern bool EnableWindow(IntPtr hwnd, bool enable);\n', '')
f.rep('private void Live(Window box)', 'private void KeepLive(Window box)')
f.s = re.sub(r'(?<![\w.])Live\((?=[a-z])', 'KeepLive(', f.s).replace('KeepKeepLive', 'KeepLive'); f.rep(' Live, exitRow: false)', ' KeepLive, exitRow: false)', 2)
f.done()

f = F(V + 'WorldMapWindow.cs')
f.cut('        if (!IsActive || !GetCursorPos(out var screen))', '            return;\n        }\n', '''        if (!IsActive)
        {
            _host.SetMouse(default, false);
            return;
        }
        var screen = CdsDroid.Screen.Mouse;
''').cut('    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]\n    private struct NativePoint', 'GetCursorPos(out NativePoint point);\n', '')
f.rep('System.Reflection.Assembly.GetEntryAssembly()', 'typeof(WorldMapWindow).Assembly')
# 패드와 손가락 — 바다에서 막대로 뱃머리를 잡고, 손가락은 닿은 쪽으로 몬다(배를 누르면 닻)
f.rep('''        KeyDown += OnMapKey;            // 지도에서 V 저장
''', '''        KeyDown += OnMapKey;            // 지도에서 V 저장
        CdsDroid.Pads.AtSea = () => IsActive && _started && ReferenceEquals(_screen.Content, _mapRoot) && !_host.SeaBlocked && !_host.Paused && !CommandMenu.IsOpen && !InfoMenu.IsOpen;
        CdsDroid.Pads.Steer = way => { StopNav(); _host.SteerTo(way); };
        CdsDroid.Pads.Anchor = () => { StopNav(); _host.ToggleAnchor(); _game.Sfx?.Play(SoundBank.AnchorPart); };
        CdsDroid.Pads.Command = () => ShowCommandMenu(this, new Point(ActualWidth / 2, ActualHeight / 2));
        CdsDroid.Pads.Zoom = way => _host.Zoom(way, new Point(_host.ActualWidth / 2, _host.ActualHeight / 2));
        CdsDroid.Pads.Front = () =>
        {
            // 도시 안에서 바다나 쪽지를 건드리면 그 창이 글쇠를 가져가 십자 단추가 안 먹는다 — 도시 그림에 돌려준다
            if (CdsDroid.Screen.TopFirst.OfType<CityPicView>().FirstOrDefault() is not { IsActive: false } town) return;
            var on = CdsDroid.Screen.TopFirst.FirstOrDefault(w => w.IsActive);
            if (on == null || ReferenceEquals(on, this) || on is FleetLabelWindow || !on.ShowActivated) town.Activate();
        };
''').rep('''            StopNav();
            _host.SteerArmed = true;
            _host.ToggleAnchor();
            // 내릴 때도''', '''            StopNav();
            _host.SteerArmed = true;
            if (CdsDroid.Screen.ByTouch && !_host.IsAnchored && _host.ShipOnSurface is { } boat && (e.GetPosition(input) - boat).Length > 46) return;
            _host.ToggleAnchor();
            // 내릴 때도''')
f.done()

# 불러오는 쪽지 — 제 실(스레드)이 없으므로 한 장 그려 보이고 일을 한다
f = F(V + 'LoadingDialog.cs')
f.rep('        var thread = new Thread(() =>\n        {', '        {').cut('            dialog._shown.Set();', 'dialog._shown.Wait(TimeSpan.FromSeconds(2));\n', '            CdsDroid.Screen.Flush();\n        }\n').rep('    private readonly ManualResetEventSlim _shown = new();\n', '')
f.cut('        window.Dispatcher.BeginInvoke(() =>', '        });\n', '        window.Close();\n')
f.done()

# 효과음 — PlaySound 대신 기기가 낸다
f = F(H + 'SoundBank.cs')
f.cut('    [DllImport("winmm.dll", EntryPoint = "PlaySoundW"', 'uint flags);\n', '').cut('        IntPtr buffer = Marshal.AllocHGlobal(wav.Length);', '        return ok;\n', '        CdsDroid.Platform.Host.PlaySound(wav);\n        return true;\n')
f.cut('    [DllImport("winmm.dll")]', 'waveOutGetNumDevs();\n', '    internal static uint waveOutGetNumDevs() => 1;\n').rep('PlaySound(IntPtr.Zero, IntPtr.Zero, 0);', 'CdsDroid.Platform.Host.PlaySound(null);')
f.done()

f = F(H + 'PlayStats.cs')
f.cut('    [System.Runtime.InteropServices.DllImport("user32.dll")]\n    private static extern uint GetDpiForSystem', ';\n', '    private static uint GetDpiForSystem() => 96;\n'); f.done()

# 숫자 칸 — 테마(xaml) 대신 코드로 짓는다
f = F('CdsHelper.Support/UI/Units/NumericSpinner.cs')
f.rep('public class NumericSpinner : Control', 'public class NumericSpinner : ContentControl')
f.cut('    static NumericSpinner()', '    public override void OnApplyTemplate()\n    {\n        base.OnApplyTemplate();\n', '''    public NumericSpinner()
    {
        Focusable = false; Height = 30; HorizontalAlignment = HorizontalAlignment.Left;
        System.Windows.Media.Brush B(byte r, byte g, byte b) => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
        RepeatButton Arrow(string t) => new() { Content = t, Delay = 400, Interval = 60, Focusable = false, Width = 28, FontSize = 11, Background = B(0xF0, 0xF0, 0xF0), Foreground = B(0x5F, 0x63, 0x68) };
        var box = new TextBox { FontSize = 14, Padding = new Thickness(6, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center, Background = System.Windows.Media.Brushes.White, Foreground = B(0x21, 0x21, 0x21) };
        var up = Arrow("▲"); var down = Arrow("▼"); var dock = new DockPanel();
        DockPanel.SetDock(up, Dock.Right); DockPanel.SetDock(down, Dock.Right); dock.Children.Add(up); dock.Children.Add(down); dock.Children.Add(box);
        Content = dock; _textBox = box; _made = (up, down); Build();
    }
    private (ButtonBase Up, ButtonBase Down) _made;

    private void Build()
    {
''')
f.cut('        if (_textBox != null)\n        {\n            _textBox.LostFocus -=', '        _textBox = GetTemplateChild(PartTextBox) as TextBox;\n', '')
f.rep('if (GetTemplateChild(PartUpButton) is ButtonBase up)', 'if (_made.Up is { } up)').rep('if (GetTemplateChild(PartDownButton) is ButtonBase down)', 'if (_made.Down is { } down)')
f.done()
subprocess.run([sys.executable, here/'mapgl.py'], check=True)
F(H + 'CustomPacks.cs').rep('System.Reflection.Assembly.GetEntryAssembly()', 'typeof(CustomPacks).Assembly').done()
# 릴리즈에 없는 자료를 창을 열 때마다 다시 찾지 않는다 — 폰에서는 그때마다 화면이 멎는다
F('CdsHelper.Support/Local/Helpers/CdsAssetPath.cs').rep('        string temp = local + ".part";\n', '        string temp = local + ".part";\n        if (!Missing.Add(assetName)) return null;\n').rep('            File.Move(temp, local, overwrite: true);\n', '            File.Move(temp, local, overwrite: true);\n            Missing.Remove(assetName);\n').rep('    public static string? Fetch(string assetName)\n', '    private static readonly HashSet<string> Missing = new(StringComparer.OrdinalIgnoreCase);\n\n    public static string? Fetch(string assetName)\n').done()
f = F('CdsHelper.Api/Migrations/DataMigrator.cs'); f.s = 'using System.IO;\n' + f.s; f.done()

# 모드 창 — 고화질 그림은 앱에 들어 있다
f = F(V + 'ModDialog.cs')
f.cut(' 켜면 미리 키워 둔 그림을 뒤에서 한 장씩 받습니다(한 장에 3~4MB', '진행은 아래 줄에 보입니다."', ' 키운 그림은 앱에 들어 있어 인터넷 없이 바로 바뀝니다."')
f.done()
