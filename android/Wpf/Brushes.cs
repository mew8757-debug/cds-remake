using System.Globalization;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using SkiaSharp;

namespace System.Windows.Media.Animation
{
    public abstract class Animatable : Freezable
    {
        public void BeginAnimation(DependencyProperty p, AnimationTimeline? a) => Clocks.Begin(this, p, a);
        public void BeginAnimation(DependencyProperty p, AnimationTimeline? a, HandoffBehavior h) => Clocks.Begin(this, p, a);
    }
}
namespace System.Windows.Media
{
    public enum Stretch { None, Fill, Uniform, UniformToFill }
    public enum TileMode { None = 0, FlipX = 1, FlipY = 2, FlipXY = 3, Tile = 4 }
    public enum AlignmentX { Left, Center, Right } public enum AlignmentY { Top, Center, Bottom }
    public enum BrushMappingMode { Absolute, RelativeToBoundingBox }
    public enum PenLineCap { Flat, Square, Round, Triangle } public enum PenLineJoin { Miter, Bevel, Round }
    public enum FillRule { EvenOdd, Nonzero } public enum SweepDirection { Counterclockwise, Clockwise }
    public enum GeometryCombineMode { Union, Intersect, Xor, Exclude }
    public enum BitmapScalingMode { Unspecified = 0, LowQuality = 1, Linear = 1, HighQuality = 2, Fant = 2, NearestNeighbor = 3 }
    public enum EdgeMode { Unspecified, Aliased }
    public enum GradientSpreadMethod { Pad, Reflect, Repeat }

    internal static class M
    {
        internal static DependencyProperty P<TOwner, T>(string name, T def, FrameworkPropertyMetadataOptions o = 0, PropertyChangedCallback? cb = null) =>
            DependencyProperty.Register(name, typeof(T), typeof(TOwner), new FrameworkPropertyMetadata(def, o, cb));
        internal static SKSamplingOptions Sampling(BitmapScalingMode m) => m switch
        {
            BitmapScalingMode.NearestNeighbor => new(SKFilterMode.Nearest),
            BitmapScalingMode.HighQuality => new(SKFilterMode.Linear, SKMipmapMode.Linear),
            _ => new(SKFilterMode.Linear),
        };
    }

