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
PLAZA_MID = ramp("#5a6176")[0]                                       # 0.1 polish: between STONE[2] and STONE[3]
BARK = ramp("#7a686a", "#6b5a5c", "#4d3f43", "#372c32")
PINE = ramp("#4f8f7a", "#3c7866", "#2a5b4f", "#1c423b")
LEAF = ramp("#5a9461", "#477e50", "#325e3f", "#214430")
BUSH_LEAF = ramp("#3e6650", "#2e5040", "#203a30", "#162a22")        # 0.1: the bushes, darker than the slimes ever are
BONE = ramp("#f2ead8", "#c9bfa6", "#958a74")
OLD_BONE = ramp("#a89f8a", "#857c68", "#645c4c")                    # 0.1: the ground litter's weathered bones
DIRT = ramp("#4a4049", "#3a3239", "#2f292f")
VOID = hexc("#08060c")
SPIRIT_TEAL = hexc("#56c9c0")   # the props' spirit light (SPIRIT, further down, is the orb's ramp)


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
    v.box(14, w - 15, l - 6, l - 6, 4, 4, SPIRIT_TEAL)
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
                       BUSH_LEAF[1], BUSH_LEAF[0], BUSH_LEAF[2], seed=seed + i)
    if seed % 2:                                           # a few dark berries (0.1: pale ones read as pickups)
        pick = v.occ & (noise(v.occ.shape, seed) < 0.02)
        v.rgb[pick] = hexc("#5a2a44")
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
BLACK_ICE = ramp("#4a6a8c", "#36506e", "#22344a")                   # 0.1: the ice patches, dark under the moon
FROST_STONE = ramp("#8a94a6", "#677184", "#4b5466", "#353c4c")       # 0.1: the ice rocks' cold stone
FROST_PINE = ramp("#4e7f86", "#3d6a74", "#2c525e", "#1e3c48")
LICHEN = ramp("#b4c49c", "#8aa07a", "#647a5c")
IRON = ramp("#727684", "#545866", "#3a3e4a", "#262934")
FLAME = hexc("#ffd27a")


def stage_gate(seed: int) -> VoxelVolume:
    """The lobby's stage gate (2 art px per voxel): two square piers and a pointed arch, about 3.5 by 4 units."""
    v = gate_frame(seed, STONE, STONE_DARK)
    speckle(v, MOSS, 0.06, seed + 1)
    cx = (v.W - 1) / 2
    v.box(cx - 1, cx + 1, v.L - 1, v.L - 1, v.H - 5, v.H - 3, SPIRIT_TEAL)     # a rune on the keystone
    return v


def gate_frame(seed: int, stone, joint) -> VoxelVolume:
    """The stage gate's frame (42 x 10 x 50 voxels) in any stone: the threshold step, two piers with bases and
    capitals, the pointed arch and its keystone, with mortar joints. Its opening is the one the portal veil fills
    (tools/pixelart/lib/gate.mjs), so every themed gate built on it keeps the veil's fit."""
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
    paint(v, v.occ, stone, seed)
    zz, yy, xx = np.nonzero(v.occ)
    seam = (zz % 5 == 0) & (zz > 5) & (zz < 33)
    v.rgb[zz[seam], yy[seam], xx[seam]] = joint[1]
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
    "IceRock": (lambda: rock(22, 18, 12, 246, FROST_STONE[1:], SNOW, 0.55), 1),   # 0.1: dark stone, snow on top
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


# The Gravedigger's colours (the heroes themselves are drawn with the monsters, below: "heroes (0.0.9)").
COAT = ramp("#b0a690", "#88806a", "#625c4c", "#403c32")             # 0.1: a weathered taupe (moss grey vanished at night)
GD_HAT = ramp("#7a6650", "#584838", "#3e3228", "#261e18")           # 0.1: brown felt (black vanished at night)
HAT = ramp("#4a4048", "#2e2830", "#1e1a20", "#141016")
BEARD = ramp("#e6e2d6", "#b8b2a2", "#8a8474", "#5c5850")
GD_SKIN = ramp("#f0c8a4", "#d0987a", "#a06a54", "#6a4438")
GLOVE = ramp("#8a6a4c", "#634a34", "#443222", "#2c2016")
IRON = ramp("#c8d0d8", "#8e98a4", "#5e6672", "#3a404a")
BRASS = hexc("#e0b85a")
LANTERN = hexc("#e08a1c")                                      # glowing amber: the bloom brightens it


def wave(channel: str, amplitude: float, frequency: float = 0.0, phase: float = 0.0, gate: str = "Always", rectify: bool = False) -> dict:
    """One motion on a rig part (Unity: RigMotion). Frequency 0 with phase 0.25 holds the amplitude: a steady lean."""
    return {"channel": channel, "amplitude": amplitude, "frequency": frequency, "phase": phase, "gate": gate, "rectify": rectify}


def held(channel: str, amplitude: float, gate: str = "Always") -> dict:
    return wave(channel, amplitude, 0.0, 0.25, gate)


def part(name: str, model: str, parent: int, joint, offset=(0, 0, 0), motions=()) -> dict:
    return {"name": name, "model": model, "parent": parent, "joint": list(joint), "offset": list(offset), "motions": list(motions)}


STRIDE = 1.5  # the hero's strides per second at full run

RIGS = {}   # every rig, by name: the heroes and monsters below add theirs


# ---------------------------------------------------------------- monsters (1 art px per voxel), 0.0.4 full 3D
#
# The four monsters at the size of their old sprites (the game scales them by EnemyDefinition.spriteScale), in every
# stage's colours. Ramps are tools/pixelart/lib/palette.mjs's (SLIME, BAT, IRIS, SPIRIT_FLAME and STAGE_ENEMIES), dark
# to light as written there. Monsters always face the hero and never stand still, so every motion is gated Always.

