"""
Contour de la terre de la carte d'Unys de Noir / Blanc et de Noir 2 / Blanc 2, d'après la carte du jeu lue dans la ROM
de l'utilisateur.

Usage : python outils/completion_bw_carte.py <ROM de Pokémon Version Noire ou Blanche 2> [--lieux]

Noir / Blanc n'a pas de désassemblage : la carte (l'écran « Carte » et celui du Vol) est lue dans la cartouche française
de l'utilisateur (code IRBF, la même que pour completion_gen5.py ; hors dépôt), avec completion_gen5_rom.py. Noir 2 /
Blanc 2 (cartouche de Blanche 2, code IRDF) a les mêmes fichiers un numéro d'archive plus tôt (ARCHIVES) : fond a/0/8/4,
lieux a/0/8/5 (85 lieux), noms des lieux au fichier de textes 109 ; son fond peint est celui de Noir / Blanc, changé au
sud-ouest (Pavonnay, Amaillide, Ondes-sur-Mer) et à l'est (Papeloa). Pour Noir / Blanc :
- archive a/0/8/5 (celle que pokebw2 appelle ARCID_TOWNMAP_GRA en Noir 2 / Blanc 2 : `townmap_grh.c`) : palette étendue
  0 (NCLR, 16 palettes de 256 couleurs), tuiles 7 (NCGR en 256 couleurs, 704 tuiles) et tilemap 16 (NSCR de 256 × 256
  pixels, entrées de 16 bits : tuile sur 10 bits, retournements, palette sur 4 bits) : le fond peint de la carte, 256 × 168
  pixels (le reste est noir). Le calque des routes et des lieux (tuiles 5, tilemap 17) ne sert qu'à vérifier ;
- archive a/0/8/6 : la table des lieux de la carte (61 lieux de 27 nombres de 16 bits : zone, rayon, x, y en pixels du
  fond…, comme `townmap_data.h` de pokebw2) ; le nom d'un lieu est celui de sa zone (en-têtes a/0/1/2, 48 octets, nombre
  de 16 bits à l'octet 26 & 0x3FF : ligne du fichier de textes 89 de a/0/0/2). **Une case de la carte = 8 pixels** :
  le lieu (x, y) est au milieu de la case (x / 8, y / 8) de CompletionMaps.Unova (et Unova2). « --lieux » les écrit.

Eau : les bleus (b > r + 40 et b > g + 8) ; les traits sombres des ponts posés sur une rivière (de l'eau juste au-dessus
et juste en dessous) sont de l'eau ; les petites eaux fermées (reflets bleus des montagnes, anneau d'Heylink) de la terre.
Demandes de l'utilisateur (2026-12-07) : **rivières un peu plus larges** (l'eau fine, que l'ouverture 3 × 3 efface,
élargie de WIDEN pixels de chaque côté) et **côte lissée** (vote des 25 voisins, SMOOTH passes, puis tracé simplifié à
TOLERANCE pixel et angles arrondis par CHAIKIN passes de Chaikin ; les sommets hors de l'image, sur les bords recopiés,
restent : sinon les coins de la carte s'arrondissent). Sortie : chemin SVG en cases (« evenodd »), à recopier dans
CompletionMaps.UnovaLand ou Unova2Land (MonsutaPotaru/Services/Completion/CompletionMap.cs).
"""
import struct
import sys

import completion_gen1_carte as gen1
import completion_gen2_carte as gen2
import completion_gen3_carte as gen3
from completion_gen5_rom import Rom, narc, texts

