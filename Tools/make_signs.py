# Draws the road signs. Run it, then: rsvg-convert signs.svg -o Assets/Game/Art/signs.png
# One 1024 sheet, 4 x 4 signs of 256. Order: 60..150 speed, bend left, bend right, arrow left, arrow right.
C=256; out=[]
def cell(n,body): out.append(f'<svg x="{n%4*C}" y="{n//4*C}" width="{C}" height="{C}" viewBox="0 0 256 256">{body}</svg>')
for n in range(10):
    v=60+10*n
    cell(n,f'<rect width="256" height="256" fill="#f4f2ec"/><circle cx="128" cy="128" r="104" fill="#fff" stroke="#d01f26" stroke-width="30"/><text x="128" y="{162 if v<100 else 157}" text-anchor="middle" font-family="Helvetica" font-weight="bold" font-size="{106 if v<100 else 84}" fill="#111">{v}</text>')
bend='<rect width="256" height="256" fill="#111"/><rect x="10" y="10" width="236" height="236" fill="#ffc51f"/><g transform="{}"><path d="M164 222 V146 Q164 104 122 104 H96" fill="none" stroke="#111" stroke-width="32"/><path d="M104 50 V158 L34 104 Z" fill="#111"/></g>'
chev='<rect width="256" height="256" fill="#d01f26"/><g transform="{}"><path d="M150 22 H222 L128 128 L222 234 H150 L56 128 Z" fill="#fff"/></g>'
flip='translate(256 0) scale(-1 1)'
cell(10,bend.format('')); cell(11,bend.format(flip)); cell(12,chev.format('')); cell(13,chev.format(flip))
open('signs.svg','w').write(f'<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024"><rect width="1024" height="1024" fill="#777"/>{"".join(out)}</svg>')
