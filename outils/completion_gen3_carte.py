"""Contour de la terre de la carte de Hoenn (complétions de Rubis, Saphir et Émeraude), d'après la carte de Hoenn de
Rubis / Saphir.

Usage : python outils/completion_gen3_carte.py <image de la carte>   (en PNG)

L'image est celle que l'utilisateur a donnée comme modèle, le 2026-12-06 (hors dépôt) : la carte du jeu entière, 256 ×
160 pixels en cases de 8 pixels (32 × 20 cases), agrandie à 2000 × 1241 avec un trait fin autour de chaque pixel
d'origine (en WebP : la convertir d'abord en PNG avec le décodeur de Windows). Le script retrouve ces traits (creux fins de
la luminosité moyenne de chaque ligne et de chaque colonne) et lit le milieu de chaque pixel d'origine. Ses cases sont
celles de CompletionMaps.Hoenn : une case de la carte = 8 pixels d'origine, sans décalage (celles de
sRegionMap_MapSectionLayout de pokeemerald, décalées d'une case à droite et de deux en bas).

Les couleurs sont bruitées (compression) : chaque pixel est de la mer (bleu : la mer rayée, les routes de mer, le bleu
sombre autour d'Atalanopolis), de la terre (les verts, l'ocre des routes, le beige des plages), ou incertain (rouge et
blanc des icônes des villes, gris de leur bord, rouge du cadre ajouté par l'utilisateur), qui prend l'avis de ses voisins
de proche en proche (completion_gen2_carte.settle) ; le bleu des icônes des petites villes, plus sombre que la mer, aussi
(Village Myokara, posé au bord de son île, la coupait en deux). Le cadre « HOENN » en haut à droite est de la mer. Les petites eaux
fermées (le bleu des icônes des petites villes) deviennent de la terre. L'image est prolongée de quelques pixels de chaque
côté (bords recopiés) : la terre coupée par le bord de l'image continue jusqu'au bord de la carte. La suite est celle de
la 1re génération (completion_gen1_carte.py), simplifiée à un pixel près (à 0,5, les marches des pixels se voyaient trop : demande de l'utilisateur) :
le chemin SVG sort sur la sortie standard, en cases.

Ce tracé ne sert plus depuis le 2026-12-08 : Rubis, Saphir et Émeraude ont pris la carte du PokéNav de Rubis Oméga
(CompletionMaps.HoennLand, par completion_xy_carte.py ; demande de l'utilisateur). Le script reste pour ses fonctions
(padded, PAD, CELL), dont se servent completion_bw_carte.py et completion_xy_carte.py.
"""
import sys

import completion_gen1_carte as gen1
import completion_gen2_carte as gen2

CELL = 8  # pixels d'origine par case
TOLERANCE = 1.0  # écart toléré par la simplification, en pixels d'origine
PAD = 8  # pixels ajoutés de chaque côté, bords recopiés
TITLE = (168, 0, 242, 34)  # cadre « HOENN » (x0, y0, x1, y1 en pixels d'origine) : de la mer


def native(rows):
    """Pixels d'origine de la grande image : le milieu de chaque case entre deux traits de la grille."""
    lum = [[sum(p[:3]) for p in line] for line in rows]
    cols = grid_lines([sum(lum[y][x] for y in range(len(rows))) / len(rows) for x in range(len(rows[0]))])
    lines = grid_lines([sum(line) / len(line) for line in lum])
    return [[rows[(y0 + y1) // 2][(x0 + x1) // 2][:3] for x0, x1 in zip(cols, cols[1:])] for y0, y1 in zip(lines, lines[1:])]


def grid_lines(profile):
    """Traits de la grille : creux fins (plus sombres qu'à 2 pixels de chaque côté), à 4 pixels au moins les uns des autres."""
    depth = [profile[i] - (profile[max(i - 2, 0)] + profile[min(i + 2, len(profile) - 1)]) / 2 for i in range(len(profile))]
    chosen = []
    for i in sorted(range(len(depth)), key=lambda i: depth[i]):
        if depth[i] > -8:
            break
        if all(abs(i - c) > 4 for c in chosen):
            chosen.append(i)
    return sorted(chosen)


def kind(rgb, x, y):
    """Mer (True), terre (False), ou rien de sûr (None : icônes, cadre rouge)."""
    r, g, b = rgb
    if TITLE[0] <= x < TITLE[2] and TITLE[1] <= y < TITLE[3]:
        return True
    if r > 170 and g < 130 or min(r, g, b) > 200 or max(r, g, b) - min(r, g, b) < 30:
        return None  # rouge des villes et du cadre, blanc des reflets, gris des bords
    if r < 60 and g + 30 < b < 180:
        return None  # bleu des icônes des petites villes (plus sombre que le bleu sombre de la mer)
    return b > r + 40 and b >= g


def padded(grid):
    """La grille prolongée de PAD pixels de chaque côté, en recopiant ses bords."""
    height, width = len(grid), len(grid[0])
    return [[grid[min(max(y - PAD, 0), height - 1)][min(max(x - PAD, 0), width - 1)] for x in range(width + 2 * PAD)]
            for y in range(height + 2 * PAD)]


def land_mask(pixels):
    """Terre (True) ou mer, pixel par pixel d'origine prolongé ; petites eaux fermées comblées."""
    land = gen2.settle(padded([[kind(p, x, y) for x, p in enumerate(line)] for y, line in enumerate(pixels)]))
    for region in gen2.enclosed_seas(land):  # moins de gen2.SMALL_SEA pixels
        for x, y in region:
            land[y][x] = True
    return land


def path(loops):
    """Chemin SVG des côtes, en cases (à remplir en « evenodd » : un lac est un trou)."""
    parts = []
    for loop in (loop for loop in loops if gen1.area(loop) >= gen1.MIN_AREA):
        half = len(loop) // 2
        points = gen1.simplify(loop[:half + 1], TOLERANCE)[:-1] + gen1.simplify(loop[half:] + [loop[0]], TOLERANCE)[:-1]
        if len(points) >= 3:
            parts.append('M ' + ' L '.join(f'{(x - PAD) / CELL:g} {(y - PAD) / CELL:g}' for x, y in points) + ' Z')
    return ' '.join(parts)


if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    print(path(gen1.coast_loops(land_mask(native(gen1.read_png(sys.argv[1]))))))
