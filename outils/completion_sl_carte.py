"""
Contour des îles d'Alola (complétions de Soleil et Lune), d'après la carte du jeu lue dans la ROM de l'utilisateur.

Usage : python outils/completion_sl_carte.py <ROM de Pokémon Soleil, Lune, Ultra-Soleil ou Ultra-Lune> [<île 1 à 5>]
        [--zones] [--image <PNG>]

Soleil / Lune n'a pas de désassemblage : la carte (l'écran du bas « Carte » du Motisma) est lue dans la ROM déchiffrée de
l'utilisateur (un .3ds, ou le dossier de sa RomFS ; hors dépôt), avec completion_gen6_rom.py :
- archive GARC a/2/3/4 (Ultra-Soleil / Ultra-Lune : a/2/3/8 ; l'outil prend celle qui a les îles), membre 0 : une
  archive de calques « ALYT » qui contient une archive SARC (noms en ASCII) ;
- timg/land_01.bflim à land_05.bflim : une île chacune (1 Mele-Mele, 2 Akala, 3 Ula-Ula, 4 Poni, 5 Paradis Æther),
  256 × 256 pixels en ETC1A4 (format 11 du BFLIM : blocs de 4 × 4 pixels de 64 bits, précédés de leur canal alpha de
  4 bits, rangés par tuiles de 8 × 8 ; dimensions et format dans le bloc « imag » à la fin du fichier). L'île est une vue
  de dessus du terrain en 3D, posée sur une carte de mer bleu nuit (le reste est transparent). **L'image est transposée**
  (lignes et colonnes échangées, comme toutes les textures de la 3DS) : vérifié sur les cartes du jeu de Poképédia
  (« Localisation … USUL ») ;
- blyt/TownMap_MAP_LOW_000.bflyt et timg/zone_mask_XX_YY.bflim : les zones que le jeu entoure quand on choisit un lieu
  (masques de 128 × 128 pixels, transposés aussi, posés au milieu du volet « mask_XX_YY », en pixels depuis le milieu de
  l'île, y vers le haut). « --zones » les écrit (milieu et bornes, en pixels de l'image remise droite).

**Une case de la carte = 8 pixels** de l'image remise droite (CELL) : la case (0, 0) de CompletionMaps.MeleMele, Akala,
UlaUla et Poni est le coin haut gauche de l'image.

Eau : la mer bleu nuit de la carte et son cadre (b > r + 40 et b > g + 8), les lagons clairs, et tout ce qui est
transparent ; le reste (herbe, roche, sable, villes, neige du Mont Lanakila) est de la terre. Les petites eaux fermées
deviennent de la terre, puis la côte est lissée comme celle d'Unys (completion_bw_carte.py). Sortie : chemin SVG en cases
(« evenodd »), à recopier dans CompletionMaps (MonsutaPotaru/Services/Completion/CompletionMap.cs) ; « --image » écrit
aussi l'île remise droite, agrandie 4 fois, en PNG (pour placer les lieux).
"""
import struct
import sys
import zlib

import completion_bw_carte as bw
import completion_gen1_carte as gen1
import completion_gen3_carte as gen3
import completion_xy_carte as xy
from completion_gen6_rom import RomFS, garc, lz11

ARCHIVES = ('a/2/3/4', 'a/2/3/8')  # Soleil / Lune, Ultra-Soleil / Ultra-Lune
CELL = 8  # pixels de l'image par case
ISLANDS = {1: 'Mele-Mele', 2: 'Akala', 3: 'Ula-Ula', 4: 'Poni', 5: 'Paradis Æther'}


def sarc(data):
    """Fichiers de l'archive SARC contenue dans un calque ALYT : {nom: contenu}."""
    s = data[data.find(b'SARC'):]
    header, data_start = struct.unpack_from('<H', s, 4)[0], struct.unpack_from('<I', s, 0xC)[0]
    count = struct.unpack_from('<H', s, header + 6)[0]
    entries = header + 0xC
    names = entries + 16 * count + 8
    files = {}
    for i in range(count):
        _, attributes, start, end = struct.unpack_from('<IIII', s, entries + 16 * i)
        name_start = names + (attributes & 0xFFFFFF) * 4
        files[s[name_start:s.index(b'\0', name_start)].decode()] = s[data_start + start:data_start + end]
    return files


