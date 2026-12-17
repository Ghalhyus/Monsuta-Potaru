"""
Cartes d'Écarlate / Violet (complétion de la 9e génération) : Paldea, Septentria (Le Masque Turquoise) et le
Terra-Dôme (Le Disque Indigo).

Usage : python outils/completion_sv_carte.py <dossier> [--images]

Pas de désassemblage, et la ROM Switch est chiffrée : les cartes sont retracées de captures de la carte du jeu, vues
de dessus, données par l'utilisateur (hors dépôt, crédit dans le README ; choix de l'utilisateur, 2026-12-17), à mettre
dans <dossier> en PNG (les captures sont en WebP : les convertir avec le décodeur de Windows, PowerShell,
BitmapDecoder puis PngBitmapEncoder ; pas de Pillow sur le poste) :
- paldea.png (1024 × 1024) : mer turquoise unie (la mer profonde du nord-est hachurée plus sombre), terre peinte
  (herbe, falaises, neige bleu clair du Mont Nappé, fond gris hachuré du Cratère) ;
- septentria.png (1200 × 1200) : pas de mer (lacs et rivières bleu-gris), la partie jouable entourée de forêt (hors
  jeu) ;
- terra-dome.png : pas utilisée par l'outil, le dôme est un disque coupé en quatre (ses biomes), dessiné tel quel.

**Une case = CELL pixels de l'image** (Paldea : 24, Septentria : 30), la case (0, 0) en haut à gauche de l'image :
les cartes de CompletionMaps (MonsutaPotaru/Services/Completion/CompletionMapPaldea.cs) sont dans ces cases.

Côte de Paldea : comme completion_swsh_carte.py (image réduite, eau = turquoise, petites eaux fermées comblées : les
rivières ; le Lac Asrol et le bassin de Mesaledo restent des trous ; côte lissée), en un seul chemin (un lac dans un
autre chemin serait une tache de terre). Septentria : un carré de terre, ses grands lacs et rivières en trous, les
petites mares comblées ; ses zones le couvrent tout entier, forêt du pourtour comprise (demande de l'utilisateur).

Zones (placées par l'utilisateur sur un brouillon, d'après les voisins de chaque lieu du guide des lieux de Pokébip,
« À proximité ») : chaque pixel va à la zone de la graine la plus proche (SEEDS, plusieurs par zone), mer comprise
(une zone ouverte est coupée à la côte) ; le Cratère est un disque, la Zone Zéro le fond gris dedans (posée sur lui,
comme une île dans son lac, à une demi-case au moins du bord du disque). Les limites entre deux zones sont des
chaînes communes (aucun trou, aucun chevauchement) : tirées du découpage, recalées sur le milieu des rivières proches
(pixels d'eau dans la terre), lissées (Chaikin) et simplifiées (Douglas-Peucker) ; leurs bouts (où trois zones se
rejoignent) ne bougent pas. Le nom d'une zone (1,5 fois plus grand : CompletionMap.LargerNames) va au point de sa terre
le plus loin de ses bords où il tient tout entier sans couvrir une ville, son nom ni une pastille (lus dans
CompletionMapPaldea.cs) ; celui d'une mer, au point le plus près de son repère où tout son nom tient en mer.

Sortie : un fichier de fragments C# (<dossier>/paldea.cs.txt, septentria.cs.txt, terra-dome.cs.txt) à recopier :
côte (chaînes de 105 caractères au plus), puis un appel Area(...) / SeaArea(...) par zone, son nom posé (with {
LabelX, LabelY }). « --images » écrit aussi le découpage (zones-*.png) pour le vérifier sur l'image.
"""
import math
import os
import re
import sys
from collections import deque

import completion_bw_carte as bw
import completion_gen1_carte as gen1
import completion_gen3_carte as gen3
import completion_sl_carte as sl
import completion_swsh_carte as sw

# ---------- Paldea ----------

PALDEA_CELL, PALDEA_FACTOR = 24, 2
# Partie montrée (x0, y0, x1, y1, en cases) ; à gauche, de la mer pour le nom de la Mer de l'Ouest (en grand)
PALDEA_SHOWN = (-4, 4, 42, 42)

