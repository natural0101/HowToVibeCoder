import json, math, html, textwrap, zipfile
from pathlib import Path
from reportlab.pdfgen import canvas
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.colors import HexColor

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'outputs'; OUT.mkdir(exist_ok=True)
SRC=OUT/'F1_editable'; SRC.mkdir(exist_ok=True)
D=json.loads((ROOT/'work/geometry_audit.json').read_text(encoding='utf-8'))
pdfmetrics.registerFont(TTFont('Arial',r'C:/Windows/Fonts/arial.ttf'))
pdfmetrics.registerFont(TTFont('ArialB',r'C:/Windows/Fonts/arialbd.ttf'))
W,H=1440,1000
INK='#20333B'; MUT='#59696B'; PAPER='#FAF8F1'; GRID='#D7DDD7'; WALL='#33464B'
BASE='#237F77'; WEST='#A56B18'; EAST='#71548D'; NORTH='#AD4D35'; BLUE='#267A9D'
C=canvas.Canvas(str(OUT/'F1_Level_Design.pdf'),pagesize=(W,H))
C.setTitle('How to Vibe Coder | Первый этаж: пространство и обучение')
C.setAuthor('Level design proposal | 05.12.2026')
pages=[]; s=[]
def rect(x,y,w,h,fill=None,stroke=None,sw=1):
    C.setLineWidth(sw)
    if fill: C.setFillColor(HexColor(fill))
    if stroke: C.setStrokeColor(HexColor(stroke))
    C.rect(x,H-y-h,w,h,stroke=int(bool(stroke)),fill=int(bool(fill)))
    s.append(f'<rect x="{x:.2f}" y="{y:.2f}" width="{w:.2f}" height="{h:.2f}" fill="{fill or "none"}" stroke="{stroke or "none"}" stroke-width="{sw}"/>')
def line(points,color=INK,sw=1,dash=False):
    C.setStrokeColor(HexColor(color)); C.setLineWidth(sw); C.setDash([7,5] if dash else [])
    p=C.beginPath(); p.moveTo(points[0][0],H-points[0][1])
    for x,y in points[1:]: p.lineTo(x,H-y)
    C.drawPath(p); C.setDash([])
    s.append(f'<polyline points="{" ".join(f"{x:.2f},{y:.2f}" for x,y in points)}" fill="none" stroke="{color}" stroke-width="{sw}"'+(' stroke-dasharray="7 5"' if dash else '')+'/>')
def poly(points,fill,stroke=None,sw=1):
    C.setFillColor(HexColor(fill)); C.setLineWidth(sw)
    if stroke:C.setStrokeColor(HexColor(stroke))
    p=C.beginPath();p.moveTo(points[0][0],H-points[0][1])
    for x,y in points[1:]:p.lineTo(x,H-y)
    p.close();C.drawPath(p,fill=1,stroke=int(bool(stroke)))
    s.append(f'<polygon points="{" ".join(f"{x:.2f},{y:.2f}" for x,y in points)}" fill="{fill}" stroke="{stroke or "none"}" stroke-width="{sw}"/>')
def text(x,y,t,size=18,color=INK,bold=False):
    C.setFillColor(HexColor(color)); C.setFont('ArialB' if bold else 'Arial',size); C.drawString(x,H-y,t)
    s.append(f'<text x="{x:.2f}" y="{y:.2f}" font-family="Arial" font-size="{size}" font-weight="{700 if bold else 400}" fill="{color}">{html.escape(t)}</text>')
def wrap(x,y,t,width,size=18,color=INK,bold=False,leading=None):
    leading=leading or size*1.35; yy=y
    for para in t.split('\n'):
        words=para.split(); row=''
        for word in words:
            test=(row+' '+word).strip()
            if pdfmetrics.stringWidth(test,'ArialB' if bold else 'Arial',size)>width and row:
                text(x,yy,row,size,color,bold);yy+=leading;row=word
            else:row=test
        if row:text(x,yy,row,size,color,bold);yy+=leading
    return yy
def arrow(points,color=BASE,sw=4,dash=False):
    line(points,color,sw,dash)
    a,b=points[-2:]; ang=math.atan2(b[1]-a[1],b[0]-a[0]); n=10
    poly([b,(b[0]-n*math.cos(ang-.5),b[1]-n*math.sin(ang-.5)),(b[0]-n*math.cos(ang+.5),b[1]-n*math.sin(ang+.5))],color)