SIZE = (256, 168)  # le fond peint, en pixels (le reste de la tilemap est noir)
WIDEN = 1  # pixels d'eau ajoutés de chaque côté d'une eau fine (les rivières)
SMOOTH = 2  # passes du vote des voisins
CHAIKIN = 2  # passes d'arrondi des angles
TOLERANCE = 1.0  # écart toléré par la simplification, en pixels
CLOSED_SEA = 250  # en pixels : en dessous, une eau fermée devient de la terre
# Archives de la carte (fond, table des lieux) et fichier de textes des noms de lieux (a/0/0/2), selon le jeu (code de la
# cartouche sans sa lettre de langue) : Noir / Blanc, Noir 2 / Blanc 2
A084, A085, A086 = 'a/0/8/4', 'a/0/8/5', 'a/0/8/6'
ARCHIVES = {'IRB': (A085, A086, 89), 'IRA': (A085, A086, 89),
            'IRE': (A084, A085, 109), 'IRD': (A084, A085, 109)}


def palette(data):
    """Couleurs d'un NCLR (BGR de 5 bits par composante)."""
    size, offset = struct.unpack_from('<II', data, 0x20)
    values = struct.unpack_from(f'<{size // 2}H', data, 0x18 + offset)
    return [((v & 31) * 255 // 31, (v >> 5 & 31) * 255 // 31, (v >> 10 & 31) * 255 // 31) for v in values]


def tiles(data):
    """Tuiles d'un NCGR en 256 couleurs : 64 indices chacune."""
    size, offset = struct.unpack_from('<II', data, 0x28)
    pixels = data[0x18 + offset:0x18 + offset + size]
    return [pixels[i:i + 64] for i in range(0, len(pixels), 64)]


def tilemap(data):
    """Entrées d'un NSCR de 256 pixels de large (32 tuiles par ligne)."""
    size, = struct.unpack_from('<I', data, 0x20)
    return struct.unpack_from(f'<{size // 2}H', data, 0x24)


def background(rom):
    """Le fond peint de la carte, en couleurs : lignes de SIZE[0] pixels."""
    members = narc(rom.file(ARCHIVES[rom.code[:3]][0]))
    colors, sheet, entries = palette(members[0]), tiles(members[7]), tilemap(members[16])
    width, height = SIZE
    image = [[(0, 0, 0)] * width for _ in range(height)]
    for cell in range(width // 8 * height // 8):
        entry = entries[cell]
        tile, bank = sheet[entry & 0x3FF], (entry >> 12) * 256
        flip_x, flip_y = entry >> 10 & 1, entry >> 11 & 1
        top, left = divmod(cell, width // 8)
        for y in range(8):
            row = image[top * 8 + y]
            for x in range(8):
                row[left * 8 + x] = colors[bank + tile[(7 - y if flip_y else y) * 8 + (7 - x if flip_x else x)]]
    return image


def is_water(rgb):
    r, g, b = rgb
    return b > r + 40 and b > g + 8


def clamped(grid, x, y):
    """Valeur d'un pixel, les bords recopiés au-delà."""
    return grid[min(max(y, 0), len(grid) - 1)][min(max(x, 0), len(grid[0]) - 1)]


def is_bridge(water, image, x, y):
    """Trait sombre d'un pont posé sur une rivière : de l'eau à 4 pixels au plus au-dessus et en dessous."""
    if water[y][x] or max(image[y][x]) >= 90:
        return False
    above = any(clamped(water, x, y - k) for k in range(1, 5))
    below = any(clamped(water, x, y + k) for k in range(1, 5))
    return above and below


def fill_closed_seas(land):
    """Les petites eaux fermées (qui ne touchent pas le bord) deviennent de la terre."""
    gen2.SMALL_SEA = CLOSED_SEA
    for region in gen2.enclosed_seas(land):
        for x, y in region:
            land[y][x] = True


def around(grid, x, y, radius):
    return [clamped(grid, x + i, y + j) for i in range(-radius, radius + 1) for j in range(-radius, radius + 1)]


def sea_mask(image):
    """Mer (True) pixel par pixel : bleus et ponts, petites eaux fermées comblées."""
    height, width = len(image), len(image[0])
    water = [[is_water(c) for c in line] for line in image]
    land = [[not (water[y][x] or is_bridge(water, image, x, y)) for x in range(width)] for y in range(height)]
    fill_closed_seas(land)
    return [[not v for v in line] for line in land]


def rivers(sea):
    """Eau fine (ce que l'ouverture 3 × 3 efface), élargie de WIDEN pixels de chaque côté."""
    height, width = len(sea), len(sea[0])
    eroded = [[all(around(sea, x, y, 1)) for x in range(width)] for y in range(height)]
    opened = [[any(around(eroded, x, y, 1)) for x in range(width)] for y in range(height)]
    thin = [[sea[y][x] and not opened[y][x] for x in range(width)] for y in range(height)]
    return [[any(around(thin, x, y, WIDEN)) for x in range(width)] for y in range(height)]


def smoothed(sea, river):
    """Vote des 25 voisins, SMOOTH fois ; les rivières élargies restent de l'eau."""
    height, width = len(sea), len(sea[0])
    sea = [[sea[y][x] or river[y][x] for x in range(width)] for y in range(height)]
    for _ in range(SMOOTH):
        sea = [[river[y][x] or sum(around(sea, x, y, 2)) >= 13 for x in range(width)] for y in range(height)]
    return sea


def land_mask(image):
    """Terre (True) ou mer, image prolongée de gen3.PAD pixels (bords recopiés)."""
    sea = sea_mask(image)
    sea = smoothed(sea, rivers(sea))
    land = gen3.padded([[not v for v in line] for line in sea])
    fill_closed_seas(land)
    return land


def chaikin(points):
    """Angles arrondis (Chaikin) ; un sommet hors de l'image (bords recopiés) reste tel quel."""
    width, height, pad = SIZE[0], SIZE[1], gen3.PAD

    def outside(p):
        return not (pad < p[0] < pad + width and pad < p[1] < pad + height)

    for _ in range(CHAIKIN):
        rounded = []
        for i, b in enumerate(points):
            a, c = points[i - 1], points[(i + 1) % len(points)]
            rounded += [b] if outside(b) else [(0.25 * a[0] + 0.75 * b[0], 0.25 * a[1] + 0.75 * b[1]),
                                               (0.75 * b[0] + 0.25 * c[0], 0.75 * b[1] + 0.25 * c[1])]
        points = rounded
    return points


def case(value):
    return f'{round((value - gen3.PAD) / gen3.CELL, 3):g}'


def path(loops):
    """Chemin SVG des côtes, en cases (à remplir en « evenodd » : un lac est un trou)."""
    parts = []
    for loop in (loop for loop in loops if gen1.area(loop) >= gen1.MIN_AREA):
        half = len(loop) // 2
        points = gen1.simplify(loop[:half + 1], TOLERANCE)[:-1] + gen1.simplify(loop[half:] + [loop[0]], TOLERANCE)[:-1]
        if len(points) >= 3:
            parts.append('M ' + ' L '.join(f'{case(x)} {case(y)}' for x, y in chaikin(points)) + ' Z')
    return ' '.join(parts)


def places(rom):
    """Lieux de la carte du jeu : (nom, x, y), en cases."""
    _, places_archive, names_file = ARCHIVES[rom.code[:3]]
    table = narc(rom.file(places_archive))[0]
    zones = narc(rom.file('a/0/1/2'))[0]
    names = texts(narc(rom.file('a/0/0/2'))[names_file])
    found = []
    for offset in range(0, len(table) - 53, 54):
        zone, _, x, y = struct.unpack_from('<4H', table, offset)
        name = names[struct.unpack_from('<H', zones, zone * 48 + 26)[0] & 0x3FF]
        found.append((name, x / 8, y / 8))
    return found


if __name__ == '__main__':
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    cartridge = Rom(sys.argv[1])
    if sys.argv[2:] == ['--lieux']:
        for place in places(cartridge):
            print('%s : %g ; %g' % place)
    else:
        print(path(gen1.coast_loops(land_mask(background(cartridge)))))