# Graines des zones (en cases), d'après le brouillon validé par l'utilisateur (2026-12-17).
PALDEA_SEEDS = {
    'Forêt Toastée': [(6, 8.5), (9, 7.5), (10.5, 8.3), (5, 9.3)],
    'Lac Asrol': [(8, 12), (11, 13), (5, 13), (12, 11.5), (8, 15.5), (4, 15), (12.5, 14.5), (3.5, 11)],
    'Zone Nord nº 3': [(19, 6.3), (18, 7), (20, 6.5)],
    'Mont Nappé': [(13.5, 8.3), (15, 10.5), (15, 9), (19, 10), (22, 8.5), (25, 8.5), (23, 13), (19, 14), (26, 13),
                   (22, 16.5), (16, 13), (27.5, 9.5), (25, 16.5), (17.5, 16)],
    'Zone Nord nº 1': [(29.5, 12), (31, 14.5), (32, 12.3), (29.8, 16)],
    'Zone Nord nº 2': [(35, 13), (35.5, 16.5), (33, 16.7)],
    'Bosquet Tagué': [(27, 19), (28, 18.3), (26.3, 20)],
    'Zone Est nº 3': [(30.5, 20), (33, 19.8), (36, 20), (30, 22.5), (33, 22.8), (28.5, 22.8)],
    'Zone Est nº 2': [(30, 25.6), (33, 26), (28, 25.2), (35.2, 22.5), (35.5, 26.5)],
    'Zone Est nº 1': [(31, 28.3), (34, 28.5), (36.8, 29), (33, 31), (35, 32), (29, 28)],
    'Zone Sud nº 3': [(23, 30), (26, 30), (28, 31.5), (24, 32.5), (25.5, 28)],
    'Zone Sud nº 5': [(28.5, 34.5), (31, 34), (26, 35.5)],
    'Zone Sud nº 1': [(20, 35), (22, 37), (25, 38), (19, 38.5), (27, 37.5), (20.5, 40.3)],
    'Zone Sud nº 4': [(12, 36), (15, 37), (16.5, 35.3), (10.5, 38.5)],
    'Zone Sud nº 6': [(5, 37), (7.5, 39), (4, 34.5), (8, 36.5)],
    'Zone Sud nº 2': [(12, 30.5), (14, 32.5), (10, 33), (16, 30), (13, 28.8), (16.5, 33)],
    'Zone Ouest nº 1': [(4, 27), (7, 26), (10, 26), (4, 30), (7, 30), (12, 26.2), (9, 29.5)],
    'Désert Rôtissable': [(5, 22), (8, 22), (10, 21), (3.6, 23.5)],
    'Zone Ouest nº 2': [(5, 18), (8, 18), (11, 18), (3.5, 19.3), (13.5, 16.5)],
    'Zone Ouest nº 3': [(15, 17.5), (17, 17.5), (13.5, 20), (14.3, 23), (13, 25.5), (20, 19), (17, 20.3), (22, 19.5)],
}
CRATER, ZONE_ZERO = 'Cratère de Paldea', 'Zone Zéro'
CRATER_DISK = (19.5, 25.6, 5.3)  # centre et rayon du Cratère (son bord compris), en cases

# Les quatre mers : des rayons partent du milieu de l'île et passent entre les zones que chacune longe (guide des lieux
# de Pokébip) : Lac Asrol (nord) / Zone Ouest nº 2 (ouest), Zone Nord nº 2 (nord) / Zone Est nº 3 (est), Zone Sud nº 5
# (les deux) / Zone Est nº 1 (est), Zone Ouest nº 1 (ouest) / Zone Sud nº 6 (sud).
SEA_CENTER = (20, 23)
SEA_RAYS = {'nw': (-4, 17), 'ne': (46, 17.5), 'se': (46, 46), 'sw': (-4, 33)}
SEAS = {  # entre deux rayons ; le point de repère de son nom, au large de sa côte
    'Mer du Nord de Paldea': ('nw', [(-4, -2), (46, -2)], 'ne', (22, 4.5)),
    "Mer de l'Est de Paldea": ('ne', [], 'se', (39, 30)),
    'Mer du Sud de Paldea': ('se', [(-4, 46)], 'sw', (14, 41.5)),
    "Mer de l'Ouest de Paldea": ('sw', [], 'nw', (0, 25)),
}


def paldea_water(rgba):
    """1 eau (mer turquoise, mer profonde hachurée), 0 terre (herbe, falaises, neige bleu clair, cratère gris)."""
    r, g, b = rgba[:3]
    return int(r < 120 and g - r > 40 and b - r > 50)


def crater_floor(rgba):
    """Le fond gris hachuré du Cratère (la Zone Zéro)."""
    r, g, b = rgba[:3]
    return r < 112 and abs(g - r) < 22 and b - r < 28


# ---------- Septentria ----------

