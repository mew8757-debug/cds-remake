#!/usr/bin/env python3
"""MapD3DRenderer.cs(D3D11/HLSL) 를 GLES3/GLSL 판으로 옮긴다 → Game/Patched/MapD3DRenderer.cs"""
import re, sys, pathlib
root = pathlib.Path(__file__).resolve().parents[2]
s = (root/'CdsHelper.Game/UI/Rendering/MapD3DRenderer.cs').read_text('utf-8-sig').replace('\r\n','\n')
def cut(a, b, new, inc=True):
    """a 로 시작해 b 로 끝나는 토막을 바꾼다."""
    global s
    i = s.find(a)
    if i < 0: sys.exit('없음: '+a)
    j = s.find(b, i+len(a))
    if j < 0: sys.exit('없음: '+b)
    s = s[:i] + new + s[j + (len(b) if inc else 0):]
def rep(a, b, n=1):
    global s
    if s.count(a) != n: sys.exit(f'{s.count(a)}번 나옴({n} 기대): {a}')
    s = s.replace(a, b)

FIX = [
]
# ── 셰이더 ──
i = s.index('ShaderSource = """') + len('ShaderSource = """'); j = s.index('""";', i)
h = s[i:j]
h = h[h.index('float4 Tint('):]
def sub(p, r, n=None):
    global h
    h, c = re.subn(p, r, h, flags=re.S)
    if n is not None and c != n or c == 0: sys.exit(f'셰이더 {c}번: {p}')
def lit(a, b, n=1):
    global h
    if h.count(a) != n: sys.exit(f'셰이더 {h.count(a)}번 나옴({n}): {a}')
    h = h.replace(a, b)
