"""Draws the block landscape on the Home and Shaders pages, Bloxstrap/Resources/Scene.jpg. Needs Pillow and numpy.

It ray-traces a small voxel world: hills, a lake, trees and towers with lit windows, in a low sun.
Usage: python make-scene.py [supersampling, 1 for a quick look]
"""
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

OUTPUT = Path(__file__).resolve().parent.parent / "Bloxstrap/Resources/Scene.jpg"
WIDTH, HEIGHT = 1720, 720
SX, SZ, SY = 176, 150, 46  # the world in blocks; y is up
WATER = 8

GRASS, DRY, SAND, STONE, TRUNK, LEAF, LEAF2, WALL, WALL2, LIGHT, ROOF = range(1, 12)
COLOURS = np.array([
    (0, 0, 0), (0.33, 0.45, 0.17), (0.52, 0.53, 0.22), (0.74, 0.62, 0.40), (0.42, 0.41, 0.40), (0.30, 0.20, 0.13), (0.20, 0.36, 0.15),
    (0.62, 0.40, 0.14), (0.78, 0.74, 0.66), (0.36, 0.38, 0.42), (0.86, 0.93, 0.55), (0.55, 0.26, 0.18)], dtype=np.float32)

SUN = np.array([0.62, 0.235, 0.75])
SUN = (SUN / np.linalg.norm(SUN)).astype(np.float32)


def noise(rng, cells, sx, sz):
    """Smooth value noise between 0 and 1."""
    grid = rng.random((cells + 2, cells + 2))
    x, z = np.linspace(0, cells, sx, endpoint=False), np.linspace(0, cells, sz, endpoint=False)
    ix, iz = x.astype(int), z.astype(int)
    fx, fz = x - ix, z - iz
    fx, fz = (fx * fx * (3 - 2 * fx))[:, None], (fz * fz * (3 - 2 * fz))[None]
    a, b = grid[np.ix_(ix, iz)], grid[np.ix_(ix + 1, iz)]
    c, d = grid[np.ix_(ix, iz + 1)], grid[np.ix_(ix + 1, iz + 1)]
    return (a * (1 - fx) + b * fx) * (1 - fz) + (c * (1 - fx) + d * fx) * fz