def tag(x,y,t,color=INK,w=None):
    w=w or max(28,pdfmetrics.stringWidth(t,'ArialB',15)+14)
    rect(x,y-20,w,28,PAPER,color,1.3);text(x+7,y,t,15,color,True)
def badge(x,y,t,color=BASE):
    w=34 if len(str(t))<3 else 46;rect(x-w/2,y-17,w,34,color);text(x-w/2+7,y+6,str(t),18,'#FFFFFF',True)
def head(num,title,sub,status='ПРЕДЛОЖЕНИЕ ДЛЯ ОБСУЖДЕНИЯ'):
    global s
    s=[];rect(0,0,W,H,PAPER)
    text(44,40,'HOW TO VIBE CODER / LEVEL DESIGN DOCUMENT',14,MUT,True)
    text(1020,40,status,13,BASE,True)
    text(44,91,title,34,INK,True);text(44,125,sub,18,MUT)
    line([(44,146),(1396,146)],GRID,1)
    text(44,972,'F1 / ЭНТРОПИК     05.12.2026     Документ, не изменение игры',14,MUT)
    text(1300,972,f'{num:02d} / 06',14,MUT,True)
def finish(name):
    svg=f'<svg xmlns="http://www.w3.org/2000/svg" width="1440" height="1000" viewBox="0 0 1440 1000"><title>{name}</title>'+''.join(s)+'</svg>'
    (SRC/f'{len(pages)+1:02d}_{name}.svg').write_text(svg,encoding='utf-8');pages.append(name);C.showPage()