# 꼭짓점 셰이더는 Gl.Program 이 갖고 있다
k = h.index('VSOut VS('); h = h[:k] + h[h.index('float4 Glyph('):]
sub(r'\[(unroll|loop)\]\s*', '')
# 텍스처 — 한 장에 모은 것들
lit('CellMap.Load(int3(c, 0))', 'texelFetch(uWorld, c, 0).r', 2)
lit('Dk4Map.Load(int3(c, 0))', 'texelFetch(uWorld, c, 0).b', 2)
lit('CityMap.Load(int3(c, 0))', 'texelFetch(uWorld, c, 0).g')
lit('SeaDepth.Load(int3(q, 0))', 'texelFetch(uWorld, q, 0).a', 2)
lit('PalWater.Load(int3(int(pal), 0, 0))', 'step(0.5, texelFetch(uPalette, int2(int(pal), 0), 0).a)')
lit('Palette.Load(int3(int(p), 0, 0)).rgb', 'texelFetch(uPalette, int2(int(p), 0), 0).rgb')
lit('Palette.Load(int3(int(pal), 0, 0))', 'float4(texelFetch(uPalette, int2(int(pal), 0), 0).rgb, 1)')
lit('Atlas.Load(int3(org * 16 + (gi - c * 16), 0))', 'texelFetch(uAtlas, org * 16 + (gi - c * 16), 0).r')
lit('Atlas.Load(int3(org * 16 + int2(f * 16.0), 0))', 'texelFetch(uAtlas, org * 16 + int2(f * 16.0), 0).r', 2)
lit('ArrowTex.Load(int3(tx, 0)).r', 'texelFetch(uArrow, tx, 0).r')
lit('FlowGrid.Load(int3(gx, gy, 0))', 'texelFetch(uFlow, int2(gx, gy), 0).r')
lit('CloudSoft.SampleLevel(Lin, uv, 0)', 'textureLod(uCloud, uv, 0.0)')
lit('float2 uv = float2(dd.x / 160.0,', 'float2 uv = float2(0.5 + dd.x / 320.0,')
lit('CloudTex.Load(int3(int2(d) + int2(0, int(Clouds[k].z) * 120), 0))', 'texelFetch(uCloud, int2(d) + int2(0, int(Clouds[k].z) * 120), 0)')
lit('FolkTex.Load(int3(int2(d) + int2(0, int(Folk[k].z) * 48), 0))', 'texelFetch(uFolk, int2(d) + int2(0, int(Folk[k].z) * 48), 0)')
lit('TileKind.Load(int3(int2(tile % 128u, tile / 128u), 0))', 'texelFetch(uTile, int2(tile % 128u, tile / 128u), 0).g')
lit('NextTile.Load(int3(int2(tile % 128u, tile / 128u), 0))', 'texelFetch(uTile, int2(tile % 128u, tile / 128u), 0).r')
lit('Sprite.Load(int3(q, 0))', 'texelFetch(uSprite, q, 0)')
lit('Overlay.Load(int3(int2(v * 48.0), 0))', 'texelFetch(uSprite, int2(v * 48.0) + int2(0, 48), 0)')
lit('Sprite.SampleLevel(Lin, sh, 0).a', 'textureLod(uSprite, float2(sh.x, clamp(sh.y * 0.5, 0.5 / 96.0, 47.5 / 96.0)), 0.0).a')
sub(r'ShipHi\.SampleLevel\(Lin, ', 'textureLod(uShipHi, ', 2)
lit('Dk4Atlas.Load(int3(org + (gi - c * 32), 0))', 'texelFetch(uDk4, org + (gi - c * 32), 0)')
lit('Dk4Atlas.Load(int3(org + int2(frac(cell) * s), lv))', 'texelFetch(uDk4, org + int2(frac(cell) * float(s)), lv)')
lit('Avg1.Load(int3(org, 0))', 'texelFetch(uAvg, org, 2)')
lit('Avg2.Load(int3(org * 2 + int2(f * 2.0), 0))', 'texelFetch(uAvg, org * 2 + int2(f * 2.0), 1)')
lit('Avg4.Load(int3(org * 4 + int2(f * 4.0), 0))', 'texelFetch(uAvg, org * 4 + int2(f * 4.0), 0)')
lit('SpriteHi.Load(int3(int(id), 0, 0))', 'texelFetch(uSpriteHi, int2(int(id), 0), 0)')
lit('SpriteHi.Load(int3(int(id), 1, 0))', 'texelFetch(uSpriteHi, int2(int(id), 1), 0)')
lit('CityHi.Load(int3(int2(h0.xy + local * h0.z), 0))', 'texelFetch(uCityHi, int2(h0.xy + local * h0.z), 0)')
lit('CityTex.Load(int3(int2(int(id % 16u) * 48, int(id / 16u) * 48) + int2(tf), 0))', 'texelFetch(uCity, int2(int(id % 16u) * 48, int(id / 16u) * 48) + int2(tf), 0)')
# 벡터 비교
lit('any(abs(d) >= h)', 'any(greaterThanEqual(abs(d), float2(h)))')
lit('any(d < 0) || any(d >= 48.0)', 'any(lessThan(d, float2(0.0))) || any(greaterThanEqual(d, float2(48.0)))')
lit('any(d < 0) ||', 'any(lessThan(d, float2(0.0))) ||')
lit('any(q < 0) || any(q > 47)', 'any(lessThan(q, int2(0))) || any(greaterThan(q, int2(47)))')
lit('any(s < 0) || any(s >= 1)', 'any(lessThan(s, float2(0.0))) || any(greaterThanEqual(s, float2(1.0)))')
lit('all(sh >= 0) && all(sh < 1)', 'all(greaterThanEqual(sh, float2(0.0))) && all(lessThan(sh, float2(1.0)))')
lit('all(v >= 0) && all(v < 1)', 'all(greaterThanEqual(v, float2(0.0))) && all(lessThan(v, float2(1.0)))')
lit('all(local >= 0.0) && all(local < h1.zw)', 'all(greaterThanEqual(local, float2(0.0))) && all(lessThan(local, h1.zw))')
sub(r'all\((\w) == (\w)\)', r'(\1 == \2)')
# 정수·실수 섞어 쓰기
lit('int2(int(dir) * 32 + int(t.x * 32.0), int(t.y * 32.0))', 'ivec2(int(dir) * 32 + int(t.x * 32.0), int(t.y * 32.0))')
sub(r'float w = wx\[x\]', 'float w = wx[x]')
lit('float a = k * 0.785398;', 'float a = float(k) * 0.785398;')
lit('float2 o2[4] = { float2(1.5, 0), float2(-1.5, 0), float2(0, 1.5), float2(0, -1.5) };', 'float2 o2[4] = vec2[4](float2(1.5, 0), float2(-1.5, 0), float2(0, 1.5), float2(0, -1.5));')
lit('float2(x - 1, y - 1)', 'float2(int2(x - 1, y - 1))')
lit('float2(xx - 1, yy - 1)', 'float2(int2(xx - 1, yy - 1))')
sub(r'int\(uint\((q|gi)\.x \+ (\w+)\) % uint\(\2\)\)', r'((\1.x % \2 + \2) % \2)')
lit('bool swapped = false;', 'bool swapped = false;')
sub(r'\b(Folk|Clouds|Route|Wake)\[(k|r|k \+ 1|r \+ 1)\]\.w <= 0\b', r'\1[\2].w <= 0.0')
lit('SpriteRect.z <= 0)', 'SpriteRect.z <= 0.0)'); lit('OverlayRect.z > 0)', 'OverlayRect.z > 0.0)'); lit('Ripple.z > 0 &&', 'Ripple.z > 0.0 &&'); lit('a.a > 0)', 'a.a > 0.0)'); lit('c.a > 0)', 'c.a > 0.0)', 2); lit('o.a > 0)', 'o.a > 0.0)')
lit('clamp(cell.y, 0, MapCells.y - 0.001)', 'clamp(cell.y, 0.0, MapCells.y - 0.001)')
lit('float3 landSum = float3(0, 0, 0);','float3 landSum = float3(0.0);')
lit('col *= Sea.z;', 'col *= Sea.z;')
lit('if (speed == 0)', 'if (speed == 0u)')
# 많이 도는 고리는 쓰는 만큼만
lit('r < 31; r++', 'r < Count.y; r++'); lit('k < 16; k++', 'k < Count.x; k++'); lit('k < 11; k++', 'k < Count.z; k++')
lit('float best = 1e6;', 'if (Count.y <= 0) return col;\n            float best = 1e6;')
# PS
lit('float4 PS(VSOut i) : SV_Target\n        {', 'void main()\n        {\n            float2 pos = gl_FragCoord.xy / Super;')
sub(r'\bi\.pos\.xy\b', 'pos')
lit('return Tint(CloudsOver(col, pos));', 'Out = Tint(CloudsOver(col, pos));')
# 이름 갈기
for a, b in [('float2','vec2'),('float3','vec3'),('float4','vec4'),('int2','ivec2'),('int3','ivec3'),('uint2','uvec2'),('lerp','mix'),('frac','fract')]:
    h = re.sub(r'\b'+a+r'\b', b, h)
