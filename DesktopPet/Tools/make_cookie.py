from PIL import Image
rows = [
"........k........",
".......kyk.......",
"......kyck.......",
"......kccCk......",
".....kycccCk.....",
"....kycccccCk....",
"...kyccccccccCk..",
"..kycdddddddcCk..",
"..kcdyydddyydcCk.",
"..kcdyydddyydcCk.",
"..kccddddddddcCk.",
".kkcccccccccccCkk",
"kyccccwcccwccccCk",
"kycccccwcwcccccCk",
".kkccccccwcccCkk.",
"...kcccccwccCk...",
"...kcccwcwccCk...",
"...kccwcccwcCk...",
"...kcccckcccCk...",
"..kycccCkkccccCk.",
"..kcccCk.kcccCk..",
"...kkkk...kkkk...",
]
pal = {'k':(70,34,14),'y':(255,226,150),'c':(232,170,88),'C':(178,112,48),'d':(150,86,28),'w':(255,244,220)}
w=max(len(r) for r in rows); h=len(rows)
im=Image.new('RGBA',(w,h))
for y,r in enumerate(rows):
    for x,ch in enumerate(r):
        if ch in pal: im.putpixel((x,y),pal[ch]+(255,))
im.save('/tmp/cookie.png'); im.resize((w*10,h*10),Image.NEAREST).save('/tmp/cookie_prev.png')
for r in rows: print(len(r))
