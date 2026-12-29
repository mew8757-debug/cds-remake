#!/usr/bin/env python3
"""게임이 실행 파일 옆에서 찾는 자료를 한 폴더에 모은다(CostaDelSol.Play.csproj 의 Content 와 같은 목록). 쓰기: stage.py <폴더>"""
import pathlib, re, shutil, sys
root = pathlib.Path(__file__).resolve().parents[2]; out = pathlib.Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True); n = 0
def put(src, rel):
    global n
    to = out/rel; to.parent.mkdir(parents=True, exist_ok=True)
    if not to.exists() or to.stat().st_mtime < src.stat().st_mtime or to.stat().st_size != src.stat().st_size: shutil.copy2(src, to); n += 1
def tree(src, rel, glob='**/*'):
    for f in (root/src).glob(glob):
        r = f.relative_to(root/src)
        if f.is_file() and not (src == 'asset' and r.parts[0] == 'bgm'): put(f, pathlib.Path(rel)/r)
tree('asset', 'asset'); tree('addons', 'AddOnSamples'); tree('lang', 'lang', '*.json'); tree('exe-tables', 'exe-tables', '**/*.json')
put(root/'릴리즈노트.md', 'release-notes.md')
for j in re.findall(r'Include="\.\.\\CdsHelper\\([\w-]+\.json)"', (root/'CostaDelSol.Play/CostaDelSol.Play.csproj').read_text('utf-8-sig')): put(root/'CdsHelper'/j, j)
print(f'{n}개를 옮겼습니다 → {out}')
