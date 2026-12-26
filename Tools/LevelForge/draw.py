"""Contact sheet of levels, start state left and solved state right.
Usage: LevelForge dump FILE [numbers...] | python3 draw.py out.png [--start]"""
import sys, math
from PIL import Image, ImageDraw, ImageFont
RGB = {0:(110,120,140),1:(255,59,78),2:(46,230,107),4:(61,123,255),3:(255,210,61),5:(255,79,216),6:(53,224,240),7:(244,247,255)}
COL = {'r':1,'g':2,'b':4,'y':3,'m':5,'c':6,'w':7}
DX=[0,1,1,1,0,-1,-1,-1]; DY=[-1,-1,0,1,1,1,0,-1]
C=34
def rot(x,y,r):
    for _ in range(r): x,y=-y,x
    return x,y
def board(d,ox,oy,w,h,side):
    cells,light=side.split(';'); cells=cells.split()
    d.rectangle([ox,oy,ox+w*C,oy+h*C],fill=(24,27,40))
    for i in range(1,w): d.line([ox+i*C,oy,ox+i*C,oy+h*C],fill=(38,42,60))
    for i in range(1,h): d.line([ox,oy+i*C,ox+w*C,oy+i*C],fill=(38,42,60))
    def ctr(i): return ox+(i%w)*C+C/2, oy+(i//w)*C+C/2
    for i,t in enumerate(cells):
        x,y=ctr(i)
        if '_' in t: d.ellipse([x-15,y-15,x+15,y+15],outline=(255,190,90),width=2)
    for s in light.split():
        i,k,c=map(int,s.split(',')); x,y=ctr(i)
        nx,ny=x+DX[k]*C,y+DY[k]*C
        if not (ox<nx<ox+w*C and oy<ny<oy+h*C): nx,ny=x+DX[k]*C/2,y+DY[k]*C/2
        d.line([x,y,nx,ny],fill=RGB[c],width=3)
    for i,t in enumerate(cells):
        if t in '._': continue
        x,y=ctr(i); k=t[0]; r=0; c=0; link=''
        body=t[1:].replace('_','')
        turn='*' in body; body=body.replace('*','')
        if '&' in body: body,link=body.split('&')
        for ch in body:
            if ch.isdigit(): r=int(ch)
            else: c=COL[ch]
        g=RGB[c]
        def L(a,b,e,f,col,wd=4):
            p=rot(a,b,r);q=rot(e,f,r); d.line([x+p[0],y+p[1],x+q[0],y+q[1]],fill=col,width=wd)
        if k=='#': d.rectangle([x-14,y-14,x+14,y+14],fill=(80,84,100)); continue
        if k!='T':
            if turn: d.ellipse([x-13,y-13,x+13,y+13],outline=(120,130,160))
            else: d.rectangle([x-13,y-13,x+13,y+13],outline=(120,130,160))
        if k=='L':
            d.ellipse([x-9,y-9,x+9,y+9],fill=g); L(0,0,0,-14,g,5)
        elif k=='T': d.polygon([(x,y-12),(x+12,y),(x,y+12),(x-12,y)],fill=(20,20,30),outline=g); d.polygon([(x,y-7),(x+7,y),(x,y+7),(x-7,y)],fill=g)
        elif k=='M': L(-10,10,10,-10,(210,220,235))
        elif k=='I': L(-13,0,13,0,(210,220,235))
        elif k=='S': L(-10,10,10,-10,(120,200,255),2); L(-7,11,12,-8,(120,200,255),1)
        elif k=='D': L(-10,10,10,-10,g,5)
        elif k=='G': d.rectangle([x-9,y-9,x+9,y+9],fill=tuple(v//2 for v in g),outline=g)
        elif k=='P':
            pts=[rot(*p,r) for p in((0,-10),(10,8),(-10,8))]; d.polygon([(x+a,y+b) for a,b in pts],outline=(255,255,255),fill=(60,70,90))
            for (a,b),q in (((-9,-4),1),((0,-9),2),((9,-4),4)):
                p=rot(a,b,r); d.ellipse([x+p[0]-3,y+p[1]-3,x+p[0]+3,y+p[1]+3],fill=RGB[q])
        elif k=='B':
            L(0,10,0,0,(255,170,80)); L(0,0,9,-9,(255,170,80))
        elif k=='O':
            L(0,0,0,-13,(160,255,200),6); d.ellipse([x-7,y-7,x+7,y+7],fill=(40,120,90)); d.text((x-3,y-6),link,fill=(255,255,255))
def main():
    only='--start' in sys.argv
    rows=[l.rstrip('\n').split('|') for l in sys.stdin if l.strip()]
    n=len(rows); per=6 if only else 4
    W=max(int(r[4]) for r in rows)*C*(1 if only else 2)+(16 if only else 26); H=max(int(r[5]) for r in rows)*C+24
    im=Image.new('RGB',(per*W,((n+per-1)//per)*H),(10,11,20)); d=ImageDraw.Draw(im)
    for q,r in enumerate(rows):
        x=(q%per)*W+6; y=(q//per)*H+18; w,h=int(r[4]),int(r[5])
        d.text((x,y-14),f"{r[0]} D{r[1]} par{r[2]} {r[3]}",fill=(200,205,220))
        board(d,x,y,w,h,r[6])
        if not only: board(d,x+w*C+8,y,w,h,r[7])
    im.save([a for a in sys.argv[1:] if a[0]!='-'][0])
main()
