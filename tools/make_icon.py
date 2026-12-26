"""Draws the recorder's icon: a microphone with a blue block, and the red light. make_icon.py <recorder.ico>"""
from PIL import Image, ImageDraw
import sys
N = 1024
i = Image.new("RGBA", (N, N)); d = ImageDraw.Draw(i)
d.rounded_rectangle((32, 32, N - 32, N - 32), 210, fill=(22, 26, 33, 255), outline=(62, 71, 86, 255), width=14)
d.rounded_rectangle((452, 560, 572, 884), 46, fill=(196, 202, 212, 255))
d.ellipse((330, 120, 694, 500), fill=(92, 101, 117, 255))
for k in range(5):
    y = 190 + k * 58; d.line((352, y, 672, y), fill=(58, 65, 78, 255), width=13)
d.rounded_rectangle((292, 440, 732, 664), 36, fill=(39, 88, 180, 255))
for y in (482, 622): d.line((334, y, 690, y), fill=(255, 255, 255, 235), width=17)
d.rounded_rectangle((360, 524, 664, 580), 14, fill=(255, 255, 255, 255))
d.ellipse((738, 128, 890, 280), fill=(236, 69, 60, 255))
i.save(sys.argv[1], sizes=[(s, s) for s in (16, 20, 24, 32, 40, 48, 64, 128, 256)])
