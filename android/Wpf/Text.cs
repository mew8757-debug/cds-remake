using System.Globalization;
using System.Windows.Documents;
using SkiaSharp;

namespace System.Windows.Media
{
    public class FontFamily
    {
        internal readonly string[] Names; internal readonly bool Embedded;
        public string Source { get; }
        public FontFamily(string s) { Source = s; Names = s.Split(',').Select(x => { x = x.Trim(); int h = x.LastIndexOf('#'); return h >= 0 ? x[(h + 1)..] : x; }).ToArray(); }
        public FontFamily(Uri u, string s) : this(s) { Embedded = true; }
        public FontFamily() : this("") { }
        public double LineSpacing => Fonts.Of(this, 400, false).Line; public double Baseline => Fonts.Of(this, 400, false).Base;
        public override string ToString() => Source;
        public override bool Equals(object? o) => o is FontFamily f && f.Source == Source; public override int GetHashCode() => Source.GetHashCode();
    }

    /// <summary>글꼴 한 벌 — 기기 글꼴에 없는 글자는 글자마다 대신할 글꼴을 찾아 섞는다.</summary>
    internal sealed class FontSet
    {
        internal SKTypeface Main; internal bool Bold; internal double Line = 1.33, Base = 1.06; internal int Weight; internal SKFontStyleSlant Slant;
        private readonly Dictionary<int, SKTypeface> _by = []; private readonly Dictionary<float, Dictionary<SKTypeface, SKFont>> _fonts = []; private readonly Dictionary<(int, float), float> _w = [];
        internal SKTypeface Face(int cp)
        {
            if (cp < 0x80) return Main;
            if (_by.TryGetValue(cp, out var t)) return t;
            if (Main.GetGlyph(cp) != 0) t = Main;
            else
            {
                t = Fonts.Extra.FirstOrDefault(f => f.GetGlyph(cp) != 0);
                t ??= SKFontManager.Default.MatchCharacter(null, Weight, (int)SKFontStyleWidth.Normal, Slant, ["ko", "ja"], cp) ?? Main;
                // 같은 글꼴이면 같은 물건을 쓴다 — 글자마다 새로 만들면 조각이 잘게 갈린다.
                foreach (var had in _by.Values) if (had.FamilyName == t.FamilyName && had.FontWeight == t.FontWeight) { t = had; break; }
            }
            return _by[cp] = t;
        }
        internal SKFont Font(SKTypeface t, float size)
        {
            if (!_fonts.TryGetValue(size, out var m)) _fonts[size] = m = []; if (m.TryGetValue(t, out var f)) return f;
            f = new SKFont(t, size) { Subpixel = true, Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.Slight }; if (Weight >= 600 && t.FontWeight < 600) f.Embolden = true; if (Slant != SKFontStyleSlant.Upright && !t.IsItalic) f.SkewX = -0.2f; return m[t] = f;
        }
        internal float Width(int cp, float size)
        {
            if (_w.TryGetValue((cp, size), out float w)) return w; var f = Font(Face(cp), size); w = f.MeasureText(char.ConvertFromUtf32(cp)); return _w[(cp, size)] = w;
        }
    }
    internal static class Fonts
    {
        private static readonly Dictionary<(string, int, bool), FontSet> Sets = []; internal static readonly List<SKTypeface> Extra = [];
        private static readonly Dictionary<string, SKTypeface> Files = new(StringComparer.OrdinalIgnoreCase);
        internal static void AddFile(string name, byte[] data) { var t = SKTypeface.FromData(SKData.CreateCopy(data)); if (t != null) lock (Sets) Files[name] = t; }
        internal static void AddFallback(byte[] data) { var t = SKTypeface.FromData(SKData.CreateCopy(data)); if (t != null) Extra.Add(t); }
        internal static FontSet Of(FontFamily f, int weight, bool italic)
        {
            lock (Sets)
            {
                if (Sets.TryGetValue((f.Source, weight, italic), out var s)) return s; s = new FontSet { Weight = weight, Slant = italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright };
                foreach (var n in f.Names) if (Files.TryGetValue(n, out var file)) { s.Main = file; var m = new SKFont(file, 100).Metrics; s.Base = -m.Ascent / 100; s.Line = (m.Descent - m.Ascent + m.Leading) / 100; break; }
                if (s.Main == null) { bool mono = f.Names.Any(n => n is "Consolas" or "Courier New" or "D2Coding"); s.Main = SKTypeface.FromFamilyName(mono ? "monospace" : "sans-serif", weight, (int)SKFontStyleWidth.Normal, s.Slant) ?? SKTypeface.Default; }
                return Sets[(f.Source, weight, italic)] = s;
            }
        }
    }