h = re.sub(r'\bsaturate\(', 'sat(', h)
for a in ['CloudsOver','FolkOver']: pass
head = '''#version 300 es
        precision highp float; precision highp int; precision highp sampler2D; precision highp usampler2D;
        uniform usampler2D uWorld, uAtlas, uTile, uFlow;
        uniform sampler2D uPalette, uAvg, uSprite, uArrow, uCloud, uFolk, uCity, uCityHi, uSpriteHi, uShipHi, uDk4, uNoise;
        layout(std140) uniform Frame
        {
            vec2 OriginCell; vec2 CellPerPixel; vec4 SpriteRect; vec2 MapCells; float Detail; float SeaOn;
            vec4 OverlayRect; vec4 Cover; vec4 Ripple; vec4 Arrows; vec4 Clouds[6]; vec4 Folk[16]; vec4 Route[32];
            vec4 Sea; vec4 Extra; vec4 Flow; vec4 FlowDir; vec4 Ship; vec4 Wake[12]; ivec4 Count; float Super;
        };
        out vec4 Out;
        float sat(float v) { return clamp(v, 0.0, 1.0); }
        vec3 sat(vec3 v) { return clamp(v, 0.0, 1.0); }

        '''
# ── 빠르게 ── 그림은 그대로 두고 셈만 줄인다(전화기 GPU 는 여기서 막힌다)
def func(sig, new):
    '''함수 하나를 통째로 바꾼다.'''
    global h
    i = h.find(sig)
    if i < 0 or h.count(sig) != 1: sys.exit('셰이더 함수 없음: ' + sig)
    j = h.index('\n        }', i) + len('\n        }')
    h = h[:i] + new.strip('\n') + h[j:]