class Map:
    def __init__(self,x,y,w,h,bounds):
        self.x=x;self.y=y;self.w=w;self.h=h;self.b=bounds
        self.k=min(w/(bounds[2]-bounds[0]),h/(bounds[3]-bounds[1]))
    def pt(self,x,z):return(self.x+(x-self.b[0])*self.k,self.y+(z-self.b[1])*self.k)
    def inside(self,x,z):return self.b[0]<=x<=self.b[2] and self.b[1]<=z<=self.b[3]
    def box(self,x,z,w,d,fill,stroke=None,sw=1):
        if not self.inside(x,z):return
        a,b=self.pt(x-w/2,z-d/2);rect(a,b,w*self.k,d*self.k,fill,stroke,sw)
    def route(self,pts,col=BASE,dash=False,sw=4):arrow([self.pt(*p) for p in pts],col,sw,dash)
    def label(self,x,z,t,size=15,color=INK):
        if self.inside(x,z):text(*self.pt(x,z),t,size,color,True)
    def mark(self,x,z,t,col):badge(*self.pt(x,z),t,col)
    def draw(self,shade=True):
        C.saveState()
        cp=C.beginPath();cp.rect(self.x,H-self.y-(self.b[3]-self.b[1])*self.k,(self.b[2]-self.b[0])*self.k,(self.b[3]-self.b[1])*self.k)
        C.clipPath(cp,stroke=0,fill=0)
        clipid=f'clip{len(s)}'
        s.append(f'<defs><clipPath id="{clipid}"><rect x="{self.x}" y="{self.y}" width="{(self.b[2]-self.b[0])*self.k}" height="{(self.b[3]-self.b[1])*self.k}"/></clipPath></defs><g clip-path="url(#{clipid})">')
        # Floor fields are access territories, not invented room walls.
        if shade:
            for x0,z0,x1,z1,col in [(-38,-38,38,-7.4,'#F0E7DF'),(-38,-7.4,-9.6,20,'#F4EBD5'),(9.6,-7.4,38,20,'#EDE7F0'),(-9.6,-7.4,9.6,20,'#E4EFE9')]:
                x0=max(x0,self.b[0]);z0=max(z0,self.b[1]);x1=min(x1,self.b[2]);z1=min(z1,self.b[3])
                if x1>x0 and z1>z0:
                    a,b=self.pt(x0,z0);rect(a,b,(x1-x0)*self.k,(z1-z0)*self.k,col)
        # Significant furniture only. Tiny decor and trash omitted intentionally.
        for p in D['furniture_scene_verified_positions']:
            kind=p['kind'];x,_,z=p['position']
            if kind not in ['DualMonitorDesk','LeatherSofa','FilingCabinet','MeetingDesk','XeroxPhotocopier','VendingMachine','RollingWhiteboard']:continue
            if not self.inside(x,z):continue
            w,_,d=p['plan_size_from_json'];ang=math.radians(p['yaw_json']);pts=[]
            for dx,dz in [(-w/2,-d/2),(w/2,-d/2),(w/2,d/2),(-w/2,d/2)]:
                pts.append(self.pt(x+dx*math.cos(ang)+dz*math.sin(ang),z-dx*math.sin(ang)+dz*math.cos(ang)))
            poly(pts,'#DEE1D9','#9EA9A3',.65)
            if kind=='DualMonitorDesk':
                self.box(x,z,.65,.16,'#7A8986')
        for key in ['walls_json_verified_centres','core_walls_scene','additional_solid_walls_scene']:
            for p in D[key]:
                x,_,z=p.get('center',p.get('position'));w,_,d=p['size']
                self.box(x,z,w,d,WALL)
        for p in D.get('additional_furniture_plan',[]):
            x,_,z=p['position']
            if not self.inside(x,z):continue
            w,_,d=p['size'];ang=math.radians(p['yaw_deg']);pts=[]
            for dx,dz in [(-w/2,-d/2),(w/2,-d/2),(w/2,d/2),(-w/2,d/2)]:
                pts.append(self.pt(x+dx*math.cos(ang)+dz*math.sin(ang),z-dx*math.sin(ang)+dz*math.cos(ang)))
            poly(pts,'#D6E4E4' if p['kind']=='WaterCooler' else '#DEE1D9',BLUE if p['kind']=='WaterCooler' else '#9EA9A3',1)
        b=D['boss_wall']; self.box(b['center'][0],b['center'][2],8.2,.24,WALL)
        for p in D['pillars']:self.box(p['center'][0],p['center'][2],p['halfW']*2,p['halfD']*2,WALL)
        for a,b in D['north_glazing']['x_intervals']:
            a=max(a,self.b[0]);b=min(b,self.b[2]);z=-7.4
            if b>a and self.b[1]<=z<=self.b[3]:
                line([self.pt(a,z-.12),self.pt(b,z-.12)],BLUE,1.3);line([self.pt(a,z+.12),self.pt(b,z+.12)],BLUE,1.3)
        for p in D['gates_scene']:
            x,_,z=p['position'];w=p['size'][0];vertical=abs(p['rotation']['y'])>.5
            color=WEST if 'West' in p['parent'] else EAST if 'East' in p['parent'] else NORTH
            self.box(x,z,.18 if vertical else w,w if vertical else .18,color)
            if self.k>12 and self.inside(x,z) and x<self.b[2]-2:
                self.label(x+.3,z-.5,'W' if color==WEST else 'E' if color==EAST else 'N',12,color)
        # Four existing hireable workstations, stronger than background tables.
        for i,p in enumerate(D['galley_desks']):
            x,_,z=p['position'];self.box(x,z,2.1,1.3,'#F8F6EB',WEST,1.4)
            if self.k>12:self.label(x-.65,z+.3,'РМ',10,WEST)
        for key,w,d in [('HR',3.2,1.68),('shop',4.5,1.9),('bug_terminal',.75,.65),('coffee',.85,.68),('WiFi_actual',1.1,.8)]:
            x,_,z=D['important_points'][key];self.box(x,z,w,d,'#FFFFFF',BASE,1.4)
        # Stair void and treads; lower hall is a separate inset on page 3.
        if self.inside(-5,2.7):
            self.box(-5,2.7,3.6,4.2,'#D6DBD6',MUT,1)
            for z in [1,1.5,2,2.5,3,3.5,4]:line([self.pt(-6.7,z),self.pt(-3.3,z)],MUT,.8)
        for x,z in [(8.2,11.65),(-7.6,11.4),(2.2,4.5)]:
            if self.inside(x,z):
                a,b=self.pt(x,z);poly([(a,b-4),(a+4,b),(a,b+4),(a-4,b)],BASE)
        C.restoreState();s.append('</g>')
    def scale(self,x,y):
        line([(x,y),(x+self.k*5,y)],INK,3);text(x,y+21,'5 м',14,MUT)