    internal struct TextPiece
    {
        public string Text; public FontSet Set; public float Size; public Brush? Fg, Bg; public BaselineAlignment Align; public UIElement? Host; public Inline? From; public bool Underline, Break; public SKColor? Shadow;
    }
    internal sealed class TextLines
    {
        private sealed class Frag { public string S = ""; public SKFont F; public Brush? Fg, Bg; public double X, W; public Inline? From; public bool Underline; public UIElement? Host; public BaselineAlignment Align; public float Size; }
        private sealed class Line { public readonly List<Frag> Frags = []; public double W, H, Base, Y; }
        private readonly List<Line> _lines = []; internal double Width, Height; internal double FirstBase => _lines.Count > 0 ? _lines[0].Base : 0; internal int Count => _lines.Count;

        private static bool Cjk(int c) => c is >= 0x1100 and <= 0x11FF or >= 0x2E80 and <= 0x9FFF or >= 0xAC00 and <= 0xD7AF or >= 0xF900 and <= 0xFAFF or >= 0xFF00 and <= 0xFFEF;
        private const string NoStart = "!%),.:;?]}·’”、。」』】〕〉》〗〙〛！％），．：；？］｝…―ー々"; private const string NoEnd = "([{‘“「『【〔〈《（［｛";
        private static bool CanBreak(int a, int b) => a == ' ' || (a == '-' && b != ' ') || (Cjk(a) || Cjk(b)) && b != ' ' && !(b < 0x10000 && NoStart.Contains((char)b)) && !(a < 0x10000 && NoEnd.Contains((char)a));

