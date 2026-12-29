#!/usr/bin/env python3
"""stage.py 가 모은 자료를 APK 에 넣을 zip 하나로 묶는다. 쓰기: pack.py <zip>"""
import hashlib, pathlib, subprocess, sys, tempfile, zipfile
here = pathlib.Path(__file__).resolve().parent; out = pathlib.Path(sys.argv[1]).resolve(); out.parent.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory() as d:
    d = pathlib.Path(d); subprocess.run([sys.executable, here/'stage.py', d], check=True); h = hashlib.sha256(); files = sorted(f for f in d.rglob('*') if f.is_file())
    with zipfile.ZipFile(out, 'w') as z:
        for f in files:
            n = f.relative_to(d).as_posix(); b = f.read_bytes(); h.update(n.encode()); h.update(b)
            i = zipfile.ZipInfo(n, (2026, 1, 1, 0, 0, 0)); i.compress_type = zipfile.ZIP_STORED if f.suffix in ('.png', '.jpg', '.webp') else zipfile.ZIP_DEFLATED; z.writestr(i, b)
    (out.parent/'data.txt').write_text(h.hexdigest()[:16])
print(len(files), '개 ·', out.stat().st_size >> 20, 'MB')