    public abstract class Transform : GeneralTransform
    {
        public static Transform Identity { get; } = new MatrixTransform(Matrix.Identity);
        public abstract Matrix Value { get; }
        public override Point Transform_(Point p) => Value.Transform(p);
        public override GeneralTransform Inverse { get { var m = Value; m.Invert(); return new MatrixTransform(m); } }
        public override Rect TransformBounds(Rect r) => Value.Bounds(r);
        public static Transform Parse(string s) { var v = s.Split(',', ' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); return new MatrixTransform(new Matrix(v[0], v[1], v[2], v[3], v[4], v[5])); }
    }
    public abstract class GeneralTransform : Animatable
    {
        public abstract Point Transform_(Point p);
        public Point Transform(Point p) => Transform_(p);
        public abstract GeneralTransform Inverse { get; }
        public abstract Rect TransformBounds(Rect r);
        public bool TryTransform(Point p, out Point r) { r = Transform_(p); return true; }
    }
    public class MatrixTransform : Transform { public MatrixTransform() { Matrix = Matrix.Identity; } public MatrixTransform(Matrix m) { Matrix = m; } public Matrix Matrix { get; set; } public override Matrix Value => Matrix; }
    public class TranslateTransform : Transform
    {
        public static readonly DependencyProperty XProperty = M.P<TranslateTransform, double>("X", 0), YProperty = M.P<TranslateTransform, double>("Y", 0);
        public TranslateTransform() { } public TranslateTransform(double x, double y) { X = x; Y = y; }
        public double X { get => (double)GetValue(XProperty); set => SetValue(XProperty, value); } public double Y { get => (double)GetValue(YProperty); set => SetValue(YProperty, value); }
        public override Matrix Value => new(1, 0, 0, 1, X, Y);
    }
    public class ScaleTransform : Transform
    {
        public static readonly DependencyProperty ScaleXProperty = M.P<ScaleTransform, double>("ScaleX", 1), ScaleYProperty = M.P<ScaleTransform, double>("ScaleY", 1), CenterXProperty = M.P<ScaleTransform, double>("CenterX", 0), CenterYProperty = M.P<ScaleTransform, double>("CenterY", 0);
        public ScaleTransform() { } public ScaleTransform(double x, double y) { ScaleX = x; ScaleY = y; } public ScaleTransform(double x, double y, double cx, double cy) : this(x, y) { CenterX = cx; CenterY = cy; }
        public double ScaleX { get => (double)GetValue(ScaleXProperty); set => SetValue(ScaleXProperty, value); } public double ScaleY { get => (double)GetValue(ScaleYProperty); set => SetValue(ScaleYProperty, value); }
        public double CenterX { get => (double)GetValue(CenterXProperty); set => SetValue(CenterXProperty, value); } public double CenterY { get => (double)GetValue(CenterYProperty); set => SetValue(CenterYProperty, value); }
        public override Matrix Value => new(ScaleX, 0, 0, ScaleY, CenterX * (1 - ScaleX), CenterY * (1 - ScaleY));
    }
    public class RotateTransform : Transform
    {
        public static readonly DependencyProperty AngleProperty = M.P<RotateTransform, double>("Angle", 0), CenterXProperty = M.P<RotateTransform, double>("CenterX", 0), CenterYProperty = M.P<RotateTransform, double>("CenterY", 0);
        public RotateTransform() { } public RotateTransform(double a) { Angle = a; } public RotateTransform(double a, double cx, double cy) : this(a) { CenterX = cx; CenterY = cy; }
        public double Angle { get => (double)GetValue(AngleProperty); set => SetValue(AngleProperty, value); }
        public double CenterX { get => (double)GetValue(CenterXProperty); set => SetValue(CenterXProperty, value); } public double CenterY { get => (double)GetValue(CenterYProperty); set => SetValue(CenterYProperty, value); }
        public override Matrix Value { get { var m = new Matrix(1, 0, 0, 1, -CenterX, -CenterY); m.Rotate(Angle); m.Translate(CenterX, CenterY); return m; } }
    }
    public class SkewTransform : Transform
    {
        public SkewTransform() { } public SkewTransform(double x, double y) { AngleX = x; AngleY = y; } public double AngleX { get; set; } public double AngleY { get; set; }
        public override Matrix Value => new(1, Math.Tan(AngleY * Math.PI / 180), Math.Tan(AngleX * Math.PI / 180), 1, 0, 0);
    }
    public class TransformCollection : FreezableCollection<Transform> { }
    public class TransformGroup : Transform
    {
        public TransformGroup() { Children = new(); Children.Use(this); }
        public TransformCollection Children { get; set; }
        public override Matrix Value { get { var m = Matrix.Identity; foreach (var t in Children) m *= t.Value; return m; } }
    }

    // ── 붓 ──
    public abstract class Brush : Animatable
    {
        public static readonly DependencyProperty OpacityProperty = M.P<Brush, double>("Opacity", 1);
        public double Opacity { get => (double)GetValue(OpacityProperty); set => SetValue(OpacityProperty, value); }
        public Transform? Transform { get; set; } public Transform? RelativeTransform { get; set; }
        /// <summary>붓을 칠에 싣는다. 칠할 것이 없으면 false.</summary>
        internal abstract bool Load(SKPaint paint, Rect box);
        public new Brush Clone() => (Brush)base.Clone();
    }
    public sealed class SolidColorBrush : Brush
    {
        public static readonly DependencyProperty ColorProperty = M.P<SolidColorBrush, Color>("Color", Colors.Transparent);
        public SolidColorBrush() { } public SolidColorBrush(Color c) { Color = c; }
        public Color Color { get => (Color)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }
        internal static int Clear; internal override bool Load(SKPaint p, Rect box) { Clear++; var c = Color; p.Shader = null; p.Color = c.Sk.WithAlpha((byte)Math.Round(c.A * Math.Clamp(Opacity, 0, 1))); return p.Color.Alpha > 0; }
        public override string ToString() => Color.ToString();
    }
    public class GradientStop(Color c, double o) { public GradientStop() : this(default, 0) { } public Color Color { get; set; } = c; public double Offset { get; set; } = o; }
    public class GradientStopCollection : FreezableCollection<GradientStop> { }
    public abstract class GradientBrush : Brush
    {
        public GradientStopCollection GradientStops { get; set; } = []; public GradientSpreadMethod SpreadMethod { get; set; } public BrushMappingMode MappingMode { get; set; } = BrushMappingMode.RelativeToBoundingBox;
        internal (SKColor[], float[]) Stops() { var s = GradientStops.OrderBy(x => x.Offset).ToArray(); return (s.Select(x => x.Color.Sk).ToArray(), s.Select(x => (float)x.Offset).ToArray()); }
        internal SKPoint Map(Point p, Rect b) => MappingMode == BrushMappingMode.Absolute ? p.Sk : new((float)(b.X + p.X * b.Width), (float)(b.Y + p.Y * b.Height));
        internal SKShaderTileMode Tile => SpreadMethod switch { GradientSpreadMethod.Reflect => SKShaderTileMode.Mirror, GradientSpreadMethod.Repeat => SKShaderTileMode.Repeat, _ => SKShaderTileMode.Clamp };
    }
    public class LinearGradientBrush : GradientBrush
    {
        public LinearGradientBrush() { }
        public LinearGradientBrush(Color a, Color b, double angle) { GradientStops.Add(new(a, 0)); GradientStops.Add(new(b, 1)); double r = angle * Math.PI / 180; StartPoint = new(0, 0); EndPoint = new(Math.Cos(r), Math.Sin(r)); }
        public LinearGradientBrush(Color a, Color b, Point s, Point e) { GradientStops.Add(new(a, 0)); GradientStops.Add(new(b, 1)); StartPoint = s; EndPoint = e; }
        public LinearGradientBrush(GradientStopCollection g, Point s, Point e) { GradientStops = g; StartPoint = s; EndPoint = e; }
        public LinearGradientBrush(GradientStopCollection g, double angle) { GradientStops = g; double r = angle * Math.PI / 180; EndPoint = new(Math.Cos(r), Math.Sin(r)); StartPoint = default; }
        public Point StartPoint { get; set; } = new(0, 0); public Point EndPoint { get; set; } = new(1, 1);
        internal override bool Load(SKPaint p, Rect b) { if (GradientStops.Count == 0) return false; var (c, o) = Stops(); p.Color = SKColors.Black.WithAlpha((byte)(255 * Opacity)); p.Shader = SKShader.CreateLinearGradient(Map(StartPoint, b), Map(EndPoint, b), c, o, Tile); return true; }
    }
    public class RadialGradientBrush : GradientBrush
    {
        public RadialGradientBrush() { } public RadialGradientBrush(Color a, Color b) { GradientStops.Add(new(a, 0)); GradientStops.Add(new(b, 1)); } public RadialGradientBrush(GradientStopCollection g) { GradientStops = g; }
        public Point Center { get; set; } = new(.5, .5); public Point GradientOrigin { get; set; } = new(.5, .5); public double RadiusX { get; set; } = .5; public double RadiusY { get; set; } = .5;
        internal override bool Load(SKPaint p, Rect b)
        {
            if (GradientStops.Count == 0) return false; var (c, o) = Stops(); p.Color = SKColors.Black.WithAlpha((byte)(255 * Opacity));
            var at = Map(Center, b); double rx = RadiusX, ry = RadiusY; if (MappingMode != BrushMappingMode.Absolute) { rx *= b.Width; ry *= b.Height; }
            if (rx <= 0 || ry <= 0) return false;
            p.Shader = SKShader.CreateRadialGradient(new(0, 0), 1, c, o, Tile, SKMatrix.CreateScale((float)rx, (float)ry).PostConcat(SKMatrix.CreateTranslation(at.X, at.Y))); return true;
        }
    }
    public abstract class TileBrush : Brush
    {
        public Stretch Stretch { get; set; } = Stretch.Fill; public TileMode TileMode { get; set; } public AlignmentX AlignmentX { get; set; } = AlignmentX.Center; public AlignmentY AlignmentY { get; set; } = AlignmentY.Center;
        public Rect Viewport { get; set; } = new(0, 0, 1, 1); public BrushMappingMode ViewportUnits { get; set; } = BrushMappingMode.RelativeToBoundingBox;
        public Rect Viewbox { get; set; } = new(0, 0, 1, 1); public BrushMappingMode ViewboxUnits { get; set; } = BrushMappingMode.RelativeToBoundingBox;
        internal abstract Rect ContentBox { get; }
        internal abstract void Paint(SKCanvas c, BitmapScalingMode mode);
        internal BitmapScalingMode Mode => (BitmapScalingMode)GetValue(RenderOptions.BitmapScalingModeProperty);
        internal override bool Load(SKPaint p, Rect box)
        {
            var full = ContentBox; if (full.IsEmpty || full.Width <= 0 || full.Height <= 0 || box.Width <= 0 || box.Height <= 0) return false;
            Rect vb = ViewboxUnits == BrushMappingMode.Absolute ? Viewbox : new(full.X + Viewbox.X * full.Width, full.Y + Viewbox.Y * full.Height, Viewbox.Width * full.Width, Viewbox.Height * full.Height);
            Rect vp = ViewportUnits == BrushMappingMode.Absolute ? Viewport : new(box.X + Viewport.X * box.Width, box.Y + Viewport.Y * box.Height, Viewport.Width * box.Width, Viewport.Height * box.Height);
            if (vb.Width <= 0 || vb.Height <= 0 || vp.Width <= 0 || vp.Height <= 0) return false;
            double sx = vp.Width / vb.Width, sy = vp.Height / vb.Height;
            if (Stretch == Stretch.None) sx = sy = 1; else if (Stretch == Stretch.Uniform) sx = sy = Math.Min(sx, sy); else if (Stretch == Stretch.UniformToFill) sx = sy = Math.Max(sx, sy);
            double ox = vp.X + (vp.Width - vb.Width * sx) * (int)AlignmentX / 2, oy = vp.Y + (vp.Height - vb.Height * sy) * (int)AlignmentY / 2;
            using var rec = new SKPictureRecorder();
            var c = rec.BeginRecording(vp.Sk);
            c.ClipRect(vp.Sk);
            c.Translate((float)ox, (float)oy); c.Scale((float)sx, (float)sy); c.Translate((float)-vb.X, (float)-vb.Y);
            Paint(c, Mode);
            using var pic = rec.EndRecording();
            var tx = TileMode switch { TileMode.None => SKShaderTileMode.Decal, TileMode.FlipX or TileMode.FlipXY => SKShaderTileMode.Mirror, _ => SKShaderTileMode.Repeat };
            var ty = TileMode switch { TileMode.None => SKShaderTileMode.Decal, TileMode.FlipY or TileMode.FlipXY => SKShaderTileMode.Mirror, _ => SKShaderTileMode.Repeat };
            p.Shader = SKShader.CreatePicture(pic, tx, ty, Mode == BitmapScalingMode.NearestNeighbor ? SKFilterMode.Nearest : SKFilterMode.Linear, SKMatrix.Identity, vp.Sk);
            p.Color = SKColors.Black.WithAlpha((byte)(255 * Math.Clamp(Opacity, 0, 1)));
            return true;
        }
    }
    public class ImageBrush : TileBrush
    {
        public ImageBrush() { } public ImageBrush(ImageSource s) { ImageSource = s; }
        public static readonly DependencyProperty ImageSourceProperty = M.P<ImageBrush, ImageSource?>("ImageSource", null);
        public ImageSource? ImageSource { get => (ImageSource?)GetValue(ImageSourceProperty); set => SetValue(ImageSourceProperty, value); }
        internal override Rect ContentBox => ImageSource is { } s ? new(0, 0, s.Width, s.Height) : Rect.Empty;
        internal override void Paint(SKCanvas c, BitmapScalingMode m) => ImageSource!.Draw(c, ContentBox, m, null);
    }
    public class DrawingBrush : TileBrush
    {
        public DrawingBrush() { } public DrawingBrush(Drawing d) { Drawing = d; } private Drawing? _d;
        public Drawing? Drawing { get => _d; set { _d = value; value?.Use(this); Touch(); } }
        internal override Rect ContentBox => Drawing?.Bounds ?? Rect.Empty;
        internal override void Paint(SKCanvas c, BitmapScalingMode m) => Drawing!.Draw(new DrawingContext(c) { Mode = m });
    }
    public class VisualBrush : TileBrush
    {
        public VisualBrush() { } public VisualBrush(Visual v) { Visual = v; } public Visual? Visual { get; set; }
        internal override Rect ContentBox => Visual is UIElement u ? new(u.RenderSize) : Rect.Empty;
        internal override void Paint(SKCanvas c, BitmapScalingMode m) => Visual!.Render(c, false);
    }

    public class DoubleCollection : FreezableCollection<double> { public DoubleCollection() { } public DoubleCollection(IEnumerable<double> v) { foreach (var x in v) Add(x); } public static DoubleCollection Parse(string s) => new(s.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(x => double.Parse(x, CultureInfo.InvariantCulture))); }
    public class PointCollection : FreezableCollection<Point> { public PointCollection() { } public PointCollection(int n) { } public PointCollection(IEnumerable<Point> p) { foreach (var x in p) Add(x); } }
    public class DashStyle(IEnumerable<double>? d, double o) { public DashStyle() : this(null, 0) { } public DoubleCollection Dashes { get; set; } = d == null ? new() : new(d); public double Offset { get; set; } = o; }
    public static class DashStyles { public static DashStyle Solid { get; } = new(); public static DashStyle Dash { get; } = new([2, 2], 1); public static DashStyle Dot { get; } = new([0, 2], 0); public static DashStyle DashDot { get; } = new([2, 2, 0, 2], 1); }
    public class Pen : Animatable
    {
        public Pen() { } public Pen(Brush? b, double t) { Brush = b; Thickness = t; }
        public Brush? Brush { get; set; } public double Thickness { get; set; } = 1; public DashStyle DashStyle { get; set; } = DashStyles.Solid;
        public PenLineCap StartLineCap { get; set; } public PenLineCap EndLineCap { get; set; } public PenLineCap DashCap { get; set; } public PenLineJoin LineJoin { get; set; } public double MiterLimit { get; set; } = 10;
        internal bool Load(SKPaint p, Rect box)
        {
            if (Brush == null || Thickness <= 0 || !Brush.Load(p, box)) return false;
            p.Style = SKPaintStyle.Stroke; p.StrokeWidth = (float)Thickness; p.StrokeMiter = (float)MiterLimit;
            p.StrokeCap = StartLineCap == PenLineCap.Round || EndLineCap == PenLineCap.Round || DashCap == PenLineCap.Round ? SKStrokeCap.Round : StartLineCap == PenLineCap.Square ? SKStrokeCap.Square : SKStrokeCap.Butt;
            p.StrokeJoin = LineJoin switch { PenLineJoin.Round => SKStrokeJoin.Round, PenLineJoin.Bevel => SKStrokeJoin.Bevel, _ => SKStrokeJoin.Miter };
            if (DashStyle.Dashes.Count > 0)
            {
                var d = DashStyle.Dashes.Select(x => (float)Math.Max(x * Thickness, .01)).ToList(); if (d.Count % 2 == 1) d.AddRange(d.ToArray());
                p.PathEffect = SKPathEffect.CreateDash(d.ToArray(), (float)(DashStyle.Offset * Thickness));
            }
            return true;
        }
    }

    // ── 도형 ──
    public abstract class Geometry : Animatable
    {
        public Transform? Transform { get; set; }
        internal abstract SKPath Build();
        internal SKPath Path() { var p = Build(); if (Transform is { } t && !t.Value.IsIdentity) p.Transform(t.Value.Sk); return p; }
        public virtual Rect Bounds { get { using var p = Path(); var b = p.TightBounds; return p.IsEmpty ? Rect.Empty : new(b.Left, b.Top, b.Width, b.Height); } }
        public static Geometry Parse(string s)
        {
            bool nonzero = false; s = s.Trim(); if (s.StartsWith("F1")) { nonzero = true; s = s[2..]; } else if (s.StartsWith("F0")) s = s[2..];
            var p = SKPath.ParseSvgPathData(s); if (p == null) throw new FormatException(s); p.FillType = nonzero ? SKPathFillType.Winding : SKPathFillType.EvenOdd; return new PathGeometry { Raw = p };
        }
        public bool FillContains(Point p) { using var x = Path(); return x.Contains((float)p.X, (float)p.Y); }
        public bool StrokeContains(Pen n, Point p) { using var x = Path(); using var k = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = (float)Math.Max(n.Thickness, 6) }; using var o = k.GetFillPath(x); return o != null && o.Contains((float)p.X, (float)p.Y); }
        public static PathGeometry Combine(Geometry a, Geometry b, GeometryCombineMode m, Transform? t)
        {
            using var x = a.Path(); using var y = b.Path();
            return new PathGeometry { Raw = x.Op(y, m switch { GeometryCombineMode.Union => SKPathOp.Union, GeometryCombineMode.Intersect => SKPathOp.Intersect, GeometryCombineMode.Xor => SKPathOp.Xor, _ => SKPathOp.Difference }) };
        }
        public static Geometry Empty { get; } = new PathGeometry();
    }
    public class PathGeometry : Geometry { internal SKPath? Raw; internal override SKPath Build() => Raw == null ? new SKPath() : new SKPath(Raw); }
    public class RectangleGeometry : Geometry
    {
        public RectangleGeometry() { } public RectangleGeometry(Rect r) { Rect = r; } public RectangleGeometry(Rect r, double x, double y) { Rect = r; RadiusX = x; RadiusY = y; }
        public static readonly DependencyProperty RectProperty = M.P<RectangleGeometry, Rect>("Rect", default);
        public Rect Rect { get => (Rect)GetValue(RectProperty); set => SetValue(RectProperty, value); } public double RadiusX { get; set; } public double RadiusY { get; set; }
        internal override SKPath Build() { var p = new SKPath(); if (!Rect.IsEmpty) { if (RadiusX > 0 || RadiusY > 0) p.AddRoundRect(Rect.Sk, (float)RadiusX, (float)RadiusY); else p.AddRect(Rect.Sk); } return p; }
        public override Rect Bounds => Transform is { } t ? t.Value.Bounds(Rect) : Rect;
    }
    public class EllipseGeometry : Geometry
    {
        public EllipseGeometry() { } public EllipseGeometry(Point c, double x, double y) { Center = c; RadiusX = x; RadiusY = y; } public EllipseGeometry(Rect r) : this(new(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width / 2, r.Height / 2) { }
        public Point Center { get; set; } public double RadiusX { get; set; } public double RadiusY { get; set; }
        internal override SKPath Build() { var p = new SKPath(); p.AddOval(new((float)(Center.X - RadiusX), (float)(Center.Y - RadiusY), (float)(Center.X + RadiusX), (float)(Center.Y + RadiusY))); return p; }
    }
    public class LineGeometry(Point a, Point b) : Geometry { public Point StartPoint { get; set; } = a; public Point EndPoint { get; set; } = b; internal override SKPath Build() { var p = new SKPath(); p.MoveTo(StartPoint.Sk); p.LineTo(EndPoint.Sk); return p; } }
    public class GeometryCollection : FreezableCollection<Geometry> { }
    public class GeometryGroup : Geometry
    {
        public GeometryGroup() { Children = new(); Children.Use(this); } public GeometryCollection Children { get; set; } public FillRule FillRule { get; set; }
        internal override SKPath Build() { var p = new SKPath { FillType = FillRule == FillRule.Nonzero ? SKPathFillType.Winding : SKPathFillType.EvenOdd }; foreach (var g in Children) { using var c = g.Path(); p.AddPath(c); } return p; }
    }
    public class CombinedGeometry(GeometryCombineMode m, Geometry a, Geometry b) : Geometry { internal override SKPath Build() => Combine(a, b, m, null).Build(); }
    public class StreamGeometry : Geometry
    {
        internal SKPath Raw = new(); public FillRule FillRule { get; set; }
        internal override SKPath Build() => new(Raw) { FillType = FillRule == FillRule.Nonzero ? SKPathFillType.Winding : SKPathFillType.EvenOdd };
        public StreamGeometryContext Open() { Raw = new(); return new(this); }
    }
    public sealed class StreamGeometryContext(StreamGeometry g) : IDisposable
    {
        private bool _close;
        private void End() { if (_close) g.Raw.Close(); _close = false; }
        public void BeginFigure(Point p, bool isFilled, bool isClosed) { End(); g.Raw.MoveTo(p.Sk); _close = isClosed; }
        public void LineTo(Point p, bool isStroked, bool isSmoothJoin) => g.Raw.LineTo(p.Sk);
        public void PolyLineTo(IList<Point> ps, bool stroked, bool smooth) { foreach (var p in ps) g.Raw.LineTo(p.Sk); }
        public void BezierTo(Point a, Point b, Point c, bool s, bool j) => g.Raw.CubicTo(a.Sk, b.Sk, c.Sk);
        public void QuadraticBezierTo(Point a, Point b, bool s, bool j) => g.Raw.QuadTo(a.Sk, b.Sk);
        public void ArcTo(Point p, Size r, double rot, bool large, SweepDirection d, bool s, bool j) => g.Raw.ArcTo(new((float)r.Width, (float)r.Height), (float)rot, large ? SKPathArcSize.Large : SKPathArcSize.Small, d == SweepDirection.Clockwise ? SKPathDirection.Clockwise : SKPathDirection.CounterClockwise, p.Sk);
        public void Close() { End(); g.Touch(); } public void Dispose() => Close();
    }

