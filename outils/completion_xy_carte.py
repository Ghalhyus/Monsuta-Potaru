"""
Contour de la terre de la carte de Kalos (complétions de X et Y) ou de Hoenn (Rubis Oméga et Saphir Alpha), d'après la
carte du jeu lue dans la ROM de l'utilisateur.

Usage : python outils/completion_xy_carte.py <ROM de Pokémon X, Y, Rubis Oméga ou Saphir Alpha> [--lieux]

X / Y n'a pas de désassemblage : la carte (l'écran du bas « Carte ») est lue dans la ROM déchiffrée de l'utilisateur
(un .3ds, ou le dossier de sa RomFS ; hors dépôt), avec completion_gen6_rom.py :
- archive GARC a/0/6/9, membre 0 : une archive darc (noms en UTF-16) des écrans de la carte ;
- townmap_bg1.bclim : le fond de la carte, 320 × 210 pixels, en ETC1 (format 10 ; 11 : ETC1A4, avec un canal alpha de
  4 bits) : blocs de 4 × 4 pixels de 64 bits, rangés par tuiles de 8 × 8 (quatre blocs) ; dimensions et format dans le
  bloc « imag » à la fin du fichier. Les routes et les icônes des lieux sont **peintes sur le fond** ;
- townmap_lower.bclyt : le calque ; chaque volet « bnd1 » est un lieu ou un morceau de route, aux coordonnées
  (x, y) depuis le centre de la carte, y vers le haut : pixel (x + 160, 105 − y). Les noms des volets sont des numéros en
  base 36, pas des noms de lieux (les noms sont retrouvés d'après les routes que Poképédia décrit). **Une case de la carte
  = 10 pixels** : 32 × 21 cases, CompletionMaps.Kalos montrée en entier. « --lieux » écrit les volets (milieu et taille),
  en cases.

Rubis Oméga / Saphir Alpha (le jeu est reconnu aux fichiers de la ROM : MAPS) : la carte du PokéNav, archive a/0/6/7 ;
poke_navi_map.bclim, 380 × 270 pixels en ETC1, **sans icônes peintes** (les routes y sont des bandes plus claires, la côte
un trait blanc) ; calque map_lower.bclyt, volets « bnd1 » depuis le centre de la carte : pixel (x + 190, 135 − y). **Une
case = 11 pixels**, à partir du pixel (1, 5) (la grille des volets, celle de la carte de Rubis / Saphir avec un peu plus
de place au sud) : l'image est d'abord coupée de ces pixels, la case (0, 0) de CompletionMaps.OmegaRubyHoenn est donc
celle du jeu.

Eau : les bleus (b > r + 40 et b > g + 8). Le reste est de la terre, sauf les pixels gris, sombres ou orange (routes et
icônes peintes sur le fond) : ceux-là, et 2 pixels autour (sinon l'icône de la Baie Azur devient un îlot), prennent l'avis
de leurs voisins sûrs, de proche en proche. Les petites eaux fermées deviennent de la terre, puis la côte est lissée comme
celle d'Unys (completion_bw_carte.py). Pas de rivières : la carte n'a que des ruisseaux d'un pixel, que la compression
ETC1 casse en morceaux. Sortie : chemin SVG en cases (« evenodd »), à recopier dans CompletionMaps.KalosLand ou
OrasHoennLand (MonsutaPotaru/Services/Completion/CompletionMap.cs).
"""
import struct
import sys
from collections import namedtuple

import completion_bw_carte as bw
import completion_gen1_carte as gen1
import completion_gen3_carte as gen3
from completion_gen6_rom import RomFS, garc, lz11

# Carte d'un jeu : archive (membre 0 : un darc), fond, calque, pixels par case, centre des volets du calque (pixel),
# premier pixel de la case (0, 0)
TownMap = namedtuple('TownMap', 'archive background layout cell centre origin')
MAPS = [TownMap('a/0/6/9', 'townmap_bg1.bclim', 'townmap_lower.bclyt', 10, (160, 105), (0, 0)),  # X / Y
        TownMap('a/0/6/7', 'poke_navi_map.bclim', 'map_lower.bclyt', 11, (190, 135), (1, 5))]  # Rubis Oméga / Saphir Alpha
UNSURE = 2  # pixels autour d'une route ou d'une icône qui prennent aussi l'avis des voisins
# Décalages de la table des modificateurs ETC1
MODIFIERS = [(2, 8), (5, 17), (9, 29), (13, 42), (18, 60), (24, 80), (33, 106), (47, 183)]


def darc(data):
    """Fichiers d'une archive darc : {nom: contenu}."""
    data = data[data.find(b'darc'):]
    table = struct.unpack_from('<I', data, 0x10)[0]
    count = struct.unpack_from('<I', data, table + 8)[0]
    names = table + 12 * count
    files = {}
    for i in range(count):
        name_offset, offset, size = struct.unpack_from('<III', data, table + 12 * i)
        if name_offset >> 24:  # dossier
            continue
        start = end = names + name_offset
        while data[end:end + 2] != b'\0\0':
            end += 2
        files[data[start:end].decode('utf-16le')] = data[offset:offset + size]
    return files


def clamp(value):
    return min(max(value, 0), 255)


def base_colors(high):
    """Les deux couleurs de base d'un bloc ETC1 (mode différentiel ou individuel)."""
    def differential(shift):  # 5 bits, et un écart de 3 bits signé pour la seconde
        first = high >> shift & 0x1F
        delta = high >> (shift - 3) & 7
        second = first + (delta - 8 if delta >= 4 else delta)
        return first << 3 | first >> 2, second << 3 | second >> 2

    def individual(shift):  # 4 bits chacune
        return (high >> (shift + 4) & 0xF) * 17, (high >> shift & 0xF) * 17

    if high >> 1 & 1:
        channels = [differential(shift) for shift in (27, 19, 11)]
    else:
        channels = [individual(shift) for shift in (24, 16, 8)]
    return tuple(c[0] for c in channels), tuple(c[1] for c in channels)