# 01 Current source plan.
head(1,'Первый этаж: что уже стоит в офисе','План по сцене и генераторам Unity. Север сверху; X/Z в метрах. Не снимок запущенной игры.','СУЩЕСТВУЕТ В ИСХОДНИКАХ')
m=Map(60,180,800,724,(-40,-40,40,32));m.draw()
line([m.pt(-38,-38),m.pt(38,-38),m.pt(38,30)],GRID,1,True)
m.label(-35,-34,'РАБОЧИЕ РЯДЫ',18);m.label(14,-34,'АРХИВ / ВОСТОК',18)
m.label(-7,-29,'ЛАУНЖ',18);m.label(-8,-20,'СЕВЕР / АРЕНА',18,NORTH)
m.label(-36,18,'ЗАПАД',20,WEST);m.label(23,18,'ВОСТОК',20,EAST)
m.label(-7,19,'БАЗА',20,BASE);m.label(-3,-1,'ЛИФТ',14)
for x,z,t,c in [(-12.4,7.7,'Wi-Fi',WEST),(0,14.03,'HR',BASE),(-1.82,-8.874,'Щ',NORTH)]:
    px,py=m.pt(x,z);tag(px-14,py,t,c)
m.label(-33,25,'Южная граница рабочих зон: z = 20 м',15,MUT)
m.scale(65,906);text(180,906,'Мебель условная; толстая линия - стена; двойная - стекло.',14,MUT)
text(180,928,'РМ - рабочее место; ромб - жаба; Щ - щиток. W / E / N - шлюзы.',14,MUT)
text(906,190,'Три группы доступа',26,INK,True)
y=235
for title,body,col in [
 ('W / Запад','3 створки. Сейчас: знакомство + сачок. Wi-Fi находится уже за шлюзом.',WEST),
 ('E / Восток','3 створки. Сейчас открывается уже при поднятии первого кодера. Это раньше завершения работы.',EAST),
 ('N / Север','6 створок и поперечное стекло. Паяльник + пропуск. Закрыт не только центральный проход.',NORTH)]:
    text(906,y,title,22,col,True);y=wrap(906,y+30,body,460,18)+26
text(906,y+4,'Опорные места',24,INK,True)
y=wrap(906,y+38,'HR, магазин, баг-трекер и кофе - на базе. Все 4 рабочих места для посадки - на западе. Щиток - с северной стороны шахты.',460,18)+23
text(906,y,'Не принимать JSON за сцену',22,INK,True)
y=wrap(906,y+31,'В JSON Wi-Fi ещё указан на базе; сцена и оба генератора ставят его на запад. Границы зон JSON не являются стенами.',460,18)+23
wrap(906,y,'Вход ниже офиса: лестница ведёт в фойе, затем через портал 3,7 м к ресепшену. План входа увеличен на листе 3.',460,18)
finish('existing_plan')

