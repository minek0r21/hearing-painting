# 만든 그림의 소리원을 손으로 고치기 (12/04: 9B는 같은 그림에 늘 같은 답 → 다시 돌려도 같으므로 문제 소리원만 고침)
#   python fix_sources.py fixes.json            → 이름 바꾸기·소리원 교체를 적용 (out_<key>와 Unity 사본 둘 다)
#   python fix_sources.py fixes.json --regen    → 교체한 소리원의 소리를 새로 만들고 (pipeline --regen) Gemini 답지로 다시 채점
# fixes.json: {"p010": {"rename": {"소리원id": "새 이름"}, "add": [{새 소리원}], "replace": {"옛 id": {"id": .., "label": .., "type": .., "u": .., "v": ..,
#                                  "prompt": .., "object_en": .., "description": .., "source_type": "point|ambient"}}}}
# 교체한 소리원의 깊이는 depth.bytes로 다시 구해, 기존 소리원들의 깊이 배치(0.1~0.9)에 맞춰 넣는다 (기존 소리원 깊이는 그대로)
import json, os, shutil, sys

import numpy as np

sys.stdout.reconfigure(encoding='utf-8')
HERE = os.path.dirname(os.path.abspath(__file__))
from paths import UNITY_RES   # 작업 폴더·저장소 구조 모두 지원


def far_grid(out):
    b = open(os.path.join(out, 'depth.bytes'), 'rb').read()
    cols, rows = np.frombuffer(b[:4], '<u2')
    return np.frombuffer(b[4:], np.uint8).reshape(rows, cols).astype(np.float32) / 255


def far_at(grid, u, v):
    rows, cols = grid.shape
    return float(grid[min(int(v * rows), rows - 1), min(int(u * cols), cols - 1)])


def place_depth(scene, new, grid):
    if new['source_type'] == 'ambient':
        new['depth'] = 1.0
        return
    pts = [s for s in scene['sources'] if s is not new and s.get('source_type', 'point') == 'point']
    f = far_at(grid, new['u'], new['v'])
    if len(pts) >= 2:
        x = np.array([far_at(grid, s['u'], s['v']) for s in pts]); y = np.array([s['depth'] for s in pts])
        a, b = np.polyfit(x, y, 1) if np.ptp(x) > 1e-3 else (0.0, float(y.mean()))
        new['depth'] = float(np.clip(a * f + b, 0.1, 0.9))
    else:
        new['depth'] = float(np.clip(0.1 + 0.8 * f, 0.1, 0.9))