def build():
    rng = np.random.default_rng(23)
    x, z = np.meshgrid(np.arange(SX), np.arange(SZ), indexing="ij")
    height = 5 + 9 * noise(rng, 5, SX, SZ) + 4 * noise(rng, 13, SX, SZ)
    height += 13 * np.clip((z - 92) / 58, 0, 1) ** 1.4 * (0.45 + noise(rng, 7, SX, SZ))  # hills at the back
    lake = ((x - 84) / 52) ** 2 + ((z - 50) / 27) ** 2
    height -= 9 * np.clip(1.25 - lake, 0, 1)
    height = np.clip(height, 2, SY - 14).astype(int)

    world = np.zeros((SX, SY, SZ), np.uint8)
    y = np.arange(SY)[None, :, None]
    top = height[:, None, :]
    world[np.broadcast_to(y < top, world.shape)] = STONE
    ground = np.where(height <= WATER + 1, SAND, np.where(noise(rng, 11, SX, SZ) > 0.62, DRY, GRASS))
    for depth in range(2):
        world[x, height - 1 - depth, z] = ground

    def tower(cx, cz, w, tall, wall):
        base = height[cx:cx + w, cz:cz + w].max()
        world[cx:cx + w, 3:base + tall, cz:cz + w] = wall
        for level in range(base + 2, base + tall - 1, 3):
            for i in range(1, w - 1, 2):
                if rng.random() < 0.72:
                    world[cx + i, level, cz] = LIGHT
                if rng.random() < 0.72:
                    world[cx, level, cz + i] = LIGHT
        world[cx - 1:cx + w + 1, base + tall, cz - 1:cz + w + 1] = ROOF
        height[cx - 1:cx + w + 1, cz - 1:cz + w + 1] = SY  # no trees here

    for args in ((116, 62, 7, 17, WALL), (126, 70, 6, 11, WALL2), (106, 74, 6, 9, WALL), (137, 60, 5, 7, WALL), (60, 86, 6, 8, WALL)):
        tower(*args)

    for _ in range(330):
        tx, tz = rng.integers(3, SX - 3), rng.integers(12, SZ - 3)
        h = height[tx, tz]
        if h <= WATER + 1 or h > SY - 13 or (tz < 34 and rng.random() < 0.55):
            continue
        tall, leaf = rng.integers(3, 6), LEAF2 if rng.random() < 0.22 else LEAF
        world[tx, h:h + tall, tz] = TRUNK
        r = 2 if rng.random() < 0.6 else 1
        world[tx - r:tx + r + 1, h + tall:h + tall + 2, tz - r:tz + r + 1] = leaf
        world[tx - r + 1:tx + r, h + tall + 2:h + tall + 3 + r // 2, tz - r + 1:tz + r] = leaf
        height[tx - 2:tx + 3, tz - 2:tz + 3] = SY
    return world


def march(world, origin, direction, steps):
    """Walks every ray from block to block. Returns the distance (inf for a miss), the block and the side that was hit."""
    n = len(direction)
    size = np.array([SX, SY, SZ])
    distance, block, axis = np.full(n, np.inf, np.float32), np.zeros(n, np.uint8), np.zeros(n, np.int8)
    direction = np.where(np.abs(direction) < 1e-6, 1e-6, direction)
    inverse = 1 / direction

    # start where the ray enters the world
    near, far = (0 - origin) * inverse, (size - origin) * inverse
    enter = np.minimum(near, far)
    start = np.maximum(enter.max(1), 0)
    live = np.flatnonzero(start < np.maximum(near, far).min(1))
    last = enter.argmax(1)[live].astype(np.int8)

    d, inv, t = direction[live], inverse[live], start[live]
    o = np.broadcast_to(origin, direction.shape)[live]
    cell = np.clip(np.floor(o + d * (t + 1e-4)[:, None]).astype(np.int32), 0, size - 1)
    step = np.sign(d).astype(np.int32)
    side = (cell + (step > 0) - o) * inv
    delta = np.abs(inv)

    for _ in range(steps):
        if not len(live):
            break
        found = world[cell[:, 0], cell[:, 1], cell[:, 2]]
        hit = found > 0
        if hit.any():
            distance[live[hit]], block[live[hit]], axis[live[hit]] = t[hit], found[hit], last[hit]
        last = side.argmin(1).astype(np.int8)
        rows = np.arange(len(live))
        t = side[rows, last]
        cell[rows, last] += step[rows, last]
        side[rows, last] += delta[rows, last]
        keep = ~hit & ((cell[rows, last] >= 0) & (cell[rows, last] < size[last]))
        live, o, d, t, cell, step, side, delta, last = (a[keep] for a in (live, o, d, t, cell, step, side, delta, last))
    return distance, block, axis


def sky(direction):
    up = np.clip(direction[:, 1], 0, 1)[:, None] ** 0.55
    low, middle, high = np.array([0.99, 0.72, 0.42]), np.array([0.62, 0.62, 0.55]), np.array([0.15, 0.25, 0.33])
    colour = np.where(up < 0.42, low + (middle - low) * up / 0.42, middle + (high - middle) * (up - 0.42) / 0.58)
    sun = np.clip(direction @ SUN, 0, 1)[:, None]
    return colour + np.array([1.0, 0.72, 0.36]) * (0.30 * sun ** 6 + 0.55 * sun ** 60) + np.array([2.2, 1.9, 1.3]) * (sun > 0.9991)


def shade(world, origin, direction, bounce=True):
    distance, block, axis = march(world, origin, direction, 330)
    colour = sky(direction)

    # the lake is a flat mirror
    if bounce:
        o, down = np.broadcast_to(origin, direction.shape), direction[:, 1] < -1e-5
        level = np.where(down, (WATER + 0.35 - o[:, 1]) / np.where(down, direction[:, 1], 1), np.inf)
        wet = np.flatnonzero((level > 0) & (level < distance))
        if len(wet):
            point = o[wet] + direction[wet] * level[wet, None]
            wet, point = (a[(np.abs(point[:, [0, 2]] / (SX, SZ) - 0.5) < 0.5).all(1)] for a in (wet, point))
        if len(wet):
            ripple = 0.018 * np.stack([np.sin(point[:, 2] * 2.1 + point[:, 0] * 0.7), np.sin(point[:, 0] * 1.7 - point[:, 2] * 1.3)], 1)
            mirrored = direction[wet] * (1, -1, 1)
            mirrored[:, [0, 2]] += ripple
            mirrored /= np.linalg.norm(mirrored, axis=1, keepdims=True)
            facing = np.clip(mirrored[:, 1], 0, 1)[:, None]
            fresnel = 0.10 + 0.90 * (1 - facing) ** 3.2
            reflected = shade(world, point + (0, 0.02, 0), mirrored, False)
            colour[wet] = reflected * fresnel + np.array([0.09, 0.19, 0.20]) * (1 - fresnel)
            distance[wet] = level[wet]
            block[wet] = 0
            wet_haze = 1 - np.exp(-(level[wet, None] / 260) ** 2)
            colour[wet] = colour[wet] * (1 - wet_haze) + sky(direction[wet] * (1, 0, 1)) * wet_haze

    hit = np.flatnonzero(block)
    if not len(hit):
        return colour

    d, a = direction[hit], axis[hit]
    rows = np.arange(len(hit))
    normal = np.zeros_like(d)
    normal[rows, a] = -np.sign(d[rows, a])
    point = np.broadcast_to(origin, direction.shape)[hit] + d * distance[hit, None] + normal * 1e-3
    cell = np.floor(point).astype(np.int32)

    # corners get darker the more neighbours they have
    u, v = (a + 1) % 3, (a + 2) % 3
    shadow = np.zeros(len(hit), np.float32)
    padded = np.pad(world > 0, 1)
    for du in (-1, 0, 1):
        for dv in (-1, 0, 1):
            if du == dv == 0:
                continue
            near = cell.copy()
            near[rows, u] += du
            near[rows, v] += dv
            near = np.clip(near + 1, 0, np.array(padded.shape) - 1)
            fu, fv = point[rows, u] - cell[rows, u], point[rows, v] - cell[rows, v]
            weight = (1 if du == 0 else fu if du > 0 else 1 - fu) * (1 if dv == 0 else fv if dv > 0 else 1 - fv)
            shadow += padded[near[:, 0], near[:, 1], near[:, 2]] * weight * (0.24 if du == 0 or dv == 0 else 0.13)
    open_sky = np.clip(1 - shadow, 0.28, 1)[:, None]

    # a slightly different sun for every pixel softens the shadow edges
    rng = np.random.default_rng(1)
    toward = SUN + rng.normal(0, 0.012, (len(hit), 3)).astype(np.float32)
    towards_sun = np.clip(normal @ SUN, 0, 1)
    lit = np.zeros(len(hit), np.float32)
    front = np.flatnonzero(towards_sun > 0)
    lit[front] = np.isinf(march(world, point[front], toward[front], 90)[0])

    tint = COLOURS[block[hit]] * (1 + 0.10 * (np.sin(cell @ np.array([12.9, 78.2, 37.7])) * 43758.5 % 1 - 0.5))[:, None]
    ambient = np.array([0.36, 0.42, 0.50]) * (0.62 + 0.38 * normal[:, [1]]) + np.array([0.16, 0.11, 0.06]) * np.clip(-normal[:, [1]], 0, 1)
    light = ambient * open_sky + np.array([1.75, 1.18, 0.66]) * (towards_sun * lit)[:, None]
    surface = np.where((block[hit] == LIGHT)[:, None], COLOURS[LIGHT] * 1.65, tint * light)

    haze = (1 - np.exp(-(distance[hit] / 215) ** 2.2))[:, None]
    flat = d * (1, 0.15, 1)
    colour[hit] = surface * (1 - haze) + sky(flat / np.linalg.norm(flat, axis=1, keepdims=True)) * haze
    return colour


def rows(args):
    scale, first, count = args
    world = build()
    width, height = WIDTH * scale, HEIGHT * scale
    eye, target = np.array([58.0, 23.5, -26.0]), np.array([92.0, 13.5, 60.0])
    forward = (target - eye) / np.linalg.norm(target - eye)
    right = np.cross((0, 1, 0), forward)
    right /= np.linalg.norm(right)
    up = np.cross(forward, right)
    px, py = np.meshgrid((np.arange(width) + 0.5) / width * 2 - 1, 1 - (np.arange(first, first + count) + 0.5) / height * 2)
    zoom = 0.62
    direction = forward + right * (px[..., None] * zoom) + up * (py[..., None] * zoom * height / width)
    direction = direction.reshape(-1, 3)
    direction /= np.linalg.norm(direction, axis=1, keepdims=True)
    return shade(world, eye.astype(np.float32), direction.astype(np.float32)).reshape(count, width, 3)


if __name__ == "__main__":
    scale = int(sys.argv[1]) if len(sys.argv) > 1 else 3
    band = 60
    with ProcessPoolExecutor(6) as pool:
        image = np.concatenate(list(pool.map(rows, [(scale, y, band) for y in range(0, HEIGHT * scale, band)])))
    image = image.reshape(HEIGHT, scale, WIDTH, scale, 3).mean((1, 3))
    image = image * 0.92
    image = image * (2.51 * image + 0.03) / (image * (2.43 * image + 0.59) + 0.14)  # a film-like curve
    image = np.clip(image, 0, 1) ** (1 / 1.55)
    Image.fromarray((image * 255 + 0.5).astype(np.uint8)).save(OUTPUT, quality=90, optimize=True)
    print(OUTPUT, OUTPUT.stat().st_size // 1024, "KB")
