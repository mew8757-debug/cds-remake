using System.Globalization;
using SkiaSharp;

namespace System.Windows
{
    public struct Vector(double x, double y) : IEquatable<Vector>
    {
        public double X { get; set; } = x; public double Y { get; set; } = y;
        public readonly double Length => Math.Sqrt(X * X + Y * Y);
        public readonly double LengthSquared => X * X + Y * Y;
        public static Vector operator +(Vector a, Vector b) => new(a.X + b.X, a.Y + b.Y);
        public static Vector operator -(Vector a, Vector b) => new(a.X - b.X, a.Y - b.Y);
        public static Vector operator -(Vector a) => new(-a.X, -a.Y);
        public static Vector operator *(Vector a, double k) => new(a.X * k, a.Y * k);
        public static Vector operator *(double k, Vector a) => new(a.X * k, a.Y * k);
        public static Vector operator /(Vector a, double k) => new(a.X / k, a.Y / k);
        public static bool operator ==(Vector a, Vector b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Vector a, Vector b) => !(a == b);
        public void Normalize() { double l = Length; if (l > 0) { X /= l; Y /= l; } }
        public readonly bool Equals(Vector o) => this == o;
        public override readonly bool Equals(object? o) => o is Vector v && this == v;
        public override readonly int GetHashCode() => HashCode.Combine(X, Y);
    }
    public struct Point(double x, double y) : IEquatable<Point>
    {
        public double X { get; set; } = x; public double Y { get; set; } = y;
        public static Vector operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
        public static Point operator +(Point a, Vector b) => new(a.X + b.X, a.Y + b.Y);
        public static Point operator -(Point a, Vector b) => new(a.X - b.X, a.Y - b.Y);
        public static bool operator ==(Point a, Point b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Point a, Point b) => !(a == b);
        public static explicit operator Vector(Point p) => new(p.X, p.Y);
        public void Offset(double dx, double dy) { X += dx; Y += dy; }
        public readonly bool Equals(Point o) => this == o;
        public override readonly bool Equals(object? o) => o is Point p && this == p;
        public override readonly int GetHashCode() => HashCode.Combine(X, Y);
        public override readonly string ToString() => string.Create(CultureInfo.InvariantCulture, $"{X},{Y}");
        internal readonly SKPoint Sk => new((float)X, (float)Y);
    }
    public struct Size(double w, double h) : IEquatable<Size>
    {
        public double Width { get; set; } = w; public double Height { get; set; } = h;
        public static Size Empty => new(double.NegativeInfinity, double.NegativeInfinity);
        public readonly bool IsEmpty => Width < 0;
        public static bool operator ==(Size a, Size b) => a.Width.Equals(b.Width) && a.Height.Equals(b.Height);
        public static bool operator !=(Size a, Size b) => !(a == b);
        public readonly bool Equals(Size o) => this == o;
        public override readonly bool Equals(object? o) => o is Size s && this == s;
        public override readonly int GetHashCode() => HashCode.Combine(Width, Height);
        public override readonly string ToString() => $"{Width},{Height}";
    }
    public struct Rect : IEquatable<Rect>
    {
        public Rect(double x, double y, double w, double h) { X = x; Y = y; Width = w; Height = h; }
        public Rect(Size s) : this(0, 0, s.Width, s.Height) { }
        public Rect(Point p, Size s) : this(p.X, p.Y, s.Width, s.Height) { }
        public Rect(Point a, Point b) : this(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) { }
        public double X { get; set; } public double Y { get; set; } public double Width { get; set; } public double Height { get; set; }
        public static Rect Empty => new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
        public readonly bool IsEmpty => Width < 0;
        public readonly double Left => X; public readonly double Top => Y;
        public readonly double Right => IsEmpty ? double.NegativeInfinity : X + Width; public readonly double Bottom => IsEmpty ? double.NegativeInfinity : Y + Height;
        public Size Size { readonly get => new(Width, Height); set { Width = value.Width; Height = value.Height; } }
        public Point Location { readonly get => new(X, Y); set { X = value.X; Y = value.Y; } }
        public readonly Point TopLeft => new(X, Y); public readonly Point TopRight => new(Right, Y);
        public readonly Point BottomLeft => new(X, Bottom); public readonly Point BottomRight => new(Right, Bottom);
        public readonly bool Contains(Point p) => !IsEmpty && p.X >= X && p.X <= Right && p.Y >= Y && p.Y <= Bottom;
        public readonly bool Contains(double x, double y) => Contains(new Point(x, y));
        public readonly bool Contains(Rect r) => !IsEmpty && r.X >= X && r.Y >= Y && r.Right <= Right && r.Bottom <= Bottom;
        public readonly bool IntersectsWith(Rect r) => !IsEmpty && !r.IsEmpty && r.Left <= Right && r.Right >= Left && r.Top <= Bottom && r.Bottom >= Top;
        public void Inflate(double w, double h) { X -= w; Y -= h; Width += 2 * w; Height += 2 * h; if (Width < 0 || Height < 0) this = Empty; }
        public void Offset(double x, double y) { X += x; Y += y; }
        public void Offset(Vector v) { X += v.X; Y += v.Y; }
        public void Intersect(Rect r) => this = Intersect(this, r);
        public void Union(Rect r) => this = Union(this, r);
        public void Union(Point p) => this = Union(this, new Rect(p, p));
        public static Rect Intersect(Rect a, Rect b)
        {
            if (!a.IntersectsWith(b)) return Empty;
            double l = Math.Max(a.X, b.X), t = Math.Max(a.Y, b.Y);
            return new(l, t, Math.Min(a.Right, b.Right) - l, Math.Min(a.Bottom, b.Bottom) - t);
        }
        public static Rect Union(Rect a, Rect b)
        {
            if (a.IsEmpty) return b; if (b.IsEmpty) return a;
            double l = Math.Min(a.X, b.X), t = Math.Min(a.Y, b.Y);
            return new(l, t, Math.Max(a.Right, b.Right) - l, Math.Max(a.Bottom, b.Bottom) - t);
        }
        public static bool operator ==(Rect a, Rect b) => a.X.Equals(b.X) && a.Y.Equals(b.Y) && a.Width.Equals(b.Width) && a.Height.Equals(b.Height);
        public static bool operator !=(Rect a, Rect b) => !(a == b);
        public readonly bool Equals(Rect o) => this == o;
        public override readonly bool Equals(object? o) => o is Rect r && this == r;
        public override readonly int GetHashCode() => HashCode.Combine(X, Y, Width, Height);
        public override readonly string ToString() => $"{X},{Y},{Width},{Height}";
        internal readonly SKRect Sk => new((float)X, (float)Y, (float)(X + Width), (float)(Y + Height));
    }
    public struct Int32Rect(int x, int y, int w, int h)
    {
        public int X { get; set; } = x; public int Y { get; set; } = y; public int Width { get; set; } = w; public int Height { get; set; } = h;
        public static Int32Rect Empty => default; public readonly bool IsEmpty => Width == 0 && Height == 0;
        public readonly bool HasArea => Width > 0 && Height > 0;
    }
    public struct Thickness : IEquatable<Thickness>
    {
        public Thickness(double all) : this(all, all, all, all) { }
        public Thickness(double l, double t, double r, double b) { Left = l; Top = t; Right = r; Bottom = b; }
        public double Left { get; set; } public double Top { get; set; } public double Right { get; set; } public double Bottom { get; set; }
        public static bool operator ==(Thickness a, Thickness b) => a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;
        public static bool operator !=(Thickness a, Thickness b) => !(a == b);
        public readonly bool Equals(Thickness o) => this == o;
        public override readonly bool Equals(object? o) => o is Thickness t && this == t;
        public override readonly int GetHashCode() => HashCode.Combine(Left, Top, Right, Bottom);
        internal readonly double W => Left + Right; internal readonly double H => Top + Bottom;
    }
    public struct CornerRadius
    {
        public CornerRadius(double all) : this(all, all, all, all) { }
        public CornerRadius(double tl, double tr, double br, double bl) { TopLeft = tl; TopRight = tr; BottomRight = br; BottomLeft = bl; }
        public double TopLeft { get; set; } public double TopRight { get; set; } public double BottomRight { get; set; } public double BottomLeft { get; set; }
        internal readonly bool Zero => TopLeft == 0 && TopRight == 0 && BottomRight == 0 && BottomLeft == 0;
    }
    public enum GridUnitType { Auto, Pixel, Star }
    public readonly struct GridLength(double v, GridUnitType t) : IEquatable<GridLength>
    {
        public GridLength(double v) : this(v, GridUnitType.Pixel) { }
        public double Value { get; } = v; public GridUnitType GridUnitType { get; } = t;
        public static GridLength Auto => new(1, GridUnitType.Auto);
        public bool IsAuto => GridUnitType == GridUnitType.Auto; public bool IsStar => GridUnitType == GridUnitType.Star; public bool IsAbsolute => GridUnitType == GridUnitType.Pixel;
        public bool Equals(GridLength o) => Value == o.Value && GridUnitType == o.GridUnitType;
        public override bool Equals(object? o) => o is GridLength g && Equals(g);
        public override int GetHashCode() => HashCode.Combine(Value, GridUnitType);
        public static bool operator ==(GridLength a, GridLength b) => a.Equals(b);
        public static bool operator !=(GridLength a, GridLength b) => !a.Equals(b);
    }
    public readonly struct Duration(TimeSpan t)
    {
        private readonly TimeSpan? _t = t;
        public bool HasTimeSpan => _t.HasValue; public TimeSpan TimeSpan => _t ?? throw new InvalidOperationException();
        public static Duration Automatic => default; public static Duration Forever => default;
        public static implicit operator Duration(TimeSpan t) => new(t);
    }
    public readonly struct DpiScale(double x, double y)
    {
        public double DpiScaleX => x; public double DpiScaleY => y; public double PixelsPerDip => y;
        public double PixelsPerInchX => 96 * x; public double PixelsPerInchY => 96 * y;
    }
    public readonly struct FontWeight(int w) : IEquatable<FontWeight>
    {
        internal int W => w == 0 ? 400 : w;
        public int ToOpenTypeWeight() => W;
        public static FontWeight FromOpenTypeWeight(int w) => new(w);
        public bool Equals(FontWeight o) => W == o.W; public override bool Equals(object? o) => o is FontWeight f && Equals(f); public override int GetHashCode() => W;
        public static bool operator ==(FontWeight a, FontWeight b) => a.W == b.W; public static bool operator !=(FontWeight a, FontWeight b) => a.W != b.W;
    }
    public static class FontWeights
    {
        public static FontWeight Thin => new(100); public static FontWeight Light => new(300); public static FontWeight Normal => new(400); public static FontWeight Regular => new(400);
        public static FontWeight Medium => new(500); public static FontWeight SemiBold => new(600); public static FontWeight DemiBold => new(600); public static FontWeight Bold => new(700);
        public static FontWeight ExtraBold => new(800); public static FontWeight Black => new(900); public static FontWeight Heavy => new(900);
    }
    public readonly struct FontStyle(int s) { internal bool Italic => s != 0; }
    public static class FontStyles { public static FontStyle Normal => default; public static FontStyle Italic => new(1); public static FontStyle Oblique => new(2); }
    public readonly struct FontStretch { } public static class FontStretches { public static FontStretch Normal => default; }

