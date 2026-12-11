# Builds static/badges/live-*.svg with the text converted to outlines (needs: pip install fonttools brotli).
import sys
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen

import os
HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.join(HERE, '..', 'static', 'fonts') + '/'
xb = TTFont(FONTS + 'PlusJakartaSans-ExtraBold.woff2')
sb = TTFont(FONTS + 'PlusJakartaSans-SemiBold.woff2')

def text_path(font, text, x, baseline, size, tracking=0.0):
    gs = font.getGlyphSet(); cmap = font.getBestCmap(); upm = font['head'].unitsPerEm
    s = size / upm; pen = SVGPathPen(gs); cx = x
    for ch in text:
        g = cmap[ord(ch)]
        tp = TransformPen(pen, (s, 0, 0, -s, cx, baseline))
        gs[g].draw(tp)
        cx += gs[g].width * s + tracking * size
    return pen.getCommands(), cx - tracking * size

def badge(label, icon, out):
    H = 40; R = 8; size = 14; base = 25
    esc = label.title().replace("&", "&amp;")
    # LIVE segment
    live_d, live_end = text_path(xb, 'LIVE', 30, base, size, 0.08)
    seg = live_end + 12
    ix = seg + 14  # icon start
    lab_d, lab_end = text_path(sb, label, ix + 26, base, size, 0.06)
    W = round(lab_end + 16)
    icons = {
      'tv': f'<g fill="none" stroke="#6295d1" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="{ix}" y="13" width="18" height="13" rx="2.5"/><path d="M{ix+6} 9.5l3 3.5 3-3.5M{ix+5} 29.5h8"/></g>',
      'radio': f'<g fill="none" stroke="#6295d1" stroke-width="2" stroke-linecap="round"><circle cx="{ix+9}" cy="20" r="2" fill="#6295d1"/><path d="M{ix+4.8} 15.8a6 6 0 0 0 0 8.4M{ix+13.2} 15.8a6 6 0 0 1 0 8.4M{ix+1.9} 12.9a10 10 0 0 0 0 14.2M{ix+16.1} 12.9a10 10 0 0 1 0 14.2"/></g>',
    }
    svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" role="img" aria-label="Live {esc}">
  <title>Live {esc}</title>
  <rect width="{W}" height="{H}" rx="{R}" fill="#0e2a3f"/>
  <path d="M{R} 0H{seg:.1f}V{H}H{R}A{R} {R} 0 0 1 0 {H-R}V{R}A{R} {R} 0 0 1 {R} 0Z" fill="#d92d20"/>
  <circle cx="18" cy="20" r="6" fill="#ffffff" fill-opacity="0.28"/>
  <circle cx="18" cy="20" r="3.5" fill="#ffffff"/>
  <path d="{live_d}" fill="#ffffff"/>
  {icons[icon]}
  <path d="{lab_d}" fill="#ffffff"/>
</svg>
'''
    open(out, 'w').write(svg); print(out, W)

d = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '..', 'static', 'badges')
badge('TV & VIDEO', 'tv', d + '/live-tv.svg')
badge('RADIO', 'radio', d + '/live-radio.svg')
