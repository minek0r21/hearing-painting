# AR 목표 수치 분석 (결정 G63~G67, 12/03: 기록 파일 자동 저장)
#   앱에서 세 손가락 탭으로 측정을 켜고 끄면 폰에 hp_<날짜_시각>.csv가 하나씩 생긴다 (Assets/HearingPainting/Scripts/MeasureRecorder.cs)
#   python ar_measure.py pull               → adb로 폰의 기록을 measure/ 폴더로 가져옴
#   python ar_measure.py [파일 또는 폴더…]   → 파일마다 지표를 계산해 표로 출력 + measure/report.md
# 지표 (목표):
#   정지 떨림   화면에 보이는 그림 위치의 표준편차(30초 창 중 가장 조용한 창) ≤ 5mm   [시험 1: 폰을 고정하고 30초]
#   큰 튐       보이는 위치가 한 프레임에 2cm 넘게 움직인 횟수 / 분 = 0               [시험 2: 천천히 둘러보기 1분]
#   등장 시간   처음 인식 → 소리 세계 생성 ≤ 2초                                     [시험 3: 리셋 후 비추기 5번]
#   동시 추적   두 그림 이상을 인식한 뒤 두 그림 모두 Tracking인 프레임 비율 ≥ 80%   [시험 4: 두 그림 1분 둘러보기]
#   교체        같은 자리에서 새 그림이 등장한 뒤 이전 그림이 사라질 때까지 ≤ 2초     [시험 5: 모니터 그림 바꾸기 5번]
#   프레임      그림을 꺼낸 동안의 fps ≥ 30 (전체 fps도 함께)                          [시험 6: 꺼내기 30초]
import csv, glob, math, os, subprocess, sys
from collections import defaultdict

sys.stdout.reconfigure(encoding='utf-8')
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'measure')
PACKAGE = 'com.UnityTechnologies.com.unity.template.urpblank'   # ProjectSettings applicationIdentifier (Android)
TARGET = dict(jitter_mm=5.0, jumps_per_min=0.0, appear_s=2.0, both_tracking=0.80, replace_s=2.0, fps=30.0)


def adb():
    cands = [os.environ.get('ADB', ''), 'adb',
             r'C:\Program Files\Unity\Hub\Editor\6000.3.9f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe']
    for c in cands:
        if not c:
            continue
        try:
            subprocess.run([c, 'version'], capture_output=True, check=True)
            return c
        except Exception:
            pass
    sys.exit('adb를 찾지 못함 (환경 변수 ADB로 경로 지정)')


def pull():
    a = adb()
    os.makedirs(OUT, exist_ok=True)
    src = f'/sdcard/Android/data/{PACKAGE}/files/measure'
    r = subprocess.run([a, 'shell', 'ls', src], capture_output=True, text=True)
    names = [n.strip() for n in r.stdout.split() if n.strip().endswith('.csv')]
    if not names:
        sys.exit(f'폰에 기록이 없음: {src} ({r.stderr.strip()})')
    for n in names:
        if not os.path.exists(os.path.join(OUT, n)):
            subprocess.run([a, 'pull', f'{src}/{n}', os.path.join(OUT, n)], check=True, capture_output=True)
            print('가져옴', n)
    print(f'{len(names)}개 → {OUT}')


def fnum(x):
    try:
        return float(x)
    except (TypeError, ValueError):
        return None


def read(path):
    note, frames, events, lines = '', [], [], []
    with open(path, encoding='utf-8') as f:
        for line in f:
            if line.startswith('#'):
                note = note or line[1:].strip()
            else:
                lines.append(line)
    for row in csv.DictReader(lines):
        if row['kind'] == 'F':
            frames.append(row)
        elif row['kind'] == 'E':
            events.append(row)
    return note, frames, events


def std_mm(points):
    if len(points) < 2:
        return None
    n = len(points)
    mean = [sum(p[i] for p in points) / n for i in range(3)]
    return math.sqrt(sum(sum((p[i] - mean[i]) ** 2 for i in range(3)) for p in points) / n) * 1000


