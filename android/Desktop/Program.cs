using System.Windows; using System.Windows.Input; using CdsDroid; using SkiaSharp;
// 쓰기: Desktop <대본> [가로 세로] — 대본 한 줄에 하나: wait ms · shot 파일 · move x y · click x y · rclick x y · tap x y · hold x y · drag x1 y1 x2 y2 · wheel n · key K · keys A,B · pad ... · size w h · win · quit
var script = File.ReadAllLines(args[0]).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#').ToArray(); int w = args.Length > 2 ? int.Parse(args[1]) : 1280, h = args.Length > 2 ? int.Parse(args[2]) : 720;
string outDir = Path.GetDirectoryName(Path.GetFullPath(args[0]))!; var clock = System.Diagnostics.Stopwatch.StartNew(); Platform.Host = new Host();
foreach (var f in new[] { "RIDIBatang" }) { using var s = typeof(CdsDroid.Game.GameApp).Assembly.GetManifestResourceStream("res/Fonts/RIDIBatang.otf")!; var b = new byte[s.Length]; s.ReadExactly(b); Platform.AddFont(f, b, true); Hud.Font(b); }
Platform.Attach(); Gl.Start(true); Gl.Attach(0, w, h); Console.WriteLine($"{Gl.Name} · 텍스처 자리 {Gl.MaxUnits}"); Screen.Begin = Gl.Begin; Screen.End = Gl.End; Screen.Resize(w, h);
int at = 0; long due = 0; double X(string s) => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture); int frames = 0; Screen.Overlay += _ => frames++;
void Step()
{
    while (at < script.Length && clock.ElapsedMilliseconds >= due)
    {
        var p = script[at++].Split(' ', StringSplitOptions.RemoveEmptyEntries); Point P(int i = 1) => new(X(p[i]), X(p[i + 1])); void Later(int ms) => due = clock.ElapsedMilliseconds + ms; if (p[0] != "wait") Console.WriteLine($"[{clock.ElapsedMilliseconds / 1000.0:0.0}] {string.Join(' ', p)}");
        switch (p[0])
        {
            case "wait": Later(int.Parse(p[1])); break;
            case "shot": Screen.Flush(); Screen.Draw(); using (var b = Gl.Shot()) using (var i = SKImage.FromBitmap(b)) using (var d = i.Encode(p[1].EndsWith("jpg") ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png, 88)) File.WriteAllBytes(Path.Combine(outDir, p[1]), d.ToArray()); break;
            case "move": Screen.MoveTo(P()); break;
            case "click": Later(120); Screen.MoveTo(P()); Screen.Button(MouseButton.Left, true); Screen.Button(MouseButton.Left, false); break;
            case "rclick": Later(120); Screen.MoveTo(P()); Screen.Button(MouseButton.Right, true); Screen.Button(MouseButton.Right, false); break;
            case "tap": Later(150); Screen.TouchDown(P()); Screen.TouchUp(P()); break;
            case "down": Screen.TouchDown(P()); break; case "drag": Screen.TouchMove(P()); break; case "up": Later(150); Screen.TouchUp(P()); break;
            case "wheel": Screen.Wheel(int.Parse(p[1])); break;
            case "key": Later(120); { var k = Enum.Parse<Key>(p[1], true); Screen.KeyDown(k); Screen.KeyUp(k); } break;
            case "pad": Later(150); { var k = Enum.Parse<Pad>(p[1], true); var d = System.Windows.Threading.Dispatcher.CurrentDispatcher; d.BeginInvoke(() => Pads.Press(k, true)); d.BeginInvoke(() => Pads.Press(k, false)); } break;
            case "stick": Pads.Stick(true, X(p[1]), X(p[2])); break; case "rstick": Pads.Stick(false, X(p[1]), X(p[2])); break;
            case "touch": { int id = int.Parse(p[2]); float x = (float)X(p[3]), y = (float)X(p[4]); System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(() => { if (p[1] == "down") Hud.TouchDown(id, x, y); else if (p[1] == "move") Hud.TouchMove(id, x, y); else Hud.TouchUp(id, x, y); }); } break;
            case "finger": { float x = (float)X(p[1]), y = (float)X(p[2]); void Go(Action a) => System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Send, a); Hud.Feed(0, 0, x, y, Go); Hud.Feed(2, 0, x, y, Go); Later(150); } break;
            case "haspad": Hud.HasPad = p[1] == "1"; break; case "scale": Screen.WantHeight = X(p[1]); break;
            case "size": w = int.Parse(p[1]); h = int.Parse(p[2]); Gl.Attach(0, w, h); Screen.Resize(w, h); break;
            case "win": foreach (var o in Screen.TopFirst) Console.WriteLine($"   {(o.IsActive ? "*" : " ")}{o.GetType().Name} \"{o.Title}\" {o.Left:0},{o.Top:0} {o.ActualWidth:0}x{o.ActualHeight:0}"); break;
            case "town": { var v = Screen.TopFirst.OfType<CdsHelper.Game.UI.Views.CityPicView>().FirstOrDefault(); object? G(string n) => v?.GetType().GetField(n, (System.Reflection.BindingFlags)36)?.GetValue(v); Console.WriteLine($"   활성 {Screen.TopFirst.FirstOrDefault(x => x.IsActive)?.GetType().Name ?? "없음"} · 고른 건물 {G("_pickedCode")} · 이름표 {(G("_tags") as System.Collections.IEnumerable)?.Cast<UIElement>().Count(t => t.Visibility == Visibility.Visible)} · 커서 {Pads.Pointer}"); if (G("_spots") is System.Collections.IEnumerable all) Console.WriteLine("      " + string.Join(" ", all.Cast<object>().Select(o => { var t = (System.Runtime.CompilerServices.ITuple)o; dynamic b = t[0]!; return $"{b.Code}{b.Kind}{(((UIElement)t[1]!).IsVisible ? "*" : "")}"; }))); } break;
            case "free": ((CdsHelper.Game.UI.Views.WorldMapWindow)Application.Current.MainWindow).MapHost.TestCursorCell = null; break;
            case "hit": { var l = new List<string>(); for (DependencyObject? d = Screen.HitAt(P(), out _); d != null; d = (d as UIElement)?.Up) l.Add(d.GetType().Name + (d is FrameworkElement { Name.Length: > 0 } f ? "#" + f.Name : "")); Console.WriteLine("   " + string.Join(" < ", l) + $" 배달 {Screen.Usable(Application.Current.MainWindow)}"); } break;
            case "call": { var m = Application.Current.MainWindow; var f = m.GetType().GetMethods((System.Reflection.BindingFlags)60).First(x => x.Name == p[1]); System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(() => { try { f.Invoke(f.IsStatic ? null : m, f.GetParameters().Select(q => q.HasDefaultValue ? q.DefaultValue : null).ToArray()); } catch (Exception e) { Console.WriteLine("[오류] " + e.InnerException); } }); } break;
            case "landspar": { var m = (CdsHelper.Game.UI.Views.WorldMapWindow)Application.Current.MainWindow; System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(() => CdsHelper.Game.UI.Views.LandSparDialog.Play(m, m.CurrentGame)); } break;
            case "steer": Console.WriteLine("   " + ((CdsHelper.Game.UI.Views.WorldMapWindow)Application.Current.MainWindow).MapHost.SteerStateForTest); break;
            case "floor": GlHost.Floor = GlHost.Ease = X(p[1]); break; case "fps": Console.WriteLine($"   {frames}장 {Speed.Line}"); frames = 0; break;
            case "quit": Environment.Exit(0); break;
        }
    }
}
Screen.Tick = Step; new CdsDroid.Game.GameApp().Run();
sealed class Host : NoHost { public override IMedia OpenMedia(Uri u, bool video) { Console.WriteLine($"   [틂] {Path.GetFileName(u.LocalPath)} 동영상={video}"); return base.OpenMedia(u, video); } }