SEPT_CELL = 30
SEPT_SHOWN = (5, 4, 39, 40)
SEPT_FACTOR = 2  # réduction de la capture pour sa terre (15 pixels du masque par case)
# Partie jouable (en cases) : les zones couvrent toute la carte, forêt du pourtour comprise, mais leur nom reste dedans.
PLAYABLE = [(6, 6), (34.5, 5.5), (35, 27), (38, 30), (38, 33.5), (30, 33.5), (23, 33), (19.5, 40), (17, 40), (16, 33),
            (7, 31), (6, 20)]
SEPT_SEEDS = {
    'Mont Strueux': [(15, 15), (20, 13), (25, 14), (14, 20), (19, 20), (24, 20), (15, 25), (20, 26), (25, 24)],
    'Lande de la Quiétude': [(9, 9), (13, 8), (8, 12)],
    'Plaine des Glycines': [(8, 16), (8, 21), (9, 26), (11.5, 28)],
    'Terres Vierges de Septentria': [(19, 8), (23, 8), (17.5, 6.5)],
    'Forêt Ternelle': [(28, 8), (31, 8), (33, 10)],
    'Gorge de la Corne': [(30, 15), (33, 17), (32, 21), (33, 25)],
    'Sentier de la Liesse': [(26.5, 27.5), (29, 26.5), (28, 29.5)],
    'Rives du Confluent': [(30.5, 31.5), (33, 32), (36, 32), (32, 29)],
    'Route de Septentria': [(19, 33), (18.3, 36), (21.5, 32), (18.3, 39)],
    'Coteau Pommes': [(15, 28), (17.5, 30), (14, 30.5), (19, 28)],
}

# ---------- Terra-Dôme ----------

DOME_CENTER, DOME_RADIUS, DOME_SIDES = (20, 20), 19, 96
DOME_QUARTERS = {  # (biome, angle de départ du quart, en degrés, sens des aiguilles depuis l'est ; nom posé)
    'Zone Polaire': (180, (13.5, 13.5)),
    'Zone Côtière': (270, (26.5, 13.5)),
    'Zone Savane': (0, (26.5, 26.5)),
    'Zone Canyon': (90, (13.5, 26.5)),
}


# ---------- Découpage en zones ----------

STEPS = ((1, 0), (-1, 0), (0, 1), (0, -1))


def inside(poly, x, y):
    c = False
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        if (y0 > y) != (y1 > y) and x < x0 + (y - y0) * (x1 - x0) / (y1 - y0):
            c = not c
    return c


def nearest(seeds, x, y):
    return min(seeds, key=lambda n: min((x - a) ** 2 + (y - b) ** 2 for a, b in seeds[n]))


def boundary_edges(labels):
    """
    Bords de pixels entre deux étiquettes (le dehors de l'image : None), d'un coin à l'autre : {coin: [(coin voisin,
    étiquette à droite de qui va du coin au voisin, étiquette à gauche)]}.
    """
    h, w = len(labels), len(labels[0])

    def at(x, y):
        return labels[y][x] if 0 <= x < w and 0 <= y < h else None

    edges = {}

    def add(p, q, right, left):
        edges.setdefault(p, []).append((q, right, left))
        edges.setdefault(q, []).append((p, left, right))

    for y in range(h + 1):
        for x in range(w + 1):
            if x < w and at(x, y - 1) != at(x, y):  # bord horizontal, entre (x, y - 1) au-dessus et (x, y) en dessous
                add((x, y), (x + 1, y), at(x, y), at(x, y - 1))
            if y < h and at(x - 1, y) != at(x, y):  # bord vertical, entre (x - 1, y) à gauche et (x, y) à droite
                add((x, y), (x, y + 1), at(x - 1, y), at(x, y))
    return edges


def chains(labels):
    """
    Limites du découpage : les bords de pixels entre deux étiquettes, mis bout à bout en chaînes qui vont d'un nœud
    (coin où trois étiquettes ou plus se rencontrent, ou bord de l'image) à un autre ; une boucle sans nœud aussi.
    Rend [(étiquette à droite, étiquette à gauche, [coins])], les coins en pixels.
    """
    edges = boundary_edges(labels)
    nodes = {p for p, e in edges.items() if len(e) != 2}
    seen = set()

    def walk(start, step):
        path, prev, cur = [start], start, step[0]
        seen.update({(start, cur), (cur, start)})
        while cur not in nodes and cur != start:
            path.append(cur)
            prev, cur = cur, next(e[0] for e in edges[cur] if e[0] != prev)
            seen.update({(prev, cur), (cur, prev)})
        return step[1], step[2], path + [cur]

    # D'abord depuis les nœuds, puis les boucles fermées sans nœud
    starts = [(p, e) for p in sorted(nodes) for e in edges[p]] + [(p, e) for p in sorted(edges) for e in edges[p]]
    return [walk(p, e) for p, e in starts if (p, e[0]) not in seen]