    public enum HorizontalAlignment { Left, Center, Right, Stretch }
    public enum VerticalAlignment { Top, Center, Bottom, Stretch }
    public enum Visibility : byte { Visible, Hidden, Collapsed }
    public enum TextAlignment { Left, Right, Center, Justify }
    public enum TextTrimming { None, CharacterEllipsis, WordEllipsis }
    public enum TextWrapping { WrapWithOverflow, NoWrap, Wrap }
    public enum LineStackingStrategy { BlockLineHeight, MaxHeight }
    public enum BaselineAlignment { Top, Center, Bottom, Baseline, TextTop, TextBottom, Subscript, Superscript }
    public enum FlowDirection { LeftToRight, RightToLeft }
    public enum ResizeMode { NoResize, CanMinimize, CanResize, CanResizeWithGrip }
    public enum SizeToContent { Manual, Width, Height, WidthAndHeight }
    public enum WindowState { Normal, Minimized, Maximized }
    public enum WindowStyle { None, SingleBorderWindow, ThreeDBorderWindow, ToolWindow }
    public enum WindowStartupLocation { Manual, CenterScreen, CenterOwner }
    public enum ShutdownMode : byte { OnLastWindowClose, OnMainWindowClose, OnExplicitShutdown }
    public enum MessageBoxButton { OK = 0, OKCancel = 1, YesNoCancel = 3, YesNo = 4 }
    public enum MessageBoxImage { None = 0, Error = 16, Hand = 16, Stop = 16, Question = 32, Exclamation = 48, Warning = 48, Asterisk = 64, Information = 64 }
    public enum MessageBoxResult { None = 0, OK = 1, Cancel = 2, Yes = 6, No = 7 }
    [Flags] public enum MessageBoxOptions { None = 0, DefaultDesktopOnly = 0x20000, RightAlign = 0x80000, RtlReading = 0x100000, ServiceNotification = 0x200000 }
    public static class TextDecorations { public static TextDecorationCollection Underline { get; } = new(); public static TextDecorationCollection Strikethrough { get; } = new(); }
    public class TextDecorationCollection { }
}

