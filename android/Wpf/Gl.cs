using System.Reflection; using System.Runtime.InteropServices; using SkiaSharp;
namespace CdsDroid;

/// <summary>EGL 화면과 GLES3 문맥 — 게임 실(스레드) 하나가 가진다. 안드로이드도, 화면 없는 리눅스 시험도 같은 코드로 돈다.</summary>
public static unsafe class Gl
{
    private const string Lib = "cdsegl";
    [DllImport(Lib)] private static extern nint eglGetDisplay(nint id);
    [DllImport(Lib)] private static extern nint eglGetProcAddress([MarshalAs(UnmanagedType.LPStr)] string name);
    [DllImport(Lib)] private static extern uint eglInitialize(nint d, out int major, out int minor);
    [DllImport(Lib)] private static extern uint eglChooseConfig(nint d, int[] attribs, nint[] configs, int size, out int count);
    [DllImport(Lib)] private static extern uint eglBindAPI(uint api);
    [DllImport(Lib)] private static extern nint eglCreateContext(nint d, nint config, nint share, int[] attribs);
    [DllImport(Lib)] private static extern nint eglCreateWindowSurface(nint d, nint config, nint window, int[] attribs);
    [DllImport(Lib)] private static extern nint eglCreatePbufferSurface(nint d, nint config, int[] attribs);
    [DllImport(Lib)] private static extern uint eglMakeCurrent(nint d, nint draw, nint read, nint context);
    [DllImport(Lib)] private static extern uint eglSwapBuffers(nint d, nint surface);
    [DllImport(Lib)] private static extern uint eglSwapInterval(nint d, int interval);
    [DllImport(Lib)] private static extern uint eglDestroySurface(nint d, nint surface);
    [DllImport(Lib)] private static extern int eglGetError();
    static Gl() => NativeLibrary.SetDllImportResolver(typeof(Gl).Assembly, (name, asm, path) =>
    {
        if (name != Lib) return 0;
        foreach (var n in new[] { "libEGL.so.1", "libEGL.so" }) if (NativeLibrary.TryLoad(n, out var h)) return h;
        return 0;
    });

    private static nint _display, _config, _context, _idle, _surface; public static GRContext? Skia { get; private set; }
    private static SKSurface? _screen; private static GRBackendRenderTarget? _target; private static int _w, _h; public static bool Ready => Skia != null; public static string Name { get; private set; } = "";