        internal static TextLines Make(IReadOnlyList<TextPiece> ps, double max, TextWrapping wrap, TextTrimming trim, double lineHeight, LineStackingStrategy stack, double baseLine, double baseBase, double indent = 0)
        {
            var me = new TextLines(); var line = new Line(); double x = indent; bool wrapping = wrap != TextWrapping.NoWrap && !double.IsInfinity(max);
            var cells = new List<(int Cp, int P, double W)>();
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i]; if (p.Break) { cells.Add(('\n', i, 0)); continue; } if (p.Host != null) { p.Host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); cells.Add((0xFFFC, i, p.Host.DesiredSize.Width)); continue; }
                foreach (var r in p.Text.EnumerateRunes()) { int c = r.Value; if (c == '\r') continue; if (c == '\t') c = ' '; cells.Add((c, i, c == '\n' ? 0 : p.Set.Width(c, p.Size))); }
            }
            void Flush(int from, int to, bool ellipsis = false)
            {
                line = new Line(); double at = me._lines.Count == 0 ? indent : 0, seen = at;
                double h = 0, b = 0;
                void Metric(double sz, double ls, double bs) { h = Math.Max(h, sz * ls); b = Math.Max(b, sz * bs); }
                if (from >= to) h = baseLine; else for (int k = from; k < to; k++) { var p = ps[cells[k].P]; if (p.Host != null) { double hh = p.Host.DesiredSize.Height; if (p.Align == BaselineAlignment.Center) { h = Math.Max(h, hh); } else { b = Math.Max(b, hh); h = Math.Max(h, hh); } } else Metric(p.Size, p.Set.Line, p.Set.Base); }
                if (b == 0) b = baseBase; h = Math.Max(h, baseLine); b = Math.Max(b, baseBase);
                var sb = new Text.StringBuilder();
                for (int k = from; k < to;)
                {
                    var (cp, pi, w) = cells[k]; var p = ps[pi];
                    if (p.Host != null) { line.Frags.Add(new Frag { Host = p.Host, X = at, W = w, Align = p.Align, From = p.From }); at += w; seen = at; k++; continue; }
                    var face = p.Set.Face(cp); sb.Clear(); double fw = 0; int j = k;
                    while (j < to && cells[j].P == pi && p.Set.Face(cells[j].Cp) == face) { sb.Append(char.ConvertFromUtf32(cells[j].Cp)); fw += cells[j].W; j++; if (cells[j - 1].Cp != ' ') seen = at + fw; }
                    line.Frags.Add(new Frag { S = sb.ToString(), F = p.Set.Font(face, p.Size), Fg = p.Fg, Bg = p.Bg, X = at, W = fw, From = p.From, Underline = p.Underline, Align = p.Align, Size = p.Size }); at += fw; k = j;
                }
                if (ellipsis && line.Frags.Count > 0) { var last = line.Frags[^1]; var p = ps[cells[Math.Max(from, to - 1)].P]; if (p.Set != null) { double w = p.Set.Width(0x2026, p.Size); line.Frags.Add(new Frag { S = "…", F = p.Set.Font(p.Set.Face(0x2026), p.Size), Fg = last.Fg, X = at, W = w, Size = p.Size }); at += w; seen = at; } }
                line.W = wrapping ? seen : at; if (lineHeight > 0) { if (stack == LineStackingStrategy.BlockLineHeight || lineHeight > h) { b += (lineHeight - h) / 2; h = lineHeight; } }
                line.H = h; line.Base = b; line.Y = me.Height; me.Height += h; me.Width = Math.Max(me.Width, line.W); me._lines.Add(line);
            }
            int start = 0, good = -1;
            for (int k = 0; k < cells.Count; k++)
            {
                var (cp, _, w) = cells[k];
                if (cp == '\n') { End(start, k); start = k + 1; x = 0; good = -1; continue; }
                if (k > start && CanBreak(cells[k - 1].Cp, cp)) good = k;
                if (wrapping && x + w > max + .01 && k > start && cp != ' ')
                {
                    int cut = good > start ? good : wrap == TextWrapping.WrapWithOverflow ? -1 : k;
                    if (cut > 0) { Flush(start, cut); start = cut; good = -1; x = 0; for (int q = start; q < k; q++) { x += cells[q].W; if (q > start && CanBreak(cells[q - 1].Cp, cells[q].Cp)) good = q; } }
                }
                x += w;
            }
            End(start, cells.Count);
            void End(int a, int z)
            {
                if (!wrapping && trim != TextTrimming.None && !double.IsInfinity(max))
                {
                    double t = 0; for (int q = a; q < z; q++) t += cells[q].W;
                    if (t > max + .5 && z > a) { var p = ps[cells[a].P]; double el = p.Set?.Width(0x2026, p.Size) ?? 0; t = 0; int q = a; while (q < z && t + cells[q].W + el <= max) t += cells[q++].W; Flush(a, q, true); return; }
                }
                Flush(a, z);
            }
            return me;
        }
        private static double Off(Line l, double width, TextAlignment a) => a switch { TextAlignment.Center => (width - l.W) / 2, TextAlignment.Right => width - l.W, _ => 0 };
        internal void Place(double width, TextAlignment a) { foreach (var l in _lines) { double o = Off(l, width, a); foreach (var f in l.Frags) if (f.Host is { } h) { var d = h.DesiredSize; h.Arrange(new Rect(o + f.X, l.Y + (f.Align == BaselineAlignment.Center ? (l.H - d.Height) / 2 : l.Base - d.Height), d.Width, d.Height)); } } }
        internal void Paint(SKCanvas c, double width, TextAlignment a = TextAlignment.Left, Brush? fg = null)
        {
            using var p = new SKPaint { IsAntialias = true };
            foreach (var l in _lines)
            {
                double o = Off(l, width, a);
                foreach (var f in l.Frags)
                {
                    if (f.Host != null) continue; double y = l.Y + l.Base; if (f.Align == BaselineAlignment.Center) y = l.Y + l.H / 2 + f.Size * .36; else if (f.Align == BaselineAlignment.Superscript) y -= f.Size * .4; else if (f.Align == BaselineAlignment.Subscript) y += f.Size * .2;
                    var box = new Rect(o + f.X, l.Y, f.W, l.H); if (f.Bg != null && f.Bg.Load(p, box)) c.DrawRect(box.Sk, p); if ((f.Fg ?? fg) is not { } ink || !ink.Load(p, box)) continue;
                    c.DrawText(f.S, (float)(o + f.X), (float)y, f.F, p); if (f.Underline) { p.StrokeWidth = 1; c.DrawLine((float)(o + f.X), (float)y + 2, (float)(o + f.X + f.W), (float)y + 2, p); }
                }
            }
        }
        internal Inline? Hit(Point at, double width, TextAlignment a) { foreach (var l in _lines) if (at.Y >= l.Y && at.Y < l.Y + l.H) { double o = Off(l, width, a); foreach (var f in l.Frags) if (at.X >= o + f.X && at.X < o + f.X + f.W) return f.From; } return null; }
    }

    public class Typeface(FontFamily f, FontStyle s, FontWeight w, FontStretch t) { public Typeface(string f) : this(new FontFamily(f), default, default, default) { } internal FontSet Set => Fonts.Of(f, w.W, s.Italic); public FontFamily FontFamily => f; }
    public class FormattedText
    {
        private readonly string _t; private readonly Typeface _f; private readonly double _s; private readonly Brush? _b; private TextLines? _l;
        public FormattedText(string t, CultureInfo c, FlowDirection d, Typeface f, double size, Brush? b, double dip = 1) { _t = t; _f = f; _s = size; _b = b; }
        public double MaxTextWidth { get; set; } public TextAlignment TextAlignment { get; set; } public TextTrimming Trimming { get; set; } internal double Aw => MaxTextWidth > 0 ? MaxTextWidth : Layout().Width;
        internal TextLines Layout() => _l ??= TextLines.Make([new TextPiece { Text = _t, Set = _f.Set, Size = (float)_s, Fg = _b, Align = BaselineAlignment.Baseline }], MaxTextWidth > 0 ? MaxTextWidth : double.PositiveInfinity, TextWrapping.Wrap, Trimming, 0, default, _s * _f.Set.Line, _s * _f.Set.Base);
        public double Width => Layout().Width; public double WidthIncludingTrailingWhitespace => Width; public double Height => Layout().Height; public double Baseline => Layout().FirstBase;
    }
}
namespace System.Windows.Documents
{
    using System.Windows.Media;
    using System.Windows.Controls;
    public abstract class TextElement : FrameworkContentElement
    {
        private Brush? _fg, _bg; private double? _size; private FontWeight? _w; private FontStyle? _s; private FontFamily? _f; internal Action? Dirty;
        public Brush? Foreground { get => _fg ?? (Parent as TextElement)?.Foreground; set { _fg = value; Changed(); } } public Brush? Background { get => _bg ?? ((Parent as Inline)?.Background); set { _bg = value; Changed(); } }
        public double FontSize { get => _size ?? (Parent as TextElement)?.FontSize ?? 0; set { _size = value; Changed(); } } public FontWeight FontWeight { get => _w ?? (Parent as TextElement)?.FontWeight ?? default; set { _w = value; Changed(); } }
        public FontStyle FontStyle { get => _s ?? (Parent as TextElement)?.FontStyle ?? default; set { _s = value; Changed(); } } public FontFamily? FontFamily { get => _f ?? (Parent as TextElement)?.FontFamily; set { _f = value; Changed(); } }
        internal bool HasWeight => _w != null || Parent is TextElement { HasWeight: true };
        internal virtual void Changed() { Dirty?.Invoke(); (Parent as TextElement)?.Changed(); if (Parent is TextBlock t) t.InlineChanged(); if (Parent is FlowDocument d) d.Changed(); }
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e) { base.OnPropertyChanged(e); Changed(); }
    }
    public abstract class Inline : TextElement { public BaselineAlignment BaselineAlignment { get; set; } = BaselineAlignment.Baseline; public TextDecorationCollection? TextDecorations { get; set; } }
    public class Run : Inline
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register("Text", typeof(string), typeof(Run), new FrameworkPropertyMetadata("")); public Run() { } public Run(string? s) { Text = s ?? ""; } public string Text { get => (string)GetValue(TextProperty) ?? ""; set => SetValue(TextProperty, value); }
    }
    public class LineBreak : Inline { }
    public class InlineUIContainer : Inline { public InlineUIContainer() { } public InlineUIContainer(UIElement u) { Child = u; } public UIElement? Child { get; set; } }
    public class Span : Inline { public Span() { Inlines = new(this); } public Span(Inline i) : this() { Inlines.Add(i); } public InlineCollection Inlines { get; } }
    public class Bold : Span { public Bold() { FontWeight = FontWeights.Bold; } public Bold(Inline i) : base(i) { FontWeight = FontWeights.Bold; } } public class Italic : Span { public Italic() { } public Italic(Inline i) : base(i) { FontStyle = FontStyles.Italic; } } public class Underline : Span { public Underline() { } public Underline(Inline i) : base(i) { } }
    public class Hyperlink : Span
    {
        public Hyperlink() { Foreground = Media.Brushes.DodgerBlue; } public Hyperlink(Inline i) : this() { Inlines.Add(i); } public Uri? NavigateUri { get; set; } public event Navigation.RequestNavigateEventHandler? RequestNavigate; public event RoutedEventHandler? Click;
        internal void Press() { Click?.Invoke(this, new RoutedEventArgs()); if (NavigateUri != null) RequestNavigate?.Invoke(this, new(NavigateUri, "")); }
    }
    public class TextElementCollection<T> : Collections.ObjectModel.Collection<T> where T : TextElement
    {
        private readonly DependencyObject _o; internal TextElementCollection(DependencyObject o) { _o = o; }
        private void Note() { switch (_o) { case TextBlock t: t.InlineChanged(); break; case TextElement e: e.Changed(); break; case FlowDocument d: d.Changed(); break; } }
        protected override void InsertItem(int i, T v) { v.Parent = _o; base.InsertItem(i, v); Note(); } protected override void RemoveItem(int i) { this[i].Parent = null; base.RemoveItem(i); Note(); } protected override void ClearItems() { foreach (var x in this) x.Parent = null; base.ClearItems(); Note(); }
        public void AddRange(Collections.IEnumerable e) { foreach (T x in e) Add(x); } public T? FirstInline => Count > 0 ? this[0] : null; public T? LastInline => Count > 0 ? this[^1] : null; public T? FirstBlock => FirstInline; public T? LastBlock => LastInline;
    }
    public class InlineCollection : TextElementCollection<Inline> { internal InlineCollection(DependencyObject o) : base(o) { } public void Add(string s) => Add(new Run(s)); public void Add(UIElement u) => Add(new InlineUIContainer(u)); }
    public class BlockCollection : TextElementCollection<Block> { internal BlockCollection(DependencyObject o) : base(o) { } }
    public abstract class Block : TextElement { public Thickness Margin { get; set; } public Thickness Padding { get; set; } public TextAlignment TextAlignment { get; set; } public double LineHeight { get; set; } = double.NaN; public Brush? BorderBrush { get; set; } public Thickness BorderThickness { get; set; } }
    public class Paragraph : Block { public Paragraph() { Inlines = new(this); Margin = new(0, 0, 0, 10); } public Paragraph(Inline i) : this() { Inlines.Add(i); } public InlineCollection Inlines { get; } public double TextIndent { get; set; } }
    public class Section : Block { public Section() { Blocks = new(this); } public BlockCollection Blocks { get; } }
    public class FlowDocument : FrameworkContentElement
    {
        public FlowDocument() { Blocks = new(this); } public BlockCollection Blocks { get; } public Thickness PagePadding { get; set; } public Brush? Background { get; set; } public Brush? Foreground { get; set; } public FontFamily? FontFamily { get; set; } public double FontSize { get; set; } = 16; public double PageWidth { get; set; } public double ColumnWidth { get; set; } public double LineHeight { get; set; } = double.NaN; public TextAlignment TextAlignment { get; set; }
        internal Action? Dirty; internal void Changed() => Dirty?.Invoke();
    }
}
namespace System.Windows.Navigation { public class RequestNavigateEventArgs(Uri u, string t) : RoutedEventArgs { public Uri Uri => u; public string Target => t; } public delegate void RequestNavigateEventHandler(object sender, RequestNavigateEventArgs e); }
