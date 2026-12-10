"""Hordebreak voxel props: the 3D models of every map (the graveyard forest, the lobby and the four 0.0.4 stages).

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

def pine(height: int, radius: float, tiers: int, seed: int, needles=None, snow=None) -> VoxelVolume:
    """needles: the foliage ramp (default PINE). snow: a ramp to cap each tier's top with (Frostfell Barrows)."""
    needles = needles or PINE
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
            v.cyl_z(c, c, r + jitter, z, z, needles[1])
    v.cyl_z(c, c, 1.0, height - 3, height - 1, needles[1])
    foliage = v.occ & (np.arange(height)[:, None, None] > base - 1)
    trunk = v.occ & ~foliage
    paint(v, foliage, needles, seed)
    paint(v, trunk, BARK, seed + 7)
    # A dusting of lighter needles on the tier tops: the moon catches them.
    up_open = np.ones_like(v.occ)
    up_open[:-1] = ~v.occ[1:]
    tips = foliage & up_open & (noise(v.occ.shape, seed + 3) < (0.8 if snow else 0.35))
    if snow:
        paint(v, tips, snow, seed + 4, cell=2)
    else:
        v.rgb[tips] = needles[0]
    return v


def dead_tree(height: int, seed: int, branches: list[tuple[float, float, float, float]], bark=None, moss=None,
              moss_amount: float = 0.06) -> VoxelVolume:
    """branches: (height fraction, angle degrees, length, rise) each. bark and moss: ramps (defaults BARK and MOSS)."""
    bark = bark or BARK
    moss = moss or MOSS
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
    paint(v, v.occ, bark, seed)
    speckle(v, moss[1:] if len(moss) > 1 else moss, moss_amount, seed + 5)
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