MONSTER_PALETTES = {
    "": {   # the graveyard forest
        # 0.1 readability: rose, not teal (teal is the XP gem's, and the moss bushes read as teal under the moon).
        "slime": ["#16060e", "#340c20", "#5a1636", "#8a2450", "#c03c6c", "#f07ca0", "#ffe0ea"],
        "bat": ["#140c20", "#2a1c46", "#443068", "#664a90", "#8c6cb8", "#b89cdc", "#ece0fc"],
        "iris": ["#120a1e", "#3b1f5a", "#7c48a6", "#b98ae0", "#f0dcff"],
        "flame": ["#061418", "#0b2a33", "#114a55", "#1a6f78", "#2a9a9c", "#56c9c0", "#a6f2e2", "#e8fffa", "#ffffff"],
    },
    "_Drowned": {
        # 0.1 readability: a bloated ochre, not the green of the mire's bushes and lily pads.
        "slime": ["#141006", "#2e260c", "#54461a", "#7e6a2a", "#a89040", "#d8c070", "#fff4c0"],
        "bat": ["#0e0c14", "#1e1a2c", "#322c48", "#4a4266", "#6a6088", "#9a90b4", "#dcd6ec"],
        "iris": ["#0a1a14", "#1a4a38", "#2e8a64", "#7ad0a0", "#d8fff0"],
        "flame": ["#0c1406", "#1c2a0a", "#34440e", "#566618", "#7c8a26", "#a8b23a", "#d2d868", "#f0f4b0", "#ffffff"],
    },
    "_Ossuary": {
        # 0.1 readability: green ichor, not the tan of the bone walls and the dirt.
        "slime": ["#06140a", "#0c2a12", "#16481e", "#24702c", "#3ca040", "#80d060", "#e0ffc0"],
        "bat": ["#0e0a08", "#201812", "#38291e", "#54402e", "#735a42", "#9c8466", "#d4c2a4"],
        "iris": ["#1a0e04", "#4a2a0a", "#8a5a14", "#d4a040", "#fff0c0"],
        "flame": ["#100c14", "#241c2c", "#3c3048", "#5a4c66", "#7e7088", "#a89cae", "#d4cac8", "#f2eada", "#ffffff"],
    },
    "_Ashen": {
        "slime": ["#140404", "#300a06", "#561608", "#86280c", "#c04a14", "#f08a30", "#ffd890"],
        "bat": ["#120806", "#2a120c", "#4a2014", "#6e3020", "#9a4628", "#d06a38", "#ffb070"],  # 0.1: ember-lit, not soot on soot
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
# "pulse" makes its glowing voxels breathe in a slow travelling wave, "twinkle" flashes them one at a time (terrain).
# Ground cover, ground pieces and lights cast no shadow: thousands of small pieces, or glowing ones.

# Blades, dark root to light tip (tools/pixelart/lib/palette.mjs BLADE and STAGE_BLADES, plus a lit tip).
BLADES = {
    "": ["#2a4f40", "#36634c", "#4a7a58", "#62966a"],
    "_Drowned": ["#2a4a36", "#355a42", "#44704e", "#5a8a60"],
    "_Ossuary": ["#4a462e", "#6a6440", "#8a8456", "#a8a070"],
    "_Ashen": ["#332e31", "#463f42", "#5a5256", "#706668"],
    "_Frost": ["#4e4840", "#665e52", "#827a6a", "#a49c8a"],   # 0.1: frosted straw (pale blue blades read as XP gems)
}
STEM = ramp("#2a4f40", "#36634c", "#4a7a58")
REED = ramp("#4a6a3e", "#5a7a4a", "#6f9a5a", "#86b06a")
CATTAIL = ramp("#7a5636", "#5e4028", "#45301e")
SPORE = ramp("#bafff0", "#4fe0c8", "#1fa8a8", "#14707e")       # the wisps (palette.mjs)
FOXFIRE = ramp("#fff0b0", "#f0c860", "#c89030", "#8a5a1c")     # the mushrooms' glow (0.1: was the wisps' teal, the gem's colour)
FIREFLY = hexc("#b8e050")
FIRE = ramp("#ffd27a", "#ffb050", "#ff8a30", "#e0602a", "#b83a1c")  # flame core to tip; deep, the glow brightens them
COALS = ramp("#ff7a30", "#d8501e", "#982a16")
WAX = ramp("#f2ead8", "#ddd2b8", "#b8ab90")
GEM = {"upper": ["#c4fcf0", "#8af0dc", "#a6f6e6", "#74e6d2"], "lower": ["#4ad4c4", "#36bcb4", "#40c8bc", "#2aa8a4"]}  # 0.1: lighter, it read as the maps' teal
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
    """A ring of pale-stemmed mushrooms with glowing amber caps (the graveyard; teal is kept for the XP gem, 0.1)."""
    rng = np.random.default_rng(seed)
    v = VoxelVolume(18, 18, 9)
    for _ in range(4):
        x, y = 9 + rng.uniform(-5, 5), 9 + rng.uniform(-5, 5)
        h, r = int(rng.integers(2, 5)), rng.uniform(1.6, 3.2)
        v.box(x, x, y, y, 0, h, hexc("#cfd8c8"))
        cap = ellipsoid(v, x + 0.5, y + 0.5, h + 1.2, r, r, 1.6, FOXFIRE[2])
        zz = np.arange(v.H)[:, None, None]
        v.rgb[cap & (zz >= h + 2)] = FOXFIRE[1]
        v.emi |= cap
        v.set(x + 1, y, h + 2, FOXFIRE[0], emissive=True)             # a spot of light on top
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
    """An old thigh bone, two ribs and a small skull, half sunk in the grass. Weathered dull (0.1): bright white bits on
    the ground read as pickups."""
    v = VoxelVolume(18, 12, 5)
    v.box(2, 12, 3, 3, 0, 0, OLD_BONE[1])                               # the thigh bone and its knobs
    for x in (1, 13):
        v.box(x, x + 1, 2, 4, 0, 1, OLD_BONE[0])
    for i, x in enumerate((5, 8)):                                      # ribs
        for k in range(6):
            v.set(x + k * 0.4, 6 + k, 0, OLD_BONE[1 + i % 2])
    ellipsoid(v, 14.5, 8.5, 1.5, 2.6, 2.4, 2.1, OLD_BONE[0])            # the skull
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
    for y, x in zip(*np.nonzero(m)):                                    # 0.1: dark ice, pale streaks only on top
        v.set(x, y, 0, BLACK_ICE[1] if tone[y, x] < 0.55 else BLACK_ICE[0])   # (pale blue slabs read as XP gems)
        if tone[y, x] > 0.8:
            v.set(x, y, 1, ICE[2])
    rng = np.random.default_rng(seed + 2)
    for _ in range(3):                                                  # cracks
        x, y, a = rng.uniform(10, 34), rng.uniform(6, 20), rng.uniform(0, math.tau)
        for k in range(14):
            a += rng.uniform(-0.5, 0.5)
            x, y = x + math.cos(a), y + math.sin(a)
            if 0 <= int(x) < 44 and 0 <= int(y) < 26 and m[int(y), int(x)]:
                v.set(x, y, 0, BLACK_ICE[2])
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
    # 0.1 polish: calm mid stone only, three close shades, so the floor reads as one surface under the gates and the hero
    # (the light and the darkest stones made a loud checkerboard); a little moss.
    pal = np.array([STONE[2], STONE[2], PLAZA_MID, STONE[3], PLAZA_MID], np.uint8)
    v.occ[0] = keep
    v.rgb[0] = pal[stone_id % len(pal)]
    moss = keep & (noise((size, size), seed + 1, 3) < 0.05)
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
    if np.linalg.norm(u) < 1e-6:                                        # an upright crystal: any side will do
        u = np.cross(ax, [1.0, 0, 0])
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


# The Seeker Skull's bone (0.1): lighter than the boss's, so a small skull reads against the dark ground.
SEEKER_BONE = ramp("#fff6e0", "#eadfc0", "#cbbd96", "#9a8e70")
SEEKER_EYE = "#a46cf0"   # violet ghostfire in the sockets (glowing: deep, the glow lifts it)


def proj_seeker_skull() -> VoxelVolume:
    """The Seeker Skull: a bone skull flying face first (its face at the front, low y), two sockets burning violet, a
    nose hole and a row of teeth. Its ghostfire trail is a sprite (tools/pixelart/lib/projectiles.mjs)."""
    W, L, H = 13, 14, 12
    v = VoxelVolume(W, L, H)
    c = (W - 1) / 2
    cranium = ellipsoid(v, W / 2, 8.2, 7.0, 5.9, 6.0, 5.0, SEEKER_BONE[1])
    v.box(2, W - 3, 1, 6, 1, 5, SEEKER_BONE[1])                  # cheekbones and the upper jaw
    v.box(3, W - 4, 3, 7, 0, 0, SEEKER_BONE[2])                  # the lower jaw, tucked under
    paint(v, v.occ.copy(), SEEKER_BONE[:3], 431, bias=-0.35, cell=3)
    v.box(1, W - 2, 1, 2, 9, 9, SEEKER_BONE[0])                  # the brow, lit from above
    for (x0, x1) in ((2, 4), (W - 5, W - 3)):                          # the sockets: dark, a violet fire deep in each
        v.box(x0, x1, 0, 3, 6, 8, VOID)
        v.box(x0 + 1, x1 - 1, 0, 0, 7, 7, hexc(SEEKER_EYE), emissive=True)
    v.box(c, c, 0, 2, 4, 5, VOID)                                      # the nose
    for x in range(2, W - 2):                                          # the teeth
        v.set(x, 0, 2, SEEKER_BONE[0] if x % 2 else VOID)
        v.set(x, 0, 3, SEEKER_BONE[0] if x % 2 else SEEKER_BONE[2])
    return v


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


# ---------------------------------------------------------------- 0.0.7 the ash storm's ember
#
# An ember is its own thing, not a fireball: a lump of coal falling out of the smoke. Its crust is charred and lit by the
# moon, split by cracks that glow, and the face it falls on burns through white-hot; behind it a thin, ragged tail of
# flame tears into smoke. It lands with a splash of cinders and a puff of ash, and leaves a scorch that cools.

CHAR_EMBER = ramp("#5a464a", "#40323a", "#2c2228", "#1c1418")   # charred crust, light to dark: the moon lights it
ASH_PUFF = ramp("#b4aab0", "#948a92", "#766c76", "#5a525c")      # warmer than Fx_Puff's smoke: burnt, not misted


def falling_ember(seed: int) -> VoxelVolume:
    """The falling ember: a lumpy coal about half a unit across, its crust split by glowing cracks and its leading face
    white-hot, trailing a ragged tail of flame that ends in smoke. Head on the canvas centre (PINNED), tail back along
    +y like the projectiles, so Unity points it down its fall."""
    W, L, H = 14, 36, 14
    v = VoxelVolume(W, L, H)
    v.flick = np.full(v.occ.shape, -1.0, np.float32)
    px, py, pz = centres(v)
    c, hy = W / 2, 6.0
    rng = np.random.default_rng(seed)

    d = np.sqrt((px - c) ** 2 + ((py - hy) * 0.85) ** 2 + (pz - c) ** 2) + (noise(v.occ.shape, seed, 2) - 0.5) * 2.4
    head = d <= 5.0
    v.occ |= head
    paint(v, head, CHAR_EMBER, seed + 1, cell=2)
    cracks = head & (np.abs(noise(v.occ.shape, seed + 2, 2) - 0.5) < 0.15)
    face = head & (py < hy - 0.6)                                     # the side it falls on burns through
    hot = np.where(py < hy - 3.6, 0, np.where(py < hy - 2.0, 1, np.where(py < hy - 0.6, 2, 3)))  # white only at the tip
    glow = cracks | face
    v.emi |= glow
    v.rgb[glow] = np.array([hexc(h) for h in FIRE_RAMP], np.uint8)[hot[glow]]
    v.flick[glow] = np.where(face, 0.25, 0.6)[glow]

    # The tail: three thin tongues, twisting as they stream back, hot by the coal and cooling to smoke.
    tongue = np.full(v.occ.shape, 99.0)
    along = np.zeros(v.occ.shape)
    for k in range(3):
        ang = k * math.tau / 3 + rng.uniform(-0.5, 0.5)
        pts = []
        for j in range(7):
            s = j / 6
            swirl, rr = ang + s * 2.6, 2.0 + s * 2.6
            pts.append((c + math.cos(swirl) * rr, hy + 3 + s * (22 + k * 3), c + math.sin(swirl) * rr))
        f, s = tube_field(px, py, pz, pts, 2.4 - k * 0.4, 1.0, 0.12)
        better = f < tongue
        tongue = np.where(better, f, tongue)
        along = np.where(better, s, along)
    tail = (tongue <= 1.0) & ~head
    heat = (1 - along) * (1 - tongue * 0.35)
    idx = np.clip(((1 - heat) * (len(FIRE_RAMP) - 0.01)).astype(int), 1, len(FIRE_RAMP) - 1)
    v.occ |= tail
    v.emi |= tail
    v.rgb[tail] = np.array([hexc(h) for h in FIRE_RAMP], np.uint8)[idx[tail]]
    v.flick[tail] = np.round(np.clip(0.4 + along * 0.6, 0, 1)[tail] * 8) / 8
    smoke = tail & (along > 0.7)
    v.rgb[smoke] = np.array(ASH_PUFF, np.uint8)[np.clip(((along - 0.7) / 0.3 * 3.99).astype(int), 0, 3)[smoke]]
    v.emi &= ~smoke
    v.flick[smoke] = -1
    for _ in range(6):                                                # sparks shed along the tail
        v.set(c + rng.uniform(-4, 4), rng.uniform(10, 30), c + rng.uniform(-4, 4), hexc(FIRE_RAMP[1 + rng.integers(0, 2)]),
              emissive=True)
    return head_centred(v, hy)


def fx_cinder() -> VoxelVolume:
    """A flake of burning ash, three voxels across and one thick at its edge: a yellow heart in an orange rim, one
    corner gone black. Sheds from a falling ember and flies from its landing."""
    v = VoxelVolume(3, 3, 2)
    v.box(0, 2, 0, 2, 0, 0, hexc(FIRE_RAMP[3]), emissive=True)
    v.set(1, 1, 0, hexc(FIRE_RAMP[1]), emissive=True)
    v.set(1, 1, 1, hexc(FIRE_RAMP[2]), emissive=True)
    v.clear(0, 0, 0)
    v.set(2, 2, 0, CHAR_EMBER[2])
    return v


def fx_ash_puff() -> VoxelVolume:
    """A low, lumpy cloud of grey-brown ash, wider than tall, lit by the moon: the dust an ember throws up."""
    v = VoxelVolume(12, 12, 7)
    ellipsoid(v, 6, 6, 3.2, 5.6, 5.2, 3.0, ASH_PUFF[1])
    ellipsoid(v, 7.5, 5, 4.6, 3.0, 3.0, 2.3, ASH_PUFF[0])
    ellipsoid(v, 4, 7.5, 2.6, 3.2, 2.8, 2.2, ASH_PUFF[2])
    paint(v, v.occ, ASH_PUFF, 405, cell=2)
    return v


def fx_scorch(seed: int = 406) -> VoxelVolume:
    """A scorch one unit (24 voxels) across the radius, one voxel thick: char with a ragged edge, darkest in the middle,
    a few cracks still glowing out from the centre."""
    R = 24
    v = VoxelVolume(2 * R + 2, 2 * R + 2, 1)
    yy, xx = np.mgrid[0:v.L, 0:v.W]
    dx, dy = xx + 0.5 - (R + 1), yy + 0.5 - (R + 1)
    d = np.sqrt(dx ** 2 + dy ** 2)
    edge = R - 3 + noise((v.L, v.W), seed, 3) * 4.0
    disc = d <= edge
    v.occ[0] |= disc
    tone = np.clip((d / R) * 3 + (noise((v.L, v.W), seed + 1, 2) - 0.5) * 1.2, 0, 3).astype(int)
    v.rgb[0][disc] = np.array(CHAR_EMBER[::-1], np.uint8)[tone[disc]]   # darkest at the heart
    rng = np.random.default_rng(seed)
    for _ in range(7):                                                  # cracks still glowing
        a, x, y = rng.uniform(0, math.tau), 0.0, 0.0
        for step in range(int(rng.uniform(R * 0.35, R * 0.7))):
            a += rng.uniform(-0.45, 0.45)
            x, y = x + math.cos(a), y + math.sin(a)
            col = FIRE_RAMP[2] if step < 4 else FIRE_RAMP[3] if step < 9 else FIRE_RAMP[4]
            v.set(R + 1 + x, R + 1 + y, 0, hexc(col), emissive=True)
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
            ("Proj_SpiritOrb", proj_spirit_orb, ""), ("Proj_SeekerSkull", proj_seeker_skull, "")):
        add(name, builder, motion=motion)
        PINNED.add(name)
    add("Zone_HolyAura", zone_holy_aura)
    add("Zone_PoisonCloud", zone_poison_cloud, motion="sway")
    # The ash storm's ember (0.0.7): the falling coal (pinned like a projectile), its cinders, ash and scorch.
    add("FallingEmber", lambda: falling_ember(901), motion="flicker")
    PINNED.add("FallingEmber")
    add("Fx_Cinder", fx_cinder)
    add("Fx_AshPuff", fx_ash_puff)
    add("Fx_Scorch", fx_scorch)
    return models


MODELS.update(weapon_models())


# ---------------------------------------------------------------- 0.0.4 step 2: stage hazards
#
# One tile per terrain cell (one Unity unit across), which TerrainService lays out and MapDecorService draws, so what the
# player sees is exactly what slows, burns, slides or stops them. Every tile fills its whole footprint so neighbours join
# up; three variants each, turned a quarter at a time by the cell. Cliff columns are 2 px per voxel, 1.5 to 2.2 units
# tall, ragged on top so a wall of them reads as rock.
# Flat tiles (Version_0.1 map polish) are one voxel thick, 1 art px per voxel; Unity squashes them flat under the decals
# (PixelGrid.TerrainLayer), so auras, shadows and warning marks draw over them. Their glowing voxels breathe ("pulse":
# the Abbey's molten cracks) or flash one at a time ("twinkle": glints on water and ice). Each kind also has edge rims:
# a strip one cell long that Unity lays along every side of a patch that borders other ground (its front, canvas y = 2,
# on the cell's edge; a little of it spills past the edge so a patch's stair-step outline softens).

TILE = 24
RIM_CANVAS = TILE + 4          # the cell is canvas 2..25; the rim strip spills two voxels past its front edge
RIM_EDGE = 2                   # canvas row of the cell's front edge

# Ashen Abbey, smouldering crust: black plates, molten cracks between them (hot core, orange, a deep red halo).
CRUST = ramp("#3a2c30", "#2c2026", "#22181c", "#18111a")
MOLTEN = ramp("#ffd070", "#ff8a30", "#e0501c", "#8a2614")
# Frostfell Barrows, black ice: smooth glassy blues, one sheen and a hairline crack per tile, frost round the edge.
GLASS = ramp("#6f9ec4", "#6290b8", "#5583ac", "#4a77a0")
GLASS_SHEEN = hexc("#a8d2ee")
GLASS_CRACK = hexc("#3a6088")
FROST = ramp("#f4faff", "#dcefff", "#bcdcf4")
GLINT = hexc("#f4fbff")
# Drowned Chapel, shallow water: teal that reads at night, ripples a step lighter, pale glints, a foam shoreline.
SHALLOW = ramp("#3f8f98", "#37828c", "#30747f", "#2a6773")
RIPPLE = hexc("#5eaab0")
FOAM = ramp("#e2f4f2", "#bfe0e0", "#94c6c8")
WATER_SPARK = hexc("#c8f4f4")


def soft_noise(seed: int, cell: int, passes: int = 3) -> np.ndarray:
    """Smooth noise over one tile, 0..1: blocky noise blurred (wrapping), so tones flow instead of speckling."""
    a = noise((TILE, TILE), seed, cell).astype(np.float32)
    for _ in range(passes):
        a = (a + np.roll(a, 1, 0) + np.roll(a, -1, 0) + np.roll(a, 1, 1) + np.roll(a, -1, 1)) / 5
    return (a - a.min()) / max(1e-6, float(a.max() - a.min()))


def shade(v: VoxelVolume, tone: np.ndarray, pal) -> None:
    """Lays the tile's floor: each voxel the ramp step its tone picks (0 = the ramp's first colour)."""
    for y in range(TILE):
        for x in range(TILE):
            v.set(x, y, 0, pal[min(len(pal) - 1, int(tone[y, x] * len(pal)))])


def scatter_glints(v: VoxelVolume, rng, count: int, colour, x0: int = 1, x1: int = TILE - 1) -> None:
    for _ in range(count):
        x, y = rng.integers(x0, x1, 2)
        v.set(x, y, 0, colour, emissive=True)


def terrain_water(seed: int) -> VoxelVolume:
    """Shallow teal water: soft tones, two ripple arcs a step lighter, pale glints that twinkle (Drowned Chapel: slows)."""
    v = VoxelVolume(TILE, TILE, 1)
    shade(v, soft_noise(seed, 5), SHALLOW)
    rng = np.random.default_rng(seed + 1)
    for _ in range(2):
        cx, cy, r = rng.uniform(5, 19), rng.uniform(5, 19), rng.uniform(3, 6)
        a0 = rng.uniform(0, math.tau)
        for i in range(int(r * 2.2)):
            a = a0 + i / (r * 2.2) * 1.9
            v.set(cx + math.cos(a) * r, cy + math.sin(a) * r * 0.8, 0, RIPPLE)
    scatter_glints(v, rng, 5, WATER_SPARK)
    return v


def terrain_ash(seed: int) -> VoxelVolume:
    """Smouldering crust: black plates split by molten cracks that breathe (Ashen Abbey: burns everyone)."""
    v = VoxelVolume(TILE, TILE, 1)
    rng = np.random.default_rng(seed)
    seeds = rng.uniform(0, TILE, (4, 2))
    yy, xx = np.mgrid[0:TILE, 0:TILE] + 0.5
    d = []
    for sx, sy in seeds:                                  # toroidal distance, so plates run on over the tile's edge
        dx = np.abs(xx - sx); dx = np.minimum(dx, TILE - dx)
        dy = np.abs(yy - sy); dy = np.minimum(dy, TILE - dy)
        d.append(np.sqrt(dx * dx + dy * dy))
    d = np.sort(np.stack(d), axis=0)
    edge = d[1] - d[0] + (soft_noise(seed + 1, 3, 1) - 0.5) * 0.5     # 0 on a crack, a little ragged
    plate = np.argmin(np.stack([np.hypot(np.minimum(np.abs(xx - sx), TILE - np.abs(xx - sx)),
                                         np.minimum(np.abs(yy - sy), TILE - np.abs(yy - sy))) for sx, sy in seeds]), axis=0)
    tone = soft_noise(seed + 2, 4, 2)
    for y in range(TILE):
        for x in range(TILE):
            e = edge[y, x]
            if e < 0.45:
                v.set(x, y, 0, MOLTEN[1] if (x + y + plate[y, x]) % 5 else MOLTEN[0], emissive=True)
            elif e < 0.95:
                v.set(x, y, 0, MOLTEN[2], emissive=True)
            elif e < 1.35:
                v.set(x, y, 0, MOLTEN[3], emissive=True)
            else:
                step = min(3, int(tone[y, x] * 2.2 + (plate[y, x] % 3) * 0.6))
                v.set(x, y, 0, CRUST[step])
    for _ in range(int(rng.integers(0, 2))):              # now and then a molten pool welling up through a plate
        px, py = rng.integers(4, TILE - 4, 2)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if abs(dx) + abs(dy) < 2:
                    v.set(px + dx, py + dy, 0, MOLTEN[0] if dx == dy == 0 else MOLTEN[1], emissive=True)
    return v


def terrain_ice(seed: int) -> VoxelVolume:
    """Black ice, glassy: smooth blue tones, one soft sheen, a hairline crack, glints that twinkle (Frostfell: slide)."""
    v = VoxelVolume(TILE, TILE, 1)
    shade(v, soft_noise(seed, 6, 4), GLASS)
    rng = np.random.default_rng(seed + 3)
    x, y = rng.uniform(3, 9), rng.uniform(3, 9)            # the sheen: a short soft diagonal of light
    for i in range(int(rng.integers(8, 13))):
        v.set(x + i, y + i * 0.8, 0, GLASS_SHEEN)
        if i % 3:
            v.set(x + i + 1, y + i * 0.8, 0, GLASS[0])
    x, y, a = rng.uniform(5, 19), rng.uniform(5, 19), rng.uniform(0, math.tau)
    for _ in range(9):                                     # the crack
        a += rng.uniform(-0.5, 0.5)
        x, y = x + math.cos(a), y + math.sin(a)
        if 0 <= x < TILE and 0 <= y < TILE:
            v.set(x, y, 0, GLASS_CRACK)
    scatter_glints(v, rng, 4, GLINT)
    return v


def rim_strip(seed: int, inward: tuple[int, int], outward: tuple[int, int]):
    """The voxels of one edge strip: (x, y, depth) for each, depth 0 on the cell's edge, + inward, - past it."""
    rng = np.random.default_rng(seed)
    depth_in = np.clip(np.round(inward[0] + soft_noise(seed, 3, 1)[0] * (inward[1] - inward[0])), inward[0], inward[1])
    depth_out = np.clip(np.round(outward[0] + soft_noise(seed + 1, 3, 1)[0] * (outward[1] - outward[0])), outward[0], outward[1])
    x0, x1 = RIM_EDGE - int(rng.integers(0, 2)), RIM_EDGE + TILE + int(rng.integers(0, 2))
    cells = []
    for x in range(x0, x1):
        i = min(TILE - 1, max(0, x - RIM_EDGE))
        for d in range(-int(depth_out[i]), int(depth_in[i])):
            cells.append((x, RIM_EDGE + d, d))
    return cells, rng


def terrain_ash_rim(seed: int) -> VoxelVolume:
    """The ash's edge: a glowing seam where the crust meets the ground, and black crumbs spilling past it."""
    v = VoxelVolume(RIM_CANVAS, RIM_CANVAS, 1)
    cells, rng = rim_strip(seed, (2, 4), (0, 2))
    for x, y, d in cells:
        if d < 0:
            if rng.random() < 0.55:
                v.set(x, y, 0, CRUST[int(rng.integers(1, 4))])
        elif d == 0:
            v.set(x, y, 0, MOLTEN[1] if rng.random() < 0.75 else MOLTEN[0], emissive=True)
        elif d == 1:
            v.set(x, y, 0, MOLTEN[2], emissive=True)
        else:
            v.set(x, y, 0, MOLTEN[3], emissive=True)
    return v


def terrain_ice_rim(seed: int) -> VoxelVolume:
    """The ice's edge: white frost along it, thinning inward and dusting the ground past it, a glint or two."""
    v = VoxelVolume(RIM_CANVAS, RIM_CANVAS, 1)
    cells, rng = rim_strip(seed, (1, 4), (1, 2))
    for x, y, d in cells:
        keep = 0.6 if d < 0 else 1.0 if d < 2 else 0.45
        if rng.random() < keep:
            v.set(x, y, 0, FROST[0] if d <= 0 else FROST[min(2, d - 1)])
    for _ in range(2):
        x, y, _d = cells[int(rng.integers(0, len(cells)))]
        v.set(x, y, 0, GLINT, emissive=True)
    return v


def terrain_water_rim(seed: int) -> VoxelVolume:
    """The water's edge: a broken line of pale foam on the shore, a fringe inward, a glint."""
    v = VoxelVolume(RIM_CANVAS, RIM_CANVAS, 1)
    cells, rng = rim_strip(seed, (1, 3), (0, 2))
    for x, y, d in cells:
        keep = 0.5 if d < 0 else 0.85 if d == 0 else 0.4
        if rng.random() < keep:
            v.set(x, y, 0, FOAM[0] if d <= 0 else FOAM[min(2, d)])
    x, y, _d = cells[int(rng.integers(0, len(cells)))]
    v.set(x, y, 0, WATER_SPARK, emissive=True)
    return v


def fx_ring_foam() -> VoxelVolume:
    """A ripple: a flat ring one unit across the radius like fx_ring, pale foam, faintly glowing so it reads at night."""
    v = VoxelVolume(50, 50, 1)
    yy, xx = np.mgrid[0:50, 0:50]
    d = np.sqrt((xx + 0.5 - 25) ** 2 + (yy + 0.5 - 25) ** 2)
    band = (d >= 22.5) & (d <= 24.5)
    v.occ[0] |= band
    v.rgb[0][band] = hexc("#7fb8c0")
    v.rgb[0][band & (d >= 23.5)] = hexc("#e4f8f6")
    v.emi |= v.occ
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

    def look(name, builder, motion, pinned=False):
        models[name] = (builder, 1)
        LOOKS[name] = (motion, False)
        if pinned:
            PINNED.add(name)

    for i in range(3):
        look(f"Terrain_Water{i + 1}", lambda s=401 + i: terrain_water(s), "twinkle")
        look(f"Terrain_Ash{i + 1}", lambda s=411 + i: terrain_ash(s), "pulse")
        look(f"Terrain_Ice{i + 1}", lambda s=421 + i: terrain_ice(s), "twinkle")
        add(f"Terrain_Cliff{i + 1}", lambda s=431 + i, h=(18, 22, 26)[i]: terrain_cliff(h, s), ppv=2, shadow=True)
    for i in range(2):                                     # edge rims, pinned: the canvas centre is the cell's centre
        look(f"Terrain_WaterRim{i + 1}", lambda s=441 + i: terrain_water_rim(s), "twinkle", pinned=True)
        look(f"Terrain_AshRim{i + 1}", lambda s=451 + i: terrain_ash_rim(s), "pulse", pinned=True)
        look(f"Terrain_IceRim{i + 1}", lambda s=461 + i: terrain_ice_rim(s), "twinkle", pinned=True)
    look("Fx_Ring_Foam", fx_ring_foam, "")
    return models


MODELS.update(terrain_models())


# ---------------------------------------------------------------- 0.0.4 step 3: the stages' own monsters, chests, hazards
#
# Three monsters and a boss per stage, built at their final size (the game draws them at scale 1), 1 art px per voxel.
# Their parts are drawn with Part, in the rig's own axes around the part's joint (voxels: x right, y up, z AWAY from the
# camera, front -z), so each part's mesh offset (hang) and the sockets its children sit on come out exact instead of
# being measured off the trimmed model. Glowing colours are deep (the glow lifts them); the darkest ramp steps sit low
# and in the folds, which gives the ink outline. Motions follow the hero: strides gated Moving, breathing Idle, bobs,
# flaps and flames Always.

_BUILT: dict[str, VoxelVolume] = {}


def built(name: str) -> VoxelVolume:
    """Each model built once: the rigs below need their parts' sizes before main() exports them."""
    if name not in _BUILT:
        _BUILT[name] = MODELS[name][0]()
    return _BUILT[name]


class Part:
    """A voxel canvas drawn in a rig part's own axes around its joint at the origin (voxels: x right, y up, z away from
    the camera, so the front is -z). The bounds are the local box it covers. The shape helpers return masks over the
    voxel centres; put() colours one. sock() names a point a child part's joint sits on (in the same axes, so it is
    the child's joint as RigPart wants it)."""

    def __init__(self, x0: int, x1: int, y0: int, y1: int, z0: int, z1: int):
        self.x0, self.y0, self.z1 = x0, y0, z1
        self.v = VoxelVolume(x1 - x0, z1 - z0, y1 - y0)
        px, py, pz = centres(self.v)
        self.x, self.y, self.z = px + x0, pz + y0, z1 - py
        self.v.pivot = (float(-x0), float(z1), float(-y0))   # the joint, in canvas coordinates
        self.v.sockets = {}

    def cv(self, p):
        """A local point in canvas coordinates (x right, y front, z up)."""
        return (p[0] - self.x0, self.z1 - p[2], p[1] - self.y0)

    def ball(self, c, r) -> np.ndarray:
        rx, ry, rz = (r, r, r) if np.isscalar(r) else r
        return ((self.x - c[0]) / rx) ** 2 + ((self.y - c[1]) / ry) ** 2 + ((self.z - c[2]) / rz) ** 2 <= 1.0

    def boulder(self, c, r, power: float = 3.0) -> np.ndarray:
        """A rounded box: a superellipsoid, blockier as power grows."""
        return (np.abs((self.x - c[0]) / r[0]) ** power + np.abs((self.y - c[1]) / r[1]) ** power
                + np.abs((self.z - c[2]) / r[2]) ** power) <= 1.0

    def rod(self, a, b, r0: float, r1: float | None = None) -> np.ndarray:
        d, t = seg_dist(self.x, self.y, self.z, a, b)
        return d <= (r0 if r1 is None else r0 + (r1 - r0) * t)

    def chain(self, pts, r0: float, r1: float | None = None) -> np.ndarray:
        """A tube through the points, tapering from r0 to r1 along its whole length."""
        r1 = r0 if r1 is None else r1
        lens = np.cumsum([0.0] + [math.dist(a, b) for a, b in zip(pts, pts[1:])])
        m = np.zeros(self.x.shape, bool)
        for i in range(len(pts) - 1):
            d, t = seg_dist(self.x, self.y, self.z, pts[i], pts[i + 1])
            s = (lens[i] + t * (lens[i + 1] - lens[i])) / max(lens[-1], 1e-6)
            m |= d <= r0 + (r1 - r0) * s
        return m

    def blk(self, x0, x1, y0, y1, z0, z1) -> np.ndarray:
        return (self.x >= x0) & (self.x <= x1) & (self.y >= y0) & (self.y <= y1) & (self.z >= z0) & (self.z <= z1)

    def put(self, m: np.ndarray, col, emissive: bool = False) -> np.ndarray:
        mask_set(self.v, m, col, emissive)
        return m

    def tone(self, m: np.ndarray, colours, seed: int, bias: float = 0.0, cell: int = 2) -> None:
        """Paints the occupied voxels under m from a light-to-dark ramp (see paint)."""
        paint(self.v, m & self.v.occ, colours, seed, bias, cell)

    def cut(self, m: np.ndarray) -> None:
        self.v.occ &= ~m
        self.v.emi &= ~m

    def surface(self) -> np.ndarray:
        occ = self.v.occ
        pad = np.pad(occ, 1)
        inner = (pad[2:, 1:-1, 1:-1] & pad[:-2, 1:-1, 1:-1] & pad[1:-1, 2:, 1:-1] & pad[1:-1, :-2, 1:-1]
                 & pad[1:-1, 1:-1, 2:] & pad[1:-1, 1:-1, :-2])
        return occ & ~inner

    def face(self, x: float, y: float, col, emissive: bool = False) -> None:
        """Colours the front-most voxel of the column at local (x, y): eyes, mouths, keyholes."""
        xi, zi = int(math.floor(x - self.x0)), int(math.floor(y - self.y0))
        if 0 <= xi < self.v.W and 0 <= zi < self.v.H:
            ys = np.nonzero(self.v.occ[zi, :, xi])[0]
            if len(ys):
                self.v.rgb[zi, ys.max(), xi] = col
                self.v.emi[zi, ys.max(), xi] = emissive

    def flame(self, c, height: int, radius: float, seed: int, tongues: int) -> None:
        """A licking flame standing on local point c (see flame())."""
        x, y, z = self.cv(c)
        flame(self.v, x, y, int(round(z)), height, radius, seed, tongues)

    def sock(self, name: str, p) -> None:
        self.v.sockets[name] = [round(float(c), 3) for c in p]


def hang(model: str) -> list[float]:
    """A Part model's mesh offset: puts its joint (the Part's origin) on the rig joint. Unity centres the trimmed model
    on x and z and stands it on y = 0."""
    v = built(model)
    zs, ys, xs = np.nonzero(v.occ)
    w, l = xs.max() - xs.min() + 1, ys.max() - ys.min() + 1
    px, py, pz = v.pivot
    return [round(float(-(px - xs.min() - w / 2)), 3), round(float(-pz), 3), round(float((py - ys.min()) - l / 2), 3)]


def sock(model: str, key: str) -> list[float]:
    return built(model).sockets[key]


def rp(name: str, model: str, parent: int, joint, motions=()) -> dict:
    """A rig part whose model is a Part: its mesh offset comes from the model."""
    return part(name, model, parent, joint, hang(model), motions)


def cracks(p: Part, seed: int, count: int, colours, steps: int = 6, step: float = 2.2) -> None:
    """Glowing cracks wandering over the surface: ember seams in charred stone and coal."""
    rng = np.random.default_rng(seed)
    surf = p.surface()
    pts = np.stack([p.x[surf], p.y[surf], p.z[surf]], 1)
    if not len(pts):
        return
    for i in range(count):
        a = pts[int(rng.integers(0, len(pts)))]
        d = rng.normal(size=3)
        d[1] *= 1.6
        for _ in range(steps):
            d = d / (np.linalg.norm(d) or 1) + rng.normal(size=3) * 0.5
            b = a + d / (np.linalg.norm(d) or 1) * step
            b = pts[np.argmin(((pts - b) ** 2).sum(1))]                   # stay on the surface
            p.put(p.rod(tuple(a), tuple(b), 0.75) & surf, colours[i % len(colours)], True)
            a = b


GLOW_TEAL = ramp("#c8fff4", "#6ae8d4", "#2ab8b0", "#14808a")          # spirit light, deep: the glow lifts it
WET_ROBE = ramp("#5c746e", "#465a56", "#34443f", "#1e2826")
DROWNED = ramp("#b8c4aa", "#8e9e88", "#687868", "#44504a")             # waterlogged skin
VEIL = ramp("#6e8480", "#52645f", "#3a4846", "#222c2c")
BOG_MUD = ramp("#6e6a4a", "#545036", "#3c3a28", "#24221a")
GHOUL = ramp("#9aa88a", "#76866c", "#566450", "#363e32")
CROW = ramp("#5e4c74", "#40345a", "#2a2240", "#16121e")
CROW_SHEEN = hexc("#7a6a9e")
ROYAL = ramp("#7e5a80", "#604266", "#46304c", "#2a1c30")
RAG = ramp("#6e5a46", "#54442f", "#3c3022", "#241c14")
GILT = ramp("#f0c040", "#d8901c", "#8a5410")                          # gold that does not glow
ABBOT = ramp("#6e3a32", "#52292a", "#3a1e20", "#201214")
STOLE = ramp("#c0a060", "#9a7a44", "#6e5430")
WOLF = ramp("#9ca8c0", "#76849e", "#56627c", "#363e54")
RUST = ramp("#a0603a", "#7a4630", "#583224", "#36201a")
COLD_BONE = ramp("#e4e8ee", "#bcc4d0", "#8e98a8", "#5e6676")
GRAVE_CLOTH = ramp("#5a6478", "#424a5c", "#2e3444", "#1a1e2a")
SILVER = ramp("#c4c8d4", "#9a9eac", "#727684")
DARK = hexc("#140e14")                                                # the dark behind ribs and inside hoods
EYE_TEAL = hexc("#2ab8b0")
EYE_EMBER = hexc("#f06a28")
EYE_ICE = hexc("#3f9ce0")
EYE_BILE = hexc("#9ab42a")
EYE_CROW = hexc("#d8401c")
RUBY = hexc("#c82838")


def mail(p: Part, m: np.ndarray, seed: int) -> None:
    """Chain mail: a checker of iron with rust in it."""
    p.put(m, IRON[1])
    p.put(m & ((np.floor(p.x) + np.floor(p.y) + np.floor(p.z)) % 2 == 0), IRON[2])
    p.put(m & (noise(m.shape, seed, 2) < 0.25), RUST[2])


# ---- Drowned Chapel: LanternWisp, BogCrawler, DrownedMonk, BellMatron (boss)

def lantern_cage(seed: int) -> VoxelVolume:
    """An iron lantern hanging from its ring, open-sided so the spirit flame shows, green with verdigris."""
    p = Part(-7, 7, -21, 1, -7, 7)
    x, y, z = p.x, p.y, p.z
    sq = np.maximum(np.abs(x), np.abs(z))
    ring = np.hypot(np.hypot(x, y + 1.8) - 1.6, z) <= 0.75
    roof = (y >= -7) & (y <= -3.5) & (sq <= 2.2 + (-3.5 - y) * 1.25)
    rim = (sq <= 6.6) & (y >= -8.2) & (y <= -7)
    posts = (np.abs(x) >= 4.6) & (np.abs(z) >= 4.6) & (sq <= 6.2) & (y >= -17) & (y <= -8)
    bars = ((np.abs(x) <= 0.6) | (np.abs(z) <= 0.6)) & (sq >= 4.8) & (sq <= 6.0) & (y >= -17) & (y <= -8)
    band = (sq >= 4.8) & (sq <= 6.2) & (y >= -13) & (y <= -12)
    base = (sq <= 6.6) & (y >= -18.6) & (y <= -17)
    foot = (sq <= 3.6 - (-18.6 - y) * 0.9) & (y < -18.6)
    p.put(ring | roof | p.ball((0, -3.2, 0), 1.4) | rim | posts | bars | band | base | foot, IRON[1])
    p.tone(p.v.occ, IRON, seed)
    p.put(rim | (base & (y > -17.9)), IRON[0])
    speckle(p.v, VERDIGRIS[1:], 0.14, seed + 1)
    p.put((sq <= 4.4) & (y > -17.9) & (y < -17), GLOW_TEAL[3], True)   # spirit light pooled on the floor
    p.sock("flame", (0, -17, 0))
    p.sock("tail", (0, -19.5, 0))
    return p.v


def spirit_flame(seed: int, h: int = 10, r: float = 3.6) -> VoxelVolume:
    """The lost soul in the lantern: a teal teardrop of light, white at the heart, with two dark eyes."""
    p = Part(-5, 5, 0, h + 1, -5, 5)
    rng = np.random.default_rng(seed)
    t = p.y / h
    prof = r * np.sin(np.pi * np.clip(t * 0.9 + 0.12, 0, 1)) ** 0.8 * np.clip(1 - t, 0, 1) ** 0.35
    d = np.hypot(p.x, p.z)
    m = (d <= prof) & (t >= 0) & (t <= 1)
    for _ in range(3):                                                  # licks past the tip
        a, off, top = rng.uniform(0, math.tau), rng.uniform(0.8, 1.6), rng.uniform(0.75, 1.05)
        k = np.clip(t / top, 0, 1)
        m |= (t <= top) & (np.hypot(p.x - math.cos(a) * off * (1 - k * 0.5), p.z - math.sin(a) * off * (1 - k * 0.5))
                           <= 1.2 * (1 - k) ** 0.8 + 0.1)
    heat = 1 - t * 0.8 - d / r * 0.6
    idx = np.clip(((1 - heat) * 4).astype(int), 0, 3)
    p.put(m, GLOW_TEAL[2], True)
    p.v.rgb[m] = np.array(GLOW_TEAL, np.uint8)[idx[m]]
    for ex in (-1.5, 1.5):
        for ey in (3.5, 4.5):
            p.face(ex, ey, hexc("#08282c"))
    return p.v


def wisp_tail(seed: int) -> VoxelVolume:
    """A trail of spirit light curling down and back under the lantern: it floats."""
    p = Part(-4, 4, -9, 1, -3, 9)
    pts = [(0, 0, 0), (0.3, -3, 2), (-0.8, -5.5, 4.5), (0.6, -7.5, 7.5)]
    p.put(p.chain(pts, 2.4, 0.6), GLOW_TEAL[2], True)
    p.put(p.chain(pts, 1.3, 0.3), GLOW_TEAL[1], True)
    p.put(p.v.occ & (p.z > 5), GLOW_TEAL[3], True)
    return p.v


def crawler_body(seed: int) -> VoxelVolume:
    """A low, wide pancake of bog mud with pseudopods round its edge, algae on top, a dark grin and two bilious eyes."""
    p = Part(-18, 18, 0, 10, -16, 16)
    rng = np.random.default_rng(seed)
    wob = (noise(p.v.occ.shape, seed, 4) - 0.5) * 0.12
    r = np.hypot(p.x / 16.0, p.z / 14.0) + wob
    m = (p.y <= 8.0 * np.clip(1 - np.clip(r, 0, None) ** 2.4, 0, 1) ** 0.55) & (r <= 1.0)
    for k in range(7):                                                  # pseudopods reaching out
        a = k / 7 * math.tau + rng.uniform(-0.25, 0.25)
        m |= p.ball((math.cos(a) * 14.5, 1.0, math.sin(a) * 12.5), (3.4, 2.6, 3.4))
    p.put(m, BOG_MUD[1])
    p.tone(m, BOG_MUD, seed, bias=0.05)
    speckle(p.v, ALGAE, 0.4, seed + 2, top_only=True)
    for x in np.arange(-5.5, 6):                                       # the grin, with a few teeth
        p.face(x, 2.5, DARK)
        if int(x) % 2:
            p.face(x, 3.5, BONE_DARK[1])
    for ex in (-4.5, -3.5, 3.5, 4.5):
        for ey in (5.5, 6.5):
            p.face(ex, ey, EYE_BILE, True)
    p.sock("hump", (0, 4.5, 3.5))
    return p.v


def crawler_hump(seed: int) -> VoxelVolume:
    """The crawler's back: a mossy dome bristling with thorn spines and two glowing spore bubbles."""
    p = Part(-11, 11, -1, 13, -10, 10)
    m = p.ball((0, 0, 0), (9.5, 7.5, 8.5)) & (p.y >= -1)
    p.put(m, BOG_MUD[1])
    p.tone(m, BOG_MUD, seed, bias=-0.15)
    speckle(p.v, ALGAE, 0.55, seed + 1, top_only=True)
    rng = np.random.default_rng(seed + 2)
    for k in range(9):
        a, rr = k * 2.4 + rng.uniform(-0.3, 0.3), rng.uniform(1.5, 7.0)
        bx, bz = math.cos(a) * rr, math.sin(a) * rr * 0.9
        by = 7.5 * math.sqrt(max(0.0, 1 - (rr / 9.5) ** 2)) - 0.8
        tip = (bx * 1.15, by + rng.uniform(3.2, 4.8), bz * 1.1 + 1.2)
        p.put(p.rod((bx, by, bz), tip, 1.25, 0.35), THORN[1])
        p.put(p.rod((bx, by, bz), tip, 1.25, 0.35) & p.ball(tip, 1.8), BONE_DARK[1])
    for c in ((-3.5, 6.0, -3.0), (4.0, 5.0, 2.0)):
        p.put(p.ball(c, 1.2) & p.surface(), hexc("#5a9a48"), True)
    return p.v


def monk_robe(seed: int) -> VoxelVolume:
    """A drowned monk's habit: a stooped bell of sodden cloth, a rope belt, algae climbing the ragged hem."""
    p = Part(-11, 11, 0, 31, -10, 10)
    x, y, z = p.x, p.y, p.z
    k = y / 30
    rx = np.maximum((10 - 4 * k ** 1.2) * np.sqrt(np.clip(1 - np.clip(y - 25, 0, None) ** 2 / 49, 0, 1)), 0.01)
    zc = -2.0 * k ** 2
    ang = np.arctan2(z - zc, x)
    m = ((x / rx) ** 2 + ((z - zc) / (rx * 0.8)) ** 2 <= 1) & (y >= 1.2 + 1.2 * np.sin(ang * 7 + 1.3) + 0.8 * np.sin(ang * 3))
    p.put(m, WET_ROBE[1])
    p.tone(m, WET_ROBE, seed, bias=0.05)
    p.put(m & (np.sin(ang * 9) > 0.75) & (y < 24), WET_ROBE[2])           # folds
    p.put(m & (np.abs(x) < 0.6) & (z < zc) & (y < 16), WET_ROBE[3])       # the habit's front seam
    p.tone(m & (y < 9) & (noise(m.shape, seed + 2, 2) < 0.55 - y / 20), ALGAE[1:] + [WET_ROBE[3]], seed + 3)
    rng = np.random.default_rng(seed + 4)
    for _ in range(9):                                                   # algae trickling down
        a = rng.uniform(-math.pi, math.pi)
        p.put(m & (np.abs(np.angle(np.exp(1j * (ang - a)))) < 0.09) & (y < rng.uniform(8, 17)), ALGAE[2])
    belt = ((x / (rx + 0.9)) ** 2 + ((z - zc) / (rx * 0.8 + 0.9)) ** 2 <= 1) & (y >= 16.5) & (y <= 18)
    p.put(belt, THORN[0])
    p.put(p.rod((0.5, 17, -7.6), (1.2, 10, -8.2), 0.8), THORN[0])          # the knotted end
    p.put(p.ball((1.2, 10, -8.2), 1.1), THORN[1])
    p.sock("head", (0, 29.5, -2.2))
    p.sock("armL", (-6.0, 27.5, -1.6))
    p.sock("armR", (6.0, 27.5, -1.6))
    return p.v


def cowl(seed: int, cloth, inner, eye, tip, mouth=None, chin=None) -> VoxelVolume:
    """A deep hood with the face lost in shadow and two glowing eyes: the drowned monk's (its point drooping down the
    back) and the burning abbot's (pointing up). mouth: a glowing slit; chin: a pale chin in the shadow."""
    p = Part(-7, 7, -1, 16, -9, 9)
    m = p.ball((0, 5.5, 0.5), (6, 6.2, 6.4)) | p.rod(tip[0], tip[1], 2.6, 0.9)
    p.put(m, cloth[1])
    p.tone(m, cloth[:3], seed, bias=-0.2, cell=3)
    hole = m & (p.z < -2.5) & (np.abs(p.x) < 3.6) & (p.y > 0.4) & (p.y < 8.6)
    p.put(m & ~hole & (p.z < -1.5) & (np.abs(p.x) < 5) & (p.y < 10), cloth[0])  # the lit rim round the face
    p.put(hole, inner)
    if chin:
        for x in (-1.5, -0.5, 0.5, 1.5):
            p.face(x, 1.5, chin)
    if mouth:
        for x in (-1.5, -0.5, 0.5, 1.5):
            p.face(x, 2.5, mouth, True)
    for x in (-2.5, -1.5, 1.5, 2.5):
        p.face(x, 5.5, eye, True)
    return p.v


def monk_sleeve(seed: int, side: int) -> VoxelVolume:
    """A sodden sleeve hanging from the shoulder, widening to the cuff, a pale drowned hand in it."""
    s = side
    p = Part(-5, 5, -16, 3, -6, 5)
    pts = [(0, 0, 0), (0.4 * s, -6, -0.5), (0.6 * s, -11, -1.8)]
    sl = p.chain(pts, 2.3, 3.1)
    p.put(sl, WET_ROBE[1])
    p.tone(sl, WET_ROBE, seed)
    p.put(sl & (p.y < -9.5) & (noise(sl.shape, seed, 2) < 0.4), ALGAE[1])
    hand = p.ball((0.6 * s, -12.8, -2.4), (1.5, 1.8, 1.5))
    p.put(hand, DROWNED[1])
    p.tone(hand, DROWNED, seed + 1)
    return p.v


def matron_bell(seed: int) -> VoxelVolume:
    """The Bell Matron's skirt: a great chapel bell, bronze streaked with verdigris from its bands, cracked at the lip."""
    p = Part(-23, 23, -41, 2, -23, 23)
    d = -p.y
    dc = np.clip(d, 0, 40)
    rr = np.hypot(p.x, p.z)
    r = np.where(dc < 4, 9 + 4 * np.sqrt(dc / 4),
                 np.where(dc < 30, 13 + 3 * (np.clip(dc - 4, 0, 26) / 26) ** 1.5,
                          np.where(dc < 37, 16 + 5 * (np.clip(dc - 30, 0, 7) / 7) ** 1.6, 21.5 - 0.5 * (dc - 37) / 3)))
    bands = ((d >= 5) & (d <= 6.2)) | ((d >= 30.5) & (d <= 31.7)) | ((d >= 35.4) & (d <= 36.4))
    m = (rr <= r + bands * 1.0) & (d >= -1.2) & (d <= 40)
    m &= (d >= 0) | (rr <= 9)                                           # the crown's lid, where her waist comes out
    p.put(m, BRONZE[1])
    p.tone(m, BRONZE, seed, bias=0.05, cell=3)
    p.put(m & bands & (rr > r - 0.4), BRONZE[0])
    surf = p.surface()
    ang = np.arctan2(p.z, p.x)
    rng = np.random.default_rng(seed + 1)
    for _ in range(26):                                                 # verdigris running down from the bands
        a, d0 = rng.uniform(-math.pi, math.pi), float(rng.choice([1.0, 6.5, 6.5, 32.0, 37.0]))
        d1, w = d0 + rng.uniform(4, 15), rng.uniform(0.05, 0.11)
        run = (d >= d0) & (d <= d1)
        p.put(surf & run & (np.abs(np.angle(np.exp(1j * (ang - a)))) < w * (1 - (d - d0) / (d1 - d0) * 0.6)),
              VERDIGRIS[int(rng.integers(0, 3))])
    speckle(p.v, VERDIGRIS, 0.16, seed + 3)
    p.put(m & (d > 33) & (noise(m.shape, seed + 4, 2) < 0.25), ALGAE[1])
    p.put(p.chain([(-4, -40, -21.5), (-2, -35, -19), (-3, -31, -16.5), (0.5, -26, -15.5)], 1.0) & surf, DARK)  # a crack
    return p.v


def matron_torso(seed: int) -> VoxelVolume:
    """A gaunt drowned woman rising from the bell: shrivelled belly, ribs under grey skin, a sodden shawl, a bell pendant."""
    p = Part(-13, 13, -3, 31, -9, 9)
    x, y, z = p.x, p.y, p.z
    cage = p.ball((0, 15.5, 0.5), (7.2, 7.5, 5.2))
    body = (p.ball((0, 4, 0.5), (4.8, 8, 3.8)) & (y >= -3)) | cage | p.rod((-9, 24.2, 0.8), (9, 24.2, 0.8), 2.1) \
        | p.rod((0, 23, 1.2), (0, 30, 0.4), 1.8) | p.rod((0, -2, 2.6), (0, 26, 3.2), 1.5)
    p.put(body, DROWNED[1])
    p.tone(body, DROWNED, seed, bias=-0.1)
    shell = cage & ~p.ball((0, 15.5, 0.5), (5.8, 6.2, 3.9))
    ribs = shell & (y > 9) & (y < 21.5) & (np.abs(x) > 1.2)
    p.put(ribs & (np.floor(y) % 2 == 1), DROWNED[3])
    p.put(ribs & (np.floor(y) % 2 == 0), DROWNED[0])
    shawl = (p.ball((0, 19, 1.5), (10.6, 10, 7.6)) & (z > 1.0) & (y > 11 + 2.5 * np.abs(np.sin(x * 0.9)))) \
        | p.ball((-8, 23.5, 0.6), (3.4, 3.2, 3.6)) | p.ball((8, 23.5, 0.6), (3.4, 3.2, 3.6))
    p.put(shawl, VEIL[1])
    p.tone(shawl, VEIL, seed + 1)
    p.put(p.chain([(-4, 23, -3.6), (0, 18.6, -5.6), (4, 23, -3.6)], 0.6), VERDIGRIS[2])
    p.put(p.ball((0, 17, -5.8), 1.5), VERDIGRIS[1])
    p.put(p.ball((0, 16.2, -6.4), 0.8), GLOW_TEAL[2], True)
    p.sock("head", (0, 29.5, 0.4))
    p.sock("armL", (-9.8, 24.2, 0.8))
    p.sock("armR", (9.8, 24.2, 0.8))
    return p.v


def matron_head(seed: int) -> VoxelVolume:
    """A drowned woman's skull-thin face under a veil and a verdigris circlet, her eyes burning teal."""
    p = Part(-8, 8, -1, 17, -8, 9)
    head = p.ball((0, 6.5, 0), (5, 6.5, 5.4)) | p.ball((0, 2.5, -1.6), (3.4, 2.6, 3.4))
    p.put(head, DROWNED[0])
    p.tone(head, DROWNED[:3], seed, bias=-0.3)
    for x in (-3.5, -2.5, -1.5, 1.5, 2.5, 3.5):
        for yy in (5.5, 6.5, 7.5):
            p.face(x, yy, DARK)
    for x in (-2.5, -1.5, 1.5, 2.5):
        p.face(x, 6.5, EYE_TEAL, True)
    p.face(-0.5, 4.5, DARK)
    p.face(0.5, 4.5, DARK)
    for x in (-2.5, -1.5, -0.5, 0.5, 1.5, 2.5):
        p.face(x, 2.5, DARK if x in (-0.5, 0.5) else DROWNED[0])
        p.face(x, 1.5, DROWNED[2])
    veil = p.ball((0, 7, 0.6), (6.6, 8, 6.8)) & ~p.ball((0, 7, 0.6), (5.4, 6.8, 5.6)) & (p.y > 1) \
        & ~((p.z < -1.5) & (p.y < 11.5) & (np.abs(p.x) < 4.8))
    p.put(veil, VEIL[1])
    p.tone(veil, VEIL, seed + 1, bias=-0.1)
    p.put(veil & (p.y >= 10.6) & (p.y <= 12) & (p.z < 1.5), VERDIGRIS[0])
    p.put(p.ball((0, 11.5, -6.6), 1.0) & p.v.occ, GLOW_TEAL[2], True)
    p.sock("veil", (0, 12, 4.5))
    return p.v


def matron_veil(seed: int) -> VoxelVolume:
    """The long veil hanging down her back, torn at the hem: it streams behind her."""
    p = Part(-9, 9, -26, 1, -2, 10)
    x, y, z = p.x, p.y, p.z
    t = np.clip(-y / 24, 0, 1)
    zc = 1 + 3 * t ** 1.3 + 0.04 * x ** 2
    bottom = 21 + 2.5 * np.sin(x * 1.3) + 1.5 * np.sin(x * 0.5 + 1)
    m = (np.abs(x) <= 5.5 + 3.5 * t) & (np.abs(z - zc) <= 0.9) & (y <= 0.5) & (-y <= bottom)
    m &= ~((noise(m.shape, seed, 2) < 0.1) & (t > 0.5))
    p.put(m, VEIL[1])
    p.tone(m, VEIL, seed)
    return p.v


def matron_arm(seed: int, side: int) -> VoxelVolume:
    """A long, starved arm reaching forward, rags at the shoulder, black-nailed fingers."""
    s = side
    p = Part(-10, 10, -38, 3, -17, 5)
    el, wr = (2.5 * s, -15, -1.5), (2 * s, -27, -8)
    arm = p.rod((0, 0, 0), el, 1.9, 1.4) | p.rod(el, wr, 1.4, 1.1) | p.ball(el, 1.7) \
        | p.ball((2 * s, -28.6, -9), (1.6, 1.9, 1.4))
    p.put(arm, DROWNED[1])
    p.tone(arm, DROWNED, seed)
    for fx in (-1.5, -0.5, 0.5, 1.5):
        tip = (2 * s + fx * 1.3, -35 + abs(fx) * 1.0, -12.5 - (1.5 - abs(fx)) * 0.8)
        f = p.rod((2 * s + fx * 0.6, -29, -9.4), tip, 0.75, 0.55)
        p.put(f, DROWNED[2])
        p.put(f & p.ball(tip, 1.5), BONE_DARK[3])
    rag = p.rod((0, 0, 0), (1 * s, -6, -0.6), 2.9, 2.6) & ~arm & (p.y > -6.5 + 2 * np.abs(np.sin(p.x * 1.7 + p.z)))
    p.put(rag, VEIL[2])
    p.tone(rag, VEIL[1:], seed + 1)
    return p.v


# ---- Ossuary Hills: BoneArcher, ShieldGhoul, CarrionCrow, OssuaryKing (boss)

def skel_leg(bone, seed: int, s: float = 1.0) -> VoxelVolume:
    """A skeleton's leg from the hip: thigh bone, knobbed knee, shin, a flat foot with its toes forward."""
    L = 14 * s
    p = Part(-3, 3, -int(math.ceil(L)), 2, -6, 4)
    knee, ankle = (0, -0.5 * L, -0.6 * s), (0, -0.93 * L, 0.3)
    m = p.rod((0, 0, 0), knee, 1.0 * s) | p.rod(knee, ankle, 0.95 * s) | p.ball(knee, 1.7 * s) \
        | p.ball((0, -0.3, 0), 1.5 * s) | p.rod((0, -L + 0.6, 0.6), (0, -L + 0.6, -3.4 * s), 0.95 * s)
    p.put(m, bone[1])
    p.tone(m, bone, seed, bias=-0.15)
    return p.v


def skel_body(bone, seed: int, s: float = 1.0, kind: str = "archer") -> VoxelVolume:
    """A skeleton from the hips up: pelvis, spine, a ribcage with the dark showing between its ribs, collarbones.
    kind "archer": a ragged loincloth and a quiver of black-fletched arrows on the back. "guard": a mail skirt, a
    rusted breastplate and a pauldron."""
    p = Part(-11, 11, -3, int(16 * s) + 1, -8, 9)
    cc, cr = (0, 8.6 * s, 0.2), (5.2 * s, 4.8 * s, 3.6 * s)
    cage = p.ball(cc, cr)
    hollow = p.ball(cc, tuple(r - 1.2 for r in cr))
    m = p.ball((0, 1.2 * s, 0), (4.4 * s, 1.9 * s, 2.6 * s)) | p.rod((0, 1 * s, 1.6 * s), (0, 13.5 * s, 1.6 * s), 1.0 * s) \
        | cage | p.rod((-6.4 * s, 13.2 * s, 0.3), (6.4 * s, 13.2 * s, 0.3), 1.0 * s)
    p.put(m, bone[1])
    p.tone(m, bone, seed, bias=-0.2)
    p.put(hollow & cage, DARK)
    p.put(cage & ~hollow & (np.floor(p.y / s) % 2 == 1) & (np.abs(p.x) > 1.1) & (p.y > 5.5 * s) & (p.y < 12.4 * s), DARK)
    p.put(cage & (np.abs(p.x) <= 1.0) & (p.z < -2), bone[0])            # the breastbone
    if kind == "archer":
        for z0, z1 in ((-3.8, -2.4), (2.4, 3.8)):
            flap = p.blk(-2.6, 2.6, -2.5, 2.4, z0, z1) & (p.y > -2.5 + np.abs(np.sin(p.x * 2.3)) * 1.6)
            p.put(flap, RAG[1])
            p.tone(flap, RAG, seed + 1)
        q = p.rod((2.8, 3.5, 4.8), (-2.4, 13, 5.4), 1.7)
        p.put(q, WOOD[1])
        p.tone(q, WOOD, seed + 2)
        p.put(p.rod((-5.4, 12.6, -2.6), (4.0, 3.6, -2.8), 0.6), RAG[2])  # the quiver's strap across the chest
        for k in (-1, 0, 1):
            base = (-2.4 + k * 1.0, 13.0, 5.4)
            tip = (base[0] + k * 0.6 - 0.6, 16.4, 5.9)
            p.put(p.rod(base, tip, 0.8), CROW[1 + (k == 0)])
    else:
        sk = p.ball((0, 1.4 * s, 0.2), (5.4 * s, 4.2 * s, 4.0 * s)) & ~p.ball((0, 1.4 * s, 0.2), (4.3 * s, 3.8 * s, 2.9 * s))
        sk &= (p.y < 3.8 * s) & (p.y > -2.8 + np.abs(np.sin(p.x * 1.3 + p.z)) * 1.4)
        mail(p, sk, seed + 3)
        plate = p.ball((0, 9.8 * s, -0.4), (5.8 * s, 4.4 * s, 4.1 * s)) & (p.z < -0.6) & (p.y > 6.8 * s)
        p.put(plate, IRON[1])
        p.tone(plate, [IRON[0], IRON[1], RUST[1], IRON[2], RUST[2]], seed + 4)
        pd = p.ball((6.8 * s, 13.8 * s, 0.3), (2.9 * s, 2.3 * s, 3.1 * s))
        p.put(pd, IRON[1])
        p.tone(pd, [IRON[0], RUST[1], IRON[2]], seed + 5)
        speckle(p.v, SNOW, 0.12, seed + 6, top_only=True)
    p.sock("legL", (-2.6 * s, 0.6 * s, 0))
    p.sock("legR", (2.6 * s, 0.6 * s, 0))
    p.sock("armL", (-6.8 * s, 13.2 * s, 0.3))
    p.sock("armR", (6.8 * s, 13.2 * s, 0.3))
    p.sock("head", (0, 14 * s, 0.6))
    return p.v


def skel_head(bone, seed: int, eye, s: float = 1.0, kind: str = "archer") -> VoxelVolume:
    """A skull with glowing pinpoint eyes. kind "archer": a ragged cowl round the back; "guard": a rusted iron
    spangenhelm with a nose guard, cheek plates and a spike."""
    p = Part(-7, 7, -1, int(14 * s) + 1, -7, 8)
    m = p.ball((0, 6 * s, 0.4), (4.4 * s, 4.5 * s, 4.6 * s)) | p.ball((0, 3.8 * s, -1.6 * s), (3.6 * s, 2.2 * s, 3.0 * s)) \
        | p.ball((0, 1.6 * s, -1.8 * s), (2.8 * s, 1.6 * s, 2.6 * s))
    p.put(m, bone[1])
    p.tone(m, bone, seed, bias=-0.25, cell=3)
    ey = math.floor(5.6 * s) + 0.5
    for x in (-2.5, -1.5, 1.5, 2.5):
        p.face(x, ey, DARK)
        p.face(x, ey + 1, DARK)
    p.face(-1.5, ey, eye, True)
    p.face(1.5, ey, eye, True)
    p.face(-0.5, ey - 1.5, DARK)
    p.face(0.5, ey - 1.5, DARK)
    for x in (-1.5, -0.5, 0.5, 1.5):
        p.face(x, math.floor(2.4 * s) + 0.5, bone[0] if x in (-1.5, 0.5) else bone[3])
    if kind == "archer":
        hood = p.ball((0, 5.6 * s, 0.6), (5.4 * s, 5.4 * s, 5.6 * s)) & ~m & (p.z > -0.8) & (p.y > 0.5)
        hood &= p.y < 9.6 * s - np.clip(p.z, 0, None) * 0.4
        p.put(hood, RAG[1])
        p.tone(hood, RAG, seed + 1)
    else:
        hc = (0, 6 * s + 0.3, 0.4)
        helm = p.ball(hc, (5.4 * s, 5.4 * s, 5.6 * s)) & (p.y > 6.6 * s)
        p.put(helm, IRON[1])
        p.tone(helm, [IRON[0], IRON[1], RUST[1], IRON[2], RUST[2]], seed + 1)
        p.put(helm & (p.y < 7.8 * s), IRON[2])                          # the brow band
        p.put(p.rod((0, 7.8 * s, -5.6 * s), (0, 4.4 * s, -5.4 * s), 0.8), IRON[1])
        cheeks = p.ball(hc, (5.4 * s, 5.4 * s, 5.6 * s)) & (np.abs(p.x) > 3.3 * s) & (p.y > 2.4 * s) & (p.z < 1.2)
        p.put(cheeks, RUST[1])
        p.tone(cheeks, RUST, seed + 2)
        p.put(p.rod((0, 10.8 * s, 0.4), (0, 14 * s, 0.8), 1.2, 0.4), IRON[2])
        speckle(p.v, SNOW, 0.3, seed + 3, top_only=True)
    return p.v


def archer_bow_arm(seed: int) -> VoxelVolume:
    """The left arm thrust forward, a tall recurved bow in its fist, an arrow nocked and drawn. The bow is canted
    outward, so it reads as a bow from the front, where it would otherwise be edge-on."""
    p = Part(-11, 14, -14, 9, -17, 3)
    el, hand = (0.8, -2.2, -5.4), (1.5, -3, -10.4)
    arm = p.rod((0, 0, 0), el, 1.0) | p.rod(el, hand, 0.95) | p.ball(el, 1.4) | p.ball(hand, 1.5)
    p.put(arm, SKULL_BONE[1])
    p.tone(arm, SKULL_BONE, seed, bias=-0.2)
    cant = math.radians(55)
    pts = [(1.5 - math.sin(cant) * 12.5 * t, -3 + math.cos(cant) * 12.5 * t, -11.6 - 3.0 * (1 - t * t) + 1.4 * t ** 4)
           for t in np.linspace(-1, 1, 11)]
    bow = p.chain(pts, 1.1)
    p.put(bow, WOOD[1])
    p.tone(bow, WOOD, seed + 1)
    p.put(bow & p.ball((1.5, -3, -14), (2, 2.2, 2.4)), RAG[2])          # the grip's wrap
    p.put(bow & (p.ball(pts[0], 1.3) | p.ball(pts[-1], 1.3)), SKULL_BONE[0])
    nock = (5.5, -2, -5.2)
    p.put(p.rod(pts[0], nock, 0.5) | p.rod(pts[-1], nock, 0.5), SKULL_BONE[2])
    d = np.array((1.5, -3, -14.6)) - np.array(nock)
    head = tuple(np.array(nock) + d * 1.3)
    p.put(p.rod(nock, head, 0.55), SKULL_BONE[0])
    p.put(p.rod(head, tuple(np.array(nock) + d * 1.45), 1.0, 0.3), BONE_DARK[3])
    p.put(p.rod(nock, tuple(np.array(nock) + d * 0.2), 0.9), CROW[1])
    return p.v


def archer_draw_arm(seed: int) -> VoxelVolume:
    """The right arm, elbow down, its hand at the nock: drawing the string."""
    p = Part(-10, 3, -7, 2, -8, 3)
    el, hand = (-1.5, -4.5, 0.5), (-7.5, -2, -5.2)
    arm = p.rod((0, 0, 0), el, 1.0) | p.rod(el, hand, 0.95) | p.ball(el, 1.4) | p.ball(hand, 1.5)
    p.put(arm, SKULL_BONE[1])
    p.tone(arm, SKULL_BONE, seed, bias=-0.2)
    return p.v


def ghoul_body(seed: int) -> VoxelVolume:
    """A ghoul's hunched trunk: a barrel chest thrown forward, a humped back with its spine standing out, a loincloth."""
    p = Part(-10, 10, -3, 17, -13, 8)
    m = p.ball((0, 1, 0.5), (4.6, 2.4, 3.2)) | p.chain([(0, 2, 0.8), (0, 7.5, -0.6), (0, 12, -4.2)], 4.0, 5.2) \
        | p.ball((0, 10.5, -1), (4.6, 4.2, 4.4)) | p.ball((-5.8, 11.8, -4.4), 3.2) | p.ball((5.8, 11.8, -4.4), 3.2)
    p.put(m, GHOUL[1])
    p.tone(m, GHOUL, seed, bias=-0.1)
    p.put(m & (np.abs(p.x) > 3.4) & (p.y > 4) & (p.y < 10) & (np.floor(p.y) % 2 == 0), GHOUL[2])
    for k in range(5):
        p.put(p.ball((0, 4.5 + k * 2.0, 3.9 - k * 0.45), 1.1), BONE_DARK[2])
    cloth = p.blk(-3, 3, -2.8, 2.2, -4.2, -2.6) & (p.y > -2.8 + np.abs(np.sin(p.x * 2.1)) * 1.5)
    p.put(cloth, RAG[1])
    p.tone(cloth, RAG, seed + 1)
    p.put(m & (p.y >= 1.8) & (p.y <= 2.9), RAG[2])
    p.sock("legL", (-2.6, 0.2, 0.5))
    p.sock("legR", (2.6, 0.2, 0.5))
    p.sock("head", (0, 12.6, -8.2))
    p.sock("armL", (-6.8, 12, -4.4))
    p.sock("armR", (6.8, 12, -4.4))
    p.sock("shield", (-1.0, -1.5, -13))
    return p.v


def ghoul_head(seed: int) -> VoxelVolume:
    """A bald, long-jawed head, heavy-browed, with pointed ears, jagged teeth and sickly glowing eyes."""
    p = Part(-7, 7, -1, 11, -9, 6)
    m = p.ball((0, 5, 0.5), (3.9, 4.4, 4.4)) | p.rod((-2.8, 6.2, -3.2), (2.8, 6.2, -3.2), 1.2) \
        | p.ball((0, 2, -2.8), (3.2, 2.1, 3.3)) | p.rod((-3.4, 5.5, 0.5), (-5.8, 7.4, 1.6), 1.0, 0.4) \
        | p.rod((3.4, 5.5, 0.5), (5.8, 7.4, 1.6), 1.0, 0.4)
    p.put(m, GHOUL[1])
    p.tone(m, GHOUL, seed, bias=-0.15)
    for x in (-2.5, -1.5, 1.5, 2.5):
        p.face(x, 4.5, DARK)
    p.face(-1.5, 4.5, EYE_BILE, True)
    p.face(1.5, 4.5, EYE_BILE, True)
    for x in (-2.5, -1.5, -0.5, 0.5, 1.5, 2.5):
        p.face(x, 1.5, DARK)
        if x in (-2.5, -0.5, 1.5):
            p.face(x, 2.5, BONE_DARK[0])
    return p.v


def ghoul_leg(seed: int) -> VoxelVolume:
    p = Part(-3, 3, -14, 1, -7, 4)
    m = p.rod((0, 0, 0), (0, -6.5, -2.6), 1.8, 1.4) | p.ball((0, -6.5, -2.6), 1.6) \
        | p.rod((0, -6.5, -2.6), (0, -12.4, 0.4), 1.4, 1.1) | p.rod((0, -13.3, 0.6), (0, -13.3, -3.4), 1.2)
    p.put(m, GHOUL[1])
    p.tone(m, GHOUL, seed)
    for fx in (-1.0, 0.0, 1.0):
        p.put(p.rod((fx, -13.4, -3.4), (fx * 1.3, -13.6, -5.2), 0.6), BONE_DARK[2])
    return p.v


def ghoul_arm(seed: int, shield: bool) -> VoxelVolume:
    """The right arm hangs to the knee with long claws; the left reaches forward to grip the shield."""
    if shield:
        p = Part(-3, 8, -9, 2, -10, 3)
        el, hand = (0.4, -5.5, -1.5), (5.8, -8, -8.2)
    else:
        p = Part(-4, 5, -18, 2, -7, 4)
        el, hand = (1, -7, 1), (1.2, -13.5, -1.2)
    m = p.rod((0, 0, 0), el, 1.8, 1.4) | p.rod(el, hand, 1.4, 1.2) | p.ball(el, 1.5) | p.ball(hand, 1.5)
    p.put(m, GHOUL[1])
    p.tone(m, GHOUL, seed)
    if not shield:
        for fx in (-0.8, 0.4, 1.6):
            p.put(p.rod((fx + 0.2, -14.2, -1.6), (fx + 0.4, -17, -3.4), 0.7, 0.4), BONE_DARK[1])
    return p.v


def ghoul_shield(seed: int) -> VoxelVolume:
    """A tall shield of planks with long bones lashed across it, a skull for its boss and bone spikes on top. Held
    square in front of the ghoul (-z): the game takes less damage from that side."""
    p = Part(-12, 12, -12, 16, -5, 3)
    x, y, z = p.x, p.y, p.z
    rng = np.random.default_rng(seed)
    plank = np.floor((x + 12) / 4.2).astype(int)
    tops = 8.0 + 4.5 * np.cos(np.clip(x / 11.5, -1, 1) * math.pi / 2) + rng.uniform(-1.0, 1.0, 8)[np.clip(plank, 0, 7)]
    panel = (np.abs(x) <= 11) & (y >= -11) & (y <= tops) & (z >= -0.9) & (z <= 1.0)
    p.put(panel, WOOD[1])
    p.tone(panel, WOOD, seed, cell=2)
    p.put(panel & (((x + 12) % 4.2) < 0.9), WOOD[3])
    p.put(panel & (z > 0) & (np.abs(y + 2) < 1.2), WOOD[2])              # the crossbar behind
    bones = p.rod((-9.5, -8.5, -1.9), (9.5, 7.0, -1.9), 1.1) | p.rod((-9.5, 7.0, -1.9), (9.5, -8.5, -1.9), 1.1) \
        | p.rod((-10.5, 5.6, -1.7), (10.5, 5.6, -1.7), 1.0) | p.rod((-10.5, -9, -1.7), (10.5, -9, -1.7), 1.0)
    for e in ((-9.5, -8.5), (9.5, 7.0), (-9.5, 7.0), (9.5, -8.5)):
        bones |= p.ball((e[0], e[1] + 0.9, -1.9), 1.6) | p.ball((e[0], e[1] - 0.9, -1.9), 1.6)
    p.put(bones, BONE_DARK[1])
    p.tone(bones, BONE_DARK[:3], seed + 2)
    for c in ((-6.8, 5.6), (6.8, 5.6), (-8.2, -9), (8.2, -9)):
        p.put(p.blk(c[0] - 1.2, c[0] + 1.2, c[1] - 1.6, c[1] + 1.6, -3.2, 1.2) & (np.floor(y) % 2 == 0), THORN[0])
    sk = p.ball((0, -0.5, -3.0), (2.9, 3.1, 2.1))
    p.put(sk, SKULL_BONE[1])
    p.tone(sk, SKULL_BONE, seed + 3, bias=-0.2)
    for ex in (-1.5, 1.5):
        p.face(ex, 0.5, DARK)
    p.face(-0.5, -1.5, DARK)
    for tx in (-1.5, -0.5, 0.5, 1.5):
        p.face(tx, -2.5, SKULL_BONE[0] if tx in (-1.5, 0.5) else DARK)
    for sx in (-6.5, 0.5, 6.0):
        top = 8.0 + 4.5 * math.cos(sx / 11.5 * math.pi / 2)
        p.put(p.rod((sx, top - 1.5, 0), (sx * 1.15, top + 3.5, -0.4), 1.0, 0.35), BONE_DARK[0])
    return p.v


def crow_body(seed: int) -> VoxelVolume:
    """A carrion crow: a glossy black-violet body, a grey beak, a fanned tail and red eyes."""
    p = Part(-5, 5, -3, 8, -12, 10)
    m = p.ball((0, 2, 0.8), (3.5, 3.1, 5.0)) | p.ball((0, 4.6, -4.2), (2.6, 2.5, 2.6)) \
        | p.rod((0, 3.2, -2.2), (0, 4.2, -3.6), 2.2)
    for tx in (-2.0, 0.0, 2.0):
        m |= p.rod((0, 2.6, 4.6), (tx, 1.6, 9.4), 1.0, 0.9)
    p.put(m, CROW[1])
    p.tone(m, CROW, seed, bias=-0.1)
    up = np.zeros_like(p.v.occ)
    up[:-1] = ~p.v.occ[1:]
    p.put(p.v.occ & up & (noise(m.shape, seed + 1, 2) < 0.35), CROW_SHEEN)
    beak = p.rod((0, 4.4, -5.8), (0, 3.3, -11.0), 1.4, 0.5)
    p.put(beak, hexc("#a49eae"))
    p.put(beak & (p.y < 3.7), hexc("#5a5664"))
    p.put(p.ball((-1.7, 5.2, -5.6), 0.75) & p.surface(), EYE_CROW, True)
    p.put(p.ball((1.7, 5.2, -5.6), 0.75) & p.surface(), EYE_CROW, True)
    for sx in (-1.3, 1.3):
        p.put(p.rod((sx, -0.4, 1.0), (sx, -2.6, 0.4), 0.6) | p.rod((sx, -2.6, 0.4), (sx, -2.6, -1.4), 0.6), hexc("#4a4650"))
    p.sock("wingL", (-3.0, 3.4, -0.2))
    p.sock("wingR", (3.0, 3.4, -0.2))
    return p.v


def crow_wing(seed: int, right: bool) -> VoxelVolume:
    """A crow's wing spread to the side: lighter coverts at the leading edge, dark flight feathers, the primaries
    fingered apart at the tip. Built reaching to -x; the right wing is its mirror."""
    p = Part(0, 16, -1, 1, -6, 9) if right else Part(-16, 0, -1, 1, -6, 9)
    X = -p.x if right else p.x
    reach = np.clip(-X / 14.5, 0, 1)
    front = -3.2 + 2.2 * reach ** 1.5
    back = 6.2 - 2.2 * reach
    fingers = (reach > 0.55) & (np.floor(-X / 1.6) % 2 == 1) & (p.z > front + 2.2)
    m = (p.z >= front) & (p.z <= back + 2.0 * (reach > 0.55)) & (X <= 0) & (X >= -14.8) & ~fingers
    m &= (p.y <= 0.6) & (p.y >= np.where(reach < 0.35, -0.6, 0.0))
    p.put(m, CROW[2])
    p.tone(m, CROW[1:], seed, cell=2)
    p.put(m & (p.z < front + 2.6), CROW[1])
    p.put(m & (p.z > back + 0.4), CROW[3])
    p.put(m & (p.y > 0) & (noise(m.shape, seed + 1, 2) < 0.2), CROW_SHEEN)
    return p.v


def king_robe(seed: int) -> VoxelVolume:
    """The Ossuary King's robe from the waist down: dusty royal purple, gold trimmed, its hem in tatters, bony feet."""
    p = Part(-18, 18, 0, 47, -17, 16)
    x, y, z = p.x, p.y, p.z
    rx = 16.5 - 7.5 * y / 46
    ang = np.arctan2(z, x)
    m = ((x / rx) ** 2 + (z / (rx * 0.85)) ** 2 <= 1) & (y <= 46)
    m &= y >= np.maximum(0, 2.5 + 2.5 * np.sin(ang * 6 + 0.7) + 2 * np.sin(ang * 13 + 2.1))
    p.put(m, ROYAL[1])
    p.tone(m, ROYAL, seed, bias=0.05, cell=3)
    p.put(m & (np.sin(ang * 10) > 0.7), ROYAL[2])
    slit_w = 2.2 + (1 - y / 46) * 1.5
    front = m & (z < 0)
    p.put(front & (np.abs(x) < slit_w) & (y < 30), DARK)
    p.put(front & (np.abs(x) >= slit_w) & (np.abs(x) < slit_w + 1.3) & (y < 30), GILT[1])
    p.put(m & (y >= 41) & (y <= 43.5), GILT[1])
    p.put(m & (y >= 41) & (y <= 43.5) & (z < -5) & (np.abs(x) < 1.6), SKULL_BONE[1])
    p.put(m & (y < 14) & (noise(m.shape, seed + 1, 2) < 0.06), DARK)
    for sx in (-3.2, 3.2):
        p.put(p.rod((sx, 1.0, -11.5), (sx * 1.1, 1.0, -16), 1.2), SKULL_BONE[1])
        p.tone(p.rod((sx, 1.0, -11.5), (sx * 1.1, 1.0, -16), 1.2), SKULL_BONE[:3], seed + 2)
    p.sock("torso", (0, 46, 0))
    return p.v


def king_torso(seed: int) -> VoxelVolume:
    """His chest: a great ribcage showing through the open mantle, shoulders padded in purple and gold, an ermine
    collar and a gold medallion."""
    p = Part(-18, 18, -3, 31, -13, 13)
    x, y, z = p.x, p.y, p.z
    cc, cr = (0, 10, -0.5), (8.4, 9.5, 6.6)
    cage, hollow = p.ball(cc, cr), p.ball(cc, (7, 8.2, 5.2))
    bones = cage | p.rod((0, 23, 0.5), (0, 30, 0), 2.6) | p.rod((0, -3, 2.5), (0, 24, 2.5), 1.8)
    p.put(bones, SKULL_BONE[1])
    p.tone(bones, SKULL_BONE, seed, bias=-0.2)
    p.put(hollow & cage, DARK)
    p.put(cage & ~hollow & (np.floor(y) % 3 == 0) & (np.abs(x) > 1.4) & (y > 2.5) & (y < 17), DARK)
    mantle = (p.ball((0, 13, 1.2), (12, 15, 9.5)) & (y > 2) & ~((z < -1) & (np.abs(x) < 6.2))) \
        | p.ball((-11.5, 20, 0.6), (6, 5.2, 6.5)) | p.ball((11.5, 20, 0.6), (6, 5.2, 6.5))
    p.put(mantle, ROYAL[1])
    p.tone(mantle, ROYAL, seed + 1)
    p.put(mantle & (z < 0) & (np.abs(x) >= 6.2) & (np.abs(x) < 7.6), GILT[1])
    p.put(mantle & (np.abs(x) > 7) & (y < 16.5) & (y > 14.8), GILT[1])
    collar = np.zeros(x.shape, bool)
    for a in np.linspace(0, math.tau, 18, endpoint=False):
        collar |= p.ball((math.cos(a) * 7.4, 24.5, 0.5 + math.sin(a) * 6.4), 2.6)
    collar &= ~bones | (y > 23)
    p.put(collar, WAX[0])
    p.tone(collar, WAX, seed + 2, bias=-0.3)
    p.put(collar & (noise(collar.shape, seed + 3, 1) < 0.08), INK)
    p.put(p.chain([(-5, 23.5, -6.2), (0, 17, -8.0), (5, 23.5, -6.2)], 0.7), GILT[1])
    p.put(p.ball((0, 16.5, -8.0), 1.9), GILT[0])
    p.put(p.ball((0, 16.5, -9.2), 0.8) & p.v.occ, GLOW_GOLD, True)
    p.sock("head", (0, 29, 0))
    p.sock("armL", (-13.5, 19.5, 0.8))
    p.sock("armR", (13.5, 19.5, 0.8))
    return p.v


def king_head(seed: int) -> VoxelVolume:
    """A giant's skull with amber fire in its sockets and a spiked gold crown set with a ruby."""
    p = Part(-11, 11, -1, 25, -11, 11)
    m = p.ball((0, 9.5, 0.6), (8, 8.6, 8.3)) | p.ball((0, 5.6, -3), (6.6, 3.6, 5.2)) | p.ball((0, 2.6, -3.4), (5.2, 2.8, 4.6))
    p.put(m, SKULL_BONE[1])
    p.tone(m, SKULL_BONE, seed, bias=-0.25, cell=3)
    for sx in (-1, 1):
        p.put(p.ball((sx * 3.4, 8.8, -7.0), (2.5, 2.2, 2.4)) & p.v.occ, DARK)
        p.cut(p.ball((sx * 3.4, 8.8, -8.6), (2.0, 1.7, 1.4)))
        p.put(p.ball((sx * 3.4, 8.6, -6.6), (1.3, 1.1, 1.0)), GLOW_GOLD, True)
        p.put(p.ball((sx * 3.4, 8.6, -6.9), (0.6, 0.6, 0.6)), GILT[0], True)
    p.put(p.ball((0, 6.0, -7.8), (1.2, 1.5, 1.6)) & p.v.occ, DARK)
    for x in np.arange(-3.5, 4):
        p.face(x, 4.5, SKULL_BONE[0] if int(x + 0.5) % 2 else SKULL_BONE[3])
        p.face(x, 3.5, DARK)
        p.face(x, 2.5, SKULL_BONE[0] if int(x + 0.5) % 2 == 0 else SKULL_BONE[3])
    p.put(p.chain([(4, 16, -5), (5.5, 13, -6.3), (4.5, 11.5, -7)], 0.6) & p.surface(), SKULL_BONE[3])
    rr = np.hypot(p.x, p.z - 0.6)
    band = (rr <= 8.2) & (p.y >= 12.5) & (p.y <= 15.8) & ~((rr < 6.6) & (p.y > 15))
    p.put(band, GILT[1])
    p.tone(band, GILT, seed + 1, bias=-0.1)
    for i in range(8):
        a = -math.pi / 2 + i / 8 * math.tau
        h = 6.5 if i == 0 else (5.0 if i % 2 == 0 else 3.4)
        b = (math.cos(a) * 7.6, 15.4, 0.6 + math.sin(a) * 7.6)
        p.put(p.rod(b, (b[0] * 0.92, 15.4 + h, b[2] * 0.92 + 0.05), 1.4, 0.45), GILT[0 if i % 2 == 0 else 1])
    p.put(p.ball((0, 14.2, -8.0), (1.4, 1.4, 1.0)), RUBY, True)
    for a in (-math.pi / 2 + 1.2, -math.pi / 2 - 1.2):
        p.put(p.ball((math.cos(a) * 8.1, 14.2, 0.6 + math.sin(a) * 8.1), 0.8), GLOW_GOLD, True)
    return p.v


def king_arm(seed: int, side: int) -> VoxelVolume:
    """A bell sleeve of purple and gold, a bone forearm, and a hand: the right grips the sceptre, the left claws."""
    s = side
    p = Part(-11, 11, -27, 6, -17, 9)
    pts = [(0, 1, 0.5), (1.5 * s, -6, 0.5), (2.5 * s, -12, 0)]
    sl = p.chain(pts, 4.0, 5.6) & (p.y > -12.6 + 1.2 * np.abs(np.sin(p.x * 1.3 + p.z * 0.7)))
    p.put(sl, ROYAL[1])
    p.tone(sl, ROYAL, seed)
    p.put(sl & (p.y < -9.6), GILT[1])
    p.put(sl & p.ball((2.5 * s, -12.4, 0), (4.4, 1.6, 4.4)), DARK)
    hand = (3 * s, -16.5, -8) if s > 0 else (3.2 * s, -17.5, -7.5)
    arm = p.rod((2.5 * s, -10, 0), hand, 1.7, 1.4) | p.ball(hand, (2.0, 2.2, 2.0))
    if s > 0:
        arm |= p.rod((hand[0] - 2.0, hand[1] + 0.4, hand[2] - 1.6), (hand[0] + 2.0, hand[1] + 0.4, hand[2] - 1.6), 0.95)
        p.sock("sceptre", hand)
    else:
        for fx in (-1.5, -0.5, 0.5, 1.5):
            arm |= p.rod((hand[0] + fx * 0.8, hand[1] - 1, hand[2] - 1), (hand[0] + fx * 1.5, hand[1] - 5, hand[2] - 4.5), 0.8, 0.5)
    p.put(arm, SKULL_BONE[1])
    p.tone(arm, SKULL_BONE, seed + 1, bias=-0.2)
    return p.v


def king_sceptre(seed: int) -> VoxelVolume:
    """A long gilded sceptre (gold, so it reads against his bone arm) banded in dark iron, a bone knuckle at its foot
    and a big crowned skull on top, its eyes amber."""
    p = Part(-6, 6, -19, 29, -6, 6)
    m = p.rod((0, -15, 0), (0, 15, 0), 1.5)
    p.put(m, GILT[1])
    p.tone(m, GILT, seed, bias=-0.1)
    for y in (-8.0, 0.0, 8.0):
        p.put(p.rod((0, y - 0.6, 0), (0, y + 0.6, 0), 1.9), IRON[2])
    foot = p.ball((-0.9, -16.6, 0), 1.7) | p.ball((0.9, -16.6, 0), 1.7)
    p.put(foot, SKULL_BONE[1])
    p.put(p.rod((0, 13.6, 0), (0, 16.0, 0), 2.7), GILT[0])
    sk = p.ball((0, 20.5, 0), (4.2, 4.0, 4.2)) | p.ball((0, 17.8, -1.4), (2.7, 1.7, 2.4))
    p.put(sk, SKULL_BONE[0])
    p.tone(sk, SKULL_BONE[:3], seed + 1, bias=-0.3)
    for ex in (-1.7, 1.7):
        p.face(ex, 20.5, GLOW_GOLD, True)
    p.face(-0.6, 18.0, DARK)
    p.face(0.6, 18.0, DARK)
    for i, a in enumerate(np.linspace(0, math.tau, 5, endpoint=False)):
        b = (math.cos(a) * 3.2, 23.2, math.sin(a) * 3.2)
        p.put(p.rod(b, (b[0], 27.0, b[2]), 1.0, 0.45), GILT[0])
    return p.v


# ---- Ashen Abbey: CinderImp, AshWraith (and FrostWraith), PyreGolem, BurningAbbot (boss)

def imp_body(seed: int) -> VoxelVolume:
    """A charcoal imp's pot-bellied body, ember seams glowing through it and a lava belly, little spines down the back."""
    p = Part(-6, 6, -1, 11, -5, 7)
    m = p.ball((0, 3.8, -0.6), (4.0, 4.0, 3.7)) | p.ball((0, 7.2, 0.2), (4.5, 2.9, 3.3)) \
        | p.rod((-4.2, 8.2, 0.3), (4.2, 8.2, 0.3), 1.6)
    p.put(m, CHAR[1])
    p.tone(m, CHAR, seed, bias=-0.1)
    for k in range(3):
        p.put(p.rod((0, 3.5 + k * 2.2, 3.2), (0, 4.6 + k * 2.2, 5.2), 0.8, 0.3), ASH[2])
    cracks(p, seed + 1, 4, [EMBER[2], EMBER[1]], steps=3, step=1.8)
    p.put(p.ball((0, 3.6, -4.3), (2.4, 2.5, 1.2)) & p.v.occ, EMBER[2], True)
    p.put(p.ball((0, 3.6, -4.6), (1.4, 1.5, 1.0)) & p.v.occ, EMBER[1], True)
    p.sock("head", (0, 9.4, -0.4))
    p.sock("legL", (-2.2, 0.8, 0.2))
    p.sock("legR", (2.2, 0.8, 0.2))
    p.sock("armL", (-5.4, 8.2, 0.3))
    p.sock("armR", (5.4, 8.2, 0.3))
    p.sock("tail", (0, 1.8, 3.0))
    return p.v


def imp_head(seed: int) -> VoxelVolume:
    """A big horned head: bat ears, a snout, ember eyes and a glowing grin."""
    p = Part(-7, 7, -1, 14, -6, 6)
    m = p.ball((0, 3.6, 0), (3.9, 3.6, 3.6)) | p.ball((0, 2.4, -3.0), (2.5, 1.7, 1.6)) \
        | p.rod((-3.4, 4.2, 0.4), (-5.8, 5.4, 1.4), 0.9, 0.35) | p.rod((3.4, 4.2, 0.4), (5.8, 5.4, 1.4), 0.9, 0.35)
    p.put(m, CHAR[1])
    p.tone(m, CHAR, seed, bias=-0.15)
    for sx in (-1, 1):
        horn = p.chain([(sx * 2.2, 6.0, -0.2), (sx * 4.0, 8.4, 0.2), (sx * 4.6, 10.8, 1.2), (sx * 4.0, 12.6, 2.4)], 1.3, 0.45)
        p.put(horn, BONE_DARK[1])
        p.tone(horn, BONE_DARK, seed + 1, bias=-0.1)
    for x in (-2.5, -1.5, 1.5, 2.5):
        p.face(x, 4.5, EMBER[1], True)
    for x in (-1.5, -0.5, 0.5, 1.5):
        p.face(x, 1.5, EMBER[2], True)
    return p.v


def imp_leg(seed: int) -> VoxelVolume:
    p = Part(-2, 2, -8, 1, -5, 3)
    m = p.chain([(0, 0, 0), (0, -3.4, -1.6), (0, -6, 1.0)], 1.3, 0.9) | p.rod((0, -7.4, 1.0), (0, -7.4, -2.6), 0.95)
    p.put(m, CHAR[1])
    p.tone(m, CHAR, seed)
    p.put(p.ball((0, -7.4, -2.6), 0.9) & p.v.occ, EMBER[2], True)
    return p.v


def imp_arm(seed: int) -> VoxelVolume:
    p = Part(-2, 2, -9, 1, -5, 2)
    m = p.chain([(0, 0, 0), (0, -3.4, 0.4), (0, -6, -1.6)], 1.1, 0.9)
    p.put(m, CHAR[1])
    p.tone(m, CHAR, seed)
    for fx in (-0.6, 0.6):
        p.put(p.rod((fx, -6.2, -2.0), (fx * 1.6, -7.8, -3.6), 0.6, 0.45), EMBER[2], True)
    return p.v


def imp_tail(seed: int) -> VoxelVolume:
    p = Part(-2, 2, -1, 10, -1, 10)
    m = p.chain([(0, 0, 0), (0, 0.8, 3), (0, 2.6, 5.8), (0, 5.6, 7.4)], 1.0, 0.6)
    p.put(m, CHAR[1])
    p.tone(m, CHAR, seed)
    p.put(p.ball((0, 7.0, 8.0), (1.7, 1.9, 1.0)), EMBER[2], True)
    p.put(p.ball((0, 7.0, 8.0), (0.8, 0.9, 1.0)), EMBER[1], True)
    return p.v


WRAITH = {
    "AshWraith": {"cloth": ramp("#a29ca0", "#7e787e", "#5e585e", "#3e3a40"), "inner": hexc("#120e12"),
                  "eye": EYE_EMBER, "claw": CHAR, "accent": EMBER, "glow": True},
    "FrostWraith": {"cloth": ramp("#c4d2e8", "#93a6c6", "#687ca0", "#445676"), "inner": hexc("#08101e"),
                    "eye": EYE_ICE, "claw": ICE, "accent": ICE, "glow": False},
}


def wraith_body(pal: dict, seed: int) -> VoxelVolume:
    """A floating wraith's robe, waist to shoulders, hunched toward its prey, folds running down it."""
    p = Part(-10, 10, -1, 26, -11, 9)
    y = p.y
    rx = np.maximum((8 - 2 * y / 24) * np.sqrt(np.clip(1 - np.clip(y - 17, 0, None) ** 2 / 64, 0, 1)), 0.01)
    zc = -3 * (y / 24) ** 2
    m = ((p.x / rx) ** 2 + ((p.z - zc) / (rx * 0.8)) ** 2 <= 1) & (y >= 0) & (y <= 24.5)
    c = pal["cloth"]
    p.put(m, c[1])
    p.tone(m, c, seed, bias=0.1)
    ang = np.arctan2(p.z - zc, p.x)
    p.put(m & (np.sin(ang * 7 + y * 0.15) > 0.7), c[2])
    p.put(m & (y < 2.2), c[3])
    if pal["glow"]:
        p.put(p.surface() & (y < 10) & (noise(m.shape, seed + 1, 1) < 0.035), pal["accent"][2], True)
    else:
        speckle(p.v, SNOW, 0.35, seed + 1, top_only=True)
    p.sock("tatters", (0, 0.5, 0))
    p.sock("hood", (0, 23.5, -2.6))
    p.sock("armL", (-5.6, 21, -1.6))
    p.sock("armR", (5.6, 21, -1.6))
    return p.v


def wraith_tatters(pal: dict, seed: int) -> VoxelVolume:
    """The robe's hem torn into long pointed strips that trail and flutter: no legs under it."""
    p = Part(-10, 10, -10, 1, -9, 9)
    rng = np.random.default_rng(seed)
    n = 9
    ang = np.arctan2(p.z, p.x)
    k = (ang + math.pi) / math.tau * n
    b, f = np.floor(k).astype(int) % n, k - np.floor(k)
    length = rng.uniform(5.5, 9.0, n)[b] * (1 - np.abs(f - 0.5) * 1.6)
    depth = -p.y
    rr = np.hypot(p.x, p.z / 0.8)
    r_out = 7.9 * (1 - depth / 30)
    m = (rr <= r_out) & (rr >= r_out - 2.2) & (p.y <= 0.5) & (depth <= length)
    c = pal["cloth"]
    p.put(m, c[2])
    p.tone(m, c[1:], seed + 1, bias=0.1)
    tips = m & (depth > length - 1.6)
    if pal["glow"]:
        p.put(tips & (noise(m.shape, seed + 2, 1) < 0.5), pal["accent"][2], True)
    else:
        p.put(tips, ICE[1])
    return p.v


def wraith_hood(pal: dict, seed: int) -> VoxelVolume:
    """A tall hood with a deep overhanging cowl, nothing in it but two eyes."""
    p = Part(-7, 7, -2, 14, -10, 6)
    c = pal["cloth"]
    m = p.ball((0, 4.5, 0), (5.2, 5.8, 5.5)) | p.chain([(0, 7, 1), (0, 10.5, -0.5), (0, 12.5, -3.5)], 2.6, 0.8) \
        | p.ball((0, 6.5, -4.6), (4.4, 2.6, 2.8))
    p.put(m, c[1])
    p.tone(m, c[:3], seed, bias=-0.2)
    hole = m & (p.z < -2) & (np.abs(p.x) < 3.4) & (p.y > 0) & (p.y < 5.6)
    p.put(hole, pal["inner"])
    for x in (-1.5, 1.5):
        p.face(x, 3.5, pal["eye"], True)
    for x in (-2.5, 2.5):
        p.face(x, 3.5, pal["eye"], True)
    return p.v


def wraith_arm(pal: dict, seed: int, side: int) -> VoxelVolume:
    """A long sleeve reaching forward, ragged at the cuff, long thin claws out of it."""
    s = side
    p = Part(-7, 7, -17, 3, -17, 5)
    c = pal["cloth"]
    pts = [(0, 0, 0), (-1 * s, -7, -6), (-1.5 * s, -10, -11)]
    sl = p.chain(pts, 2.2, 3.0) & ~((p.z < -10.2) & (noise(p.v.occ.shape, seed, 1) < 0.4))
    p.put(sl, c[1])
    p.tone(sl, c, seed)
    for fx in (-1.5, -0.5, 0.5, 1.5):
        p.put(p.rod((-1.5 * s + fx * 0.6, -10.5, -12), (-1.5 * s + fx * 1.4, -14.5 + abs(fx) * 0.6, -15.5), 0.7, 0.45),
              pal["claw"][2] if pal["glow"] else pal["claw"][1])
    return p.v


def golem_body(seed: int) -> VoxelVolume:
    """The pyre golem's trunk: charred masonry heaped into a hulk, huge shoulder boulders, a furnace in its chest and
    lava glowing in the cracks."""
    p = Part(-20, 20, -3, 33, -12, 12)
    m = p.boulder((0, 14, -0.5), (12.5, 12, 9), 3.2) | p.boulder((0, 20, 0), (14, 8.5, 9.5), 3) \
        | p.boulder((0, 2, 0.5), (8.5, 4.5, 6.5), 3) | p.boulder((-14, 24.5, 0.5), (5.8, 5.4, 6.2), 2.6) \
        | p.boulder((14, 24.5, 0.5), (5.8, 5.4, 6.2), 2.6) | p.boulder((-4.5, 28, 3.5), (3.6, 2.6, 3.4), 2.4) \
        | p.boulder((3.8, 28.4, 4.0), (3.4, 2.8, 3.2), 2.4)
    p.put(m, SOOT_STONE[1])
    p.tone(m, SOOT_STONE, seed, cell=3)
    p.put(m & ((np.floor(p.y) % 6 == 0) | ((np.floor(p.x + 3 * (np.floor(p.y / 6) % 2)) % 7) == 0)), CHAR[2])
    speckle(p.v, CHAR, 0.2, seed + 1)
    speckle(p.v, ASH, 0.2, seed + 2, top_only=True)
    p.put(p.ball((0, 15, -9.2), (5.0, 5.2, 2.6)) & p.v.occ, CHAR[3])
    p.put(p.ball((0, 15, -9.6), (3.6, 3.8, 2.4)) & p.v.occ, EMBER[2], True)
    p.put(p.ball((0, 15, -9.6), (2.2, 2.4, 2.4)) & p.v.occ, EMBER[1], True)
    cracks(p, seed + 3, 10, [EMBER[2], EMBER[1], EMBER[2]])
    p.sock("head", (0, 25.5, -5.5))
    p.sock("armL", (-16, 24, 0.5))
    p.sock("armR", (16, 24, 0.5))
    p.sock("legL", (-5.5, 0, 0.5))
    p.sock("legR", (5.5, 0, 0.5))
    return p.v


def golem_head(seed: int) -> VoxelVolume:
    p = Part(-6, 6, -1, 10, -7, 5)
    m = p.boulder((0, 4.2, -0.5), (4.8, 4.2, 4.6), 3) | p.boulder((0, 6, -4.2), (4.6, 1.4, 1.4), 3) \
        | p.boulder((0, 1.4, -2.2), (3.8, 1.8, 3.4), 3)
    p.put(m, SOOT_STONE[1])
    p.tone(m, SOOT_STONE, seed)
    speckle(p.v, CHAR, 0.25, seed + 1)
    for x in (-2.5, -1.5, 1.5, 2.5):
        p.face(x, 4.5, EMBER[1], True)
    for x in (-1.5, -0.5, 0.5, 1.5):
        p.face(x, 1.5, EMBER[2], True)
    return p.v


def golem_leg(seed: int) -> VoxelVolume:
    p = Part(-6, 6, -16, 2, -8, 7)
    m = p.boulder((0, -6.5, 0.5), (4.2, 7.5, 4.4), 3) | p.boulder((0, -14, -0.8), (5.2, 2.2, 6.0), 3) \
        | p.boulder((0, -7, -3.6), (3, 2.6, 1.8), 2.5)
    p.put(m, SOOT_STONE[1])
    p.tone(m, SOOT_STONE, seed)
    speckle(p.v, CHAR, 0.3, seed + 1)
    cracks(p, seed + 2, 2, [EMBER[2]])
    return p.v


def golem_arm(seed: int, side: int) -> VoxelVolume:
    """An arm like a rockfall, hanging nearly to the ground, its knuckles glowing."""
    s = side
    p = Part(-7, 7, -31, 5, -9, 8)
    m = p.boulder((0.5 * s, -6, 0.3), (4.2, 7.5, 4.4), 2.8) | p.boulder((1.2 * s, -17.5, -1.2), (5, 7, 5.2), 2.8) \
        | p.boulder((1.2 * s, -26.5, -2.0), (5.6, 4.0, 5.6), 3)
    p.put(m, SOOT_STONE[1])
    p.tone(m, SOOT_STONE, seed)
    speckle(p.v, CHAR, 0.25, seed + 1)
    cracks(p, seed + 2, 3, [EMBER[2], EMBER[1]])
    p.put(p.surface() & (p.y < -27) & (p.z < -5) & (noise(m.shape, seed + 3, 1) < 0.5), EMBER[2], True)
    return p.v


def abbot_robe(seed: int) -> VoxelVolume:
    """The burning abbot's habit, waist down: tall, charred red-black, an ochre stole down the front, the hem burnt
    ragged and still glowing."""
    p = Part(-15, 15, 0, 43, -13, 13)
    x, y, z = p.x, p.y, p.z
    rx = 13 - 5.5 * y / 42
    ang = np.arctan2(z, x)
    hem = 1.5 + 1.5 * np.sin(ang * 7 + 0.3) + 1.0 * np.sin(ang * 17)
    m = ((x / rx) ** 2 + (z / (rx * 0.82)) ** 2 <= 1) & (y <= 42) & (y >= hem)
    p.put(m, ABBOT[1])
    p.tone(m, ABBOT, seed, bias=0.05, cell=3)
    p.put(m & (np.sin(ang * 9) > 0.75), ABBOT[2])
    p.tone(m & (y < 12) & (noise(m.shape, seed + 1, 2) < 0.6 - y / 20), CHAR, seed + 2)
    p.put(m & (y < hem + 1.3) & (noise(m.shape, seed + 3, 1) < 0.5), EMBER[2], True)
    stole = m & (np.abs(x) < 2.6) & (z < -(rx * 0.82) + 1.6) & (y < 41)
    p.put(stole, STOLE[1])
    p.tone(stole, STOLE, seed + 4)
    p.put(stole & ((np.abs(x) < 0.6) | (np.floor(y) % 9 == 0)), STOLE[2])
    p.put(((x / (rx + 0.8)) ** 2 + (z / (rx * 0.82 + 0.8)) ** 2 <= 1) & (y >= 38) & (y <= 39.5), THORN[0])
    speckle(p.v, EMBER[1:], 0.015, seed + 5)
    p.sock("torso", (0, 41, 0))
    return p.v


def abbot_torso(seed: int) -> VoxelVolume:
    """His chest and shoulder cape, the stole over it, fire licking up from both shoulders."""
    p = Part(-15, 15, -3, 29, -11, 11)
    m = (p.ball((0, 8, 0), (8.5, 11, 6.8)) & (p.y >= -3)) | (p.ball((0, 14.5, 0.8), (12, 7.5, 9)) & (p.y > 9))
    p.put(m, ABBOT[1])
    p.tone(m, ABBOT, seed)
    stole = m & (np.abs(p.x) >= 2.4) & (np.abs(p.x) <= 5) & (p.z < -1)
    p.put(stole, STOLE[1])
    p.tone(stole, STOLE, seed + 1)
    for i, sx in enumerate((-8.5, 8.5)):
        p.flame((sx, 18.5, 1.5), 9, 2.6, seed + 2 + i, 2)
    p.sock("head", (0, 20.5, -0.5))
    p.sock("armL", (-11, 16, 0.5))
    p.sock("armR", (11, 16, 0.5))
    p.sock("flames", (0, 15, 5))
    return p.v


def abbot_flames(seed: int) -> VoxelVolume:
    """The fire wreathing the abbot: a great flame rising behind his head."""
    p = Part(-10, 10, 0, 32, -9, 9)
    p.flame((0, 0, 0), 30, 7.0, seed, 6)
    return p.v


def abbot_arm(seed: int, side: int, censer: bool) -> VoxelVolume:
    """A wide sleeve and a charred hand: the left holds the censer's chain out in front, the right burns."""
    s = side
    p = Part(-8, 8, -16, 4, -15, 6)
    if censer:
        pts, hand = [(0, 0, 0), (0.8 * s, -6, -3), (1.2 * s, -8.5, -7.5)], (1.4 * s, -9.8, -10)
    else:
        pts, hand = [(0, 0, 0), (1 * s, -7, 0.5), (1.4 * s, -10.5, -1.5)], (1.6 * s, -12.3, -2.8)
    sl = p.chain(pts, 2.6, 3.8)
    p.put(sl, ABBOT[1])
    p.tone(sl, ABBOT, seed)
    hd = p.ball(hand, 1.7)
    p.put(hd, CHAR[1])
    p.put(hd & (noise(hd.shape, seed + 1, 1) < 0.3), EMBER[2], True)
    if censer:
        p.sock("censer", (hand[0], hand[1] - 0.8, hand[2]))
    else:
        p.flame((hand[0], hand[1] + 0.8, hand[2] - 0.6), 7, 1.9, seed + 2, 1)
    return p.v


def censer(seed: int) -> VoxelVolume:
    """A bronze censer on a chain, its pierced lid and bowl glowing with the embers inside."""
    p = Part(-6, 6, -24, 1, -6, 6)
    for k in range(10):
        y1 = -1.3 * k
        link = p.blk(-1, 1, y1 - 1.3, y1, -0.5, 0.5) if k % 2 else p.blk(-0.5, 0.5, y1 - 1.3, y1, -1, 1)
        p.put(link, IRON[1 + k % 2])
    body = (p.ball((0, -15, 0), (3.8, 2.8, 3.8)) & (p.y >= -15.5)) | p.ball((0, -12.8, 0), 1.3) \
        | (p.ball((0, -17.2, 0), (4.6, 3.6, 4.6)) & (p.y < -15.5)) | p.ball((0, -21.2, 0), (2.4, 1.1, 2.4))
    p.put(body, BRONZE[1])
    p.tone(body, BRONZE[1:], seed)
    speckle(p.v, VERDIGRIS[1:], 0.08, seed + 1)
    ang = np.arctan2(p.z, p.x)
    holes = body & p.surface() & (np.round(ang * 8 / math.pi) % 2 == 0) \
        & (((p.y > -15) & (p.y < -13.4)) | ((p.y > -17.8) & (p.y < -16.2)))
    p.put(holes, EMBER[1], True)
    p.put(body & (np.abs(p.y + 15.6) < 0.6), EMBER[2], True)                # the seam between lid and bowl
    return p.v


# ---- Frostfell Barrows: BarrowWolf, FrostWraith (above), BarrowGuard, BarrowWight (boss)

def wolf_body(seed: int) -> VoxelVolume:
    """A gaunt frost wolf's body: deep chest, tucked waist, ribs showing, a mane of ice crystals over the shoulders."""
    p = Part(-7, 7, -5, 13, -16, 13)
    m = p.ball((0, 1.2, -7.2), (4.4, 5.0, 5.4)) | p.rod((0, 2.4, -3), (0, 2.8, 4), 3.0, 2.8) \
        | p.ball((0, 2.2, 6.6), (4.0, 4.3, 4.4)) | p.rod((0, 3.5, -9), (0, 6, -11.5), 3.0)
    p.put(m, WOLF[1])
    p.tone(m, WOLF, seed, bias=-0.1)
    p.put(m & (np.abs(p.x) > 3.0) & (p.z > -9) & (p.z < -2.5) & (np.floor(p.z) % 2 == 0) & (p.y < 3.5), WOLF[3])
    rng = np.random.default_rng(seed + 1)
    occ = p.v.occ.copy()
    for k in range(16):
        z0, x0 = rng.uniform(-13.5, -2.0), rng.uniform(-2.8, 2.8)
        xi, yi = int(math.floor(x0 - p.x0)), int(math.floor(p.z1 - z0))
        zs = np.nonzero(occ[:, yi, xi])[0]
        if not len(zs):
            continue
        top = zs.max() + p.y0 + 0.5
        tip = (x0 * 1.5, top + rng.uniform(3.0, 6.0) * (1.2 if z0 < -6 else 0.8), z0 + rng.uniform(1.5, 3.0))
        spike = p.rod((x0, top - 0.5, z0), tip, 1.15, 0.3)
        p.put(spike, ICE[1 + k % 2])
        p.put(spike & p.ball(tip, 1.3), SNOW[0])
    speckle(p.v, SNOW, 0.25, seed + 5, top_only=True)
    p.sock("head", (0, 5.5, -11.8))
    p.sock("tail", (0, 3.6, 10.6))
    for name, sx, z in (("legFL", -2.6, -7.2), ("legFR", 2.6, -7.2), ("legBL", -2.6, 6.4), ("legBR", 2.6, 6.4)):
        p.sock(name, (sx, -1.0, z))
    return p.v


def wolf_head(seed: int) -> VoxelVolume:
    """A long wolf's head held low: a narrow muzzle, a black nose, fangs, tall ears and ice-blue eyes."""
    p = Part(-5, 5, -5, 9, -15, 4)
    m = p.ball((0, 1.0, -1.6), (3.6, 3.4, 3.8)) | p.rod((0, 0.0, -3.5), (0, -0.6, -10), 2.2, 1.5) \
        | p.rod((0, -1.8, -3.5), (0, -2.4, -9), 1.4, 1.0) | p.rod((-2.0, 3.2, -0.6), (-2.7, 7.6, 0.6), 1.2, 0.4) \
        | p.rod((2.0, 3.2, -0.6), (2.7, 7.6, 0.6), 1.2, 0.4)
    p.put(m, WOLF[1])
    p.tone(m, WOLF, seed, bias=-0.2)
    p.put(p.ball((0, -0.3, -10.4), 1.1) & p.v.occ, INK)
    p.put((p.rod((-1.6, -1.2, -4.5), (-1.2, -1.6, -9.5), 0.55) | p.rod((1.6, -1.2, -4.5), (1.2, -1.6, -9.5), 0.55)) & p.v.occ, DARK)
    p.put(p.ball((-1.0, -2.3, -8.8), 0.6), SNOW[0])
    p.put(p.ball((1.0, -2.3, -8.8), 0.6), SNOW[0])
    surf = p.surface()
    p.put(p.ball((-2.2, 1.8, -4.0), 1.1) & surf, EYE_ICE, True)
    p.put(p.ball((2.2, 1.8, -4.0), 1.1) & surf, EYE_ICE, True)
    for i, (x0, z0) in enumerate(((-1.2, 0.8), (1.2, 1.2), (0, 2.4))):
        spike = p.rod((x0, 3.0, z0), (x0 * 1.4, 6.5, z0 + 2.2), 1.0, 0.3)
        p.put(spike, ICE[1 + i % 2])
    return p.v


def wolf_leg(seed: int, hind: bool) -> VoxelVolume:
    p = Part(-3, 3, -10, 1, -4, 5)
    if hind:
        m = p.chain([(0, 0, 0), (0, -3.6, 1.8), (0, -6.6, 2.6), (0, -9.0, 1.4)], 1.8, 0.9) \
            | p.ball((0, -9.3, 0.4), (1.3, 0.8, 1.8))
    else:
        m = p.chain([(0, 0, 0), (0, -4.6, 0.5), (0, -9.0, -0.2)], 1.5, 0.9) | p.ball((0, -9.3, -0.9), (1.3, 0.8, 1.8))
    p.put(m, WOLF[1])
    p.tone(m, WOLF, seed, bias=0.1)
    p.put(m & (p.y < -8.4), WOLF[3])
    return p.v


def wolf_tail(seed: int) -> VoxelVolume:
    p = Part(-3, 3, -10, 2, -2, 11)
    m = p.chain([(0, 0, 0), (0, -1.5, 3), (0, -4.5, 6), (0, -8, 7.6)], 1.6, 1.4) | p.ball((0, -4.5, 5.6), (2.4, 3, 2.4))
    p.put(m, WOLF[1])
    p.tone(m, WOLF, seed)
    p.tone(m & (p.y < -6), SNOW, seed + 1)
    return p.v


def round_shield(seed: int) -> VoxelVolume:
    """A round iron shield, rusted and frosted, a rim, a ring of rivets and a boss: held square in front of the guard
    (-z), where the game takes less damage. Wooden backing and a strap behind."""
    p = Part(-11, 11, -11, 11, -4, 4)
    r = np.hypot(p.x, p.y)
    disc = (r <= 9.6) & (p.z >= -0.9) & (p.z <= 0.9)
    p.put(disc, IRON[1])
    p.tone(disc, IRON, seed, cell=3)
    p.put(disc & (noise(disc.shape, seed + 1, 3) < 0.3), RUST[1])
    p.tone(disc & (noise(disc.shape, seed + 1, 3) < 0.3), RUST, seed + 2)
    p.put(disc & (p.z > 0.2), WOOD[2])
    rim = (r >= 8.4) & (r <= 9.9) & (p.z >= -1.8) & (p.z <= 1.2)
    p.put(rim, IRON[2])
    p.tone(rim, IRON[1:], seed + 3)
    boss = p.ball((0, 0, -1.2), (2.8, 2.8, 2.0))
    p.put(boss, IRON[0])
    p.tone(boss, IRON[:2], seed + 4, bias=-0.3)
    for a in np.arange(0, math.tau, math.tau / 10):
        p.put(p.ball((math.cos(a) * 6.2, math.sin(a) * 6.2, -1.1), 0.75), SILVER[0])
    speckle(p.v, SNOW, 0.1, seed + 5, top_only=True)
    p.put(p.rod((-4, 0, 1.6), (4, 0, 1.6), 0.8), RAG[2])
    return p.v


def guard_arm(seed: int, sword: bool) -> VoxelVolume:
    """The right arm holds a notched, rusty sword out front; the left reaches to the back of the shield."""
    if sword:
        p = Part(-4, 6, -16, 2, -20, 4)
        el, hand = (0.6, -6.5, 0.6), (0.8, -12.6, -3.0)
    else:
        p = Part(-3, 8, -10, 2, -11, 3)
        el, hand = (0.4, -6.0, -1.2), (5.0, -8.0, -8.6)
    m = p.rod((0, 0, 0), el, 1.0) | p.rod(el, hand, 0.95) | p.ball(el, 1.4) | p.ball(hand, 1.5)
    p.put(m, COLD_BONE[1])
    p.tone(m, COLD_BONE, seed, bias=-0.2)
    if sword:
        blade = p.rod((0.8, -12.4, -4.4), (0.8, -9.4, -18.0), 1.1, 0.7)
        p.put(blade, IRON[1])
        p.tone(blade, [IRON[0], IRON[1], RUST[1], IRON[2], RUST[2]], seed + 1)
        p.put(blade & (p.y > -10.6) & (noise(blade.shape, seed + 2, 1) < 0.3), DARK)     # notches
        p.put(p.rod((-1.8, -12.4, -4.2), (3.4, -12.4, -4.2), 0.8), IRON[2])
        p.put(p.ball((0.8, -12.9, -1.5), 1.0), IRON[2])
    return p.v


def wight_body(seed: int) -> VoxelVolume:
    """The barrow wight's armour: a frosted cuirass torn open on a cold blue light, layered spiked pauldrons, a mail
    skirt and a ragged tabard."""
    p = Part(-21, 21, -15, 36, -14, 14)
    x, y, z = p.x, p.y, p.z
    cuirass = (p.ball((0, 14, 0), (11, 13.5, 8.2)) & (y >= 2)) | p.ball((0, 2, 0.5), (8.6, 4.5, 6.6))
    p.put(cuirass, IRON[1])
    p.tone(cuirass, IRON, seed, cell=3)
    p.put(cuirass & (np.floor(y) % 5 == 0) & (y > 3), IRON[3])
    sk = p.ball((0, -2, 0.4), (10.2, 11, 8.2)) & ~p.ball((0, -2, 0.4), (8.8, 11, 6.8)) & (y <= 3)
    sk &= y >= -11 + 2.5 * np.abs(np.sin(x * 0.7 + z * 0.4))
    mail(p, sk, seed + 1)
    for z0, z1 in ((-10.2, -8.2), (8.2, 10.2)):
        tab = p.blk(-5.5, 5.5, -14, 5, z0, z1) & (y > -14 + 3 * np.abs(np.sin(x * 1.1)))
        p.put(tab, GRAVE_CLOTH[1])
        p.tone(tab, GRAVE_CLOTH, seed + 2)
    for sx in (-1, 1):
        pd = (p.ball((sx * 13, 25, 0.4), (6.8, 5, 7.2)) & (y > 21)) | (p.ball((sx * 13.6, 21.5, 0.4), (6.4, 3.6, 6.8)) & (y > 18.5))
        p.put(pd, IRON[1])
        p.tone(pd, IRON, seed + 3 + sx)
        p.put(pd & (np.abs(y - 21.2) < 0.6), IRON[3])
        for dz in (-2.5, 2.5):
            p.put(p.rod((sx * 13, 28.5, dz), (sx * 15.8, 34.0, dz * 1.2), 1.3, 0.3), IRON[2])
    p.put(p.rod((0, 25.5, 0.5), (0, 29.5, 0.5), 4.5), IRON[2])
    gash = p.ball((-2.5, 15, -8.2), (3.0, 4.2, 2.2)) & cuirass
    p.put(gash, DARK)
    p.put(gash & (np.floor(y) % 2 == 0) & (p.z > -8.0), COLD_BONE[2])
    p.put(p.ball((-2.5, 14.5, -6.8), (1.5, 1.7, 1.0)), EYE_ICE, True)
    speckle(p.v, SNOW, 0.2, seed + 4, top_only=True)
    speckle(p.v, RUST, 0.06, seed + 5)
    p.sock("head", (0, 29, 0.5))
    p.sock("armL", (-15, 22.5, 0.5))
    p.sock("armR", (15, 22.5, 0.5))
    p.sock("cape", (0, 27, 7.8))
    p.sock("legL", (-5.2, -1, 0.3))
    p.sock("legR", (5.2, -1, 0.3))
    return p.v


def wight_leg(seed: int) -> VoxelVolume:
    p = Part(-6, 6, -34, 2, -9, 7)
    thigh = p.rod((0, 0, 0), (0, -15, -1), 3.6, 3.0)
    p.put(thigh, GRAVE_CLOTH[1])
    p.tone(thigh, GRAVE_CLOTH, seed)
    greave = p.rod((0, -16, -0.8), (0, -29.5, 0.5), 3.0, 2.5) | p.rod((0, -31.8, 0.8), (0, -31.8, -5.2), 2.2, 1.8)
    p.put(greave, IRON[1])
    p.tone(greave, IRON, seed + 1)
    p.put(p.ball((0, -15.5, -1.2), (3.4, 3.2, 3.6)), IRON[0])
    speckle(p.v, SNOW, 0.15, seed + 2, top_only=True)
    return p.v


def wight_head(seed: int) -> VoxelVolume:
    """An old king's skull in a mail coif under an iron crown of icicles, a frost-white beard, eyes like cold stars."""
    p = Part(-11, 11, -8, 28, -11, 11)
    sk = p.ball((0, 8.5, 0.4), (6.4, 7.6, 6.8)) | p.ball((0, 3, -2.2), (4.6, 3.0, 4.2))
    p.put(sk, COLD_BONE[1])
    p.tone(sk, COLD_BONE, seed, bias=-0.1)
    coif = p.ball((0, 6.5, 0.8), (7.4, 8.6, 7.6)) & ~sk & (p.z > -1.4) & (p.y > -1)
    mail(p, coif, seed + 1)
    helm = p.ball((0, 8.8, 0.4), (7.4, 8.4, 7.8)) & (p.y > 10.4)
    p.put(helm, IRON[1])
    p.tone(helm, IRON, seed + 2)
    for sx in (-1, 1):
        p.put(p.ball((sx * 2.7, 8, -5.8), (2.0, 1.7, 1.8)) & p.v.occ, DARK)
        p.cut(p.ball((sx * 2.7, 8, -7.0), (1.6, 1.3, 1.0)))
        p.put(p.ball((sx * 2.7, 7.9, -5.6), (1.1, 1.0, 0.9)), EYE_ICE, True)
    p.put(p.ball((0, 5.5, -6.4), (1.0, 1.2, 1.4)) & p.v.occ, DARK)
    for k, bx in enumerate((-3.0, -1.5, 0.0, 1.5, 3.0)):
        hair = p.chain([(bx, 1.5, -4.4), (bx * 1.1, -2.5, -5.8), (bx * 0.9, -7, -6.0 + (k % 2))], 1.0, 0.6)
        p.put(hair, SNOW[1])
        p.tone(hair, SNOW, seed + 3 + k)
    rr = np.hypot(p.x, p.z - 0.4)
    band = (rr <= 8.6) & (rr >= 6.2) & (p.y >= 13.5) & (p.y <= 16.5)
    p.put(band, SILVER[1])
    p.tone(band, SILVER, seed + 8)
    for i in range(7):
        a = -math.pi / 2 + i / 7 * math.tau
        h = 9.0 if i == 0 else (6.5 if i % 2 else 5.0)
        b = (math.cos(a) * 7.6, 16.2, 0.4 + math.sin(a) * 7.6)
        tip = (b[0] * 0.95, 16.2 + h, b[2] * 0.95)
        p.put(p.rod(b, tip, 1.4, 0.4), SILVER[2])
        p.put(p.rod(b, tip, 1.4, 0.4) & (p.y > 16.2 + h * 0.5), hexc(ICE_HOT[1]), True)
    p.put(p.ball((0, 15, -8.4), (1.4, 1.4, 1.0)), EYE_ICE, True)
    return p.v


def wight_cape(seed: int) -> VoxelVolume:
    p = Part(-17, 17, -44, 2, -2, 11)
    x, y, z = p.x, p.y, p.z
    t = np.clip(-y / 42, 0, 1)
    zc = 1 + 3.5 * t + 0.035 * x ** 2
    bottom = 40 + 2.5 * np.sin(x * 0.9) + 1.5 * np.sin(x * 2.3 + 1)
    m = (np.abs(x) <= 11 + 4.5 * t) & (np.abs(z - zc) <= 0.9) & (y <= 1) & (-y <= bottom)
    m &= ~((noise(m.shape, seed, 2) < 0.07) & (t > 0.45))
    p.put(m, GRAVE_CLOTH[1])
    p.tone(m, GRAVE_CLOTH, seed + 1)
    speckle(p.v, SNOW, 0.4, seed + 2, top_only=True)
    return p.v


def wight_arm(seed: int, side: int, sword: bool) -> VoxelVolume:
    s = side
    p = Part(-8, 8, -32, 4, -14, 7)
    el = (1.6 * s, -13.5, 0.4)
    hand = (2.2 * s, -22, -7.5) if sword else (2.4 * s, -25.5, -4.6)
    upper = p.rod((0, 0, 0), el, 3.0, 2.6)
    mail(p, upper, seed)
    fore = p.rod(el, hand, 2.6, 2.9)
    p.put(fore, IRON[1])
    p.tone(fore, IRON, seed + 1)
    p.put(p.ball(el, 3.0), IRON[0])
    g = p.ball(hand, 3.3)
    p.put(g, IRON[2])
    p.tone(g, IRON[1:], seed + 2)
    speckle(p.v, SNOW, 0.15, seed + 3, top_only=True)
    if sword:
        p.sock("sword", hand)
    return p.v


def ice_sword(seed: int) -> VoxelVolume:
    """The wight's greatsword: a blade of glowing faceted ice, an iron guard tipped with ice, a dark grip."""
    p = Part(-7, 7, -8, 47, -5, 5)
    p.put(p.rod((0, -5, 0), (0, 2.5, 0), 1.1), RAG[3])
    p.put(p.ball((0, -6, 0), 1.7), IRON[1])
    p.put(p.rod((-5.5, 3.4, 0), (5.5, 3.4, 0), 1.3), IRON[2])
    p.put(p.ball((-5.8, 3.4, 0), 1.0) | p.ball((5.8, 3.4, 0), 1.0), hexc(ICE_HOT[1]), True)
    ice_crystal(p.v, p.cv((0, 4.5, 0)), p.cv((0, 46, 0)), 4.4, True, lit=True)
    return p.v


def stage_monster_models() -> dict:
    m = {}

    def add(name, fn):
        m[name] = (fn, 1)

    add("LanternWisp_Lantern", lambda: lantern_cage(601))
    add("LanternWisp_Flame", lambda: spirit_flame(602))
    add("LanternWisp_Tail", lambda: wisp_tail(603))
    add("BogCrawler_Body", lambda: crawler_body(611))
    add("BogCrawler_Hump", lambda: crawler_hump(612))
    add("DrownedMonk_Robe", lambda: monk_robe(621))
    add("DrownedMonk_Head", lambda: cowl(622, WET_ROBE, DARK, EYE_TEAL, ((0, 8, 2.5), (0, 10.5, 6.5)), chin=DROWNED[2]))
    add("DrownedMonk_ArmL", lambda: monk_sleeve(623, -1))
    add("DrownedMonk_ArmR", lambda: monk_sleeve(624, 1))
    add("BellMatron_Bell", lambda: matron_bell(631))
    add("BellMatron_Torso", lambda: matron_torso(632))
    add("BellMatron_Head", lambda: matron_head(633))
    add("BellMatron_Veil", lambda: matron_veil(634))
    add("BellMatron_ArmL", lambda: matron_arm(635, -1))
    add("BellMatron_ArmR", lambda: matron_arm(636, 1))
    add("BoneArcher_Body", lambda: skel_body(SKULL_BONE, 641))
    add("BoneArcher_Head", lambda: skel_head(SKULL_BONE, 642, GLOW_GOLD))
    add("BoneArcher_Leg", lambda: skel_leg(SKULL_BONE, 643))
    add("BoneArcher_ArmL", lambda: archer_bow_arm(644))
    add("BoneArcher_ArmR", lambda: archer_draw_arm(645))
    add("ShieldGhoul_Body", lambda: ghoul_body(651))
    add("ShieldGhoul_Head", lambda: ghoul_head(652))
    add("ShieldGhoul_Leg", lambda: ghoul_leg(653))
    add("ShieldGhoul_ArmL", lambda: ghoul_arm(654, True))
    add("ShieldGhoul_ArmR", lambda: ghoul_arm(655, False))
    add("ShieldGhoul_Shield", lambda: ghoul_shield(656))
    add("CarrionCrow_Body", lambda: crow_body(661))
    add("CarrionCrow_WingL", lambda: crow_wing(662, False))
    add("CarrionCrow_WingR", lambda: crow_wing(662, True))
    add("OssuaryKing_Robe", lambda: king_robe(671))
    add("OssuaryKing_Torso", lambda: king_torso(672))
    add("OssuaryKing_Head", lambda: king_head(673))
    add("OssuaryKing_ArmL", lambda: king_arm(674, -1))
    add("OssuaryKing_ArmR", lambda: king_arm(675, 1))
    add("OssuaryKing_Sceptre", lambda: king_sceptre(676))
    add("CinderImp_Body", lambda: imp_body(681))
    add("CinderImp_Head", lambda: imp_head(682))
    add("CinderImp_Leg", lambda: imp_leg(683))
    add("CinderImp_Arm", lambda: imp_arm(684))
    add("CinderImp_Tail", lambda: imp_tail(685))
    for i, (name, pal) in enumerate(WRAITH.items()):
        add(f"{name}_Body", lambda p=pal, s=691 + i * 10: wraith_body(p, s))
        add(f"{name}_Tatters", lambda p=pal, s=692 + i * 10: wraith_tatters(p, s))
        add(f"{name}_Hood", lambda p=pal, s=693 + i * 10: wraith_hood(p, s))
        add(f"{name}_ArmL", lambda p=pal, s=694 + i * 10: wraith_arm(p, s, -1))
        add(f"{name}_ArmR", lambda p=pal, s=695 + i * 10: wraith_arm(p, s, 1))
    add("PyreGolem_Body", lambda: golem_body(711))
    add("PyreGolem_Head", lambda: golem_head(712))
    add("PyreGolem_Leg", lambda: golem_leg(713))
    add("PyreGolem_ArmL", lambda: golem_arm(714, -1))
    add("PyreGolem_ArmR", lambda: golem_arm(715, 1))
    add("BurningAbbot_Robe", lambda: abbot_robe(721))
    add("BurningAbbot_Torso", lambda: abbot_torso(722))
    add("BurningAbbot_Head", lambda: cowl(723, ABBOT, CHAR[3], hexc(FIRE_RAMP[1]), ((0, 9, 1.5), (0, 15, 2.5)),
                                         mouth=EMBER[1]))
    add("BurningAbbot_Flames", lambda: abbot_flames(724))
    add("BurningAbbot_ArmL", lambda: abbot_arm(725, -1, True))
    add("BurningAbbot_ArmR", lambda: abbot_arm(726, 1, False))
    add("BurningAbbot_Censer", lambda: censer(727))
    add("BarrowWolf_Body", lambda: wolf_body(731))
    add("BarrowWolf_Head", lambda: wolf_head(732))
    add("BarrowWolf_LegFront", lambda: wolf_leg(733, False))
    add("BarrowWolf_LegHind", lambda: wolf_leg(734, True))
    add("BarrowWolf_Tail", lambda: wolf_tail(735))
    add("BarrowGuard_Body", lambda: skel_body(COLD_BONE, 741, 1.1, "guard"))
    add("BarrowGuard_Head", lambda: skel_head(COLD_BONE, 742, EYE_ICE, 1.1, "guard"))
    add("BarrowGuard_Leg", lambda: skel_leg(COLD_BONE, 743, 1.1))
    add("BarrowGuard_ArmL", lambda: guard_arm(744, False))
    add("BarrowGuard_ArmR", lambda: guard_arm(745, True))
    add("BarrowGuard_Shield", lambda: round_shield(746))
    add("BarrowWight_Body", lambda: wight_body(751))
    add("BarrowWight_Leg", lambda: wight_leg(752))
    add("BarrowWight_Head", lambda: wight_head(753))
    add("BarrowWight_Cape", lambda: wight_cape(754))
    add("BarrowWight_ArmL", lambda: wight_arm(755, -1, False))
    add("BarrowWight_ArmR", lambda: wight_arm(756, 1, True))
    add("BarrowWight_Sword", lambda: ice_sword(757))
    return m


MODELS.update(stage_monster_models())


def stand(leg: str, body: str, key: str = "legL") -> float:
    """How high a body's joint sits so the feet of the leg hung from its socket touch the ground."""
    return round(-(hang(leg)[1] + sock(body, key)[1]), 3)


def stage_monster_rigs() -> dict:
    """The sixteen stage monsters' rigs. Heights are the rest pose's top, in voxels (24 to a unit)."""
    R = {}
    # Drowned Chapel
    # A lantern swinging from its ring as if carried by no one, a soul flickering inside, a trail of light under it.
    lw = "LanternWisp_Lantern"
    R["LanternWisp"] = {"height": 29, "parts": [
        rp("Lantern", lw, -1, (0, 29, 0), [
            wave("Lift", 1.5, 0.55), wave("Roll", 7, 0.45), wave("Pitch", 4, 0.35, 0.3), held("Pitch", -12, "Moving")]),
        rp("Flame", "LanternWisp_Flame", 0, sock(lw, "flame"), [
            wave("Squash", 0.12, 3.5), wave("Pulse", 0.06, 5.0, 0.3), wave("Roll", 6, 2.1)]),
        rp("Tail", "LanternWisp_Tail", 0, sock(lw, "tail"), [
            held("Pitch", -15, "Moving"), wave("Roll", 12, 1.3), wave("Pitch", 10, 0.9, 0.2)]),
    ]}
    # Oozes along in ripples, its spiny back rolling a beat behind; at rest it heaves.
    R["BogCrawler"] = {"height": 15, "parts": [
        rp("Body", "BogCrawler_Body", -1, (0, 0, 0), [
            wave("Squash", 0.08, 1.4, 0.0, "Moving"), wave("Squash", 0.03, 0.5, 0.0, "Idle"), wave("Roll", 2, 0.7)]),
        rp("Hump", "BogCrawler_Hump", 0, sock("BogCrawler_Body", "hump"), [
            wave("Pitch", 6, 1.4, 0.25, "Moving"), wave("Roll", 4, 0.7, 0.5), wave("Squash", 0.06, 0.9)]),
    ]}
    # Shuffles, stooped, swaying slowly; the head nods as if chanting.
    mr = "DrownedMonk_Robe"
    R["DrownedMonk"] = {"height": 41, "parts": [
        rp("Robe", mr, -1, (0, 0, 0), [
            wave("Roll", 3, 0.3), held("Pitch", -6, "Moving"), wave("Lift", 0.7, 1.6, 0.0, "Moving", rectify=True),
            wave("Roll", 3, 0.8, 0.0, "Moving"), wave("Squash", 0.02, 0.4, 0.0, "Idle")]),
        rp("Head", "DrownedMonk_Head", 0, sock(mr, "head"), [
            wave("Yaw", 10, 0.15, 0.0, "Idle"), wave("Pitch", 5, 0.35, 0.3)]),
        rp("ArmL", "DrownedMonk_ArmL", 0, sock(mr, "armL"), [
            held("Roll", -8), wave("Pitch", 10, 0.8, 0.0, "Moving"), wave("Pitch", 3, 0.35, 0.0, "Idle")]),
        rp("ArmR", "DrownedMonk_ArmR", 0, sock(mr, "armR"), [
            held("Roll", 8), wave("Pitch", 10, 0.8, 0.5, "Moving"), wave("Pitch", 3, 0.35, 0.5, "Idle")]),
    ]}
    # The boss hovers: the bell swings under her a beat apart from her torso; her veil streams, her arms reach.
    mt = "BellMatron_Torso"
    R["BellMatron"] = {"height": 84, "parts": [
        rp("Bell", "BellMatron_Bell", -1, (0, 42, 0), [
            wave("Lift", 1.5, 0.4), wave("Roll", 4, 0.35), wave("Pitch", 3, 0.28, 0.3), held("Pitch", -4, "Moving")]),
        rp("Torso", mt, -1, (0, 40, 0), [
            wave("Lift", 1.5, 0.4), wave("Roll", 3, 0.35, 0.5), held("Pitch", -6, "Moving"),
            wave("Squash", 0.02, 0.3, 0.0, "Idle")]),
        rp("Head", "BellMatron_Head", 1, sock(mt, "head"), [
            wave("Roll", 6, 0.25), wave("Yaw", 10, 0.17, 0.0, "Idle"), wave("Pitch", 4, 0.4)]),
        rp("Veil", "BellMatron_Veil", 2, sock("BellMatron_Head", "veil"), [
            held("Pitch", -18, "Moving"), wave("Pitch", 5, 1.5), wave("Roll", 4, 0.9)]),
        rp("ArmL", "BellMatron_ArmL", 1, sock(mt, "armL"), [
            held("Roll", -10), held("Pitch", 12), wave("Pitch", 8, 0.5), wave("Roll", 4, 0.37)]),
        rp("ArmR", "BellMatron_ArmR", 1, sock(mt, "armR"), [
            held("Roll", 10), held("Pitch", 12), wave("Pitch", 8, 0.5, 0.5), wave("Roll", 4, 0.37, 0.5)]),
    ]}

    # Ossuary Hills
    # Walks with its bow drawn and levelled, the string arm trembling.
    ab = "BoneArcher_Body"
    R["BoneArcher"] = {"height": 37, "parts": [
        rp("Body", ab, -1, (0, stand("BoneArcher_Leg", ab), 0), [
            wave("Lift", 1.0, 1.2, 0.0, "Moving", rectify=True), wave("Roll", 2, 1.2, 0.0, "Moving"),
            held("Pitch", -5, "Moving"), wave("Squash", 0.025, 0.5, 0.0, "Idle")]),
        rp("LegL", "BoneArcher_Leg", 0, sock(ab, "legL"), [wave("Pitch", 28, 1.2, 0.0, "Moving")]),
        rp("LegR", "BoneArcher_Leg", 0, sock(ab, "legR"), [wave("Pitch", 28, 1.2, 0.5, "Moving")]),
        rp("ArmL", "BoneArcher_ArmL", 0, sock(ab, "armL"), [wave("Pitch", 3, 0.5, 0.0, "Idle")]),
        rp("ArmR", "BoneArcher_ArmR", 0, sock(ab, "armR"), [wave("Pitch", 3, 0.6)]),
        rp("Head", "BoneArcher_Head", 0, sock(ab, "head"), [
            wave("Yaw", 8, 0.2, 0.0, "Idle"), wave("Pitch", 3, 2.4, 0.25, "Moving")]),
    ]}
    # Lurches behind its shield, which stays square in front (-z); the free arm swings low.
    gb = "ShieldGhoul_Body"
    R["ShieldGhoul"] = {"height": 35, "parts": [
        rp("Body", gb, -1, (0, stand("ShieldGhoul_Leg", gb), 0), [
            held("Pitch", -6, "Moving"), wave("Lift", 1.0, 1.1, 0.0, "Moving", rectify=True),
            wave("Roll", 3, 1.1, 0.0, "Moving"), wave("Squash", 0.03, 0.45, 0.0, "Idle"), wave("Roll", 2, 0.3, 0.0, "Idle")]),
        rp("LegL", "ShieldGhoul_Leg", 0, sock(gb, "legL"), [wave("Pitch", 26, 1.1, 0.0, "Moving")]),
        rp("LegR", "ShieldGhoul_Leg", 0, sock(gb, "legR"), [wave("Pitch", 26, 1.1, 0.5, "Moving")]),
        rp("Head", "ShieldGhoul_Head", 0, sock(gb, "head"), [
            wave("Yaw", 10, 0.25, 0.0, "Idle"), wave("Pitch", 5, 2.2, 0.0, "Moving"), wave("Roll", 4, 0.4)]),
        rp("ArmL", "ShieldGhoul_ArmL", 0, sock(gb, "armL")),
        rp("ArmR", "ShieldGhoul_ArmR", 0, sock(gb, "armR"), [
            wave("Pitch", 22, 1.1, 0.5, "Moving"), wave("Pitch", 4, 0.5, 0.0, "Idle")]),
        rp("Shield", "ShieldGhoul_Shield", 0, sock(gb, "shield"), [wave("Roll", 2, 1.1, 0.25, "Moving")]),
    ]}
    # Flaps low over the ground, bobbing with each wingbeat (the bat's rig, a heavier beat).
    cb = "CarrionCrow_Body"
    R["CarrionCrow"] = {"height": 15, "parts": [
        rp("Body", cb, -1, (0, 7, 0), [
            wave("Lift", 1.2, 4.0, 0.25), held("Pitch", -8), wave("Roll", 4, 0.6)]),
        rp("WingL", "CarrionCrow_WingL", 0, sock(cb, "wingL"), [held("Roll", -10), wave("Roll", -32, 4.0)]),
        rp("WingR", "CarrionCrow_WingR", 0, sock(cb, "wingR"), [held("Roll", 10), wave("Roll", 32, 4.0)]),
    ]}
    # The boss strides slowly, robe swaying, sceptre arm swinging out; standing, he looks about.
    kr, kt, ka = "OssuaryKing_Robe", "OssuaryKing_Torso", "OssuaryKing_ArmR"
    R["OssuaryKing"] = {"height": 96, "parts": [
        rp("Robe", kr, -1, (0, 0, 0), [
            wave("Lift", 0.8, 0.9, 0.0, "Moving", rectify=True), wave("Roll", 2, 0.45, 0.0, "Moving"),
            wave("Squash", 0.015, 0.35, 0.0, "Idle")]),
        rp("Torso", kt, 0, sock(kr, "torso"), [
            held("Pitch", -4, "Moving"), wave("Roll", 2, 0.3), wave("Squash", 0.02, 0.35, 0.0, "Idle")]),
        rp("Head", "OssuaryKing_Head", 1, sock(kt, "head"), [
            wave("Yaw", 8, 0.15, 0.0, "Idle"), wave("Roll", 3, 0.27), wave("Pitch", 3, 0.9, 0.25, "Moving")]),
        rp("ArmL", "OssuaryKing_ArmL", 1, sock(kt, "armL"), [
            held("Roll", -8), wave("Pitch", 10, 0.45, 0.0, "Moving"), wave("Pitch", 4, 0.35, 0.5, "Idle")]),
        rp("ArmR", ka, 1, sock(kt, "armR"), [
            held("Roll", 8), wave("Pitch", 8, 0.45, 0.5, "Moving"), wave("Pitch", 3, 0.35, 0.0, "Idle")]),
        rp("Sceptre", "OssuaryKing_Sceptre", 4, sock(ka, "sceptre"), [wave("Roll", 3, 0.45, 0.25)]),
    ]}

    # Ashen Abbey
    # Scampers fast, bouncing; standing, it hops from foot to foot, clawing the air, its tail lashing.
    ib = "CinderImp_Body"
    R["CinderImp"] = {"height": 27, "parts": [
        rp("Body", ib, -1, (0, stand("CinderImp_Leg", ib), 0), [
            wave("Lift", 1.2, 2.2, 0.0, "Moving", rectify=True), held("Pitch", -10, "Moving"),
            wave("Roll", 4, 2.2, 0.0, "Moving"), wave("Lift", 0.6, 1.2, 0.0, "Idle", rectify=True),
            wave("Squash", 0.05, 1.2, 0.0, "Idle")]),
        rp("LegL", "CinderImp_Leg", 0, sock(ib, "legL"), [wave("Pitch", 35, 2.2, 0.0, "Moving")]),
        rp("LegR", "CinderImp_Leg", 0, sock(ib, "legR"), [wave("Pitch", 35, 2.2, 0.5, "Moving")]),
        rp("ArmL", "CinderImp_Arm", 0, sock(ib, "armL"), [
            held("Roll", -12), wave("Pitch", 30, 2.2, 0.5, "Moving"), wave("Pitch", 8, 1.2, 0.0, "Idle")]),
        rp("ArmR", "CinderImp_Arm", 0, sock(ib, "armR"), [
            held("Roll", 12), wave("Pitch", 30, 2.2, 0.0, "Moving"), wave("Pitch", 8, 1.2, 0.5, "Idle")]),
        rp("Tail", "CinderImp_Tail", 0, sock(ib, "tail"), [wave("Roll", 15, 1.3), wave("Pitch", 8, 2.2, 0.0, "Moving")]),
        rp("Head", "CinderImp_Head", 0, sock(ib, "head"), [wave("Roll", 6, 0.7), wave("Yaw", 12, 0.4, 0.0, "Idle")]),
    ]}
    # Floats and drifts, hunched, its tatters trailing; the claws reach and curl. FrostWraith is the same rig in ice.
    for name in WRAITH:
        wb = f"{name}_Body"
        R[name] = {"height": 46, "parts": [
            rp("Body", wb, -1, (0, 10, 0), [
                wave("Lift", 2.0, 0.5), wave("Roll", 4, 0.33), held("Pitch", -10, "Moving"), wave("Pitch", 3, 0.4, 0.0, "Idle")]),
            rp("Tatters", f"{name}_Tatters", 0, sock(wb, "tatters"), [
                held("Pitch", -20, "Moving"), wave("Pitch", 8, 1.6), wave("Roll", 6, 1.1)]),
            rp("Hood", f"{name}_Hood", 0, sock(wb, "hood"), [
                wave("Pitch", 5, 0.5, 0.3), wave("Yaw", 10, 0.2, 0.0, "Idle"), wave("Roll", 4, 0.27)]),
            rp("ArmL", f"{name}_ArmL", 0, sock(wb, "armL"), [held("Roll", -5), wave("Pitch", 10, 0.6)]),
            rp("ArmR", f"{name}_ArmR", 0, sock(wb, "armR"), [held("Roll", 5), wave("Pitch", 10, 0.6, 0.5)]),
        ]}
    # Plods heavily, rocking side to side, the great arms swinging against the legs.
    pb = "PyreGolem_Body"
    R["PyreGolem"] = {"height": 49, "parts": [
        rp("Body", pb, -1, (0, stand("PyreGolem_Leg", pb), 0), [
            wave("Lift", 1.2, 0.8, 0.0, "Moving", rectify=True), wave("Roll", 4, 0.8, 0.0, "Moving"),
            held("Pitch", -6, "Moving"), wave("Squash", 0.02, 0.4, 0.0, "Idle")]),
        rp("LegL", "PyreGolem_Leg", 0, sock(pb, "legL"), [wave("Pitch", 22, 0.8, 0.0, "Moving")]),
        rp("LegR", "PyreGolem_Leg", 0, sock(pb, "legR"), [wave("Pitch", 22, 0.8, 0.5, "Moving")]),
        rp("ArmL", "PyreGolem_ArmL", 0, sock(pb, "armL"), [
            held("Roll", -4), wave("Pitch", 18, 0.8, 0.5, "Moving"), wave("Pitch", 3, 0.4, 0.0, "Idle")]),
        rp("ArmR", "PyreGolem_ArmR", 0, sock(pb, "armR"), [
            held("Roll", 4), wave("Pitch", 18, 0.8, 0.0, "Moving"), wave("Pitch", 3, 0.4, 0.5, "Idle")]),
        rp("Head", "PyreGolem_Head", 0, sock(pb, "head"), [
            wave("Yaw", 6, 0.2, 0.0, "Idle"), wave("Pitch", 3, 1.6, 0.0, "Moving")]),
    ]}
    # The boss paces in a crown of fire, swinging his censer like a pendulum.
    br, bt, bl = "BurningAbbot_Robe", "BurningAbbot_Torso", "BurningAbbot_ArmL"
    R["BurningAbbot"] = {"height": 88, "parts": [
        rp("Robe", br, -1, (0, 0, 0), [
            wave("Lift", 0.6, 0.8, 0.0, "Moving", rectify=True), wave("Roll", 2, 0.4, 0.0, "Moving"),
            wave("Squash", 0.015, 0.35, 0.0, "Idle")]),
        rp("Torso", bt, 0, sock(br, "torso"), [
            held("Pitch", -4, "Moving"), wave("Roll", 2, 0.3), wave("Squash", 0.02, 0.35, 0.0, "Idle")]),
        rp("Head", "BurningAbbot_Head", 1, sock(bt, "head"), [wave("Yaw", 8, 0.15, 0.0, "Idle"), wave("Pitch", 3, 0.3)]),
        rp("Flames", "BurningAbbot_Flames", 1, sock(bt, "flames"), [
            held("Pitch", 10, "Moving"), wave("Squash", 0.08, 3.0), wave("Pulse", 0.04, 5.5, 0.3),
            wave("Roll", 4, 1.9), wave("Pitch", 3, 1.5, 0.4)]),
        rp("ArmL", bl, 1, sock(bt, "armL"), [wave("Pitch", 6, 0.7, 0.5)]),
        rp("Censer", "BurningAbbot_Censer", 4, sock(bl, "censer"), [wave("Pitch", 32, 0.7), wave("Roll", 8, 0.35)]),
        rp("ArmR", "BurningAbbot_ArmR", 1, sock(bt, "armR"), [
            wave("Pitch", 10, 0.8, 0.5, "Moving"), wave("Pitch", 3, 0.35, 0.0, "Idle")]),
    ]}

    # Frostfell Barrows
    # Trots on diagonal pairs (front left with back right), head low, tail streaming; standing, it sniffs about.
    wb = "BarrowWolf_Body"
    trot = 2.0
    R["BarrowWolf"] = {"height": 24, "parts": [
        rp("Body", wb, -1, (0, stand("BarrowWolf_LegFront", wb, "legFL"), 0), [
            wave("Lift", 0.8, trot, 0.0, "Moving", rectify=True), wave("Pitch", 3, trot, 0.0, "Moving"),
            wave("Squash", 0.025, 0.6, 0.0, "Idle")]),
        rp("Head", "BarrowWolf_Head", 0, sock(wb, "head"), [
            held("Pitch", -6), wave("Pitch", 5, trot, 0.25, "Moving"), wave("Yaw", 12, 0.22, 0.0, "Idle"),
            wave("Roll", 3, 0.5, 0.0, "Idle")]),
        rp("Tail", "BarrowWolf_Tail", 0, sock(wb, "tail"), [
            held("Pitch", -15, "Moving"), wave("Roll", 14, 0.8), wave("Pitch", 6, trot, 0.0, "Moving")]),
        rp("LegFL", "BarrowWolf_LegFront", 0, sock(wb, "legFL"), [wave("Pitch", 32, trot, 0.0, "Moving")]),
        rp("LegFR", "BarrowWolf_LegFront", 0, sock(wb, "legFR"), [wave("Pitch", 32, trot, 0.5, "Moving")]),
        rp("LegBL", "BarrowWolf_LegHind", 0, sock(wb, "legBL"), [wave("Pitch", 32, trot, 0.5, "Moving")]),
        rp("LegBR", "BarrowWolf_LegHind", 0, sock(wb, "legBR"), [wave("Pitch", 32, trot, 0.0, "Moving")]),
    ]}
    # Marches with its round shield square in front (-z), sword levelled.
    gb = "BarrowGuard_Body"
    R["BarrowGuard"] = {"height": 45, "parts": [
        rp("Body", gb, -1, (0, stand("BarrowGuard_Leg", gb), 0), [
            held("Pitch", -5, "Moving"), wave("Lift", 0.9, 1.1, 0.0, "Moving", rectify=True),
            wave("Roll", 2, 1.1, 0.0, "Moving"), wave("Squash", 0.025, 0.45, 0.0, "Idle")]),
        rp("LegL", "BarrowGuard_Leg", 0, sock(gb, "legL"), [wave("Pitch", 26, 1.1, 0.0, "Moving")]),
        rp("LegR", "BarrowGuard_Leg", 0, sock(gb, "legR"), [wave("Pitch", 26, 1.1, 0.5, "Moving")]),
        rp("ArmL", "BarrowGuard_ArmL", 0, sock(gb, "armL")),
        rp("ArmR", "BarrowGuard_ArmR", 0, sock(gb, "armR"), [
            wave("Pitch", 20, 1.1, 0.5, "Moving"), wave("Pitch", 4, 0.45, 0.0, "Idle")]),
        rp("Shield", "BarrowGuard_Shield", 0, (-2.5, 6.5, -10), [wave("Roll", 2, 1.1, 0.25, "Moving")]),
        rp("Head", "BarrowGuard_Head", 0, sock(gb, "head"), [
            wave("Yaw", 8, 0.2, 0.0, "Idle"), wave("Pitch", 3, 2.2, 0.25, "Moving")]),
    ]}
    # The boss strides in ringing armour, the ice sword raised before him, his cloak streaming.
    xb, xa = "BarrowWight_Body", "BarrowWight_ArmR"
    R["BarrowWight"] = {"height": 86, "parts": [
        rp("Body", xb, -1, (0, stand("BarrowWight_Leg", xb), 0), [
            held("Pitch", -4, "Moving"), wave("Lift", 1.2, 0.75, 0.0, "Moving", rectify=True),
            wave("Roll", 2.5, 0.75, 0.0, "Moving"), wave("Squash", 0.02, 0.35, 0.0, "Idle")]),
        rp("LegL", "BarrowWight_Leg", 0, sock(xb, "legL"), [wave("Pitch", 22, 0.75, 0.0, "Moving")]),
        rp("LegR", "BarrowWight_Leg", 0, sock(xb, "legR"), [wave("Pitch", 22, 0.75, 0.5, "Moving")]),
        rp("Cape", "BarrowWight_Cape", 0, sock(xb, "cape"), [
            held("Pitch", -18, "Moving"), wave("Pitch", 5, 1.8, 0.0, "Moving"), wave("Pitch", 2, 0.4, 0.0, "Idle")]),
        rp("Head", "BarrowWight_Head", 0, sock(xb, "head"), [
            wave("Yaw", 8, 0.15, 0.0, "Idle"), wave("Pitch", 3, 1.5, 0.25, "Moving")]),
        rp("ArmL", "BarrowWight_ArmL", 0, sock(xb, "armL"), [
            held("Roll", -6), wave("Pitch", 18, 0.75, 0.5, "Moving"), wave("Pitch", 3, 0.35, 0.0, "Idle")]),
        rp("ArmR", xa, 0, sock(xb, "armR"), [
            held("Roll", 6), wave("Pitch", 6, 0.75, 0.0, "Moving"), wave("Pitch", 3, 0.35, 0.5, "Idle")]),
        rp("Sword", "BarrowWight_Sword", 6, sock(xa, "sword"), [held("Pitch", -35), wave("Roll", 3, 0.5)]),
    ]}
    return R


RIGS.update(stage_monster_rigs())


# ---- chests, the enemy arrow, falling bones

# 0.1 readability: oak and dark wood read as the ground, so the chests are lacquered: an elite's crimson, a boss's royal violet.
ELITE_LACQUER = ramp("#c84a3a", "#a0322a", "#742222", "#4a1616")
BOSS_LACQUER = ramp("#8058c0", "#62409c", "#472c76", "#2c1a4c")


def chest(seed: int, boss: bool, opened: bool) -> VoxelVolume:
    """A treasure chest, its lock facing -z. Elite: crimson lacquer bound in gold, 0.9 units wide. Boss: royal violet
    lacquer bound in gold on gold feet, a ruby on the lid, 1.3 units wide. Both locks glow gold (0.1 readability: oak
    and iron read as the ground). Opened: the lid swung back past upright and a
    heap of glowing gold inside, motes of light over it. Open and shut share one canvas (pinned), so swapping one for
    the other does not shift the chest."""
    hw, hd, hb, lh = (15.0, 10.0, 12.0, 8.0) if boss else (10.5, 7.0, 9.0, 5.4)
    wood = BOSS_LACQUER if boss else ELITE_LACQUER
    trim = GILT
    p = Part(-int(hw) - 2, int(hw) + 2, 0, int(hb + 2 * hd + 4), -int(hd) - 12, int(hd) + 12)
    X, Y, Z = p.x, p.y, p.z
    if opened:
        th = math.radians(105)
        dy, dz = Y - hb, Z - hd
        LY, LZ = hb + dy * math.cos(th) + dz * math.sin(th), hd - dy * math.sin(th) + dz * math.cos(th)
    else:
        LY, LZ = Y, Z

    def lid_at(cy, cz, grow=0.0):
        return (np.abs(X) <= hw) & (cy >= hb) & (((cy - hb) / (lh + grow)) ** 2 + (cz / (hd + grow)) ** 2 <= 1)

    def bands(cx):
        return (np.abs(np.abs(cx) - (hw * 0.62)) <= 1.0) | ((np.abs(cx) <= 1.0) & boss)

    base = 1.5 if boss else 0.0
    body = p.blk(-hw, hw, base, hb, -hd, hd)
    body_band = p.blk(-hw, hw, base, hb, -hd - 0.8, hd + 0.8) & bands(X)
    lid = lid_at(LY, LZ)
    lid_band = lid_at(LY, LZ, 0.8) & bands(X)
    p.put(body | lid, wood[1])
    p.tone(body | lid, wood, seed, cell=2)
    p.put(body & (np.floor(Y - base) % 3 == 0), wood[3])
    p.put(lid & ((np.arctan2(LY - hb, LZ) * 7 / math.pi) % 1 < 0.18), wood[3])
    p.put(body_band | lid_band, trim[1])
    p.put((body_band | lid_band) & (noise(body.shape, seed + 1, 2) < 0.3), trim[0])
    corner = (np.abs(X) >= hw - 1.4) & ((np.abs(Z) >= hd - 1.4) | (Y <= base + 1.2) | (np.abs(Y - hb) <= 0.8))
    p.put(body & corner, GILT[1])
    p.put(lid & (np.abs(X) >= hw - 1.4), GILT[1])
    p.put(lid & (np.abs(LY - hb) <= 0.8), trim[2])
    p.put(body & (np.abs(Y - hb) <= 0.8), trim[2])
    plate = p.blk(-2.2, 2.2, hb - 4.0, hb - 0.2, -hd - 0.9, -hd)
    p.put(plate, GLOW_GOLD, True)
    p.put(plate & (np.abs(X) <= 0.5) & (Y > hb - 3.0) & (Y < hb - 1.2), DARK)
    hasp = (np.abs(X) <= 1.2) & (LY >= hb) & (LY <= hb + 2.4) & (LZ >= -hd - 0.9) & (LZ <= -hd + 0.4)
    p.put(hasp, GLOW_GOLD, True)
    if boss:
        for sx in (-1, 1):
            for sz in (-1, 1):
                p.put(p.ball((sx * (hw - 1.5), 0.9, sz * (hd - 1.5)), (2.0, 1.4, 2.0)), GILT[1])
        gz = -hd * math.sqrt(1 - (3.0 / lh) ** 2) - 0.4
        setting = (((X / 3.4) ** 2 + ((LY - hb - 3.0) / 3.4) ** 2 + ((LZ - gz) / 1.4) ** 2) <= 1)
        gem = (((X / 2.2) ** 2 + ((LY - hb - 3.0) / 2.2) ** 2 + ((LZ - gz + 0.9) / 1.6) ** 2) <= 1)
        p.put(setting, GILT[0])
        p.put(gem, RUBY, True)
        p.put(gem & ((X / 1.0) ** 2 + ((LY - hb - 3.4) / 1.0) ** 2 <= 1), hexc("#ff7a6a"), True)
    if opened:
        inner = p.blk(-hw + 1.5, hw - 1.5, base + 2.0, hb + 1, -hd + 1.5, hd - 1.5)
        p.cut(inner)
        heap = inner & (Y <= hb - 1.0 + 2.8 * (1 - (X / (hw - 1.5)) ** 2 - (Z / (hd - 1.5)) ** 2))
        p.put(heap, GLOW_GOLD, True)
        n = noise(heap.shape, seed + 2, 1)
        p.put(heap & (n < 0.35), GILT[1], True)
        p.put(heap & (n > 0.85), GILT[0], True)
        p.put(heap & (n > 0.985), RUBY, True)
        p.put(heap & (n < 0.012), EYE_TEAL, True)
        rng = np.random.default_rng(seed + 3)
        for _ in range(6 if boss else 4):
            x, y, z = rng.uniform(-hw * 0.6, hw * 0.6), rng.uniform(hb + 3, hb + 10), rng.uniform(-hd * 0.5, hd * 0.5)
            p.put(p.ball((x, y, z), 0.6) | p.ball((x, y, z), (1.2, 0.5, 0.5)), GILT[0], True)
    return p.v


def bone_arrow() -> VoxelVolume:
    """The bone archers' arrow: a bone shaft knuckled in the middle, a pale bone head with a faint amber point (it
    has to read at night), black fletching. Nose along +z, head on the canvas centre like the other projectiles."""
    p = Part(-3, 3, -3, 3, -1, 24)
    shaft = p.rod((0, 0, 1), (0, 0, 18), 0.75) | p.ball((0, 0, 10.5), 1.1)
    p.put(shaft, SKULL_BONE[1])
    p.put(shaft & (np.floor(p.z) % 4 == 0), SKULL_BONE[2])
    head = p.rod((0, 0, 17.5), (0, 0, 23.0), 1.8, 0.3)
    p.put(head, SKULL_BONE[0])
    p.put(head & (p.z > 21.2), GLOW_GOLD, True)
    w = 2.2 * np.clip((6.0 - p.z) / 2.5, 0, 1)
    vanes = (p.z >= 0) & (p.z <= 6) & ((((np.abs(p.x) > 0.9) & (np.abs(p.x) < 0.9 + w) & (p.y > 0) & (p.y < 1))
                                        | ((np.abs(p.y) > 0.9) & (np.abs(p.y) < 0.9 + w) & (p.x > -1) & (p.x < 0))))
    p.put(vanes, CROW[1])
    p.put(vanes & (p.z < 1.5), CROW[3])
    p.put(p.ball((0, 0, 0.5), 0.9) & p.v.occ, SKULL_BONE[2])
    return head_centred(p.v, p.cv((0, 0, 21.5))[1])


def falling_bones(seed: int) -> VoxelVolume:
    """A tumbling clump of big bones, a thigh bone's knobs at each end, and a skull: the Ossuary's falling hazard."""
    p = Part(-11, 11, 0, 12, -11, 11)
    m = np.zeros(p.x.shape, bool)
    for a, b in (((-8.5, 2.2, -5), (8, 3.2, 5)), ((-7, 4.5, 6.5), (7.5, 2.5, -6)), ((-2, 6.5, -8.5), (1.5, 5.5, 8.5))):
        m |= p.rod(a, b, 1.3)
        dx, dz = b[0] - a[0], b[2] - a[2]
        n = math.hypot(dx, dz)
        nx, nz = -dz / n, dx / n
        for e in (a, b):
            m |= p.ball((e[0] + nx * 1.1, e[1], e[2] + nz * 1.1), 1.7) | p.ball((e[0] - nx * 1.1, e[1], e[2] - nz * 1.1), 1.7)
    p.put(m, SKULL_BONE[1])
    p.tone(m, SKULL_BONE, seed, bias=-0.1)
    sk = p.ball((2.0, 7.6, -1.0), (3.0, 2.9, 3.2))
    p.put(sk, SKULL_BONE[0])
    p.tone(sk, SKULL_BONE[:3], seed + 1, bias=-0.3)
    for ex in (0.5, 3.5):
        p.face(ex, 7.5, DARK)
    p.face(1.5, 5.5, DARK)
    p.face(2.5, 5.5, DARK)
    return p.v


def stage_prop_models() -> dict:
    models = {}

    def add(name, builder, motion="", shadow=True):
        models[name] = (builder, 1)
        if motion or not shadow:
            LOOKS[name] = (motion, shadow)

    for boss, name in ((False, "Chest_Elite"), (True, "Chest_Boss")):
        add(name, lambda b=boss: chest(801 + b, b, False))
        add(name + "_Open", lambda b=boss: chest(801 + b, b, True))
        PINNED.update({name, name + "_Open"})
    add("BoneArrow", bone_arrow, shadow=False)
    PINNED.add("BoneArrow")
    add("FallingBone", lambda: falling_bones(811))
    return models


MODELS.update(stage_prop_models())


# ---------------------------------------------------------------- the Graveyard keeper (0.0.8)
#
# A tall hooded keeper in a near-black violet habit behind a grave altar: its face lost in the hood but for two violet
# eyes, pale bony hands held out over the altar. The altar is a separate still model (so its candles lick with the
# flicker material): a stone table with a violet rune on its front, candles and a skull whose sockets glow violet.
# Violet is the palette's uncanny ramp (tools/pixelart/lib/palette.mjs VIOLET), the colour of curses.

KEEPER_ROBE = ramp("#5a4a6a", "#3e3250", "#2a2138", "#1a1424")
KEEPER_TRIM = ramp("#a774cf", "#7c48a6", "#59307e")
KEEPER_EYE = hexc("#c890f0")                                        # deep: the glow lifts it
KEEPER_HAND = ramp("#d8d0c4", "#aea494", "#80786a")


def keeper_robe(seed: int) -> VoxelVolume:
    """The keeper's habit: a tall bell of dark cloth to the ground, a violet-trimmed hem, a cord belt, a violet sigil."""
    p = Part(-11, 11, 0, 36, -10, 10)
    x, y, z = p.x, p.y, p.z
    k = y / 35
    rx = np.maximum((9.5 - 4.5 * k ** 1.1) * np.sqrt(np.clip(1 - np.clip(y - 29, 0, None) ** 2 / 49, 0, 1)), 0.01)
    ang = np.arctan2(z, x)
    m = ((x / rx) ** 2 + (z / (rx * 0.8)) ** 2 <= 1) & (y >= 0.6 * np.sin(ang * 6 + 0.7) + 0.4)
    p.put(m, KEEPER_ROBE[1])
    p.tone(m, KEEPER_ROBE, seed, bias=0.1)
    p.put(m & (np.sin(ang * 8) > 0.8) & (y < 28), KEEPER_ROBE[3])        # deep folds
    p.put(m & (y < 2.2), KEEPER_TRIM[2])                                  # the hem's violet trim
    p.put(m & (np.abs(x) < 0.6) & (z < 0) & (y < 20), KEEPER_ROBE[3])    # the front seam
    belt = ((x / (rx + 0.8)) ** 2 + (z / (rx * 0.8 + 0.8)) ** 2 <= 1) & (y >= 19) & (y <= 20.2)
    p.put(belt, BONE_DARK[2])
    p.put(p.rod((1.0, 19.5, -6.5), (1.6, 13, -7.0), 0.7), BONE_DARK[2])  # the cord's hanging end
    for (sx, sy) in ((0, 25), (-1, 24), (1, 24), (0, 23), (0, 26), (0, 22)):   # a violet sigil on the chest
        p.face(sx + 0.5, sy + 0.5, KEEPER_TRIM[1], True)
    p.sock("head", (0, 34.0, 0.0))
    p.sock("armL", (-6.0, 31.5, -0.5))
    p.sock("armR", (6.0, 31.5, -0.5))
    return p.v


def keeper_sleeve(seed: int, side: int) -> VoxelVolume:
    """A wide sleeve falling from the shoulder, a bony pale hand at its cuff (the rig holds it out over the altar)."""
    s = side
    p = Part(-6, 6, -17, 3, -7, 6)
    pts = [(0, 0, 0), (0.3 * s, -6, -0.4), (0.5 * s, -11.5, -1.0)]
    sl = p.chain(pts, 2.3, 3.4)
    p.put(sl, KEEPER_ROBE[1])
    p.tone(sl, KEEPER_ROBE, seed)
    p.put(sl & (p.y < -10.5), KEEPER_TRIM[2])                             # the cuff's trim
    hand = p.ball((0.5 * s, -13.4, -1.4), (1.3, 2.0, 1.3))
    p.put(hand, KEEPER_HAND[1])
    p.tone(hand, KEEPER_HAND, seed + 1)
    for fx in (-0.8, 0.0, 0.8):                                           # long fingers
        p.put(p.rod((0.5 * s + fx, -14.6, -1.4), (0.5 * s + fx * 1.3, -16.0, -1.6), 0.45), KEEPER_HAND[2])
    return p.v


def keeper_altar(seed: int) -> VoxelVolume:
    """A grave altar: a stone table on a plinth, a violet rune glowing on its front, candles at each end, a skull with
    violet sockets in the middle. The front faces the camera (+y on the canvas)."""
    v = VoxelVolume(30, 14, 30)
    v.box(0, 29, 0, 13, 0, 1, STONE[2])                                   # the plinth
    v.box(2, 27, 1, 12, 2, 9, STONE[1])                                   # the table's body
    v.box(0, 29, 0, 13, 10, 11, STONE[1])                                 # the top slab, overhanging
    paint(v, v.occ.copy(), STONE, seed, cell=2)
    speckle(v, MOSS, 0.08, seed + 1)
    rune = [(15, 7), (14, 6), (16, 6), (15, 5), (15, 4), (13, 5), (17, 5), (15, 3), (14, 8), (16, 8)]
    for (rx, rz) in rune:                                                 # carved into the front, glowing violet
        v.set(rx, 12, rz, KEEPER_TRIM[1], emissive=True)
    v.set(15, 12, 9, KEEPER_TRIM[0], emissive=True)
    for cx, h in ((3, 7), (6, 4), (24, 6), (27, 8)):                     # candles at each end
        v.box(cx, cx + 1, 5, 6, 12, 12 + h, WAX[0] if h % 2 else WAX[1])
        v.set(cx, 5, 13 + h, INK)
        flame(v, cx + 0.5 + 0.5, 5.5 + 0.5, 13 + h, 4, 1.1, seed + 10 + cx, tongues=0)
    v.cyl_z(15, 6, 3.6, 12, 12, WAX[2])                                   # wax pooled under the skull
    v.cyl_z(15, 6, 2.6, 13, 16, BONE[0])
    v.box(13.5, 16.5, 6, 8.5, 13, 13.6, BONE[1])                         # jaw
    for ex in (14, 16):                                                   # sockets on the front, glowing violet
        v.box(ex, ex, 8, 9, 15, 15, KEEPER_EYE, emissive=True)
    return v


def keeper_models() -> dict:
    LOOKS["Keeper_Altar"] = ("flicker", True)
    return {
        "Keeper_Robe": (lambda: keeper_robe(611), 1),
        "Keeper_Head": (lambda: cowl(612, KEEPER_ROBE, DARK, KEEPER_EYE, ((0, 9, 1.5), (0, 15.5, 3.5))), 1),
        "Keeper_ArmL": (lambda: keeper_sleeve(613, -1), 1),
        "Keeper_ArmR": (lambda: keeper_sleeve(614, 1), 1),
        "Keeper_Altar": (lambda: keeper_altar(615), 1),
    }


MODELS.update(keeper_models())


def keeper_rigs() -> dict:
    """The keeper stands still behind its altar: it sways and breathes, its head turns slowly, its hands hover over the
    altar as if weighing the deal. The game raises it out of the ground and sinks it back (the rig's lift)."""
    kr = "Keeper_Robe"
    return {"Keeper": {"height": 50, "parts": [
        rp("Robe", kr, -1, (0, 0, 0), [wave("Roll", 2, 0.25), wave("Squash", 0.02, 0.35), wave("Pitch", 2, 0.2, 0.3)]),
        rp("Head", "Keeper_Head", 0, sock(kr, "head"), [wave("Yaw", 12, 0.12), wave("Pitch", 4, 0.3, 0.2)]),
        rp("ArmL", "Keeper_ArmL", 0, sock(kr, "armL"), [held("Pitch", -48), held("Roll", -10), wave("Pitch", 5, 0.4)]),
        rp("ArmR", "Keeper_ArmR", 0, sock(kr, "armR"), [held("Pitch", -48), held("Roll", 10), wave("Pitch", 5, 0.4, 0.5)]),
    ]}}


RIGS.update(keeper_rigs())



# ---------------------------------------------------------------- heroes (0.0.9): one sculpted kit for all four
# The heroes share one body plan so they read as a set beside the sculpted monsters: a rounded torso on the hips, a
# skirt (robe, coat or tunic) hung from the waist, round tapering limbs, boots, a big head with a face the camera can
# read, and their own hat, hood and held thing on top. Hips are the body's joint; stand() puts the boots on the ground.
LEG = 12                                                             # hip to sole, in voxels

ACOLYTE_ROBE = ramp("#f4eedc", "#d8ceb2", "#aca084", "#766c58")      # undyed wool, sun-pale
ACOLYTE_STOLE = ramp("#d0545a", "#a43444", "#74222e")
HOLY = hexc("#e8b440")                                               # the censer's light; deep, the glow lifts it
SOOT = ramp("#a8889a", "#866074", "#624256", "#402a38")             # the Ashwitch's burnt cloth (0.1: plum, grey vanished on grey ground)
ASH_HAIR = ramp("#ece6e2", "#c8c0bc", "#9a9290")
PALE = ramp("#f4dccc", "#dcb4a0", "#a8806e", "#6e5048")


def kit_torso(p: Part, cloth, seed: int) -> np.ndarray:
    """The chest and shoulders over the hips (local y 0), the head's socket on top."""
    m = (p.ball((0, 6.2, 0.3), (5.4, 7.0, 4.0)) & (p.y >= -0.5)) | p.ball((0, 0.6, 0.3), (5.2, 3.0, 3.8))
    for sx in (-1, 1):
        m |= p.ball((sx * 4.6, 11.0, 0.3), (2.8, 2.4, 3.2))
    p.put(m, cloth[1])
    p.tone(m, cloth, seed)
    p.sock("head", (0, 13.0, 0.3))
    p.sock("armL", (-6.0, 11.2, 0.3))
    p.sock("armR", (6.0, 11.2, 0.3))
    p.sock("legL", (-2.6, -0.5, 0.3))
    p.sock("legR", (2.6, -0.5, 0.3))
    p.sock("back", (0, 12.0, 4.0))
    return m


def kit_skirt(p: Part, cloth, seed: int, bottom: float, flare: float, slit: bool = False) -> np.ndarray:
    """A skirt from the waist down to local y bottom, widening by flare, its hem waving; slit: a coat's front split."""
    x, y, z = p.x, p.y, p.z
    t = np.clip((1 - y) / (1 - bottom), 0, 1)
    r = 5.0 + flare * t ** 1.2
    ang = np.arctan2(z, x)
    m = ((x / r) ** 2 + ((z - 0.3) / (r * 0.82)) ** 2 <= 1) & (y <= 1.5) & (y >= bottom + 0.6 * np.sin(ang * 6 + seed))
    if slit:
        m &= ~((np.abs(x) < 0.9) & (z < 0) & (y < bottom * 0.45))
    p.put(m, cloth[1])
    p.tone(m, cloth, seed, bias=0.1)
    p.put(m & (np.sin(ang * 7 + 1) > 0.85) & (y < -1), cloth[3])        # folds
    return m


def kit_belt(p: Part, col, y0: float, buckle=None) -> None:
    rr = ((p.x / 5.7) ** 2 + ((p.z - 0.3) / 4.4) ** 2 <= 1) & (p.y >= y0) & (p.y <= y0 + 1.2)
    p.put(rr & ~p.ball((0, 6.2, 0.3), (4.6, 7.0, 3.2)), col)
    if buckle is not None:
        p.face(-0.5, y0 + 0.5, buckle)
        p.face(0.5, y0 + 0.5, buckle)


def kit_leg(seed: int, cloth, boot, bare: bool = False) -> VoxelVolume:
    """A leg from the hip, the sole at the bottom of the canvas, the toe forward (-z). bare: no trouser (under a robe)."""
    p = Part(-4, 4, -LEG, 2, -6, 4)
    if not bare:
        th = p.rod((0, 0.5, 0), (0, -LEG + 4, -0.2), 2.4, 2.1)
        p.put(th, cloth[1])
        p.tone(th, cloth, seed)
    else:
        th = p.rod((0, 0.5, 0), (0, -LEG + 4, -0.2), 1.6)
        p.put(th, boot[2])
    bt = p.rod((0, -LEG + 4.5, -0.2), (0, -LEG + 1.5, -0.2), 2.3) | p.boulder((0, -LEG + 1.2, -1.2), (2.3, 1.3, 3.3), 2.4)
    p.put(bt, boot[1])
    p.tone(bt, boot, seed + 1)
    p.put(bt & (p.y < -LEG + 0.8), boot[3])                             # the sole
    p.put(bt & (p.y > -LEG + 4.0) & (p.y < -LEG + 5.0), boot[0])        # the boot's turned top
    return p.v


def kit_arm(seed: int, side: int, cloth, cuff, hand, forward: bool = False, flare: float = 0.0) -> VoxelVolume:
    """A sleeve from the shoulder, a cuff, the hand. forward: the forearm held out in front (a staff, a censer).
    The hand's centre is the "grip" socket."""
    s = side
    p = Part(-6, 6, -15, 3, -11, 5)
    if forward:
        el, wr, hd = (0.6 * s, -5.4, 0.4), (0.9 * s, -7.6, -3.6), (1.0 * s, -8.4, -5.2)
    else:
        el, wr, hd = (0.6 * s, -5.4, 0.4), (0.8 * s, -9.6, -0.6), (0.9 * s, -11.1, -1.2)
    up = p.rod((0, 0.5, 0), el, 2.2, 2.0)
    fo = p.rod(el, wr, 2.0, 2.1 + flare)
    sl = up | fo
    p.put(sl, cloth[1])
    p.tone(sl, cloth, seed)
    near = p.ball(wr, 1.6 + flare * 0.6) & sl
    p.put(near, cuff[1])
    p.tone(near, cuff, seed + 1)
    h = p.ball(hd, 1.5)
    p.put(h, hand[1])
    p.tone(h, hand, seed + 2)
    p.sock("grip", hd)
    return p.v


def kit_head(seed: int, skin, eye, glow: bool = False) -> Part:
    """A round head on the neck (local y 0), the face to the front, two eyes; the caller dresses it."""
    p = Part(-11, 11, -2, 30, -11, 12)
    hd = p.ball((0, 5.6, -0.2), (4.8, 5.2, 4.6)) | p.rod((0, -0.5, 0.2), (0, 1.5, 0.2), 2.0)
    p.put(hd, skin[1])
    p.tone(hd, skin, seed, bias=-0.2)
    p.put(hd & (p.y < 2.2) & (p.z < -2.5), skin[2])                     # the chin's shade
    for ex in (-1.5, 1.5):
        for ey in (4.5, 5.5):
            p.face(ex, ey, eye, glow)
    p.face(-0.5 if seed % 2 else 0.5, 3.5, skin[2])                     # the nose's shadow
    return p


def kit_hood(p: Part, cloth, seed: int, point=None, trim=None) -> None:
    """A hood round the head, the face left open; point: (base, tip) of its point; trim: the rim's colour."""
    m = p.ball((0, 6.2, 0.4), (6.2, 6.8, 6.0))
    if point:
        m |= p.rod(point[0], point[1], 2.6, 0.8)
    m &= ~((p.z < -1.2) & (np.abs(p.x) < 3.8) & (p.y > 1.4) & (p.y < 9.2))
    m &= ~(p.ball((0, 5.6, -0.2), (4.8, 5.2, 4.6)) & (p.z < -1.2))     # never over the face
    m &= p.y > -0.5
    p.put(m, cloth[1])
    p.tone(m, cloth, seed, bias=-0.1)
    rim = m & (p.z < -2.0) & ~p.ball((0, 6.2, 0.6), (5.2, 5.8, 5.0))
    p.put(rim, trim if trim is not None else cloth[0])
    for ex in (-2.5, -1.5, -0.5, 0.5, 1.5, 2.5):                        # the hood's shade over the brow
        p.face(ex, 8.5, cloth[3])


def kit_cape(seed: int, cloth, length: float, width: float, lining=None) -> VoxelVolume:
    """A cloak down the back from the shoulders, flaring and ragged at the hem; lining: its inside's colour."""
    p = Part(-14, 14, -length - 3, 2, -4, 12)
    x, y, z = p.x, p.y, p.z
    t = np.clip(-y / length, 0, 1)
    zc = 0.6 + 2.8 * t + 0.03 * x ** 2
    bottom = length - 1.2 * np.abs(np.sin(x * 0.9 + seed)) - 0.8 * np.abs(np.sin(x * 2.1))
    m = (np.abs(x) <= width + 3.0 * t) & (np.abs(z - zc) <= 0.8) & (y <= 1) & (-y <= bottom)
    p.put(m, cloth[1])
    p.tone(m, cloth, seed)
    p.put(m & (np.abs(x) > width + 3.0 * t - 1.0), cloth[2])           # the edges fold back
    if lining is not None:
        p.put(m & (z < zc - 0.1), lining)
    collar = p.rod((-width + 0.5, 0.5, 0.2), (width - 0.5, 0.5, 0.2), 1.4) & (p.z > -1.0)
    p.put(collar, cloth[2])
    return p.v


# ---- the Acolyte: a pale-robed priest in a hood with a crimson stole, swinging a censer of holy light
def acolyte_body(seed: int) -> VoxelVolume:
    p = Part(-12, 12, -LEG, 16, -10, 10)
    kit_skirt(p, ACOLYTE_ROBE, seed, -LEG + 2.6, 3.4)
    kit_torso(p, ACOLYTE_ROBE, seed + 1)
    p.put(p.v.occ & (p.y < -LEG + 4.0) & (p.y > -LEG + 2.2), GILT[1])                 # the hem's gold band
    for sx in (-1, 1):                                                  # the stole, down each side of the chest
        st = p.blk(sx * 2.6 - 0.9, sx * 2.6 + 0.9, -LEG + 4.5, 12.5, -10, 0) & p.v.occ
        p.put(st & p.surface(), ACOLYTE_STOLE[1])
        p.tone(st & p.surface(), ACOLYTE_STOLE, seed + 2 + sx)
        p.put(st & p.surface() & (p.y < -LEG + 5.6), GILT[1])          # its gold fringe
    kit_belt(p, GILT[2], 1.0)
    for (sx, sy) in ((0, 8.5), (0, 7.5), (0, 6.5), (-1, 7.5), (1, 7.5)):   # a gold sun-cross on the breast
        p.face(sx + 0.5 if sx else 0.0, sy, GILT[0])
    return p.v


def acolyte_head(seed: int) -> VoxelVolume:
    p = kit_head(seed, SKIN, INK)
    hair = p.ball((0, 6.4, 0.4), (5.0, 5.0, 4.8)) & (p.y > 6.6) & ~p.ball((0, 5.6, -0.2), (4.8, 5.2, 4.6))
    p.put(hair, BOOTS[1])
    kit_hood(p, ACOLYTE_ROBE, seed + 1, point=((0, 10.0, 3.5), (0, 6.0, 8.0)), trim=GILT[1])
    return p.v


def acolyte_censer(seed: int) -> VoxelVolume:
    """A gilt censer on a short chain, holy light through its pierced lid."""
    p = Part(-5, 5, -13, 1, -5, 5)
    for k in range(4):
        y1 = -1.2 * k
        link = p.blk(-1, 1, y1 - 1.2, y1, -0.5, 0.5) if k % 2 else p.blk(-0.5, 0.5, y1 - 1.2, y1, -1, 1)
        p.put(link, IRON[1 + k % 2])
    body = (p.ball((0, -6.8, 0), (2.8, 2.2, 2.8)) & (p.y >= -7.2)) | p.ball((0, -4.6, 0), 0.9) \
        | (p.ball((0, -8.4, 0), (3.2, 2.6, 3.2)) & (p.y < -7.2)) | p.ball((0, -11.2, 0), (1.6, 0.8, 1.6))
    p.put(body, GILT[1])
    p.tone(body, GILT, seed)
    ang = np.arctan2(p.z, p.x)
    holes = body & p.surface() & (np.round(ang * 6 / math.pi) % 2 == 0) & (p.y > -7.2) & (p.y < -5.6)
    p.put(holes, HOLY, True)
    p.put(body & (np.abs(p.y + 7.4) < 0.5), HOLY, True)                # the seam between lid and bowl
    return p.v


# ---- the Ashwitch: soot-grey robe and cloak lined in ember, a singed pointed hat, a smouldering staff
def ashwitch_body(seed: int) -> VoxelVolume:
    p = Part(-12, 12, -LEG, 16, -10, 10)
    sk = kit_skirt(p, SOOT, seed, -LEG + 2.2, 3.0)
    kit_torso(p, SOOT, seed + 1)
    rng = noise(p.v.occ.shape, seed + 2, 1)
    hem = sk & p.surface() & (p.y < -LEG + 3.6)
    p.put(hem, CHAR[2])
    p.put(hem & (p.y < -LEG + 2.6) & (rng < 0.8), EMBER[2], True)      # the singed hem still smoulders: one clean band
    kit_belt(p, BOOTS[2], 1.0, EMBER[1])
    lace = p.blk(-0.6, 0.6, 2.5, 11.0, -10, 0) & p.surface()
    p.put(lace, CHAR[2])                                                # the bodice's lacing
    return p.v


def ashwitch_head(seed: int) -> VoxelVolume:
    p = kit_head(seed, PALE, EYE_EMBER, glow=True)
    face = p.ball((0, 5.6, -0.2), (4.8, 5.2, 4.6))
    hair = (p.ball((0, 6.0, 0.8), (5.6, 6.0, 5.4)) | p.boulder((0, 1.0, 2.6), (5.4, 6.0, 2.8), 2.2)) & ~(face & (p.z < -1.0))
    hair &= ~((p.z < -2.0) & (np.abs(p.x) < 3.6) & (p.y < 8.6))
    p.put(hair, ASH_HAIR[1])
    p.tone(hair, ASH_HAIR, seed + 1)
    y, r = p.y, np.hypot(p.x, p.z - 0.6)
    ang = np.arctan2(p.z - 0.6, p.x)
    edge = 9.0 + 0.7 * np.sin(ang * 5 + seed) + 0.5 * np.sin(ang * 11)
    brim = (r <= edge) & (y >= 8.6) & (y <= 9.8 + 0.6 * np.clip(r - 6, 0, None) / 3)
    p.put(brim, SOOT[2])
    p.tone(brim, SOOT, seed + 2, bias=0.1)
    singe = brim & (r > edge - 1.3)
    p.put(singe, CHAR[3])
    p.put(singe & (r > edge - 0.6) & (noise(brim.shape, seed + 3, 1) < 0.75), EMBER[2], True)   # 0.1: a clean edge, not speckle
    tip = [(0, 9.5, 0.6), (0, 15, 1.4), (0.4, 20, 2.8), (1.6, 24, 5.4), (3.0, 25.4, 8.0)]
    cone = p.chain(tip, 5.2, 0.7)
    p.put(cone, SOOT[1])
    p.tone(cone, SOOT, seed + 4)
    band = cone & (y > 10.0) & (y < 11.6)
    p.put(band, EMBER[3])
    cracks(p, seed + 5, 2, [EMBER[2]], steps=3, step=1.8)
    return p.v


def ashwitch_staff(seed: int) -> VoxelVolume:
    """A crooked charred branch with a coal caught in its fork, burning."""
    p = Part(-6, 6, -13, 30, -6, 6)
    pts = [(0, -12.5, 0), (0.4, -4, 0.2), (-0.3, 4, -0.2), (0.4, 11, 0.2), (-0.3, 15.5, 0)]
    sh = p.chain(pts, 1.3, 0.9)
    p.put(sh, WOOD[1])
    p.tone(sh, WOOD, seed)
    p.put(sh & (p.y > 10), CHAR_EMBER[1])                              # burnt black towards the top
    for sx in (-1, 1):
        p.put(p.chain([(-0.3, 15, 0), (sx * 2.4, 17.5, 0.3), (sx * 2.2, 20.5, 0)], 0.9, 0.5), CHAR_EMBER[2])
    coal = p.ball((0, 18.0, 0), 1.9)
    p.put(coal, EMBER[1], True)
    p.put(coal & (noise(coal.shape, seed + 1, 1) < 0.35), EMBER[2], True)
    p.flame((0, 19.2, 0), 7, 1.7, seed + 2, 1)
    cracks(p, seed + 3, 3, [EMBER[2]], steps=3, step=1.6)
    return p.v


# ---- the Hunter: a red hood and cloak, a tunic under a tan vest, a staff with a blue crystal (the arc bolts)
def hunter_body(seed: int) -> VoxelVolume:
    p = Part(-12, 12, -LEG, 16, -10, 10)
    kit_skirt(p, SLEEVE, seed, -4.5, 1.6)
    kit_torso(p, SLEEVE, seed + 1)
    vest = p.v.occ & p.surface() & (np.abs(p.x) < 2.2) & (p.y > 2.0) & (p.y < 10.6) & (p.z < 0)
    p.put(vest, VEST[2])
    p.tone(vest, VEST[1:], seed + 2)
    mantle = p.ball((0, 11.6, 0.3), (6.6, 2.4, 5.0)) & (p.y > 10.4)
    p.put(mantle, HOOD[2])
    p.tone(mantle, HOOD[1:], seed + 3)
    kit_belt(p, BOOTS[2], 1.0, GOLD)
    p.face(-0.5, 8.5, GLOW_GOLD, True)                                  # the amulet
    p.face(0.5, 8.5, GLOW_GOLD, True)
    return p.v


def hunter_head(seed: int) -> VoxelVolume:
    p = kit_head(seed, SKIN, INK)
    fringe = p.ball((0, 6.6, -0.2), (5.0, 4.6, 4.8)) & (p.y > 7.6) & ~p.ball((0, 5.6, -0.2), (4.8, 5.2, 4.6))
    p.put(fringe, BOOTS[1])
    kit_hood(p, HOOD, seed + 1, point=((0, 9.0, 4.0), (0, 3.0, 9.5)))
    return p.v


def hunter_staff(seed: int) -> VoxelVolume:
    """A wooden staff, a gilt claw at its head holding a glowing blue crystal: the arc bolts come from it."""
    p = Part(-5, 5, -13, 28, -5, 5)
    sh = p.chain([(0, -12.5, 0), (0.3, 0, 0.1), (0, 15.5, 0)], 1.0, 0.9)
    p.put(sh, BOOTS[1])
    p.tone(sh, BOOTS, seed)
    p.put(p.rod((0, 15.2, 0), (0, 16.4, 0), 1.6), GILT[1])
    for a in range(3):
        ang = a / 3 * math.tau
        dx, dz = math.cos(ang) * 1.8, math.sin(ang) * 1.8
        p.put(p.chain([(0, 16, 0), (dx, 17.5, dz), (dx * 0.7, 20.5, dz * 0.7)], 0.6), GILT[2])
    ice_crystal(p.v, p.cv((0, 16.4, 0)), p.cv((0, 26.5, 0)), 2.8, True, lit=True)
    return p.v


# ---- the Gravedigger: a hunched keeper in a long moss-grey coat and a wide black hat, a grey beard, a lantern at the
# hip and a spade in hand. Heavier than the Hunter: a longer coat, a slower stride, a stoop.
def gd_body(seed: int) -> VoxelVolume:
    p = Part(-12, 12, -LEG, 16, -10, 10)
    kit_skirt(p, COAT, seed, -LEG + 4.5, 2.6, slit=True)
    kit_torso(p, COAT, seed + 1)
    cape = p.ball((0, 10.4, 0.3), (7.0, 3.4, 5.4)) & (p.y > 8.8)
    p.put(cape, COAT[2])
    p.tone(cape, COAT[1:], seed + 2)
    p.put(p.v.occ & p.surface() & (np.abs(p.x) < 0.6) & (p.z < 0) & (p.y < 9), COAT[3])   # the front seam
    for by in (2.5, 5.0, 7.5):
        p.face(-1.5, by, BRASS)                                         # buttons
    kit_belt(p, GLOVE[1], 0.5)
    p.sock("lantern", (-5.4, 0.8, -1.6))
    return p.v


def gd_head(seed: int) -> VoxelVolume:
    p = kit_head(seed, GD_SKIN, INK)
    p.put(p.ball((0, 4.1, -4.8), (1.1, 1.2, 1.1)), GD_SKIN[1])          # a big nose
    beard = (p.ball((0, 1.6, -2.4), (4.4, 3.8, 2.8)) | p.chain([(0, 0.5, -3.6), (0, -3.0, -4.4), (0, -5.0, -4.0)], 2.6, 1.0)) & (p.y < 3.6)
    beard &= p.z < 1.5
    p.put(beard, BEARD[1])
    p.tone(beard, BEARD, seed + 1)
    p.put(p.chain([(-2.8, 2.6, -4.6), (0, 3.4, -5.2), (2.8, 2.6, -4.6)], 0.8), BEARD[0])   # the moustache
    y, r = p.y, np.hypot(p.x, p.z + 0.2)
    brim = (r <= 8.6) & (y >= 8.4 + 0.12 * np.clip(r - 5, 0, None)) & (y <= 9.4 + 0.12 * np.clip(r - 5, 0, None))
    p.put(brim, GD_HAT[1])
    p.tone(brim, GD_HAT, seed + 2)
    p.put(brim & (r > 7.6), GD_HAT[3])                                  # the brim's dark rim
    crown = p.boulder((0, 12.0, -0.2), (5.0, 3.8, 4.8), 3.0) & (y > 8.4)
    p.put(crown, GD_HAT[1])
    p.tone(crown, GD_HAT, seed + 3)
    p.put(crown & (y < 10.2), GLOVE[2])                                 # the hat band
    p.cut(p.ball((0, 16.2, -0.2), (2.4, 1.0, 3.6)))                     # the crown's dent
    for ex in (-2.5, -1.5, -0.5, 0.5, 1.5, 2.5):                        # the brim's shadow on the brow
        p.face(ex, 7.5, GD_SKIN[3])
    return p.v


def gd_lantern(seed: int) -> VoxelVolume:
    """A small iron lantern hooked to the belt, an amber light in it."""
    p = Part(-4, 4, -9, 1, -4, 4)
    p.put(p.rod((0, 0.5, 0), (0, -1.8, 0), 0.6), IRON[2])
    p.put(p.ball((0, -2.6, 0), (2.2, 1.0, 2.2)), IRON[2])
    core = p.ball((0, -5.0, 0), (2.0, 2.2, 2.0))
    p.put(core, LANTERN, True)
    for cx in (-2.0, 2.0):
        for cz in (-2.0, 2.0):
            p.put(p.rod((cx, -3.0, cz), (cx, -7.0, cz), 0.5), IRON[2])
    p.put(p.ball((0, -7.4, 0), (2.2, 0.8, 2.2)), IRON[2])
    return p.v


def gd_spade(seed: int) -> VoxelVolume:
    """A long-handled grave spade: a wooden shaft and T-grip, an iron blade, its edge bright."""
    p = Part(-5, 5, -15, 23, -3, 3)
    sh = p.rod((0, -7, 0), (0, 20, 0), 0.9)
    p.put(sh, WOOD[1])
    p.tone(sh, WOOD, seed)
    p.put(p.rod((-2.4, 20.6, 0), (2.4, 20.6, 0), 0.9), WOOD[2])
    blade = p.boulder((0, -10.5, 0), (3.0, 4.0, 0.7), 2.6) & (p.y < -7.0)
    p.put(blade, IRON[1])
    p.tone(blade, IRON, seed + 1)
    p.put(blade & (p.y < -13.6), IRON[0])
    return p.v


def hero_kit_models() -> dict:
    return {
        "Acolyte_Body": (lambda: acolyte_body(901), 1),
        "Acolyte_Head": (lambda: acolyte_head(902), 1),
        "Acolyte_ArmL": (lambda: kit_arm(903, -1, ACOLYTE_ROBE, GILT, SKIN, forward=True, flare=1.2), 1),
        "Acolyte_ArmR": (lambda: kit_arm(904, 1, ACOLYTE_ROBE, GILT, SKIN, flare=1.2), 1),
        "Acolyte_Leg": (lambda: kit_leg(905, ACOLYTE_ROBE, BOOTS, bare=True), 1),
        "Acolyte_Censer": (lambda: acolyte_censer(906), 1),
        "Ashwitch_Body": (lambda: ashwitch_body(911), 1),
        "Ashwitch_Head": (lambda: ashwitch_head(912), 1),
        "Ashwitch_ArmL": (lambda: kit_arm(913, -1, SOOT, CHAR, PALE, flare=1.0), 1),
        "Ashwitch_ArmR": (lambda: kit_arm(914, 1, SOOT, CHAR, PALE, forward=True, flare=1.0), 1),
        "Ashwitch_Leg": (lambda: kit_leg(915, SOOT, HAT, bare=True), 1),
        "Ashwitch_Cloak": (lambda: kit_cape(916, SOOT, 22, 6.0, lining=EMBER[3]), 1),
        "Ashwitch_Staff": (lambda: ashwitch_staff(917), 1),
        "Hero_Body": (lambda: hunter_body(301), 1),
        "Hero_Head": (lambda: hunter_head(302), 1),
        "Hero_ArmL": (lambda: kit_arm(303, -1, SLEEVE, BOOTS, SKIN), 1),
        "Hero_ArmR": (lambda: kit_arm(307, 1, SLEEVE, BOOTS, SKIN, forward=True), 1),
        "Hero_Leg": (lambda: kit_leg(304, LEGS, BOOTS), 1),
        "Hero_Cape": (lambda: kit_cape(305, CLOAK, 17, 5.5), 1),
        "Hero_Staff": (lambda: hunter_staff(306), 1),
        "GD_Body": (lambda: gd_body(311), 1),
        "GD_Head": (lambda: gd_head(312), 1),
        "GD_ArmL": (lambda: kit_arm(313, -1, COAT, COAT[1:], GLOVE), 1),
        "GD_ArmR": (lambda: kit_arm(317, 1, COAT, COAT[1:], GLOVE, forward=True), 1),
        "GD_Leg": (lambda: kit_leg(314, HAT, GLOVE), 1),
        "GD_Lantern": (lambda: gd_lantern(315), 1),
        "GD_Spade": (lambda: gd_spade(316), 1),
    }


MODELS.update(hero_kit_models())


def hero_walk(body: str, leg: str, stride: float, swing: float, lean: float, stoop: float = 0.0) -> list[dict]:
    """The body and legs every hero shares: the body bobs and rolls with the stride and leans into it; the legs swing
    in opposite phase. stoop: a lean kept standing too."""
    return [
        rp("Body", body, -1, (0, stand(leg, body), 0), [
            wave("Lift", 0.9, stride, 0.0, "Moving", rectify=True), held("Pitch", lean, "Moving"), held("Pitch", stoop, "Idle"),
            wave("Roll", 2.0, stride, 0.0, "Moving"), wave("Squash", 0.025, 0.5, 0.0, "Idle")]),
        rp("LegL", leg, 0, sock(body, "legL"), [wave("Pitch", swing, stride, 0.0, "Moving")]),
        rp("LegR", leg, 0, sock(body, "legR"), [wave("Pitch", swing, stride, 0.5, "Moving")]),
    ]


def hero_kit_rigs() -> dict:
    R = {}
    # The Acolyte walks evenly, the censer held out in front of her swinging on its chain; at rest she bows her head.
    ab, aa = "Acolyte_Body", "Acolyte_ArmL"
    R["Acolyte"] = {"height": 38, "parts": hero_walk(ab, "Acolyte_Leg", STRIDE, 26, -5) + [
        rp("Head", "Acolyte_Head", 0, sock(ab, "head"), [
            wave("Yaw", 8, 0.18, 0.0, "Idle"), wave("Pitch", 4, 0.3, 0.0, "Idle"), wave("Pitch", 3, STRIDE * 2, 0.25, "Moving")]),
        rp("ArmL", aa, 0, sock(ab, "armL"), [held("Roll", -6), wave("Pitch", 6, STRIDE, 0.5, "Moving"), wave("Pitch", 3, 0.5)]),
        rp("ArmR", "Acolyte_ArmR", 0, sock(ab, "armR"), [
            held("Roll", 6), wave("Pitch", 26, STRIDE, 0.0, "Moving"), wave("Pitch", 3, 0.5, 0.5, "Idle")]),
        rp("Censer", "Acolyte_Censer", 4, sock(aa, "grip"), [wave("Pitch", 26, 0.75), wave("Roll", 8, 0.4)]),
    ]}
    # The Ashwitch strides with her staff held out, her cloak blowing back; standing, it stirs as if over a fire.
    wb, wa = "Ashwitch_Body", "Ashwitch_ArmR"
    R["Ashwitch"] = {"height": 51, "parts": hero_walk(wb, "Ashwitch_Leg", STRIDE, 26, -6) + [
        rp("Cloak", "Ashwitch_Cloak", 0, sock(wb, "back"), [
            held("Pitch", -22, "Moving"), wave("Pitch", 6, 3.0, 0.0, "Moving"), wave("Pitch", 3, 0.6, 0.0, "Idle")]),
        rp("Head", "Ashwitch_Head", 0, sock(wb, "head"), [
            wave("Yaw", 10, 0.2, 0.0, "Idle"), wave("Roll", 3, 0.25, 0.3, "Idle"), wave("Pitch", 3, STRIDE * 2, 0.25, "Moving")]),
        rp("ArmL", "Ashwitch_ArmL", 0, sock(wb, "armL"), [
            held("Roll", -6), wave("Pitch", 28, STRIDE, 0.5, "Moving"), wave("Pitch", 3, 0.5, 0.0, "Idle")]),
        rp("ArmR", wa, 0, sock(wb, "armR"), [held("Roll", 12), wave("Pitch", 8, STRIDE, 0.0, "Moving"), wave("Pitch", 3, 0.5, 0.5)]),
        rp("Staff", "Ashwitch_Staff", 6, sock(wa, "grip"), [held("Pitch", -8), held("Roll", -14), wave("Roll", 2, 0.4)]),
    ]}
    # The Hunter runs light, leaning in, the staff held out in front and the cloak blowing back; standing, the Hunter
    # breathes and looks about.
    hb, ha = "Hero_Body", "Hero_ArmR"
    R["Hero"] = {"height": 38, "parts": hero_walk(hb, "Hero_Leg", STRIDE, 32, -7) + [
        rp("Cape", "Hero_Cape", 0, sock(hb, "back"), [
            held("Pitch", -22, "Moving"), wave("Pitch", 6, 3.0, 0.0, "Moving"), wave("Pitch", 2, 0.5, 0.0, "Idle")]),
        rp("Head", "Hero_Head", 0, sock(hb, "head"), [wave("Yaw", 8, 0.2, 0.0, "Idle"), wave("Pitch", 3, STRIDE * 2, 0.25, "Moving")]),
        rp("ArmL", "Hero_ArmL", 0, sock(hb, "armL"), [
            held("Roll", -6), wave("Pitch", 30, STRIDE, 0.5, "Moving"), wave("Pitch", 3, 0.5, 0.0, "Idle")]),
        rp("ArmR", ha, 0, sock(hb, "armR"), [held("Roll", 10), wave("Pitch", 8, STRIDE, 0.0, "Moving"), wave("Pitch", 3, 0.5, 0.5, "Idle")]),
        rp("Staff", "Hero_Staff", 6, sock(ha, "grip"), [held("Pitch", -6), held("Roll", -12)]),
    ]}
    # The Gravedigger: a heavier, slower stride (0.9x) and a stoop, the lantern swinging at the hip, the spade carried
    # in the right hand blade down.
    gb, ga = "GD_Body", "GD_ArmR"
    R["Gravedigger"] = {"height": 41, "parts": hero_walk(gb, "GD_Leg", STRIDE * 0.9, 28, -10, -4) + [
        rp("Lantern", "GD_Lantern", 0, sock(gb, "lantern"), [
            wave("Pitch", 16, STRIDE * 0.9, 0.25, "Moving"), wave("Roll", 6, STRIDE * 0.9, 0.0, "Moving"), wave("Pitch", 3, 0.4, 0.0, "Idle")]),
        rp("Head", "GD_Head", 0, sock(gb, "head"), [wave("Yaw", 10, 0.15, 0.0, "Idle"), wave("Pitch", 3, STRIDE * 1.8, 0.25, "Moving")]),
        rp("ArmL", "GD_ArmL", 0, sock(gb, "armL"), [
            held("Roll", -6), wave("Pitch", 26, STRIDE * 0.9, 0.5, "Moving"), wave("Pitch", 3, 0.4, 0.0, "Idle")]),
        rp("ArmR", ga, 0, sock(gb, "armR"), [held("Roll", 10), wave("Pitch", 8, STRIDE * 0.9, 0.0, "Moving"), wave("Pitch", 2, 0.4, 0.5, "Idle")]),
        rp("Spade", "GD_Spade", 6, sock(ga, "grip"), [held("Pitch", -10), held("Roll", -10)]),
    ]}
    return R


RIGS.update(hero_kit_rigs())


# ---------------------------------------------------------------- 0.0.10: the Sexton, breakable lanterns and their drops
# The Sexton comes for a hero who stays too long in the night: a tall gaunt bell-ringer in the heroes' kit, a long black
# coat with a white band at the throat, a stovepipe hat, a hand bell raised in the right hand and a lantern in the left.
SEXTON_COAT = ramp("#4c4856", "#302c38", "#201d26", "#131118")
SEXTON_SKIN = ramp("#d8d4cc", "#aea8a0", "#827c76", "#58524e")       # grey and bloodless
SEXTON_EYE = hexc("#c8dcf0")                                         # pale cold light in the sockets; deep, the glow lifts it
BELL_BRASS = ramp("#f0d080", "#c89a40", "#8a6420", "#54380e")


def sexton_body(seed: int) -> VoxelVolume:
    p = Part(-12, 12, -LEG, 16, -10, 10)
    kit_skirt(p, SEXTON_COAT, seed, -LEG + 1.4, 2.2, slit=True)
    kit_torso(p, SEXTON_COAT, seed + 1)
    p.put(p.v.occ & p.surface() & (np.abs(p.x) < 0.6) & (p.z < 0) & (p.y < 11), SEXTON_COAT[3])   # the front seam
    for by in (1.5, 3.5, 5.5, 7.5, 9.5):
        p.face(-1.5, by, BONE_DARK[1])                                  # a column of bone buttons
    collar = p.ball((0, 12.2, 0.3), (3.6, 1.2, 3.0)) & ~p.ball((0, 12.2, 0.3), (2.0, 1.6, 1.8))
    p.put(collar, WAX[0])                                               # the white band at the throat
    kit_belt(p, BOOTS[3], 0.5)
    p.put(p.chain([(2.4, 0.5, -3.6), (2.8, -3.5, -4.0), (2.4, -6.0, -3.8)], 0.5), BONE_DARK[2])   # the bell rope's loop
    return p.v


def sexton_head(seed: int) -> VoxelVolume:
    p = kit_head(seed, SEXTON_SKIN, SEXTON_EYE, glow=True)
    face = p.ball((0, 5.6, -0.2), (4.8, 5.2, 4.6))
    for sx in (-1, 1):                                                  # hollow cheeks
        p.put(face & p.surface() & (np.abs(p.x - sx * 3.2) < 1.0) & (p.y > 2.4) & (p.y < 4.2) & (p.z < -1.0), SEXTON_SKIN[2])
    for ex in (-1.5, 1.5):                                              # sunken sockets round the eyes
        p.face(ex, 6.5, SEXTON_SKIN[3])
    y, r = p.y, np.hypot(p.x, p.z + 0.2)
    brim = (r <= 6.8) & (y >= 8.6) & (y <= 9.4)
    p.put(brim, HAT[1])
    p.tone(brim, HAT, seed + 2)
    crown = (r <= 4.6 - 0.04 * np.clip(y - 9.4, 0, None)) & (y > 9.4) & (y <= 18.5)
    p.put(crown, HAT[1])
    p.tone(crown, HAT, seed + 3)
    p.put(crown & (y < 11.2), SEXTON_COAT[0])                           # a faded band
    for ex in (-2.5, -1.5, -0.5, 0.5, 1.5, 2.5):                        # the brim's shadow on the brow
        p.face(ex, 7.5, SEXTON_SKIN[3])
    return p.v


def sexton_bell(seed: int) -> VoxelVolume:
    """A brass hand bell held by its wooden handle (the joint), the mouth down, an iron clapper hanging in it."""
    p = Part(-6, 6, -12, 4, -6, 6)
    handle = p.rod((0, 3.0, 0), (0, -1.6, 0), 0.9)
    p.put(handle, WOOD[1])
    p.tone(handle, WOOD, seed)
    y = p.y
    t = np.clip((-2.0 - y) / 7.0, 0, 1)
    r = 1.4 + 3.4 * t ** 1.4
    shell = (np.hypot(p.x, p.z) <= r) & (y <= -2.0) & (y >= -9.0)
    shell &= ~((np.hypot(p.x, p.z) <= r - 1.1) & (y < -3.2))            # hollow under the crown
    p.put(shell, BELL_BRASS[1])
    p.tone(shell, BELL_BRASS, seed + 1)
    p.put(shell & (y < -8.2), BELL_BRASS[0])                            # the worn bright lip
    p.put(p.ball((0, -9.4, 0), 0.9) | p.rod((0, -3.0, 0), (0, -9.0, 0), 0.4), IRON[2])
    return p.v


def sexton_models() -> dict:
    return {
        "Sexton_Body": (lambda: sexton_body(941), 1),
        "Sexton_Head": (lambda: sexton_head(942), 1),
        "Sexton_ArmL": (lambda: kit_arm(943, -1, SEXTON_COAT, SEXTON_COAT[1:], SEXTON_SKIN), 1),
        "Sexton_ArmR": (lambda: kit_arm(944, 1, SEXTON_COAT, SEXTON_COAT[1:], SEXTON_SKIN, forward=True), 1),
        "Sexton_Leg": (lambda: kit_leg(945, SEXTON_COAT, HAT), 1),
        "Sexton_Bell": (lambda: sexton_bell(946), 1),
    }


MODELS.update(sexton_models())


def sexton_rigs() -> dict:
    """The Sexton stalks: a slow, long stride (0.7x the hero's), stooped, its head still and fixed on the hero, the bell
    raised before it and rung in a steady swing, the lantern swaying at its side."""
    sb, sl, sr = "Sexton_Body", "Sexton_ArmL", "Sexton_ArmR"
    return {"Sexton": {"height": 48, "parts": hero_walk(sb, "Sexton_Leg", STRIDE * 0.7, 22, -6, -6) + [
        rp("Head", "Sexton_Head", 0, sock(sb, "head"), [wave("Roll", 4, STRIDE * 0.7, 0.25), wave("Pitch", 2, STRIDE * 1.4, 0.25)]),
        rp("ArmL", sl, 0, sock(sb, "armL"), [held("Roll", -8), wave("Pitch", 10, STRIDE * 0.7, 0.5)]),
        rp("ArmR", sr, 0, sock(sb, "armR"), [held("Roll", 12), held("Pitch", -30), wave("Pitch", 8, 1.3)]),
        rp("Bell", "Sexton_Bell", 4, sock(sr, "grip"), [held("Pitch", 20), wave("Pitch", 34, 1.3, 0.1), wave("Roll", 6, 0.65)]),
        rp("Lantern", "GD_Lantern", 3, sock(sl, "grip"), [wave("Pitch", 18, STRIDE * 0.7, 0.25), wave("Roll", 8, STRIDE * 0.7)]),
    ]}}


RIGS.update(sexton_rigs())


def lantern_rigs() -> dict:
    """The breakable lanterns (GDD: Planned pickups): the stages' own lamp post, brazier and torch, standing still as a
    one-part rig so the horde's renderer draws them and every weapon can break them."""
    rigs = {}
    for style in ("LampPost", "Brazier", "Torch"):
        zs = np.nonzero(built(style).occ)[0]
        rigs["Lantern_" + style] = {"height": int(zs.max() + 1), "parts": [part("Body", style, -1, (0, 0, 0))]}
    return rigs


RIGS.update(lantern_rigs())


def roast(seed: int) -> VoxelVolume:
    """Floor food: a roast haunch, red-glazed and glowing on top (0.1 readability: brown read as the dirt), a bone
    handle sticking out."""
    p = Part(-7, 7, 0, 9, -5, 5)
    meat = p.boulder((-1.0, 3.6, 0), (4.6, 3.4, 3.8), 2.4)
    p.put(meat, ROAST[1])
    p.tone(meat, ROAST, seed)
    p.put(meat & (p.y > 5.4), ROAST_GLAZE, True)                        # the glazed top, glowing
    p.put(meat & p.surface() & (noise(meat.shape, seed + 1, 1) < 0.12), ROAST[3])   # char flecks
    bone = p.rod((3.0, 3.6, 0), (6.4, 4.6, 0), 0.9) | p.ball((6.4, 4.8, 0.7), 1.1) | p.ball((6.4, 4.8, -0.7), 1.1)
    p.put(bone, BONE[0])
    return p.v


def coins(seed: int) -> VoxelVolume:
    """Gold from a lantern: a little stack of coins and one leaning on it, their tops glowing (0.1 readability)."""
    v = VoxelVolume(10, 10, 6)
    for i, (cx, cy) in enumerate(((4.5, 4.5), (4.8, 4.4), (4.4, 4.7))):
        v.cyl_z(cx, cy, 3.2, i, i, GILT[0] if i % 2 else GILT[1])
    v.cyl_z(4.6, 4.6, 2.2, 3, 3, GILT[0])
    v.box(7, 8, 2, 7, 1, 4, GILT[1])                                    # one on edge against the stack
    paint(v, v.occ.copy(), GILT, seed)
    top = v.occ & ~np.concatenate([v.occ[1:], np.zeros_like(v.occ[:1])], axis=0)
    v.rgb[top] = np.array(GLOW_GOLD, dtype=np.uint8)
    v.emi |= top
    return v


def vacuum(seed: int) -> VoxelVolume:
    """The Vacuum: a violet lodestone horseshoe (0.1 readability: iron read as stone), its crown and tips glowing, that
    pulls every gem on the map in."""
    p = Part(-7, 7, 0, 13, -3, 3)
    ang = np.arctan2(p.y - 7.0, p.x)
    rr = np.hypot(p.x, p.y - 7.0)
    arc = (rr >= 3.2) & (rr <= 5.6) & (p.y >= 7.0) & (np.abs(p.z) <= 1.6)
    legs = (np.abs(np.abs(p.x) - 4.4) <= 1.2) & (p.y >= 1.0) & (p.y < 7.0) & (np.abs(p.z) <= 1.6)
    body = arc | legs
    p.put(body, VACUUM_VIOLET[1])
    p.tone(body, VACUUM_VIOLET, seed)
    p.put(arc & (p.y >= 11.6), VACUUM_GLOW, True)                       # the glowing crown
    p.put(body & (p.y < 3.0), SPIRIT_TEAL, True)                        # the glowing poles
    return p.v


ROAST = ramp("#f08a5a", "#d0583a", "#9a3a26", "#5e2218")   # 0.1: redder and brighter
ROAST_GLAZE = hexc("#c84a2a")                                # glows: deeper, the glow lifts it


VACUUM_VIOLET = ramp("#b48cf0", "#8c62d4", "#6642aa", "#44287a")
VACUUM_GLOW = hexc("#8a52d8")


def drop_models() -> dict:
    return {
        "Pickup_Roast": (lambda: roast(951), 1),
        "Pickup_Coins": (lambda: coins(952), 1),
        "Pickup_Vacuum": (lambda: vacuum(953), 1),
    }


MODELS.update(drop_models())


# ---------------------------------------------------------------- the lobby's themed gates (0.1), 2 art px per voxel
#
# One gate per stage, each dressed as its map: the graveyard's mossy cemetery gate, the Drowned Chapel's flooded arch
# under a bell-cote, Ossuary Hills' arch of ribs on piers of skulls, Ashen Abbey's scorched arch with ember cracks and
# braziers, Frostfell Barrows' snowbound dolmen with icicles and glowing runes. Each is built round the stage gate's
# opening (gate_frame), cleared at the end so the portal veil always fits, on a wider canvas exported uncropped (PINNED)
# so the opening stays at the model's centre in Unity, where the veil and the doorstep ring are placed.

GATE_W, GATE_L, GATE_H = 42, 10, 50          # gate_frame's size
GATE_CANVAS = (62, 26, 64)                   # W, L, H: room round the frame for each gate's dressing
GATE_OX = (GATE_CANVAS[0] - GATE_W) // 2     # where the frame sits in the canvas (centred in width and depth)
GATE_OY = (GATE_CANVAS[1] - GATE_L) // 2


def paste(dst: VoxelVolume, src: VoxelVolume, ox: int, oy: int, oz: int = 0) -> None:
    """Copies src's voxels (colour, glow, flicker) into dst with src's origin at (ox, oy, oz); what falls outside is dropped."""
    zs, ys, xs = np.nonzero(src.occ)
    X, Y, Z = xs + ox, ys + oy, zs + oz
    ok = (X >= 0) & (X < dst.W) & (Y >= 0) & (Y < dst.L) & (Z >= 0) & (Z < dst.H)
    zs, ys, xs, X, Y, Z = zs[ok], ys[ok], xs[ok], X[ok], Y[ok], Z[ok]
    dst.occ[Z, Y, X] = True
    dst.rgb[Z, Y, X] = src.rgb[zs, ys, xs]
    dst.emi[Z, Y, X] = src.emi[zs, ys, xs]
    flick = getattr(src, "flick", None)
    if flick is not None:
        if not hasattr(dst, "flick"):
            dst.flick = np.full(dst.occ.shape, -1.0, np.float32)
        dst.flick[Z, Y, X] = flick[zs, ys, xs]


def gate_canvas(frame: VoxelVolume | None = None) -> VoxelVolume:
    v = VoxelVolume(*GATE_CANVAS)
    if frame is not None:
        paste(v, frame, GATE_OX, GATE_OY)
    return v


def clear_opening(v: VoxelVolume) -> None:
    """Empties the veil's room through the gate's depth (and a voxel either side): 22 voxels wide from the step to 33
    above it, then the pointed arch, as gate_frame cuts it. Nothing a gate is dressed with may hang into the portal."""
    cx = GATE_OX + (GATE_W - 1) / 2
    xx = np.arange(v.W)
    y0, y1 = GATE_OY - 1, GATE_OY + GATE_L + 1
    for z in range(3, GATE_H):
        if z < 36:
            half = 10.5
        else:
            k = (z - 36) / (GATE_H - 37)
            half = (GATE_W / 2 - 10) * math.sqrt(max(0.0, 1.0 - (k * 1.35) ** 2))
        if half <= 0.5:
            continue
        sel = np.abs(xx - cx) <= half
        v.occ[z, y0:y1, sel] = False
        v.emi[z, y0:y1, sel] = False


def finish_gate(v: VoxelVolume) -> VoxelVolume:
    """Clears the opening and, on a gate with flames, pins every other glow (lanterns, runes, embers) at flicker weight 0
    so the flicker motion licks only the flames."""
    clear_opening(v)
    flick = getattr(v, "flick", None)
    if flick is not None:
        flick[v.emi & (flick < 0)] = 0.0
    return v


def column_top(v: VoxelVolume, x: int, y: int) -> int:
    """The highest filled voxel in column (x, y), or -1."""
    zs = np.nonzero(v.occ[:, y, x])[0]
    return int(zs.max()) if len(zs) else -1


def small_flame(v: VoxelVolume, cx: float, cy: float, z0: int, height: int, radius: float, seed: int) -> None:
    flame(v, cx, cy, z0, height, radius, seed, tongues=2)


def gate_graveyard(seed: int) -> VoxelVolume:
    """Graveyard Forest: the old cemetery gate. Mossy stone hung with ivy, spirit lanterns on the piers, iron railings
    running off both sides, small headstones and glowing mushrooms at its feet."""
    frame = gate_frame(seed, STONE, STONE_DARK)
    speckle(frame, MOSS, 0.2, seed + 1)
    v = gate_canvas(frame)
    rng = np.random.default_rng(seed)
    front = GATE_OY + GATE_L - 1
    cx = GATE_OX + (GATE_W - 1) / 2
    # Ivy: strands down the front of the arch and piers, only over stone.
    for _ in range(22):
        x = int(round(cx + rng.uniform(-21, 21)))
        top = column_top(v, x, front)
        if top < 20:
            continue
        for z in range(top, max(4, top - int(rng.integers(5, 17))), -1):
            if not v.occ[z, front, x]:
                break
            v.set(x, front + 1, z, LEAF[int(rng.integers(0, 3))])
            if rng.random() < 0.3:
                v.set(x + rng.choice((-1, 1)), front + 1, z, LEAF[int(rng.integers(1, 4))])
    # Spirit lanterns on iron brackets, hung off the piers' fronts.
    for px in (GATE_OX + 5.5, GATE_OX + GATE_W - 6.5):
        v.box(px, px, front + 1, front + 3, 31, 31, IRON[2])
        v.box(px, px, front + 3, front + 3, 29, 30, IRON[2])
        v.box(px - 1.5, px + 1.5, front + 2, front + 5, 28, 28, IRON[2])
        v.box(px - 1, px + 1, front + 3, front + 4, 23, 27, SPIRIT_TEAL, emissive=True)
        v.box(px - 1.5, px + 1.5, front + 2, front + 5, 22, 22, IRON[2])
    # Iron railings off both sides: bars with spear tips between two rails.
    for side in (-1, 1):
        x_from = GATE_OX - 1 if side < 0 else GATE_OX + GATE_W
        for i in range(0, 9):
            x = x_from + side * (i + 1)
            if i % 2 == 0:
                v.box(x, x, GATE_OY + 4, GATE_OY + 5, 0, 15 - i // 2, IRON[2])
                v.set(x, GATE_OY + 4, 16 - i // 2, IRON[1])
            v.box(x, x, GATE_OY + 4, GATE_OY + 5, 4, 4, IRON[3])
            v.box(x, x, GATE_OY + 4, GATE_OY + 5, 12 - i // 2, 12 - i // 2, IRON[3])
    # Little headstones and spirit mushrooms in front of the railings.
    for hx, hy, hh in ((GATE_OX - 6, front + 3, 7), (GATE_OX + GATE_W + 4, front + 2, 6), (GATE_OX - 9, front - 6, 6)):
        v.box(hx - 2, hx + 2, hy, hy + 1, 0, hh - 2, STONE[1])
        v.box(hx - 1, hx + 1, hy, hy + 1, hh - 1, hh - 1, STONE[1])
        v.set(hx, hy + 2, hh - 3, STONE_DARK[1])
    paint(v, v.occ & np.all(v.rgb == STONE[1], axis=-1), STONE, seed + 5)
    for mx, my in ((GATE_OX - 3, front + 4), (GATE_OX + GATE_W + 2, front + 5), (GATE_OX + GATE_W + 7, front - 3)):
        for k in range(3):
            x, y = mx + rng.integers(-2, 3), my + rng.integers(-1, 2)
            hgt = int(rng.integers(1, 4))
            v.box(x, x, y, y, 0, hgt - 1, BONE[1])
            v.box(x - 1, x + 1, y, y, hgt, hgt, SPORE[1], emissive=True)
    return finish_gate(v)


def gate_drowned(seed: int) -> VoxelVolume:
    """Drowned Chapel: the flooded church door. Bog stone green with algae to the waterline, a bell-cote with a
    verdigris bell on the arch, candles on the capitals, and still water with reeds round its feet."""
    frame = gate_frame(seed, BOG_STONE, ALGAE)
    low = frame.occ & (np.arange(frame.H)[:, None, None] < 8)
    paint(frame, low, ALGAE[1:] + [BOG_STONE[3]], seed + 2, cell=2)
    speckle(frame, ALGAE, 0.12, seed + 3)
    v = gate_canvas(frame)
    rng = np.random.default_rng(seed)
    cx = GATE_OX + (GATE_W - 1) / 2
    cy = GATE_OY + (GATE_L - 1) / 2
    front = GATE_OY + GATE_L - 1
    # The bell-cote: two posts on the apex, a pitched roof, the bell between them.
    base = column_top(v, int(cx), int(cy)) + 1
    for px in (cx - 5, cx + 5):
        v.box(px - 0.5, px + 0.5, cy - 2, cy + 2, base, base + 9, BOG_STONE[1])
    for k in range(5):
        v.box(cx - 7 + k, cx + 7 - k, cy - 3, cy + 3, base + 10 + k, base + 10 + k, WOOD[2 if k % 2 else 1])
    v.box(cx - 3, cx + 3, cy - 0.5, cy + 0.5, base + 9, base + 9, WOOD[2])               # the yoke
    for z in range(base + 2, base + 9):                                                  # the bell, flaring down
        r = 1.4 + (base + 9 - z) * 0.33
        v.cyl_z(cx, cy, r, z, z, BRONZE[1])
    paint(v, v.occ & np.all(v.rgb == BRONZE[1], axis=-1), BRONZE, seed + 4, cell=2)
    speckle_box = v.occ & np.isin(v.rgb, np.array(BRONZE, np.uint8)).all(axis=-1)
    pick = speckle_box & (noise(v.occ.shape, seed + 5, 2) < 0.35)
    paint(v, pick, VERDIGRIS, seed + 6, cell=2)
    v.box(cx, cx, cy, cy, base + 1, base + 1, BRONZE[3])                                  # the clapper
    paint(v, v.occ & np.all(v.rgb == BOG_STONE[1], axis=-1), BOG_STONE, seed + 7)
    # Candles on the capitals.
    for px in (GATE_OX + 5.5, GATE_OX + GATE_W - 6.5):
        top = column_top(v, int(px), int(cy)) + 1
        v.box(px - 0.5, px + 0.5, cy - 0.5, cy + 0.5, top, top + 3, WAX[0])
        small_flame(v, px, cy, top + 4, 5, 1.3, seed + int(px))
    # Still water round the feet (one voxel deep), left clear in front of the opening for the doorstep ring.
    yy, xx = np.mgrid[0:v.L, 0:v.W]
    pool = (((xx - cx) / 30.5) ** 2 + ((yy - cy) / 12.5) ** 2 <= 1.0) & ~v.occ[0]
    pool &= ~((np.abs(xx - cx) < 13) & (yy >= GATE_OY - 1))
    pool &= noise((v.L, v.W), seed + 8, 3) < 0.85
    v.occ[0][pool] = True
    v.rgb[0][pool] = np.array(WATER, np.uint8)[(noise((v.L, v.W), seed + 9, 2) * 3).astype(int).clip(0, 2)][pool]
    glint = pool & (noise((v.L, v.W), seed + 10, 1) < 0.06)
    v.rgb[0][glint] = WATER_GLINT
    # Reeds and cattails in the water.
    for rx, ry in ((GATE_OX - 5, front + 2), (GATE_OX - 8, GATE_OY), (GATE_OX + GATE_W + 5, front + 3),
                   (GATE_OX + GATE_W + 8, GATE_OY + 2)):
        blades(v, rx, ry, 9, 6, 15, 2.2, REED, seed + rx * 7 + ry)
        for _ in range(2):
            x, y = rx + rng.integers(-2, 3), ry + rng.integers(-2, 3)
            top = column_top(v, int(x), int(y))
            if top > 6:
                v.box(x, x, y, y, top + 1, top + 3, CATTAIL[1])
    return finish_gate(v)


def gate_skull(v: VoxelVolume, x: float, y: float, z: float, r: float = 2.4) -> None:
    """A skull for the gates: skull()'s dome and jaw, but each eye socket one dark voxel on the front face (skull()'s
    rounded boxes carve a dozen, which at this scale turns a wall of skulls black)."""
    v.cyl_z(x, y, r, z, z + r * 1.6, BONE[0])
    v.box(x - r * 0.6, x + r * 0.6, y, y + r, z, z + r * 0.4, BONE[1])
    face = int(math.floor(y + r))
    for ex in (x - r * 0.45, x + r * 0.45):
        v.set(ex, face, z + r * 0.85, VOID)


def gate_ossuary(seed: int) -> VoxelVolume:
    """Ossuary Hills: a giant's ribs bent into an arch on piers of stacked skulls, a great skull for a keystone with
    eyes burning amber, bone heaps and thorns at its feet."""
    v = gate_canvas()
    rng = np.random.default_rng(seed)
    cx = GATE_OX + (GATE_W - 1) / 2
    cy = GATE_OY + (GATE_L - 1) / 2
    front = GATE_OY + GATE_L - 1
    v.box(GATE_OX, GATE_OX + GATE_W - 1, GATE_OY, GATE_OY + GATE_L - 1, 0, 2, BONE_DARK[2])   # a slab of old bone
    # Piers: a bone core walled with skulls, row on row.
    for x0 in (GATE_OX + 2, GATE_OX + GATE_W - 10):
        v.box(x0 + 1, x0 + 6, GATE_OY + 2, GATE_OY + GATE_L - 3, 3, 35, BONE_DARK[1])
        for row, z in enumerate(range(3, 33, 3)):
            shift = 1.0 if row % 2 else -0.6
            for sx in (x0 + 1.8 + shift, x0 + 5.6 + shift):
                gate_skull(v, sx, front - 2.4, z, 2.4)
            gate_skull(v, x0 + 3.5 - shift, GATE_OY + 0.4, z + 1, 2.2)
        v.box(x0 - 1, x0 + 8, GATE_OY, GATE_OY + GATE_L - 1, 33, 35, BONE[1])                  # a capital of long bones
    # The arch: two curved ribs from each pier, meeting over the opening.
    for depth in (GATE_OY + 2.5, GATE_OY + GATE_L - 3.5):
        for side in (-1, 1):
            pts = []
            for k in range(13):
                t = k / 12
                x = cx + side * (16.5 - 15.5 * math.sin(t * math.pi / 2) ** 1.4)
                z = 36 + 13 * math.sin(t * math.pi / 2)
                pts.append((x, depth, z))
            for a, b in zip(pts, pts[1:]):
                v.tube(a, b, 2.2 - 0.6 * (a[2] - 36) / 13, BONE[1])
    # The keystone skull, big, its eyes alight.
    sx, sz, r = cx, 47, 4.2
    v.cyl_z(sx, cy + 1, r, sz, sz + r * 1.5, BONE[0])
    v.box(sx - r * 0.6, sx + r * 0.6, cy + 1, cy + 1 + r, sz - 1, sz + 0.6, BONE[1])
    for ex in (sx - 1.8, sx + 1.8):
        v.box(ex - 0.5, ex + 0.5, cy + r, cy + r + 1, sz + 2.6, sz + 3.6, EMBER[1], emissive=True)
    v.box(sx, sx, cy + r, cy + r + 1, sz + 1, sz + 1.6, VOID)
    paint(v, v.occ & ~v.emi & ~np.all(v.rgb == VOID, axis=-1) & (np.arange(v.H)[:, None, None] > 2), BONE_DARK, seed, cell=2)
    speckle(v, DRY, 0.05, seed + 1)
    # Bone heaps and thorns.
    for hx, hy in ((GATE_OX - 6, front + 2), (GATE_OX + GATE_W + 5, front + 1), (GATE_OX - 7, GATE_OY - 2),
                   (GATE_OX + GATE_W + 7, GATE_OY)):
        for _ in range(6):
            a = rng.uniform(0, math.tau)
            half = rng.uniform(1.5, 3.5)
            z = rng.uniform(0.5, 2.5)
            v.tube((hx - math.cos(a) * half, hy - math.sin(a) * half, z), (hx + math.cos(a) * half, hy + math.sin(a) * half, z), 0.5, BONE[1])
        gate_skull(v, hx + rng.uniform(-1, 1), hy, 2, 1.8)
        blades(v, hx + 3, hy - 2, 5, 4, 9, 1.5, THORN, seed + hx)
    # Two bone torches, burning amber.
    for tx in (GATE_OX - 3, GATE_OX + GATE_W + 2):
        v.box(tx, tx, front + 4, front + 4, 0, 15, BONE_DARK[1])
        v.box(tx - 1, tx + 1, front + 3, front + 5, 14, 16, BONE[1])
        small_flame(v, tx + 0.5, front + 4.5, 17, 7, 1.6, seed + tx)
    return finish_gate(v)


def gate_ashen(seed: int) -> VoxelVolume:
    """Ashen Abbey: the burnt abbey door. Soot-black stone with glowing ember cracks, a brazier ablaze on each pier,
    a charred beam fallen against it and drifts of ash round its feet."""
    frame = gate_frame(seed, SOOT_STONE, CHAR)
    speckle(frame, CHAR, 0.3, seed + 1)
    v = gate_canvas(frame)
    rng = np.random.default_rng(seed)
    cx = GATE_OX + (GATE_W - 1) / 2
    cy = GATE_OY + (GATE_L - 1) / 2
    front = GATE_OY + GATE_L - 1
    # Ember cracks: short jagged walks across the front face, glowing.
    if not hasattr(v, "flick"):
        v.flick = np.full(v.occ.shape, -1.0, np.float32)
    for _ in range(9):
        x, z = cx + rng.uniform(-19, 19), rng.uniform(6, 46)
        for _ in range(int(rng.integers(5, 12))):
            xi, zi = int(round(x)), int(round(z))
            if 0 <= xi < v.W and 0 <= zi < v.H and v.occ[zi, front, xi]:
                v.set(xi, front, zi, EMBER[int(rng.integers(0, 3))], emissive=True)
                v.flick[zi, front, xi] = 0.0
            x += rng.choice((-1, 0, 1))
            z += rng.choice((-1, 1))
    # Braziers on the capitals: an iron bowl, coals and a big flame.
    for px in (GATE_OX + 5.5, GATE_OX + GATE_W - 6.5):
        top = column_top(v, int(px), int(cy)) + 1
        v.box(px - 0.5, px + 0.5, cy - 0.5, cy + 0.5, top, top + 1, IRON[2])
        v.cyl_z(px, cy, 3.6, top + 2, top + 4, IRON[2])
        v.cyl_z(px, cy, 2.6, top + 3, top + 4, (0, 0, 0), fill=False)
        coals(v, px, cy, top + 3, 2.6, seed + int(px))
        flame(v, px, cy, top + 4, 11, 2.6, seed + int(px) + 1, tongues=3)
    # A charred beam fallen against the left pier.
    v.tube((GATE_OX - 9, front + 3, 0.6), (GATE_OX + 1, front - 1, 24), 1.3, CHAR[1])
    for z in range(2, 22, 5):
        t = z / 24
        bx, by = GATE_OX - 9 + 10 * t, front + 3 - 4 * t
        v.set(bx, by + 1, z, EMBER[2], emissive=True)
        v.flick[int(round(z)), int(round(by + 1)), int(round(bx))] = 0.0
    # Ash drifts.
    for ax, ay, ar in ((GATE_OX + GATE_W + 5, front + 2, 4.5), (GATE_OX - 4, GATE_OY - 1, 4.0), (GATE_OX + GATE_W + 3, GATE_OY - 2, 3.5)):
        for z in range(3):
            v.cyl_z(ax, ay, ar - z * 1.4, z, z, ASH[1])
    paint(v, v.occ & np.all(v.rgb == ASH[1], axis=-1), ASH, seed + 9, cell=2)
    return finish_gate(v)


def gate_frost(seed: int) -> VoxelVolume:
    """Frostfell Barrows: a dolmen of two standing stones under a lintel slab, deep in snow, icicles hanging from the
    lintel and runes glowing ice-blue on the stones."""
    v = gate_canvas()
    rng = np.random.default_rng(seed)
    cx = GATE_OX + (GATE_W - 1) / 2
    front = GATE_OY + GATE_L - 1
    v.box(GATE_OX, GATE_OX + GATE_W - 1, GATE_OY, GATE_OY + GATE_L - 1, 0, 2, STONE[2])           # the step
    # The two stones: thick, a little rough and tapering, standing where the piers stand.
    for x0, x1 in ((GATE_OX - 1, GATE_OX + 9), (GATE_OX + GATE_W - 10, GATE_OX + GATE_W)):
        for z in range(3, 48):
            k = z / 48
            pad = 1.2 * k + (rng.uniform(-0.6, 0.6) if z % 3 == 0 else 0)
            v.box(x0 + pad, x1 - pad, GATE_OY - 1 + pad * 0.5, GATE_OY + GATE_L - pad * 0.5, z, z, STONE[1])
    # The lintel: one heavy slab across the top, its ends overhanging.
    v.box(GATE_OX - 4, GATE_OX + GATE_W + 3, GATE_OY - 1, GATE_OY + GATE_L, 48, 54, STONE[1])
    v.box(GATE_OX - 3, GATE_OX + GATE_W + 2, GATE_OY - 1, GATE_OY + GATE_L, 55, 55, STONE[1])
    paint(v, v.occ, STONE, seed)
    speckle(v, LICHEN, 0.18, seed + 1)
    # Snow: thick on the lintel and the stones' shoulders, and drifts round the feet.
    v.box(GATE_OX - 3, GATE_OX + GATE_W + 2, GATE_OY - 1, GATE_OY + GATE_L, 56, 57, SNOW[0])
    for x in range(GATE_OX - 2, GATE_OX + GATE_W + 2):
        if rng.random() < 0.5:
            v.set(x, GATE_OY + rng.integers(0, GATE_L), 58, SNOW[1])
    speckle(v, SNOW, 0.9, seed + 2, top_only=True)
    for dx, dy, dr in ((GATE_OX - 4, front + 2, 5.5), (GATE_OX + GATE_W + 3, front + 1, 6.0), (GATE_OX - 5, GATE_OY - 3, 4.5),
                       (GATE_OX + GATE_W + 5, GATE_OY - 2, 4.0)):
        for z in range(4):
            v.cyl_z(dx, dy, dr - z * 1.3, z, z, SNOW[1])
    paint(v, v.occ & np.all(v.rgb == SNOW[1], axis=-1), SNOW, seed + 3, cell=2)
    # Icicles under the lintel's front and back edges.
    for y in (GATE_OY - 1, GATE_OY + GATE_L):
        for x in range(GATE_OX - 3, GATE_OX + GATE_W + 3):
            if rng.random() < 0.45:
                n = int(rng.integers(2, 7))
                v.box(x, x, y, y, 48 - n, 47, ICE[int(rng.integers(0, 2))])
                v.set(x, y, 48 - n, ICE[2])
    # Runes on the stones' fronts: a ring and two strokes on each, glowing.
    for sx in (GATE_OX + 4, GATE_OX + GATE_W - 5):
        for i in range(10):
            a = i / 10 * math.tau
            v.set(sx + math.cos(a) * 2.5, front + 1, 30 + math.sin(a) * 2.5, ICE[0], emissive=True)
        v.box(sx, sx, front + 1, front + 1, 18, 25, ICE[0], emissive=True)
        v.box(sx - 2, sx + 2, front + 1, front + 1, 21, 21, ICE[0], emissive=True)
        v.box(sx - 1, sx + 1, front + 1, front + 1, 37, 38, ICE[0], emissive=True)
    return finish_gate(v)


GATE_MODELS = {
    "Gate_GraveyardForest": (lambda: gate_graveyard(261), 2),
    "Gate_DrownedChapel": (lambda: gate_drowned(262), 2),
    "Gate_OssuaryHills": (lambda: gate_ossuary(263), 2),
    "Gate_AshenAbbey": (lambda: gate_ashen(264), 2),
    "Gate_FrostfellBarrows": (lambda: gate_frost(265), 2),
}
MODELS.update(GATE_MODELS)
PINNED.update(GATE_MODELS)
for _name in ("Gate_DrownedChapel", "Gate_OssuaryHills", "Gate_AshenAbbey"):   # the ones with flames
    LOOKS[_name] = ("flicker", True)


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
        ppv = MODELS[name][1]
        vol = pinned(built(name)) if name in PINNED else trimmed(built(name))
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