def chaikin(chain, rounds):
    for _ in range(rounds):
        out = [chain[0]]
        for (x0, y0), (x1, y1) in zip(chain, chain[1:]):
            out += [(0.75 * x0 + 0.25 * x1, 0.75 * y0 + 0.25 * y1), (0.25 * x0 + 0.75 * x1, 0.25 * y0 + 0.75 * y1)]
        chain = out + [chain[-1]]
    return chain


def simplified(chain, tol):
    """Douglas-Peucker, bouts gardés."""
    if len(chain) < 3:
        return chain
    (x0, y0), (x1, y1) = chain[0], chain[-1]
    d = math.hypot(x1 - x0, y1 - y0)
    if d < 1e-9:  # boucle : coupée en deux
        half = len(chain) // 2
        return simplified(chain[:half + 1], tol)[:-1] + simplified(chain[half:], tol)
    far, idx = max((abs((x1 - x0) * (y0 - y) - (x0 - x) * (y1 - y0)) / d, i) for i, (x, y) in enumerate(chain[1:-1], 1))
    if far <= tol:
        return [chain[0], chain[-1]]
    return simplified(chain[:idx + 1], tol)[:-1] + simplified(chain[idx:], tol)


def densified(points, step):
    """Des points tous les step (en cases) le long de la ligne brisée, ses sommets compris."""
    out = []
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        n = max(1, int(math.hypot(x1 - x0, y1 - y0) / step))
        out += [(x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n) for k in range(n)]
    return out + [points[-1]]


def snapped(chain, river, cell, radius=0.5):
    """Chaque point (sauf les bouts) va au milieu des pixels de rivière dans son rayon (en cases) ; reste là sinon."""
    out = [chain[0]]
    rr = max(1, int(radius * cell))
    for x, y in chain[1:-1]:
        cx, cy = int(x * cell), int(y * cell)
        hits = [(i, j) for j in range(cy - rr, cy + rr + 1) for i in range(cx - rr, cx + rr + 1)
                if (i - cx) ** 2 + (j - cy) ** 2 <= rr * rr and river(i, j)]
        if len(hits) > rr:
            x, y = sum(i for i, _ in hits) / len(hits) / cell, sum(j for _, j in hits) / len(hits) / cell
        out.append((x, y))
    return out + [chain[-1]]


def smoothed(path, cell, river):
    """Une chaîne en cases : simplifiée, recalée sur les rivières proches, lissée, simplifiée encore ; bouts gardés."""
    points = densified(simplified([(x / cell, y / cell) for x, y in path], 0.2), 0.25)
    if river is not None:
        points = snapped(points, river, cell)
    return simplified(chaikin(points, 3), 0.03)


def joined(pieces):
    """Chaînes mises bout à bout en boucles (chacune sans son dernier point, le premier)."""
    loops, rest = [], list(pieces)
    while rest:
        loop = list(rest.pop(0))  # une copie : la chaîne sert aussi à la zone voisine
        while math.dist(loop[0], loop[-1]) > 1e-9:
            nxt = next(i for i, c in enumerate(rest) if math.dist(c[0], loop[-1]) < 1e-9)
            loop += rest.pop(nxt)[1:]
        loops.append(loop[:-1])
    return loops


def polygons(labels, cell, river=None):
    """
    Contour de chaque zone (sa plus grande boucle) fait de chaînes communes lissées : {étiquette: [(x, y) en cases]}.
    Une chaîne n'est lissée qu'une fois, les deux zones qu'elle sépare la reprennent telle quelle.
    """
    smooth = [(right, left, smoothed(path, cell, river)) for right, left, path in chains(labels)]
    zones = ({r for r, _, _ in smooth} | {l for _, l, _ in smooth}) - {None, ''}
    # Les chaînes qui ont la zone à droite (sens direct), ou à gauche (à l'envers)
    return {zone: max(joined([c for r, _, c in smooth if r == zone] + [c[::-1] for _, l, c in smooth if l == zone]),
                      key=lambda loop: abs(area(loop)))
            for zone in zones}


def area(loop):
    return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(loop, loop[1:] + loop[:1])) / 2