# 02 Proposed spatial progression.
head(2,'Офис открывается за результат работы','Существующая геометрия + предлагаемые ситуации 1-8. Маршрут - намерение дизайна, не навигационный тест.')
m=Map(60,190,1000,690,(-32,-22,32,22));m.draw()
m.label(-30,-19,'СЕВЕР ПОСЛЕ ДОПУСКА',18,NORTH)
m.label(-30,20,'ЗАПАД / ОБУЧЕНИЕ',18,WEST);m.label(13,20,'ВОСТОК / ПРАКТИКА',18,EAST)
# initial entry and first job
m.route([(-3.2,1.4),(-1,2.5),(0,5.2),(0,11.8)],BASE)
m.route([(-1,12),(-3.1,10.2),(-5,12),(-5,13.4)],BASE)
m.route([(-5,13.4),(-7,14.5),(-9.6,14.5),(-12.4,14.5),(-12.4,8.7)],WEST)
m.route([(-12.4,8.5),(-13.1,7),(-13.1,5.5)],WEST)
m.route([(-13.1,7),(-12.7,13.9),(-9.6,14.5),(-2,13.1)],WEST,True)
# first independent application route and return
m.route([(1.6,13.7),(6,14.5),(9.6,14.5),(10.5,14.5),(10.5,5.5),(24,5.5)],EAST)
m.route([(24,5.5),(28.8,5.5),(28.8,15.8),(10.8,15.8),(9.6,14.5),(6,13.7)],EAST,True)
# access to north around shaft, via office entrance not through wall
m.route([(3,11.2),(1,8),(0,5.2),(0,2.2),(6.3,2.2),(6.3,-7.4),(6.3,-11),(-1.8,-11),(-1.8,-9.6)],NORTH)
m.route([(-1.8,-10),(3,-11),(5.5,-13),(5.5,-16.8),(0,-18)],NORTH)
for x,z,t,c in [(0,13.1,'1',BASE),(-4.3,9,'2',BASE),(-11.5,10.5,'3',WEST),(-17,7.5,'4',WEST),(24,5.5,'5',EAST),(4,10,'6',BASE),(-2,-11,'7',NORTH),(0,-18,'8',NORTH)]:m.mark(x,z,t,c)
m.label(-30,1,'Гуру: возврат на запад',15,BASE)
line([m.pt(-22,1.8),m.pt(-15,7)],BASE,1.2,True)
m.label(-3.2,-2.5,'ШАХТА',12);m.scale(65,900)
text(185,921,'Сплошная стрелка - основной путь; штриховая - выбор / возврат.',16,MUT)
x=1090;y=196
for n,title,body,col in [
 ('1','Получить работу','Вероника и видимая цель: лифт пока недоступен.',BASE),
 ('2','Поймать и сдать','Одна обычная жаба = $15. Сачок стоит $15.',BASE),
 ('3','Открыть запад','Купить сачок. За дверью - светящийся Wi-Fi.',WEST),
 ('4','Завершить доставку','Посадить за стол ИЛИ сдать HR. Только затем East.',WEST),
 ('5','Применить самому','Короткий восточный заказ без таймера и редкого лута.',EAST),
 ('6','Вернуться и выдохнуть','Кофе по желанию. Гуру даёт альтернативу $1000.',BASE),
 ('7','Включить лифт','Север: паяльник + пропуск. Щиток за шахтой.',NORTH),
 ('8','Итоговое испытание','Прочитать арену: бой или уход в кабину.',NORTH)]:
    text(x,y,n+' / '+title,18,col,True);y=wrap(x,y+25,body,300,16)+22
finish('proposed_route')

# 03 first loop spatial enlargement.
head(3,'Первый цикл: увидеть, попробовать, выбрать','Предлагаемая подача на существующих объектах. Целевой темп, не измерение текущей сборки.')
m=Map(55,195,790,595,(-25,-1,10,25));m.draw()
m.route([(-3.2,1.4),(-1,2.5),(0,5.2),(0,12.2)],BASE)
m.route([(-1,12.3),(-3.1,10),(-5,12),(-5,13.4),(-7,14.5),(-9.6,14.5),(-12.4,14.5),(-12.4,8.5)],WEST)
m.route([(-12.4,8.5),(-13.1,7),(-13.1,5.5)],WEST)
m.route([(-13.1,7),(-12.7,13.8),(-9.6,14.5),(-2,13.1)],WEST,True)
for x,z,t,c in [(0,13.1,'1',BASE),(-4,9,'2',BASE),(-11.4,10,'3',WEST),(-18,8,'4',WEST)]:m.mark(x,z,t,c)
for x,z,t,c in [(-23,4,'РАБОЧИЕ МЕСТА',WEST),(-15,17,'ДВА ПУТИ СДАЧИ',WEST),(-8,19,'МАГАЗИН',BASE),(1,16.7,'ВЕРОНИКА',BASE),(2.7,11.7,'КОФЕ',BASE),(-24,22,'Wi-Fi не переносим в базу',MUT)]:m.label(x,z,t,15,c)
m.label(-20,10.5,'Wi-Fi',16,WEST);m.label(-4.3,7.5,'БАГ-ТРЕКЕР',13,BASE)
line([m.pt(-17.5,10.2),m.pt(-12.4,7.7)],WEST,1)
m.scale(65,800)
text(895,198,'1 / Понятное приглашение',23,BASE,True)
wrap(895,232,'Видит стойку через входной портал. Слышит короткий зов Вероники. Табличка «Ресепшен» и тёплый свет ведут вперёд; не россыпь маркеров.',490,18)
text(895,340,'2 / Маленький завершённый цикл',23,BASE,True)
wrap(895,374,'Кваканье у базы → поймать руками → терминал → выплата. На терминале явно показать $15 и рядом цену сачка. Повторять ловлю ради входа не нужно.',490,18)
text(895,483,'3 / За дверью новая возможность',23,WEST,True)
wrap(895,517,'После покупки сачка West открывается. Предложение: свет Wi-Fi и звук подключения замечаются от южного шлюза. Первый обычный кодер подходит без группы врагов.',490,18)
text(895,625,'4 / Первый настоящий выбор',23,WEST,True)
wrap(895,659,'Стол: $75 сразу и +10% к активным выплатам. HR: выплата за кандидата. Обе ветки засчитывают работу; восток открывается после сдачи, не переноски.',490,18)
rect(55,847,1330,86,'#E5EDE6')
text(72,875,'Вход с нижнего уровня',20,INK,True)
arrow([(395,885),(528,885)],BASE,3);text(395,870,'холл -3,8 м',16);text(550,870,'лестница',16)
arrow([(650,885),(755,885)],BASE,3);text(777,870,'фойе 0 м',16)
arrow([(870,885),(970,885)],BASE,3);text(994,870,'портал → HR',16)
text(395,914,'Подъём - знакомство с управлением, без боя и платного допуска.',16,MUT)
finish('first_loop')

