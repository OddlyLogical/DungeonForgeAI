"""Draw the two publication maps for the opening monastery encounter."""
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
W, H = 1600, 1000
PAPER = "#f4eddd"
STONE = "#d4cdc0"
INK = "#332b27"
MOSS = "#aeb19a"
WINE = "#75363b"
GOLD = "#ad8658"
FONT_PATH = Path("C:/Windows/Fonts")


def font(size, bold=False):
    return ImageFont.truetype(str(FONT_PATH / ("arialbd.ttf" if bold else "arial.ttf")), size)


def dashed(draw, points, fill=WINE, width=5):
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        distance = ((x1 - x0) ** 2 + (y1 - y0) ** 2) ** .5
        for start in range(0, int(distance), 22):
            stop = min(distance, start + 12)
            draw.line([(x0 + (x1 - x0) * t / distance, y0 + (y1 - y0) * t / distance)
                       for t in (start, stop)], fill=fill, width=width)


def marker(draw, point, key, private=False):
    x, y = point
    draw.ellipse((x - 24, y - 24, x + 24, y + 24), fill=WINE if private else INK,
                 outline=PAPER, width=3)
    draw.text((x, y + 1), key, font=font(27, True), anchor="mm", fill="white")


def label(draw, point, text, private=False, center=False):
    x, y = point
    face = font(29, True)
    anchor = "mm" if center else "lm"
    bounds = draw.textbbox(point, text, font=face, anchor=anchor)
    draw.rounded_rectangle((bounds[0]-9, bounds[1]-6, bounds[2]+9, bounds[3]+6),
                           8, fill="#faf3e6")
    draw.text((x, y), text, anchor=anchor, font=face, fill=WINE if private else INK)


def trail(draw, points, width=63):
    draw.line(points, fill=GOLD, width=width + 5, joint="curve")
    draw.line(points, fill="#e8cfaa", width=width, joint="curve")
    for x, y in points[1:-1]:
        r = width // 2
        draw.ellipse((x-r,y-r,x+r,y+r), fill="#e8cfaa")


def landscape():
    image = Image.new("RGB", (W,H), PAPER)
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((18,18,1582,982), 18, outline=GOLD, width=5)
    draw.polygon([(28,102),(207,63),(320,122),(321,358),(254,509),(335,677),
                  (270,971),(28,971)], fill="#dfe0cb")
    draw.polygon([(1310,29),(1572,29),(1572,971),(1405,971),(1410,810),
                  (1500,701),(1440,518),(1470,294)], fill="#dfe0cb")
    rng = Random(14)
    for side in (0,1):
        for _ in range(46):
            x = rng.randint(52,238) if side == 0 else rng.randint(1473,1548)
            y = rng.randint(74,936)
            r = rng.randint(6,14)
            draw.polygon([(x,y-r),(x-r,y+r),(x+r,y+r)], outline=MOSS, width=2)
            draw.line((x,y+r,x,y+r+4), fill=MOSS, width=2)
    outline = [(355,135),(1227,135),(1227,398),(1085,398),(1085,472),
               (793,472),(793,598),(668,598),(668,512),(542,512),
               (542,441),(355,441)]
    draw.polygon(outline, fill=STONE)
    draw.line(outline+[outline[0]], fill="#827464", width=11, joint="curve")
    draw.rounded_rectangle((371,166,590,414), 14, fill="#e7decb", outline="#8e806d", width=4)
    for y in (218,276,334,392):
        draw.line((640,y,1205,y), fill="#c3b9a8", width=3)
    trail(draw, [(695,950),(695,738),(695,646)])
    trail(draw, [(695,700),(588,656),(506,586),(455,472),(455,415)], 56)
    trail(draw, [(695,700),(835,734),(1007,765),(1195,769),(1352,717),
                 (1390,607),(1380,492)], 63)
    # The arch and courtyard gate are landmarks on the public map.
    draw.line((652,667,737,667), fill="#574234", width=12)
    draw.line((417,448,493,448), fill="#574234", width=11)
    for x, y in [(915,749),(946,744),(976,763),(1007,755),(1035,772)]:
        draw.ellipse((x-5,y-9,x+5,y+9), fill="#86664d")
    marker(draw,(695,690),"A")
    marker(draw,(455,442),"B")
    marker(draw,(1113,765),"C")
    label(draw,(690,760),"Entrance arch",center=True)
    label(draw,(466,330),"Courtyard gate",center=True)
    label(draw,(1112,829),"Lower path",center=True)
    label(draw,(800,930),"Monastery approach  |  Schematic, not to scale",center=True)
    return image


def add_gm_key(image):
    draw = ImageDraw.Draw(image)
    room = (705,220,977,365)
    draw.rounded_rectangle(room, 12, fill="#e2c3b9", outline=WINE, width=4)
    dashed(draw, [(458,414),(565,380),(654,298),(727,295)])
    marker(draw,(838,297),"E",private=True)
    label(draw,(825,393),"Concealed chamber",private=True,center=True)
    dashed(draw, [(1042,751),(1058,642),(1008,574),(1082,497),(1137,403)])
    marker(draw,(1041,575),"F",private=True)
    label(draw,(1169,542),"Side passage",private=True,center=True)
    marker(draw,(1282,741),"D",private=True)
    label(draw,(1280,678),"Guardian",private=True,center=True)
    marker(draw,(1380,506),"G",private=True)
    label(draw,(1310,452),"Lower gate",private=True,center=True)
    return image


if __name__ == "__main__":
    public = landscape()
    public.save(HERE / "monastery-entrance-player.png", optimize=True)
    add_gm_key(public.copy()).save(HERE / "monastery-entrance-gm.png", optimize=True)

