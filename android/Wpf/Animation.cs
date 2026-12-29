using System.Diagnostics;
using System.Windows.Markup;
namespace System.Windows.Media.Animation
{
    public enum FillBehavior { HoldEnd, Stop } public enum EasingMode { EaseIn, EaseOut, EaseInOut } public enum HandoffBehavior { SnapshotAndReplace, Compose }
    public interface IEasingFunction { double Ease(double t); }
    public abstract class EasingFunctionBase : Freezable, IEasingFunction
    {
        public EasingMode EasingMode { get; set; } = EasingMode.EaseOut; protected abstract double EaseInCore(double t);
        public double Ease(double t) => EasingMode switch { EasingMode.EaseIn => EaseInCore(t), EasingMode.EaseOut => 1 - EaseInCore(1 - t), _ => t < .5 ? EaseInCore(t * 2) / 2 : 1 - EaseInCore((1 - t) * 2) / 2 };
    }
    public class CubicEase : EasingFunctionBase { protected override double EaseInCore(double t) => t * t * t; } public class QuadraticEase : EasingFunctionBase { protected override double EaseInCore(double t) => t * t; } public class SineEase : EasingFunctionBase { protected override double EaseInCore(double t) => 1 - Math.Sin(Math.PI / 2 * (1 - t)); }
    public class BackEase : EasingFunctionBase { public double Amplitude { get; set; } = 1; protected override double EaseInCore(double t) => t * t * t - t * Amplitude * Math.Sin(Math.PI * t); }
    public class ExponentialEase : EasingFunctionBase { public double Exponent { get; set; } = 2; protected override double EaseInCore(double t) => (Math.Exp(Exponent * t) - 1) / (Math.Exp(Exponent) - 1); }
    public readonly struct RepeatBehavior(double n) { internal double N => n == 0 ? 1 : n; public static RepeatBehavior Forever => new(double.PositiveInfinity); }
    public readonly struct KeyTime(TimeSpan t) { public TimeSpan TimeSpan => t; public static KeyTime FromTimeSpan(TimeSpan t) => new(t); public static implicit operator KeyTime(TimeSpan t) => new(t); }
    public abstract class Timeline : Freezable
    {
        public Duration Duration { get; set; } public TimeSpan? BeginTime { get; set; } = TimeSpan.Zero; public bool AutoReverse { get; set; } public RepeatBehavior RepeatBehavior { get; set; } = new(1); public FillBehavior FillBehavior { get; set; } public double SpeedRatio { get; set; } = 1; public event EventHandler? Completed; internal void Finish() => Completed?.Invoke(this, EventArgs.Empty); internal virtual TimeSpan Natural => TimeSpan.FromSeconds(1); internal TimeSpan Span => Duration.HasTimeSpan ? Duration.TimeSpan : Natural;
    }
    public abstract class AnimationTimeline : Timeline { internal abstract object At(double k, object? origin); }
    public class DoubleAnimation : AnimationTimeline
    {
        public DoubleAnimation() { } public DoubleAnimation(double to, Duration d) { To = to; Duration = d; } public DoubleAnimation(double from, double to, Duration d) : this(to, d) { From = from; } public DoubleAnimation(double from, double to, Duration d, FillBehavior f) : this(from, to, d) { FillBehavior = f; }
        public double? From { get; set; } public double? To { get; set; } public double? By { get; set; } public IEasingFunction? EasingFunction { get; set; } internal override object At(double k, object? o) { double a = From ?? (o is double d && !double.IsNaN(d) ? d : 0), b = To ?? (By is { } y ? a + y : (double)(o ?? 0.0)); if (EasingFunction != null) k = EasingFunction.Ease(k); return a + (b - a) * k; }
    }
    public class ColorAnimation : AnimationTimeline
    {
        public ColorAnimation() { } public ColorAnimation(Color to, Duration d) { To = to; Duration = d; } public ColorAnimation(Color from, Color to, Duration d) : this(to, d) { From = from; } public Color? From { get; set; } public Color? To { get; set; } public IEasingFunction? EasingFunction { get; set; }
        internal override object At(double k, object? o) { var a = From ?? (Color)o!; var b = To ?? (Color)o!; if (EasingFunction != null) k = EasingFunction.Ease(k); byte L(byte x, byte y) => (byte)Math.Round(x + (y - x) * k); return Color.FromArgb(L(a.A, b.A), L(a.R, b.R), L(a.G, b.G), L(a.B, b.B)); }
    }
    public abstract class ColorKeyFrame(Color c, KeyTime t) { public Color Value => c; public KeyTime KeyTime => t; } public class DiscreteColorKeyFrame(Color c, KeyTime t) : ColorKeyFrame(c, t) { } public class LinearColorKeyFrame(Color c, KeyTime t) : ColorKeyFrame(c, t) { } public class ColorKeyFrameCollection : List<ColorKeyFrame> { public new int Add(ColorKeyFrame f) { base.Add(f); return Count - 1; } }
    public class ColorAnimationUsingKeyFrames : AnimationTimeline
    {
        public ColorKeyFrameCollection KeyFrames { get; } = []; internal override TimeSpan Natural => KeyFrames.Count == 0 ? TimeSpan.Zero : KeyFrames.Max(f => f.KeyTime.TimeSpan);
        internal override object At(double k, object? o) { double now = k * Span.TotalSeconds; var v = (Color)o!; foreach (var f in KeyFrames.OrderBy(f => f.KeyTime.TimeSpan)) if (f.KeyTime.TimeSpan.TotalSeconds <= now + 1e-6) v = f.Value; return v; }
    }
    internal static class Clocks
    {
        private sealed class Clock { public DependencyObject D; public DependencyProperty P; public AnimationTimeline A; public object? Origin; public long Start; } private static readonly List<Clock> Live = []; internal static bool Any => Live.Count > 0;
        internal static void Begin(DependencyObject d, DependencyProperty p, AnimationTimeline? a)
        {
            Live.RemoveAll(c => ReferenceEquals(c.D, d) && c.P == p); if (a == null) { d.ClearAnimated(p); return; } var o = d.GetValue(p); var k = new Clock { D = d, P = p, A = a, Origin = o, Start = Stopwatch.GetTimestamp() }; Live.Add(k); if (a.BeginTime is not { Ticks: > 0 }) d.SetAnimated(p, a.At(0, o));
        }
        internal static void Tick()
        {
            if (Live.Count == 0) return; long now = Stopwatch.GetTimestamp();
            foreach (var c in Live.ToArray())
            {
                double t = (now - c.Start) / (double)Stopwatch.Frequency - (c.A.BeginTime?.TotalSeconds ?? 0); if (t < 0) continue; t *= c.A.SpeedRatio; double len = Math.Max(c.A.Span.TotalSeconds, 1e-6), whole = c.A.AutoReverse ? 2 * len : len; bool end = t >= whole * c.A.RepeatBehavior.N;
                double k; if (end) k = c.A.AutoReverse ? 0 : 1; else { double u = t % whole; k = u <= len ? u / len : 2 - u / len; }
                if (end) { Live.Remove(c); if (c.A.FillBehavior == FillBehavior.Stop) c.D.ClearAnimated(c.P); else c.D.SetAnimated(c.P, c.A.At(k, c.Origin)); c.A.Finish(); } else c.D.SetAnimated(c.P, c.A.At(k, c.Origin));
            }
        }
    }
}