# 04 two encounter maps.
head(4,'Самостоятельная работа и финальная проверка','Предложение: один новый восточный заказ; существующие правила северного испытания сохраняются.')
text(55,187,'5 / Восток: один кодер, два подхода',25,EAST,True)
em=Map(65,215,620,360,(9,-6,34,8.5));em.draw()
em.box(24,5.5,3.5,3,'#E3D4EF',EAST,1.5);em.mark(24,5.5,'К',EAST)
em.route([(10,5.2),(12,5.2),(18,5.5),(23,5.5)],EAST)
em.route([(10,5.2),(16.7,5.2),(16.7,-1.5),(31.5,-1.5),(31.5,5.5),(25,5.5)],EAST,True)
em.label(11,-4.4,'Север пока закрыт',15,NORTH)
em.label(20,7.9,'К = кандидат, новая постановка',14,EAST)
text(740,187,'7-8 / Север: прочитать арену',25,NORTH,True)
nm=Map(755,215,590,360,(-11,-22,11,-7));nm.draw()
nm.route([(-7,-7.4),(-7,-11),(-1.82,-11),(-1.82,-9.6)],NORTH)
nm.route([(-1.82,-10),(3,-11),(5.5,-13),(5.5,-17),(0,-19)],NORTH)
nm.route([(3,-11),(0,-9.6),(0,-8.2)],BLUE,True)
nm.mark(-1.82,-9.4,'Щ',NORTH);nm.mark(0,-18.5,'Б',NORTH)
nm.label(-10,-20.3,'ВОДА / СНЯТЬ ЩИТ',14,BLUE);nm.label(2,-8,'КАБИНА',13,BLUE)
line([nm.pt(-7.7,-19.8),nm.pt(-7.76,-16.7)],BLUE,1.3)
nm.label(-10,-13,'обход',14,MUT)
text(55,620,'Новая ситуация, не ремонт серверов',23,EAST,True)
wrap(55,654,'Заказ HR ведёт к обычному кодеру на востоке. Слышен спор за рабочими рядами; от шлюза виден проход к цели. Есть прямой путь и длинный обход вокруг столов. Игрок выбирает подход сам, без повторного урока управления.',620,18)
wrap(55,772,'Условие: East открыт. Никаких редкостей и таймера. Любая сдача этого кандидата завершает заказ. Предложение награды: $90 на паяльник и вызов Гуру. Кандидата можно заменить после неудачи.',620,18)
text(740,620,'Среда важнее шкалы здоровья',23,NORTH,True)
wrap(740,654,'Сначала щиток с четырьмя контактами, затем босс. В действующих правилах лужа снимает щит, столкновение со стеной оглушает. Уход в кабину во время боя тоже предусмотрен и имеет последствия.',620,18)
wrap(740,772,'Предложение подачи: до запуска показать укрытие, кулер и кабину светом и физическими табличками. Кулер нанесён по сцене; боевой старт и читаемость среды требуют плейтеста. «Б» - зона события, не точка спавна.',620,18)
line([(55,883),(1385,883)],GRID)
wrap(55,915,'Паяльник: удержание контакта и дым уже есть в коде. Документ не считает их принятыми в игре. Кофе - возможность восстановиться, не обязательный урок через получение урона.',1320,17,MUT)
finish('encounters')