def apply(key, fx):
    out = os.path.join(HERE, 'out_' + key)
    path = os.path.join(out, 'scene.json')
    scene = json.load(open(path, encoding='utf-8'))
    ids = {s['id']: s for s in scene['sources']}
    log = scene.setdefault('manual_fixes', [])
    for sid, label in fx.get('rename', {}).items():
        if sid not in ids:
            raise RuntimeError(f'[{key}] 소리원 {sid} 없음: {list(ids)}')
        if ids[sid]['label'] != label:
            log.append(f"이름 {ids[sid]['label']} → {label}")
            print(f'  {key} 이름 {ids[sid]["label"]} → {label}')
            ids[sid]['label'] = label
    grid = far_grid(out) if fx.get('replace') else None
    replaced = []
    for old, new in fx.get('replace', {}).items():
        if old not in ids:
            if new['id'] in ids:
                replaced.append(new['id']); continue      # 이미 적용됨
            raise RuntimeError(f'[{key}] 소리원 {old} 없음: {list(ids)}')
        s = ids[old]
        for f in (os.path.join(out, 'sounds', s['file'] + '.wav'), os.path.join(UNITY_RES, key, 'sounds', s['file'] + '.wav')):
            if os.path.exists(f):
                os.remove(f)
            if os.path.exists(f + '.meta'):
                os.remove(f + '.meta')
        log.append(f"교체 {s['label']}({old}) → {new['label']}({new['id']})")
        print(f'  {key} 교체 {s["label"]} → {new["label"]}')
        for k in ('seed', 'lufs', 'quiet'):
            s.pop(k, None)
        s.update(new); s['file'] = s['id']; s['by'] = 'manual'
        s.setdefault('volume', 0.8); s.setdefault('description', ''); s.setdefault('object_en', '')
        place_depth(scene, s, grid)
        replaced.append(s['id'])
    for new in fx.get('add', []):          # 빠진 필수 소리를 새 소리원으로 더하기
        if new['id'] in ids:
            replaced.append(new['id']); continue           # 이미 적용됨
        grid = grid if grid is not None else far_grid(out)
        s = dict(new); s['file'] = s['id']; s['by'] = 'manual'
        s.setdefault('volume', 0.8); s.setdefault('description', ''); s.setdefault('object_en', '')
        scene['sources'].append(s); ids[s['id']] = s
        place_depth(scene, s, grid)
        log.append(f"추가 {s['label']}({s['id']})")
        print(f'  {key} 추가 {s["label"]}')
        replaced.append(s['id'])
    json.dump(scene, open(path, 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
    dst = os.path.join(UNITY_RES, key)
    if os.path.isdir(dst):
        shutil.copy(path, os.path.join(dst, 'scene.json'))
    return replaced


def rescore(key):
    # 답지는 처음 만들 때 받은 answers_gemini.json 그대로 (같은 답지로 고치기 전후 비교)
    from PIL import Image
    import gemini_tools
    out = os.path.join(HERE, 'out_' + key)
    path = os.path.join(out, 'scene.json')
    scene = json.load(open(path, encoding='utf-8'))
    ans = json.load(open(os.path.join(out, 'answers_gemini.json'), encoding='utf-8'))['sources']
    img = Image.open(os.path.join(out, 'reference.jpg')).convert('RGB'); img.thumbnail((1600, 1600))
    pred = [dict(label_ko=s['label'], sound_en=s['prompt'], ground_phrase_en=s['object_en']) for s in scene['sources']]
    r = gemini_tools.score(img, ans, pred)
    if r:
        scene.setdefault('quality_before_fix', scene.get('quality'))
        scene['quality'] = {'gemini': r}
        json.dump(scene, open(path, 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
        dst = os.path.join(UNITY_RES, key, 'scene.json')
        if os.path.exists(dst):
            shutil.copy(path, dst)
        print(f"  {key} 다시 채점: 필수 {r.get('required')} 지어냄 {r.get('invented_n')} 놓침 {r.get('missed')} 지어낸 것 {r.get('invented_items')}")


def regen_all(jobs):
    # 소리 모델을 한 번만 올려 고친 소리원을 모두 만든다 (소리원마다 pipeline --regen을 따로 돌리면 모델을 매번 다시 올림)
    import pipeline as P
    which = 'sa3m'
    pipe, sr, gen = P.make_generator(which)
    for key, ids in jobs:
        out = os.path.join(HERE, 'out_' + key)
        path = os.path.join(out, 'scene.json')
        scene = json.load(open(path, encoding='utf-8'))
        which_scene = scene.get('audio_model', which)
        for s in scene['sources']:
            if s['id'] in ids:
                if s.get('seed') is not None and os.path.exists(os.path.join(out, 'sounds', s['file'] + '.wav')):
                    continue          # 이미 만든 소리 (중간에 멈췄다 다시 돌린 경우)
                P.render_sound(s, gen, sr, out, int(s.get('seed') or P.SEED))
                print(f'  {key} {s["label"]} 소리 완료', flush=True)
        if which_scene != which:
            print(f'  주의: {key}는 {which_scene}로 만든 그림 (고친 소리만 {which})', flush=True)
        json.dump(scene, open(path, 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
        P.report(scene, out, {})
        for sid in ids:
            P.to_unity(key, out, scene, only=sid)
    del pipe; P.free()


def main():
    fixes = json.load(open(sys.argv[1], encoding='utf-8'))
    jobs = []
    for key, fx in fixes.items():
        replaced = apply(key, fx)
        if replaced:
            jobs.append((key, replaced))
    if '--regen' in sys.argv and jobs:
        regen_all(jobs)
        for key, _ in jobs:
            rescore(key)


if __name__ == '__main__':
    main()
