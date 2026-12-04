"""Run with system Python + Pillow to draw both native panel textures."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
from functools import lru_cache
import math
import re
import sys

BG, PANEL, GRID = '#171c23', '#20262e', '#34404b'
FG, MUTED, BLUE, GREEN, GOLD = '#d5dde5', '#91a1ae', '#85c5e4', '#81cba9', '#e4b676'
ROOT = Path(__file__).resolve().parents[1]
DEST = Path(sys.argv[1])
DEST.mkdir(parents=True, exist_ok=True)


def canvas(size):
    global image, draw
    image = Image.new('RGB', size, BG)
    draw = ImageDraw.Draw(image)


@lru_cache(maxsize=None)
def monospace(size):
    return ImageFont.truetype(str(ROOT / 'Development/ArtSources/Typography20261204/raster_sources/fonts/SourceCodePro-Regular.ttf'), size)


def label(x, y, value, color=FG, size=24, code=False):
    font = monospace(size) if code else ImageFont.truetype(str(ROOT / 'Assets/Fonts/SourceSans3-Regular.ttf'), size)
    draw.text((x, y), value, font=font, fill=color)


def chart(x, y, width, height, title, unit):
    label(x, y, title, FG)
    for i in range(5):
        gy = y + 50 + i * height / 4
        draw.line((x+64, gy, x+width, gy), GRID)
        label(x, gy-10, str(80-i*20), MUTED, 17)
    for i, color in enumerate((GREEN, BLUE, GOLD)):
        points = []
        for j in range(101):
            wave = math.sin(j*.13+i)*.065 + math.sin(j*1.71+i)*.035
            spike = .16*math.exp(-((j-68-i*3)/4)**2)
            points.append((x+64+(width-64)*j/100, y+50+height*(.28+i*.20+wave-spike)))
        draw.line(points, color, 3)
    label(x+62, y+height+57, '14:20', MUTED, 17)
    label(x+width-70, y+height+57, unit, MUTED, 17)


canvas((2048,864))
draw.rectangle((0,0,304,830), fill=PANEL)
draw.rectangle((0,0,2048,54), fill='#282f38')
label(22,12,'EXPLORER', MUTED)
label(328,12,'deploy.rs', GOLD)
label(550,12,'metrics.json', MUTED)
label(1430,12,'Observability   /   live', GREEN)
for i, name in enumerate(('v  WORKSPACE','  v src/','    v core/','      deploy.rs','      boss_ai.cs','    mod.rs','  > tests/','  metrics.json','  Cargo.toml','  README.md')):
    label(18,92+i*42,name,FG if i!=3 else GOLD,22,code=True)
    if i in (3,4,5,7,8,9):
        draw.rectangle((22,106+i*42,29,114+i*42),fill=BLUE if i%2 else GREEN)
code = '''use crate::core::{Cluster, Release};
use tracing::{info, warn};

pub fn deploy() -> Result<(), Error> {
    let cluster = Cluster::connect()?;
    let release = Release::from_env()?;
    let targets = cluster.healthy_nodes();
    for node in targets {
        let latency = node.ping()?;
        if latency.as_millis() > 80 {
            warn!(host = %node, "slow response");
            continue;
        }
        node.install(&release)?;
        info!(rev = %release.id, "ready");
    }
    Ok(())
}

#[test]
fn deploy_friday() {
+   deploy().expect("пятница");
}'''.splitlines()
for i,line in enumerate(code):
    y=89+i*30
    if line.startswith('+'):
        draw.rectangle((306,y,1398,y+29),fill='#264335')
    label(325,y,str(i+1).rjust(2),MUTED,23,code=True)
    x=385
    for token in re.findall(r'"[^"]*"|\w+|[^\w"]',line):
        color = BLUE if token in 'use pub fn let for in if continue'.split() else GREEN if token.startswith('"') else GOLD if token[:1].isupper() else FG
        label(x,y,token,color,23,code=True)
        x+=len(token)*13.8
draw.line((1400,55,1400,830),GRID,2)
for i,(title,unit) in enumerate((('CPU   worker pool','%'),('RAM   resident set','GiB'))):
    chart(1430,85+i*215,580,102,title,unit)
label(1430,540,'Deployment topology',FG)
nodes=[(1460,674,'gateway'),(1650,612,'worker A'),(1650,739,'worker B'),(1870,674,'store')]
for a,b in ((0,1),(0,2),(1,3),(2,3)):
    x,y,_=nodes[a]; u,v,_=nodes[b]
    draw.line((x+110,y+18,u,v+18),BLUE,2)
for x,y,name in nodes:
    draw.rounded_rectangle((x,y,x+110,y+37),5,fill=PANEL,outline=GREEN)
    label(x+10,y+6,name,FG,18)
draw.rectangle((0,826,2048,864),fill='#263e50')
label(20,829,'main*    UTF-8    Rust 1.85    0 errors    42 warnings',FG,22)
image.save(DEST/'ide.png')

canvas((1024,1728))
label(36,24,'Operations / Production',FG,34)
label(38,84,'api-east     p50 / p95 / p99',GREEN)
chart(38,148,938,158,'Request latency','ms')
chart(38,411,938,158,'Throughput','req/s')
draw.rectangle((0,690,1024,747),fill=PANEL)
label(34,704,'TERMINAL    build@runner-03     ~/core',FG)
messages = ['[INFO] resolving workspace dependencies','[INFO] compiling core v1.8.5','[INFO] checking deployment manifest','[INFO] health probe: 3/3 ready','[WARN] prod_stability=38%','[INFO] build_prod: OK','$ git push --force origin main','remote: validating objects: 100%','[INFO] revision accepted']
for i in range(27):
    msg=messages[i%len(messages)]
    label(32,770+i*34,f'14:27:{i+12:02d}  ',MUTED,code=True)
    label(188,770+i*34,msg,GOLD if 'WARN' in msg else BLUE if msg.startswith('$') else GREEN,25,code=True)
image.save(DEST/'terminal.png')