def analyse(path):
    note, frames, events = read(path)
    res = dict(file=os.path.basename(path), note=note, images={})
    if not frames and not events:
        return res
    times = sorted({fnum(r['t']) for r in frames if fnum(r['t']) is not None})
    res['duration_s'] = round(times[-1] - times[0], 1) if len(times) > 1 else 0

    # 프레임 시간: 같은 t의 행은 한 프레임
    dts = {}
    for r in frames:
        t, dt = fnum(r['t']), fnum(r['dt'])
        if t is not None and dt:
            dts[t] = dt
    pulled_t = {fnum(r['t']) for r in frames if r['pulled'] == '1'}
    def fps(ts):
        d = [dts[t] for t in ts if t in dts]
        return round(len(d) / sum(d), 1) if d and sum(d) > 0 else None
    res['fps'] = fps(list(dts))
    res['fps_pulled'] = fps([t for t in dts if t in pulled_t]) if pulled_t else None

    by_image = defaultdict(list)
    for r in frames:
        by_image[r['image']].append(r)
    for name, rows in by_image.items():
        shown = [(fnum(r['t']), (fnum(r['shown_x']), fnum(r['shown_y']), fnum(r['shown_z'])))
                 for r in rows if r['world'] == '1' and r['vanished'] == '0' and fnum(r['shown_x']) is not None]
        raw = [(fnum(r['t']), (fnum(r['raw_x']), fnum(r['raw_y']), fnum(r['raw_z'])))
               for r in rows if r['state'] == 'Tracking' and fnum(r['raw_x']) is not None]
        info = {}
        for label, seq in (('shown', shown), ('raw', raw)):
            if len(seq) < 2:
                continue
            # 떨림: 30초 창(5초 간격) 중 가장 조용한 창 = 정지 상태의 떨림. 창이 30초보다 짧으면 전체
            span = seq[-1][0] - seq[0][0]
            win = min(30.0, span)
            best = None
            start = seq[0][0]
            while start + win <= seq[-1][0] + 1e-6:
                pts = [p for t, p in seq if start <= t <= start + win]
                s = std_mm(pts)
                if s is not None and (best is None or s < best):
                    best = s
                start += 5.0
            jumps = sum(1 for (t0, a), (t1, b) in zip(seq, seq[1:]) if math.dist(a, b) > 0.02)
            info[label] = dict(jitter_mm=round(best, 2) if best is not None else None, jumps=jumps,
                               jumps_per_min=round(jumps / max(span / 60, 1 / 60), 2), span_s=round(span, 1))
        info['tracking_ratio'] = round(sum(1 for r in rows if r['state'] == 'Tracking') / len(rows), 3)
        res['images'][name] = info

    # 등장 시간
    res['appear_s'] = [fnum(e['value']) for e in events if e['event'] == 'spawn' and fnum(e['value']) is not None]

    # 동시 추적: 두 그림 이상을 한 번이라도 추적한 뒤, 프레임마다 추적 중인 그림 수
    seen = set()
    both, total = 0, 0
    frame_rows = defaultdict(list)
    for r in frames:
        frame_rows[fnum(r['t'])].append(r)
    for t in sorted(frame_rows):
        for r in frame_rows[t]:
            if r['state'] == 'Tracking':
                seen.add(r['image'])
        if len(seen) >= 2:
            total += 1
            tracking = {r['image'] for r in frame_rows[t] if r['state'] == 'Tracking'}
            both += len(tracking & seen) >= 2
    res['both_tracking'] = round(both / total, 3) if total else None

    # 교체: 새 그림이 생기거나 다시 나타난 뒤 replaced로 사라진 그림까지의 시간
    replace = []
    appear_t = {}
    for e in events:
        t = fnum(e['t'])
        if e['event'] in ('spawn', 'reappear'):
            appear_t[e['image']] = t
        elif e['event'] == 'vanish' and e['value'] == 'replaced':
            newest = max(((ti, im) for im, ti in appear_t.items() if im != e['image'] and ti <= t), default=None)
            if newest:
                replace.append(round(t - newest[0], 2))
    res['replace_s'] = replace
    res['vanish'] = [(e['image'], e['value']) for e in events if e['event'] == 'vanish']
    res['anchor'] = dict(ok=sum(1 for e in events if e['event'] == 'anchor' and e['value'] == 'ok'),
                         fail=sum(1 for e in events if e['event'] == 'anchor' and e['value'] == 'fail'))
    return res


