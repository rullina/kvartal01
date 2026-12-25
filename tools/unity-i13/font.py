"""Pack HUD glyphs as uncompressed coverage values for Wine without system fonts."""
from PIL import ImageFont
from pathlib import Path
dest=Path(__file__).resolve().parents[2]/'unity/Kvartal01/Assets/Kvartal/Zvezda/Resources/ZvezdaHUD.bytes'
font=ImageFont.truetype('DejaVuSans.ttf',28)
chars=''.join(map(chr,range(32,127)))+''.join(map(chr,range(1040,1104)))+'Ёё·×–•'
data=bytearray()
for char in chars:
    mask,(x,y)=font.getmask2(char,mode='L')
    w,h=mask.size
    data.extend([round(font.getlength(char))])
    buf=bytearray(36*36)
    for j in range(h):
        for i in range(w):
            buf[(j+y)*36+i+max(x,0)]=mask[j*w+i]
    data.extend(buf)
dest.write_bytes(data)
