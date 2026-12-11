"""
Contour des terres d'Épée / Bouclier (complétion de la 8e génération) : Galar, l'Isolarmure, Couronneige.

Usage : python outils/completion_swsh_carte.py <image> <galar|isolarmure|couronneige> [--image <PNG>]

Pas de désassemblage, et la ROM Switch est chiffrée : la côte est retracée d'images modèles (hors dépôt, crédit dans le
README ; choix de l'utilisateur, 2026-12-11) :
- galar : le plan de Galar du guide officiel, sur Pokébip (guide des lieux d'Épée / Bouclier, « carte-galar.jpg »,
  1402 × 2079, à convertir d'abord en PNG avec le décodeur de Windows : pas de Pillow sur le poste) ; un scan : mer
  turquoise, terre verte, nuages et étiquettes blancs. La légende, à droite, et la marge blanche à gauche sont coupées ;
- isolarmure : la carte du jeu de l'Isolarmure, sur Pokébip (quête des Taupiqueur, « carte.png », 2694 × 2695) : mer bleu
  ciel unie ;
- couronneige : la carte du jeu de Couronneige, donnée par l'utilisateur (« couronneige.png », 950 × 1002, fond
  transparent ; dessinée en blocs, comme un plan) : la mer est le transparent, le cadre bleu-vert et la Mer Banquise
  (cyan, à droite, ses chemins de glace compris : SEA) ; les lacs et rivières, dans la terre, sont comblés (CLOSED) :
  le Lac Poké Ball est une zone de la carte, pas un trou.

**Une case = CELL pixels de l'image**, la case (0, 0) en haut à gauche de l'image (MAPS) : les cartes de CompletionMaps
(MonsutaPotaru/Services/Completion/CompletionMapGalar.cs) sont dans ces cases. L'image est d'abord réduite (SHRINK : un
pixel réduit = l'avis de la majorité des pixels sûrs de son carré, sinon tout irait trop lentement en Python).

Eau : les bleus ; incertains (le blanc des nuages, des étiquettes, de la neige et des bâtiments) : l'avis de leurs voisins
sûrs, de proche en proche (comme les icônes de Kalos, completion_xy_carte.py) ; puis petites eaux fermées comblées (lacs,
rivières) et côte lissée comme celle d'Unys (completion_bw_carte.py), sans rivières. Sortie : chemin SVG en cases
(« evenodd ») ; « --image » écrit aussi le masque terre / mer (pour le vérifier sur l'image).
"""
import sys

import completion_bw_carte as bw
import completion_gen1_carte as gen1
import completion_gen3_carte as gen3
import completion_sl_carte as sl
import completion_xy_carte as xy

# Par carte : pixels de l'image par case, réduction, partie gardée (x0, y0, x1, y1 en pixels de l'image ; le reste est de
# la mer), plus petite île ou plus petit lac gardé (en cases carrées ; en dessous, un reste de nuage ou d'étiquette).
MAPS = {
    'galar': (28, 4, (78, 0, 902, 2079), 3),
    'isolarmure': (80, 8, (0, 0, 2694, 2695), 0.2),
    'couronneige': (32, 2, None, 1),
}

# Étiquettes des villes du plan de Galar, posées sur la mer (hauteur de leur milieu, en pixels de l'image), à gauche
# (Corrifey, Old Chister, Kickenham, Greenbury, Paddoxton) et à droite (Winscor, Ludester, Smashings, Skifford, Motorby,
# Brasswick) : incertaines, leurs voisins décident (sinon des îlots).
# Rectangles de mer forcée (x0, y0, x1, y1 en pixels de l'image) : les chemins de glace de la Mer Banquise.
SEA = {
    'couronneige': [(650, 330, 950, 505)],
}

# Plus grande eau fermée comblée, en pixels de l'image réduite (sinon celle d'Unys : bw.CLOSED_SEA).
CLOSED = {
    'couronneige': 10 ** 9,
}

