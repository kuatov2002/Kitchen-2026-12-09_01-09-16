"""Flat-shape placeholder renderer: parts drawn back to front, each with its own dark line,
then one thick dark silhouette outline. Rendered at 2x and downsampled (antialiasing)."""
import math
import numpy as np
import cv2
from PIL import Image

SS = 2  # supersampling


def hexc(h, a=255):
    h = h.lstrip('#')
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def shade(c, k):
    return tuple(int(max(0, min(255, v * k))) for v in c[:3]) + (c[3],)


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.rgba = np.zeros((h * SS, w * SS, 4), np.float32)

    # -- mask helpers (coords in 1x space) --
    def _pts(self, pts):
        return (np.array(pts, np.float64) * SS * 16).astype(np.int32).reshape(-1, 1, 2)

    def new_mask(self):
        return np.zeros((self.h * SS, self.w * SS), np.uint8)

    def poly(self, m, pts):
        cv2.fillPoly(m, [self._pts(pts)], 255, cv2.LINE_AA, shift=4)
        return m

    def ellipse(self, m, c, rx, ry, ang=0.0):
        cv2.ellipse(m, (int(c[0] * SS * 16), int(c[1] * SS * 16)), (int(rx * SS * 16), int(ry * SS * 16)),
                    -ang, 0, 360, 255, -1, cv2.LINE_AA, shift=4)
        return m

    def capsule(self, m, p0, p1, r0, r1=None):
        r1 = r0 if r1 is None else r1
        self.ellipse(m, p0, r0, r0)
        self.ellipse(m, p1, r1, r1)
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(dx, dy) or 1e-6
        nx, ny = -dy / L, dx / L
        self.poly(m, [(p0[0] + nx * r0, p0[1] + ny * r0), (p1[0] + nx * r1, p1[1] + ny * r1),
                      (p1[0] - nx * r1, p1[1] - ny * r1), (p0[0] - nx * r0, p0[1] - ny * r0)])
        return m

    def arc_band(self, m, c, r_in, r_out, a0, a1, taper=True):
        """Crescent band between angles a0..a1 (deg, math convention, y up)."""
        n = 40
        outer, inner = [], []
        for i in range(n + 1):
            t = i / n
            a = math.radians(a0 + (a1 - a0) * t)
            w = math.sin(math.pi * t) if taper else 1.0
            ro = r_in + (r_out - r_in) * max(0.12, w)
            outer.append((c[0] + math.cos(a) * ro, c[1] - math.sin(a) * ro))
            inner.append((c[0] + math.cos(a) * r_in, c[1] - math.sin(a) * r_in))
        return self.poly(m, outer + inner[::-1])

    # -- compositing --
    def comp(self, mask, color, under=False):
        x, y, w, h = cv2.boundingRect(mask)
        if w == 0 or h == 0:
            return
        m = mask[y:y + h, x:x + w]
        dst = self.rgba[y:y + h, x:x + w]
        a = (m.astype(np.float32) / 255.0 * (color[3] / 255.0))[..., None]
        col = np.array(color[:3], np.float32) / 255.0
        dst_a = dst[..., 3:4]
        if under:
            out_a = dst_a + a * (1 - dst_a)
            out_c = (dst[..., :3] * dst_a + col * a * (1 - dst_a)) / np.maximum(out_a, 1e-6)
        else:
            out_a = a + dst_a * (1 - a)
            out_c = (col * a + dst[..., :3] * dst_a * (1 - a)) / np.maximum(out_a, 1e-6)
        dst[..., :3] = out_c
        dst[..., 3:4] = out_a

    def part(self, mask, fill, line=None, lw=5, shade_mask=None, shade_col=None):
        if line is not None and lw > 0:
            self.comp(dilate(mask, lw * SS), line)
        self.comp(mask, fill)
        if shade_mask is not None:
            self.comp(np.minimum(mask, shade_mask), shade_col)

    def outline(self, color, w):
        alpha = (self.rgba[..., 3] * 255).astype(np.uint8)
        self.comp(dilate(alpha, w * SS), color, under=True)

    def image(self):
        arr = np.clip(self.rgba, 0, 1)
        img = Image.fromarray((arr * 255).astype(np.uint8), 'RGBA')
        return img.resize((self.w, self.h), Image.LANCZOS)


def dilate(mask, r):
    r = int(round(r))
    if r <= 0:
        return mask
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))
    x, y, w, h = cv2.boundingRect(mask)   # only the box of the shape: boss cells are 1408 px
    x0, y0, x1, y1 = max(0, x - r), max(0, y - r), x + w + r, y + h + r
    out = np.zeros_like(mask)
    if w:
        out[y0:y1, x0:x1] = cv2.dilate(mask[y0:y1, x0:x1], k)
    return out


def pol(origin, length, ang_deg):
    """Point at angle (deg, math convention, y up) from origin, image coords."""
    a = math.radians(ang_deg)
    return (origin[0] + math.cos(a) * length, origin[1] - math.sin(a) * length)


def sheet(frames, cell):
    s = Image.new('RGBA', (cell * len(frames), cell), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        # 2 px of empty border per cell: a pose touching its edge bleeds into the neighbour frame as a thin line
        s.alpha_composite(f.crop((2, 2, cell - 2, cell - 2)), (i * cell + 2, 2))
    return s
