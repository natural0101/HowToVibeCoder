"""Repaint every textual Xerox region while preserving authored panel artwork."""
from PIL import Image, ImageDraw

def install(g):
    root=g['UNITY'];text=g['text']
    def copier(lang):
        im=Image.open(root/'Assets/Models/_CompressedTextures/tex_a42d5b131958.png').convert('RGB')
        d=ImageDraw.Draw(im)
        def label(box,caption,size,bg,fg,anchor='mm'):
            d.rectangle(box,fill=bg)
            text(im,caption,((box[0]+box[2])/2,(box[1]+box[3])/2),size,fg,lang,maxwidth=box[2]-box[0]-6)
        label((35,40,287,74),'XEROX-9000 PRO',23,(26,59,89),(204,231,251))
        # Lettering only: keep the original warning triangle and indicator.
        label((76,136,87,162),'!',24,(255,190,43),(30,24,12))
        lines={'ru':['ЗАМЯТИЕ!','ЛОТОК 2 / ПРОПУСК','КОД: ERR-042'],'en':['PAPER JAM','TRAY 2 / PASS','CODE: ERR-042'],'zh':['卡纸！','纸盒 2 / 通行证','代码: ERR-042']}[lang]
        d.rectangle((117,105,313,189),fill=(92,32,22))
        for caption,y,size,fg in zip(lines,[122,151,176],[23,15,15],[(255,206,98),(252,230,205),(240,140,120)]):
            text(im,caption,(121,y),size,fg,lang,anchor='lm',maxwidth=190)
        labels={'ru':['КОПИЯ','СКАН','ПРОПУСК','СЕТЬ','СБРОС','СТАРТ','СТОП','ТОНЕР: C M Y K'],'en':['COPY','SCAN','PASS','NETWORK','RESET','START','STOP','TONER C M Y K'],'zh':['复印','扫描','通行证','网络','重置','开始','停止','墨粉 C M Y K']}[lang]
        for box,caption,bg in zip([(42,245,166,294),(188,245,314,294),(42,355,166,404),(188,355,314,404)],labels[:4],[(32,96,152),(28,112,98),(124,78,32),(86,46,114)]):
            label(box,caption,20,bg,(238,248,255))
        for box,caption,bg,fg in zip([(358,282,478,320),(360,350,476,400),(360,428,476,470)],labels[4:7],[(214,146,32),(32,186,92),(196,42,48)],[(32,22,10),(242,255,246),(255,240,240)]):
            label(box,caption,22,bg,fg)
        label((38,438,192,472),labels[7],14,(14,26,40),(168,202,228))
        for i,caption in enumerate('123456789*0#'):
            row,col=divmod(i,3);x=370+col*46;y=66+row*54
            label((x-13,y-17,x+13,y+17),caption,22,(53,60,72),(232,238,247))
        return im
    def printedpass(lang):
        im=Image.open(root/'Assets/Models/_CompressedTextures/tex_be03451d24aa.png').convert('RGB');d=ImageDraw.Draw(im)
        labels={'ru':['ПРОПУСК № 404','ОТДЕЛ: ВАЙБ-ИТ','ДОСТУП: ЭТАЖ 1','СТАТУС: СТАЖЁР','ОДОБРЕНО'],'en':['PASS No. 404','DEPT: VIBE IT','ACCESS: FLOOR 1','ROLE: INTERN','APPROVED'],'zh':['通行证 404 号','部门: 氛围技术部','权限: 一楼','身份: 实习生','已批准']}[lang]
        d.rectangle((36,34,477,89),fill=(36,54,82));text(im,labels[0],(62,62),30,(240,246,255),lang,anchor='lm',maxwidth=400)
        d.rectangle((210,125,474,239),fill=(242,240,234))
        for y,caption in zip([146,184,222],labels[1:4]):text(im,caption,(216,y),18,(32,36,44),lang,anchor='lm',maxwidth=252)
        d.rectangle((269,419,451,449),fill=(242,240,234));text(im,labels[4],(360,433),28,(196,38,44),lang,maxwidth=180)
        return im
    g['copier']=copier;g['printedpass']=printedpass
