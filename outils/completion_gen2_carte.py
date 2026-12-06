"""Contour de la terre de la carte de Johto (complétion d'Or, Argent et Cristal), d'après la forme de la carte de Johto de
HeartGold / SoulSilver.

Usage : python outils/completion_gen2_carte.py <image de Johto> <image de Johto et Kanto>   (les deux en PNG)

Deux images données par l'utilisateur, le 2026-12-05, hors dépôt :
- la carte de Johto (174 × 141 pixels) : le modèle. Ses routes, larges de 4 pixels, passent au milieu de cases de 8 pixels
  décalées d'un demi-pixel en x et de 2,5 pixels en y : case = ((x + 0,5) / 8, (y + 2,5) / 8). Elle s'arrête juste après
  Bourg Geon ;
- la carte de Johto et Kanto (2000 × 795 pixels, en WebP à convertir d'abord en PNG, par exemple avec le décodeur WebP de
  Windows), la première donnée : elle ne sert qu'à prolonger la terre à droite de la première, le long des Routes 27 et
  26 (choix de l'utilisateur). Même dessin, à une autre échelle : une case de la nouvelle grille = 0,904 case de 40 pixels
  de cette image en x, 0,9 en y (relevé sur les routes des deux images).

Chaque pixel est de la mer (le bleu de la mer, des routes de mer et du lac), de la terre (le vert, l'ocre... ; le blanc des
routes et le rouge des villes aussi), ou incertain (le gris des bords), qui prend l'avis de ses voisins, de proche en proche
(le bord d'une route de mer devient de la mer, celui d'une route de terre de la terre). Les petites eaux fermées (icônes)
deviennent de la terre ; l'eau du modèle autour du Lac Colère devient de la terre (sur le modèle, une grande île carrée
le remplit presque), et le lac est ajouté à la fin du chemin : celui de la carte du Pokématos de HeartGold / SoulSilver
(completion_hgss_carte.py), décalé pour venir au bout de la Route 43 (LAKE_OUTLINE ; demande de l'utilisateur, le
2026-12-06 : avant, une ellipse lisse). La Route 27 est
raccourcie de 3 cases (SPLICE). La suite est celle de la 1re génération
(completion_gen1_carte.py) : côtes en boucles, simplifiées, restes de moins de 16 pixels laissés. Le chemin SVG sort sur
la sortie standard, en cases, à recopier dans CompletionMaps.JohtoLand (MonsutaPotaru/Services/Completion/CompletionMap.cs).
"""
import sys

import completion_gen1_carte as gen1

CELL = 8  # pixels du modèle par case
OFFSET = (0.5, 2.5)  # décalage de la grille du modèle, en pixels
WIDTH = 216  # largeur de la terre tracée, en pixels du modèle (27 cases, au-delà de la Route 26)
# Route 27 raccourcie (demande de l'utilisateur : la carte était trop allongée) : à partir de la case 23 du modèle, la
# première image est lue 3 cases plus à droite ; la côte y est droite le long de la route, la coupure ne se voit pas.
SPLICE = (23, 3)
OLD_PIXELS = 40  # pixels de la première image par case de 40 pixels
TO_OLD = ((1 / 0.904, 0.04 / 0.904), (1 / 0.9, -0.04 / 0.9))  # case du modèle → case de la première image : a * c + b
LAKE = (15.5, 3.1, 1.95, 1.35)  # Lac Colère : centre (dans l'axe de la Route 43) et demi-axes d'une ellipse de rive à rive, en cases
LAKE_CLEAR = 1.3  # l'eau du modèle autour du lac (des filets autour de l'île) devient de la terre jusqu'à 1,3 fois l'ellipse
# Le Lac Colère de la carte du Pokématos de HeartGold / SoulSilver (sa boucle dans CompletionMaps.HgssLand), décalé de
# (-1 ; -0,9) case : son entrée, en bas, dans l'axe de la Route 43 (x = 15,5), le lac tout entier dans l'ellipse vidée.
LAKE_OUTLINE = [(16.5, 2.25), (17.375, 2.25), (18, 2.5), (18.625, 3.5), (18.625, 4.125), (18.125, 5.125), (17.75, 5.125),
                (17.25, 5.625), (16.875, 5.625), (16.875, 5.25), (16.5, 5.125), (16.125, 5.25), (16.125, 5.75), (15.875, 5.75),
                (14.875, 5.375), (14.5, 4.875), (14.5, 4.125), (14.875, 3.625), (14.875, 2.875), (15.875, 2.875)]
LAKE_SHIFT = (-1, -0.9)
SMALL_SEA = 80  # en pixels : en dessous, une eau fermée (bleu d'une icône, cascade des Chutes Tohjo) devient de la terre


