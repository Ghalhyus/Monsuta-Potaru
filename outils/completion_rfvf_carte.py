"""Contour de la terre de la carte des Îles Sevii (complétions de Rouge Feu et Vert Feuille), d'après les cartes du jeu.

Usage : python outils/completion_rfvf_carte.py <dossier>

Le dossier contient des fichiers de pret/pokefirered (graphics/region_map, hors dépôt, téléchargés le 2026-12-06 avec
l'accord de l'utilisateur) : region_map.png (les tuiles, PNG indexé 8 bits : indices 0 à 15), region_map.pal (les cinq
palettes de 16 couleurs, JASC-PAL), et les tilemaps de 30 × 20 tuiles sevii_123.bin, sevii_45.bin,
sevii_67.bin (2 octets par tuile : numéro sur 10 bits, retournements horizontal et vertical, palette sur 4 bits). Le
script redessine les trois cartes des îles du jeu (240 × 160 pixels, au pixel près : pas de compression ni de grille à
retrouver) ; les cases du jeu (sRegionMapSections de src/data/region_map/region_map_layout_*.h) commencent au pixel
(32, 32) et font 8 pixels.

Kanto n'en a pas besoin : sa carte est celle de Kanto d'Or, Argent et Cristal, déjà tracée d'après la carte de Rouge Feu /
Vert Feuille (même grille : une case (x, y) du jeu est la case (x + 1, y + 2) de CompletionMaps.Gen2Kanto). Îles Sevii :
les îles des trois cartes du jeu réunies en une (choix de l'utilisateur : deux cartes, Kanto et les îles) : chaque groupe
d'îles (GROUPS, une boîte en cases du jeu) déplacé d'un nombre entier de cases (disposition validée par l'utilisateur,
dans l'ordre des numéros, 23 × 19 cases, plus une case de mer tout autour : 25 × 21).

Couleurs exactes : la mer (les deux bleus rayés, les deux bleus des routes de mer, le beige pâle des routes posées sur
l'eau : Piste Cyclable, Route Tison…), les icônes des villes (magenta : de la terre ou de la mer selon leurs voisins,
completion_gen2_carte.settle ; le bouton du coin en bas à droite aussi), et la terre (tout le reste). La suite est
celle de la carte de Hoenn (completion_gen3_carte.py) : simplifiée à un pixel près (les marches des pixels ne se voient
pas), chemin SVG en cases sur la sortie standard, à recopier dans CompletionMaps.SeviiLand
(MonsutaPotaru/Services/Completion/CompletionMap.cs). Une case (x, y) d'une carte du jeu est la case (x + dx, y + dy)
de la carte des îles, (dx, dy) = place - coin de la boîte de son groupe.
"""
import struct
import sys
import zlib

import completion_gen1_carte as gen1
import completion_gen2_carte as gen2
import completion_gen3_carte as gen3

ORIGIN = 32  # pixel de la case (0, 0) du jeu
SEA = {(164, 180, 255), (156, 213, 255), (82, 148, 213), (90, 172, 230), (230, 222, 164), (205, 205, 148)}
ICON = (255, 0, 255)
SEVII_SIZE = (25, 21)  # cases
# Groupe : (carte du jeu, boîte x0, y0, x1, y1 en cases du jeu, case de la carte des îles où va le coin en haut à gauche).
GROUPS = {
    'Île 1': ('sevii_123', (0, 3, 4, 12), (1, 1)),  # avec la Route Tison, le Mont Braise et la Plage Trésor
    'Île 2': ('sevii_123', (8, 7, 12, 12), (5, 3)),  # avec le Cap Falaise
    'Île 3': ('sevii_123', (13, 11, 20, 15), (9, 6)),  # avec le Pont du Lien et le Chemin Île 3
    'Île 4': ('sevii_45', (2, 3, 5, 6), (16, 1)),
    'Roc Nombri': ('sevii_45', (9, 7, 12, 9), (20, 2)),
    'Île 5': ('sevii_45', (13, 8, 19, 15), (17, 5)),
    'Île 6': ('sevii_67', (14, -1, 20, 9), (2, 10)),
    'Île 7': ('sevii_67', (2, 6, 11, 14), (9, 11)),
    'Île Aurore': ('sevii_67', (17, 12, 20, 15), (19, 14)),
}


def indexed_png(path):
    """Indices (0 à 255) d'un PNG indexé 8 bits, ligne par ligne."""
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
    assert depth == 8 and color == 3, (depth, color)
    raw, rows, previous, i = zlib.decompress(idat), [], bytearray(width), 0
    for _ in range(height):
        kind, line = raw[i], bytearray(raw[i + 1:i + 1 + width])
        i += 1 + width
        gen1.unfilter(kind, line, previous, 1)
        rows.append(list(line))
        previous = line
    return rows


def render(folder, name):
    """La carte du jeu (240 × 160 pixels (r, g, b)) dessinée par sa tilemap."""
    tiles = indexed_png(f'{folder}/region_map.png')
    with open(f'{folder}/region_map.pal') as f:
        palette = [tuple(map(int, line.split())) for line in f.read().splitlines()[3:] if line.strip()]
    with open(f'{folder}/{name}.bin', 'rb') as f:
        tilemap = f.read()
    per_line = len(tiles[0]) // 8
    image = [[(0, 0, 0)] * 240 for _ in range(160)]
    for t in range(600):
        entry, = struct.unpack('<H', tilemap[2 * t:2 * t + 2])
        tile_y, tile_x = divmod(entry & 0x3FF, per_line)
        flip_x, flip_y, bank = entry >> 10 & 1, entry >> 11 & 1, entry >> 12
        cell_y, cell_x = divmod(t, 30)
        for y in range(8):
            for x in range(8):
                index = tiles[tile_y * 8 + (7 - y if flip_y else y)][tile_x * 8 + (7 - x if flip_x else x)]
                color = bank * 16 + index
                image[cell_y * 8 + y][cell_x * 8 + x] = palette[color] if color < len(palette) else ICON
    return image


def kind(rgb):
    """Mer (True), terre (False), ou icône (None : décidée par ses voisins)."""
    if rgb in SEA:
        return True
    return None if rgb == ICON else False


def sevii_grid(folder):
    """Les groupes d'îles déplacés à leur place, de la mer partout ailleurs."""
    width, height = SEVII_SIZE
    grid = [[True] * (8 * width) for _ in range(8 * height)]
    maps = {m: render(folder, m) for m in {g[0] for g in GROUPS.values()}}
    for name, (m, (bx0, by0, bx1, by1), (tx, ty)) in GROUPS.items():
        for y in range(8 * (by1 - by0)):
            for x in range(8 * (bx1 - bx0)):
                grid[8 * ty + y][8 * tx + x] = kind(maps[m][ORIGIN + 8 * by0 + y][ORIGIN + 8 * bx0 + x])
    return grid


def path(grid):
    """Chemin SVG des côtes, en cases."""
    land = gen2.settle(gen3.padded(grid))
    for region in gen2.enclosed_seas(land):
        for x, y in region:
            land[y][x] = True
    return gen3.path(gen1.coast_loops(land))


if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    print(path(sevii_grid(sys.argv[1])))
