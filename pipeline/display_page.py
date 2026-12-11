# 모니터에 그림을 띄우는 페이지 만들기 (측정·데모용): python display_page.py → ../paintings/display.html
# 앱에 등록된 그림(Resources/HearingPainting/*/scene.json + ReferenceImages/<key>.jpg)을 모두 넣는다.
# 조작: ← → 그림 넘기기, 숫자 + Enter 그 번호로, T = 두 장 나란히(시험 4), B = 직전 그림과 바꾸기(시험 5), I = 이름 표시, F = 전체 화면
import json, os, sys

sys.stdout.reconfigure(encoding='utf-8')
from paths import UNITY_RES as RES, REF_DIR as REF, PAINTINGS   # 작업 폴더·저장소 구조 모두 지원

OUT = os.path.join(PAINTINGS, 'display.html')


def scene_of(key):
    for p in (os.path.join(RES, key, 'scene.json'), os.path.join(RES, 'scene.json') if key == 'rainy_day' else ''):
        if p and os.path.exists(p):
            return json.load(open(p, encoding='utf-8'))
    return {}


def main():
    items = []
    for f in sorted(os.listdir(REF)):
        if not f.endswith('.jpg'):
            continue
        key = f[:-4]
        s = scene_of(key)
        items.append(dict(key=key, title=s.get('title', key), artist=s.get('artist', ''), year=s.get('year', ''),
                          effect=s.get('effect', 'none'), n=len(s.get('sources', []))))
    order = {'rainy_day': 0, 'hunters': 1}
    items.sort(key=lambda x: (order.get(x['key'], 2), x['key']))
    html = PAGE.replace('/*ITEMS*/', json.dumps(items, ensure_ascii=False))
    open(OUT, 'w', encoding='utf-8', newline='\n').write(html)
    print(f'{OUT} ({len(items)}장)')


PAGE = r'''<!DOCTYPE html>
<html lang="ko"><head><meta charset="utf-8"><title>들리는 그림: 그림 띄우기</title>
<style>
  html, body { margin: 0; height: 100%; background: #000; color: #ccc; font-family: "Malgun Gothic", sans-serif; overflow: hidden; }
  #stage { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; gap: 4vw; }
  #stage img { max-height: 100vh; object-fit: contain; }
  #stage.one img { max-width: 100vw; }
  #stage.two img { max-width: 46vw; }
  #info { position: absolute; left: 16px; bottom: 12px; font-size: 18px; background: rgba(0,0,0,.6); padding: 6px 10px; border-radius: 6px; }
  #help { position: absolute; right: 16px; bottom: 12px; font-size: 14px; color: #888; }
  .hide { display: none; }
</style></head>
<body>
<div id="stage" class="one"></div>
<div id="info"></div>
<div id="help">← → 넘기기 · 번호+Enter · T 두 장 · B 직전 그림과 바꾸기 · I 이름 · F 전체 화면</div>
<script>
const ITEMS = /*ITEMS*/;
// 작업 폴더(03_제작/paintings)와 저장소(paintings) 둘 다에서 열리도록 그림 위치를 차례로 시도
const BASES = ['../../AR_Midterm/Assets/HearingPainting/ReferenceImages/', '../unity/Assets/HearingPainting/ReferenceImages/'];
let i = 0, prev = 0, two = false, typed = '';
const stage = document.getElementById('stage'), info = document.getElementById('info'), help = document.getElementById('help');
function img(k) {
  const im = new Image(); let b = 0;
  im.onerror = () => { if (++b < BASES.length) im.src = BASES[b] + k + '.jpg'; };
  im.src = BASES[0] + k + '.jpg'; return im;
}
function label(n) { const t = ITEMS[n]; return `${n + 1}. ${t.title} (${t.artist}${t.year ? ', ' + t.year : ''}) · 소리원 ${t.n}${t.effect !== 'none' ? ' · ' + t.effect : ''}`; }
function show() {
  stage.innerHTML = ''; stage.className = two ? 'two' : 'one';
  stage.appendChild(img(ITEMS[i].key));
  if (two) stage.appendChild(img(ITEMS[(i + 1) % ITEMS.length].key));
  info.textContent = two ? label(i) + '   |   ' + label((i + 1) % ITEMS.length) : label(i);
}
function go(n) { n = (n + ITEMS.length) % ITEMS.length; if (n !== i) { prev = i; i = n; } show(); }
addEventListener('keydown', e => {
  if (e.key === 'ArrowRight' || e.key === ' ') go(i + 1);
  else if (e.key === 'ArrowLeft') go(i - 1);
  else if (/^[0-9]$/.test(e.key)) typed += e.key;
  else if (e.key === 't' || e.key === 'T') { two = !two; show(); }
  else if (e.key === 'Enter' && typed) { go(+typed - 1); typed = ''; }
  else if (e.key === 'b' || e.key === 'B') go(prev);
  else if (e.key === 'i' || e.key === 'I') { info.classList.toggle('hide'); help.classList.toggle('hide'); }
  else if (e.key === 'f' || e.key === 'F') { document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen(); }
  else if (e.key === 'Escape') typed = '';
});
show();
// 글자가 그림 위에 남으면 인식에 방해될 수 있어 4초 뒤 숨김 (I로 다시 보기)
setTimeout(() => { info.classList.add('hide'); help.classList.add('hide'); }, 4000);
</script>
</body></html>
'''

if __name__ == '__main__':
    main()