LABELS = {
    'galar': [(0, y - 26, 172, y + 26) for y in (716, 938, 1024, 1131, 2036)]
    + [(810, y - 26, 1402, y + 26) for y in (464, 807, 927, 1084, 1393, 1911)],
}


def kind(rgba):
    """1 eau, 0 terre, None : incertain (blanc, transparent)."""
    r, g, b = rgba[:3]
    if len(rgba) > 3 and rgba[3] < 128:
        return 1
    if min(r, g, b) > 185 or max(r, g, b) - min(r, g, b) < 30:
        return None  # blanc, gris (étiquettes des villes posées sur la mer, nuages, bâtiments)
    if b > r + 35 and b > g - 5 and g > r + 55:  # pas le sol enneigé gris-bleu du nord de Galar (g - r < 50)
        return 1
    return 0


def read_png(path):
    """Pixels d'un PNG, le canal alpha gardé (gen1.read_png le jette : le fond transparent de Couronneige est la mer)."""
    plain = gen1.pixel
    gen1.pixel = lambda values, color, palette: tuple(values) if color == 6 else plain(values, color, palette)
    try:
        return gen1.read_png(path)
    finally:
        gen1.pixel = plain


def shrunk(rows, factor, keep, labels=(), seas=()):
    """
    Image réduite de factor : chaque pixel réduit prend l'avis de la majorité des pixels sûrs de son carré ; hors de la
    partie gardée, de la mer ; sur une étiquette, incertain.
    """
    height, width = len(rows) // factor, len(rows[0]) // factor
    x0, y0, x1, y1 = keep or (0, 0, len(rows[0]), len(rows))
    grid = []
    for y in range(height):
        line = []
        for x in range(width):
            if any(a <= x * factor < c and b <= y * factor < d for a, b, c, d in labels):
                line.append(None)
                continue
            if any(a <= x * factor < c and b <= y * factor < d for a, b, c, d in seas):
                line.append(1)
                continue
            if not (x0 <= x * factor < x1 and y0 <= y * factor < y1):
                line.append(1)
                continue
            kinds = [kind(rows[y * factor + j][x * factor + i]) for j in range(factor) for i in range(factor)]
            sure = [v for v in kinds if v is not None]
            line.append(None if len(sure) * 4 < len(kinds) else int(sum(sure) * 2 > len(sure)))
        grid.append(line)
    return grid


def land_mask(kinds):
    """Terre (True) ou mer, image prolongée de gen3.PAD pixels (bords recopiés) ; côte lissée, sans rivières."""
    land = [[not v for v in line] for line in xy.guessed(kinds)]
    bw.fill_closed_seas(land)
    no_river = [[False] * len(land[0]) for _ in land]
    sea = bw.smoothed([[not v for v in line] for line in land], no_river)
    land = gen3.padded([[not v for v in line] for line in sea])
    bw.fill_closed_seas(land)
    return land


if __name__ == '__main__':
    if len(sys.argv) < 3 or sys.argv[2] not in MAPS:
        sys.exit(__doc__)
    cell, factor, keep, smallest = MAPS[sys.argv[2]]
    kinds = shrunk(read_png(sys.argv[1]), factor, keep, LABELS.get(sys.argv[2], ()), SEA.get(sys.argv[2], ()))
    bw.CLOSED_SEA = CLOSED.get(sys.argv[2], bw.CLOSED_SEA)
    bw.SIZE = (len(kinds[0]), len(kinds))
    gen3.CELL = cell / factor
    gen1.MIN_AREA = smallest * gen3.CELL ** 2
    mask = land_mask(kinds)
    if '--image' in sys.argv:
        pad = gen3.PAD
        sl.write_png(sys.argv[sys.argv.index('--image') + 1],
                     [[(60, 170, 60, 255) if v else (40, 110, 230, 255) for v in line[pad:-pad]] for line in mask[pad:-pad]], 1)
    print(bw.path(gen1.coast_loops(mask)))
