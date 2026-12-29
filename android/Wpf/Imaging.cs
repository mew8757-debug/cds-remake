using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace System.Windows.Media
{
    public readonly struct PixelFormat(string name, int bits) : IEquatable<PixelFormat>
    {
        internal string Name => name ?? "Default"; public int BitsPerPixel => bits;
        public bool Equals(PixelFormat o) => Name == o.Name; public override bool Equals(object? o) => o is PixelFormat p && Equals(p); public override int GetHashCode() => Name.GetHashCode();
        public static bool operator ==(PixelFormat a, PixelFormat b) => a.Name == b.Name; public static bool operator !=(PixelFormat a, PixelFormat b) => a.Name != b.Name; public override string ToString() => Name;
    }
    public static class PixelFormats
    {
        public static PixelFormat Bgra32 => new("Bgra32", 32); public static PixelFormat Pbgra32 => new("Pbgra32", 32); public static PixelFormat Bgr32 => new("Bgr32", 32); public static PixelFormat Bgr24 => new("Bgr24", 24);
        public static PixelFormat Rgb24 => new("Rgb24", 24); public static PixelFormat Gray8 => new("Gray8", 8); public static PixelFormat Indexed8 => new("Indexed8", 8); public static PixelFormat Default => default;
    }
}
namespace System.Windows.Media.Imaging
{
    [Flags] public enum BitmapCreateOptions { None = 0, PreservePixelFormat = 1, DelayCreation = 2, IgnoreColorProfile = 4, IgnoreImageCache = 8 }
    public enum BitmapCacheOption { Default, OnDemand = 0, OnLoad, None }
    public class BitmapPalette(IList<Color> c) { public IList<Color> Colors => c; }
    public static class BitmapPalettes { }