def mark(ok):
    return '' if ok is None else (' ✅' if ok else ' ❌')


def table(results):
    lines = ['| 파일 | 메모 | 길이 | 그림 | 정지 떨림 보임 (원래) | 큰 튐/분 보임 (원래) | 등장 | 동시 추적 | 교체 | fps (꺼냄) |',
             '|---|---|---|---|---|---|---|---|---|---|']
    for r in results:
        for i, (name, info) in enumerate(sorted(r['images'].items()) or [('-', {})]):
            s, w = info.get('shown', {}), info.get('raw', {})
            j = s.get('jitter_mm'); jp = s.get('jumps_per_min')
            jit = '' if j is None else f"{j} mm" + mark(j <= TARGET['jitter_mm'])
            jum = '' if jp is None else f"{jp}" + mark(jp <= TARGET['jumps_per_min'])
            first = i == 0
            appear = (f"{max(r['appear_s']):.2f}s (최대, {len(r['appear_s'])}번)" + mark(max(r['appear_s']) <= TARGET['appear_s'])) if first and r.get('appear_s') else ''
            both = (f"{r['both_tracking'] * 100:.0f}%" + mark(r['both_tracking'] >= TARGET['both_tracking'])) if first and r.get('both_tracking') is not None else ''
            rep = (f"{max(r['replace_s']):.2f}s (최대, {len(r['replace_s'])}번)" + mark(max(r['replace_s']) <= TARGET['replace_s'])) if first and r.get('replace_s') else ''
            fps = (f"{r.get('fps')}" + (f" ({r['fps_pulled']}{mark(r['fps_pulled'] >= TARGET['fps'])})" if r.get('fps_pulled') else '')) if first else ''
            lines.append(
                f"| {r['file'] if first else ''} | {r['note'].split(', device')[0] if first else ''} | {str(r.get('duration_s', '')) + 's' if first else ''} | {name} "
                f"| {jit} ({w.get('jitter_mm', '')}) | {jum} ({w.get('jumps_per_min', '')}) "
                f"| {appear} | {both} | {rep} | {fps} |")
    return '\n'.join(lines)


def main():
    if sys.argv[1:2] == ['pull']:
        pull()
        return
    paths = []
    for a in sys.argv[1:] or [OUT]:
        paths += sorted(glob.glob(os.path.join(a, 'hp_*.csv'))) if os.path.isdir(a) else [a]
    if not paths:
        sys.exit(f'기록 파일 없음 ({OUT}). 먼저 python ar_measure.py pull')
    results = [analyse(p) for p in paths]
    text = ('# AR 측정 결과\n\n목표: 정지 떨림 ≤ 5mm, 큰 튐 0회/분, 등장 ≤ 2초, 동시 추적 ≥ 80%, 교체 ≤ 2초, 꺼낸 동안 ≥ 30fps\n'
            '떨림은 30초 창 중 가장 조용한 창의 표준편차라 정지 시험(시험 1) 파일에서 읽는다. 괄호 안은 ARCore 원래 값(안정화 전)\n\n' + table(results) + '\n')
    for r in results:
        if r.get('vanish'):
            text += f"\n- {r['file']}: 사라짐 {r['vanish']}, 앵커 {r['anchor']}"
    print(text)
    os.makedirs(OUT, exist_ok=True)
    open(os.path.join(OUT, 'report.md'), 'w', encoding='utf-8').write(text)


if __name__ == '__main__':
    main()