# 05 tempo and dependency diagram, distinct from geography.
head(5,'Темп и доступ - отдельно от географии','Цель первого прохождения: 18-25 минут. Время и интенсивность - гипотеза для будущего плейтеста.')
text(55,190,'Спокойный старт → обучение → самостоятельность → передышка → испытание',24,INK,True)
phases=[('ЗНАКОМСТВО','0-2 мин','Стойка, ориентиры',BASE),('ОБУЧЕНИЕ','2-7 мин','Баг, сачок, кандидат',WEST),('ПРАКТИКА','7-12 мин','Восточный заказ',EAST),('ПЕРЕДЫШКА','12-15 мин','База, кофе, подготовка',BASE),('ИСПЫТАНИЕ','15-25 мин','Гуру, щиток, босс',NORTH)]
for i,(a,b,c,col) in enumerate(phases):
    x=55+i*267;rect(x,224,252,174,'#F1F0E8');text(x+15,252,a,17,col,True);text(x+15,282,b,17,MUT);text(x+15,381,c,16,INK)
arrow([(70,354),(170,346),(300,353),(395,317),(490,340),(570,324),(680,299),(785,335),(860,352),(1000,347),(1100,303),(1190,327),(1290,291),(1365,335)],INK,3)
text(55,432,'Линия показывает нагрузку, не урон и не число врагов. Новую механику учим до пика.',17,MUT)
text(55,489,'Условия доступа',27,INK,True)
text(55,519,'Ниже граф событий. Расстояния и расположение узлов не соответствуют офису.',17,MUT)
def node(x,y,w,title,body,col):
    rect(x,y,w,97,None,col,2);text(x+15,y+29,title,20,col,True);wrap(x+15,y+56,body,w-30,16)
node(55,555,240,'БАЗА','Знакомство и первая выплата',BASE)
node(365,555,250,'WEST','Знакомство + сачок',WEST)
node(685,555,300,'EAST / ИЗМЕНИТЬ','Первая сдача HR ИЛИ посадка',EAST)
node(1055,555,330,'NORTH','Паяльник И пропуск',NORTH)
for a,b in [(295,365),(615,685),(985,1055)]:arrow([(a,602),(b-6,602)],MUT,2)
text(55,701,'Без денежной стены',23,INK,True)
wrap(55,736,'Первая жаба уже покрывает сачок. Новый восточный заказ даёт $90 на паяльник и открывает вызов Гуру; Гуру - пропуск без накопления $1000. Покупка пропуска остаётся добровольной альтернативой.',620,18)
text(740,701,'Без отката пройденного',23,INK,True)
wrap(740,736,'Новые открытия фиксируются навсегда. Старый доступ East переносится по прежнему условию. Истёк Wi-Fi, потрачены деньги, потерян кодер или случилось поражение - двери не закрываются.',620,18)
rect(55,867,1330,64,'#EDE6D7')
text(72,895,'Текущий Гуру:',18,INK,True)
text(238,895,'East + выполненный контракт или $300 суммарного заработка; победа даёт пропуск и $450.',17,INK)
text(72,920,'Новое: короткий гарантированный заказ без таймера. Это замена раннего ожидания, не уже реализованный контракт.',16,MUT)
finish('pacing_and_gates')

# 06 review / boundary / references.
head(6,'Что обсуждаем, что сохраняем, как проверим','Рамка всей игры: 10 этажей. Первые 5 - начало истории; этот документ проектирует только F1.')
text(55,193,'Предлагаемые изменения',27,INK,True)
rows=[('01','East после завершения','HR и рабочий стол равноправно завершают первую работу.'),('02','Один короткий заказ на востоке','Без таймера, редкого кодера и случайного пропуска. $90 + вызов Гуру.'),('03','Подача через пространство','Свет, звук, физические таблички и одна текущая цель. Геометрию не перестраиваем.'),('04','Сохранение открытого доступа','Монотонные открытия и миграция старых сохранений, без повторного обучения.')]
y=238
for n,a,b in rows:
    text(55,y,n,21,BASE,True);text(105,y,a,21,INK,True);y=wrap(105,y+29,b,560,17)+28