    /// <summary>문맥을 만든다(창 없이도 된다 — 1x1 자리로 붙들어 둔다).</summary>
    public static void Start(bool surfaceless = false)
    {
        if (_context != 0) return;
        if (surfaceless) { var get = (delegate* unmanaged<uint, nint, int*, nint>)eglGetProcAddress("eglGetPlatformDisplayEXT"); if (get != null) _display = get(0x31DD, 0, null); }
        if (_display == 0) _display = eglGetDisplay(0);
        if (_display == 0 || eglInitialize(_display, out _, out _) == 0) throw new InvalidOperationException($"EGL 을 열지 못했습니다 (0x{eglGetError():X})");
        eglBindAPI(0x30A0);
        var configs = new nint[1]; int n = 0;
        foreach (int type in new[] { 0x0004 | 0x0001, 0x0001 }) { eglChooseConfig(_display, [0x3024, 8, 0x3023, 8, 0x3022, 8, 0x3021, 8, 0x3026, 8, 0x3040, 0x40, 0x3033, type, 0x3038], configs, 1, out n); if (n > 0) break; }
        if (n == 0) throw new InvalidOperationException("쓸 수 있는 화면 형식이 없습니다");
        _config = configs[0]; _context = eglCreateContext(_display, _config, 0, [0x3098, 3, 0x3038]);
        if (_context == 0) throw new InvalidOperationException($"OpenGL ES 3 을 열지 못했습니다 (0x{eglGetError():X})");
        _idle = eglCreatePbufferSurface(_display, _config, [0x3057, 16, 0x3056, 16, 0x3038]);
        eglMakeCurrent(_display, _idle, _idle, _context);
        Load(); Name = Marshal.PtrToStringUTF8(GetString(0x1F01)) ?? "";
        var face = GRGlInterface.CreateGles(s => eglGetProcAddress(s)) ?? throw new InvalidOperationException("Skia 가 OpenGL ES 를 받지 않습니다");
        Skia = GRContext.CreateGl(face) ?? throw new InvalidOperationException("Skia GPU 문맥을 열지 못했습니다"); Skia.SetResourceCacheLimit(192L << 20);
    }
    /// <summary>창(ANativeWindow)을 건다. 0 이면 화면 밖 판을 만든다.</summary>
    public static void Attach(nint window, int w, int h)
    {
        Start(); Detach(); _surface = window != 0 ? eglCreateWindowSurface(_display, _config, window, [0x3038]) : eglCreatePbufferSurface(_display, _config, [0x3057, w, 0x3056, h, 0x3038]);
        if (_surface == 0) throw new InvalidOperationException($"화면을 걸지 못했습니다 (0x{eglGetError():X})");
        eglMakeCurrent(_display, _surface, _surface, _context); eglSwapInterval(_display, 1); _w = w; _h = h; Skia!.ResetContext();
        _target = new GRBackendRenderTarget(w, h, 0, 8, new GRGlFramebufferInfo(0, 0x8058)); _screen = SKSurface.Create(Skia, _target, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
        if (_screen == null) throw new InvalidOperationException("화면 판을 만들지 못했습니다");
    }
    public static void Detach() { _screen?.Dispose(); _screen = null; _target?.Dispose(); _target = null; if (_surface == 0) return; eglMakeCurrent(_display, _idle, _idle, _context); eglDestroySurface(_display, _surface); _surface = 0; Skia?.ResetContext(); }
    public static SKCanvas? Begin() => _screen?.Canvas;
    public static void End() { if (_screen == null) return; _screen.Flush(); Skia!.Flush(); if (eglSwapBuffers(_display, _surface) == 0) Platform.Log($"[EGL] 내보내기 실패 0x{eglGetError():X}"); }
    /// <summary>지금 화면을 그림으로 — 시험용.</summary>
    public static SKBitmap Shot() { var b = new SKBitmap(new SKImageInfo(_w, _h, SKColorType.Rgba8888, SKAlphaType.Premul)); _screen!.ReadPixels(b.Info, b.GetPixels(), b.RowBytes, 0, 0); return b; }

    // ── GLES3 ──
    private static delegate* unmanaged<int, nint> GetString;
    private static delegate* unmanaged<int, uint*, void> genTex, delTex, genFbo, delFbo, genBuf, delBuf, genVao; private static delegate* unmanaged<int, uint, void> bindTex, bindFbo, bindBuf; private static delegate* unmanaged<int, void> activeTex, clear, enable, disable;
    private static delegate* unmanaged<int, int, int, void> texParam, drawArrays; private static delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void> texImage, texSub; private static delegate* unmanaged<int, int, void> pixelStore;
    private static delegate* unmanaged<int, int, int, uint, int, void> fboTex; private static delegate* unmanaged<int, int> fboStatus; private static delegate* unmanaged<int> getError;
    private static delegate* unmanaged<int, int, int, int, void> viewport; private static delegate* unmanaged<float, float, float, float, void> clearColor; private static delegate* unmanaged<int, int, int, int, int, int, void*, void> readPixels;
    private static delegate* unmanaged<int, nint, void*, int, void> bufData; private static delegate* unmanaged<int, uint, uint, void> bindBase; private static delegate* unmanaged<uint, void> bindVao, useProgram, compile, link, delShader, delProgram, bindSampler1;
    private static delegate* unmanaged<int, uint> createShader; private static delegate* unmanaged<uint> createProgram; private static delegate* unmanaged<uint, int, byte**, int*, void> shaderSource; private static delegate* unmanaged<uint, uint, void> attach, bindSampler;
    private static delegate* unmanaged<uint, int, int*, void> getShader, getProgram; private static delegate* unmanaged<uint, int, int*, byte*, void> shaderLog, programLog; private static delegate* unmanaged<uint, byte*, int> uniformAt; private static delegate* unmanaged<int, int, void> uniform1i; private static delegate* unmanaged<int, float, void> uniform1f;
    private static delegate* unmanaged<uint, byte*, uint> blockAt; private static delegate* unmanaged<uint, uint, uint, void> blockBind; private static delegate* unmanaged<byte, byte, byte, byte, void> colorMask; private static delegate* unmanaged<int, int*, void> getInt;
    private static nint P(string n) { nint p = eglGetProcAddress(n); if (p == 0) throw new EntryPointNotFoundException(n); return p; }
    private static void Load()
    {
        GetString = (delegate* unmanaged<int, nint>)P("glGetString"); genTex = (delegate* unmanaged<int, uint*, void>)P("glGenTextures"); delTex = (delegate* unmanaged<int, uint*, void>)P("glDeleteTextures"); genFbo = (delegate* unmanaged<int, uint*, void>)P("glGenFramebuffers"); delFbo = (delegate* unmanaged<int, uint*, void>)P("glDeleteFramebuffers"); genBuf = (delegate* unmanaged<int, uint*, void>)P("glGenBuffers"); delBuf = (delegate* unmanaged<int, uint*, void>)P("glDeleteBuffers"); genVao = (delegate* unmanaged<int, uint*, void>)P("glGenVertexArrays");
        bindTex = (delegate* unmanaged<int, uint, void>)P("glBindTexture"); bindFbo = (delegate* unmanaged<int, uint, void>)P("glBindFramebuffer"); bindBuf = (delegate* unmanaged<int, uint, void>)P("glBindBuffer"); activeTex = (delegate* unmanaged<int, void>)P("glActiveTexture"); clear = (delegate* unmanaged<int, void>)P("glClear"); enable = (delegate* unmanaged<int, void>)P("glEnable"); disable = (delegate* unmanaged<int, void>)P("glDisable");
        texParam = (delegate* unmanaged<int, int, int, void>)P("glTexParameteri"); drawArrays = (delegate* unmanaged<int, int, int, void>)P("glDrawArrays"); texImage = (delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void>)P("glTexImage2D"); texSub = (delegate* unmanaged<int, int, int, int, int, int, int, int, void*, void>)P("glTexSubImage2D"); pixelStore = (delegate* unmanaged<int, int, void>)P("glPixelStorei");
        fboTex = (delegate* unmanaged<int, int, int, uint, int, void>)P("glFramebufferTexture2D"); fboStatus = (delegate* unmanaged<int, int>)P("glCheckFramebufferStatus"); getError = (delegate* unmanaged<int>)P("glGetError"); viewport = (delegate* unmanaged<int, int, int, int, void>)P("glViewport"); clearColor = (delegate* unmanaged<float, float, float, float, void>)P("glClearColor"); readPixels = (delegate* unmanaged<int, int, int, int, int, int, void*, void>)P("glReadPixels");
        bufData = (delegate* unmanaged<int, nint, void*, int, void>)P("glBufferData"); bindBase = (delegate* unmanaged<int, uint, uint, void>)P("glBindBufferBase"); bindVao = (delegate* unmanaged<uint, void>)P("glBindVertexArray"); useProgram = (delegate* unmanaged<uint, void>)P("glUseProgram"); compile = (delegate* unmanaged<uint, void>)P("glCompileShader"); link = (delegate* unmanaged<uint, void>)P("glLinkProgram"); delShader = (delegate* unmanaged<uint, void>)P("glDeleteShader"); delProgram = (delegate* unmanaged<uint, void>)P("glDeleteProgram");
        createShader = (delegate* unmanaged<int, uint>)P("glCreateShader"); createProgram = (delegate* unmanaged<uint>)P("glCreateProgram"); shaderSource = (delegate* unmanaged<uint, int, byte**, int*, void>)P("glShaderSource"); attach = (delegate* unmanaged<uint, uint, void>)P("glAttachShader"); bindSampler = (delegate* unmanaged<uint, uint, void>)P("glBindSampler");
        getShader = (delegate* unmanaged<uint, int, int*, void>)P("glGetShaderiv"); getProgram = (delegate* unmanaged<uint, int, int*, void>)P("glGetProgramiv"); shaderLog = (delegate* unmanaged<uint, int, int*, byte*, void>)P("glGetShaderInfoLog"); programLog = (delegate* unmanaged<uint, int, int*, byte*, void>)P("glGetProgramInfoLog"); uniformAt = (delegate* unmanaged<uint, byte*, int>)P("glGetUniformLocation"); uniform1i = (delegate* unmanaged<int, int, void>)P("glUniform1i"); uniform1f = (delegate* unmanaged<int, float, void>)P("glUniform1f");
        blockAt = (delegate* unmanaged<uint, byte*, uint>)P("glGetUniformBlockIndex"); blockBind = (delegate* unmanaged<uint, uint, uint, void>)P("glUniformBlockBinding"); colorMask = (delegate* unmanaged<byte, byte, byte, byte, void>)P("glColorMask"); getInt = (delegate* unmanaged<int, int*, void>)P("glGetIntegerv");
    }
    /// <summary>동영상이 그려 넣을 빈 텍스처 번호.</summary>
    public static uint NewTexture() { uint id; genTex(1, &id); return id; } public static void FreeTexture(uint id) { delTex(1, &id); Skia?.ResetContext(); }
    public static int MaxUnits { get { int n = 0; getInt(0x8872, &n); return n; } }
    public enum Kind { Rgba8, R8, R8U, Rg16U, R32U, Rgba16U, Rgba32F }
    private static (int In, int Fmt, int Type) Form(Kind k) => k switch { Kind.Rgba8 => (0x8058, 0x1908, 0x1401), Kind.R8 => (0x8229, 0x1903, 0x1401), Kind.R8U => (0x8232, 0x8D94, 0x1401), Kind.Rg16U => (0x823A, 0x8228, 0x1403), Kind.R32U => (0x8236, 0x8D94, 0x1405), Kind.Rgba16U => (0x8D76, 0x8D99, 0x1403), _ => (0x8814, 0x1908, 0x1406) };

    /// <summary>그림(텍스처) 하나. 밉은 레벨마다 따로 넣는다.</summary>
    public sealed class Tex(Kind kind, bool linear = false) : IDisposable
    {
        public uint Id; private int _w, _h; private readonly Dictionary<int, (int, int)> _have = [];
        public void Set<T>(ReadOnlySpan<T> data, int w, int h, int level = 0, int top = 0) where T : unmanaged
        {
            if (Id == 0) { uint id; genTex(1, &id); Id = id; }
            activeTex(0x84C0); bindTex(0x0DE1, Id); var f = Form(kind); bindBuf(0x88EC, 0); pixelStore(0x0CF5, 1); pixelStore(0x0CF2, 0); pixelStore(0x0CF3, 0); pixelStore(0x0CF4, 0);
            fixed (T* p = data) { if (_have.TryGetValue(level, out var had) && had == (w, h)) texSub(0x0DE1, level, 0, 0, w, h, f.Fmt, f.Type, p); else { texImage(0x0DE1, level, f.In, w, h, 0, f.Fmt, f.Type, p); _have[level] = (w, h); } }
            texParam(0x0DE1, 0x813D, top); texParam(0x0DE1, 0x2800, linear ? 0x2601 : 0x2600); texParam(0x0DE1, 0x2801, linear ? top > 0 ? 0x2703 : 0x2601 : top > 0 ? 0x2700 : 0x2600); texParam(0x0DE1, 0x2802, 0x812F); texParam(0x0DE1, 0x2803, 0x812F); _w = w; _h = h; Skia?.ResetContext();
        }
        /// <summary>BGRA 점들을 올린다 — GLES 는 RGBA 만 받으므로 빨강과 파랑을 바꾼다.</summary>
        public void SetBgra(ReadOnlySpan<uint> px, int w, int h, int level = 0, int top = 0) { var t = new uint[w * h]; for (int i = 0; i < t.Length; i++) { uint c = px[i]; t[i] = (c & 0xFF00FF00) | ((c >> 16) & 0xFF) | ((c & 0xFF) << 16); } Set<uint>(t, w, h, level, top); }
        public void Bind(int unit) { activeTex(0x84C0 + unit); bindTex(0x0DE1, Id); bindSampler((uint)unit, 0); }
        public void Dispose() { if (Id == 0) return; uint id = Id; delTex(1, &id); Id = 0; _have.Clear(); }
    }
    /// <summary>그려 넣는 판 — 맨 윗줄이 텍스처의 0 줄이다.</summary>
    public sealed class Target : IDisposable
    {
        private uint _fbo, _tex; public int Width, Height; private GRBackendTexture? _back;
        public Target(int w, int h) { Width = w; Height = h; uint t, f; genTex(1, &t); _tex = t; activeTex(0x84C0); bindTex(0x0DE1, t); texImage(0x0DE1, 0, 0x8058, w, h, 0, 0x1908, 0x1401, null); texParam(0x0DE1, 0x2801, 0x2601); texParam(0x0DE1, 0x2800, 0x2601); texParam(0x0DE1, 0x2802, 0x812F); texParam(0x0DE1, 0x2803, 0x812F); texParam(0x0DE1, 0x813D, 0); genFbo(1, &f); _fbo = f; bindFbo(0x8D40, f); fboTex(0x8D40, 0x8CE0, 0x0DE1, t, 0); int s = fboStatus(0x8D40); if (s != 0x8CD5) throw new InvalidOperationException($"그릴 판을 만들지 못했습니다 0x{s:X}"); _back = new GRBackendTexture(w, h, false, new GRGlTextureInfo(0x0DE1, t, 0x8058)); }
        public void Use() { bindFbo(0x8D40, _fbo); viewport(0, 0, Width, Height); foreach (int c in new[] { 0x0BE2, 0x0C11, 0x0B90, 0x0B71, 0x0B44, 0x0BD0 }) disable(c); colorMask(1, 1, 1, 1); }
        public SKImage Image() => SKImage.FromTexture(Skia!, _back!, GRSurfaceOrigin.TopLeft, SKColorType.Rgba8888, SKAlphaType.Opaque);
        public byte[] Read() { Use(); var b = new byte[Width * Height * 4]; bindBuf(0x88EB, 0); pixelStore(0x0D05, 1); fixed (byte* p = b) readPixels(0, 0, Width, Height, 0x1908, 0x1401, p); for (int i = 0; i < b.Length; i += 4) (b[i], b[i + 2]) = (b[i + 2], b[i]); Skia!.ResetContext(); return b; }
        public void Dispose() { _back?.Dispose(); _back = null; if (_tex == 0) return; uint t = _tex, f = _fbo; delFbo(1, &f); delTex(1, &t); _tex = _fbo = 0; }
    }
    /// <summary>화면을 다 덮는 셰이더 하나.</summary>
    public sealed class Program : IDisposable
    {
        private uint _p, _vao, _ubo; private readonly Dictionary<string, int> _at = [];
        public Program(string fragment, string[] samplers, string block)
        {
            _p = createProgram(); foreach (var (type, src) in new[] { (0x8B31, "#version 300 es\nvoid main(){ vec2 uv = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2)); gl_Position = vec4(uv * 2.0 - 1.0, 0.0, 1.0); }"), (0x8B30, fragment) }) { uint s = createShader(type); var b = System.Text.Encoding.ASCII.GetBytes(src + "\0"); fixed (byte* q = b) { byte* one = q; shaderSource(s, 1, &one, null); } compile(s); int ok; getShader(s, 0x8B81, &ok); if (ok == 0) throw new InvalidOperationException("셰이더: " + Log(s, false)); attach(_p, s); delShader(s); }
            link(_p); int done; getProgram(_p, 0x8B82, &done); if (done == 0) throw new InvalidOperationException("셰이더 잇기: " + Log(_p, true)); useProgram(_p); for (int i = 0; i < samplers.Length; i++) uniform1i(At(samplers[i]), i);
            fixed (byte* n = System.Text.Encoding.ASCII.GetBytes(block + "\0")) blockBind(_p, blockAt(_p, n), 0); uint v, u; genVao(1, &v); genBuf(1, &u); _vao = v; _ubo = u;
        }
        private int At(string n) { if (_at.TryGetValue(n, out int a)) return a; fixed (byte* b = System.Text.Encoding.ASCII.GetBytes(n + "\0")) return _at[n] = uniformAt(_p, b); }
        private static string Log(uint id, bool program) { var b = new byte[4096]; int n; fixed (byte* p = b) if (program) programLog(id, b.Length, &n, p); else shaderLog(id, b.Length, &n, p); return System.Text.Encoding.UTF8.GetString(b, 0, n); }
        public void Draw(void* data, int size) { useProgram(_p); bindVao(_vao); bindBuf(0x8A11, _ubo); bufData(0x8A11, size, data, 0x88E8); bindBase(0x8A11, 0, _ubo); drawArrays(4, 0, 3); int e = getError(); if (e != 0) Platform.Log($"[GL] 0x{e:X}"); bindVao(0); useProgram(0); bindFbo(0x8D40, 0); Skia!.ResetContext(); }
        public void Dispose() { if (_p == 0) return; delProgram(_p); uint u = _ubo; delBuf(1, &u); _p = 0; }
    }
}
/// <summary>GL 로 그린 그림을 품는 칸(HwndHost 자리). 손은 받지 않는다.</summary>
public abstract class GlHost : System.Windows.FrameworkElement, IDisposable
{
    private SKImage? _picture; private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear);
    /// <summary>한 점(논리)을 몇 점으로 그릴지 — 기기가 버거우면 저절로 낮춘다.</summary>
    protected double Super { get { double max = Math.Clamp(Screen.PixelScale, 1, Limit); return Level switch { 1 => max, 2 => Floor, _ => Math.Clamp(max * Ease, Floor, max) }; } } /// <summary>0 자동 · 1 곱게 · 2 빠르게</summary>
    public static int Level;
    public static double Limit = 1.5, Floor = .75, Ease = 1; private double _slow;
    /// <summary>바다 물결만 흐를 때 한 장 사이(ms). 배나 화면이 움직이면 바로 그린다.</summary>
    public static double Still = 32; protected bool TooSoon => (System.Diagnostics.Stopwatch.GetTimestamp() - _last) * 1000.0 / System.Diagnostics.Stopwatch.Frequency < Still; public static Action? Eased;
    private double _was; private int _seen; private long _last;
    protected void Present(SKImage image)
    {
        _picture?.Dispose(); _picture = image; Screen.Dirty = true; long now = System.Diagnostics.Stopwatch.GetTimestamp(); double ms = (now - _last) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; _last = now; if (ms > 1500) return; _slow += ms;
        // 스물다섯 장이나 1초 남짓마다 본다. 서른 장이 못 나오면 점을 줄인다(물결만 흐를 때는 일부러 서른 장이다)
        if (++_seen < 25 && _slow < 1200) return; double each = _slow / _seen; _seen = 0; _slow = 0; double now2 = Super; if (Level == 0 && each > 42 && now2 > Floor && now2 != _was) { _was = now2; double max = Math.Clamp(Screen.PixelScale, 1, Limit); Ease = Math.Max(Floor, now2 * Math.Clamp(Math.Sqrt(36 / each), .6, .9)) / max; Platform.Log($"[지도] 한 장에 {each:0.0}ms — 배율 {Super:0.00} 로 낮춤"); Eased?.Invoke(); }
    }
    internal override bool HitSelf(System.Windows.Point p) => false; internal override void PaintOver(SKCanvas c) { if (_picture != null) c.DrawImage(_picture, new SKRect(0, 0, (float)RenderSize.Width, (float)RenderSize.Height), Smooth); }
    public virtual void Dispose() { _picture?.Dispose(); _picture = null; GC.SuppressFinalize(this); }
}