    /// <summary>점은 늘 32비트로 든다 — Bgra32(곧은 알파) · Pbgra32 · Bgr32. 다른 꼴은 만들 때 바꿔 담는다.</summary>
    public abstract class BitmapSource : ImageSource
    {
        internal int W, H; internal double DpiXv = 96, DpiYv = 96; internal uint[]? Px; internal PixelFormat Fmt = PixelFormats.Bgra32;
        private SKImage? _image; private long _pressure;
        internal virtual uint[] Pixels => Px ?? [];
        public virtual int PixelWidth => W; public virtual int PixelHeight => H; public virtual PixelFormat Format => Fmt; public virtual double DpiX => DpiXv; public virtual double DpiY => DpiYv;
        public BitmapPalette? Palette => null;
        public override double Width => PixelWidth * 96.0 / DpiX; public override double Height => PixelHeight * 96.0 / DpiY;
        internal void Drop() { _image?.Dispose(); _image = null; }
        ~BitmapSource() { if (_pressure > 0) GC.RemoveMemoryPressure(_pressure); }
        internal virtual SKImage? Image
        {
            get
            {
                if (_image != null) return _image;
                var px = Pixels; if (PixelWidth <= 0 || PixelHeight <= 0 || px.Length < PixelWidth * PixelHeight) return null;
                var info = new SKImageInfo(PixelWidth, PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
                var data = SKData.Create(info.BytesSize);
                unsafe
                {
                    var dst = new Span<uint>((void*)data.Data, PixelWidth * PixelHeight);
                    if (Format == PixelFormats.Pbgra32) px.AsSpan(0, dst.Length).CopyTo(dst);
                    else if (Format == PixelFormats.Bgr32) for (int i = 0; i < dst.Length; i++) dst[i] = px[i] | 0xFF000000;
                    else for (int i = 0; i < dst.Length; i++) dst[i] = Pre(px[i]);
                }
                _image = SKImage.FromPixels(info, data);
                if (_pressure == 0) { _pressure = info.BytesSize; GC.AddMemoryPressure(_pressure); }
                return _image;
            }
        }
        internal static uint Pre(uint c)
        {
            uint a = c >> 24; if (a == 255) return c; if (a == 0) return 0;
            uint rb = (c & 0xFF00FF) * a + 0x800080; rb = ((rb + ((rb >> 8) & 0xFF00FF)) >> 8) & 0xFF00FF;
            uint g = (c & 0x00FF00) * a + 0x8000; g = ((g + ((g >> 8) & 0x00FF00)) >> 8) & 0x00FF00; return (a << 24) | rb | g;
        }
        internal static uint UnPre(uint c)
        {
            uint a = c >> 24; if (a is 0 or 255) return a == 0 ? 0 : c;
            uint F(uint v) => Math.Min(255, (v * 255 + a / 2) / a); return (a << 24) | (F((c >> 16) & 255) << 16) | (F((c >> 8) & 255) << 8) | F(c & 255);
        }
        internal override void Draw(SKCanvas c, Rect at, BitmapScalingMode mode, SKPaint? paint) { if (Image is { } i) c.DrawImage(i, at.Sk, M.Sampling(mode), paint); }

        internal static uint[] FromBuffer(int w, int h, PixelFormat f, BitmapPalette? pal, ReadOnlySpan<byte> src, int stride)
        {
            var o = new uint[w * h]; int bpp = f.BitsPerPixel;
            for (int y = 0; y < h; y++)
            {
                var row = src.Slice(y * stride, Math.Min(stride, src.Length - y * stride));
                if (bpp == 32) MemoryMarshal.Cast<byte, uint>(row)[..w].CopyTo(o.AsSpan(y * w));
                else for (int x = 0; x < w; x++)
                        o[y * w + x] = f.Name switch
                        {
                            "Bgr24" => 0xFF000000u | (uint)(row[x * 3 + 2] << 16 | row[x * 3 + 1] << 8 | row[x * 3]), "Rgb24" => 0xFF000000u | (uint)(row[x * 3] << 16 | row[x * 3 + 1] << 8 | row[x * 3 + 2]),
                            "Indexed8" when pal != null => pal.Colors[row[x]] is var c ? (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B) : 0, _ => 0xFF000000u | (uint)(row[x] * 0x010101),
                        };
            }
            return o;
        }
        private static PixelFormat Kept(PixelFormat f) => f.BitsPerPixel == 32 ? f : PixelFormats.Bgr32;
        internal void Fill(int w, int h, double dx, double dy, PixelFormat f, BitmapPalette? pal, Array a, int stride)
        {
            W = w; H = h; DpiXv = dx > 0 ? dx : 96; DpiYv = dy > 0 ? dy : 96;
            Px = a is byte[] b ? FromBuffer(w, h, f, pal, b, stride) : WithBytes(a, s => FromBuffer(w, h, f, pal, s, stride)); Fmt = f == PixelFormats.Indexed8 ? PixelFormats.Bgra32 : Kept(f);
        }
        private delegate T SpanFunc<T>(ReadOnlySpan<byte> s);
        private static unsafe T WithBytes<T>(Array a, SpanFunc<T> f) { var g = GCHandle.Alloc(a, GCHandleType.Pinned); try { return f(new ReadOnlySpan<byte>((void*)g.AddrOfPinnedObject(), Buffer.ByteLength(a))); } finally { g.Free(); } }
        public static BitmapSource Create(int w, int h, double dx, double dy, PixelFormat f, BitmapPalette? pal, Array px, int stride) { var b = new CachedBitmap(); b.Fill(w, h, dx, dy, f, pal, px, stride); return b; }
        public void CopyPixels(Array dst, int stride, int offset) => CopyPixels(new Int32Rect(0, 0, PixelWidth, PixelHeight), dst, stride, offset);
        public unsafe void CopyPixels(Int32Rect r, Array dst, int stride, int offset)
        {
            if (r.IsEmpty) r = new(0, 0, PixelWidth, PixelHeight);
            int size = Buffer.ByteLength(dst), item = size / Math.Max(1, dst.Length);
            var g = GCHandle.Alloc(dst, GCHandleType.Pinned);
            try { Copy(r, new Span<byte>((void*)g.AddrOfPinnedObject(), size)[(offset * item)..], stride); } finally { g.Free(); }
        }
        public unsafe void CopyPixels(Int32Rect r, IntPtr dst, int size, int stride) { if (r.IsEmpty) r = new(0, 0, PixelWidth, PixelHeight); Copy(r, new Span<byte>((void*)dst, size), stride); }
        private void Copy(Int32Rect r, Span<byte> to, int stride)
        {
            var px = Pixels; int w = PixelWidth;
            for (int y = 0; y < r.Height; y++) MemoryMarshal.AsBytes(px.AsSpan((r.Y + y) * w + r.X, r.Width)).CopyTo(to[(y * stride)..]);
        }
    }
    internal sealed class CachedBitmap : BitmapSource { }