    // ── 그림 ──
    public abstract class Drawing : Animatable { public abstract Rect Bounds { get; } internal abstract void Draw(DrawingContext dc); }
    public class DrawingCollection : FreezableCollection<Drawing> { }
    public class DrawingGroup : Drawing
    {
        public DrawingGroup() { Children = new(); Children.Use(this); } public DrawingCollection Children { get; set; } public Transform? Transform { get; set; } public Geometry? ClipGeometry { get; set; } public double Opacity { get; set; } = 1;
        public override Rect Bounds { get { var r = Rect.Empty; foreach (var d in Children) r = Rect.Union(r, d.Bounds); return Transform is { } t ? t.Value.Bounds(r) : r; } }
        internal override void Draw(DrawingContext dc) { int n = 0; if (Transform != null) { dc.PushTransform(Transform); n++; } if (ClipGeometry != null) { dc.PushClip(ClipGeometry); n++; } if (Opacity < 1) { dc.PushOpacity(Opacity); n++; } foreach (var d in Children) d.Draw(dc); while (n-- > 0) dc.Pop(); }
    }
    public class GeometryDrawing(Brush? b, Pen? p, Geometry? g) : Drawing
    {
        public GeometryDrawing() : this(null, null, null) { } public Brush? Brush { get; set; } = b; public Pen? Pen { get; set; } = p; public Geometry? Geometry { get; set; } = g;
        public override Rect Bounds { get { var r = Geometry?.Bounds ?? Rect.Empty; if (Pen is { Brush: not null } q && !r.IsEmpty) r.Inflate(q.Thickness / 2, q.Thickness / 2); return r; } }
        internal override void Draw(DrawingContext dc) { if (Geometry != null) dc.DrawGeometry(Brush, Pen, Geometry); }
    }
    public class ImageDrawing(ImageSource? s, Rect r) : Drawing { public ImageSource? ImageSource { get; set; } = s; public Rect Rect { get; set; } = r; public override Rect Bounds => Rect; internal override void Draw(DrawingContext dc) { if (ImageSource != null) dc.DrawImage(ImageSource, Rect); } }

