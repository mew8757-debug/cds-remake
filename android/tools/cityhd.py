#!/usr/bin/env python3
"""미리 네 배로 키운 도시 그림(릴리즈 city-hd 의 PNG, 모두 800MB)을 WebP 로 줄여 묶을 폴더에 둔다. 쓰기: cityhd.py <받아 둔 PNG 폴더> <all/local/city-hd>

이름은 게임이 찾는 그대로(.png) 둔다 — 읽는 쪽은 이름이 아니라 속을 보고 푼다. 비치는 점이 있는 그림은 손대지 않는다."""
import pathlib, shutil, sys
from concurrent.futures import ProcessPoolExecutor
from PIL import Image
src, out = map(pathlib.Path, sys.argv[1:3])
def one(f):
    i = Image.open(f).convert('RGBA'); t = out/f.name
    if i.getextrema()[3][0] < 255: shutil.copy(f, t)
    else: i.convert('RGB').save(t, 'WEBP', quality=90, method=4)
    j = Image.open(t); j.load(); assert j.size == i.size, f
if __name__ == '__main__':
    out.mkdir(parents=True, exist_ok=True); files = sorted(src.glob('*.png'))
    with ProcessPoolExecutor() as p: list(p.map(one, files))
    print(len(files), '장 ·', sum(f.stat().st_size for f in out.iterdir()) >> 20, 'MB')
