import random, math
from PIL import Image, ImageDraw, ImageFont, ImageFilter
random.seed(7)
W,H=1024,512
# off-white board, a little uneven, darker toward the edges
board=Image.new('RGB',(W,H),(236,231,216))
px=board.load()
for y in range(H):
    for x in range(W):
        dx=(x-W/2)/(W/2); dy=(y-H/2)/(H/2)
        v=1-0.07*(dx*dx+dy*dy)+random.uniform(-0.018,0.018)
        r,g,b=236,231,216
        px[x,y]=(int(r*v),int(g*v),int(b*v*0.99))
board=board.filter(ImageFilter.GaussianBlur(0.6))
ink=Image.new('L',(W,H),0)
font=ImageFont.truetype('PermanentMarker.ttf',112)
fontb=ImageFont.truetype('PermanentMarker.ttf',112)
def word(text,f,cx,cy,spread):
    widths=[f.getbbox(c)[2]-f.getbbox(c)[0] for c in text]
    total=sum(widths)+spread*(len(text)-1)
    x=cx-total/2
    for i,c in enumerate(text):
        s=random.uniform(0.86,1.16)
        size=int(f.size*s)
        ff=ImageFont.truetype('PermanentMarker.ttf',size)
        layer=Image.new('L',(size*2,size*2),0)
        d=ImageDraw.Draw(layer)
        d.text((size//2,size//3),c,font=ff,fill=255)
        layer=layer.rotate(random.uniform(-13,13),resample=Image.BICUBIC,center=(size,size))
        bb=layer.getbbox()
        if bb is None: x+=widths[i]+spread; continue
        oy=cy+random.uniform(-9,9)+math.sin(i*1.3)*5
        ink.paste(255,(int(x-size*0.5),int(oy-size*0.95)),layer)
        x+=widths[i]*s+spread
word("CAUTION!",font,W/2,175,8)
word("JUMPER",fontb,W/2,350,12)
# arrows: wobbly marker strokes either side of JUMPER
d=ImageDraw.Draw(ink)
def stroke(points,w):
    pts=[]
    for i in range(len(points)-1):
        (x0,y0),(x1,y1)=points[i],points[i+1]
        n=max(2,int(math.hypot(x1-x0,y1-y0)/6))
        for k in range(n+1):
            t=k/n
            pts.append((x0+(x1-x0)*t+random.uniform(-1.6,1.6),y0+(y1-y0)*t+random.uniform(-1.6,1.6)))
    for i in range(len(pts)-1):
        ww=w*random.uniform(0.85,1.1)
        d.line([pts[i],pts[i+1]],fill=255,width=int(ww))
        r=ww/2; d.ellipse([pts[i][0]-r,pts[i][1]-r,pts[i][0]+r,pts[i][1]+r],fill=255)
    r=w/2; x,y=pts[-1]; d.ellipse([x-r,y-r,x+r,y+r],fill=255)
def arrow(x0,x1,y,left):
    # shaft with a slight sag, head at the end
    mid=((x0+x1)/2,y+random.uniform(4,10))
    stroke([(x0,y+random.uniform(-4,4)),mid,(x1,y+random.uniform(-4,4))],20)
    tip=(x1,y) if not left else (x0,y)
    tx,ty=tip; dirn=1 if not left else -1
    stroke([(tx-dirn*48,ty-40),(tx+dirn*4,ty+2)],20)
    stroke([(tx-dirn*46,ty+42),(tx+dirn*4,ty-1)],20)
arrow(82,212,306,True)
arrow(814,944,312,False)

ink=ink.filter(ImageFilter.GaussianBlur(1.1))
# marker ink: near black, a touch see-through and streaky
inkc=Image.new('RGB',(W,H),(22,22,26))
noise=Image.effect_noise((W,H),18).point(lambda v: 205+int(v/255*50))
alpha=Image.composite(noise,Image.new('L',(W,H),0),ink.point(lambda v:255 if v>8 else 0))
alpha=Image.fromarray(__import__('numpy').minimum(__import__('numpy').array(alpha),__import__('numpy').array(ink)))
board.paste(inkc,(0,0),alpha)
board.save('jumper_sign.png')
board.resize((512,256),Image.LANCZOS).save('jumper_sign_small.png',optimize=True)