# 1. 잡음 — 점마다 해시 넷을 셈하던 것을, 네 귀의 값을 담아 둔 표에서 한 번에 읽는다
func('float Hash(vec2 p)', '''
vec4 Corners(vec2 i) { return texelFetch(uNoise, ivec2(i) & 511, 0); }
''')
func('float Noise(vec2 p)', '''
float Noise(vec2 p)
        {
            vec2 i = floor(p), f = p - i, u = f * f * (3.0 - 2.0 * f);
            vec4 c = Corners(i);
            vec2 m = mix(c.xz, c.yw, u.x);
            return mix(m.x, m.y, u.y);
        }
        // 값과 기울기를 함께
        vec3 NoiseD(vec2 p, float k)
        {
            p *= k;
            vec2 i = floor(p), f = p - i, u = f * f * (3.0 - 2.0 * f), du = 6.0 * f * (1.0 - f) * k;
            vec4 c = Corners(i);
            vec2 m = mix(c.xz, c.yw, u.x);
            return vec3(mix(m.x, m.y, u.y), du.x * mix(c.y - c.x, c.w - c.z, u.y), du.y * (m.y - m.x));
        }
''')
# 2. 물결 — 세 번 셈해 차를 내던 기울기를 한 번에
func('float Waves(vec2 p, vec2 dir, float time)', '''
vec3 Waves(vec2 p, vec2 dir, float time)
        {
            vec2 side = vec2(-dir.y, dir.x);
            vec3 h = 0.50 * NoiseD(p - dir * time * (0.55 / 1.7), 1.7)
                   + 0.30 * NoiseD(p + (side * time * 0.40 - dir * time * 0.30 + 17.0) / 3.3, 3.3)
                   + 0.20 * NoiseD(p + (41.0 - dir * time * 0.85 - side * time * 0.25) / 6.1, 6.1);
            vec3 w = NoiseD(p, 0.6) * 4.0;
            float a = dot(p, dir) * 2.4 - time * 1.3 + w.x;
            return h + 0.18 * vec3(sin(a), cos(a) * (dir * 2.4 + w.yz));
        }
''')
i0 = h.index('const float e = 0.05;'); j0 = h.index('float deep = sat((d - 1.0) / 10.0);', i0)
h = h[:i0] + '''float diff = 1.0, spec = 0.0;
            if (fine > 0.0)
            {
                vec3 w = Waves(p, dir, time);
                vec3 n = normalize(vec3(-w.yz * 0.11 * fine, 1.0));
                const vec3 L = vec3(-0.451129, -0.551380, 0.701757);
                diff = dot(n, L) / L.z;
                const vec3 H = vec3(-0.244517, -0.298854, 0.922428);
                spec = pow(sat(dot(n, H)), 90.0) * smoothstep(0.55, 0.85, w.x) * 0.45 * fine;
            }

            ''' + h[j0:]
# 3. 물가 거품 — 물가가 아니거나 안 보일 만큼 멀면 둘레를 살피지 않는다
i0 = h.index('float shore = sat(1.7 - d) * CoastNear(cell);'); j0 = h.index('col *= Sea.z;', i0)
h = h[:i0] + '''float near = sat(1.0 - CellPerPixel.x * 2.0);
            if (d < 1.7 && near > 0.0)
            {
                float shore = sat(1.7 - d) * CoastNear(cell);
                float foam = shore * smoothstep(0.35, 0.75,
                    0.5 + 0.5 * sin(time * 1.4 - d * 6.0 + Noise(p * 2.0 + time * 0.2) * 5.0));
                col = mix(col, vec3(0.93, 0.96, 0.98), foam * 0.35 * near);
            }
            ''' + h[j0:]
# 4. 강·해안 다듬기 — 네 점씩 묶은 젖은 정도를 아틀라스 1 단에 미리 담아 둔다(타일마다 8x8)
func('float RiverAt(ivec2 q)', '''
float RiverAt(ivec2 q)
        {
            int w = int(MapCells.x);
            q.x = ((q.x % w + w) % w);
            q.y = clamp(q.y, 0, int(MapCells.y) - 1);
            return float(texelFetch(uWorld, q, 0).a >> 4);
        }
        float WetAt(ivec2 hi)
        {
            int w8 = int(MapCells.x) * 8;
            hi.x = ((hi.x % w8 + w8) % w8);
            hi.y = clamp(hi.y, 0, int(MapCells.y) * 8 - 1);
            ivec2 c = hi / 8;
            uint tile = texelFetch(uWorld, c, 0).r;
            return float(texelFetch(uAtlas, ivec2(tile % 128u, tile / 128u) * 8 + (hi - c * 8), 1).r) * 0.25;
        }
''')
i0 = h.index('vec2 o = (bc + vec2('); j0 = h.index('m += wet', i0)
h = h[:i0] + 'float wet = WetAt(ivec2(bc) + ivec2(xx - 1, yy - 1));\n                    ' + h[j0:]
i0 = h.index('for (int y = 0; y < 4; y++)'); h = h[:i0] + h[i0:].replace('for (int y = 0; y < 4; y++)', 'if (WaterOf(pal) > 0.5) for (int y = 1; y < 3; y++)', 1).replace('for (int x = 0; x < 4; x++)', 'for (int x = 1; x < 3; x++)', 1).replace('if (x >= 1 && x <= 2 && y >= 1 && y <= 2 && WaterOf(p) < 0.5)', 'if (WaterOf(p) < 0.5)', 1)
# 한 단에 하나씩 드러난 것들
for a, b in FIX: lit(a, b)
s = s[:i] + '\n        ' + head + h.replace('\r','') + s[j:]