def wall_ruin(kind: int, seed: int, stone=None, joints=None, moss=None, moss_amount: float = 0.12) -> VoxelVolume:
    """kind 0: an arched window, 1: a broken doorway, 2: a tall lancet window (Ashen Abbey)."""
    stone, joints, moss = stone or STONE, joints or STONE_DARK, moss or MOSS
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
    elif kind == 2:
        v.box(19, 25, 0, l - 1, 5, 19, (0, 0, 0), fill=False)
        v.cyl_y(22, 19, 3.2, 0, l - 1, (0, 0, 0), fill=False)
        v.box(21, 23, 0, l - 1, 22, h - 1, (0, 0, 0), fill=False)   # the window's tip, opening to the broken top
    else:
        v.box(26, 33, 0, l - 1, 0, 12, (0, 0, 0), fill=False)
        v.cyl_y(29.5, 12, 4.0, 0, l - 1, (0, 0, 0), fill=False)
    paint(v, v.occ, stone, seed)
    # Brick courses: every 4th row and staggered joints a shade darker.
    zz, yy, xx = np.nonzero(v.occ)
    joint = (zz % 4 == 0) | (((xx + (zz // 4) % 2 * 3) % 7) == 0)
    v.rgb[zz[joint], yy[joint], xx[joint]] = joints[1]
    speckle(v, moss, moss_amount, seed + 2)
    # Rubble at the foot.
    for _ in range(10):
        x = int(rng.integers(0, w - 3))
        y = int(rng.integers(0, 2)) + (l if rng.random() < 0.5 else -2)
        y = int(np.clip(y, 0, l - 1))
        v.box(x, x + 1, y, y + 1, 0, 1, stone[2])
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


def rock(w: int, l: int, h: int, seed: int, colours=None, top=None, top_amount: float = 0.3) -> VoxelVolume:
    """colours: the rock's ramp (default stone). top: what grows or settles on it (default moss)."""
    v = blob(w, l, h, seed, colours or STONE[1:], 4, flat_top=0.9)
    speckle(v, top or MOSS, top_amount, seed + 3, top_only=True)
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


# A glowing voxel's alpha in the strip (Unity: VoxelGrid.GlowAlpha). Any alpha from 1 to 254 glows; 255 is plain.
GLOW_ALPHA = 128


def trimmed(v: VoxelVolume) -> np.ndarray:
    """RGBA [z, y, x] cropped to the occupied box, ground slice first. Emissive voxels get GLOW_ALPHA, or 1..254 by their
    flicker weight where the model has one (Unity: VoxelMesher.FlickerWeight)."""
    zs, ys, xs = np.nonzero(v.occ)
    vol = np.zeros((v.H, v.L, v.W, 4), np.uint8)
    vol[v.occ, :3] = v.rgb[v.occ]
    vol[v.occ, 3] = 255
    vol[v.occ & v.emi, 3] = GLOW_ALPHA
    flick = getattr(v, "flick", None)                      # a flame's per-voxel flicker weight, 0..1 (see flame())
    if flick is not None:
        lit = v.occ & v.emi & (flick >= 0)
        vol[lit, 3] = (1 + np.round(np.clip(flick[lit], 0, 1) * 253)).astype(np.uint8)
    return vol[0:zs.max() + 1, ys.min():ys.max() + 1, xs.min():xs.max() + 1]


def pinned(v: VoxelVolume) -> np.ndarray:
    """Like trimmed, but nothing cropped: the canvas centre stays the model's centre in Unity (VoxelMesher centres the
    strip's width and depth)."""
    t = trimmed(v)
    zs, ys, xs = np.nonzero(v.occ)
    vol = np.zeros((v.H, v.L, v.W, 4), np.uint8)
    vol[:t.shape[0], ys.min():ys.max() + 1, xs.min():xs.max() + 1] = t
    return vol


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


# ---------------------------------------------------------------- 0.0.4: the lobby and four new stages
# Each stage adds one accent ramp to the Moonlit palette (GDD, Stages): murky teal for the Drowned Chapel, bone and
# ochre for the Ossuary Hills, char and ember for the Ashen Abbey, frost and snow for the Frostfell Barrows.

BOG_STONE = ramp("#93a7a2", "#6e8481", "#51666a", "#3a4c52")
ALGAE = ramp("#6f9a5a", "#4a7246", "#2f4f36")
WOOD = ramp("#7a5e48", "#5e4636", "#45332a", "#2e221d")
BRONZE = ramp("#a8945e", "#857244", "#64522f", "#433620")
VERDIGRIS = ramp("#7cc4ae", "#529a8a", "#336e64")
CLIFF = ramp("#b0a390", "#8c8072", "#6a6058", "#4b4440", "#34302e")
BONE_DARK = ramp("#c9bfa6", "#958a74", "#6e6556", "#4a4438")
THORN = ramp("#6e5c4a", "#514236", "#3a3028")
DRY = ramp("#9a9060", "#746c46", "#524c32")
CHAR = ramp("#4e484c", "#3a343c", "#29242b", "#19161c")
EMBER = ramp("#ffc060", "#ff8a30", "#d8501e", "#982a16")
SOOT_STONE = ramp("#8e8a92", "#6c6874", "#4f4b57", "#37343e")
ASH = ramp("#a29ca0", "#7e787e", "#5e585e")
SNOW = ramp("#f4f8ff", "#d8e2f4", "#b6c4de")
ICE = ramp("#d4ecff", "#a2cdee", "#70a4ce", "#4c7aa6")
FROST_PINE = ramp("#4e7f86", "#3d6a74", "#2c525e", "#1e3c48")
LICHEN = ramp("#b4c49c", "#8aa07a", "#647a5c")
IRON = ramp("#727684", "#545866", "#3a3e4a", "#262934")
FLAME = hexc("#ffd27a")


def stage_gate(seed: int) -> VoxelVolume:
    """The lobby's stage gate (2 art px per voxel): two square piers and a pointed arch, about 3.5 by 4 units."""
    w, l, h = 42, 10, 50
    v = VoxelVolume(w, l, h)
    v.box(0, w - 1, 0, l - 1, 0, 2, STONE[2])                    # threshold step
    for x0 in (2, w - 10):
        v.box(x0, x0 + 7, 1, l - 2, 3, 36, STONE[1])              # piers
        v.box(x0 - 1, x0 + 8, 0, l - 1, 3, 5, STONE[2])           # pier bases
        v.box(x0 - 1, x0 + 8, 0, l - 1, 33, 35, STONE[0])         # capitals
    cx = (w - 1) / 2
    for z in range(36, h):                                        # the pointed arch: two arcs meeting at the top
        k = (z - 36) / (h - 37)
        half = (w / 2 - 1) * math.sqrt(max(0.0, 1.0 - k * k)) * 0.98
        inner = max(0.0, (w / 2 - 10) * math.sqrt(max(0.0, 1.0 - (k * 1.35) ** 2)))
        v.box(cx - half, cx + half, 1, l - 2, z, z, STONE[1])
        if inner > 0.5:
            v.box(cx - inner, cx + inner, 0, l - 1, z, z, (0, 0, 0), fill=False)
    v.box(cx - 2, cx + 2, 0, l - 1, h - 6, h - 1, STONE[0])       # keystone
    paint(v, v.occ, STONE, seed)
    zz, yy, xx = np.nonzero(v.occ)
    joint = (zz % 5 == 0) & (zz > 5) & (zz < 33)
    v.rgb[zz[joint], yy[joint], xx[joint]] = STONE_DARK[1]
    speckle(v, MOSS, 0.06, seed + 1)
    v.box(cx - 1, cx + 1, l - 1, l - 1, h - 5, h - 3, SPIRIT)     # a rune on the keystone
    return v


def lamp_post(seed: int) -> VoxelVolume:
    """An iron lamp post with a lit lantern (the lobby, the Drowned Chapel)."""
    v = VoxelVolume(12, 12, 46)
    v.box(3, 8, 3, 8, 0, 2, IRON[2])
    v.box(5, 6, 5, 6, 3, 34, IRON[1])
    v.box(2, 9, 2, 9, 35, 36, IRON[2])
    v.box(3, 8, 3, 8, 37, 42, FLAME, emissive=True)               # the lit glass
    for x in (3, 8):
        for y in (3, 8):
            v.box(x, x, y, y, 37, 42, IRON[2])                    # frame
    v.box(2, 9, 2, 9, 43, 43, IRON[2])
    v.box(4, 7, 4, 7, 44, 45, IRON[3])
    paint(v, v.occ & (v.rgb.sum(axis=-1) < 500), IRON, seed)
    return v


def stone_bench(seed: int) -> VoxelVolume:
    v = VoxelVolume(30, 10, 9)
    for x0 in (2, 23):
        v.box(x0, x0 + 4, 1, 8, 0, 5, STONE[2])
    v.box(0, 29, 0, 9, 6, 8, STONE[1])
    paint(v, v.occ, STONE, seed)
    speckle(v, MOSS, 0.15, seed + 1, top_only=True)
    return v


def fire_ring(seed: int) -> VoxelVolume:
    """A ring of stones round the lobby's campfire (the flames are a sprite)."""
    v = VoxelVolume(26, 26, 6)
    rng = np.random.default_rng(seed)
    for i in range(11):
        a = i / 11 * math.tau
        cx, cy = 12.5 + math.cos(a) * 10, 12.5 + math.sin(a) * 10
        v.cyl_z(cx, cy, rng.uniform(2.0, 2.8), 0, int(rng.integers(3, 6)), STONE[1])
    v.cyl_z(12.5, 12.5, 7.5, 0, 0, CHAR[2])                       # ash in the middle
    paint(v, v.occ & (np.arange(6)[:, None, None] > 0), STONE, seed)
    return v


def chapel_arch(seed: int) -> VoxelVolume:
    """A drowned chapel's broken gothic arch (2 art px per voxel), the waterline a dark band of algae at its foot."""
    w, l, h = 40, 9, 56
    v = VoxelVolume(w, l, h)
    for x0 in (1, w - 9):
        v.box(x0, x0 + 7, 0, l - 1, 0, 38, BOG_STONE[1])
    cx = (w - 1) / 2
    for z in range(38, h):
        k = (z - 38) / (h - 39)
        half = (w / 2 - 1) * math.sqrt(max(0.0, 1.0 - k * k))
        inner = max(0.0, (w / 2 - 9) * math.sqrt(max(0.0, 1.0 - (k * 1.3) ** 2)))
        v.box(cx - half, cx + half, 0, l - 1, z, z, BOG_STONE[1])
        if inner > 0.5:
            v.box(cx - inner, cx + inner, 0, l - 1, z, z, (0, 0, 0), fill=False)
    rng = np.random.default_rng(seed)
    for x in range(int(cx) + 6, w):                               # the right shoulder has crumbled
        cut = h - 1 - int((x - cx - 6) * 0.9 + rng.integers(0, 3))
        v.box(x, x, 0, l - 1, max(36, cut), h - 1, (0, 0, 0), fill=False)
    paint(v, v.occ, BOG_STONE, seed)
    low = v.occ & (np.arange(h)[:, None, None] < 7)
    paint(v, low, ALGAE[1:] + [BOG_STONE[3]], seed + 2, cell=2)
    speckle(v, ALGAE, 0.1, seed + 3)
    return v


def fallen_bell(seed: int) -> VoxelVolume:
    """A chapel bell lying on its side, green with verdigris, its mouth dark."""
    v = VoxelVolume(26, 22, 18)
    for x in range(2, 24):
        k = (x - 2) / 21
        r = 5.0 + 3.8 * k ** 2.2
        v.cyl_x(11, r, r, x, x, BRONZE[1])
    v.cyl_x(11, 8.8, 8.0, 23, 25, (0, 0, 0), fill=False)
    v.cyl_x(11, 8.8, 6.8, 21, 25, (0, 0, 0), fill=False)          # hollow mouth
    v.cyl_x(11, 4.5, 2.0, 0, 2, BRONZE[2])                        # crown
    paint(v, v.occ, BRONZE, seed)
    speckle(v, VERDIGRIS[1:], 0.14, seed + 1)
    return v


def pew(seed: int) -> VoxelVolume:
    """A broken chapel pew, half sunk."""
    v = VoxelVolume(34, 12, 16)
    v.box(0, 33, 2, 9, 5, 6, WOOD[1])                             # seat
    v.box(0, 33, 9, 11, 5, 15, WOOD[1])                           # back
    for x0 in (1, 30):
        v.box(x0, x0 + 2, 2, 11, 0, 4, WOOD[2])                   # ends
    for x in range(20, 34):                                       # the far half has snapped and dropped
        v.box(x, x, 0, 11, 13 - (x - 20) // 2, 15, (0, 0, 0), fill=False)
    paint(v, v.occ, WOOD, seed, cell=2)
    zz, yy, xx = np.nonzero(v.occ)
    grain = (xx % 6 == 0)
    v.rgb[zz[grain], yy[grain], xx[grain]] = WOOD[3]
    speckle(v, ALGAE, 0.1, seed + 1)
    return v


def willow(seed: int) -> VoxelVolume:
    """A dead weeping willow (2 art px per voxel): a squat trunk and long drooping strands of moss."""
    size, height = 40, 40
    v = VoxelVolume(size, size, height)
    c = (size - 1) / 2
    for z in range(22):
        v.cyl_z(c, c, 2.8 - z * 0.05 + (1.5 if z < 2 else 0), z, z, BARK[1])
    rng = np.random.default_rng(seed)
    tips = []
    for i in range(8):
        a = i / 8 * math.tau + rng.uniform(-0.3, 0.3)
        reach = rng.uniform(9, 15)
        p0 = (c, c, rng.uniform(18, 24))
        p1 = (c + math.cos(a) * reach * 0.6, c + math.sin(a) * reach * 0.6, rng.uniform(30, 36))
        p2 = (c + math.cos(a) * reach, c + math.sin(a) * reach, rng.uniform(26, 32))
        v.tube(p0, p1, 1.0, BARK[1])
        v.tube(p1, p2, 0.8, BARK[1])
        tips.append(p2)
        tips.append(p1)
    paint(v, v.occ, BARK, seed)
    for (x, y, z) in tips:                                        # hanging strands
        for dx in (-1.5, 0, 1.5):
            drop = rng.uniform(10, 18)
            v.box(x + dx, x + dx + 0.6, y, y + 0.6, max(4, z - drop), z, ALGAE[1])
    strands = v.occ & np.all(v.rgb == ALGAE[1], axis=-1)
    paint(v, strands, ALGAE, seed + 4, cell=2)
    return v


def cliff_rock(w: int, l: int, h: int, seed: int) -> VoxelVolume:
    """A steep slab of ochre rock (2 art px per voxel) with dark strata: the Ossuary Hills' cliffs."""
    v = VoxelVolume(w, l, h)
    rng = np.random.default_rng(seed)
    zz, yy, xx = np.mgrid[0:h, 0:l, 0:w]
    field = np.full((h, l, w), -1.0, np.float32)
    for _ in range(6):                                            # angular lumps: boxes with tapering tops
        cx, cy = rng.uniform(w * 0.25, w * 0.75), rng.uniform(l * 0.3, l * 0.7)
        hx, hy = rng.uniform(w * 0.18, w * 0.38), rng.uniform(l * 0.2, l * 0.42)
        top = rng.uniform(h * 0.55, h * 0.98)
        taper = 1.0 - zz / top * 0.45
        d = np.maximum(np.abs(xx - cx) / (hx * taper), np.abs(yy - cy) / (hy * taper))
        field = np.maximum(field, np.where(zz < top, 1.0 - d, -1.0))
    v.occ = field > 0.0
    paint(v, v.occ, CLIFF, seed, cell=3)
    zz2, yy2, xx2 = np.nonzero(v.occ)
    strata = ((zz2 + (xx2 // 9)) % 7 == 0)
    v.rgb[zz2[strata], yy2[strata], xx2[strata]] = CLIFF[4]
    speckle(v, DRY, 0.12, seed + 2, top_only=True)
    return v


def skull(v: VoxelVolume, x: float, y: float, z: float, r: float = 2.4) -> None:
    v.cyl_z(x, y, r, z, z + r * 1.6, BONE[0])
    v.box(x - r * 0.6, x + r * 0.6, y, y + r, z, z + r * 0.4, BONE[1])       # jaw
    for ex in (x - r * 0.45, x + r * 0.45):                                   # eye sockets on the front (+y)
        v.box(ex, ex, y + r - 0.2, y + r + 0.2, z + r * 0.8, z + r * 0.9, VOID)


def bone_pile(seed: int) -> VoxelVolume:
    v = VoxelVolume(28, 24, 12)
    rng = np.random.default_rng(seed)
    for _ in range(26):                                           # long bones in a heap, higher in the middle
        cx, cy = rng.uniform(5, 23), rng.uniform(5, 19)
        a = rng.uniform(0, math.tau)
        z = max(0.6, 6 - math.hypot(cx - 14, cy - 12) * 0.45 + rng.uniform(-1, 1))
        half = rng.uniform(3, 6)
        p0 = (cx - math.cos(a) * half, cy - math.sin(a) * half, z)
        p1 = (cx + math.cos(a) * half, cy + math.sin(a) * half, z + rng.uniform(-1, 1))
        v.tube(p0, p1, 0.6, BONE[1])
        v.box(p1[0] - 1, p1[0] + 1, p1[1] - 1, p1[1] + 1, p1[2] - 1, p1[2] + 1, BONE[0])
    for _ in range(3):
        skull(v, rng.uniform(8, 20), rng.uniform(8, 16), rng.uniform(4, 7))
    paint(v, v.occ & ~np.all(v.rgb == VOID, axis=-1), BONE_DARK[:3], seed, cell=2)
    return v


def skull_cairn(seed: int) -> VoxelVolume:
    """Skulls stacked into a cone round a stake."""
    v = VoxelVolume(24, 24, 30)
    v.box(11, 12, 11, 12, 0, 29, WOOD[2])
    rng = np.random.default_rng(seed)
    for ring, (rad, z, count) in enumerate([(8, 0, 9), (6, 5, 7), (4, 10, 5), (2, 15, 3), (0, 20, 1)]):
        for i in range(count):
            a = i / max(1, count) * math.tau + ring * 0.4
            skull(v, 11.5 + math.cos(a) * rad, 11.5 + math.sin(a) * rad, z + rng.uniform(0, 1), 2.6)
    v.box(10, 13, 10, 13, 26, 29, BONE[1])                        # a skull on the stake
    return v


def rib_arch(seed: int) -> VoxelVolume:
    """A giant's ribs rising out of the ground (2 art px per voxel): a spine along x and curved ribs over it."""
    w, l, h = 52, 30, 34
    v = VoxelVolume(w, l, h)
    for x in range(2, w - 2):
        v.cyl_x(l / 2, 2.0, 2.4, x, x, BONE[1])                    # the spine, half buried
    for i, x in enumerate(range(6, w - 6, 8)):
        top = h - 4 - abs(i - 2.5) * 3
        for side in (-1, 1):
            pts = []
            for k in range(9):
                t = k / 8
                pts.append((x + t * 3, l / 2 + side * math.sin(t * math.pi * 0.62) * (l / 2 - 2), 2 + math.sin(t * math.pi * 0.5) * top))
            for a, b in zip(pts, pts[1:]):
                v.tube(a, b, 1.3 - 0.4 * (b[2] / h), BONE[1])
    paint(v, v.occ, BONE_DARK, seed, cell=2)
    speckle(v, DRY, 0.06, seed + 1)
    return v


def thorn_bush(seed: int) -> VoxelVolume:
    v = VoxelVolume(24, 22, 16)
    rng = np.random.default_rng(seed)
    for _ in range(18):
        a, rise = rng.uniform(0, math.tau), rng.uniform(4, 14)
        reach = rng.uniform(4, 10)
        p1 = (12 + math.cos(a) * reach, 11 + math.sin(a) * reach, rise)
        v.tube((12, 11, 0), p1, 0.6, THORN[1])
        a2 = a + rng.choice([-0.9, 0.9])
        v.tube(p1, (p1[0] + math.cos(a2) * 3, p1[1] + math.sin(a2) * 3, p1[2] + 1.5), 0.5, THORN[1])
    paint(v, v.occ, THORN, seed, cell=2)
    pick = v.occ & (noise(v.occ.shape, seed + 2) < 0.12)
    paint(v, pick, DRY, seed + 3, cell=1)
    return v


def burnt_beam(seed: int) -> VoxelVolume:
    """Fallen roof timbers, charred, with ember cracks still glowing."""
    v = VoxelVolume(44, 30, 12)
    v.tube((2, 6, 2), (41, 22, 3), 2.2, CHAR[1])
    v.tube((6, 26, 2), (36, 4, 7), 1.8, CHAR[1])
    v.tube((20, 2, 2), (24, 28, 2), 1.6, CHAR[1])
    paint(v, v.occ, CHAR, seed, cell=2)
    cracks = v.occ & (noise(v.occ.shape, seed + 1, 2) < 0.07)
    paint(v, cracks, EMBER, seed + 2, cell=1)
    return v


def bell_tower(seed: int) -> VoxelVolume:
    """The Ashen Abbey's ruined bell tower (2 art px per voxel): soot-black stone, open and broken at the top."""
    w, l, h = 30, 30, 64
    v = VoxelVolume(w, l, h)
    v.box(0, w - 1, 0, l - 1, 0, 3, SOOT_STONE[2])
    v.box(2, w - 3, 2, l - 3, 4, h - 1, SOOT_STONE[1])
    v.box(5, w - 6, 5, l - 6, 4, h - 1, (0, 0, 0), fill=False)    # hollow
    for z0 in (30, 46):                                           # lancet openings on every side
        for a, b in ((12, 17),):
            v.box(a, b, 0, l - 1, z0, z0 + 10, (0, 0, 0), fill=False)
            v.box(0, w - 1, a, b, z0, z0 + 10, (0, 0, 0), fill=False)
    v.box(11, 18, l - 6, l - 1, 4, 16, (0, 0, 0), fill=False)     # the door, front
    rng = np.random.default_rng(seed)
    for x in range(w):                                            # a jagged, collapsed top
        for y in range(l):
            cut = h - 1 - int(rng.integers(0, 4) + max(0, (x + y - 20)) * 0.55)
            v.box(x, x, y, y, cut, h - 1, (0, 0, 0), fill=False)
    paint(v, v.occ, SOOT_STONE, seed)
    zz, yy, xx = np.nonzero(v.occ)
    joint = (zz % 5 == 0)
    v.rgb[zz[joint], yy[joint], xx[joint]] = SOOT_STONE[3]
    soot = v.occ & (np.arange(h)[:, None, None] > h * 0.55) & (noise(v.occ.shape, seed + 3, 2) < 0.5)
    paint(v, soot, CHAR, seed + 4)
    return v


def standing_stone(height: int, seed: int) -> VoxelVolume:
    """A leaning menhir with lichen and a cap of snow (Frostfell Barrows)."""
    v = VoxelVolume(16, 12, height)
    rng = np.random.default_rng(seed)
    lean = rng.uniform(-0.08, 0.08)
    for z in range(height):
        k = z / height
        hw, hl = 6.2 - 2.4 * k ** 1.5, 4.2 - 1.6 * k
        cx = 7.5 + lean * z
        v.box(cx - hw, cx + hw, 5.5 - hl, 5.5 + hl, z, z, STONE[1])
    paint(v, v.occ, STONE, seed)
    speckle(v, LICHEN, 0.18, seed + 1)
    speckle(v, SNOW, 0.85, seed + 2, top_only=True)
    return v


def barrow_mound(seed: int) -> VoxelVolume:
    """A grassy barrow under snow (2 art px per voxel), a stone doorway in its front (+y)."""
    w, l, h = 54, 44, 22
    v = VoxelVolume(w, l, h)
    zz, yy, xx = np.mgrid[0:h, 0:l, 0:w]
    d = ((xx - w / 2) / (w / 2 - 1)) ** 2 + ((yy - l / 2) / (l / 2 - 1)) ** 2 + (zz / (h - 1)) ** 2
    v.occ = d <= 1.0
    paint(v, v.occ, LEAF, seed)
    up_open = np.ones_like(v.occ)
    up_open[:-1] = ~v.occ[1:]
    snow = v.occ & up_open & (noise(v.occ.shape, seed + 1, 2) < 0.8)
    paint(v, snow, SNOW, seed + 2, cell=2)
    cx = w / 2
    v.box(cx - 7, cx + 7, l - 9, l - 1, 0, 13, STONE[1])            # doorway stones
    v.box(cx - 4, cx + 4, l - 9, l - 1, 0, 9, VOID)                 # dark entrance
    v.box(cx - 8, cx + 8, l - 9, l - 1, 13, 15, STONE[0])           # lintel
    door = v.occ & (yy >= l - 9) & (np.abs(xx - cx) <= 8) & ~np.all(v.rgb == VOID, axis=-1)
    paint(v, door, STONE, seed + 3)
    return v


STAGE_MODELS = {
    # The lobby
    "StageGate": (lambda: stage_gate(201), 2),
    "LampPost": (lambda: lamp_post(202), 1),
    "StoneBench": (lambda: stone_bench(203), 1),
    "FireRing": (lambda: fire_ring(204), 1),
    # Drowned Chapel
    "ChapelArch": (lambda: chapel_arch(211), 2),
    "FallenBell": (lambda: fallen_bell(212), 1),
    "Pew": (lambda: pew(213), 1),
    "Willow": (lambda: willow(214), 2),
    "BogRock": (lambda: rock(22, 18, 10, 215, BOG_STONE[1:], ALGAE, 0.45), 1),
    # Ossuary Hills
    "CliffRock1": (lambda: cliff_rock(48, 34, 42, 221), 2),
    "CliffRock2": (lambda: cliff_rock(38, 30, 32, 222), 2),
    "BonePile": (lambda: bone_pile(223), 1),
    "SkullCairn": (lambda: skull_cairn(224), 1),
    "RibArch": (lambda: rib_arch(225), 2),
    "ThornBush": (lambda: thorn_bush(226), 1),
    # Ashen Abbey
    "CharredTree1": (lambda: dead_tree(36, 231, [(0.45, 30, 8, 5), (0.62, 170, 7, 6), (0.75, 280, 6, 4)], CHAR, EMBER, 0.04), 2),
    "CharredTree2": (lambda: dead_tree(28, 232, [(0.5, 210, 9, 3), (0.68, 340, 7, 5)], CHAR, EMBER, 0.04), 2),
    "BurntBeam": (lambda: burnt_beam(233), 1),
    "AbbeyWall": (lambda: wall_ruin(2, 234, SOOT_STONE, CHAR, CHAR, 0.18), 1),
    "BellTower": (lambda: bell_tower(235), 2),
    "AshRock": (lambda: rock(22, 18, 11, 236, ASH, CHAR, 0.25), 1),
    # Frostfell Barrows
    "SnowPine1": (lambda: pine(44, 11, 5, 241, FROST_PINE, SNOW), 2),
    "SnowPine2": (lambda: pine(36, 9.5, 4, 242, FROST_PINE, SNOW), 2),
    "StandingStone1": (lambda: standing_stone(38, 243), 1),
    "StandingStone2": (lambda: standing_stone(28, 244), 1),
    "BarrowMound": (lambda: barrow_mound(245), 2),
    "IceRock": (lambda: rock(22, 18, 12, 246, ICE[1:], SNOW, 0.7), 1),
}
MODELS.update(STAGE_MODELS)


# ---------------------------------------------------------------- characters (1 art px per voxel), 0.0.4 full 3D
#
# A character is a rig: one voxel model per body part, plus a .rig.json that puts each part on a joint and moves it with
# simple waves (Unity: VoxelRigLibrary, RigPose). Rig lengths are voxels in Unity's axes: x right, y up, z AWAY from
# the camera, so a rig's front faces -z (a model's +y front in the canvas becomes -z in Unity).

HOOD = ramp("#ff7a5c", "#d9453f", "#a02a3a", "#68192e")       # tools/pixelart/lib/hero.mjs
SLEEVE = ramp("#e8584a", "#b8333a", "#842234", "#55152a")
VEST = ramp("#f4cf8a", "#c99552", "#8f5f34", "#5a3a22")
LEGS = ramp("#7f8bb0", "#56628a", "#3c4466", "#282d47")
BOOTS = ramp("#9a6a44", "#6e4830", "#4a301f", "#2e1d13")
SKIN = ramp("#ffd9b8", "#e8a884", "#b8765c", "#7a4a3c")
CLOAK = ramp("#e0574a", "#a8303c", "#7a2034", "#541629")
GOLD = hexc("#ffd84a")
GLOW_GOLD = hexc("#e09a1c")                                    # glowing colours are deeper: the glow brightens them past white
ARC = hexc("#2f9cf0")                                          # the arc bolt's blue, glowing
INK = hexc("#120c16")


def hero_leg(seed: int) -> VoxelVolume:
    """A trouser leg and a boot whose toe points forward."""
    v = VoxelVolume(5, 7, 13)
    v.box(0, 4, 0, 6, 0, 1, BOOTS[1])                              # sole and toe
    v.box(0, 4, 0, 4, 2, 4, BOOTS[1])                              # boot shaft
    v.box(0, 4, 0, 4, 5, 12, LEGS[1])
    paint(v, v.occ & (np.arange(13)[:, None, None] >= 5), LEGS, seed)
    paint(v, v.occ & (np.arange(13)[:, None, None] < 5), BOOTS, seed + 1)
    return v


def hero_arm(seed: int) -> VoxelVolume:
    """A red sleeve with a darker cuff, the bare hand below."""
    v = VoxelVolume(4, 4, 12)
    v.box(0, 3, 0, 3, 0, 2, SKIN[1])
    v.box(0, 3, 0, 3, 3, 3, SLEEVE[2])
    v.box(0, 3, 0, 3, 4, 11, SLEEVE[1])
    paint(v, v.occ & (np.arange(12)[:, None, None] >= 4), SLEEVE[1:3], seed)
    return v


def hero_body(seed: int) -> VoxelVolume:
    """Tunic, a tan vest down the front, a belt with a gold buckle, a hooded mantle on the shoulders, a glowing amulet."""
    v = VoxelVolume(14, 9, 14)
    v.box(1, 12, 0, 7, 0, 13, SLEEVE[1])
    paint(v, v.occ.copy(), SLEEVE[1:], seed)
    v.box(4, 9, 8, 8, 2, 11, VEST[1])                              # vest panel on the front
    v.box(5, 8, 8, 8, 2, 11, VEST[0])
    v.box(1, 12, 0, 8, 0, 1, BOOTS[2])                             # belt
    v.box(6, 7, 8, 8, 0, 1, GOLD)                                  # buckle
    v.box(0, 13, 1, 7, 11, 13, HOOD[2])                            # mantle
    v.box(1, 12, 2, 8, 12, 13, HOOD[2])
    for x in (0, 13):
        for y in (1, 7):
            v.clear(x, y, 13)
    v.box(6, 7, 8, 8, 9, 10, GLOW_GOLD, emissive=True)             # the amulet
    return v


def hero_head(seed: int) -> VoxelVolume:
    """A deep red hood with a pointed back, the face set inside it."""
    v = VoxelVolume(14, 14, 13)
    cx, cy, cz = 6.5, 6.0, 6.0
    for z in range(13):
        for y in range(14):
            for x in range(14):
                if ((x - cx) / 6.6) ** 2 + ((y - cy) / 6.4) ** 2 + ((z - cz) / 6.4) ** 2 <= 1.0:
                    v.set(x, y, z, HOOD[1])
    v.box(5, 8, 0, 1, 4, 9, HOOD[2])                               # the hood's point, down the back
    paint(v, v.occ.copy(), HOOD[1:3], seed, bias=-0.2, cell=4)
    v.box(3, 10, 10, 13, 1, 9, (0, 0, 0), fill=False)              # the opening
    v.box(3, 10, 10, 10, 1, 9, HOOD[3])                            # shadow inside the rim
    v.box(4, 9, 10, 10, 1, 7, SKIN[1])                             # the face, set back
    v.box(4, 9, 10, 10, 1, 1, SKIN[2])                             # chin shade
    v.set(5, 10, 5, INK)
    v.set(8, 10, 5, INK)                                           # eyes
    return v


def hero_cape(seed: int) -> VoxelVolume:
    """The cloak hanging down the back, ragged at the hem."""
    v = VoxelVolume(14, 2, 17)
    v.box(0, 13, 0, 1, 0, 16, CLOAK[1])
    rng = np.random.default_rng(seed)
    for x in range(14):
        for z in range(int(rng.integers(0, 3))):
            v.clear(x, 0, z)
            v.clear(x, 1, z)
    paint(v, v.occ.copy(), CLOAK[1:], seed, bias=0.1)
    return v


def hero_staff(seed: int) -> VoxelVolume:
    """A wooden staff with a glowing blue crystal: the arc bolts come from it."""
    v = VoxelVolume(5, 5, 30)
    v.box(2, 2, 2, 2, 0, 23, BOOTS[1])
    v.box(1, 3, 1, 3, 22, 23, BOOTS[2])                            # the crown's ring
    v.box(1, 3, 1, 3, 24, 27, ARC, emissive=True)                  # the crystal
    v.box(2, 2, 2, 2, 28, 29, ARC, emissive=True)
    v.set(0, 2, 24, BOOTS[2]); v.set(4, 2, 24, BOOTS[2]); v.set(2, 0, 24, BOOTS[2]); v.set(2, 4, 24, BOOTS[2])
    return v


CHARACTER_MODELS = {
    "Hero_Body": (lambda: hero_body(301), 1),
    "Hero_Head": (lambda: hero_head(302), 1),
    "Hero_Arm": (lambda: hero_arm(303), 1),
    "Hero_Leg": (lambda: hero_leg(304), 1),
    "Hero_Cape": (lambda: hero_cape(305), 1),
    "Hero_Staff": (lambda: hero_staff(306), 1),
}
MODELS.update(CHARACTER_MODELS)


def wave(channel: str, amplitude: float, frequency: float = 0.0, phase: float = 0.0, gate: str = "Always", rectify: bool = False) -> dict:
    """One motion on a rig part (Unity: RigMotion). Frequency 0 with phase 0.25 holds the amplitude: a steady lean."""
    return {"channel": channel, "amplitude": amplitude, "frequency": frequency, "phase": phase, "gate": gate, "rectify": rectify}


def held(channel: str, amplitude: float, gate: str = "Always") -> dict:
    return wave(channel, amplitude, 0.0, 0.25, gate)


def part(name: str, model: str, parent: int, joint, offset=(0, 0, 0), motions=()) -> dict:
    return {"name": name, "model": model, "parent": parent, "joint": list(joint), "offset": list(offset), "motions": list(motions)}


STRIDE = 1.5  # the hero's strides per second at full run

RIGS = {
    # Feet at 0; hips 13 voxels up. Legs swing in opposite phase, arms against them; the body bobs twice a stride and
    # leans into the run; the cape blows back and flutters; standing, the hero breathes and looks about.
    "Hero": {"height": 40, "parts": [
        part("Body", "Hero_Body", -1, (0, 13, 0), motions=[
            wave("Lift", 1.0, STRIDE, 0.0, "Moving", rectify=True), held("Pitch", -7, "Moving"),
            wave("Roll", 2.0, STRIDE, 0.0, "Moving"), wave("Squash", 0.025, 0.5, 0.0, "Idle")]),
        part("LegL", "Hero_Leg", 0, (-3, 0, 0), (0, -13, 0), [wave("Pitch", 34, STRIDE, 0.0, "Moving")]),
        part("LegR", "Hero_Leg", 0, (3, 0, 0), (0, -13, 0), [wave("Pitch", 34, STRIDE, 0.5, "Moving")]),
        part("ArmL", "Hero_Arm", 0, (-8, 12, 0), (0, -12, 0), [
            wave("Pitch", 30, STRIDE, 0.5, "Moving"), wave("Pitch", 3, 0.5, 0.0, "Idle")]),
        part("ArmR", "Hero_Arm", 0, (8, 12, 0), (0, -12, 0), [
            wave("Pitch", 20, STRIDE, 0.0, "Moving"), wave("Pitch", 3, 0.5, 0.5, "Idle")]),
        part("Head", "Hero_Head", 0, (0, 13, 0.5), motions=[
            wave("Yaw", 8, 0.2, 0.0, "Idle"), wave("Pitch", 3, STRIDE * 2, 0.25, "Moving")]),
        part("Cape", "Hero_Cape", 0, (0, 13, 5), (0, -16, 0), [
            held("Pitch", -22, "Moving"), wave("Pitch", 6, 3.0, 0.0, "Moving"), wave("Pitch", 2, 0.5, 0.0, "Idle")]),
        part("Staff", "Hero_Staff", 4, (0, -10.5, -2.5), (0, -9, 0)),
    ]},
}


# ---------------------------------------------------------------- monsters (1 art px per voxel), 0.0.4 full 3D
#
# The four monsters at the size of their old sprites (the game scales them by EnemyDefinition.spriteScale), in every
# stage's colours. Ramps are tools/pixelart/lib/palette.mjs's (SLIME, BAT, IRIS, SPIRIT_FLAME and STAGE_ENEMIES), dark
# to light as written there. Monsters always face the hero and never stand still, so every motion is gated Always.

MONSTER_PALETTES = {
    "": {   # the graveyard forest
        "slime": ["#06141a", "#0b2f33", "#125a55", "#1f8f7a", "#3cc79a", "#9cf0c4", "#eafff4"],
        "bat": ["#0c0912", "#1d1530", "#33244d", "#4f3a6e", "#735a94", "#a088bc", "#d8c8ec"],
        "iris": ["#120a1e", "#3b1f5a", "#7c48a6", "#b98ae0", "#f0dcff"],
        "flame": ["#061418", "#0b2a33", "#114a55", "#1a6f78", "#2a9a9c", "#56c9c0", "#a6f2e2", "#e8fffa", "#ffffff"],
    },
    "_Drowned": {
        "slime": ["#060e0c", "#0c1f1a", "#14362b", "#22543c", "#3a7a4e", "#7ab874", "#d8f0b0"],
        "bat": ["#070c10", "#10202a", "#1a3440", "#28505c", "#3c707a", "#6c9ea4", "#c0dcdc"],
        "iris": ["#0a1a14", "#1a4a38", "#2e8a64", "#7ad0a0", "#d8fff0"],
        "flame": ["#0c1406", "#1c2a0a", "#34440e", "#566618", "#7c8a26", "#a8b23a", "#d2d868", "#f0f4b0", "#ffffff"],
    },
    "_Ossuary": {
        "slime": ["#140e06", "#2a1e0c", "#4a3414", "#6e4e20", "#9a7234", "#c8a464", "#f0e0b0"],
        "bat": ["#0e0a08", "#201812", "#38291e", "#54402e", "#735a42", "#9c8466", "#d4c2a4"],
        "iris": ["#1a0e04", "#4a2a0a", "#8a5a14", "#d4a040", "#fff0c0"],
        "flame": ["#100c14", "#241c2c", "#3c3048", "#5a4c66", "#7e7088", "#a89cae", "#d4cac8", "#f2eada", "#ffffff"],
    },
    "_Ashen": {
        "slime": ["#140404", "#300a06", "#561608", "#86280c", "#c04a14", "#f08a30", "#ffd890"],
        "bat": ["#08070a", "#16131a", "#262028", "#3a2e34", "#5a3a34", "#8a4a32", "#e08048"],
        "iris": ["#1a0604", "#5a1608", "#b0401a", "#ff9a40", "#fff0c0"],
        "flame": ["#140404", "#360a04", "#601404", "#902404", "#c03c0c", "#e8641c", "#ffa040", "#ffe090", "#ffffff"],
    },
    "_Frost": {
        "slime": ["#04060e", "#0a1024", "#121c3e", "#1c2c5c", "#2e4884", "#5a86c0", "#b8e4ff"],
        "bat": ["#05060c", "#0c0f1c", "#161a2e", "#222842", "#343c5c", "#56648a", "#9aaed0"],
        "iris": ["#0a1020", "#1a3060", "#3a6aa8", "#8ac4f0", "#eaf8ff"],
        "flame": ["#040a14", "#0a1a30", "#12305a", "#1e4c84", "#3270b0", "#56a0d8", "#94d0f4", "#d8f4ff", "#ffffff"],
    },
}
BAT_FLESH = ramp("#e86a8a", "#c8466a", "#962e52", "#621c3a")       # the bat's body stays rose in every stage
EYE_RED = hexc("#d81c2c")
SCLERA = ramp("#fff4ec", "#f2dcd2", "#dcbcb4", "#b8948e")
VEIN = ramp("#d0404a", "#a42a3c")
STALK = ramp("#d0566a", "#a8384e", "#7a2438", "#521628")
SKULL_BONE = ramp("#efe6cc", "#d4c8a4", "#a89c7c", "#7a7058")


def ellipsoid(v: VoxelVolume, cx: float, cy: float, cz: float, rx: float, ry: float, rz: float, colour) -> np.ndarray:
    """Fills an ellipsoid and returns its mask."""
    zz, yy, xx = np.mgrid[0:v.H, 0:v.L, 0:v.W]
    mask = ((xx + 0.5 - cx) / rx) ** 2 + ((yy + 0.5 - cy) / ry) ** 2 + ((zz + 0.5 - cz) / rz) ** 2 <= 1.0
    v.occ |= mask
    v.rgb[mask] = colour
    return mask


def slime_body(pal: list[str], seed: int) -> VoxelVolume:
    """A wobbling dome: dark at the base, a glossy highlight on top, two eyes and a small mouth on the front."""
    c = [hexc(h) for h in pal]
    v = VoxelVolume(32, 28, 16)
    zz, yy, xx = np.mgrid[0:v.H, 0:v.L, 0:v.W]
    # A low dome that bulges out at the bottom, like a drop sitting on the ground.
    r = np.sqrt(((xx + 0.5 - 16) / 16) ** 2 + ((yy + 0.5 - 14) / 14) ** 2)
    top = 15.5 * np.clip(1.0 - r ** 2.2, 0, 1) ** 0.6
    v.occ = (zz + 0.5 <= top) & (r <= 1.0)
    t = (zz / 15.0) * 0.75 + noise(v.occ.shape, seed, 3) * 0.25
    idx = np.clip((t * 4).astype(int), 0, 3) + 2                        # pal[2] at the base .. pal[5] on top
    v.rgb[v.occ] = np.array(c, np.uint8)[idx[v.occ]]
    base = v.occ & (zz <= 1)
    v.rgb[base] = c[2]
    hl = v.occ & (((xx - 10) / 4.0) ** 2 + ((yy - 18) / 3.5) ** 2 + ((zz - 14) / 2.5) ** 2 <= 1.0)
    v.rgb[hl] = c[6]
    # Face on the front (+y): the first occupied voxel along y at each x, z.
    front = np.argmax(v.occ[:, ::-1, :], axis=1)                       # [z, x]: steps in from the front
    def on_front(x: int, z: int, col) -> None:
        y = v.L - 1 - front[z, x]
        v.rgb[z, y, x] = col
    for x in (11, 12, 13, 18, 19, 20):
        for z in (7, 8, 9, 10):
            if not (x in (11, 20) and z in (7, 10)):
                on_front(x, z, c[0])
    for x in (14, 15, 16, 17):
        on_front(x, 5, c[1])
    on_front(12, 10, c[6]); on_front(19, 10, c[6])                     # a glint in each eye
    return v


def bat_body(seed: int) -> VoxelVolume:
    """A furry rose body with pointed ears, red eyes and two little fangs."""
    v = VoxelVolume(10, 9, 13)
    ellipsoid(v, 5, 4.5, 5.5, 4.8, 4.3, 5.4, BAT_FLESH[1])
    paint(v, v.occ.copy(), BAT_FLESH[:3], seed, bias=-0.1, cell=2)
    for x in (1, 2, 7, 8):                                           # ears
        v.box(x, x, 3, 5, 10, 11, BAT_FLESH[2])
    v.box(1, 1, 4, 4, 12, 12, BAT_FLESH[3]); v.box(8, 8, 4, 4, 12, 12, BAT_FLESH[3])
    v.set(3, 8, 6, EYE_RED, emissive=True); v.set(6, 8, 6, EYE_RED, emissive=True)
    v.set(4, 8, 3, SCLERA[0]); v.set(5, 8, 3, SCLERA[0])               # fangs
    return v


def bat_wing(pal: list[str], seed: int, right: bool) -> VoxelVolume:
    """A membrane wing spread flat to the side (the game camera looks down on it), with a dark leading bone, two
    finger bones and a scalloped trailing edge. Built as the left wing (reaching to -x); the right one is its mirror."""
    c = [hexc(h) for h in pal]
    w, l = 18, 15
    v = VoxelVolume(w, l, 1)
    for x in range(w):
        reach = (w - 1 - x) / (w - 1)                                    # 0 at the shoulder, 1 at the tip
        front = l - 1 - int(reach * 5)                                   # the leading edge sweeps back to the tip
        back = int(reach * 10 + 3.0 * abs(math.sin(reach * math.pi * 3.0)))  # scallops between the fingers
        for y in range(min(back, front), front + 1):
            v.set(x, y, 0, c[4])
    paint(v, v.occ.copy(), [c[5], c[4], c[4], c[3]], seed, cell=2)
    for x in range(w):                                                   # the leading bone
        ys = np.nonzero(v.occ[0, :, x])[0]
        if len(ys):
            v.rgb[0, ys.max(), x] = c[2]
    for (ex, ey) in ((10, 1), (3, 6)):                                   # finger bones fanning from the shoulder
        for s_ in range(24):
            t = s_ / 23
            x, y = round((w - 1) * (1 - t) + ex * t), round((l - 2) * (1 - t) + ey * t)
            if v.occ[0, y, x]:
                v.rgb[0, y, x] = c[2]
    if right:
        v.occ = v.occ[:, :, ::-1].copy(); v.rgb = v.rgb[:, :, ::-1].copy(); v.emi = v.emi[:, :, ::-1].copy()
    return v


def eye_ball(pal: list[str], seed: int) -> VoxelVolume:
    """A bloodshot eyeball, its glowing iris on the front, a red rim round the back."""
    c = [hexc(h) for h in pal]
    n, R = 21, 10.4
    v = VoxelVolume(n, n, n)
    ball = ellipsoid(v, n / 2, n / 2, n / 2, R, R, R, SCLERA[0])
    zz, yy, xx = np.mgrid[0:v.H, 0:v.L, 0:v.W]
    paint(v, ball, SCLERA[:3], seed, bias=-0.25, cell=4)
    back = ball & (yy <= 1)
    v.rgb[back] = STALK[1]
    rng = np.random.default_rng(seed)
    for _ in range(9):                                                 # veins crawling round from the back
        ang = rng.uniform(0, 2 * math.pi)
        for s in range(12):
            a = ang + math.sin(s * 0.7 + ang) * 0.25
            y = 2 + s
            rr = (R - 0.2) * math.sqrt(max(0.0, 1 - ((y + 0.5 - n / 2) / R) ** 2))
            x, z = n / 2 + math.cos(a) * rr, n / 2 + math.sin(a) * rr
            xi, yi, zi = int(x), int(y), int(z)
            if 0 <= xi < n and 0 <= zi < n and v.occ[zi, yi, xi]:
                v.rgb[zi, yi, xi] = VEIN[s % 2]
    # The iris: rings on the front cap, outer ring dark, inner glowing, a black pupil and a white glint.
    d = np.sqrt((xx + 0.5 - n / 2) ** 2 + (zz + 0.5 - n / 2) ** 2)
    cap = ball & (yy >= n - 5)
    v.rgb[cap & (d <= 6.0)] = c[1]
    v.rgb[cap & (d <= 5.0)] = c[2]
    glow = cap & (d <= 3.9)
    v.rgb[glow] = c[2]
    v.emi[glow] = True
    v.rgb[cap & (d <= 1.9)] = c[0]
    v.emi[cap & (d <= 1.9)] = False
    for y in (n - 2, n - 1):
        v.set(8, y, 13, SCLERA[0])
    v.emi[13, n - 2:n, 8] = False
    return v


def eye_stalk(seed: int) -> VoxelVolume:
    """The fleshy tail hanging under the eyeball, thinning to a point with a little curl."""
    v = VoxelVolume(9, 9, 16)
    for z in range(16):
        t = 1 - z / 15                                                 # 1 at the bottom tip, 0 at the eyeball
        r = 1.2 + (1 - t) * 1.6
        x = 4.5 + math.sin(t * 2.2) * 2.0
        y = 4.5 + math.sin(t * 1.4) * 1.0
        for yy in range(9):
            for xx in range(9):
                if (xx + 0.5 - x) ** 2 + (yy + 0.5 - y) ** 2 <= r * r:
                    v.set(xx, yy, z, STALK[1])
    paint(v, v.occ.copy(), STALK[:3], seed, cell=2)
    return v


def skull_head(pal: list[str], seed: int) -> VoxelVolume:
    """The boss's skull: a cracked cranium, sockets lit by the flame's colour, a nose hole and the upper teeth.
    Its lower front is open for the jaw (a part of its own)."""
    c = [hexc(h) for h in pal]
    v = VoxelVolume(22, 20, 22)
    zz, yy, xx = np.mgrid[0:v.H, 0:v.L, 0:v.W]
    ellipsoid(v, 11, 9.5, 13.5, 10.6, 9.6, 8.6, SKULL_BONE[1])        # cranium
    v.box(5, 16, 10, 18, 4, 9, SKULL_BONE[1])                          # cheekbones and upper jaw
    v.box(6, 15, 12, 18, 3, 3, SKULL_BONE[1])
    paint(v, v.occ.copy(), SKULL_BONE[:3], seed, bias=-0.2, cell=3)
    for (x0, x1) in ((5, 9), (12, 16)):                                # eye sockets
        v.box(x0, x1, 16, 19, 9, 12, SKULL_BONE[3])
        v.box(x0 + 1, x1 - 1, 17, 19, 10, 11, (0, 0, 0), fill=False)
        v.box(x0 + 1, x1 - 1, 16, 16, 10, 11, VOID)
        v.box(x0 + 2, x1 - 2, 16, 16, 10, 11, c[5], emissive=True)     # the glow deep in the socket
    v.box(10, 11, 18, 18, 7, 8, VOID)                                  # the nose
    v.box(10, 11, 17, 17, 7, 8, VOID)
    for x in range(6, 16):                                             # upper teeth
        v.set(x, 18, 4, SKULL_BONE[0] if x % 2 else SKULL_BONE[2])
        v.set(x, 18, 3, SKULL_BONE[0] if x % 2 else SKULL_BONE[2])
    crack = v.occ & (np.abs(xx - (16 - (zz - 14) * 0.6)) < 0.6) & (zz >= 14) & (zz <= 21) & (yy >= 12)   # a crack on the brow
    v.rgb[crack] = SKULL_BONE[3]
    return v


def skull_jaw(seed: int) -> VoxelVolume:
    """The lower jaw with its row of teeth: it chatters."""
    v = VoxelVolume(12, 10, 4)
    v.box(0, 11, 0, 9, 0, 1, SKULL_BONE[1])
    v.box(0, 1, 0, 9, 2, 3, SKULL_BONE[1]); v.box(10, 11, 0, 9, 2, 3, SKULL_BONE[1])
    v.box(1, 10, 8, 9, 0, 1, SKULL_BONE[1])
    paint(v, v.occ.copy(), SKULL_BONE[:3], seed, cell=2)
    for x in range(2, 10):
        v.set(x, 9, 2, SKULL_BONE[0] if x % 2 else SKULL_BONE[2])
    return v


def skull_flame(pal: list[str], seed: int, tongue: bool) -> VoxelVolume:
    """The ghost flame on the skull: a tall teardrop of fire, brightest at its heart, its tips licking upward.
    tongue: a smaller lick that flickers out of the flame's top on its own beat."""
    c = [hexc(h) for h in pal]
    w, l, h = (9, 9, 13) if tongue else (19, 17, 27)
    v = VoxelVolume(w, l, h)
    rng = np.random.default_rng(seed)
    cx, cy = w / 2, l / 2
    tongues = [(rng.uniform(0, 2 * math.pi), rng.uniform(0.15, 0.32), rng.uniform(0.6, 1.0), rng.uniform(-0.15, 0.15))
               for _ in range(3 if tongue else 7)]
    for z in range(h):
        t = z / (h - 1)
        body = (0.48 * math.sin(math.pi * min(1.0, t * 0.9 + 0.12)) ** 0.8) * (1 - t) ** 0.35   # a fat bulb, then a point
        for y in range(l):
            for x in range(w):
                dx, dy = (x + 0.5 - cx) / w, (y + 0.5 - cy) / l
                d = math.hypot(dx, dy)
                inside = d <= body
                for (ang, off, top, lean) in tongues:           # tongues: thin licks that rise past the body, leaning
                    if t <= top:
                        k = t / top
                        tx = math.cos(ang) * off * (1 - k * 0.4) + lean * k * k
                        ty = math.sin(ang) * off * (1 - k * 0.4)
                        if math.hypot(dx - tx, dy - ty) <= 0.13 * (1 - k) ** 0.8 + 0.015:
                            inside = True
                if inside:
                    heat = 1.1 - t * 0.9 - d * 0.8 + rng.uniform(-0.12, 0.12)
                    i = int(np.clip(3.5 + heat * 3.5, 4, 7))
                    v.set(x, y, z, c[i], emissive=True)
    return v


def monster_models() -> dict:
    out = {"Bat_Body": (lambda: bat_body(401), 1), "Eyeball_Stalk": (lambda: eye_stalk(402), 1),
           "FlameSkull_Jaw": (lambda: skull_jaw(403), 1)}
    for sfx, p in MONSTER_PALETTES.items():
        out[f"Slime_Body{sfx}"] = (lambda p=p: slime_body(p["slime"], 411), 1)
        out[f"Bat_WingL{sfx}"] = (lambda p=p: bat_wing(p["bat"], 412, False), 1)
        out[f"Bat_WingR{sfx}"] = (lambda p=p: bat_wing(p["bat"], 412, True), 1)
        out[f"Eyeball_Eye{sfx}"] = (lambda p=p: eye_ball(p["iris"], 413), 1)
        out[f"FlameSkull_Head{sfx}"] = (lambda p=p: skull_head(p["flame"], 414), 1)
        out[f"FlameSkull_Flame{sfx}"] = (lambda p=p: skull_flame(p["flame"], 415, False), 1)
        out[f"FlameSkull_Tongue{sfx}"] = (lambda p=p: skull_flame(p["flame"], 416, True), 1)
    return out


MONSTER_MODELS = monster_models()
MODELS.update(MONSTER_MODELS)


def monster_rigs(sfx: str) -> dict:
    """The four monsters' rigs in one stage's colours (sfx "" is the graveyard)."""
    hop = 0.9                                                          # slime hops per half second (|sin| doubles it)
    flap = 5.0                                                         # bat wingbeats per second
    return {
        # Hops along, stretching tall in the air and flattening as it lands.
        f"Slime{sfx}": {"height": 22, "parts": [
            part("Body", f"Slime_Body{sfx}", -1, (0, 0, 0), motions=[
                wave("Lift", 3.0, hop, 0.0, rectify=True), wave("Squash", 0.14, hop * 2, 0.75),
                wave("Roll", 3.0, hop, 0.0)]),
        ]},
        # Hovers at the hero's chest, bobbing with each wingbeat; the wings flap through a raised V.
        f"Bat{sfx}": {"height": 34, "parts": [
            part("Body", "Bat_Body", -1, (0, 14, 0), motions=[
                wave("Lift", 1.5, flap, 0.25), wave("Pitch", -6, 0.0, 0.25), wave("Roll", 5, 0.7)]),
            part("WingL", f"Bat_WingL{sfx}", 0, (-3, 8, 0.5), (-9, -0.5, 0), [
                held("Roll", -12), wave("Roll", -30, flap, 0.0)]),
            part("WingR", f"Bat_WingR{sfx}", 0, (3, 8, 0.5), (9, -0.5, 0), [
                held("Roll", 12), wave("Roll", 30, flap, 0.0)]),
        ]},
        # Floats high, bobbing and rolling a little; the stalk under it sways like a tail.
        f"Eyeball{sfx}": {"height": 40, "parts": [
            part("Eye", f"Eyeball_Eye{sfx}", -1, (0, 18, 0), motions=[
                held("Pitch", -24), wave("Lift", 2.0, 0.7), wave("Roll", 5, 0.45), wave("Pitch", 4, 0.6, 0.3)]),
            part("Stalk", "Eyeball_Stalk", 0, (0, 1, 1), (0, -15, 0), [
                held("Pitch", 24), wave("Pitch", 14, 1.1), wave("Roll", 10, 0.8, 0.2)]),
        ]},
        # The boss: a skull hovering under a towering ghost flame, its jaw chattering.
        f"FlameSkull{sfx}": {"height": 56, "parts": [
            part("Head", f"FlameSkull_Head{sfx}", -1, (0, 10, 0), motions=[
                wave("Lift", 2.0, 0.6), wave("Pitch", 4, 0.5, 0.2), wave("Roll", 3, 0.35)]),
            part("Jaw", "FlameSkull_Jaw", 0, (0, 4, 1), (0, -4, -5), [wave("Pitch", -12, 2.5, 0.0, rectify=True)]),
            part("Flame", f"FlameSkull_Flame{sfx}", 0, (0, 16, 1.5), motions=[
                wave("Squash", 0.08, 4.0), wave("Pulse", 0.04, 6.5, 0.3), wave("Roll", 4, 2.2), wave("Pitch", 3, 1.7, 0.4)]),
            part("Tongue", f"FlameSkull_Tongue{sfx}", 2, (1.5, 17, 0.5), motions=[
                wave("Roll", 12, 3.1), wave("Squash", 0.2, 5.0, 0.5), wave("Pitch", 8, 2.3)]),
        ]},
    }


for _sfx in MONSTER_PALETTES:
    RIGS.update(monster_rigs(_sfx))


# ---------------------------------------------------------------- 0.0.4 Phase C: the world's small things
#
# Ground cover, lights and ground pieces, 1 art px per voxel (the plaza 2). LOOKS says how each one moves in the game and
# whether it casts a shadow (Unity: VoxelModelLibrary picks the material): "sway" bends a model by its height (grass,
# flowers, reeds), "flicker" licks its glowing voxels by their weight (see flame()), "drift" floats it on a slow loop.
# Ground cover, ground pieces and lights cast no shadow: thousands of small pieces, or glowing ones.

# Blades, dark root to light tip (tools/pixelart/lib/palette.mjs BLADE and STAGE_BLADES, plus a lit tip).
BLADES = {
    "": ["#2a4f40", "#36634c", "#4a7a58", "#62966a"],
    "_Drowned": ["#2a4a36", "#355a42", "#44704e", "#5a8a60"],
    "_Ossuary": ["#4a462e", "#6a6440", "#8a8456", "#a8a070"],
    "_Ashen": ["#332e31", "#463f42", "#5a5256", "#706668"],
    "_Frost": ["#7a8aa2", "#a6b6cc", "#d8e2f4", "#f4f8ff"],
}
STEM = ramp("#2a4f40", "#36634c", "#4a7a58")
REED = ramp("#4a6a3e", "#5a7a4a", "#6f9a5a", "#86b06a")
CATTAIL = ramp("#7a5636", "#5e4028", "#45301e")
SPORE = ramp("#bafff0", "#4fe0c8", "#1fa8a8", "#14707e")       # the glowing mushrooms and the wisps (palette.mjs)
FIREFLY = hexc("#b8e050")
FIRE = ramp("#ffd27a", "#ffb050", "#ff8a30", "#e0602a", "#b83a1c")  # flame core to tip; deep, the glow brightens them
COALS = ramp("#ff7a30", "#d8501e", "#982a16")
WAX = ramp("#f2ead8", "#ddd2b8", "#b8ab90")
GEM = {"upper": ["#9af4e4", "#5ae4cc", "#74ecd8", "#46d0bc"], "lower": ["#2ab8b0", "#1fa0a4", "#26acac", "#168890"]}
LEAVES = ramp("#7a6040", "#6e5238", "#5e5a3a", "#5a4430", "#4a3a2c")
WATER = ramp("#2a3c58", "#22324a", "#1a2638")
WATER_GLINT = hexc("#5a7aa0")
MIRE = ramp("#2c4a48", "#24403e", "#1c3434")
MUD = ramp("#4a4049", "#3a3239", "#2f292f")
LILY_PINK = ramp("#f4b0d0", "#d07aa4")

LOOKS: dict[str, tuple[str, bool]] = {}  # name: (motion, casts a shadow); models not listed are still and cast one


def blades(v: VoxelVolume, cx: float, cy: float, count: int, h_min: int, h_max: int, spread: float, colours, seed: int,
           lean: float = 0.35) -> None:
    """A tuft of one-voxel blades from round (cx, cy), each leaning out and coloured from root to tip."""
    rng = np.random.default_rng(seed)
    pal = [hexc(c) if isinstance(c, str) else c for c in colours]
    for _ in range(count):
        a = rng.uniform(0, math.tau)
        r0 = rng.uniform(0, spread)
        x0, y0 = cx + math.cos(a) * r0, cy + math.sin(a) * r0
        h = int(rng.integers(h_min, h_max + 1))
        la = a + rng.uniform(-0.7, 0.7)
        reach = rng.uniform(0.5, 1.2) * lean * h * (0.5 + r0 / max(spread, 1e-3))
        for z in range(h):
            t = z / max(1, h - 1)
            bend = reach * t ** 1.6
            col = pal[min(len(pal) - 1, int(t * len(pal)))]
            v.set(x0 + math.cos(la) * bend, y0 + math.sin(la) * bend, z, col)


def grass_tuft(colours, seed: int, count: int = 13, h_min: int = 5, h_max: int = 12) -> VoxelVolume:
    v = VoxelVolume(20, 20, h_max + 1)
    blades(v, 10, 10, count, h_min, h_max, 4.5, colours, seed)
    return v


def flowers(petals: list[str], seed: int) -> VoxelVolume:
    """Three to five flowers on thin stems among a few leaves: a plus of light petals, a ring of deep ones under it."""
    rng = np.random.default_rng(seed)
    v = VoxelVolume(18, 18, 15)
    blades(v, 9, 9, 6, 3, 6, 4, STEM, seed + 1)
    light, deep = hexc(petals[0]), hexc(petals[1])
    for _ in range(int(rng.integers(3, 6))):
        x, y, h = 9 + rng.uniform(-5, 5), 9 + rng.uniform(-5, 5), int(rng.integers(7, 13))
        for z in range(h):
            v.set(x, y, z, STEM[min(2, z * 3 // h)])
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            v.set(x + dx, y + dy, h, light)
            v.set(x + dx, y + dy, h - 1, deep)
        v.set(x, y, h, hexc("#ffe28a"))                                # the eye
    return v


def reeds(seed: int) -> VoxelVolume:
    """Tall reeds, some with a brown cattail head (Drowned Chapel)."""
    rng = np.random.default_rng(seed)
    v = VoxelVolume(16, 16, 30)
    blades(v, 8, 8, 6, 8, 16, 4, REED, seed + 1, lean=0.45)
    for i in range(int(rng.integers(5, 8))):
        x, y, h = 8 + rng.uniform(-4, 4), 8 + rng.uniform(-4, 4), int(rng.integers(18, 29))
        lx, ly = rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12)
        for z in range(h):
            v.set(x + lx * z, y + ly * z, z, REED[min(3, z * 4 // h)])
        if i % 3 != 2:                                                  # most carry a head
            hx, hy = x + lx * (h - 4), y + ly * (h - 4)
            v.box(hx, hx + 1, hy, hy + 1, h - 7, h - 3, CATTAIL[1])
            v.box(hx + 1, hx + 1, hy, hy, h - 6, h - 4, CATTAIL[0])
    return v


def mushrooms(seed: int) -> VoxelVolume:
    """A ring of pale-stemmed mushrooms with glowing spirit-teal caps (the graveyard)."""
    rng = np.random.default_rng(seed)
    v = VoxelVolume(18, 18, 9)
    for _ in range(4):
        x, y = 9 + rng.uniform(-5, 5), 9 + rng.uniform(-5, 5)
        h, r = int(rng.integers(2, 5)), rng.uniform(1.6, 3.2)
        v.box(x, x, y, y, 0, h, hexc("#cfd8c8"))
        cap = ellipsoid(v, x + 0.5, y + 0.5, h + 1.2, r, r, 1.6, SPORE[2])
        zz = np.arange(v.H)[:, None, None]
        v.rgb[cap & (zz >= h + 2)] = SPORE[1]
        v.emi |= cap
        v.set(x + 1, y, h + 2, SPORE[0], emissive=True)               # a spot of light on top
    return v


def firefly(z: int) -> VoxelVolume:
    """One glowing firefly: a plus of light high over the grass. It drifts in the game."""
    v = VoxelVolume(3, 3, z + 3)
    for dx, dy, dz in ((1, 1, 1), (0, 1, 1), (2, 1, 1), (1, 0, 1), (1, 2, 1), (1, 1, 0), (1, 1, 2)):
        v.set(dx, dy, z + dz, FIREFLY, emissive=True)
    return v


def wisp(seed: int) -> VoxelVolume:
    """A lost soul: a glowing teal ball with a pale heart and a tail thinning away below it. It drifts in the game."""
    v = VoxelVolume(11, 11, 32)
    zz, yy, xx = np.mgrid[0:v.H, 0:v.L, 0:v.W]
    for z in range(14, 25):                                             # the tail, leaning back and down
        t = (24 - z) / 10
        r = 2.6 * (1 - t) + 0.6
        m = ((xx + 0.5 - 5.5) ** 2 + (yy + 0.5 - 5.5 - t * 2.5) ** 2 <= r * r) & (zz == z)
        v.occ |= m
        v.rgb[m] = SPORE[3] if t > 0.6 else SPORE[2]
    ellipsoid(v, 5.5, 5.5, 26.5, 3.6, 3.6, 3.8, SPORE[2])
    ellipsoid(v, 5.5, 5.0, 27.0, 2.4, 2.4, 2.6, SPORE[1])
    ellipsoid(v, 5.5, 4.6, 27.5, 1.2, 1.2, 1.3, SPORE[0])
    v.emi[:] = v.occ
    return v


def embers(seed: int) -> VoxelVolume:
    """A few sparks hanging over the ash (Ashen Abbey). They drift in the game."""
    rng = np.random.default_rng(seed)
    v = VoxelVolume(9, 9, 34)
    for _ in range(5):
        x, y, z = rng.uniform(0, 8), rng.uniform(0, 8), rng.uniform(6, 32)
        v.set(x, y, z, EMBER[int(rng.integers(0, 3))], emissive=True)
    return v


def flame(v: VoxelVolume, cx: float, cy: float, z0: int, height: int, radius: float, seed: int, tongues: int) -> None:
    """
    A glowing flame from z0 up: a teardrop, widest a quarter of the way up, with leaning tongues licking past its tip.
    Each voxel's flicker weight (v.flick: 0 at the base, 1 at the tips) says how far it licks in the game; trimmed()
    writes it into the glow alpha. Hot yellow in the core, orange out to red at the tips.
    """
    rng = np.random.default_rng(seed)
    if not hasattr(v, "flick"):
        v.flick = np.full(v.occ.shape, -1.0, np.float32)
    zz, yy, xx = np.mgrid[0:v.H, 0:v.L, 0:v.W]
    t = (zz + 0.5 - z0) / height
    profile = np.where(t < 0.25, 0.55 + 0.45 * np.sin(np.clip(t, 0, 1) / 0.25 * math.pi / 2),
                       np.clip(1 - (t - 0.25) / 0.75, 0, 1) ** 0.8)
    d = np.sqrt((xx + 0.5 - cx) ** 2 + (yy + 0.5 - cy) ** 2)
    body = (t >= 0) & (t <= 1) & (d <= radius * profile)
    tongue = np.zeros_like(body)
    for _ in range(tongues):
        a = rng.uniform(0, math.tau)
        off, lean = rng.uniform(0.3, 0.8) * radius, rng.uniform(0.15, 0.4)
        tz0, th = z0 + height * rng.uniform(0.25, 0.45), height * rng.uniform(0.45, 0.75)
        tt = (zz + 0.5 - tz0) / th
        tx = cx + math.cos(a) * (off + lean * np.clip(tt, 0, 1) * th)
        ty = cy + math.sin(a) * (off + lean * np.clip(tt, 0, 1) * th)
        r = radius * 0.4 * np.clip(1 - tt, 0, 1) ** 0.7
        tongue |= (tt >= 0) & (tt <= 1) & (np.sqrt((xx + 0.5 - tx) ** 2 + (yy + 0.5 - ty) ** 2) <= np.maximum(r, 0.5))
    mask = body | tongue
    heat = np.clip(1 - t, 0, 1) * 0.6 + np.clip(1 - d / max(radius, 1e-3), 0, 1) * 0.4  # 1 = hottest
    idx = np.clip(((1 - heat) * len(FIRE)).astype(int), 0, len(FIRE) - 1)
    v.occ |= mask
    v.emi |= mask
    v.rgb[mask] = np.array(FIRE, np.uint8)[idx[mask]]
    v.flick[mask] = np.round(np.clip(t[mask], 0, 1) ** 1.2 * 8) / 8   # 8 steps, so faces still merge


def coals(v: VoxelVolume, cx: float, cy: float, z: int, r: float, seed: int) -> None:
    """Glowing coals under a flame. They glow but stay put (weight 0)."""
    if not hasattr(v, "flick"):
        v.flick = np.full(v.occ.shape, -1.0, np.float32)
    rng = np.random.default_rng(seed)
    for _ in range(int(r * r * 2)):
        a, rr = rng.uniform(0, math.tau), r * math.sqrt(rng.uniform(0, 1))
        x, y = int(round(cx + math.cos(a) * rr)), int(round(cy + math.sin(a) * rr))
        if 0 <= x < v.W and 0 <= y < v.L:
            v.set(x, y, z, COALS[int(rng.integers(0, 3))], emissive=True)
            v.flick[z, y, x] = 0.0


def campfire(seed: int) -> VoxelVolume:
    """The lobby's campfire: crossed logs charred at the ends, coals, and a big licking flame (inside the FireRing)."""
    v = VoxelVolume(22, 22, 36)
    for a in (0.3, 1.9, 3.3, 4.8):                                       # four logs leaning in
        x0, y0 = 11 + math.cos(a) * 9, 11 + math.sin(a) * 9
        v.tube((x0, y0, 1), (11 + math.cos(a) * 2, 11 + math.sin(a) * 2, 6), 1.3, WOOD[2])
    paint(v, v.occ, WOOD, seed)
    speckle(v, CHAR, 0.35, seed + 1)
    coals(v, 11, 11, 1, 3.5, seed + 2)
    flame(v, 11, 11, 2, 32, 4.8, seed + 3, tongues=5)
    return v


def brazier(seed: int) -> VoxelVolume:
    """An iron brazier on three legs, its bowl full of coals and fire (Ashen Abbey)."""
    v = VoxelVolume(18, 18, 38)
    for a in (0.5, 2.6, 4.7):
        v.tube((9 + math.cos(a) * 6.5, 9 + math.sin(a) * 6.5, 0), (9 + math.cos(a) * 4, 9 + math.sin(a) * 4, 12), 0.7, IRON[2])
    v.cyl_z(9, 9, 4.5, 11, 12, IRON[2])
    v.cyl_z(9, 9, 7.5, 13, 16, IRON[1])
    v.cyl_z(9, 9, 6.3, 14, 16, IRON[2], fill=False)                     # hollow the bowl
    v.cyl_z(9, 9, 8.2, 16, 16, IRON[0], r_in=7.0)                       # the rim
    paint(v, v.occ, IRON, seed)
    coals(v, 9, 9, 14, 6.0, seed + 1)
    flame(v, 9, 9, 15, 22, 4.6, seed + 2, tongues=4)
    return v


def torch(seed: int) -> VoxelVolume:
    """A torch on a wooden post: a cloth-wrapped head and a small licking flame (Ossuary Hills, Frostfell Barrows)."""
    v = VoxelVolume(9, 9, 40)
    v.box(3, 4, 3, 4, 0, 25, WOOD[1])
    paint(v, v.occ, WOOD, seed, cell=2)
    v.box(2, 5, 2, 5, 23, 27, hexc("#4a3a2c"))
    v.box(2, 5, 2, 5, 25, 25, hexc("#6e5238"))
    coals(v, 4.0, 4.0, 28, 1.2, seed + 1)
    flame(v, 4.5, 4.5, 28, 12, 2.6, seed + 2, tongues=2)
    return v


def candles(seed: int) -> VoxelVolume:
    """Graveside candles of different heights in a pool of old wax, each with a small flame."""
    rng = np.random.default_rng(seed)
    v = VoxelVolume(14, 14, 16)
    v.cyl_z(7, 7, 5.2, 0, 0, WAX[2])
    for i in range(int(rng.integers(3, 6))):
        a, rr = rng.uniform(0, math.tau), rng.uniform(0.5, 3.8)
        x, y, h = 7 + math.cos(a) * rr, 7 + math.sin(a) * rr, int(rng.integers(3, 10))
        v.box(x, x + 1, y, y + 1, 0, h, WAX[0] if i % 2 else WAX[1])
        v.set(x, y, h + 1, INK)
        flame(v, int(x) + 0.5, int(y) + 0.5, h + 1, 4, 1.1, seed + 10 + i, tongues=0)
    return v


def tall_candle(seed: int) -> VoxelVolume:
    """A tall church candle on an iron pricket stand, dripping wax, with a licking flame (graveyard landmarks)."""
    v = VoxelVolume(10, 10, 34)
    v.cyl_z(5, 5, 4.2, 0, 1, IRON[2])                                    # the foot
    v.box(4, 5, 4, 5, 2, 9, IRON[1])                                      # the stem
    v.cyl_z(5, 5, 3.6, 10, 10, IRON[0], r_in=2.6)                         # the drip pan
    v.cyl_z(5, 5, 2.2, 10, 24, WAX[0])
    paint(v, v.occ & (np.arange(v.H)[:, None, None] >= 10), WAX, seed, cell=2)
    rng = np.random.default_rng(seed)
    for _ in range(5):                                                    # drips down the side
        a = rng.uniform(0, math.tau)
        x, y = 5 + math.cos(a) * 2.6, 5 + math.sin(a) * 2.6
        v.box(x, x, y, y, int(rng.integers(15, 22)), 24, WAX[1])
    v.set(5, 5, 25, INK)
    flame(v, 5.5, 5.5, 25, 8, 1.8, seed + 1, tongues=1)
    return v


def xp_gem() -> VoxelVolume:
    """The XP gem: a glowing teal octahedron, its four upper facets lighter than the lower ones. It spins in the game."""
    v = VoxelVolume(11, 11, 15)
    widest, top, r = 5, 14, 5.0
    for z in range(top + 1):
        w = r * (z + 0.5) / widest if z < widest else r * (top + 0.5 - z) / (top + 0.5 - widest)
        for y in range(11):
            for x in range(11):
                dx, dy = x - 5, y - 5
                if abs(dx) + abs(dy) <= w:
                    q = (1 if dx >= 0 else 0) + (2 if dy >= 0 else 0)
                    v.set(x, y, z, hexc(GEM["upper" if z >= widest else "lower"][q]), emissive=True)
    return v


def blob_mask(w: int, l: int, seed: int, wobble: float = 0.22) -> np.ndarray:
    """An irregular oval footprint [l, w]: True inside."""
    yy, xx = np.mgrid[0:l, 0:w]
    d = np.sqrt(((xx + 0.5 - w / 2) / (w / 2)) ** 2 + ((yy + 0.5 - l / 2) / (l / 2)) ** 2)
    return d + (noise((l, w), seed, 3) - 0.5) * wobble * 2 <= 0.92


def leaf_litter(seed: int) -> VoxelVolume:
    """Fallen leaves and a twig, flat on the ground (the graveyard)."""
    rng = np.random.default_rng(seed)
    v = VoxelVolume(20, 16, 2)
    for _ in range(14):
        x, y = rng.uniform(1, 17), rng.uniform(1, 13)
        long_x = rng.random() < 0.5
        v.box(x, x + (2 if long_x else 1), y, y + (1 if long_x else 2), 0, 0 if rng.random() < 0.7 else 1,
              LEAVES[int(rng.integers(0, len(LEAVES)))])
    v.tube((2, 12, 0), (13, 4, 0), 0.5, BARK[2])
    return v


def bones(seed: int) -> VoxelVolume:
    """An old thigh bone, two ribs and a small skull, half sunk in the grass."""
    v = VoxelVolume(18, 12, 5)
    v.box(2, 12, 3, 3, 0, 0, BONE[1])                                   # the thigh bone and its knobs
    for x in (1, 13):
        v.box(x, x + 1, 2, 4, 0, 1, BONE[0])
    for i, x in enumerate((5, 8)):                                      # ribs
        for k in range(6):
            v.set(x + k * 0.4, 6 + k, 0, BONE[1 + i % 2])
    ellipsoid(v, 14.5, 8.5, 1.5, 2.6, 2.4, 2.1, BONE[0])                # the skull
    v.set(13.5, 10.5, 2, INK); v.set(15.5, 10.5, 2, INK)
    return v


def pebbles(seed: int) -> VoxelVolume:
    """Bone-dry pebbles and bone chips (Ossuary Hills)."""
    rng = np.random.default_rng(seed)
    v = VoxelVolume(20, 14, 3)
    for _ in range(9):
        x, y, r = rng.uniform(2, 18), rng.uniform(2, 12), rng.uniform(0.8, 1.9)
        ellipsoid(v, x, y, 0.5, r, r * rng.uniform(0.7, 1.0), 1.4, (CLIFF + BONE_DARK)[int(rng.integers(0, 9))])
    return v


def pool(w: int, l: int, seed: int, water, rim) -> VoxelVolume:
    """A shallow pool: one voxel of water sunk inside a two-voxel rim of mud, with a few moonlit glints."""
    v = VoxelVolume(w + 4, l + 4, 2)
    inner = np.zeros((l + 4, w + 4), bool)
    inner[2:-2, 2:-2] = blob_mask(w, l, seed)
    ring = np.zeros_like(inner)
    for dy in (-2, -1, 0, 1, 2):
        for dx in (-2, -1, 0, 1, 2):
            if abs(dx) + abs(dy) <= 3:
                ring |= np.roll(np.roll(inner, dy, 0), dx, 1)
    ring &= ~inner
    tone = noise(inner.shape, seed + 1, 3)
    for y, x in zip(*np.nonzero(inner)):
        v.set(x, y, 0, water[min(len(water) - 1, int(tone[y, x] * len(water)))])
    for y, x in zip(*np.nonzero(ring)):
        v.set(x, y, 0, rim[1])
        if tone[y, x] < 0.6:
            v.set(x, y, 1, rim[0 if tone[y, x] < 0.3 else 2])
    glints = np.nonzero(inner & (noise(inner.shape, seed + 2) < 0.04))
    for y, x in zip(*glints):
        v.set(x, y, 0, WATER_GLINT)
    return v


def lily_pads(seed: int) -> VoxelVolume:
    """A mire pool with floating lily pads and one pale pink flower (Drowned Chapel)."""
    rng = np.random.default_rng(seed)
    v = pool(28, 20, seed, MIRE, [hexc("#3a4a3e"), hexc("#2c3a30"), hexc("#46584a")])
    big = VoxelVolume(v.W, v.L, 4)
    big.occ[:2], big.rgb[:2] = v.occ, v.rgb
    for i in range(5):
        x, y, r = rng.uniform(8, v.W - 8), rng.uniform(7, v.L - 7), rng.uniform(2.0, 3.3)
        a = rng.uniform(0, math.tau)
        for yy in range(int(y - r), int(y + r) + 2):
            for xx in range(int(x - r), int(x + r) + 2):
                dx, dy = xx + 0.5 - x, yy + 0.5 - y
                if dx * dx + dy * dy <= r * r and not (abs(math.atan2(dy, dx) - a) < 0.35 and dx * dx + dy * dy > 1):
                    big.set(xx, yy, 1, ALGAE[0] if (xx + yy) % 3 else ALGAE[1])
        if i == 0:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                big.set(x + dx, y + dy, 2, LILY_PINK[1])
            big.set(x, y, 2, LILY_PINK[0])
            big.set(x, y, 3, hexc("#ffe28a"))
    return big


def ice_patch(seed: int) -> VoxelVolume:
    """A slab of black ice, pale streaks on top and dark cracks through it (Frostfell Barrows)."""
    v = VoxelVolume(44, 26, 2)
    m = blob_mask(44, 26, seed, 0.18)
    tone = noise(m.shape, seed + 1, 4)
    for y, x in zip(*np.nonzero(m)):
        v.set(x, y, 0, ICE[2] if tone[y, x] < 0.55 else ICE[1])
        if tone[y, x] > 0.8:
            v.set(x, y, 1, ICE[0])
    rng = np.random.default_rng(seed + 2)
    for _ in range(3):                                                  # cracks
        x, y, a = rng.uniform(10, 34), rng.uniform(6, 20), rng.uniform(0, math.tau)
        for k in range(14):
            a += rng.uniform(-0.5, 0.5)
            x, y = x + math.cos(a), y + math.sin(a)
            if 0 <= int(x) < 44 and 0 <= int(y) < 26 and m[int(y), int(x)]:
                v.set(x, y, 0, ICE[3])
                v.clear(x, y, 1)
    return v


def snow_drift(seed: int) -> VoxelVolume:
    """A long soft drift of snow, brightest on its crest (Frostfell Barrows)."""
    v = VoxelVolume(36, 18, 7)
    yy, xx = np.mgrid[0:18, 0:36]
    d = np.sqrt(((xx + 0.5 - 18) / 18) ** 2 + ((yy + 0.5 - 9) / 9) ** 2) + (noise((18, 36), seed, 4) - 0.5) * 0.3
    top = np.clip(1 - d, 0, 1) ** 0.8 * 7
    zz = np.arange(7)[:, None, None]
    v.occ = (zz + 0.5 <= top[None]) | ((zz == 0) & (d[None] <= 0.98))
    shade = np.clip(zz / 6 + noise(v.occ.shape, seed + 1, 2) * 0.25, 0, 1)
    idx = np.clip(((1 - shade) * 3).astype(int), 0, 2)
    v.rgb[v.occ] = np.array(SNOW, np.uint8)[np.broadcast_to(idx, v.occ.shape)[v.occ]]
    return v


def scorch(seed: int) -> VoxelVolume:
    """A burnt patch of ash, darkest in the middle, with a few embers still glowing in it (Ashen Abbey)."""
    v = VoxelVolume(40, 26, 2)
    m = blob_mask(40, 26, seed, 0.3)
    yy, xx = np.mgrid[0:26, 0:40]
    d = np.sqrt(((xx + 0.5 - 20) / 20) ** 2 + ((yy + 0.5 - 13) / 13) ** 2)
    tone = noise(m.shape, seed + 1, 3) * 0.5 + d * 0.6
    pal = [CHAR[3], CHAR[2], CHAR[1], ASH[2], ASH[1]]
    for y, x in zip(*np.nonzero(m)):
        v.set(x, y, 0, pal[min(4, int(tone[y, x] * 4))])
        if tone[y, x] > 0.7 and noise(m.shape, seed + 2)[y, x] < 0.3:
            v.set(x, y, 1, ASH[0])
    rng = np.random.default_rng(seed + 3)
    for _ in range(6):
        x, y = rng.uniform(12, 28), rng.uniform(7, 19)
        if m[int(y), int(x)]:
            v.set(x, y, 0, EMBER[2], emissive=True)
    return v


def plaza(seed: int) -> VoxelVolume:
    """The lobby's round plaza (2 art px per voxel, 9.5 units across the radius): flagstones in running bond, each its
    own shade, mossy here and there, dark ground showing in the joints, the edge stones broken away."""
    rad = round(9.5 * 24 / 2)
    size, cell = rad * 2, 9
    v = VoxelVolume(size, size, 1)
    yy, xx = np.mgrid[0:size, 0:size]
    d = np.sqrt(((xx + 0.5 - rad) / rad) ** 2 + ((yy + 0.5 - rad) / rad) ** 2) + (noise((size, size), seed, 6) - 0.5) * 0.08
    row = yy // cell
    off = (row % 2) * (cell // 2)
    col = (xx + off) // cell
    joint = ((xx + off) % cell == 0) | (yy % cell == 0)
    stone_id = (col * 73 + row * 151) % 17
    rng = np.random.default_rng(seed)
    lost = rng.random(64 * 64) < 0.3                                      # stones gone at the ragged edge
    edge_gone = (d > 0.9) & lost[(col % 64) * 64 + row % 64]
    keep = (d <= 1) & ~joint & ~edge_gone
    # Mostly mid and dark stone: lit by the moon, the light greys glared against the dark grass.
    pal = np.array([STONE[1], STONE[2], STONE[2], STONE[3], STONE[3], STONE_DARK[1], STONE_DARK[2]], np.uint8)
    v.occ[0] = keep
    v.rgb[0] = pal[stone_id % len(pal)]
    moss = keep & (noise((size, size), seed + 1, 3) < 0.12)
    v.rgb[0][moss] = np.array(MOSS, np.uint8)[stone_id[moss] % 3]
    return v


def small_things() -> dict:
    models = {}

    def add(name, builder, ppv=1, motion="", shadow=False):
        models[name] = (builder, ppv)
        LOOKS[name] = (motion, shadow)

    for i, (sfx, colours) in enumerate(BLADES.items()):             # Tuft1 (the graveyard), Tuft_Drowned, ...
        add("Tuft" + (sfx or "1"), lambda c=colours, seed=301 + i: grass_tuft(c, seed), motion="sway")
    add("Tuft2", lambda: grass_tuft(BLADES[""], 312, count=10, h_min=4, h_max=10), motion="sway")
    add("FlowersViolet", lambda: flowers(["#e8c8ff", "#a070d8"], 321), motion="sway")
    add("FlowersPale", lambda: flowers(["#ffffff", "#a8c8e8"], 322), motion="sway")
    add("Reeds", lambda: reeds(323), motion="sway")
    add("Mushrooms", lambda: mushrooms(324))
    add("Firefly1", lambda: firefly(10), motion="drift")
    add("Firefly2", lambda: firefly(22), motion="drift")
    add("Wisp", lambda: wisp(331), motion="drift")
    add("Embers", lambda: embers(332), motion="drift")
    add("Campfire", lambda: campfire(341), motion="flicker")
    add("Brazier", lambda: brazier(342), motion="flicker")
    add("Torch", lambda: torch(343), motion="flicker")
    add("Candles", lambda: candles(344), motion="flicker")
    add("Candle", lambda: tall_candle(345), motion="flicker")
    add("XpGem", xp_gem)
    add("LeafLitter", lambda: leaf_litter(351))
    add("Bones", lambda: bones(352))
    add("Pebbles", lambda: pebbles(353))
    add("Puddle", lambda: pool(24, 14, 354, WATER, MUD))
    add("LilyPads", lambda: lily_pads(355))
    add("IcePatch", lambda: ice_patch(356))
    add("SnowDrift", lambda: snow_drift(357))
    add("Scorch", lambda: scorch(358))
    add("Plaza", lambda: plaza(359), ppv=2)
    return models


MODELS.update(small_things())


# ---------------------------------------------------------------- 0.0.4 Phase D: weapons and effects
#
# Effects are built from a few small glowing pieces that Unity's VfxService throws about (EffectMath): spark shards, flat
# shock-wave rings one unit across the radius, light columns one unit tall, a smoke puff and a scythe blade. Projectiles
# point their nose at the canvas back (y = 0), which is +z in Unity: GroundPlane.Facing turns +z to the flight direction.
# Zones are one unit across the radius; Unity scales them to the weapon's area.

FX = {  # glowing colours, deep then light: the glow brightens them past white
    "Gold": ("#d8901c", "#f0c040"),
    "Arc": ("#2f8ce0", "#9ad8ff"),
    "Ice": ("#5aa8e0", "#c8ecff"),
    "Fire": ("#e0601e", "#ffc060"),
    "Teal": ("#1fa8a0", "#6ae8d4"),
    "Violet": ("#8058c8", "#d0a8ff"),
    "Red": ("#c82838", "#ff7a6a"),
    "White": ("#a8b4cc", "#f4f8ff"),
}
SMOKE = ramp("#a8a2b2", "#8a8496", "#6c6878", "#545060")
POISON = ramp("#a8e070", "#7ab848", "#5a9038", "#3e6a2a")


def fx_shard(colour: str) -> VoxelVolume:
    """A 4-voxel spark with its corners knocked off and a light core."""
    deep, light = (hexc(c) for c in FX[colour])
    v = VoxelVolume(4, 4, 4)
    v.box(0, 3, 0, 3, 0, 3, deep, emissive=True)
    for x in (0, 3):
        for y in (0, 3):
            for z in (0, 3):
                v.clear(x, y, z)
    v.box(1, 2, 1, 2, 1, 2, light, emissive=True)
    v.box(1, 2, 1, 2, 3, 3, light, emissive=True)
    return v


def fx_ring(colour: str) -> VoxelVolume:
    """A flat glowing ring one unit (24 voxels) across the radius, light on its outer edge."""
    deep, light = (hexc(c) for c in FX[colour])
    v = VoxelVolume(50, 50, 2)
    yy, xx = np.mgrid[0:50, 0:50]
    d = np.sqrt((xx + 0.5 - 25) ** 2 + (yy + 0.5 - 25) ** 2)
    band = (d >= 21.5) & (d <= 24.5)
    for z in (0, 1):
        v.occ[z] |= band
        v.rgb[z][band] = deep
        v.rgb[z][band & (d >= 23.2)] = light
    v.emi |= v.occ
    return v


def fx_column(colour: str) -> VoxelVolume:
    """A pillar of light one unit (24 voxels) tall: a bright core in a deeper sheath, thinning at the top."""
    deep, light = (hexc(c) for c in FX[colour])
    v = VoxelVolume(10, 10, 24)
    for z in range(24):
        r = 4.5 - max(0, z - 16) * 0.35
        v.cyl_z(5, 5, r, z, z, deep, emissive=True)
        v.cyl_z(5, 5, r * 0.5, z, z, light, emissive=True)
    return v


def fx_puff() -> VoxelVolume:
    """A lumpy ball of smoke, lit by the moon (no glow)."""
    v = VoxelVolume(10, 10, 9)
    ellipsoid(v, 5, 5, 4.5, 4.4, 4.4, 4.0, SMOKE[1])
    ellipsoid(v, 6.5, 4, 6, 2.6, 2.6, 2.4, SMOKE[0])
    ellipsoid(v, 3.5, 6, 3, 2.6, 2.6, 2.2, SMOKE[2])
    paint(v, v.occ, SMOKE, 401, cell=2)
    return v


def fx_crescent() -> VoxelVolume:
    """The scythe's blade of light: a flat arc 20 voxels round its centre, thick in the middle, sharp at the tips, its
    outer edge brightest. The arc bows out along +x and runs along y (the sweep's direction in Unity)."""
    deep, light = hexc("#9a70e0"), hexc("#efe0ff")
    v = VoxelVolume(10, 34, 2)
    radius = 20.0
    for i in range(-40, 41):
        phi = math.radians(i * 0.9)
        thick = 3.2 * (1 - abs(i) / 41) ** 0.6 + 0.6
        for k in range(int(thick * 2) + 1):
            r = radius - k * 0.5
            x = 1 + (r * math.cos(phi) - (radius - 8))
            y = 17 + r * math.sin(phi)
            col = light if k <= 1 else deep
            v.set(x, y, 0, col, emissive=True)
            v.set(x, y, 1, col, emissive=True)
    return v


# ---------------------------------------------------------------- 0.0.4 projectile art pass
#
# The projectiles as hand-made effects, after pixelfx's craft (tools/pixelart/.pixelfx/skills/pixelfx/SKILL.md): a hot
# core under darker edge steps, the bright end at the front, a clear silhouette, life in the detail (forks, tongues,
# embers). Each is built with its head on the canvas centre and exported uncropped (PINNED), so the head sits on the
# projectile's hit point and animation frames of the same weapon line up. Unity cycles the frames (WeaponDefinition
# projectileFrames), adds the trails, flashes and fizzles (SurvivorContentBuilder).

ARC_RAMP = ["#e8f8ff", "#8ad0ff", "#3a90e8", "#1d4fb0"]                 # core .. outer sheath
GOLD_RAMP = ["#fff2b8", "#f0c040", "#d8901c", "#8a5410"]
ICE_LIT = ["#f2faff", "#c4e4fa", "#8ec0e6", "#5a8cbc", "#3a6090"]       # moonlit facets, light to dark
ICE_GLOW = "#b8e8ff"
ICE_HOT = ["#a8dcfa", "#78bce8", "#5a9ed8", "#3f7cc0", "#24406a"]       # glowing facets (deep: the glow lifts them), dark rim
FIRE_RAMP = ["#fff4c8", "#ffd27a", "#ffa040", "#f06a28", "#c03a1c", "#7a2414"]
SPIRIT = ["#e8fff8", "#9af4e0", "#3ed0c0", "#1a9aa0", "#0e6470"]
STEEL = ["#9a9eac", "#727684", "#545866", "#3a3e4a", "#262934"]
ROCKET_RED = ["#ff8a7a", "#e04a3a", "#a02a24"]

PINNED: set[str] = set()   # exported uncropped (see pinned()): projectiles, whose head is the canvas centre


def mask_set(v: VoxelVolume, mask: np.ndarray, col, emissive: bool, flick=None) -> None:
    """Fills every voxel in mask with one colour, glowing or not, with a flicker weight (one value or a per-voxel array)."""
    v.occ |= mask
    v.rgb[mask] = col
    if emissive:
        v.emi |= mask
    else:
        v.emi &= ~mask
    if flick is not None:
        if getattr(v, "flick", None) is None:
            v.flick = np.full(v.occ.shape, -1.0, np.float32)
        v.flick[mask] = flick if np.isscalar(flick) else flick[mask]


def centres(v: VoxelVolume):
    """Voxel centres as x, y, z arrays shaped like the volume."""
    zz, yy, xx = np.mgrid[0:v.H, 0:v.L, 0:v.W]
    return xx + 0.5, yy + 0.5, zz + 0.5


def seg_dist(px, py, pz, a, b):
    """Distance from each voxel centre to the segment a-b, and how far along it (0..1) the nearest point is."""
    ax, ay, az = a
    dx, dy, dz = b[0] - ax, b[1] - ay, b[2] - az
    ll = dx * dx + dy * dy + dz * dz or 1.0
    t = np.clip(((px - ax) * dx + (py - ay) * dy + (pz - az) * dz) / ll, 0, 1)
    return np.sqrt((px - ax - t * dx) ** 2 + (py - ay - t * dy) ** 2 + (pz - az - t * dz) ** 2), t


def tube_field(px, py, pz, pts, radius: float, power: float, floor: float):
    """A tapering tube along the points: (distance / local radius, share along). Inside where the first is <= 1."""
    best = np.full(px.shape, 99.0)
    along = np.zeros(px.shape)
    n = len(pts) - 1
    for j in range(n):
        dd, t = seg_dist(px, py, pz, pts[j], pts[j + 1])
        s = (j + t) / n
        dd = dd / np.maximum(floor, radius * (1 - s) ** power)
        better = dd < best
        best = np.where(better, dd, best)
        along = np.where(better, s, along)
    return best, along


def head_centred(v: VoxelVolume, head_y: float) -> VoxelVolume:
    """The same voxels in a canvas padded at the front so head_y is the centre of its length (Unity centres a model)."""
    tail = v.L - head_y
    pad = max(0, int(math.ceil(tail - head_y)))
    out = VoxelVolume(v.W, v.L + pad, v.H)
    out.occ[:, pad:] = v.occ
    out.rgb[:, pad:] = v.rgb
    out.emi[:, pad:] = v.emi
    out.mat[:, pad:] = v.mat
    if getattr(v, "flick", None) is not None:
        out.flick = np.full(out.occ.shape, -1.0, np.float32)
        out.flick[:, pad:] = v.flick
    return out


def proj_arc_bolt(seed: int = 11) -> VoxelVolume:
    """A forked lightning javelin: a white-hot ball at the nose, a zigzag of light trailing from it with a white core and
    a crackling blue sheath, two or three forks off it. Each seed is one crackle frame."""
    rng = np.random.default_rng(seed)
    W, L, H = 13, 32, 13
    v = VoxelVolume(W, L, H)
    px, py, pz = centres(v)
    c = (W / 2, H / 2)
    knots = [(c[0], 4.0, c[1])]                                          # the zigzag, wandering more toward the tail
    y = 4.0
    while y < L - 2:
        y += rng.uniform(3.0, 4.5)
        amp = min(2.6, 0.8 + (y - 4) * 0.12)
        knots.append((c[0] + rng.uniform(-amp, amp), min(y, L - 1.5), c[1] + rng.uniform(-amp, amp) * 0.8))
    core = np.full(v.occ.shape, 99.0)
    along = np.zeros(v.occ.shape)
    for i in range(len(knots) - 1):
        d, t = seg_dist(px, py, pz, knots[i], knots[i + 1])
        better = d < core
        core = np.where(better, d, core)
        along = np.where(better, (knots[i][1] + t * (knots[i + 1][1] - knots[i][1])) / L, along)
    forks = np.full(v.occ.shape, 99.0)
    for k in rng.choice(range(2, len(knots) - 1), size=min(3, len(knots) - 3), replace=False):
        a = knots[k]
        side = rng.choice([-1, 1])
        b = (a[0] + side * rng.uniform(2.5, 4.0), a[1] + rng.uniform(2.0, 4.0), a[2] + rng.uniform(-2, 2))
        tip = (b[0] + side * rng.uniform(0.5, 1.5), b[1] + rng.uniform(1.5, 2.5), b[2])
        forks = np.minimum(forks, seg_dist(px, py, pz, a, b)[0])
        forks = np.minimum(forks, seg_dist(px, py, pz, b, tip)[0])
    thin = 1 - along * 0.55
    crackle = noise(v.occ.shape, seed + 7, 1) < 0.3
    mask_set(v, (core <= 2.4 * thin) & (core > 1.3) & crackle, hexc(ARC_RAMP[3]), True)
    mask_set(v, forks <= 0.75, hexc(ARC_RAMP[2]), True)
    mask_set(v, forks <= 0.45, hexc(ARC_RAMP[1]), True)
    mask_set(v, core <= 1.3 * thin, hexc(ARC_RAMP[1]), True)
    mask_set(v, (core <= 0.9) & (along < 0.75), hexc(ARC_RAMP[0]), True)
    d = np.sqrt((px - c[0]) ** 2 + (py - 4) ** 2 + (pz - c[1]) ** 2)
    mask_set(v, d <= 3.2, hexc(ARC_RAMP[2]), True)
    mask_set(v, d <= 2.3, hexc(ARC_RAMP[1]), True)
    mask_set(v, d <= 1.4, hexc(ARC_RAMP[0]), True)
    return head_centred(v, 4.5)


def proj_nova_disc() -> VoxelVolume:
    """A golden chakram: three hooked crescent blades round a white-hot hub, each blade's trailing edge dark bronze so
    the shape survives the glow and the spin reads."""
    S, H = 23, 3
    v = VoxelVolume(S, S, H)
    px, py, pz = centres(v)
    r = np.sqrt((px - S / 2) ** 2 + (py - S / 2) ** 2)
    a = np.arctan2(py - S / 2, px - S / 2)
    mid = np.abs(pz - H / 2) < 0.6
    blade = np.zeros_like(r, bool)
    edge = np.zeros_like(r, bool)
    for k in range(3):
        phase = (a - k * math.tau / 3 + (r - 3) * 0.28) % math.tau
        width = 1.25 * np.clip(1 - (r - 3) / 9.2, 0, 1) ** 0.8
        inside = (r >= 3) & (r <= 11.3) & (phase < width) & (mid | (r < 9.5))
        blade |= inside
        edge |= inside & ((phase > width - 0.32) | (r > 10.4))
    mask_set(v, blade, hexc(GOLD_RAMP[2]), True)
    mask_set(v, blade & mid & ~edge, hexc(GOLD_RAMP[1]), True)
    mask_set(v, edge, hexc("#5a3a14"), False)
    mask_set(v, r <= 3.6, hexc(GOLD_RAMP[2]), True)
    mask_set(v, r <= 2.4, hexc(GOLD_RAMP[1]), True)
    mask_set(v, r <= 1.3, hexc(GOLD_RAMP[0]), True)
    return v


def ice_crystal(v: VoxelVolume, base, tip, radius: float, glow_core: bool, lit: bool = False) -> None:
    """One diamond-section crystal from base to tip: lit facets up-left, dark down-right, a white glint on the lit edge
    and the darkest step on the shadowed one; a glowing core if asked. lit: all four facets glow in stepped
    blues (a projectile has to read at night, and it rolls, so any facet can face up); only the shadowed edge stays dark."""
    px, py, pz = centres(v)
    ax = np.array(tip, float) - np.array(base, float)
    length = np.linalg.norm(ax)
    ax /= length
    u = np.cross(ax, [0, 0, 1.0])
    u /= np.linalg.norm(u) or 1
    w = np.cross(u, ax)
    rel = np.stack([px - base[0], py - base[1], pz - base[2]], -1)
    du, dw, s = rel @ u, rel @ w, (rel @ ax) / length
    rad = radius * np.where(s < 0.15, 0.55 + s / 0.15 * 0.45, np.clip(1 - (s - 0.15) / 0.85, 0, 1) ** 0.9)
    ring = np.abs(du) + np.abs(dw)
    inside = (ring <= rad) & (s >= 0) & (s <= 1)
    facet = np.where(dw >= 0, np.where(du <= 0, 0, 1), np.where(du <= 0, 2, 3))
    edge = ring > rad - 0.9
    ramp_ = ICE_HOT if lit else ICE_LIT
    for f in range(4):
        mask_set(v, inside & (facet == f), hexc(ramp_[f]), lit)
    mask_set(v, inside & edge & (facet == 3), hexc(ramp_[4]), False)
    mask_set(v, inside & edge & (facet == 0), hexc("#d8f4ff" if lit else "#ffffff"), lit)
    if glow_core:
        mask_set(v, inside & (ring <= rad * 0.38) & (s > 0.08) & (s < 0.85), hexc(ICE_GLOW), True)


def proj_ice_shard() -> VoxelVolume:
    """A faceted ice lance with two crystals sweeping back off its sides and frost motes behind."""
    W, L, H = 15, 30, 13
    v = VoxelVolume(W, L, H)
    c = W / 2
    ice_crystal(v, (c, 22, 6.5), (c, 0.5, 6.5), 3.6, True, lit=True)
    ice_crystal(v, (c - 0.5, 23, 6.5), (c - 5.5, 12, 7.5), 1.9, True, lit=True)
    ice_crystal(v, (c + 0.5, 22, 6), (c + 5.0, 13.5, 5.0), 1.7, False, lit=True)
    ice_crystal(v, (c, 24, 6.5), (c, 29, 6.5), 2.2, False, lit=True)
    for (x, y, z) in ((c - 2, 27, 9), (c + 3, 28, 4), (c - 4, 29, 6), (c + 1, 29, 10)):
        v.set(x, y, z, hexc(ICE_GLOW), emissive=True)
    return head_centred(v, 8)


def proj_fireball(seed: int = 5) -> VoxelVolume:
    """A comet of fire: a lumpy head, white-yellow at the front and orange to red behind, three tongues curling back
    into smoke, embers flung off. Each seed is one roiling frame; the shader flickers the tongues."""
    W, L, H = 16, 30, 16
    v = VoxelVolume(W, L, H)
    v.flick = np.full(v.occ.shape, -1.0, np.float32)
    px, py, pz = centres(v)
    c, hy = W / 2, 7.5
    d = np.sqrt((px - c) ** 2 + (py - hy) ** 2 + (pz - c) ** 2) + (noise(v.occ.shape, seed, 2) - 0.5) * 1.6
    rng = np.random.default_rng(seed)
    tongue = np.full(v.occ.shape, 99.0)
    tt = np.zeros(v.occ.shape)
    for k in range(3):
        ang = k * math.tau / 3 + rng.uniform(-0.4, 0.4)
        pts = []
        for j in range(6):
            s = j / 5
            swirl, rr = ang + s * 1.6, 2.4 + s * 1.2
            pts.append((c + math.cos(swirl) * rr * (1 - s * 0.3), hy + 2 + s * (19 + k * 1.5), c + math.sin(swirl) * rr * 0.8 + s * 1.2))
        f, s = tube_field(px, py, pz, pts, 3.3, 0.9, 0.15)
        better = f < tongue
        tongue = np.where(better, f, tongue)
        tt = np.where(better, s, tt)
    head = d <= 6.0
    tail = (tongue <= 1.0) & ~head
    front = np.clip((py - (hy - 6)) / 12.0, 0, 1)
    heat = np.where(head, 1 - np.clip(front * 0.55 + (d / 6.0) ** 3 * 0.35, 0, 1), (1 - tt) * 0.6 * (1 - tongue * 0.4))
    idx = np.clip(((1 - heat) * (len(FIRE_RAMP) - 0.01)).astype(int), 0, len(FIRE_RAMP) - 1)
    m = head | tail
    v.occ |= m
    v.emi |= m
    v.rgb[m] = np.array([hexc(h) for h in FIRE_RAMP], np.uint8)[idx[m]]
    v.flick[m] = np.round(np.clip(np.where(head, d / 6.0 * 0.5, 0.4 + tt * 0.6), 0, 1)[m] * 8) / 8
    smoke = tail & (tt > 0.78)                                           # the tongues end in smoke, lit by the moon
    v.rgb[smoke] = SMOKE[2]
    v.emi &= ~smoke
    v.flick[smoke] = -1
    for _ in range(7):
        v.set(c + rng.uniform(-5, 5), rng.uniform(12, 29), c + rng.uniform(-4, 5), hexc(FIRE_RAMP[2]), emissive=True)
    return head_centred(v, hy)


def proj_spirit_orb() -> VoxelVolume:
    """A ghost-flame comet: a teal orb with a pale heart and two dark eyes, a tail spiralling back and thinning, three
    motes about it."""
    W, L, H = 17, 26, 15
    v = VoxelVolume(W, L, H)
    px, py, pz = centres(v)
    c, hy, hz = W / 2, 6.5, 7.0
    pts = [(c + math.sin(s * 5.0) * 2.6 * s, hy + s * 18.5, hz + math.cos(s * 5.0) * 2.2 * s + s * 1.5) for s in np.linspace(0, 1, 10)]
    tail, tt = tube_field(px, py, pz, pts, 3.6, 1.2, 0.2)
    for lim, col in ((1.0, SPIRIT[4]), (0.66, SPIRIT[3]), (0.4, SPIRIT[2])):
        mask_set(v, (tail <= lim) & (tt < 0.98), hexc(col), True)
    mask_set(v, (tail <= 1.0) & (tt > 0.7), hexc(SPIRIT[4]), True)
    d = np.sqrt((px - c) ** 2 + (py - hy) ** 2 + (pz - hz) ** 2)
    mask_set(v, d <= 5.0, hexc(SPIRIT[3]), True)
    mask_set(v, (d <= 5.0) & (py < hy + 1.5), hexc(SPIRIT[2]), True)
    mask_set(v, (d <= 5.0) & (py < hy - 2.0), hexc(SPIRIT[1]), True)
    mask_set(v, d <= 4.0, hexc(SPIRIT[2]), True)
    mask_set(v, d <= 2.8, hexc(SPIRIT[1]), True)
    mask_set(v, np.sqrt((px - c + 0.8) ** 2 + (py - hy + 0.8) ** 2 + (pz - hz - 0.8) ** 2) <= 1.6, hexc(SPIRIT[0]), True)
    for ex in (c - 1.7, c + 1.7):
        v.set(ex, hy - 4.6, hz + 0.6, hexc("#0a3036"))
        v.set(ex, hy - 4.2, hz + 0.6, hexc("#0a3036"))
    for a in (0.6, 2.7, 4.6):
        v.set(c + math.cos(a) * 7, hy + math.sin(a) * 4 + 3, hz + 2.5 * math.sin(a * 2), hexc(SPIRIT[1]), emissive=True)
    return head_centred(v, hy)


def proj_missile() -> VoxelVolume:
    """A banded rocket lit from the top-left: a red nose with a pale tip, a cream band, four swept fins with red tips, a
    dark nozzle and a long jet from white-hot to red (the shader flickers it)."""
    W, L, H = 13, 32, 13
    v = VoxelVolume(W, L, H)
    v.flick = np.full(v.occ.shape, -1.0, np.float32)
    px, py, pz = centres(v)
    c = W / 2
    rr = np.sqrt((px - c) ** 2 + (pz - c) ** 2)
    shade = np.clip(((pz - c) - (px - c)) / 5.0, -1, 1)
    body = (py >= 4) & (py <= 15) & (rr <= 2.6)
    nose = (py < 4) & (rr <= 2.6 * (py / 4) ** 0.6 + 0.3)
    v.occ |= body
    v.rgb[body] = np.array([hexc(h) for h in STEEL], np.uint8)[np.clip((1.5 - shade * 1.5).astype(int), 0, 3)[body]]
    v.rgb[body & (py >= 6) & (py <= 7)] = hexc("#e8dcc0")
    v.occ |= nose
    v.rgb[nose] = np.array([hexc(h) for h in ROCKET_RED], np.uint8)[np.clip((1 - shade).astype(int), 0, 2)[nose]]
    v.set(c, 0, c, hexc("#ffd8c8"))
    for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        for y in range(11, 17):
            out = 2 + (y - 11) * 0.55
            for k in range(int(out) + 1):
                if 2 + k <= out + 0.4:
                    v.set(c - 0.5 + dx * (2 + k), y, c - 0.5 + dz * (2 + k), hexc(STEEL[3] if dz < 0 or dx > 0 else STEEL[1]))
        v.set(c - 0.5 + dx * 5.5, 16, c - 0.5 + dz * 5.5, hexc(ROCKET_RED[1]))
    mask_set(v, (py >= 15) & (py <= 16) & (rr <= 2.0) & (rr >= 1.0), hexc(STEEL[4]), False)
    t = np.clip((py - 16) / 15, 0, 1)
    jet = (py >= 16) & (rr + (noise(v.occ.shape, 77, 1) - 0.5) * 0.8 <= 1.9 * (1 - t) ** 0.7 + 0.2)
    mask_set(v, jet, (0, 0, 0), True, flick=np.round(t * 8) / 8)
    v.rgb[jet] = np.array([hexc(h) for h in FIRE_RAMP], np.uint8)[np.clip((t * 1.15 * 5.99).astype(int), 0, 5)[jet]]
    return head_centred(v, 9)


# ---- small effect pieces for the projectiles' casts, hits and fizzles

def fx_flash(colour: str) -> VoxelVolume:
    """A star of light, eleven voxels across: a white heart, six spikes along the axes and four on the diagonals in the
    ground plane, deep colour at their tips. Played big and very short: the one bright frame that sells a hit."""
    deep, light = (hexc(c) for c in FX[colour])
    v = VoxelVolume(11, 11, 11)
    c = 5
    for k in range(1, 6):
        col = light if k <= 2 else deep
        for dx, dy, dz in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)):
            v.set(c + dx * k, c + dy * k, c + dz * k, col, emissive=True)
        if k <= 3:
            for dx, dy in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
                v.set(c + dx * k, c + dy * k, c, light if k == 1 else deep, emissive=True)
    v.box(c - 1, c + 1, c - 1, c + 1, c - 1, c + 1, light, emissive=True)
    v.set(c, c, c, hexc("#ffffff"), emissive=True)
    return v


def fx_ice_chunk() -> VoxelVolume:
    """A broken lump of ice (no glow): it falls and lands when a shard shatters."""
    v = VoxelVolume(6, 6, 6)
    ice_crystal(v, (3, 5.6, 3), (3, 0.2, 3), 2.8, False)
    return v


def fx_wisp_smoke() -> VoxelVolume:
    """A small pale wisp of smoke for trails (no glow): paler and lighter-built than Fx_Puff, so a row of them reads as
    smoke drifting off a flame, not a line of stones."""
    v = VoxelVolume(7, 7, 6)
    pale = ramp("#dcd4e0", "#bdb4c6", "#9c94a8")
    ellipsoid(v, 3.5, 3.5, 2.8, 3.0, 3.0, 2.5, pale[1])
    ellipsoid(v, 4.3, 2.8, 3.8, 1.8, 1.8, 1.6, pale[0])
    zz = np.arange(v.H)[:, None, None]
    v.rgb[v.occ & (zz <= 1)] = pale[2]
    for x, y, z in ((0, 0, 0), (6, 0, 0), (0, 6, 0), (6, 6, 0), (0, 0, 5), (6, 6, 5)):
        v.clear(x, y, z)
    return v


def fx_zap() -> VoxelVolume:
    """A short zigzag of lightning, a dozen voxels long: the arcs that jump off a bolt's hit."""
    v = VoxelVolume(5, 13, 5)
    pts = [(2.5, 0.5, 2.5), (1.0, 3.5, 3.5), (3.8, 6.5, 1.8), (1.5, 9.5, 2.8), (2.8, 12.5, 2.5)]
    px, py, pz = centres(v)
    best = np.full(v.occ.shape, 99.0)
    for j in range(len(pts) - 1):
        best = np.minimum(best, seg_dist(px, py, pz, pts[j], pts[j + 1])[0])
    mask_set(v, best <= 0.9, hexc(ARC_RAMP[2]), True)
    mask_set(v, best <= 0.5, hexc(ARC_RAMP[0]), True)
    return v


def zone_holy_aura() -> VoxelVolume:
    """The holy aura, one unit across the radius: twelve blocks of golden light standing on a thin ring of light, and a
    fainter ring inside it."""
    deep, light = (hexc(c) for c in FX["Gold"])
    v = VoxelVolume(52, 52, 6)
    yy, xx = np.mgrid[0:52, 0:52]
    d = np.sqrt((xx + 0.5 - 26) ** 2 + (yy + 0.5 - 26) ** 2)
    v.occ[0] |= (d >= 22.5) & (d <= 24.0)
    v.rgb[0][(d >= 22.5) & (d <= 24.0)] = deep
    inner = (d >= 13.5) & (d <= 14.3) & ((xx + yy) % 3 == 0)
    v.occ[0] |= inner
    v.rgb[0][inner] = deep
    for i in range(12):
        a = i / 12 * math.tau
        cx, cy = 26 + math.cos(a) * 23.2, 26 + math.sin(a) * 23.2
        v.box(cx - 1, cx + 1, cy - 1, cy + 1, 0, 5, deep, emissive=True)
        v.box(cx, cx, cy, cy, 1, 5, light, emissive=True)
    v.emi |= v.occ
    return v


def zone_poison_cloud() -> VoxelVolume:
    """The poison cloud, one unit across the radius: sickly green puffs heaped low, the palest of them glowing."""
    rng = np.random.default_rng(402)
    v = VoxelVolume(50, 50, 16)
    for i in range(16):
        a, rr = rng.uniform(0, math.tau), 17 * math.sqrt(rng.uniform(0, 1))
        r = rng.uniform(4.5, 7.5)
        ellipsoid(v, 25 + math.cos(a) * rr, 25 + math.sin(a) * rr, rng.uniform(3, 8), r, r, r * 0.75, POISON[1 + i % 3])
    zz = np.arange(v.H)[:, None, None]
    pale = v.occ & (noise(v.occ.shape, 403, 3) < 0.35) & (zz >= 6)
    v.rgb[pale] = POISON[0]
    v.emi |= pale
    return v


def weapon_models() -> dict:
    models = {}

    def add(name, builder, motion=""):
        models[name] = (builder, 1)
        LOOKS[name] = (motion, False)

    for colour in FX:
        add("Fx_Shard_" + colour, lambda c=colour: fx_shard(c))
    for colour in ("Gold", "Arc", "Fire", "Teal", "Violet", "Red", "Ice"):
        add("Fx_Ring_" + colour, lambda c=colour: fx_ring(c))
    for colour in ("Gold", "Arc", "Violet"):
        add("Fx_Column_" + colour, lambda c=colour: fx_column(c))
    add("Fx_Puff", fx_puff)
    add("Fx_Crescent", fx_crescent)
    for colour in FX:
        add("Fx_Flash_" + colour, lambda c=colour: fx_flash(c))
    add("Fx_IceChunk", fx_ice_chunk)
    add("Fx_Zap", fx_zap)
    add("Fx_WispSmoke", fx_wisp_smoke)
    # Projectiles: head on the hit point, uncropped so a weapon's frames line up (PINNED). Frames _2, _3 cycle in Unity.
    for name, builder, motion in (
            ("Proj_ArcBolt", lambda: proj_arc_bolt(11), ""), ("Proj_ArcBolt_2", lambda: proj_arc_bolt(12), ""),
            ("Proj_ArcBolt_3", lambda: proj_arc_bolt(13), ""),
            ("Proj_NovaDisc", proj_nova_disc, ""), ("Proj_IceShard", proj_ice_shard, ""),
            ("Proj_Fireball", lambda: proj_fireball(5), "flicker"), ("Proj_Fireball_2", lambda: proj_fireball(6), "flicker"),
            ("Proj_Fireball_3", lambda: proj_fireball(7), "flicker"),
            ("Proj_SpiritOrb", proj_spirit_orb, ""), ("Proj_Missile", proj_missile, "flicker")):
        add(name, builder, motion=motion)
        PINNED.add(name)
    add("Zone_HolyAura", zone_holy_aura)
    add("Zone_PoisonCloud", zone_poison_cloud, motion="sway")
    return models


MODELS.update(weapon_models())


# ---------------------------------------------------------------- 0.0.4 step 2: stage hazards
#
# One tile per terrain cell (one Unity unit across), which TerrainService lays out and MapDecorService draws, so what the
# player sees is exactly what slows, burns, slides or stops them. Every tile fills its whole footprint so neighbours join
# up; three variants each, turned a quarter at a time by the cell. Flat tiles are 1 art px per voxel, one or two voxels
# thick; cliff columns 2 px per voxel, 1.5 to 2.2 units tall, ragged on top so a wall of them reads as rock.

TILE = 24


def terrain_water(seed: int) -> VoxelVolume:
    """Still, dark mire water with a few pale glints (Drowned Chapel: slows everyone)."""
    v = VoxelVolume(TILE, TILE, 1)
    tone = noise((TILE, TILE), seed, 4)
    pal = [MIRE[0], MIRE[1], WATER[0], MIRE[2]]
    for y in range(TILE):
        for x in range(TILE):
            v.set(x, y, 0, pal[min(3, int(tone[y, x] * 4))])
    for y, x in zip(*np.nonzero(noise((TILE, TILE), seed + 1) < 0.035)):
        v.set(x, y, 0, WATER_GLINT)
    return v


def terrain_ash(seed: int) -> VoxelVolume:
    """Grey-black ash with soft drifts and embers glowing through it (Ashen Abbey: burns everyone)."""
    v = VoxelVolume(TILE, TILE, 2)
    tone = noise((TILE, TILE), seed, 3)
    pal = [ASH[1], ASH[2], CHAR[0], CHAR[1], CHAR[2]]
    for y in range(TILE):
        for x in range(TILE):
            v.set(x, y, 0, pal[min(4, int(tone[y, x] * 5))])
            if tone[y, x] < 0.22:
                v.set(x, y, 1, ASH[0] if tone[y, x] < 0.1 else ASH[1])
    rng = np.random.default_rng(seed + 2)
    for _ in range(5):
        x, y = rng.integers(1, TILE - 1, 2)
        v.set(x, y, 0, EMBER[int(rng.integers(0, 3))], emissive=True)
        if rng.random() < 0.5:
            v.set(x + 1, y, 0, EMBER[2], emissive=True)
    return v


def terrain_ice(seed: int) -> VoxelVolume:
    """Black ice: blue sheen, pale streaks raised on top, a dark crack (Frostfell Barrows: everyone slides)."""
    v = VoxelVolume(TILE, TILE, 2)
    tone = noise((TILE, TILE), seed, 4)
    for y in range(TILE):
        for x in range(TILE):
            v.set(x, y, 0, ICE[2] if tone[y, x] < 0.6 else ICE[1])
    streak = (np.add.outer(np.arange(TILE), np.arange(TILE)) + seed) % 11 == 0
    for y, x in zip(*np.nonzero(streak & (noise((TILE, TILE), seed + 1, 2) < 0.6))):
        v.set(x, y, 1, ICE[0])
    rng = np.random.default_rng(seed + 3)
    x, y, a = rng.uniform(4, 20), rng.uniform(4, 20), rng.uniform(0, math.tau)
    for _ in range(10):
        a += rng.uniform(-0.6, 0.6)
        x, y = x + math.cos(a), y + math.sin(a)
        if 0 <= x < TILE and 0 <= y < TILE:
            v.set(x, y, 0, ICE[3])
            v.clear(x, y, 1)
    return v


def terrain_cliff(height: int, seed: int) -> VoxelVolume:
    """A column of ochre rock one cell across: solid to two thirds up, then ragged steps (Ossuary Hills: blocks everyone)."""
    w = TILE // 2
    v = VoxelVolume(w, w, height)
    top = (height * (0.62 + 0.38 * noise((w, w), seed, 3))).astype(int)
    edge = np.minimum.outer(np.minimum(np.arange(w), w - 1 - np.arange(w)), np.minimum(np.arange(w), w - 1 - np.arange(w)))
    top = np.where(edge == 0, np.minimum(top, int(height * 0.8)), top)    # edges a little lower: tops read as lumps
    zz = np.arange(height)[:, None, None]
    v.occ = zz < top[None]
    paint(v, v.occ, CLIFF, seed, cell=3)
    zz2, yy2, xx2 = np.nonzero(v.occ)
    strata = (zz2 + (xx2 + yy2) // 5) % 6 == 0
    v.rgb[zz2[strata], yy2[strata], xx2[strata]] = CLIFF[4]
    speckle(v, DRY, 0.18, seed + 2, top_only=True)
    return v


def terrain_models() -> dict:
    models = {}

    def add(name, builder, ppv=1, shadow=False):
        models[name] = (builder, ppv)
        LOOKS[name] = ("", shadow)

    for i in range(3):
        add(f"Terrain_Water{i + 1}", lambda s=401 + i: terrain_water(s))
        add(f"Terrain_Ash{i + 1}", lambda s=411 + i: terrain_ash(s))
        add(f"Terrain_Ice{i + 1}", lambda s=421 + i: terrain_ice(s))
        add(f"Terrain_Cliff{i + 1}", lambda s=431 + i, h=(18, 22, 26)[i]: terrain_cliff(h, s), ppv=2, shadow=True)
    return models


MODELS.update(terrain_models())


def export_rig(name: str, rig: dict) -> None:
    for i, p in enumerate(rig["parts"]):
        if p["model"] not in MODELS:
            sys.exit(f"Rig {name} part {p['name']}: unknown model {p['model']}")
        if p["parent"] >= i:
            sys.exit(f"Rig {name} part {p['name']}: its parent must come before it")
    data = {"name": name, "source": "tools/voxelart/build.py (sprite-stacking skill)", "pixelsPerVoxel": 1, **rig}
    (OUT / f"{name}.rig.json").write_text(json.dumps(data, indent=2) + "\n")


def export(name: str, vol: np.ndarray, pixels_per_voxel: int) -> dict:
    h, l, w = vol.shape[:3]
    strip = np.concatenate(list(vol), axis=1)              # [l, w * h]: slice z at columns z*w .. z*w+w-1
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(strip).save(OUT / f"{name}.png")
    meta = {
        "name": name, "slices": int(h), "width": int(w), "depth": int(l),
        "pixelsPerVoxel": int(pixels_per_voxel), "voxels": int((vol[..., 3] > 0).sum()),
        "source": "tools/voxelart/build.py (sprite-stacking skill)",
        "motion": LOOKS.get(name, ("", True))[0], "shadow": LOOKS.get(name, ("", True))[1],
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
        vol = pinned(builder()) if name in PINNED else trimmed(builder())
        meta = export(name, vol, ppv)
        thin = thin_runs(vol)
        warn = f"  thin parts in slices {thin} (may flicker)" if thin and ppv > 1 else ""
        print(f"{name:13s} {meta['width']:3d} x {meta['depth']:3d} x {meta['slices']:3d}  {meta['voxels']:6d} voxels{warn}")
        renders.append((name, [render_stack_image(vol, a, squash=0.6, spacing=1.0) for a in (0, 45, 90, 200)]))
    for rig_name, rig in RIGS.items():
        export_rig(rig_name, rig)
    contact_sheet(renders, PREVIEW / "check.png")
    print(f"Wrote {len(names)} model(s) and {len(RIGS)} rig(s) to {OUT.relative_to(ROOT)} and {(PREVIEW / 'check.png').relative_to(ROOT)}")


if __name__ == "__main__":
    main()