def spread(dist):
    """Distances de proche en proche (en pixels) : chaque pixel à -1 prend celle de son plus proche voisin, plus 1."""
    h, w = len(dist), len(dist[0])
    known = ((x, y) for y in range(h) for x in range(w) if dist[y][x] >= 0)
    todo = deque(sorted(known, key=lambda p: dist[p[1]][p[0]]))
    while todo:
        x, y = todo.popleft()
        for i, j in ((x + dx, y + dy) for dx, dy in STEPS):
            if 0 <= i < w and 0 <= j < h and dist[j][i] < 0:
                dist[j][i] = dist[y][x] + 1
                todo.append((i, j))
    return dist


# Les noms 1,5 fois plus grands (CompletionMap.LargerScale) : un nom de zone (police de 0,48 case, gras) fait environ
# 0,265 case par lettre (0,3 à 0,55, mesuré à Hisui) et 0,6 de haut ; un nom de ville (0,6), 0,33 par lettre ; un nom
# de mer, 0,27 par lettre.
NAME_SCALE = 1.5
AREA_LETTER, AREA_HALF = 0.177 * NAME_SCALE, 0.2 * NAME_SCALE
TOWN_LETTER, TOWN_HALF, TOWN_GAP = 0.22 * NAME_SCALE, 0.2 * NAME_SCALE, 0.12
SEA_LETTER = 0.18 * NAME_SCALE
MAPS_FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'MonsutaPotaru', 'Services', 'Completion',
                         'CompletionMapPaldea.cs')


def far_point(ok, cell, length=0, obstacles=(), shown=None):
    """
    Nom d'une zone (length lettres) : le point des pixels où ok est vrai le plus loin des autres, où tout le nom tient
    dans ok et dans la partie montrée, sans couvrir une ville, son nom ni une pastille (obstacles : boîtes en cases) ;
    à défaut, le plus loin des autres.
    """
    h, w = len(ok), len(ok[0])
    dist = spread([[(1 if x in (0, w - 1) or y in (0, h - 1) else -1) if ok[y][x] else 0 for x in range(w)]
                   for y in range(h)])
    ranked = sorted(((dist[y][x], x, y) for y in range(h) for x in range(w) if ok[y][x]), reverse=True)
    half = (length * AREA_LETTER + 0.1) / 2
    for _, x, y in ranked:
        cx, cy = (x + 0.5) / cell, (y + 0.5) / cell
        if box_fits(ok, cell, (cx - half, cy - AREA_HALF, cx + half, cy + AREA_HALF), obstacles, shown):
            return round(cx, 2), round(cy, 2)
    _, x, y = ranked[0]
    return round((x + 0.5) / cell, 2), round((y + 0.5) / cell, 2)


def box_fits(ok, cell, box, obstacles, shown):
    """La boîte (en cases) dans la partie montrée, ses bords et son milieu dans ok, sur aucun obstacle."""
    x0, y0, x1, y1 = box
    if shown is not None and not (shown[0] <= x0 and x1 <= shown[2] and shown[1] <= y0 and y1 <= shown[3]):
        return False
    h, w = len(ok), len(ok[0])
    for i in range(5):
        for j in range(3):
            px, py = int((x0 + (x1 - x0) * i / 4) * cell), int((y0 + (y1 - y0) * j / 2) * cell)
            if not (0 <= px < w and 0 <= py < h and ok[py][px]):
                return False
    return not any(x0 < b[2] and b[0] < x1 and y0 < b[3] and b[1] < y1 for b in obstacles)


def obstacles(map_name):
    """
    Villes (carré et nom) et pastilles d'une carte, lues dans CompletionMapPaldea.cs (écrites à la main) : boîtes en
    cases, avec une marge, que les noms des zones évitent.
    """
    text = open(MAPS_FILE, encoding='utf-8-sig').read()
    start = text.index(f'public static readonly CompletionMap {map_name} =')
    end = text.find('public static readonly', start + 1)
    block = text[start:end if end > 0 else len(text)]
    consts = dict(re.findall(r'(\w+) = "([^"]*)"', text))
    boxes = []
    for name, x, y, size, side in re.findall(r'Town\(("[^"]*"|\w+), ([\d.]+), ([\d.]+), ([\d.]+), Side\.(\w+)', block):
        label = name.strip('"') if name.startswith('"') else consts[name]
        boxes += town_boxes(label, float(x), float(y), float(size), side)
    for x, y in re.findall(r'Spot\("[^"]*", ([\d.]+), ([\d.]+)', block):
        r = 0.28 + 0.3  # la pastille, son bord et de l'air
        boxes.append((float(x) - r, float(y) - r, float(x) + r, float(y) + r))
    return boxes