namespace System.Windows.Media
{
    public struct Color : IEquatable<Color>
    {
        public byte A { get; set; } public byte R { get; set; } public byte G { get; set; } public byte B { get; set; }
        public static Color FromArgb(byte a, byte r, byte g, byte b) => new() { A = a, R = r, G = g, B = b };
        public static Color FromRgb(byte r, byte g, byte b) => FromArgb(255, r, g, b);
        internal static Color U(uint v) => FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        public static bool operator ==(Color a, Color b) => a.A == b.A && a.R == b.R && a.G == b.G && a.B == b.B;
        public static bool operator !=(Color a, Color b) => !(a == b);
        public readonly bool Equals(Color o) => this == o;
        public override readonly bool Equals(object? o) => o is Color c && this == c;
        public override readonly int GetHashCode() => HashCode.Combine(A, R, G, B);
        public override readonly string ToString() => $"#{A:X2}{R:X2}{G:X2}{B:X2}";
        internal readonly SKColor Sk => new(R, G, B, A);
    }
    public static class ColorConverter
    {
        public static object ConvertFromString(string s)
        {
            s = s.Trim();
            if (s.StartsWith('#'))
            {
                string h = s[1..];
                if (h.Length is 3 or 4) h = string.Concat(h.Select(c => $"{c}{c}"));
                uint v = uint.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                if (h.Length == 6) v |= 0xFF000000;
                else if (h.Length != 8) throw new FormatException(s);
                return Color.U(v);
            }
            var p = typeof(Colors).GetProperty(s, Reflection.BindingFlags.Static | Reflection.BindingFlags.Public | Reflection.BindingFlags.IgnoreCase)
                    ?? throw new FormatException($"색을 못 읽음: {s}");
            return p.GetValue(null)!;
        }
    }
    public struct Matrix(double m11, double m12, double m21, double m22, double dx, double dy)
    {
        public double M11 { get; set; } = m11; public double M12 { get; set; } = m12; public double M21 { get; set; } = m21; public double M22 { get; set; } = m22;
        public double OffsetX { get; set; } = dx; public double OffsetY { get; set; } = dy;
        public static Matrix Identity => new(1, 0, 0, 1, 0, 0);
        public readonly bool IsIdentity => M11 == 1 && M12 == 0 && M21 == 0 && M22 == 1 && OffsetX == 0 && OffsetY == 0;
        public readonly Point Transform(Point p) => new(p.X * M11 + p.Y * M21 + OffsetX, p.X * M12 + p.Y * M22 + OffsetY);
        public readonly Vector Transform(Vector p) => new(p.X * M11 + p.Y * M21, p.X * M12 + p.Y * M22);
        public static Matrix Multiply(Matrix a, Matrix b) => a * b;
        public static Matrix operator *(Matrix a, Matrix b) => new(
            a.M11 * b.M11 + a.M12 * b.M21, a.M11 * b.M12 + a.M12 * b.M22,
            a.M21 * b.M11 + a.M22 * b.M21, a.M21 * b.M12 + a.M22 * b.M22,
            a.OffsetX * b.M11 + a.OffsetY * b.M21 + b.OffsetX, a.OffsetX * b.M12 + a.OffsetY * b.M22 + b.OffsetY);
        public readonly double Determinant => M11 * M22 - M12 * M21;
        public readonly bool HasInverse => Math.Abs(Determinant) > 1e-12;
        public void Invert()
        {
            double d = Determinant; if (Math.Abs(d) < 1e-12) throw new InvalidOperationException();
            this = new Matrix(M22 / d, -M12 / d, -M21 / d, M11 / d, (M21 * OffsetY - M22 * OffsetX) / d, (M12 * OffsetX - M11 * OffsetY) / d);
        }
        public void Translate(double x, double y) { OffsetX += x; OffsetY += y; }
        public void Scale(double x, double y) => this *= new Matrix(x, 0, 0, y, 0, 0);
        public void Rotate(double deg) { double a = deg * Math.PI / 180; this *= new Matrix(Math.Cos(a), Math.Sin(a), -Math.Sin(a), Math.Cos(a), 0, 0); }
        internal readonly Rect Bounds(Rect r)
        {
            if (r.IsEmpty) return r;
            Point a = Transform(r.TopLeft), b = Transform(r.TopRight), c = Transform(r.BottomLeft), d = Transform(r.BottomRight);
            double l = Math.Min(Math.Min(a.X, b.X), Math.Min(c.X, d.X)), t = Math.Min(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y));
            return new(l, t, Math.Max(Math.Max(a.X, b.X), Math.Max(c.X, d.X)) - l, Math.Max(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y)) - t);
        }
        internal readonly SKMatrix Sk => new((float)M11, (float)M21, (float)OffsetX, (float)M12, (float)M22, (float)OffsetY, 0, 0, 1);
    }
}
namespace System.IO { public class FileFormatException(string? m = null) : FormatException(m) { } }
