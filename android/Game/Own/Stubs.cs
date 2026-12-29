// 윈도 장치에 매인 도우미들의 안드로이드 판 — 부르는 쪽을 고치지 않게 이름과 모양을 그대로 둔다.
using System.IO; using System.Security.Cryptography; using System.Text; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Media.Imaging; using CdsDroid; using SkiaSharp;

namespace CdsHelper.Game.Local.Helpers
{
    /// <summary>게임 글꼴에 없는 글자를 기기 글꼴로 16점 도트로 찍는다.</summary>
    internal static class GdiGlyphs
    {
        public const int Size = 16; private static readonly Dictionary<char, (byte[] Mask, int Width)?> Cache = []; private static readonly object Gate = new();
        public static bool TryGlyph(char ch, byte[] mask, out int width, out int height)
        {
            width = height = 0; (byte[] Mask, int Width)? got; lock (Gate) if (!Cache.TryGetValue(ch, out got)) Cache[ch] = got = Draw(ch); if (got is not { } g) return false;
            Array.Copy(g.Mask, mask, Math.Min(g.Mask.Length, mask.Length)); width = g.Width; height = Size; return true;
        }
        private static (byte[], int)? Draw(char ch)
        {
            if (char.IsSurrogate(ch)) return null; using var face = SKFontManager.Default.MatchCharacter(null, SKFontStyle.Normal, ["ja", "ko"], ch) ?? SKFontManager.Default.MatchCharacter(ch); if (face == null) return null;
            using var font = new SKFont(face, Size) { Edging = SKFontEdging.Alias, Hinting = SKFontHinting.Full }; if (!font.ContainsGlyph(ch)) return null; float w = font.MeasureText(ch.ToString()); int width = w <= Size / 2 + 1 ? Size / 2 : Size;
            using var bmp = new SKBitmap(new SKImageInfo(Size, Size, SKColorType.Alpha8, SKAlphaType.Premul)); using (var c = new SKCanvas(bmp)) { c.Clear(); using var p = new SKPaint { Color = SKColors.White, IsAntialias = false }; if (w > width) { font.Size = Size * width / w; w = font.MeasureText(ch.ToString()); } c.DrawText(ch.ToString(), (width - w) / 2, 13.5f, font, p); }
            var mask = new byte[GameFont.MaxWidth * GameFont.MaxHeight]; var px = bmp.GetPixelSpan(); for (int r = 0; r < Size; r++) for (int x = 0; x < width; x++) mask[r * GameFont.MaxWidth + x] = px[r * bmp.RowBytes + x] > 127 ? (byte)1 : (byte)0; return (mask, width);
        }
    }
    public static class SoundDiagnostics { public static Dictionary<string, object?> Collect() => new() { ["device"] = "android", ["deviceChanges"] = "" }; public static void Doing(string what) { } public static void Watch() { } public static string Summary(Dictionary<string, object?> s) => "안드로이드"; }
    /// <summary>배경음악 · 되풀이 소리의 손 — 기기의 재생기 하나.</summary>
    public sealed class MediaVoice
    {
        public static string Backend => "android"; public static bool WmpPresent => true; public static string LastFailure { get; private set; } = ""; public static int Failures { get; private set; }
        public event EventHandler? MediaEnded; public event Action<string>? Failed; private readonly System.Windows.Media.MediaPlayer _p = new(); private bool _on;
        public MediaVoice() { _p.MediaEnded += (_, _) => { _on = false; MediaEnded?.Invoke(this, EventArgs.Empty); }; _p.MediaFailed += (_, e) => { LastFailure = $"{DateTime.Now:HH:mm:ss} {e.ErrorException.Message}"; Failures++; Platform.Log("[소리] " + LastFailure); Failed?.Invoke(LastFailure); }; }
        public double Volume { get => _p.Volume; set => _p.Volume = Math.Clamp(value, 0, 1); } public TimeSpan Position => _p.Position; public TimeSpan? Duration => _p.NaturalDuration is { HasTimeSpan: true } d ? d.TimeSpan : null; public string State => _on ? "Playing" : "Idle";
        public void Open(Uri u) { _on = false; _p.Open(u); } public void Play() { _on = true; _p.Play(); } public void Pause() { _on = false; _p.Pause(); } public void Rewind() => Seek(TimeSpan.Zero); public void Seek(TimeSpan at) => _p.Position = at; public void Stop() { _on = false; _p.Stop(); } public void Close() { _on = false; _p.Close(); }
    }
    internal static class FocusWatch { public static Action<string>? Sink { get; set; } public static bool On => Sink != null; public static void After(string what) { } public static bool ForegroundIsOurs() => true; public static void KeepInApp(Window w) { } public static void HoldInApp(Window w) { } }
    public static class HelperApp { public static string LastError => "편집기는 PC 에서만 쓸 수 있습니다."; public static string? Find() => null; public static bool Run() => false; }
    /// <summary>원본 게임 프로세스를 읽던 자리 — 폰에는 없다.</summary>
    public sealed class GameShipReader : IDisposable { public const int SpriteW = 48, SpriteSize = SpriteW * SpriteW, LonRawMax = 40000, LatRawMax = 20000; public bool IsAttached => false; public bool TryAttach() => false; public (double CellX, double CellY)? TryReadCell() => null; public byte[]? TryReadSprite() => null; public byte[]? TryReadSprite(int h, bool land, int phase = -1) => null; public void Dispose() { } }
    /// <summary>도시 그림 AI 확대 — 새로 키우지는 않고, 앱에 넣어 둔 키운 그림(tools/cityhd.py)을 쓴다.</summary>
    public static class CityUpscale
    {
        public const int Factor = 4; public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CdsHelper", "city-hd"); public static Action<string>? Say { get; set; } public static Func<bool> Enabled { get; set; } = () => false;
        private static readonly Lazy<int> Ready = new(() => Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.png").Length : 0);
        public static (int Checked, int Total, int Made, bool Filling, bool Busy, bool Downloading, bool Failed) Progress => (Ready.Value, Ready.Value, 0, false, false, false, false); public static bool? OnGpu => null; public static bool Fetching => false;
        public static string KeyOf(uint[] bgra, int width, int height) { var b = new byte[bgra.Length * 4]; Buffer.BlockCopy(bgra, 0, b, 0, b.Length); return $"{width}x{height}-{Convert.ToHexString(SHA256.HashData(b))[..20]}"; }
        public static BitmapSource? TryLoad(uint[] bgra, int width, int height) { string p = Path.Combine(Folder, KeyOf(bgra, width, height) + ".png"); if (!File.Exists(p)) return null; try { var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.UriSource = new Uri(p); i.EndInit(); i.Freeze(); return i; } catch (Exception) { return null; } }
        public static void Request(uint[] bgra, int width, int height, Action<BitmapSource> done) { if (TryLoad(bgra, width, height) is { } r) done(r); } public static void Prefill(int count, Func<int, uint[]?> picture, int width, int height) { }
    }
}
namespace CdsHelper.Game.UI.Views
{
    public static class GpuInfo { public static long DedicatedMb => 0; public static bool LowVram => false; public static string Describe(Exception ex) => Gl.Name.Length == 0 ? "" : "그래픽: " + Gl.Name; }
    /// <summary>녹화용 창 합치기 — 폰은 창이 본디 한 화면에 모여 있다.</summary>
    internal sealed class CaptureMirror { public CaptureMirror(Window main, Canvas layer) { } public void Stop() { } }
    public static class WindowTreeWindow { public static void Open() { } }
}
namespace CdsHelper.Support.UI.Units
{
    using CdsHelper.Support.Local.Models; using System.Collections;
    /// <summary>기능 · 언어 스킬 판 — 테마(xaml) 대신 코드로 짓는다.</summary>
    public class SkillGroupBox : GroupBox
    {
        private bool _built; public new string Header { get; set; } = "스킬"; public IEnumerable? Skills { get; set; } public IEnumerable? Languages { get; set; } public string SkillsHeader { get; set; } = "기능 스킬"; public string LanguagesHeader { get; set; } = "언어 스킬";
        public string Column1Label { get; set; } = "플레이어"; public string Column2Label { get; set; } = "부관"; public string Column3Label { get; set; } = "항해사"; public string Column4Label { get; set; } = "측량사"; public string Column5Label { get; set; } = "통역";
        public string Column1Color { get; set; } = "#2196F3"; public string Column2Color { get; set; } = "#4CAF50"; public string Column3Color { get; set; } = "#FF9800"; public string Column4Color { get; set; } = "#9C27B0"; public string Column5Color { get; set; } = "#F44336";
        private static Brush B(string c) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)!);
        protected override Size MeasureOverride(Size a) { Build(); return base.MeasureOverride(a); }
        private void Build()
        {
            if (_built) return; _built = true; base.Header = Header; Padding = new Thickness(10); var legend = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            foreach (var (c, l) in new[] { (Column1Color, Column1Label), (Column2Color, Column2Label), (Column3Color, Column3Label), (Column4Color, Column4Label), (Column5Color, Column5Label) }) { legend.Children.Add(new System.Windows.Shapes.Rectangle { Width = 12, Height = 12, Fill = B(c), Margin = new Thickness(0, 0, 3, 0) }); legend.Children.Add(new TextBlock { Text = l, FontSize = 10, Margin = new Thickness(0, 0, 10, 0) }); }
            var two = new Grid(); two.ColumnDefinitions.Add(new()); two.ColumnDefinitions.Add(new()); var left = List(SkillsHeader, Skills, 55); left.Margin = new Thickness(0, 0, 10, 0); var right = List(LanguagesHeader, Languages, 75); right.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(right, 1); two.Children.Add(left); two.Children.Add(right);
            var all = new StackPanel(); all.Children.Add(legend); all.Children.Add(two); Content = all;
        }
        private static StackPanel List(string title, IEnumerable? rows, double name)
        {
            var p = new StackPanel(); p.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5) }); if (rows == null) return p;
            foreach (SkillDisplayItem r in rows) { var g = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) }; g.Children.Add(new TextBlock { Text = r.Name, Width = name }); g.Children.Add(new TextBlock { Text = r.BestLevel.ToString(), Width = 20, FontWeight = FontWeights.Bold }); g.Children.Add(new ProgressBar { Value = r.BestLevel, Maximum = 3, Height = 12, Width = 47, Margin = new Thickness(3, 0, 0, 0), Foreground = B(r.BestColor), ToolTip = r.ToolTipText }); p.Children.Add(g); }
            return p;
        }
    }
}