text(750,193,'Сохраняем',27,INK,True)
y=wrap(750,235,'Арт-деко F1, главное меню, модели персонажей, реальные стены и мебель. Выбор HR / стол, бесплатный кофе, покупку пропуска и альтернативный уход от босса.',620,19)+25
text(750,y,'Не добавляем',24,INK,True)
y=wrap(750,y+33,'Фиктивный ремонт серверов, обязательную травму ради кофе, перенос Wi-Fi без причины, сюжет верхних этажей. Бесплатный сачок не нужен: ранняя выплата уже исправлена.',620,18)+27
text(750,y,'Пять проверок будущего прототипа',24,INK,True)
wrap(750,y+34,'1. Новичок без подсказчика находит HR и первый баг.\n2. Обе ветки сдачи открывают East.\n3. До Wi-Fi можно дойти после сачка.\n4. Старое сохранение не теряет доступ.\n5. Бой и уход в кабину доводят до F2.',620,18)
line([(55,617),(1385,617)],GRID)
text(55,653,'Почему документ устроен так',24,INK,True)
wrap(55,689,'Nova Prospekt: объекты и игровые намерения прямо на плане. Portal 2: стрелки показывают действие в пространстве. Watch Dogs 2: альтернативы привязаны к проходам. Pete Ellis: обучение и паузы отделены от пиков. Stefan Jonsson: чертёж нужно проверять в blockout и игре.',1300,18)
text(55,780,'Источники и предел точности',22,INK,True)
refs=[
('The Level Design Book / Layout','https://book.leveldesignbook.com/process/layout'),
('Pete Ellis / Pacing and Gameplay Beats, Part 1','https://www.worldofleveldesign.com/categories/wold-members-tutorials/peteellis/level-design-pacing-gameplay-beats-part1.php'),
('Stefan Jonsson / Level Design Pipeline','https://www.stefan-jonsson.se/level-design-pipeline')]
for i,(label,url) in enumerate(refs):
    y=811+i*25;text(55,y,label,16,BLUE);C.linkURL(url,(55,H-y-5,690,H-y+18),relative=0)
wrap(750,810,'Геометрия: Floor1_Layout + Floor1_Entropic + генераторы. Логика: GameStateManager, станции, NPC и босс. Источники прочитаны 05.12.2026. Мебель условная; видимость и проходимость маршрутов требуют живой проверки.',620,16,MUT)
text(55,916,'SVG-листы редактируются по объектам. PDF - для обсуждения. Unity, Player, сборки и сохранения в этой задаче не запускались и не менялись.',16,MUT)
finish('review_scope_sources')
C.save()
readme='''F1 / How to Vibe Coder — визуальный документ уровня
Версия для обсуждения, 05.12.2026. Не реализация и не утверждённый сюжет.

Открывайте PDF для чтения. SVG-листы в этом архиве — редактируемые векторные оригиналы:
Inkscape, Illustrator или любой редактор SVG. Текст остаётся текстом, стены, мебель,
маршруты и маркеры — отдельными объектами. Шрифт Arial. Порядок листов 01–06.
Ничего не растеризовано. Координаты плана основаны на Unity world X/Z.
Существующее и предлагаемое разделены листами и подписями.

Важно: 76×76 м — bounds исходного layout, не доказательство сплошной стены по периметру.
Границы зон JSON не дорисованы как стены. На обзорном листе юг обрезан после рабочей зоны.
Мебель — условные габариты, не измеренные коллизии. Маршруты не проверялись в Player.
Изменения сверх текущего кода: позднее открытие East, одноразовый восточный заказ,
его награда и вызов Гуру, подача целей, устойчивые открытия/миграция сохранений.
Текущий сюжет F2–F10 здесь не переопределяется. Первые пять этажей — начало игры из десяти.
'''
(SRC/'README.txt').write_text(readme,encoding='utf-8')
with zipfile.ZipFile(OUT/'F1_Editable_SVG.zip','w',zipfile.ZIP_DEFLATED) as z:
    for p in sorted(SRC.iterdir()):z.write(p,p.name)
print('Created PDF and 6 editable SVG sheets')
