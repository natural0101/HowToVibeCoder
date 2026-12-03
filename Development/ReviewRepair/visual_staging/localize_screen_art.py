from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import re,json
S=Path(__file__).parent
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
translations=[
('РЫНОК / ОБЗОР','MARKET / OVERVIEW','市场 / 总览'),('БИРЖЕВОЙ ТЕРМИНАЛ 03','EXCHANGE TERMINAL 03','交易终端03'),
('СТАКАН ЗАЯВОК','ORDER BOOK','委托簿'),('СПОТ / ЛИМИТНЫЕ ОРДЕРА','SPOT / LIMIT ORDERS','现货 / 限价委托'),
('РИСК-ПРОФИЛЬ','RISK PROFILE','风险概况'),('ПОЗИЦИИ / ОБЕСПЕЧЕНИЕ','POSITIONS / COLLATERAL','持仓 / 抵押品'),
('РАСЧЁТЫ','SETTLEMENTS','结算'),('КЛИРИНГ / ТЕКУЩАЯ СМЕНА','CLEARING / CURRENT SHIFT','清算 / 当前班次'),
('GPU / НАГРУЗКА','GPU / LOAD','GPU / 负载'),('ВЫЧИСЛИТЕЛЬНЫЙ КОНТУР','COMPUTE ARRAY','计算阵列'),
('ХОЛОДНЫЙ КОНТУР','COOLING LOOP','冷却回路'),('ДАВЛЕНИЕ / ТЕМПЕРАТУРА','PRESSURE / TEMPERATURE','压力 / 温度'),
('ЦЕНА','PRICE','价格'),('ОБЪЁМ','VOLUME','数量'),('ВСЕГО','TOTAL','总额'),
('ОБЕСПЕЧЕНИЕ','COLLATERAL','抵押品'),('СВОБОДНЫЙ ЛИМИТ','AVAILABLE LIMIT','可用额度'),('РИСК','RISK','风险'),('НИЗКИЙ','LOW','低'),
('ОТКРЫТЫЕ ПОЗИЦИИ','OPEN POSITIONS','未平仓头寸'),('ПОДТВЕРЖДЕНО','CONFIRMED','已确认'),('В ОЧЕРЕДИ','QUEUED','排队中'),
('СРЕДНЕЕ ВРЕМЯ','MEAN TIME','平均时间'),('240 мс','240 ms','240毫秒'),('БАЛАНС','BALANCE','余额'),
('ЭНТРОПИК / СМЕНА 18:00','ENTROPIC / SHIFT 18:00','熵能 / 18:00班次'),
('РЕТРО / ПРОДУКТ','RETRO / PRODUCT','复盘 / 产品'),('ПИТЧ-АРЕНА / СЕССИЯ 18:00','PITCH ARENA / SESSION 18:00','提案区 / 18:00会议'),
('01   Что сработало','01   What worked','01   哪些有效'),('02   Что мешало команде','02   What blocked the team','02   团队遇到的阻碍'),('03   Что меняем завтра','03   What changes tomorrow','03   明天做什么改变'),
('ОЖИДАНИЕ ВЕДУЩЕГО','WAITING FOR HOST','等待主持人'),
('ПОЛИГРАФ / СЕССИЯ 04','POLYGRAPH / SESSION 04','测谎 / 会话04'),('КОНТАКТ ДАТЧИКОВ УСТАНОВЛЕН','SENSORS CONNECTED','传感器已连接'),('ПУЛЬС','PULSE','脉搏'),('ДЫХАНИЕ','BREATHING','呼吸'),('РЕАКЦИЯ','RESPONSE','反应'),
('NOC / СЕРВЕРНАЯ','NOC / SERVER ROOM','NOC / 机房'),('СОСТОЯНИЕ ИНФРАСТРУКТУРЫ','INFRASTRUCTURE STATUS','基础设施状态'),
('ПИТАНИЕ','POWER','供电'),('НОРМА','NORMAL','正常'),('СЕТЬ','NETWORK','网络'),('10 Гбит/с','10 Gbit/s','10 Gbit/s'),('УЗЛЫ','NODES','节点'),('ТЕМПЕРАТУРА','TEMPERATURE','温度'),
('СОГЛАШЕНИЕ','AGREEMENT','协议'),('О КОНФИДЕНЦИАЛЬНОСТИ','NON-DISCLOSURE AGREEMENT','保密协议'),
('Стороны подтверждают условия','The parties accept the terms','双方确认以下条件'),('доступа к внутренним материалам.','of access to internal materials.','可访问内部资料。'),
('Сведения используются только','Information may only be used','信息仅可用于'),('для выполнения служебных задач.','to perform official duties.','履行工作职责。'),
('Экземпляр 04','Copy 04','副本04'),('Подпись __________________','Signature ________________','签名 __________________'),
('АРСЕНАЛ / СНАБЖЕНИЕ','ARSENAL / SUPPLIES','武器库 / 补给'),('Снаряжение и расходники','Equipment and consumables','装备与消耗品'),('Улучшения за наличные','Cash upgrades','现金升级'),('Терминал готов к работе','Terminal ready','终端就绪'),('ЭНТРОПИК / ВНУТРЕННИЙ СЕРВИС','ENTROPIC / INTERNAL SERVICES','熵能 / 内部服务'),
('Вход в служебный контур','Service network access','服务网络访问'),('Источник: сервисный токен','Source: service token','来源：服务令牌'),('Личные ключи не применялись','No personal keys used','未使用个人密钥'),
('Повтор запроса обнаружен','Request replay detected','检测到请求重放'),('Подпись сессии совпадает','Session signature matches','会话签名匹配'),('Первичный токен не отозван','Original token not revoked','原始令牌尚未撤销'),
('Экспорт внутреннего архива','Internal archive exported','内部档案已导出'),('Цепочка событий сохранена','Event chain preserved','事件链已保存'),('Передайте вывод Виктории','Report findings to Viktoria','向维多利亚报告结论'),
('ПРОДУКТ / СЛЕДУЮЩИЙ СПРИНТ','PRODUCT / NEXT SPRINT','产品 / 下一轮迭代'),('ИССЛЕДОВАНИЕ','RESEARCH','研究'),('В РАБОТЕ','IN PROGRESS','进行中'),('ПРОВЕРКА','REVIEW','审查'),
('Интервью','Interviews','访谈'),('Наблюдения','Observations','观察'),('Сценарии','Scenarios','场景'),('Прототип','Prototype','原型'),('Доступность','Accessibility','无障碍'),('Навигация','Navigation','导航'),('Обратная связь','Feedback','反馈'),('Метрики','Metrics','指标'),('Решение','Decision','决策')]
lookup={r[0]:r[1:] for r in translations}
original=ImageDraw.ImageDraw.text
missing=set()
for lang,index in [('en',0),('zh',1)]:
 out=S/'localized'/lang;out.mkdir(parents=True,exist_ok=True)
 def translated(self,xy,text,*args,**kwargs):
  if text in lookup:text=lookup[text][index]
  elif re.match(r'^УЗЕЛ \d+$',text):text=text.replace('УЗЕЛ','NODE' if index==0 else '节点')
  elif re.match(r'^КЛАПАН \d+$',text):text=text.replace('КЛАПАН','VALVE' if index==0 else '阀门')
  elif re.match(r'^АУДИТ / \d+$',text):text=text.replace('АУДИТ','AUDIT' if index==0 else '审计')
  elif ' бар' in text:text=text.replace(' бар',' bar' if index==0 else '巴')
  elif re.search('[А-Яа-яЁё]',text):missing.add(text)
  return original(self,xy,text,*args,**kwargs)
 ImageDraw.ImageDraw.text=translated
 font=str(P/'Assets/Fonts'/('Onest-SemiBold.ttf' if lang=='en' else 'NotoSansCJKsc-Bold.otf'))
 source=(S/'make_screen_art.py').read_text(encoding='utf-8')
 source=source.replace("T=S/'textures';T.mkdir(exist_ok=True)","T=Path("+repr(str(out))+");T.mkdir(exist_ok=True)")
 source=source.replace("font=str(P/'Assets/Fonts/Onest-SemiBold.ttf')","font="+repr(font))
 scope={'__file__':str(S/'make_screen_art.py')};exec(compile(source,'screen-localization','exec'),scope)
 f=lambda n:ImageFont.truetype(font,n)
 im=Image.new('RGB',(1400,800),(16,28,34));d=ImageDraw.Draw(im);d.text((70,65),'АРСЕНАЛ / СНАБЖЕНИЕ',font=f(62),fill=(234,222,193));d.line((70,175,1320,175),fill=(137,114,74),width=4)
 for i,t in enumerate(['Снаряжение и расходники','Улучшения за наличные','Терминал готов к работе']):d.text((75,240+i*135),t,font=f(46),fill=(174,207,198))
 d.text((75,704),'ЭНТРОПИК / ВНУТРЕННИЙ СЕРВИС',font=f(28),fill=(139,164,168));im.save(out/'upgrade.png')
 for i,rows in enumerate([['Вход в служебный контур','Источник: сервисный токен','Личные ключи не применялись'],['Повтор запроса обнаружен','Подпись сессии совпадает','Первичный токен не отозван'],['Экспорт внутреннего архива','Цепочка событий сохранена','Передайте вывод Виктории']]):
  im=Image.new('RGB',(1400,800),(16,28,34));d=ImageDraw.Draw(im);d.text((70,65),f'АУДИТ / 0{i+1}',font=f(68),fill=(234,222,193));d.line((70,175,1320,175),fill=(137,114,74),width=4)
  for j,t in enumerate(rows):d.text((75,240+j*135),t,font=f(43),fill=(174,207,198))
  im.save(out/f'audit_{i}.png')
 im=Image.new('RGB',(1600,940),(221,211,183));d=ImageDraw.Draw(im);d.text((60,40),'ПРОДУКТ / СЛЕДУЮЩИЙ СПРИНТ',font=f(58),fill=(44,61,55))
 for col,title in enumerate(['ИССЛЕДОВАНИЕ','В РАБОТЕ','ПРОВЕРКА']):
  x=60+col*520;d.text((x,160),title,font=f(32),fill=(44,61,55))
  for row,text in enumerate([['Интервью','Наблюдения','Сценарии'],['Прототип','Доступность','Навигация'],['Обратная связь','Метрики','Решение']][col]):
   y=240+row*205;d.rectangle((x,y,x+445,y+155),fill=[(216,199,124),(155,184,162),(172,187,190)][col]);d.text((x+25,y+40),text,font=f(37),fill=(43,54,49))
 im.save(out/'product_board.png')
ImageDraw.ImageDraw.text=original
assert not missing,missing
rules=[]
for p in sorted((S/'localized/en').glob('*.png')):
 token='Printed agreement' if p.stem=='agreement' else 'Sprint workboard' if p.stem=='product_board' else 'LCD '+p.name
 rules.append(f'            ("{token}", "review_{p.stem}", false),')
(S/'bitmap_rules.txt').write_text('\n'.join(rules)+'\n',encoding='utf-8')
print('LOCALIZED',len(rules),'screens, EN + ZH; missing strings=0')
