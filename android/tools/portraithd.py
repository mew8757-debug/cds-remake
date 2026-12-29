#!/usr/bin/env python3
"""큰 초상화 PNG 를 무손실 WebP 로 바꿔 자리를 줄인다 — 점 하나 바뀌지 않는다. 쓰기: portraithd.py <받아 둔 PNG 폴더> <all/local/portraithd>

이름은 게임이 찾는 그대로(.png) 둔다. 줄지 않는 것은 그대로 둔다."""
import io, pathlib, sys
from concurrent.futures import ProcessPoolExecutor
from PIL import Image
src, out = map(pathlib.Path, sys.argv[1:3])
def one(f):
    b = f.read_bytes()
    if f.suffix == '.png':
        i = Image.open(io.BytesIO(b)); i = i.convert('RGBA' if i.mode in ('RGBA', 'LA', 'P') else 'RGB'); w = io.BytesIO(); i.save(w, 'WEBP', lossless=True, quality=60, method=4, exact=True)
        j = Image.open(io.BytesIO(w.getvalue())).convert(i.mode); assert j.tobytes() == i.tobytes(), f
        if w.tell() < len(b): b = w.getvalue()
    (out/f.name).write_bytes(b)
if __name__ == '__main__':
    out.mkdir(parents=True, exist_ok=True); files = sorted(src.iterdir())
    with ProcessPoolExecutor() as p: list(p.map(one, files))
    print(len(files), '개 ·', sum(f.stat().st_size for f in src.iterdir()) >> 20, '→', sum(f.stat().st_size for f in out.iterdir()) >> 20, 'MB')
