"""Hordebreak voxel props: the graveyard forest's trees, graves, ruins and rocks as real 3D voxel models.

Built with the sprite-stacking skill (.claude/skills/sprite-stacking): grave markers are drawn as four orthographic
views and carved with its visual-hull `carve`; trees, rocks, bushes and ruins are sculpted with its `VoxelVolume`.
Every model is written as a slice strip (the skill's format: top-down slices left to right, ground first, front of the
model facing down the image) plus a .voxel.json beside it, into Assets/_Project/Art/Voxel. Unity's
Tools > Hordebreak > Build Survivor Content meshes the strips (VoxelModelLibrary).

Colours are albedo from the Moonlit palette (tools/pixelart/lib/palette.mjs): the game lights them with the moon, so
nothing here bakes in light direction. Deterministic: the same script gives the same models.

    python tools/voxelart/build.py            # writes the strips and tools/voxelart/preview/check.png
    python tools/voxelart/build.py --only Pine1

Requires Python 3 with Pillow and NumPy.
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SKILL = ROOT / ".claude" / "skills" / "sprite-stacking" / "scripts"
sys.path.insert(0, str(SKILL))
from articulate import VoxelVolume  # noqa: E402  (the skill's voxel canvas: [H, L, W], z up, +y = front)
from views_to_slices import carve, render_stack_image, thin_runs  # noqa: E402

OUT = ROOT / "Assets" / "_Project" / "Art" / "Voxel"
PREVIEW = Path(__file__).resolve().parent / "preview"


def hexc(h: str) -> tuple[int, int, int]:
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def ramp(*hexes: str) -> list[tuple[int, int, int]]:
    return [hexc(h) for h in hexes]


# Albedo ramps, light to dark, lifted from palette.mjs (the lit end: the moon darkens them in game).
STONE = ramp("#b6bccb", "#8b92a7", "#676e84", "#4b5166")
STONE_DARK = ramp("#676e84", "#4b5166", "#33374b")
MOSS = ramp("#78a862", "#4d7e4a", "#325939")
BARK = ramp("#7a686a", "#6b5a5c", "#4d3f43", "#372c32")
PINE = ramp("#4f8f7a", "#3c7866", "#2a5b4f", "#1c423b")
LEAF = ramp("#5a9461", "#477e50", "#325e3f", "#214430")
BONE = ramp("#f2ead8", "#c9bfa6", "#958a74")
DIRT = ramp("#4a4049", "#3a3239", "#2f292f")
VOID = hexc("#08060c")
SPIRIT = hexc("#56c9c0")


def noise(shape, seed: int, cell: int = 1) -> np.ndarray:
    """Uniform noise; cell > 1 gives blocks of cell voxels sharing one value, so colours cluster instead of speckling."""
    if cell <= 1:
        return np.random.default_rng(seed).random(shape)
    coarse = np.random.default_rng(seed).random(tuple(s // cell + 2 for s in shape))
    # Offset the blocks per axis so block edges don't line up into a grid.
    out = coarse
    for axis, s in enumerate(shape):
        idx = (np.arange(s) + axis) // cell
        out = np.take(out, idx, axis=axis)
    return out


def paint(v: VoxelVolume, mask: np.ndarray, colours, seed: int, bias: float = 0.0, cell: int = 3) -> None:
    """Colours the voxels under mask from a light-to-dark ramp by clustered noise, a little darker towards the ground."""
    if not mask.any():
        return
    h = v.H
    z = np.arange(h, dtype=np.float32)[:, None, None] / max(1, h - 1)
    t = noise(mask.shape, seed, cell) * 0.6 + (1.0 - z) * 0.4 + bias
    idx = np.clip((t * len(colours)).astype(int), 0, len(colours) - 1)
    pal = np.array(colours, dtype=np.uint8)
    v.rgb[mask] = pal[np.broadcast_to(idx, mask.shape)[mask]]


def speckle(v: VoxelVolume, colours, amount: float, seed: int, top_only: bool = False) -> None:
    """Moss, lichen or dirt: recolours a share of the surface voxels (top faces only if asked)."""
    occ = v.occ
    up_open = np.ones_like(occ)
    up_open[:-1] = ~occ[1:]
    surface = occ & up_open if top_only else occ
    pick = surface & (noise(occ.shape, seed, 2) < amount)
    paint(v, pick, colours, seed + 1, cell=2)


# ---------------------------------------------------------------- trees (2 art px per voxel)

def pine(height: int, radius: float, tiers: int, seed: int) -> VoxelVolume:
    size = int(radius * 2 + 4)
    v = VoxelVolume(size, size, height)
    c = (size - 1) / 2
    trunk_top = int(height * 0.3)
    v.cyl_z(c, c, 1.6, 0, trunk_top + 2, BARK[1])
    rng = np.random.default_rng(seed)
    base = int(height * 0.16)
    span = height - base
    for t in range(tiers):
        z0 = base + int(span * t / tiers * 0.82)
        z1 = min(height - 1, z0 + int(span / tiers * 1.5))
        r0 = radius * (1.0 - t / (tiers + 0.6))
        for z in range(z0, z1 + 1):
            k = (z - z0) / max(1, z1 - z0)
            r = max(0.8, r0 * (1.0 - k) ** 0.9)
            jitter = rng.random() * 0.6
            v.cyl_z(c, c, r + jitter, z, z, PINE[1])
    v.cyl_z(c, c, 1.0, height - 3, height - 1, PINE[1])
    foliage = v.occ & (np.arange(height)[:, None, None] > base - 1)
    trunk = v.occ & ~foliage
    paint(v, foliage, PINE, seed)
    paint(v, trunk, BARK, seed + 7)
    # A dusting of lighter needles on the tier tops: the moon catches them.
    up_open = np.ones_like(v.occ)
    up_open[:-1] = ~v.occ[1:]
    tips = foliage & up_open & (noise(v.occ.shape, seed + 3) < 0.35)
    v.rgb[tips] = PINE[0]
    return v


def dead_tree(height: int, seed: int, branches: list[tuple[float, float, float, float]]) -> VoxelVolume:
    """branches: (height fraction, angle degrees, length, rise) each."""
    size = 30
    v = VoxelVolume(size, size, height)
    c = (size - 1) / 2
    # A trunk that leans and narrows, with flared roots.
    lean = np.random.default_rng(seed).uniform(-1.2, 1.2, 2)
    for z in range(height - 4):
        k = z / height
        r = 2.4 - 1.5 * k + (1.4 if z < 2 else 0.0)
        v.cyl_z(c + lean[0] * k, c + lean[1] * k, r, z, z, BARK[1])
    top = (c + lean[0] * 0.85, c + lean[1] * 0.85, height - 5)
    for i, (hf, ang, length, rise) in enumerate(branches):
        z0 = height * hf
        x0 = c + lean[0] * hf
        y0 = c + lean[1] * hf
        a = math.radians(ang)
        x1 = x0 + math.cos(a) * length
        y1 = y0 + math.sin(a) * length
        z1 = z0 + rise
        v.tube((x0, y0, z0), (x1, y1, z1), 0.9, BARK[1])
        # A twig forking off the end.
        a2 = a + (0.7 if i % 2 else -0.7)
        v.tube((x1, y1, z1), (x1 + math.cos(a2) * length * 0.45, y1 + math.sin(a2) * length * 0.45, z1 + rise * 0.6), 0.6, BARK[1])
    v.tube((c, c, height * 0.6), top, 1.0, BARK[1])
    paint(v, v.occ, BARK, seed)
    speckle(v, MOSS[1:], 0.06, seed + 5)
    return v


# ---------------------------------------------------------------- graves (1 art px per voxel), carved from 4 views

def views_rect(w: int, l: int, h: int) -> tuple[np.ndarray, ...]:
    top = np.zeros((l, w, 4), np.uint8)
    side = np.zeros((h, l, 4), np.uint8)
    front = np.zeros((h, w, 4), np.uint8)
    return top, side, front


def fill(img: np.ndarray, colour) -> None:
    img[..., :3] = colour
    img[..., 3] = 255


def headstone(kind: int, seed: int) -> VoxelVolume:
    """Carved from four views: TOP (a slab), SIDE (a thin profile), FRONT and BACK (the stone's outline)."""
    w, l, h = 18, 6, 24
    top, side, front = views_rect(w, l, h)
    fill(top, STONE[1])
    fill(side, STONE[1])
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    col = STONE[1] + (255,)
    if kind == 0:   # rounded top
        d.rectangle([2, 8, w - 3, h - 1], fill=col)
        d.ellipse([2, 0, w - 3, 15], fill=col)
    elif kind == 1:  # pointed gothic arch
        d.rectangle([3, 9, w - 4, h - 1], fill=col)
        d.polygon([(3, 9), (w // 2 - 1, 0), (w // 2, 0), (w - 4, 9)], fill=col)
    else:            # square with shoulders, a little broken
        d.rectangle([1, 6, w - 2, h - 1], fill=col)
        d.rectangle([4, 3, w - 5, 6], fill=col)
        d.polygon([(w - 2, 6), (w - 7, 6), (w - 2, 12)], fill=(0, 0, 0, 0))
    front = np.array(im)
    # The plinth: 2 px deeper at the bottom (SIDE view) so it stands.
    side[:, :] = 0
    side[:, 1:l - 1] = (*STONE[1], 255)
    side[h - 3:, :] = (*STONE[1], 255)
    top[:, :] = (*STONE[1], 255)
    back = front.copy()
    vol_rgba = carve(top, side, front, back, shade=0.0)
    v = from_rgba(vol_rgba)
    paint(v, v.occ, STONE, seed)
    speckle(v, MOSS, 0.08, seed + 2)
    # An engraved panel on the face (the front row of voxels, +y).
    face_y = int(np.nonzero(v.occ.any(axis=(0, 2)))[0].max())
    for z in range(int(h * 0.35), int(h * 0.65)):
        for x in range(5, w - 5):
            if v.occ[z, face_y, x] and (z + x) % 3 != 0:
                v.rgb[z, face_y, x] = STONE_DARK[1]
    return v


def cross_grave(kind: int, seed: int) -> VoxelVolume:
    w, l, h = 16, 4, 28
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    col = STONE[1] + (255,)
    d.rectangle([6, 0, 9, h - 1], fill=col)                 # upright, 4 px: never thinner than 2 px
    arm = 6 if kind == 0 else 8
    d.rectangle([1, arm, w - 2, arm + 3], fill=col)         # arms
    d.rectangle([3, h - 4, w - 4, h - 1], fill=col)         # foot
    if kind == 1:
        d.ellipse([4, arm - 2, 11, arm + 5], outline=col, width=2)  # a Celtic ring
    front = np.array(im)
    top = np.zeros((l, w, 4), np.uint8)
    top[:, :] = (*STONE[1], 255)
    side = np.zeros((h, l, 4), np.uint8)
    side[:, :] = (*STONE[1], 255)
    v = from_rgba(carve(top, side, front, front.copy(), shade=0.0))
    paint(v, v.occ, STONE, seed)
    speckle(v, MOSS, 0.1, seed + 3)
    return v


def broken_slab(seed: int) -> VoxelVolume:
    v = VoxelVolume(16, 24, 4)
    v.box(0, 15, 0, 23, 0, 2, STONE[1])
    # A crack across, the near half sunk by one voxel.
    for x in range(16):
        y = 11 + int(round(math.sin(x * 0.8) * 1.5))
        v.box(x, x, y, y, 0, 3, (0, 0, 0), fill=False)
        v.box(x, x, y + 1, 23, 2, 3, (0, 0, 0), fill=False)
    v.box(0, 2, 0, 3, 1, 3, (0, 0, 0), fill=False)       # a chipped corner
    paint(v, v.occ, STONE, seed)
    speckle(v, MOSS, 0.18, seed + 4, top_only=True)
    return v


def pillar(height: int, broken: bool, seed: int) -> VoxelVolume:
    v = VoxelVolume(16, 16, height)
    c = 7.5
    v.box(0, 15, 0, 15, 0, 2, STONE[1])                   # plinth
    v.box(1, 14, 1, 14, 3, 4, STONE[1])
    v.cyl_z(c, c, 5.2, 5, height - 1, STONE[1])
    for a in range(0, 360, 45):                            # fluting
        x = c + math.cos(math.radians(a)) * 5.2
        y = c + math.sin(math.radians(a)) * 5.2
        v.box(x, x, y, y, 6, height - 4, (0, 0, 0), fill=False)
    if broken:
        rng = np.random.default_rng(seed)
        for x in range(16):
            for y in range(16):
                cut = height - 1 - int(rng.integers(0, 6) + (x + y) * 0.25)
                v.box(x, x, y, y, cut, height - 1, (0, 0, 0), fill=False)
    else:
        v.box(0, 15, 0, 15, height - 4, height - 1, STONE[1])  # capital
        v.box(1, 14, 1, 14, height - 6, height - 5, STONE[1])
    paint(v, v.occ, STONE, seed)
    speckle(v, MOSS, 0.12, seed + 1)
    return v


def wall_ruin(kind: int, seed: int) -> VoxelVolume:
    w, l, h = 46, 8, 30
    v = VoxelVolume(w, l, h)
    rng = np.random.default_rng(seed)
    v.box(0, w - 1, 0, l - 1, 0, h - 1, STONE[1])
    # A jagged, collapsing top edge: higher at one end.
    for x in range(w):
        k = x / (w - 1)
        top = int(h * (0.95 - 0.55 * (k if kind == 0 else 1 - k)) + rng.integers(-2, 3))
        v.box(x, x, 0, l - 1, max(4, top), h - 1, (0, 0, 0), fill=False)
    # An arched window gap (reaching the outside edge: no enclosed holes).
    if kind == 0:
        v.box(12, 18, 0, l - 1, 6, 15, (0, 0, 0), fill=False)
        v.cyl_y(15, 15, 3.5, 0, l - 1, (0, 0, 0), fill=False)
    else:
        v.box(26, 33, 0, l - 1, 0, 12, (0, 0, 0), fill=False)
        v.cyl_y(29.5, 12, 4.0, 0, l - 1, (0, 0, 0), fill=False)
    paint(v, v.occ, STONE, seed)
    # Brick courses: every 4th row and staggered joints a shade darker.
    zz, yy, xx = np.nonzero(v.occ)
    joint = (zz % 4 == 0) | (((xx + (zz // 4) % 2 * 3) % 7) == 0)
    v.rgb[zz[joint], yy[joint], xx[joint]] = STONE_DARK[1]
    speckle(v, MOSS, 0.12, seed + 2)
    # Rubble at the foot.
    for _ in range(10):
        x = int(rng.integers(0, w - 3))
        y = int(rng.integers(0, 2)) + (l if rng.random() < 0.5 else -2)
        y = int(np.clip(y, 0, l - 1))
        v.box(x, x + 1, y, y + 1, 0, 1, STONE[2])
    return v


def sarcophagus(seed: int) -> VoxelVolume:
    v = VoxelVolume(22, 40, 14)
    v.box(1, 20, 1, 38, 0, 8, STONE[2])                    # box
    v.box(0, 21, 0, 39, 9, 10, STONE[1])                   # lid
    v.box(2, 19, 2, 37, 11, 12, STONE[1])
    v.box(8, 13, 4, 34, 13, 13, STONE[0])                  # ridge
    v.box(9, 12, 6, 7, 13, 13, (0, 0, 0), fill=False)
    paint(v, v.occ & (np.arange(14)[:, None, None] < 9), STONE_DARK, seed)
    speckle(v, MOSS, 0.1, seed + 1)
    # The lid slid open a crack at the foot: a dark gap.
    v.box(3, 18, 37, 39, 9, 12, (0, 0, 0), fill=False)
    return v


def mausoleum(seed: int) -> VoxelVolume:
    """2 art px per voxel: 64 px wide like the sprite, a little deeper than wide."""
    w, l, h = 34, 30, 38
    v = VoxelVolume(w, l, h)
    v.box(0, w - 1, 0, l - 1, 0, 1, STONE[2])              # steps
    v.box(1, w - 2, 1, l - 3, 2, 3, STONE[2])
    v.box(3, w - 4, 2, l - 6, 4, 25, STONE[1])             # the hall
    for x in (4, 11, w - 12, w - 5):                       # four columns on the porch
        v.cyl_z(x + 0.5, l - 5.5, 1.6, 4, 25, STONE[0])
    v.box(2, w - 3, 1, l - 3, 26, 28, STONE[1])            # entablature
    for z in range(29, h):                                 # pediment roof, ridge running front to back
        inset = (z - 29) * 1.9
        if inset * 2 >= w - 4:
            break
        v.box(2 + inset, w - 3 - inset, 1, l - 3, z, z, STONE[2])
    v.box(13, w - 14, l - 6, l - 6, 4, 18, VOID)           # the door, dark
    v.box(12, w - 13, l - 6, l - 6, 19, 20, STONE[0])
    paint(v, v.occ & (v.rgb.sum(axis=-1) > 40), STONE, seed)
    roof = v.occ & (np.arange(h)[:, None, None] >= 29)
    paint(v, roof, STONE_DARK, seed + 9)
    speckle(v, MOSS, 0.07, seed + 2)
    # Spirit light leaking under the door.
    v.box(14, w - 15, l - 6, l - 6, 4, 4, SPIRIT)
    return v


# ---------------------------------------------------------------- rocks and bushes (1 art px per voxel)

def blob(w: int, l: int, h: int, seed: int, colours, lumps: int, flat_top: float = 1.0) -> VoxelVolume:
    v = VoxelVolume(w, l, h)
    rng = np.random.default_rng(seed)
    zz, yy, xx = np.mgrid[0:h, 0:l, 0:w]
    field = np.zeros((h, l, w), np.float32)
    for _ in range(lumps):
        cx, cy = rng.uniform(w * 0.3, w * 0.7), rng.uniform(l * 0.3, l * 0.7)
        rx, ry, rz = rng.uniform(w * 0.25, w * 0.42), rng.uniform(l * 0.25, l * 0.42), rng.uniform(h * 0.6, h * 0.95)
        d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 + (zz / (rz * flat_top)) ** 2
        field = np.maximum(field, 1.0 - d)
    v.occ = field > 0.02
    paint(v, v.occ, colours, seed)
    return v


def rock(w: int, l: int, h: int, seed: int) -> VoxelVolume:
    v = blob(w, l, h, seed, STONE[1:], 4, flat_top=0.9)
    speckle(v, MOSS, 0.3, seed + 3, top_only=True)
    return v


def bush(seed: int) -> VoxelVolume:
    v = VoxelVolume(26, 22, 16)
    rng = np.random.default_rng(seed)
    for i in range(7):
        cx, cy = rng.uniform(7, 19), rng.uniform(6, 16)
        v.foliage_tuft(cx, cy, rng.uniform(5, 9), rng.uniform(5, 8), rng.uniform(5, 7), rng.uniform(4, 7),
                       LEAF[1], LEAF[0], LEAF[2], seed=seed + i)
    if seed % 2:                                           # a few pale berries
        pick = v.occ & (noise(v.occ.shape, seed) < 0.02)
        v.rgb[pick] = BONE[0]
    return v


# ---------------------------------------------------------------- export

def from_rgba(vol: np.ndarray) -> VoxelVolume:
    h, l, w = vol.shape[:3]
    v = VoxelVolume(w, l, h)
    v.occ = vol[..., 3] > 0
    v.rgb = vol[..., :3].copy()
    return v


def trimmed(v: VoxelVolume) -> np.ndarray:
    """RGBA [z, y, x] cropped to the occupied box, ground slice first."""
    zs, ys, xs = np.nonzero(v.occ)
    vol = np.zeros((v.H, v.L, v.W, 4), np.uint8)
    vol[v.occ, :3] = v.rgb[v.occ]
    vol[v.occ, 3] = 255
    return vol[0:zs.max() + 1, ys.min():ys.max() + 1, xs.min():xs.max() + 1]


# name: (builder, art pixels per voxel)
MODELS = {
    "Pine1": (lambda: pine(44, 11, 5, 11), 2),
    "Pine2": (lambda: pine(36, 9.5, 4, 12), 2),
    "DeadTree1": (lambda: dead_tree(36, 21, [(0.45, 20, 9, 5), (0.6, 160, 8, 6), (0.72, 270, 7, 4), (0.5, 100, 6, 4)]), 2),
    "DeadTree2": (lambda: dead_tree(30, 22, [(0.4, 200, 10, 3), (0.55, 330, 9, 6), (0.7, 80, 6, 5)]), 2),
    "Headstone1": (lambda: headstone(0, 31), 1),
    "Headstone2": (lambda: headstone(1, 32), 1),
    "Headstone3": (lambda: headstone(2, 33), 1),
    "CrossGrave1": (lambda: cross_grave(0, 41), 1),
    "CrossGrave2": (lambda: cross_grave(1, 42), 1),
    "BrokenSlab": (lambda: broken_slab(51), 1),
    "Pillar": (lambda: pillar(40, False, 61), 1),
    "PillarBroken": (lambda: pillar(26, True, 62), 1),
    "WallRuin1": (lambda: wall_ruin(0, 71), 1),
    "WallRuin2": (lambda: wall_ruin(1, 72), 1),
    "Sarcophagus": (lambda: sarcophagus(81), 1),
    "Rock1": (lambda: rock(20, 16, 11, 91), 1),
    "Rock2": (lambda: rock(26, 20, 14, 92), 1),
    "Bush1": (lambda: bush(101), 1),
    "Bush2": (lambda: bush(102), 1),
    "Mausoleum": (lambda: mausoleum(111), 2),
}


def export(name: str, vol: np.ndarray, pixels_per_voxel: int) -> dict:
    h, l, w = vol.shape[:3]
    strip = np.concatenate(list(vol), axis=1)              # [l, w * h]: slice z at columns z*w .. z*w+w-1
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(strip).save(OUT / f"{name}.png")
    meta = {
        "name": name, "slices": int(h), "width": int(w), "depth": int(l),
        "pixelsPerVoxel": int(pixels_per_voxel), "voxels": int((vol[..., 3] > 0).sum()),
        "source": "tools/voxelart/build.py (sprite-stacking skill)",
    }
    (OUT / f"{name}.voxel.json").write_text(json.dumps(meta, indent=2) + "\n")
    return meta


def contact_sheet(renders: list[tuple[str, list[Image.Image]]], path: Path) -> None:
    scale = 3
    rows = []
    for name, ims in renders:
        ims = [im.resize((im.width * scale, im.height * scale), Image.NEAREST) for im in ims]
        h = max(im.height for im in ims) + 18
        row = Image.new("RGBA", (sum(im.width + 8 for im in ims) + 8, h), (20, 24, 32, 255))
        ImageDraw.Draw(row).text((6, 2), name, fill=(220, 220, 230, 255))
        x = 8
        for im in ims:
            row.alpha_composite(im, (x, h - im.height))
            x += im.width + 8
        rows.append(row)
    sheet = Image.new("RGBA", (max(r.width for r in rows), sum(r.height for r in rows)), (20, 24, 32, 255))
    y = 0
    for r in rows:
        sheet.alpha_composite(r, (0, y))
        y += r.height
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(path)


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--only", nargs="*", help="model names to build (default: all)")
    args = ap.parse_args()
    names = args.only or list(MODELS)
    unknown = [n for n in names if n not in MODELS]
    if unknown:
        sys.exit(f"Unknown model(s): {', '.join(unknown)}. Known: {', '.join(MODELS)}")

    renders = []
    for name in names:
        builder, ppv = MODELS[name]
        vol = trimmed(builder())
        meta = export(name, vol, ppv)
        thin = thin_runs(vol)
        warn = f"  thin parts in slices {thin} (may flicker)" if thin and ppv > 1 else ""
        print(f"{name:13s} {meta['width']:3d} x {meta['depth']:3d} x {meta['slices']:3d}  {meta['voxels']:6d} voxels{warn}")
        renders.append((name, [render_stack_image(vol, a, squash=0.6, spacing=1.0) for a in (0, 45, 90, 200)]))
    contact_sheet(renders, PREVIEW / "check.png")
    print(f"Wrote {len(names)} model(s) to {OUT.relative_to(ROOT)} and {(PREVIEW / 'check.png').relative_to(ROOT)}")


if __name__ == "__main__":
    main()
