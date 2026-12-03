from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import math,random,json
S=Path(__file__).parent
T=S/'textures';T.mkdir(exist_ok=True)
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
font=str(P/'Assets/Fonts/Onest-SemiBold.ttf')
def f(n):return ImageFont.truetype(font,n)
def base(title,sub):
 im=Image.new('RGB',(1400,800),(12,23,29));d=ImageDraw.Draw(im)
 d.text((52,35),title,font=f(46),fill=(228,232,218));d.text((52,100),sub,font=f(23),fill=(125,155,163))
 d.line((52,147,1348,147),fill=(55,85,93),width=2)
 return im,d
for i,(title,sub) in enumerate([
 ('РЫНОК / ОБЗОР','БИРЖЕВОЙ ТЕРМИНАЛ 03'),('СТАКАН ЗАЯВОК','СПОТ / ЛИМИТНЫЕ ОРДЕРА'),
 ('РИСК-ПРОФИЛЬ','ПОЗИЦИИ / ОБЕСПЕЧЕНИЕ'),('РАСЧЁТЫ','КЛИРИНГ / ТЕКУЩАЯ СМЕНА'),
 ('GPU / НАГРУЗКА','ВЫЧИСЛИТЕЛЬНЫЙ КОНТУР'),('ХОЛОДНЫЙ КОНТУР','ДАВЛЕНИЕ / ТЕМПЕРАТУРА')]):
 im,d=base(title,sub);rng=random.Random(44+i)
 if i==0:
  d.text((54,180),'ENT / USD   1.2847',font=f(52),fill=(79,206,173))
  for y in range(310,680,90):d.line((55,y,1340,y),fill=(30,48,53),width=2)
  v=590
  for j in range(44):
   old=v;v=max(310,min(650,v+rng.randint(-38,32)));x=65+j*29;c=(72,189,159) if v<old else (214,105,109)
   d.line((x,min(old,v)-17,x,max(old,v)+18),fill=c,width=3);d.rectangle((x-7,min(old,v),x+7,max(old,v)+4),fill=c)
 elif i==1:
  for col,t in [(70,'ЦЕНА'),(500,'ОБЪЁМ'),(970,'ВСЕГО')]:d.text((col,185),t,font=f(32),fill=(160,181,186))
  for j in range(7):
   y=260+j*62;c=(216,113,117) if j<3 else (81,202,166)
   for col,t in [(70,f'{1.2858-j*.0003:.4f}'),(500,f'{28+j*13}.00'),(970,f'{780+j*94}.00')]:d.text((col,y),t,font=f(33),fill=c)
 elif i in (2,3):
  entries= [('ОБЕСПЕЧЕНИЕ','$ 82 640'),('СВОБОДНЫЙ ЛИМИТ','$ 24 190'),('РИСК','НИЗКИЙ'),('ОТКРЫТЫЕ ПОЗИЦИИ','07')] if i==2 else [('ПОДТВЕРЖДЕНО','182'),('В ОЧЕРЕДИ','06'),('СРЕДНЕЕ ВРЕМЯ','240 мс'),('БАЛАНС','$ 108 220')]
  for j,(a,b) in enumerate(entries):
   y=205+j*120;d.text((60,y),a,font=f(30),fill=(140,170,176));d.text((860,y-8),b,font=f(45),fill=(212,220,207));d.line((60,y+75,1330,y+75),fill=(32,55,61),width=2)
 else:
  for j in range(4):
   y=210+j*123;label=f'УЗЕЛ {j+1:02}' if i==4 else f'КЛАПАН {j+1:02}'
   d.text((60,y),label,font=f(30),fill=(170,192,195));d.rounded_rectangle((310,y,1100,y+42),8,fill=(26,45,51));d.rounded_rectangle((310,y,310+(570+j*53 if i==4 else 460+j*49),y+42),8,fill=(66,163,151))
   d.text((1150,y),f'{68+j*7}%' if i==4 else f'{3.2+j*.2:.1f} бар',font=f(31),fill=(210,216,203))
 d.text((55,737),'ЭНТРОПИК / СМЕНА 18:00',font=f(22),fill=(124,148,152));im.save(T/f'market_{i}.png')
im,d=base('РЕТРО / ПРОДУКТ','ПИТЧ-АРЕНА / СЕССИЯ 18:00')
for j,t in enumerate(['01   Что сработало','02   Что мешало команде','03   Что меняем завтра']):d.text((65,230+j*145),t,font=f(50),fill=(192,216,193))
d.text((65,715),'ОЖИДАНИЕ ВЕДУЩЕГО',font=f(27),fill=(207,169,94));im.save(T/'retro.png')
im,d=base('ПОЛИГРАФ / СЕССИЯ 04','КОНТАКТ ДАТЧИКОВ УСТАНОВЛЕН')
for j,(label,c) in enumerate([('ПУЛЬС',(77,198,168)),('ДЫХАНИЕ',(207,165,83)),('РЕАКЦИЯ',(117,156,214))]):
 y=260+j*160;d.text((55,y-68),label,font=f(27),fill=c)
 pts=[(65+x,y+math.sin(x*.039+j)*22+math.sin(x*.13)*8+(50 if j==0 and x%170<8 else 0)) for x in range(1260)]
 d.line(pts,fill=c,width=4)
im.save(T/'polygraph.png')
im,d=base('NOC / СЕРВЕРНАЯ','СОСТОЯНИЕ ИНФРАСТРУКТУРЫ')
for j,(a,b) in enumerate([('ПИТАНИЕ','НОРМА'),('СЕТЬ','10 Гбит/с'),('УЗЛЫ','24 / 24'),('ТЕМПЕРАТУРА','42 °C')]):
 y=200+j*124;d.text((60,y),a,font=f(36),fill=(137,166,172));d.text((840,y),b,font=f(46),fill=(92,202,167))
im.save(T/'noc.png')
im=Image.new('RGB',(1024,1024),(224,220,206));d=ImageDraw.Draw(im)
d.text((85,105),'СОГЛАШЕНИЕ',font=f(70),fill=(38,45,47));d.text((85,210),'О КОНФИДЕНЦИАЛЬНОСТИ',font=f(39),fill=(66,71,70))
for j,t in enumerate(['Стороны подтверждают условия','доступа к внутренним материалам.','Сведения используются только','для выполнения служебных задач.','','Экземпляр 04','Подпись __________________']):d.text((85,360+j*64),t,font=f(32),fill=(76,80,74))
im.save(T/'agreement.png')
print('SCREEN ART READY',len(list(T.glob('*.png'))))