def town_boxes(label, x, y, size, side):
    """Le carré d'une ville et son nom (placé comme Town de CompletionMap.cs, en plus grand), avec une marge."""
    left, top = x + (1 - size) / 2, y + (1 - size) / 2
    width, half, m = len(label) * TOWN_LETTER, TOWN_HALF, 0.1
    cx, cy = x + 0.5, y + 0.5
    label_box = {
        'Above': (cx - width / 2, top - TOWN_GAP - 2 * half, cx + width / 2, top - TOWN_GAP),
        'Below': (cx - width / 2, top + size + TOWN_GAP, cx + width / 2, top + size + TOWN_GAP + 2 * half),
        'Left': (left - TOWN_GAP - width, cy - half, left - TOWN_GAP, cy + half),
        'Right': (left + size + TOWN_GAP, cy - half, left + size + TOWN_GAP + width, cy + half),
    }[side]
    square = (left, top, left + size, top + size)
    return [(b[0] - m, b[1] - m, b[2] + m, b[3] + m) for b in (square, label_box)]


def keep_largest(labels, name, other):
    """Seul le plus grand morceau d'une étiquette la garde ; les autres prennent other."""
    h, w = len(labels), len(labels[0])
    seen, parts = set(), []
    for start in ((x, y) for y in range(h) for x in range(w) if labels[y][x] == name):
        if start not in seen:
            parts.append(component(labels, start, seen))
    for part in sorted(parts, key=len)[:-1]:
        for i, j in part:
            labels[j][i] = other


def component(labels, start, seen):
    """Les pixels de même étiquette reliés à start (de proche en proche, sans diagonale)."""
    h, w = len(labels), len(labels[0])
    name, part, todo = labels[start[1]][start[0]], [], [start]
    seen.add(start)
    while todo:
        x, y = todo.pop()
        part.append((x, y))
        for p in ((x + dx, y + dy) for dx, dy in STEPS):
            if 0 <= p[0] < w and 0 <= p[1] < h and labels[p[1]][p[0]] == name and p not in seen:
                seen.add(p)
                todo.append(p)
    return part


# ---------- Sortie ----------

def number(v):
    return f'{round(v, 2) + 0:g}'  # + 0 : jamais « -0 »


def starting_inside(points, shown):
    x0, y0, x1, y1 = shown
    first = next(i for i, (x, y) in enumerate(points) if x0 <= x <= x1 and y0 <= y <= y1)
    return points[first:] + points[:first]


def csharp_path(path, indent=8):
    """Le chemin en chaînes C# de 105 caractères au plus, mises bout à bout (« "M 1 2 L ..." + »)."""
    lines, line = [], ''
    for word in path.split(' '):
        if len(line) + len(word) + 1 > 103:
            lines.append(line + ' ')
            line = word
        else:
            line = f'{line} {word}'.strip()
    lines.append(line)
    pad = ' ' * indent
    return ' +\n'.join(f'{pad}"{l}"' for l in lines) + ','


def shape_call(kind, name, points, label, shown):
    pts = ', '.join(f'({number(x)}, {number(y)})' for x, y in starting_inside(points, shown))
    where = f'LabelX = {number(label[0])}, LabelY = {number(label[1])}'
    return f'            {kind}("{name}", {pts})\n                with {{ {where} }},'


def write_labels(path, labels):
    names = sorted({l for line in labels for l in line if l})
    colors = {n: tuple(int(255 * (0.55 + 0.4 * math.cos(2 * math.pi * ((i * 0.618) % 1 + k / 3)))) for k in range(3))
              for i, n in enumerate(names)}
    sl.write_png(path, [[colors[l] + (255,) if l else (0, 0, 0, 0) for l in line] for line in labels], 1)


# ---------- Paldea ----------

def paldea_land(rows):
    """Masque terre / mer de Paldea (image réduite, rivières comblées, côte lissée ; bords ajoutés), et sa terre."""
    sw.kind = paldea_water
    kinds = sw.shrunk(rows, PALDEA_FACTOR, None)
    bw.CLOSED_SEA = 200
    bw.SIZE = (len(kinds[0]), len(kinds))
    gen3.CELL = PALDEA_CELL / PALDEA_FACTOR
    gen1.MIN_AREA = 0.15 * gen3.CELL ** 2
    mask = sw.land_mask(kinds)
    pad = gen3.PAD
    return mask, [line[pad:-pad] for line in mask[pad:-pad]]


