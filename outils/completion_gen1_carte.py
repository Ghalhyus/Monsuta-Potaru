"""Contour de la terre de la carte de Kanto (complétion de Rouge, Bleu et Jaune), d'après la forme de la carte de Kanto
de HeartGold / SoulSilver.

Usage : python outils/completion_gen1_carte.py <image de la carte>

L'image (192 × 144 pixels, des cases de 8 pixels : 24 × 18 cases) est celle que l'utilisateur a donnée comme modèle, le
2026-12-05, « juste pour la forme de la map » ; elle n'est pas dans le dépôt. Le script ne garde que la forme : chaque
pixel est de la mer (bleu) ou de la terre (le reste) ; les ponts clairs (Piste Cyclable, Route 18) sont sur la mer, le
bleu des icônes des lieux sur la terre. Il suit la côte, la simplifie (Ramer-Douglas-Peucker) et écrit sur la sortie le chemin
SVG de la terre, en cases, à recopier dans CompletionMaps.Kanto (MonsutaPotaru/Services/Completion/CompletionMap.cs).
Lecture du PNG sans bibliothèque (8 bits, palette ou couleurs, sans entrelacement).
"""
import struct
import sys
import zlib

CELL = 8
TOLERANCE = 0.9  # écart toléré par la simplification, en pixels
BRIDGES = {(200, 200, 144), (224, 216, 160)}  # Piste Cyclable et Route 18, sur la mer
ICONS = {(88, 128, 240)}  # bleu des icônes des lieux, sur la terre


def read_png(path):
    """Pixels (r, g, b) d'un PNG 8 bits, ligne par ligne."""
    with open(path, 'rb') as f:
        data = f.read()
    pos, idat, palette = 8, b'', None
    while pos < len(data):
        size, = struct.unpack('>I', data[pos:pos + 4])
        kind, chunk = data[pos + 4:pos + 8], data[pos + 8:pos + 8 + size]
        pos += 12 + size
        if kind == b'IHDR':
            width, height, depth, color, _, _, interlace = struct.unpack('>IIBBBBB', chunk)
        elif kind == b'IDAT':
            idat += chunk
        elif kind == b'PLTE':
            palette = chunk
    assert depth == 8 and interlace == 0, (depth, interlace)
    channels = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[color]
    raw, stride = zlib.decompress(idat), width * channels
    rows, previous, i = [], bytearray(stride), 0
    for _ in range(height):
        kind, line = raw[i], bytearray(raw[i + 1:i + 1 + stride])
        i += 1 + stride
        unfilter(kind, line, previous, channels)
        rows.append([pixel(line[x * channels:(x + 1) * channels], color, palette) for x in range(width)])
        previous = line
    return rows


def unfilter(kind, line, previous, step):
    """Défait le filtre PNG d'une ligne (None, Sub, Up, Average, Paeth)."""
    for x in range(len(line)):
        left = line[x - step] if x >= step else 0
        up = previous[x]
        corner = previous[x - step] if x >= step else 0
        if kind == 1:
            line[x] = (line[x] + left) & 255
        elif kind == 2:
            line[x] = (line[x] + up) & 255
        elif kind == 3:
            line[x] = (line[x] + (left + up) // 2) & 255
        elif kind == 4:
            guess = left + up - corner
            best = min((abs(guess - left), 0, left), (abs(guess - up), 1, up), (abs(guess - corner), 2, corner))[2]
            line[x] = (line[x] + best) & 255


def pixel(values, color, palette):
    if color == 3:
        return tuple(palette[values[0] * 3:values[0] * 3 + 3])
    return tuple(values[:3]) if color in (2, 6) else (values[0],) * 3


def is_sea(rgb):
    """Mer : le bleu (vagues, routes de mer) et les ponts clairs ; pas le bleu des icônes."""
    r, g, b = rgb
    return rgb in BRIDGES or (rgb not in ICONS and b > r + 40 and b >= g)


def land_mask(rows):
    """Terre (True) ou mer, pixel par pixel."""
    return [[not is_sea(rgb) for rgb in row] for row in rows]


def coast_loops(mask):
    """Côtes : les bords entre terre et mer, la terre à gauche, mis bout à bout en boucles (coins des pixels)."""
    height, width = len(mask), len(mask[0])

    def land(x, y):
        return 0 <= x < width and 0 <= y < height and mask[y][x]

    edges = {}  # départ → arrivées (deux quand deux pixels de terre ne se touchent que par un coin)
    for y in range(height):
        for x in range(width):
            if not land(x, y):
                continue
            if not land(x, y - 1):
                edges.setdefault((x + 1, y), []).append((x, y))
            if not land(x, y + 1):
                edges.setdefault((x, y + 1), []).append((x + 1, y + 1))
            if not land(x - 1, y):
                edges.setdefault((x, y), []).append((x, y + 1))
            if not land(x + 1, y):
                edges.setdefault((x + 1, y + 1), []).append((x + 1, y))
    loops = []
    while edges:
        start = next(iter(edges))
        loop, point = [], start
        while True:
            loop.append(point)
            ends = edges[point]
            following = ends.pop()
            if not ends:
                del edges[point]
            point = following
            if point == start:
                break
        loops.append(loop)
    return loops


def simplify(points, tolerance):
    """Ramer-Douglas-Peucker sur une ligne ouverte."""
    if len(points) < 3:
        return points
    (ax, ay), (bx, by) = points[0], points[-1]
    length = ((bx - ax) ** 2 + (by - ay) ** 2) ** 0.5 or 1
    far, index = 0, 0
    for i, (px, py) in enumerate(points[1:-1], 1):
        distance = abs((bx - ax) * (ay - py) - (ax - px) * (by - ay)) / length
        if distance > far:
            far, index = distance, i
    if far <= tolerance:
        return [points[0], points[-1]]
    return simplify(points[:index + 1], tolerance)[:-1] + simplify(points[index:], tolerance)


MIN_AREA = 16  # en pixels carrés : en dessous, un reste d'icône (trou dans la terre ou point dans la mer), laissé de côté


def area(loop):
    return abs(sum(x1 * y2 - x2 * y1 for (x1, y1), (x2, y2) in zip(loop, loop[1:] + loop[:1]))) / 2


def path(loops):
    """Chemin SVG des côtes, en cases (à remplir en « evenodd » : un lac est un trou)."""
    parts = []
    for loop in (loop for loop in loops if area(loop) >= MIN_AREA):
        half = len(loop) // 2
        points = simplify(loop[:half + 1], TOLERANCE)[:-1] + simplify(loop[half:] + [loop[0]], TOLERANCE)[:-1]
        if len(points) >= 3:
            parts.append('M ' + ' L '.join(f'{x / CELL:g} {y / CELL:g}' for x, y in points) + ' Z')
    return ' '.join(parts)


if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    print(path(coast_loops(land_mask(read_png(sys.argv[1])))))