def bflim(data):
    """Image d'un BFLIM en ETC1A4, remise droite (transposée) : [y][x] = (r, g, b, alpha)."""
    width, height, _, kind = struct.unpack_from('<HHHB', data, len(data) - 0x28 + 0x1C)
    assert kind == 11, f'format {kind} : pas ETC1A4'
    image = [[(0, 0, 0, 0)] * width for _ in range(height)]
    p = 0
    for tile_y in range(0, height, 8):
        for tile_x in range(0, width, 8):
            for block_x, block_y in ((0, 0), (4, 0), (0, 4), (4, 4)):
                alpha = struct.unpack_from('<Q', data, p)[0]
                pixels = xy.block(struct.unpack_from('<Q', data, p + 8)[0])
                p += 16
                for y in range(4):
                    for x in range(4):
                        a = (alpha >> (4 * (x * 4 + y))) & 15
                        image[tile_y + block_y + y][tile_x + block_x + x] = (*pixels[y][x], a * 17)
    return [list(line) for line in zip(*image)]


def town_map(rom):
    """Fichiers du calque de la carte (membre 0 de l'archive du jeu qui a les îles, compressé en LZ11 ou non)."""
    for archive in ARCHIVES:
        data = garc(rom.read(archive))[0]
        files = sarc(lz11(data) if data[:1] == b'\x11' else data)
        if 'timg/land_01.bflim' in files:
            return files
    sys.exit('Carte introuvable : ni Soleil / Lune, ni Ultra-Soleil / Ultra-Lune.')


def is_sea(rgba):
    r, g, b, a = rgba
    return a < 128 or (b > r + 40 and b > g + 8)


def land_mask(image):
    """Terre (True) ou mer, image prolongée de gen3.PAD pixels (bords recopiés) ; côte lissée, sans rivières."""
    land = [[not is_sea(c) for c in line] for line in image]
    bw.fill_closed_seas(land)
    no_river = [[False] * len(land[0]) for _ in land]
    sea = bw.smoothed([[not v for v in line] for line in land], no_river)
    land = gen3.padded([[not v for v in line] for line in sea])
    bw.fill_closed_seas(land)
    return land


def zones(files, island):
    """Zones du jeu de l'île : (numéro, milieu x, y, bornes), en pixels de l'image remise droite."""
    layout = files['blyt/TownMap_MAP_LOW_000.bflyt']
    p, count = struct.unpack_from('<H', layout, 6)[0], struct.unpack_from('<H', layout, 0x10)[0]
    centres = {}
    for _ in range(count):
        magic, size = layout[p:p + 4], struct.unpack_from('<I', layout, p + 4)[0]
        if magic == b'pic1':
            name = layout[p + 0x0C:p + 0x24].split(b'\0')[0].decode()
            centres[name] = struct.unpack_from('<ff', layout, p + 0x2C)
        p += size
    found = []
    for number in range(1, 17):
        name = f'timg/zone_mask_{island:02d}_{number:02d}.bflim'
        if name not in files:
            continue
        x, y = centres[f'mask_{island:02d}_{number:02d}']
        mask = bflim(files[name])
        height, width = len(mask), len(mask[0])  # 128 × 128 en Soleil / Lune, d'autres tailles en Ultra
        points = [(128 + x - width // 2 + i, 128 - y - height // 2 + j) for j in range(height) for i in range(width)
                  if mask[j][i][3] > 128]
        xs, ys = [q[0] for q in points], [q[1] for q in points]
        found.append((number, sum(xs) / len(xs), sum(ys) / len(ys), min(xs), max(xs), min(ys), max(ys)))
    return found


def write_png(path, image, scale=4):
    rows = b''.join(b'\0' + bytes(v for c in line for _ in range(scale) for v in (c[:3] if c[3] else (255, 255, 255)))
                    for line in image for _ in range(scale))
    height, width = len(image) * scale, len(image[0]) * scale

    def chunk(kind, body):
        return struct.pack('>I', len(body)) + kind + body + struct.pack('>I', zlib.crc32(kind + body))

    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(rows, 6)) + chunk(b'IEND', b''))


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    files = town_map(RomFS(sys.argv[1]))
    chosen = [int(a) for a in sys.argv[2:3] if a.isdigit()] or [1, 2, 3, 4]
    for island in chosen:
        image = bflim(files[f'timg/land_{island:02d}.bflim'])
        if '--zones' in sys.argv:
            for zone in zones(files, island):
                print('%d : %.0f ; %.0f (x %d-%d, y %d-%d)' % zone)
            continue
        if '--image' in sys.argv:
            write_png(sys.argv[sys.argv.index('--image') + 1], image)
        bw.SIZE = (len(image[0]), len(image))
        gen3.CELL = CELL
        print(f'// {ISLANDS[island]}')
        print(bw.path(gen1.coast_loops(land_mask(image))))