def zone_at(cx, cy):
    """Zone d'un point (en cases) : le Cratère dans son disque, sinon celle de la graine la plus proche."""
    ox, oy, rad = CRATER_DISK
    return CRATER if math.hypot(cx - ox, cy - oy) < rad else nearest(PALDEA_SEEDS, cx, cy)


def on_floor(rgba, cx, cy):
    """Le fond gris, à une demi-case au moins du bord du disque : la Zone Zéro reste dans le Cratère, lissée."""
    ox, oy, rad = CRATER_DISK
    return math.hypot(cx - ox, cy - oy) < rad - 0.5 and crater_floor(rgba)


def river_in(rows, land):
    """Pixel d'eau (rivière) dans la terre, en pixels du masque."""
    h, w = len(land), len(land[0])
    return lambda i, j: (0 <= i < w and 0 <= j < h and land[j][i]
                         and paldea_water(rows[j * PALDEA_FACTOR][i * PALDEA_FACTOR]) == 1)


def sea_label(land, sea, cell, poly, width, anchor):
    """
    Nom d'une mer (dessinée sous la terre) : un point de la partie montrée, dans sa forme, où tout le nom (width cases
    de large) est en mer, à une case au moins de la terre, le plus près de son point de repère (anchor) ; hors de la
    capture, c'est de la mer.
    """
    h, w = len(land), len(land[0])
    dist = spread([[0 if land[y][x] else -1 for x in range(w)] for y in range(h)])

    def far(x, y):
        i, j = int(x * cell), int(y * cell)
        if not (0 <= i < w and 0 <= j < h):
            return cell  # hors de la capture : de la mer, à une case au moins
        return dist[j][i] if sea[j][i] else 0

    x0, y0, x1, y1 = PALDEA_SHOWN
    candidates = ((i / 10, j / 10) for j in range(int((y0 + 0.5) * 10), int((y1 - 0.5) * 10))
                  for i in range(int((x0 + width / 2 + 0.3) * 10), int((x1 - width / 2 - 0.3) * 10)))
    _, _, x, y = max((min(cell, *(far(x + (k / 10 - 0.5) * width, y + dy) for k in range(11) for dy in (-0.2, 0, 0.2))),
                      -math.dist((x, y), anchor), x, y) for x, y in candidates if inside(poly, x, y))
    return x, y


def sea_mask(land):
    """La mer reliée au bord de l'image (pas les lacs)."""
    h, w = len(land), len(land[0])
    sea = [[False] * w for _ in range(h)]
    todo = [(x, y) for y in range(h) for x in (0, w - 1)] + [(x, y) for x in range(w) for y in (0, h - 1)]
    while todo:
        x, y = todo.pop()
        if 0 <= x < w and 0 <= y < h and not sea[y][x] and not land[y][x]:
            sea[y][x] = True
            todo += [(x + dx, y + dy) for dx, dy in STEPS]
    return sea


def paldea(folder, images):
    rows = sw.read_png(f'{folder}/paldea.png')
    mask, land = paldea_land(rows)
    h, w, cell = len(land), len(land[0]), PALDEA_CELL / PALDEA_FACTOR
    centres = [[((x + 0.5) / cell, (y + 0.5) / cell) for x in range(w)] for y in range(h)]
    labels = [[zone_at(*c) for c in line] for line in centres]
    floor = [[ZONE_ZERO if on_floor(rows[y * PALDEA_FACTOR][x * PALDEA_FACTOR], *c) else '' for x, c in enumerate(line)]
             for y, line in enumerate(centres)]
    keep_largest(floor, ZONE_ZERO, '')  # son plus grand morceau (pas les taches grises du bord du Cratère)
    shapes = polygons(labels, cell, river_in(rows, land))
    shapes[ZONE_ZERO] = polygons(floor, cell)[ZONE_ZERO]
    # Pour les noms : celui du Cratère sur son bord, celui de la Zone Zéro sur le fond
    labels = [[f or l for l, f in zip(line, floor_line)] for line, floor_line in zip(labels, floor)]
    out = ['// Côte de Paldea', csharp_path(bw.path(gen1.coast_loops(mask)))]
    avoid = obstacles('Paldea')
    for name in [*PALDEA_SEEDS, CRATER, ZONE_ZERO]:  # la Zone Zéro après le Cratère (posée dessus)
        ok = [[l == name and g for l, g in zip(line, ground)] for line, ground in zip(labels, land)]
        label = far_point(ok, cell, len(name), avoid, PALDEA_SHOWN)
        out.append(shape_call('Area', name, shapes[name], label, PALDEA_SHOWN))
    # Les mers : entre deux rayons partis du milieu de l'île
    sea = sea_mask(land)
    for name, (a, corners, b, anchor) in SEAS.items():
        poly = [SEA_CENTER, SEA_RAYS[a], *corners, SEA_RAYS[b]]
        label = sea_label(land, sea, cell, poly, len(name) * SEA_LETTER, anchor)
        out.append(shape_call('SeaArea', name, poly, label, PALDEA_SHOWN))
    if images:
        write_labels(f'{folder}/zones-paldea.png', labels)
    return out


