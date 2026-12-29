#!/usr/bin/env python3
"""본디 켤 때마다 인터넷에서 받던 큰 자료를 한 덩어리로 묶는다 — 앱이 인터넷 없이 돌게. 쓰기: extra.py <받아 둔 폴더> <나올 파일>

<받아 둔 폴더>/base 는 실행 폴더로, /local 은 LocalApplicationData/CdsHelper 로 풀린다.
꼴: 'CDSX' · 개수(i32) · { 이름 길이(i32) · 이름(utf8) · 크기(i64) · 내용 }  (리틀 엔디언)
크게 줄어드는 것만 이름 앞에 'z:' 를 붙이고 내용을 { 푼 크기(i64) · zlib } 로 넣는다 — 음악 · 동영상 따위는 이미 압축된 것들이다."""
import hashlib, pathlib, struct, sys, zlib
src = pathlib.Path(sys.argv[1]); out = pathlib.Path(sys.argv[2]); files = sorted(f for f in src.rglob('*') if f.is_file()); h = hashlib.sha256()
with open(out, 'wb') as o:
    o.write(b'CDSX' + struct.pack('<i', len(files)))
    for f in files:
        n = f.relative_to(src).as_posix().encode(); b = f.read_bytes(); assert b, f; h.update(n + b); z = zlib.compress(b, 9)
        if len(z) < len(b) * .9: n = b'z:' + n; b = struct.pack('<q', len(b)) + z
        o.write(struct.pack('<i', len(n)) + n + struct.pack('<q', len(b)) + b)
(out.parent/'extra.txt').write_text(h.hexdigest()[:16]); print(len(files), '개 ·', out.stat().st_size >> 20, 'MB')
