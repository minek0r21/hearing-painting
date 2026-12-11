# 앱에 넣을 유명 명화 후보 받기 (12/03 결정: 앱 그림 20장, 많은 사람이 아는 명화 위주) — 위키미디어 공용, 퍼블릭 도메인만
#   python appset_fetch.py            → 03_제작/paintings/appset/<이름>.jpg, appset.json, _contact_sheet.jpg
#   python appset_fetch.py score      → 각 그림의 ARCore 인식 점수(파이프라인과 같은 1600px 저장) → appset.json에 기록
# 받을 때 긴 변 2400px로 받는다(파이프라인이 1600px로 줄임). 이미 받은 파일은 건너뜀
import io, json, os, subprocess, sys, time, glob
from PIL import Image, ImageDraw, ImageFont

sys.stdout.reconfigure(encoding='utf-8')
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from paths import FONT, PAINTINGS  # noqa: E402

OUT = os.path.join(PAINTINGS, 'appset')
os.makedirs(OUT, exist_ok=True)
UA = 'HearingPaintingStudentProject/1.0 (educational use)'

LIST = [  # 이름, 제목, 작가, 연도, 검색어
    ('grandejatte', '그랑드자트 섬의 일요일 오후', '쇠라', '1884', 'Georges Seurat A Sunday on La Grande Jatte 1884 Art Institute Chicago'),
    ('boatingparty', '뱃놀이 일행의 점심', '르누아르', '1881', 'Renoir Luncheon of the Boating Party Phillips Collection'),
    ('childrensgames', '아이들의 놀이', '브뤼헐', '1560', 'Pieter Bruegel the Elder Children\'s Games Google Art Project'),
    ('proverbs', '네덜란드 속담', '브뤼헐', '1559', 'Pieter Bruegel the Elder Netherlandish Proverbs Google Art Project'),
    ('babel', '바벨탑', '브뤼헐', '1563', 'Pieter Bruegel the Elder The Tower of Babel Vienna Google Art Project'),
    ('peasantdance', '농민의 춤', '브뤼헐', '1567', 'Pieter Bruegel the Elder Peasant Dance Kunsthistorisches 1567'),
    ('carnivallent', '사육제와 사순절의 싸움', '브뤼헐', '1559', 'Bruegel Fight Between Carnival and Lent 1559'),
    ('thirdmay', '1808년 5월 3일', '고야', '1814', 'Goya El Tres de Mayo 1808 Prado'),
    ('medusa', '메두사호의 뗏목', '제리코', '1819', 'Gericault The Raft of the Medusa Louvre'),
    ('temeraire', '전함 테메레르', '터너', '1839', 'Turner The Fighting Temeraire National Gallery'),
    ('angelus', '만종', '밀레', '1857', 'Jean-François Millet The Angelus Orsay'),
    ('rhone', '론강의 별이 빛나는 밤', '반 고흐', '1888', 'Van Gogh Starry Night Google Art Project'),   # 검색 결과가 론강 그림이었음 (35점)
    ('starrynight', '별이 빛나는 밤', '반 고흐', '1889', 'Van Gogh The Starry Night MoMA 1889 Saint-Remy'),
    ('wheatcrows', '까마귀가 나는 밀밭', '반 고흐', '1890', 'Van Gogh Wheatfield with Crows'),
    ('parasol', '양산을 든 여인', '모네', '1875', 'Claude Monet Woman with a Parasol Madame Monet and Her Son'),
    ('impression', '인상, 해돋이', '모네', '1872', 'Claude Monet Impression Sunrise Marmottan'),
    ('venus', '비너스의 탄생', '보티첼리', '1485', 'Sandro Botticelli The Birth of Venus Google Art Project'),
    ('napoleon', '알프스를 넘는 나폴레옹', '다비드', '1801', 'Jacques-Louis David Napoleon Crossing the Alps Malmaison'),
    ('danceclass', '발레 수업', '드가', '1874', 'Edgar Degas The Dance Class Orsay 1874'),
    ('lastsupper', '최후의 만찬', '레오나르도 다 빈치', '1498', 'Leonardo da Vinci The Last Supper high resolution'),
    ('floorscrapers', '마루를 깎는 사람들', '카유보트', '1875', 'Gustave Caillebotte The Floor Scrapers Orsay'),
    ('ssireum', '씨름', '김홍도', '18세기', 'Kim Hong-do Ssireum Danwon pungsokdo'),
    ('seodang', '서당', '김홍도', '18세기', 'Kim Hong-do Seodang Danwon pungsokdo'),
    ('waterlilies', '수련 연못 위의 다리', '모네', '1899', 'Claude Monet Bridge over a Pond of Water Lilies Metropolitan'),
    ('littlestreet', '작은 거리', '페르메이르', '1658', 'Johannes Vermeer The Little Street Rijksmuseum'),
]