# ---------- Septentria ----------

def septentria_water(rgba):
    """1 eau (lacs et rivières bleu-gris), 0 terre (herbe, forêt, roche, neige ; la mare de neige du sommet aussi)."""
    r, g, b = rgba[:3]
    return int(b - r > 45 and g - r > 30)


def septentria_land(rows):
    """Masque terre / eau de Septentria (les bords de la capture sont de la terre : la côte est un carré, ses lacs)."""
    sw.kind = septentria_water
    kinds = sw.shrunk(rows, SEPT_FACTOR, None)
    bw.CLOSED_SEA = 60  # les petites mares comblées
    bw.SIZE = (len(kinds[0]), len(kinds))
    gen3.CELL = SEPT_CELL / SEPT_FACTOR
    gen1.MIN_AREA = 0.15 * gen3.CELL ** 2
    mask = sw.land_mask(kinds)
    pad = gen3.PAD
    return mask, [line[pad:-pad] for line in mask[pad:-pad]]


def septentria(folder, images):
    rows = sw.read_png(f'{folder}/septentria.png')
    mask, land = septentria_land(rows)
    step = 3  # pixels de l'image par pixel du découpage : 10 par case
    cell, n = SEPT_CELL / step, len(rows) // step
    centres = [[((x + 0.5) / cell, (y + 0.5) / cell) for x in range(n)] for y in range(n)]
    labels = [[nearest(SEPT_SEEDS, *c) for c in line] for line in centres]  # toute la carte (demande de l'utilisateur)
    shapes = polygons(labels, cell)
    # Pour les noms : la terre de la partie jouable
    ground = [[land[y * step // SEPT_FACTOR][x * step // SEPT_FACTOR] and inside(PLAYABLE, *c) for x, c in enumerate(line)]
              for y, line in enumerate(centres)]
    out = ['// Terre de Septentria : un carré, ses lacs et ses rivières en trous (pas de mer)',
           csharp_path(bw.path(gen1.coast_loops(mask)))]
    avoid = obstacles('Septentria')
    for name in SEPT_SEEDS:
        ok = [[l == name and g for l, g in zip(line, ground_line)] for line, ground_line in zip(labels, ground)]
        label = far_point(ok, cell, len(name), avoid, SEPT_SHOWN)
        out.append(shape_call('Area', name, shapes[name], label, SEPT_SHOWN))
    if images:
        write_labels(f'{folder}/zones-septentria.png', labels)
    return out


# ---------- Terra-Dôme ----------

def dome_point(angle, radius=DOME_RADIUS):
    cx, cy = DOME_CENTER
    a = math.radians(angle)
    return cx + radius * math.cos(a), cy + radius * math.sin(a)


def terra_dome():
    circle = [dome_point(360 * k / DOME_SIDES) for k in range(DOME_SIDES)]
    out = ['// Terre du Terra-Dôme : un disque',
           csharp_path('M ' + ' L '.join(f'{number(x)} {number(y)}' for x, y in circle) + ' Z')]
    reach = DOME_RADIUS + 1  # les quarts débordent du disque : la côte les coupe
    for name, (start, label) in DOME_QUARTERS.items():
        quarter = [DOME_CENTER, dome_point(start, reach), dome_point(start + 45, reach * math.sqrt(2)),
                   dome_point(start + 90, reach)]
        out.append(shape_call('Area', name, quarter, label, (0, 0, 40, 40)))
    return out


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    sys.stdout.reconfigure(encoding='utf-8')
    folder, images = sys.argv[1], '--images' in sys.argv
    for name, lines in (('paldea', paldea(folder, images)), ('septentria', septentria(folder, images)),
                        ('terra-dome', terra_dome())):
        with open(f'{folder}/{name}.cs.txt', 'w', encoding='utf-8') as f:
            f.write('\n'.join(lines) + '\n')
        print(f'{name} : {len(lines) - 2} zones')