# ── C# ──
for u in ['Vortice.D3DCompiler','Vortice.Direct3D','Vortice.Direct3D11','Vortice.DXGI','Vortice.Mathematics']: s = s.replace(f'using {u};\n','')
s = s.replace('namespace CdsHelper.Game.UI.Views;', 'using CdsDroid;\n\nnamespace CdsHelper.Game.UI.Views;', 1)
rep('        public fixed float Wake[MaxWake * 4];       // x, y(화면 점), 나이 0~1, 켜졌는지\n', '        public fixed float Wake[MaxWake * 4];       // x, y(화면 점), 나이 0~1, 켜졌는지\n        public int FolkCount, RouteCount, WakeCount, Pad0; public float Super, Pad1, Pad2, Pad3;\n')
# 텍스처들
rep('private ID3D11ShaderResourceView _shipHiSrv = null!;', '''private readonly Gl.Tex _worldTex = new(Gl.Kind.Rgba16U), _atlasTex = new(Gl.Kind.R8U), _paletteTex = new(Gl.Kind.Rgba8), _avgTex = new(Gl.Kind.Rgba8), _spriteTex = new(Gl.Kind.Rgba8, true),
        _tileTex = new(Gl.Kind.Rg16U), _flowTex = new(Gl.Kind.R32U), _arrowTex = new(Gl.Kind.R8), _cloudTex = new(Gl.Kind.Rgba8, true), _folkTex = new(Gl.Kind.Rgba8), _cityTex = new(Gl.Kind.Rgba8), _cityHiTex = new(Gl.Kind.Rgba8),
        _spriteHiTex = new(Gl.Kind.Rgba32F), _dk4Tex = new(Gl.Kind.Rgba8), _noiseTex = new(Gl.Kind.Rgba8);
    private byte[] _atlasPx = [];
    private Gl.Tex _shipHiTex = new(Gl.Kind.Rgba8, true);
    private Gl.Program? _program; private Gl.Target? _target;
    /// <summary>칸마다 넷 — 타일 · 도시 · DK4 · 수심. 하나라도 바뀌면 그리기 직전에 한 번에 올린다.</summary>
    private readonly ushort[] _worldPx = new ushort[WorldMapRenderer.UnfoldedW * WorldMapRenderer.CellH * 4]; private bool _worldDirty = true;
    private readonly uint[] _palette = new uint[256], _sprites = new uint[48 * 96]; private readonly ushort[] _tiles = new ushort[OceanTiles.TileCount * 2]; private bool _paletteDirty = true, _tilesDirty = true, _spritesDirty = true;
    /// <summary>화면 한 점(논리)을 몇 점으로 그릴지.</summary>
    public double Super { get; set; } = 1;
    private void Layer(ReadOnlySpan<ushort> v, int at) { for (int i = 0, o = at; i < v.Length; i++, o += 4) _worldPx[o] = v[i]; _worldDirty = true; }''')