def kind(rgb):
    """
    Mer (True), terre (False), ou rien de sûr (None : le gris des bords, autour des routes de terre comme de mer). Le
    blanc des routes et le rouge des villes sont de la terre (les routes de mer sont bleues).
    """
    r, g, b = rgb[:3]
    if max(r, g, b) - min(r, g, b) < 30:
        return False if r > 200 else None
    return b >= g and b > r + 60


def settle(grid):
    """Les pixels incertains prennent l'avis de leurs voisins sûrs, de proche en proche ; puis True = terre."""
    height, width = len(grid), len(grid[0])
    while any(v is None for line in grid for v in line):
        known = [line[:] for line in grid]
        for y in range(height):
            for x in range(width):
                if grid[y][x] is None:
                    near = [known[j][i] for j in range(y - 1, y + 2) for i in range(x - 1, x + 2)
                            if 0 <= j < height and 0 <= i < width and known[j][i] is not None]
                    if near:
                        grid[y][x] = 2 * sum(near) > len(near)
    return [[not sea for sea in line] for line in grid]


def old_land(rows, x, y):
    """Terre (True) dans la première image, au point du modèle (x, y) en pixels : bloc de 5 × 5 pixels à la majorité."""
    cx, cy = (x + 0.5 + OFFSET[0]) / CELL, (y + 0.5 + OFFSET[1]) / CELL
    if cx >= SPLICE[0]:
        cx += SPLICE[1]
    ox = (TO_OLD[0][0] * cx + TO_OLD[0][1]) * OLD_PIXELS
    oy = (TO_OLD[1][0] * cy + TO_OLD[1][1]) * OLD_PIXELS
    kinds = [kind(rows[j][i]) for j in range(int(oy) - 2, int(oy) + 3) for i in range(int(ox) - 2, int(ox) + 3)
             if 0 <= j < len(rows) and 0 <= i < len(rows[0])]
    return sum(k is False for k in kinds) >= sum(k is True for k in kinds)


def mask(model, old):
    """Terre (True) ou mer, pixel par pixel du modèle, prolongé à droite par la première image."""
    land = settle([[kind(p) for p in line] for line in model])
    for y, line in enumerate(land):
        line += [old_land(old, x, y) for x in range(len(line), WIDTH)]
    return fill_lakes(land)


def enclosed_seas(grid):
    """Petites eaux fermées (qui ne touchent pas le bord) : le bleu des icônes, les restes du lac."""
    height, width = len(grid), len(grid[0])
    seen, found = set(), []
    for start in ((x, y) for y in range(height) for x in range(width) if not grid[y][x]):
        if start in seen:
            continue
        seen.add(start)
        region, stack = [], [start]
        while stack:
            x, y = stack.pop()
            region.append((x, y))
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < width and 0 <= ny < height and not grid[ny][nx] and (nx, ny) not in seen:
                    seen.add((nx, ny))
                    stack.append((nx, ny))
        if len(region) < SMALL_SEA and not any(x in (0, width - 1) or y in (0, height - 1) for x, y in region):
            found.append(region)
    return found


def fill_lakes(grid):
    """
    Les petites eaux fermées en terre, et l'eau du Lac Colère aussi : le lac est ajouté au chemin à part (lake_path), pas
    pixel par pixel.
    """
    for region in enclosed_seas(grid):
        for x, y in region:
            grid[y][x] = True
    cx, cy, rx, ry = LAKE
    for y, line in enumerate(grid):
        for x in range(len(line)):
            px, py = (x + 0.5 + OFFSET[0]) / CELL, (y + 0.5 + OFFSET[1]) / CELL
            if ((px - cx) / rx) ** 2 + ((py - cy) / ry) ** 2 <= LAKE_CLEAR ** 2:
                line[x] = True
    return grid


def lake_path():
    """Le Lac Colère de HeartGold / SoulSilver, décalé : un trou dans la terre (remplissage « evenodd »)."""
    dx, dy = LAKE_SHIFT
    return 'M ' + ' L '.join(f'{round(x + dx, 4):g} {round(y + dy, 4):g}' for x, y in LAKE_OUTLINE) + ' Z'


def path(loops):
    """Chemin SVG des côtes, en cases du modèle (à remplir en « evenodd »)."""
    parts = []
    for loop in (loop for loop in loops if gen1.area(loop) >= gen1.MIN_AREA):
        half = len(loop) // 2
        points = (gen1.simplify(loop[:half + 1], gen1.TOLERANCE)[:-1]
                  + gen1.simplify(loop[half:] + [loop[0]], gen1.TOLERANCE)[:-1])
        if len(points) >= 3:
            parts.append('M ' + ' L '.join(f'{round((x + OFFSET[0]) / CELL, 4):g} {round((y + OFFSET[1]) / CELL, 4):g}'
                                           for x, y in points) + ' Z')
    return ' '.join(parts)


if __name__ == '__main__':
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    print(path(gen1.coast_loops(mask(gen1.read_png(sys.argv[1]), gen1.read_png(sys.argv[2])))) + ' ' + lake_path())