    public abstract class ImageSource : Animatable
    {
        public abstract double Width { get; } public abstract double Height { get; }
        internal abstract void Draw(SKCanvas c, Rect at, BitmapScalingMode mode, SKPaint? paint);
    }
    public class DrawingImage : ImageSource
    {
        public DrawingImage() { } public DrawingImage(Drawing d) { Drawing = d; } public Drawing? Drawing { get; set; }
        public override double Width => Drawing?.Bounds.Width ?? 0; public override double Height => Drawing?.Bounds.Height ?? 0;
        internal override void Draw(SKCanvas c, Rect at, BitmapScalingMode m, SKPaint? p)
        {
            if (Drawing == null) return; var b = Drawing.Bounds; if (b.IsEmpty || b.Width <= 0 || b.Height <= 0) return;
            c.Save(); c.Translate((float)at.X, (float)at.Y); c.Scale((float)(at.Width / b.Width), (float)(at.Height / b.Height)); c.Translate((float)-b.X, (float)-b.Y); Drawing.Draw(new DrawingContext(c) { Mode = m }); c.Restore();
        }
    }

    public class DrawingContext : IDisposable
    {
        internal readonly SKCanvas C; internal BitmapScalingMode Mode; internal bool Aliased; internal Action? OnClose; private readonly Stack<int> _saves = new();
        internal DrawingContext(SKCanvas c) { C = c; }
        private SKPaint Paint() => new() { IsAntialias = !Aliased, Style = SKPaintStyle.Fill };
        private static bool Upright(Rect r) => r.X == Math.Floor(r.X) && r.Y == Math.Floor(r.Y);
        public void DrawRectangle(Brush? b, Pen? pen, Rect r)
        {
            if (r.IsEmpty) return;
            if (b != null) { using var p = Paint(); if (b.Load(p, r)) C.DrawRect(r.Sk, p); p.Shader?.Dispose(); }
            if (pen != null) { using var p = Paint(); if (pen.Load(p, r)) C.DrawRect(r.Sk, p); }
        }
        public void DrawRoundedRectangle(Brush? b, Pen? pen, Rect r, double x, double y)
        {
            if (r.IsEmpty) return;
            if (b != null) { using var p = Paint(); if (b.Load(p, r)) C.DrawRoundRect(r.Sk, (float)x, (float)y, p); }
            if (pen != null) { using var p = Paint(); if (pen.Load(p, r)) C.DrawRoundRect(r.Sk, (float)x, (float)y, p); }
        }
        public void DrawEllipse(Brush? b, Pen? pen, Point c, double x, double y)
        {
            var r = new Rect(c.X - x, c.Y - y, 2 * x, 2 * y);
            if (b != null) { using var p = Paint(); if (b.Load(p, r)) C.DrawOval(r.Sk, p); }
            if (pen != null) { using var p = Paint(); if (pen.Load(p, r)) C.DrawOval(r.Sk, p); }
        }
        public void DrawLine(Pen? pen, Point a, Point b) { if (pen == null) return; using var p = Paint(); if (pen.Load(p, new Rect(a, b))) C.DrawLine(a.Sk, b.Sk, p); }
        public void DrawGeometry(Brush? b, Pen? pen, Geometry g)
        {
            using var path = g.Path(); if (path.IsEmpty) return; var q = path.Bounds; var r = new Rect(q.Left, q.Top, q.Width, q.Height);
            if (b != null) { using var p = Paint(); if (b.Load(p, r)) C.DrawPath(path, p); }
            if (pen != null) { using var p = Paint(); if (pen.Load(p, r)) C.DrawPath(path, p); }
        }
        public void DrawImage(ImageSource? s, Rect r) { if (s != null && !r.IsEmpty) s.Draw(C, r, Mode, null); }
        public void DrawDrawing(Drawing d) => d.Draw(this);
        public void DrawText(FormattedText t, Point at) { C.Save(); C.Translate((float)at.X, (float)at.Y); t.Layout().Paint(C, 0); C.Restore(); }
        public void PushClip(Geometry g) { _saves.Push(C.Save()); if (g is RectangleGeometry { RadiusX: 0, RadiusY: 0, Transform: null } r) C.ClipRect(r.Rect.Sk, SKClipOperation.Intersect, true); else { using var p = g.Path(); C.ClipPath(p, SKClipOperation.Intersect, true); } }
        public void PushOpacity(double o) => _saves.Push(C.SaveLayer(new SKPaint { Color = SKColors.Black.WithAlpha((byte)(255 * Math.Clamp(o, 0, 1))) }));
        public void PushTransform(Transform t) { _saves.Push(C.Save()); var m = t.Value.Sk; C.Concat(in m); }
        public void Pop() { if (_saves.Count > 0) C.RestoreToCount(_saves.Pop()); }
        public void Close() { while (_saves.Count > 0) Pop(); OnClose?.Invoke(); OnClose = null; } void IDisposable.Dispose() => Close();
    }
    public static class RenderOptions
    {
        public static readonly DependencyProperty BitmapScalingModeProperty = DependencyProperty.RegisterAttached("BitmapScalingMode", typeof(BitmapScalingMode), typeof(RenderOptions), new FrameworkPropertyMetadata(BitmapScalingMode.Unspecified, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty EdgeModeProperty = DependencyProperty.RegisterAttached("EdgeMode", typeof(EdgeMode), typeof(RenderOptions), new FrameworkPropertyMetadata(EdgeMode.Unspecified, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
        public static void SetBitmapScalingMode(DependencyObject d, BitmapScalingMode m) => d.SetValue(BitmapScalingModeProperty, m); public static BitmapScalingMode GetBitmapScalingMode(DependencyObject d) => (BitmapScalingMode)d.GetValue(BitmapScalingModeProperty);
        public static void SetEdgeMode(DependencyObject d, EdgeMode m) => d.SetValue(EdgeModeProperty, m); public static EdgeMode GetEdgeMode(DependencyObject d) => (EdgeMode)d.GetValue(EdgeModeProperty);
        public static Interop.RenderMode ProcessRenderMode { get; set; }
    }
    public abstract class CacheMode { }
    public class BitmapCache : CacheMode { public BitmapCache() { } public BitmapCache(double s) { RenderAtScale = s; } public double RenderAtScale { get; set; } = 1; public bool SnapsToDevicePixels { get; set; } public bool EnableClearType { get; set; } }
}
namespace System.Windows.Interop { public enum RenderMode { Default, SoftwareOnly } }
namespace System.Windows.Media.Effects
{
    public abstract class Effect : Animatable { internal abstract SKImageFilter? Filter(); }
    public enum KernelType { Gaussian, Box } public enum RenderingBias { Performance, Quality }
    public class BlurEffect : Effect
    {
        public static readonly DependencyProperty RadiusProperty = M.P<BlurEffect, double>("Radius", 5); public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); } public KernelType KernelType { get; set; } public RenderingBias RenderingBias { get; set; }
        internal override SKImageFilter? Filter() => Radius <= 0 ? null : SKImageFilter.CreateBlur((float)Radius / 3, (float)Radius / 3);
    }
    public class DropShadowEffect : Effect
    {
        public static readonly DependencyProperty BlurRadiusProperty = M.P<DropShadowEffect, double>("BlurRadius", 5), OpacityProperty = M.P<DropShadowEffect, double>("Opacity", 1), ShadowDepthProperty = M.P<DropShadowEffect, double>("ShadowDepth", 5), ColorProperty = M.P<DropShadowEffect, Color>("Color", Colors.Black);
        public double BlurRadius { get => (double)GetValue(BlurRadiusProperty); set => SetValue(BlurRadiusProperty, value); } public double Opacity { get => (double)GetValue(OpacityProperty); set => SetValue(OpacityProperty, value); }
        public double ShadowDepth { get => (double)GetValue(ShadowDepthProperty); set => SetValue(ShadowDepthProperty, value); } public Color Color { get => (Color)GetValue(ColorProperty); set => SetValue(ColorProperty, value); } public double Direction { get; set; } = 315; public RenderingBias RenderingBias { get; set; }
        internal override SKImageFilter Filter() { double a = Direction * Math.PI / 180; float s = (float)BlurRadius / 3; return SKImageFilter.CreateDropShadow((float)(Math.Cos(a) * ShadowDepth), (float)(-Math.Sin(a) * ShadowDepth), s, s, Color.Sk.WithAlpha((byte)(Color.A * Math.Clamp(Opacity, 0, 1)))); }
    }
}