cut('        var pins = new GCHandle[levels.Count];', '            foreach (var pin in pins) if (pin.IsAllocated) pin.Free();\n        }\n', '''        _shipHiTex.Dispose(); _shipHiTex = new(Gl.Kind.Rgba8, true);
        for (int i = 0; i < levels.Count; i++) _shipHiTex.SetBgra(levels[i].Px, levels[i].Side, levels[i].Side, i, levels.Count - 1);
        _shipHiSide = side;
''')
cut('        var old = _folkSrv;', 'old?.Dispose();\n', '        _folkTex.SetBgra(bgra, FolkSize, FolkSize * FolkFrames);\n')
rep('    private ID3D11ShaderResourceView _cloudSoftSrv = null!;\n','')
rep('    private ID3D11ShaderResourceView _tileKindSrv = null!;\n','')
rep('    private ID3D11ShaderResourceView _cityMapSrv = null!;\n    private ID3D11ShaderResourceView _cityTexSrv = null!;\n','')
cut('        var old = _cityTexSrv;', 'old?.Dispose();\n', '        _cityTex.SetBgra(atlas, atlasW, atlasH);\n')
rep('    private ID3D11ShaderResourceView _cityHiSrv = null!;\n    private ID3D11ShaderResourceView _spriteHiSrv = null!;\n','')
cut('        var oldA = _cityHiSrv;', 'oldA?.Dispose();\n', '        _cityHiTex.SetBgra(atlas, Math.Max(1, atlasW), Math.Max(1, atlasH));\n')
cut('        var oldI = _spriteHiSrv;', 'oldI?.Dispose();\n', '        _spriteHiTex.Set<float>(table, Math.Max(1, count), 2);\n')
cut('        var old = _cellSrv;\n        CreateCellMap(world);', 'old?.Dispose();\n', '        CreateCellMap(world);\n')
cut('        var old = _tileKindSrv;', 'old?.Dispose();\n', '        for (int i = 0; i < kinds.Length; i++) _tiles[i * 2 + 1] = kinds[i];\n        _tilesDirty = true;\n')
rep('    private ID3D11ShaderResourceView _palWaterSrv = null!;\n','')
cut('        var old = _palWaterSrv;', 'old?.Dispose();\n', '        for (int i = 0; i < 256; i++) _palette[i] = (_palette[i] & 0xFFFFFF) | (water[i] != 0 ? 0xFF000000u : 0);\n        _paletteDirty = true;\n')
rep('    private ID3D11SamplerState _linear = null!;\n','')
rep('    private ID3D11ShaderResourceView _seaSrv = null!;\n','')
cut('        var old = _seaSrv;', 'old?.Dispose();\n', '        for (int i = 0; i < depth.Length; i++) _worldPx[i * 4 + 3] = depth[i];\n        _worldDirty = true;\n')
a = s.index('    private ID3D11Device _device = null!;'); b = s.index('    private bool _cloudsReady;', a)
s = s[:a] + '    private static readonly int[] AvgLevels = [1, 2, 4];\n' + s[b:]
rep('    private ID3D11ShaderResourceView _folkSrv = null!;\n','')
a = s.index('    private ID3D11Texture2D? _target;\n'); a = s.rindex('    private const int OverlaySize = 48;', 0, a); b = s.index('    /// ', s.index('public bool Software', a)) if False else s.index('public static void WarmShaders()', a); b = s.rindex('}', 0, b)
b = s.index('public bool Software { get; private set; }', a) + len('public bool Software { get; private set; }\n')
s = s[:a] + '    private const int OverlaySize = 48;\n    public int TargetWidth => _target?.Width ?? 0;\n    public int TargetHeight => _target?.Height ?? 0;\n    public bool Software => false;\n' + s[b:]
rep('public static void WarmShaders() => _ = MapShaders.Warm(ShaderSource);', 'public static void WarmShaders() { }')
cut('    private void CreateShaders(MapShaders.Code code)', '    }\n', '')
a = s.index('        var flags = DeviceCreationFlags.BgraSupport;'); b = s.index('        _world = worldData;', a)
s = s[:a] + '''        Gl.Start();
        _program = new Gl.Program(ShaderSource, ["uWorld", "uAtlas", "uPalette", "uAvg", "uSprite", "uTile", "uFlow", "uArrow", "uCloud", "uFolk", "uCity", "uCityHi", "uSpriteHi", "uShipHi", "uDk4", "uNoise"], "Frame");
        for (int i = 2; i < _worldPx.Length; i += 4) _worldPx[i] = Dk4MapArt.UseOriginal;

''' + s[b:]
rep('        CreateSpriteTexture();\n','')
a = s.index('        // 깊이 표는 켤 때 짓는다'); b = s.index('_dk4AtlasSrv = CreateImmutable(new uint[1]', a); b = s.index('\n', b) + 1
s = s[:a] + '''        var none = new uint[1];
        _cityTex.SetBgra(none, 1, 1); _cityHiTex.SetBgra(none, 1, 1); _spriteHiTex.Set<float>(new float[4], 1, 1); _shipHiTex.SetBgra(none, 1, 1); _dk4Tex.SetBgra(none, 1, 1);
''' + s[b:]
rep('    private ID3D11ShaderResourceView _dk4MapSrv = null!;\n    private ID3D11ShaderResourceView _dk4AtlasSrv = null!;\n','')
cut('        var handles = new GCHandle[mips.Length];', '            foreach (var h in handles) if (h.IsAllocated) h.Free();\n        }\n', '''        for (int l = 0; l < mips.Length; l++) _dk4Tex.SetBgra(mips[l], Dk4MapArt.AtlasWidth >> l, Dk4MapArt.AtlasHeight >> l, l, mips.Length - 1);
''')
cut('        var old = _dk4MapSrv;', 'old?.Dispose();\n', '        Layer(cells, 2);\n')
a = s.index('        _nextSrv = CreateTileMap(identity);'); b = s.index('            MaxLOD = float.MaxValue,\n        });\n', a) + len('            MaxLOD = float.MaxValue,\n        });\n')
s = s[:a] + '''        SetRippleTiles(identity);
        _flowTex.Set<uint>(new uint[WindTable.Cols * WindTable.Rows], WindTable.Cols, WindTable.Rows);
        _arrowTex.Set<byte>(FlowArrows.Alpha, FlowArrows.AtlasWidth, FlowArrows.CellSize);
        _cloudTex.SetBgra(new uint[1], 1, 1);
        _folkTex.SetBgra(new uint[1], 1, 1);
''' + s[b:]
a = s.index('        var old = _cloudSrv;'); b = s.index('oldSoft?.Dispose();\n', a) + len('oldSoft?.Dispose();\n')
s = s[:a] + '''        // 왼쪽이 원본 도트, 오른쪽이 부드러운 판
        var soft = SoftenClouds(bgra); const int w = CloudSprites.Width; var both = new uint[w * 2 * CloudSprites.AtlasHeight];
        for (int y = 0; y < CloudSprites.AtlasHeight; y++) { bgra.Slice(y * w, w).CopyTo(both.AsSpan(y * w * 2)); soft.AsSpan(y * w, w).CopyTo(both.AsSpan(y * w * 2 + w)); }
        _cloudTex.SetBgra(both, w * 2, CloudSprites.AtlasHeight);
''' + s[b:]
cut('    private ID3D11ShaderResourceView CreateTileMap(ushort[] tiles) =>', 'sizeof(ushort));\n', '')
cut('        var old = _nextSrv;', 'old?.Dispose();\n', '        for (int i = 0; i < nextTiles.Length; i++) _tiles[i * 2] = nextTiles[i];\n        _tilesDirty = true;\n')
cut('        var map = _ctx.Map(_flowTex', 'finally { _ctx.Unmap(_flowTex, 0); }\n', '        _flowTex.Set(grid[..(WindTable.Cols * WindTable.Rows)], WindTable.Cols, WindTable.Rows);\n')
cut('        var old = _cellSrv;\n        CreateCellMap(world);', 'old?.Dispose();\n', '        CreateCellMap(world);\n')
cut('        var oldCityMap = _cityMapSrv;', 'oldCityMap?.Dispose();\n', '        Layer(cityCells, 1);\n')
cut('        _cellSrv = CreateImmutable(cells', ';\n', '        Layer(cells, 0);\n')
cut('        _atlasSrv = CreateImmutable(atlas', ';\n', '        _atlasPx = atlas; _atlasTex.Set<byte>(atlas, AtlasSize, AtlasSize, 0, 1);\n')
cut('        var pal = new uint[256];', 'sizeof(uint));\n', '        for (int i = 0; i < 256; i++) _palette[i] = (_palette[i] & 0xFF000000) | ((uint)ocean.PaletteRgb[i] & 0xFFFFFF);\n        _paletteDirty = true;\n')
cut('            _avgSrv[i] = CreateImmutable(tex', ';\n', '            _avgTex.SetBgra(tex, side, side, AvgLevels.Length - 1 - i, AvgLevels.Length - 1);\n')
a = s.index('    private void CreateSpriteTexture()'); b = s.index('    public void SetSprite(', a); b2 = s.rfind('    /// <summary>', a, b); b = b2 if b2 > a else b
s = s[:a] + s[b:]
rep('=> Upload(_spriteTex, bgra48X48, 48);', '=> Upload(0, bgra48X48, 48);'); rep('=> Upload(_overlayTex, bgra16X16, OverlaySize);', '=> Upload(48 * 48, bgra16X16, OverlaySize);')
a = s.index('    private void Upload(ID3D11Texture2D tex'); b = s.index('    public bool EnsureTarget(', a); b2 = s.rfind('    /// <summary>', a, b); b = b2 if b2 > a else b
s = s[:a] + '''    private void Upload(int at, ReadOnlySpan<uint> bgra, int side)
    {
        if (bgra.Length < side * side) return;
        bgra[..(side * side)].CopyTo(_sprites.AsSpan(at));
        _spritesDirty = true;
    }

''' + s[b:]
a = s.index('    public bool EnsureTarget('); b = s.index('        var cb = new FrameCb', a)
s = s[:a] + '''    public bool EnsureTarget(int width, int height)
    {
        int w = Math.Max(1, (int)Math.Round(width * Super)), h = Math.Max(1, (int)Math.Round(height * Super));
        if (_target != null && _target.Width == w && _target.Height == h) return false;
        _target?.Dispose(); _target = new Gl.Target(w, h);
        return true;
    }
    /// <summary>그린 지도 — 다음에 그릴 때까지 쓴다.</summary>
    public SkiaSharp.SKImage Picture => _target!.Image();

    public void Render((double X, double Y) originCell, (double X, double Y) cellsPerPixel,
                       (float X, float Y, float W, float H) spriteRect,
                       (float X, float Y, float W, float H) overlayRect = default)
    {
        if (_target == null || _program == null) return;
        if (_worldDirty) { _worldDirty = false; _worldTex.Set<ushort>(_worldPx, WorldMapRenderer.UnfoldedW, WorldMapRenderer.CellH); }
        if (_paletteDirty)
        {
            _paletteDirty = false; _paletteTex.SetBgra(_palette, 256, 1);
            // 네 점씩 묶어 물이 몇인지
            int half = AtlasSize / 2; var wet = new byte[half * half];
            for (int y = 0, o = 0; y < half; y++)
                for (int x = 0; x < half; x++)
                {
                    int a = y * 2 * AtlasSize + x * 2;
                    wet[o++] = (byte)((_palette[_atlasPx[a]] >> 31) + (_palette[_atlasPx[a + 1]] >> 31) + (_palette[_atlasPx[a + AtlasSize]] >> 31) + (_palette[_atlasPx[a + AtlasSize + 1]] >> 31));
                }
            _atlasTex.Set<byte>(wet, half, half, 1, 1);
        }
        if (_noiseTex.Id == 0)
        {
            const int n = 512; var one = new byte[n * n]; new Random(3).NextBytes(one); var four = new byte[n * n * 4];
            for (int y = 0, o = 0; y < n; y++)
                for (int x = 0; x < n; x++) { int r = (x + 1) % n, d = (y + 1) % n; four[o++] = one[y * n + x]; four[o++] = one[y * n + r]; four[o++] = one[d * n + x]; four[o++] = one[d * n + r]; }
            _noiseTex.Set<byte>(four, n, n);
        }
        if (_tilesDirty) { _tilesDirty = false; _tileTex.Set<ushort>(_tiles, AtlasTiles, AtlasTiles); }
        if (_spritesDirty) { _spritesDirty = false; _spriteTex.SetBgra(_sprites, 48, 96); }
''' + s[b:]
a = s.index('        var map = _ctx.Map(_cb'); b = s.index('    public void Dispose()', a); b2 = s.rfind('    /// <summary>', a, b)
s = s[:a] + '''        cb.FolkCount = Last(_folk); cb.RouteCount = Math.Max(0, Last(_route) - 1); cb.WakeCount = Math.Max(0, Last(_wake) - 1); cb.Super = (float)Super;
        _target.Use();
        Gl.Tex[] all = [_worldTex, _atlasTex, _paletteTex, _avgTex, _spriteTex, _tileTex, _flowTex, _arrowTex, _cloudTex, _folkTex, _cityTex, _cityHiTex, _spriteHiTex, _shipHiTex, _dk4Tex, _noiseTex];
        for (int i = 0; i < all.Length; i++) all[i].Bind(i);
        _program.Draw(&cb, sizeof(FrameCb));

        // 켜진 것이 몇째까지 있는지 — 셰이더의 고리가 그만큼만 돈다
        static int Last(float[] v) { int n = 0; for (int i = 0; i < v.Length; i += 4) if (v[i + 3] > 0) n = i / 4 + 1; return n; }
    }

    public byte[]? ReadBack() => _target?.Read();

    public void Dispose()
    {
        foreach (var t in new[] { _worldTex, _atlasTex, _paletteTex, _avgTex, _spriteTex, _tileTex, _flowTex, _arrowTex, _cloudTex, _folkTex, _cityTex, _cityHiTex, _spriteHiTex, _shipHiTex, _dk4Tex, _noiseTex }) t.Dispose();
        _target?.Dispose(); _target = null; _program?.Dispose(); _program = null;
    }
}
'''
(root/'android/Game/Patched/MapD3DRenderer.cs').write_text(s, 'utf-8')
left = [l for l in s.split('\n') if re.search(r'ID3D11|_ctx|_device|Srv\b|CreateImmutable', l) and not l.strip().startswith('//')]
print('남은 D3D 줄', len(left)); print('\n'.join(left))