    public class WriteableBitmap : BitmapSource
    {
        private GCHandle _pin;
        public WriteableBitmap(int w, int h, double dx, double dy, PixelFormat f, BitmapPalette? p) { W = w; H = h; DpiXv = dx; DpiYv = dy; Fmt = f; Px = new uint[w * h]; }
        public WriteableBitmap(BitmapSource s) { W = s.PixelWidth; H = s.PixelHeight; DpiXv = s.DpiX; DpiYv = s.DpiY; Fmt = s.Format; Px = (uint[])s.Pixels.Clone(); }
        public int BackBufferStride => W * 4;
        public IntPtr BackBuffer { get { if (!_pin.IsAllocated) _pin = GCHandle.Alloc(Px, GCHandleType.Pinned); return _pin.AddrOfPinnedObject(); } }
        public void Lock() { } public bool TryLock(Duration d) => true; public void AddDirtyRect(Int32Rect r) { }
        public void Unlock() { if (_pin.IsAllocated) _pin.Free(); Drop(); Touch(); }
        public void WritePixels(Int32Rect r, Array src, int stride, int offset)
        {
            var g = GCHandle.Alloc(src, GCHandleType.Pinned);
            try { unsafe { int item = Buffer.ByteLength(src) / Math.Max(1, src.Length); Write(r, new ReadOnlySpan<byte>((void*)g.AddrOfPinnedObject(), Buffer.ByteLength(src))[(offset * item)..], stride); } } finally { g.Free(); }
        }
        public unsafe void WritePixels(Int32Rect r, IntPtr src, int size, int stride) => Write(r, new ReadOnlySpan<byte>((void*)src, size), stride);
        private void Write(Int32Rect r, ReadOnlySpan<byte> s, int stride) { for (int y = 0; y < r.Height; y++) s.Slice(y * stride, r.Width * 4).CopyTo(MemoryMarshal.AsBytes(Px.AsSpan((r.Y + y) * W + r.X, r.Width))); Drop(); Touch(); }
    }
    public class CroppedBitmap : BitmapSource
    {
        public CroppedBitmap(BitmapSource s, Int32Rect r)
        {
            if (r.IsEmpty) r = new(0, 0, s.PixelWidth, s.PixelHeight); if (r.X < 0 || r.Y < 0 || r.X + r.Width > s.PixelWidth || r.Y + r.Height > s.PixelHeight) throw new ArgumentException("자를 자리가 그림 밖이다");
            W = r.Width; H = r.Height; DpiXv = s.DpiX; DpiYv = s.DpiY; Fmt = s.Format; Px = new uint[W * H]; var from = s.Pixels; int w = s.PixelWidth; for (int y = 0; y < H; y++) Array.Copy(from, (r.Y + y) * w + r.X, Px, y * W, W);
        }
    }
    public class FormatConvertedBitmap : BitmapSource
    {
        public FormatConvertedBitmap(BitmapSource s, PixelFormat f, BitmapPalette? p, double t)
        {
            W = s.PixelWidth; H = s.PixelHeight; DpiXv = s.DpiX; DpiYv = s.DpiY; var from = s.Pixels; var sf = s.Format;
            if (f.BitsPerPixel != 32 && f != PixelFormats.Gray8 && f != PixelFormats.Bgr24) throw new NotSupportedException($"픽셀 형식 {f}");
            Fmt = f.BitsPerPixel == 32 ? f : PixelFormats.Bgr32;
            if (sf == Fmt && f.BitsPerPixel == 32) { Px = from; return; }
            Px = new uint[W * H];
            for (int i = 0; i < Px.Length; i++)
            {
                uint c = from[i]; c = sf == PixelFormats.Pbgra32 ? UnPre(c) : sf == PixelFormats.Bgr32 ? c | 0xFF000000 : c;
                if (f == PixelFormats.Gray8) { uint g = (((c >> 16) & 255) * 299 + ((c >> 8) & 255) * 587 + (c & 255) * 114) / 1000; c = 0xFF000000 | g * 0x010101; }
                Px[i] = Fmt == PixelFormats.Pbgra32 ? Pre(c) : Fmt == PixelFormats.Bgr32 ? c | 0xFF000000 : c;
            }
        }
    }
    public class TransformedBitmap : BitmapSource
    {
        public TransformedBitmap(BitmapSource s, Transform t)
        {
            var m = t.Value; var b = m.Bounds(new Rect(0, 0, s.PixelWidth, s.PixelHeight)); W = Math.Max(1, (int)Math.Round(b.Width)); H = Math.Max(1, (int)Math.Round(b.Height)); DpiXv = s.DpiX; DpiYv = s.DpiY; Fmt = PixelFormats.Pbgra32;
            var info = new SKImageInfo(W, H, SKColorType.Bgra8888, SKAlphaType.Premul); using var surf = SKSurface.Create(info); var c = surf.Canvas; c.Clear(); c.Translate((float)-b.X, (float)-b.Y); var k = m.Sk; c.Concat(in k);
            s.Draw(c, new Rect(0, 0, s.PixelWidth, s.PixelHeight), b.Width < s.PixelWidth ? BitmapScalingMode.HighQuality : BitmapScalingMode.Linear, null); Px = Grab(surf, info);
        }
        internal static unsafe uint[] Grab(SKSurface s, SKImageInfo info) { var px = new uint[info.Width * info.Height]; fixed (uint* p = px) s.ReadPixels(info, (IntPtr)p, info.RowBytes, 0, 0); return px; }
    }
    public class RenderTargetBitmap : BitmapSource
    {
        public RenderTargetBitmap(int w, int h, double dx, double dy, PixelFormat f) { W = w; H = h; DpiXv = dx; DpiYv = dy; Fmt = PixelFormats.Pbgra32; Px = new uint[w * h]; }
        public unsafe void Render(Visual v)
        {
            var info = new SKImageInfo(W, H, SKColorType.Bgra8888, SKAlphaType.Premul); using var surf = SKSurface.Create(info); var c = surf.Canvas; fixed (uint* p = Px) { using var old = SKImage.FromPixelCopy(info, (IntPtr)p); c.DrawImage(old, 0, 0); }
            c.Scale((float)(DpiXv / 96), (float)(DpiYv / 96)); v.Render(c, true); Px = TransformedBitmap.Grab(surf, info); Drop(); Touch();
        }
        public void Clear() { Array.Clear(Px!); Drop(); Touch(); }
    }
    internal static class Codec
    {
        internal static byte[] Read(Uri u)
        {
            string s = u.IsAbsoluteUri && u.IsFile ? u.LocalPath : u.OriginalString;
            if (s.StartsWith("pack://")) return CdsDroid.Platform.ReadResource(s); return File.ReadAllBytes(s);
        }
        internal static byte[] Read(Stream s) { using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
        internal static void Decode(byte[] data, BitmapSource to, int wantW = 0, int wantH = 0)
        {
            using var codec = SKCodec.Create(new MemoryStream(data)) ?? throw new NotSupportedException("그림을 풀지 못했습니다");
            Frame(codec, 0, to); (to.DpiXv, to.DpiYv) = Dpi(data);
            if (wantW > 0 || wantH > 0)
            {
                double k = wantW > 0 ? (double)wantW / to.W : (double)wantH / to.H; int w = wantW > 0 ? wantW : Math.Max(1, (int)Math.Round(to.W * k)), h = wantH > 0 ? wantH : Math.Max(1, (int)Math.Round(to.H * k));
                var t = new TransformedBitmap(to, new ScaleTransform((double)w / to.W, (double)h / to.H)); to.W = t.W; to.H = t.H; to.Px = t.Px; to.Fmt = PixelFormats.Pbgra32; to.Drop();
            }
        }
        internal static unsafe void Frame(SKCodec codec, int index, BitmapSource to)
        {
            var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul); var px = new uint[info.Width * info.Height];
            fixed (uint* p = px) { var r = codec.GetPixels(info, (IntPtr)p, new SKCodecOptions(index)); if (r is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) throw new NotSupportedException($"그림을 풀지 못했습니다 ({r})"); }
            to.W = info.Width; to.H = info.Height; to.Px = px; to.Fmt = PixelFormats.Bgra32; to.Drop();
        }
        private static (double, double) Dpi(byte[] d)
        {
            if (d.Length > 33 && d[0] == 0x89 && d[1] == 0x50)
                for (int at = 8; at + 12 <= d.Length;)
                {
                    int n = d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]; string t = Text.Encoding.ASCII.GetString(d, at + 4, 4); if (t == "IDAT" || n < 0) break;
                    if (t == "pHYs" && n >= 9 && d[at + 16] == 1) { int R(int i) => d[i] << 24 | d[i + 1] << 16 | d[i + 2] << 8 | d[i + 3]; double x = R(at + 8) * .0254, y = R(at + 12) * .0254; if (x > 1 && y > 1) return (Math.Round(x, 2), Math.Round(y, 2)); }
                    at += 12 + n;
                }
            return (96, 96);
        }
    }
    public class BitmapImage : BitmapSource
    {
        private bool _init, _done; private Uri? _uri; private Stream? _stream; public BitmapImage() { } public BitmapImage(Uri u) { _uri = u; Load(); }
        public Uri? UriSource { get => _uri; set { _uri = value; if (!_init) Load(); } } public Stream? StreamSource { get => _stream; set => _stream = value; } public BitmapCacheOption CacheOption { get; set; } public BitmapCreateOptions CreateOptions { get; set; }
        public int DecodePixelWidth { get; set; } public int DecodePixelHeight { get; set; } public Int32Rect SourceRect { get; set; }
        public void BeginInit() => _init = true; public void EndInit() { _init = false; Load(); }
        private void Load() { if (_done || _uri == null && _stream == null) return; _done = true; Codec.Decode(_stream != null ? Codec.Read(_stream) : Codec.Read(_uri!), this, DecodePixelWidth, DecodePixelHeight); }
    }
    public class BitmapFrame : BitmapSource
    {
        public static BitmapFrame Create(BitmapSource s) => new() { W = s.PixelWidth, H = s.PixelHeight, DpiXv = s.DpiX, DpiYv = s.DpiY, Px = s.Pixels, Fmt = s.Format };
        public static BitmapFrame Create(Uri u) { var f = new BitmapFrame(); Codec.Decode(Codec.Read(u), f); return f; } public static BitmapFrame Create(Stream s) { var f = new BitmapFrame(); Codec.Decode(Codec.Read(s), f); return f; }
        public static BitmapFrame Create(Uri u, BitmapCreateOptions o, BitmapCacheOption c) => Create(u); public static BitmapFrame Create(Stream s, BitmapCreateOptions o, BitmapCacheOption c) => Create(s);
    }
    public class BitmapDecoder
    {
        public ReadOnlyCollection<BitmapFrame> Frames { get; }
        internal BitmapDecoder(byte[] d) { var f = new BitmapFrame(); Codec.Decode(d, f); Frames = new([f]); }
        public static BitmapDecoder Create(Uri u, BitmapCreateOptions o, BitmapCacheOption c) => new(Codec.Read(u)); public static BitmapDecoder Create(Stream s, BitmapCreateOptions o, BitmapCacheOption c) => new(Codec.Read(s));
    }
    public class PngBitmapDecoder : BitmapDecoder { public PngBitmapDecoder(Stream s, BitmapCreateOptions o, BitmapCacheOption c) : base(Codec.Read(s)) { } public PngBitmapDecoder(Uri u, BitmapCreateOptions o, BitmapCacheOption c) : base(Codec.Read(u)) { } }
    public abstract class BitmapEncoder
    {
        public IList<BitmapFrame> Frames { get; set; } = []; internal virtual SKEncodedImageFormat Kind => SKEncodedImageFormat.Png; internal virtual int Quality => 100;
        public void Save(Stream to)
        {
            var f = Frames[0]; var info = new SKImageInfo(f.PixelWidth, f.PixelHeight, SKColorType.Bgra8888, f.Format == PixelFormats.Pbgra32 ? SKAlphaType.Premul : f.Format == PixelFormats.Bgr32 ? SKAlphaType.Opaque : SKAlphaType.Unpremul);
            unsafe { fixed (uint* p = f.Pixels) { using var pm = new SKPixmap(info, (IntPtr)p); using var d = pm.Encode(Kind, Quality); d.SaveTo(to); } }
        }
    }
    public class PngBitmapEncoder : BitmapEncoder { } public class JpegBitmapEncoder : BitmapEncoder { public int QualityLevel { get; set; } = 75; internal override SKEncodedImageFormat Kind => SKEncodedImageFormat.Jpeg; internal override int Quality => QualityLevel; }
    public class BmpBitmapEncoder : BitmapEncoder { } public class GifBitmapEncoder : BitmapEncoder { } public class TiffBitmapEncoder : BitmapEncoder { }
}
