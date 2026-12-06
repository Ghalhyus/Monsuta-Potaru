"""Contour de la terre des cartes de Johto et de Kanto de HeartGold / SoulSilver, d'après la carte du Pokématos.

Usage : python outils/completion_hgss_carte.py <dossier>

Le dossier contient des fichiers de pret/pokeheartgold (files/application/pokegear/map/pgmap_gra/, hors dépôt,
téléchargés le 2026-12-06 avec l'accord de l'utilisateur) : pgmap_gra_00000010.png (les tuiles, PNG indexé 8 bits avec
sa palette) et pgmap_gra_00000011.NSCR (la tilemap, 512 × 512 pixels, rangée ligne par ligne sur 64 tuiles : pas en
blocs d'écran de 32 × 32, contrairement à celle de Platine). La carte du Pokématos (Johto et Kanto ensemble) en occupe le
coin haut gauche : 376 × 160 pixels, 47 × 20 tuiles ; le reste sert aux morceaux qui s'affichent par-dessus. **Une tuile
= une case** : la case (x, y) des lieux de sLocationSpecs (src/application/pokegear/map/pokegear_map.c : x, y, largeur,
hauteur de chaque lieu) est le pixel (8x, 8y), sans décalage ; c'est la case (x, y) de CompletionMaps.HgssJohto.
Kanto de HeartGold / SoulSilver ne s'en sert pas : il reprend la carte de Kanto d'Or, Argent et Cristal (demande de
l'utilisateur, le 2026-12-06 : celle du Pokématos n'était « pas très belle »). Le Lac Colère tracé ici est aussi recopié,
décalé, dans la carte de Johto d'Or, Argent et Cristal (completion_gen2_carte.LAKE_OUTLINE).

Couleurs par indice de la palette : l'eau (les bleus de la mer, le bleu des routes de mer, le bleu d'une icône), le gris
sombre du bord des routes et des villes (incertain : l'avis de ses voisins, completion_gen2_carte.settle), le reste de la
terre (routes blanches et villes rouges comprises). Le cadre du Lac Colère (un rectangle de lieu posé sur le lac) devient
de l'eau (LAKE). La suite est celle de la carte de Hoenn (completion_gen3_carte.py : image prolongée, petites eaux
fermées comblées, simplifiée à un pixel) : chemin SVG en cases sur la sortie standard, à recopier dans
CompletionMaps.HgssLand (MonsutaPotaru/Services/Completion/CompletionMap.cs) ; la carte de Johto en montre sa partie.
"""
import struct
import sys

import completion_gen1_carte as gen1
import completion_gen2_carte as gen2
import completion_gen3_carte as gen3
import completion_rfvf_carte as rfvf

SIZE = (376, 160)  # la carte du Pokématos, en pixels
WATER = {7, 13, 37, 38, 39, 40}  # indices de la palette : mer, routes de mer, icône bleue
UNSURE = {16}  # le gris sombre du bord des routes et des villes
LAKE = (119, 23, 145, 41)  # Lac Colère : le cadre du lieu (cases 15 à 17, 3 à 4), x0, y0, x1, y1 en pixels


def tilemap(folder):
    """Indices de couleur de la carte zoomée (tilemap NSCR ligne par ligne, tuiles du PNG indexé)."""
    sheet = rfvf.indexed_png(f'{folder}/pgmap_gra_00000010.png')
    with open(f'{folder}/pgmap_gra_00000011.NSCR', 'rb') as f:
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
        cell_y, cell_x = divmod(t, width // 8)
        if tile_y * 8 + 7 >= len(sheet):
            continue
        for y in range(8):
            for x in range(8):
                image[cell_y * 8 + y][cell_x * 8 + x] = sheet[tile_y * 8 + (7 - y if flip_y else y)][tile_x * 8 + (7 - x if flip_x else x)]
    return image


def kind(index, x, y):
    """Eau (True), terre (False) ou incertain (None)."""
    if index in WATER or LAKE[0] <= x < LAKE[2] and LAKE[1] <= y < LAKE[3]:
        return True
    return None if index in UNSURE else False


def land(folder):
    """Terre (True) ou eau, pixel par pixel prolongé de la carte du Pokématos ; petites eaux fermées comblées."""
    image = tilemap(folder)
    width, height = SIZE
    grid = gen2.settle(gen3.padded([[kind(image[y][x], x, y) for x in range(width)] for y in range(height)]))
    for region in gen2.enclosed_seas(grid):  # moins de gen2.SMALL_SEA pixels
        for x, y in region:
            grid[y][x] = True
    return grid


if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    print(gen3.path(gen1.coast_loops(land(sys.argv[1]))))
