# 앱 그림 20장 채우기 (12/03 결정): 인식 점수 75점 이상 명화를 파이프라인으로 차례로 만들어 Unity로 복사
#   python appset_build.py          → 아래 목록 중 아직 out_<key>/scene.json이 없는 것만 만듦 (--to-unity)
#   python appset_build.py --list   → 목록과 상태만 보기
# 다 만든 뒤 Unity 메뉴 Hearing Painting → 새 그림 등록 (Resources 훑기). 로그는 appset_build.log
# 키 p005는 철 압연 공장(인식 점수 20, 앱에서 뺌)에 썼으므로 p006부터
import json, os, subprocess, sys, time

sys.stdout.reconfigure(encoding='utf-8')
HERE = os.path.dirname(os.path.abspath(__file__))
P = os.path.normpath(os.path.join(HERE, '..', 'paintings'))
PY = os.path.join(HERE, '.venv', 'Scripts', 'python.exe')

LIST = [  # 키, 그림 파일, 제목, 작가, 연도 (인식 점수는 appset_fetch.py score / 평가셋 1600px 저장본)
    ('p006', 'appset/grandejatte.jpg', '그랑드자트 섬의 일요일 오후', '조르주 쇠라', '1884'),        # 100
    ('p007', 'appset/boatingparty.jpg', '뱃놀이 일행의 점심', '르누아르', '1881'),                 # 100
    ('p008', 'newset/01_nightwatch.jpg', '야경', '렘브란트', '1642'),                             # 100
    ('p009', 'newset/02_liberty.jpg', '민중을 이끄는 자유의 여신', '외젠 들라크루아', '1830'),       # 100
    ('p010', 'appset/childrensgames.jpg', '아이들의 놀이', '피터르 브뤼헐', '1560'),               # 100
    ('p011', 'appset/babel.jpg', '바벨탑', '피터르 브뤼헐', '1563'),                              # 100
    ('p012', 'appset/medusa.jpg', '메두사호의 뗏목', '테오도르 제리코', '1819'),                   # 100
    ('p013', 'appset/napoleon.jpg', '알프스를 넘는 나폴레옹', '자크루이 다비드', '1801'),           # 100
    ('p014', 'appset/danceclass.jpg', '발레 수업', '에드가 드가', '1874'),                         # 100
    ('p015', 'appset/venus.jpg', '비너스의 탄생', '산드로 보티첼리', '1485'),                       # 95
    ('p016', 'appset/thirdmay.jpg', '1808년 5월 3일', '프란시스코 고야', '1814'),                  # 85
    ('p017', 'appset/waterlilies.jpg', '수련 연못 위의 다리', '클로드 모네', '1899'),               # 90
    ('p018', 'appset/littlestreet.jpg', '작은 거리', '요하네스 페르메이르', '1658'),                # 95
    ('p019', 'evalset/19_peasantwedding.jpg', '농민의 결혼식', '피터르 브뤼헐', '1567'),           # 100
    ('p020', 'evalset/23_tuileries.jpg', '튈르리 공원의 음악회', '에두아르 마네', '1862'),          # 100
    ('p021', 'evalset/10_inwang.jpg', '인왕제색도', '정선', '1751'),                               # 80
    ('p022', 'evalset/18_milkmaid.jpg', '우유 따르는 여인', '요하네스 페르메이르', '1658'),         # 75
    ('p023', 'appset/starrynight.jpg', '별이 빛나는 밤', '빈센트 반 고흐', '1889'),                 # 85 (처음 받은 것은 론강 그림이라 다시 받음)
]


def done(key):
    return os.path.exists(os.path.join(HERE, f'out_{key}', 'scene.json'))


def main():
    if '--list' in sys.argv:
        for key, f, title, artist, year in LIST:
            print(f"{key} {'완료' if done(key) else '    '} {title} ({artist}, {year})")
        return
    log = open(os.path.join(HERE, 'appset_build.log'), 'a', encoding='utf-8')
    todo = [x for x in LIST if not done(x[0])]
    print(f'만들 그림 {len(todo)}장', flush=True)
    for i, (key, f, title, artist, year) in enumerate(todo, 1):
        t = time.time()
        print(f'[{i}/{len(todo)}] {key} {title} 시작', flush=True)
        log.write(f'\n===== {key} {title} {time.strftime("%Y-%m-%d %H:%M:%S")}\n'); log.flush()
        r = subprocess.run([PY, os.path.join(HERE, 'pipeline.py'), os.path.join(P, f), '--key', key, '--title', title,
                            '--artist', artist, '--year', year, '--to-unity'],
                           cwd=HERE, stdout=log, stderr=subprocess.STDOUT, env=dict(os.environ, PYTHONIOENCODING='utf-8'))
        print(f'[{i}/{len(todo)}] {key} {"완료" if r.returncode == 0 else "실패"} ({time.time() - t:.0f}초)', flush=True)
    print('끝', flush=True)


if __name__ == '__main__':
    main()