def get(url, params=None):
    cmd = ['curl', '-s', '-L', '-A', UA, '--max-time', '180']
    if params:
        cmd += ['-G'] + sum([['--data-urlencode', f'{k}={v}'] for k, v in params.items()], [])
    return subprocess.run(cmd + [url], capture_output=True, check=True).stdout


def commons_search(q):
    r = json.loads(get('https://commons.wikimedia.org/w/api.php', params={
        'action': 'query', 'generator': 'search', 'gsrsearch': q + ' filetype:bitmap', 'gsrnamespace': 6, 'gsrlimit': 8,
        'prop': 'imageinfo', 'iiprop': 'url|size|extmetadata', 'iiurlwidth': 2400,
        'iiextmetadatafilter': 'LicenseShortName', 'format': 'json'}))
    pages = sorted(r.get('query', {}).get('pages', {}).values(), key=lambda p: p.get('index', 99))
    for p in pages:
        ii = p['imageinfo'][0]
        lic = ii.get('extmetadata', {}).get('LicenseShortName', {}).get('value', '')
        if 'public domain' in lic.lower() and ii['width'] >= 1200 and ii['height'] >= 700:
            return p['title'], ii.get('thumburl') or ii['url'], lic
    return None


def load_meta():
    path = os.path.join(OUT, 'appset.json')
    return {m['slug']: m for m in json.load(open(path, encoding='utf-8'))} if os.path.exists(path) else {}


def save_meta(meta):
    json.dump(list(meta.values()), open(os.path.join(OUT, 'appset.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)


def fetch():
    meta = load_meta()
    for slug, title, artist, year, q in LIST:
        path = os.path.join(OUT, f'{slug}.jpg')
        if os.path.exists(path) and slug in meta:
            print(f'{slug}: 이미 받음'); continue
        try:
            found = None
            for attempt in range(4):
                try:
                    time.sleep(4); found = commons_search(q); break
                except json.JSONDecodeError:
                    time.sleep(30 * (attempt + 1))
            if not found:
                print(f'{slug}: 찾지 못함'); continue
            time.sleep(3)
            im = Image.open(io.BytesIO(get(found[1]))).convert('RGB'); im.thumbnail((2400, 2400))
            im.save(path, quality=95, progressive=False)
            meta[slug] = dict(slug=slug, title=title, artist=artist, year=year, file=os.path.basename(path), commons=found[0], license=found[2], size=list(im.size))
            save_meta(meta)
            print(f'{slug:14s} {im.size} {found[0][:90]}')
        except Exception as e:
            print(f'{slug}: 오류 {type(e).__name__} {e}')
    sheet(meta)


def sheet(meta):
    items = list(meta.values()); cols = 5; cw, ch = 300, 240
    rows = (len(items) + cols - 1) // cols
    s = Image.new('RGB', (cols * cw, rows * (ch + 30)), (245, 242, 236)); d = ImageDraw.Draw(s); f = ImageFont.truetype(FONT, 14)
    for i, m in enumerate(items):
        x, y = (i % cols) * cw, (i // cols) * (ch + 30)
        im = Image.open(os.path.join(OUT, m['file'])); im.thumbnail((cw - 10, ch - 10)); s.paste(im, (x + 5, y + 5))
        d.text((x + 5, y + ch + 4), f"{m['slug']} {m.get('arcore', '')}", fill=(20, 20, 20), font=f)
    s.save(os.path.join(OUT, '_contact_sheet.jpg'), quality=85)


def score():
    sys.path.insert(0, HERE)
    import tempfile
    from pipeline import arcoreimg_path, arcore_score
    tool = arcoreimg_path()
    if not tool:
        sys.exit('arcoreimg.exe 없음 (Unity로 프로젝트를 한 번 열어야 생김)')
    meta = load_meta(); tmp = tempfile.mkdtemp()
    for m in meta.values():
        img = Image.open(os.path.join(OUT, m['file'])).convert('RGB'); img.thumbnail((1600, 1600))
        best = -1
        for name, kw in (('q95', dict(quality=95)), ('q100', dict(quality=100, subsampling=0))):
            p = os.path.join(tmp, f"{m['slug']}_{name}.jpg"); img.save(p, 'JPEG', progressive=False, **kw)
            s = arcore_score(p, tool)
            best = max(best, s if s is not None else -1)
        m['arcore'] = best
        print(f"{best:4d} {m['slug']}", flush=True)
    save_meta(meta); sheet(meta)


if __name__ == '__main__':
    score() if sys.argv[1:] == ['score'] else fetch()
