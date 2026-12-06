"""Contour de la terre de la carte de Sinnoh (complétions de Diamant, Perle et Platine), d'après la carte du jeu.

Usage : python outils/completion_gen4_carte.py <dossier>

Le dossier contient des fichiers de pret/pokeplatinum (hors dépôt, téléchargés le 2026-12-06 avec l'accord de
l'utilisateur) : res/graphics/town_map/bottom_screen_map_tiles.png (les tuiles, PNG en niveaux de gris sur 4 bits : un
indice de couleur de 0 à 15), bottom_screen_region_bg_tilemap.NSCR (la terre de la carte zoomée de l'écran du bas,
512 × 512 pixels : 64 × 64 tuiles rangées en quatre blocs d'écran de 32 × 32) et hidden_location_bottom_screen.NSCR (les
îles cachées : Île Pleine Lune, Île Nouvellune, Paradis Fleuri, recopiées sur la carte comme le fait ShowHiddenLocation
dans src/applications/town_map/graphics.c). La place de chaque lieu est dans res/town_map/town_map_data.json (« blocks » :
la case (x, z) de chaque lieu) : la case (x, z) du jeu occupe les pixels (16x + 16, 16z + 8) à (16x + 32, 16z + 24) de
la carte zoomée (relevé sur le calque des lieux, bottom_screen_region_map_tilemap.NSCR, aligné sur la terre dans le jeu),
c'est la case (x, z) de CompletionMaps.Sinnoh.

Couleurs par indice (la palette du jeu n'importe pas) : 11 la mer, 14 les lacs, le reste de la terre (0 et 7 la plaine,
4 les montagnes). Les petites eaux fermées sont comblées (completion_gen2_carte.enclosed_seas) ; les lacs, plus grands,
restent des trous. La suite est celle de la carte de Hoenn (completion_gen3_carte.py) : bords suivis en boucles,
simplifiés à 2 pixels près (la carte a 16 pixels par case, deux fois plus que celle de Hoenn : le même lissage en cases),
chemin SVG en cases sur la sortie standard, à recopier dans CompletionMaps.SinnohLand
(MonsutaPotaru/Services/Completion/CompletionMap.cs).
"""
import struct
import sys
import zlib

import completion_gen1_carte as gen1
import completion_gen2_carte as gen2

CELL = 16  # pixels par case
ORIGIN = (16, 8)  # pixel du coin haut gauche de la case (0, 0)
TOLERANCE = 2.0  # écart toléré par la simplification, en pixels
WATER = {11, 14}  # la mer, les lacs
# Îles cachées (graphics.c, ShowHiddenLocation, la terre de la carte zoomée) : source x, y, destination x, y, largeur,
# hauteur, en tuiles de 8 pixels.
HIDDEN = [
    (8, 0, 3, 16, 4, 4),  # Île Pleine Lune
    (0, 0, 8, 16, 4, 4),  # Île Nouvellune
    (4, 0, 57, 12, 4, 4),  # Paradis Fleuri
]


def tiles(path):
    """Indices (0 à 15) d'un PNG en niveaux de gris sur 4 bits, ligne par ligne."""
    with open(path, 'rb') as f:
        data = f.read()
    pos, idat = 8, b''
    while pos < len(data):
        size, = struct.unpack('>I', data[pos:pos + 4])
        kind, chunk = data[pos + 4:pos + 8], data[pos + 8:pos + 8 + size]
        pos += 12 + size
        if kind == b'IHDR':
            width, height, depth, color, _, _, _ = struct.unpack('>IIBBBBB', chunk)
        elif kind == b'IDAT':
            idat += chunk
    assert depth == 4 and color == 0, (depth, color)
    stride = (width + 1) // 2
    raw, rows, previous, i = zlib.decompress(idat), [], bytearray(stride), 0
    for _ in range(height):
        kind, line = raw[i], bytearray(raw[i + 1:i + 1 + stride])
        i += 1 + stride
        gen1.unfilter(kind, line, previous, 1)
        rows.append([v for byte in line for v in (byte >> 4, byte & 15)][:width])
        previous = line
    return rows


def tilemap(path, sheet):
    """Indices de couleur d'une tilemap NSCR (2 octets par tuile : numéro sur 10 bits, retournements, palette)."""
    with open(path, 'rb') as f:
        data = f.read()
    assert data[:4] == b'RCSN', data[:4]
    width, height = struct.unpack('<HH', data[24:28])
    size, = struct.unpack('<I', data[32:36])
    entries = struct.unpack(f'<{size // 2}H', data[36:36 + size])
    per_line = len(sheet[0]) // 8
    image = [[0] * width for _ in range(height)]
    for t, entry in enumerate(entries):
        tile_y, tile_x = divmod(entry & 0x3FF, per_line)
        flip_x, flip_y = entry >> 10 & 1, entry >> 11 & 1
        if width > 256:  # blocs d'écran de 32 × 32 tuiles, de gauche à droite puis de haut en bas
            block, inner = divmod(t, 1024)
            block_y, block_x = divmod(block, width // 256)
            cell_y, cell_x = block_y * 32 + inner // 32, block_x * 32 + inner % 32
        else:
            cell_y, cell_x = divmod(t, width // 8)
        for y in range(8):
            for x in range(8):
                image[cell_y * 8 + y][cell_x * 8 + x] = sheet[tile_y * 8 + (7 - y if flip_y else y)][tile_x * 8 + (7 - x if flip_x else x)]
    return image


def land(folder):
    """Terre (True) ou eau, pixel par pixel de la carte zoomée, îles cachées comprises ; petites eaux fermées comblées."""
    sheet = tiles(f'{folder}/bottom_screen_map_tiles.png')
    image = tilemap(f'{folder}/bottom_screen_region_bg_tilemap.NSCR', sheet)
    hidden = tilemap(f'{folder}/hidden_location_bottom_screen.NSCR', sheet)
    for sx, sy, dx, dy, w, h in HIDDEN:
        for y in range(8 * h):
            for x in range(8 * w):
                image[8 * dy + y][8 * dx + x] = hidden[8 * sy + y][8 * sx + x]
    grid = [[v not in WATER for v in line] for line in image]
    for region in gen2.enclosed_seas(grid):  # moins de gen2.SMALL_SEA pixels
        for x, y in region:
            grid[y][x] = True
    return grid


def path(grid):
    """Chemin SVG des côtes, en cases (à remplir en « evenodd » : un lac est un trou)."""
    parts = []
    for loop in (loop for loop in gen1.coast_loops(grid) if gen1.area(loop) >= gen1.MIN_AREA):
        half = len(loop) // 2
        points = gen1.simplify(loop[:half + 1], TOLERANCE)[:-1] + gen1.simplify(loop[half:] + [loop[0]], TOLERANCE)[:-1]
        if len(points) >= 3:
            parts.append('M ' + ' L '.join(f'{(x - ORIGIN[0]) / CELL:g} {(y - ORIGIN[1]) / CELL:g}' for x, y in points) + ' Z')
    return ' '.join(parts)


if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    print(path(land(sys.argv[1])))