def block(word):
    """Les 4 × 4 pixels d'un bloc ETC1 : [y][x] = (r, g, b)."""
    low, high = word & 0xFFFFFFFF, word >> 32
    first, second = base_colors(high)
    tables = (high >> 5 & 7, high >> 2 & 7)
    out = [[None] * 4 for _ in range(4)]
    for x in range(4):
        for y in range(4):
            i = x * 4 + y
            half = y >= 2 if high & 1 else x >= 2
            small, large = MODIFIERS[tables[half]]
            modifier = (small, large, -small, -large)[(low >> i & 1) | (low >> (16 + i) & 1) << 1]
            out[y][x] = tuple(clamp(c + modifier) for c in (second if half else first))
    return out


def power_of_two(value):
    size = 8
    while size < value:
        size *= 2
    return size


def bclim(data):
    """Image d'un BCLIM en ETC1 ou ETC1A4 : [y][x] = (r, g, b), alpha ignoré."""
    width, height, kind = struct.unpack_from('<HHI', data, len(data) - 0x28 + 0x1C)
    assert kind in (10, 11), f'format {kind} : ni ETC1 ni ETC1A4'
    full_width, full_height = power_of_two(width), power_of_two(height)
    image = [[(0, 0, 0)] * full_width for _ in range(full_height)]
    p = 0
    for tile_y in range(0, full_height, 8):
        for tile_x in range(0, full_width, 8):
            for block_x, block_y in ((0, 0), (4, 0), (0, 4), (4, 4)):
                p += 8 if kind == 11 else 0  # canal alpha
                pixels = block(struct.unpack_from('<Q', data, p)[0])
                p += 8
                for y in range(4):
                    image[tile_y + block_y + y][tile_x + block_x:tile_x + block_x + 4] = pixels[y]
    return [line[:width] for line in image[:height]]


def town_map(rom):
    """Carte du jeu (MAPS) et fichiers de son darc : celle dont l'archive contient le fond."""
    for game in MAPS:
        data = lz11(garc(rom.read(game.archive))[0])
        if b'darc' in data:
            files = darc(data)
            if game.background in files:
                return game, files
    sys.exit('Carte introuvable : ni X / Y, ni Rubis Oméga / Saphir Alpha.')


def kind(rgb):
    """1 eau, 0 terre, None : route ou icône peinte sur le fond (gris, sombre ou orange)."""
    r, g, b = rgb
    if b > r + 40 and b > g + 8:
        return 1
    if max(rgb) - min(rgb) < 30 or max(rgb) < 70 or (r > 150 and g < 120 and b < 80):
        return None
    return 0


def sure(image):
    """Eau ou terre de chaque pixel, None près des routes et des icônes (UNSURE pixels autour)."""
    height, width = len(image), len(image[0])
    kinds = [[kind(c) for c in line] for line in image]
    painted = [[v is None for v in line] for line in kinds]
    return [[None if any(bw.around(painted, x, y, UNSURE)) else kinds[y][x] for x in range(width)]
            for y in range(height)]


def guessed(kinds):
    """Les pixels incertains prennent l'avis de la majorité de leurs voisins sûrs, de proche en proche."""
    height, width = len(kinds), len(kinds[0])
    while any(v is None for line in kinds for v in line):
        known = [line[:] for line in kinds]
        for y in range(height):
            for x in range(width):
                if kinds[y][x] is None:
                    near = [v for v in bw.around(kinds, x, y, 1) if v is not None]
                    if near:
                        known[y][x] = 1 if sum(near) * 2 > len(near) else 0
        kinds = known
    return kinds


def land_mask(image):
    """Terre (True) ou mer, image prolongée de gen3.PAD pixels (bords recopiés) ; côte lissée, sans rivières."""
    land = [[not v for v in line] for line in guessed(sure(image))]
    bw.fill_closed_seas(land)
    no_river = [[False] * len(land[0]) for _ in land]
    sea = bw.smoothed([[not v for v in line] for line in land], no_river)
    land = gen3.padded([[not v for v in line] for line in sea])
    bw.fill_closed_seas(land)
    return land


def places(game, layout):
    """Volets « bnd1 » du calque : (nom, x, y du milieu, largeur, hauteur), en cases de la carte."""
    p = struct.unpack_from('<H', layout, 6)[0]
    found = []
    while p < len(layout):
        magic, size = layout[p:p + 4], struct.unpack_from('<I', layout, p + 4)[0]
        if magic == b'bnd1':
            pane = layout[p + 8:p + size]
            name = pane[4:0x14].split(b'\0')[0].decode()
            values = struct.unpack_from('<10f', pane, 0x1C)
            x, y, width, height = values[0], values[1], values[8], values[9]
            (cx, cy), (ox, oy), cell = game.centre, game.origin, game.cell
            found.append((name, (cx + x - ox) / cell, (cy - y - oy) / cell, width / cell, height / cell))
        p += size
    return found


if __name__ == '__main__':
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    town, files = town_map(RomFS(sys.argv[1]))
    if sys.argv[2:] == ['--lieux']:
        for place in places(town, files[town.layout]):
            print('%s : %g ; %g (%g x %g)' % place)
    else:
        left, top = town.origin
        background = [line[left:] for line in bclim(files[town.background])[top:]]
        bw.SIZE = (len(background[0]), len(background))
        gen3.CELL = town.cell
        print(bw.path(gen1.coast_loops(land_mask(background))))
