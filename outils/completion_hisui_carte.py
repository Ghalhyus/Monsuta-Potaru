"""
Carte de Hisui (complétion de Légendes Pokémon : Arceus) : la côte et les cinq régions.

Usage : python outils/completion_hisui_carte.py <hisui.png> [--image <PNG>]

Pas de désassemblage, et la ROM Switch est chiffrée : la côte est retracée de la carte de Hisui du jeu, sur Pokébip
(guide des lieux de Légendes Arceus, « hisui.png », 1920 × 1080 ; hors dépôt, crédit dans le README ; choix de
l'utilisateur, 2026-12-12). Une illustration : mer turquoise, terre peinte, nuages crème cernés de brun.

**Une case = CELL pixels de l'image**, la case (0, 0) en haut à gauche de l'image : la carte de CompletionMaps
(MonsutaPotaru/Services/Completion/CompletionMapHisui.cs) est dans ces cases.

Côte : comme completion_swsh_carte.py (image réduite, eau = turquoise, nuages et contours sombres incertains : avis des
voisins ; côte lissée). Les nuages du large sont de la mer (SEA) ; celui du sud-ouest cache la côte : la terre y relie la
presqu'île du bas (HIDDEN_COAST, deviné). Les trois lacs (Vérité, Courage, Savoir) restent des trous (CLOSED_SEA petit) ;
les rivières sont comblées.

Régions (choix de l'utilisateur, d'après une image numérotée) : leurs limites sont des chaînes de points (LIMITS) communes
aux deux régions qu'elles séparent ; celles qui suivent une rivière sont recalées sur le milieu de la rivière (pixels
d'eau dans la terre, dans un rayon d'une demi-case), puis toutes sont lissées (Chaikin) et simplifiées (Douglas-Peucker).
Les bouts d'une chaîne ne bougent pas : ce sont les points où les limites se rejoignent. Le nord-ouest au-dessus de
Rusti-Cité et la presqu'île du sud-ouest ne sont dans aucune région (choix de l'utilisateur).

Sortie : le chemin SVG de la côte (« evenodd ») puis un appel Area(...) par région, à recopier dans le fichier C#.
« --image » écrit aussi le masque terre / mer (pour le vérifier sur l'image).
"""
import math
import sys

import completion_bw_carte as bw
import completion_gen1_carte as gen1
import completion_gen3_carte as gen3
import completion_sl_carte as sl
import completion_swsh_carte as sw

CELL, FACTOR = 48, 4

# Nuages posés sur la mer (x0, y0, x1, y1 en pixels de l'image) : de la mer.
SEA = [(1100, 0, 1600, 200), (100, 290, 460, 410), (1630, 160, 1800, 238), (1500, 820, 1850, 970)]

# Le nuage du sud-ouest : la côte y est devinée (HIDDEN_COAST), l'eau visible restant de l'eau.
CLOUD = (0, 790, 470, 1010)

# Plus grande eau fermée comblée, en pixels de l'image réduite : au-dessus, un lac (trou dans la terre).
CLOSED_SEA = 60


def kind(rgba):
    """1 eau, 0 terre, None : incertain (nuages, contours sombres)."""
    r, g, b = rgba[:3]
    if min(r, g, b) > 185 or (max(r, g, b) < 125 and g - r < 30):
        return None
    return int(g - r > 40 and b - r > 30)


def hidden_coast(x, y):
    """Sous le nuage du sud-ouest : côte ouest en diagonale de (160, 820) à (230, 1020), côte est le long de la baie claire."""
    east = 365 if y < 900 else 365 + (y - 900) * 75 / 110
    return 160 + (y - 820) * 70 / 200 < x < east or (y < 830 and x > 300)


def land_mask(rows):
    sw.kind = kind
    kinds = sw.shrunk(rows, FACTOR, None, [CLOUD], SEA)
    x0, y0, x1, y1 = CLOUD
    for gy, line in enumerate(kinds):
        for gx in range(len(line)):
            x, y = gx * FACTOR, gy * FACTOR
            if x0 <= x < x1 and y0 <= y < y1 and line[gx] != 1:
                line[gx] = int(not hidden_coast(x, y))
    bw.CLOSED_SEA = CLOSED_SEA
    bw.SIZE = (len(kinds[0]), len(kinds))
    gen3.CELL = CELL / FACTOR
    gen1.MIN_AREA = 0.3 * gen3.CELL ** 2
    return sw.land_mask(kinds)


# Limites (en cases), et si elles suivent une rivière. Bouts communs : (16.7, 7.7) neige / rivière à l'ouest du Mont
# Couronné ; (21.5, 6.6) neige / Côte Lazuli ; (24.2, 11.3) Contrefort / Marais / Côte Lazuli ; (14.9, 13.3) et (15, 13.5)
# sous Rusti-Cité ; (15, 17.5) embouchure ; (34, 16) Marais / Côte Lazuli, en mer.
LIMITS = {
    # La ligne des neiges, de la côte ouest à la rivière, puis jusqu'à la côte nord-est
    'neige_ouest': ([(12.4, 7.0), (13.5, 7.7), (15, 8.0), (16.7, 7.7)], False),
    'neige_est': ([(16.7, 7.7), (17.5, 7.2), (19.5, 6.9), (21, 6.6), (21.5, 6.6)], False),
    # La rivière à l'ouest du Mont Couronné, jusque sous Rusti-Cité
    'riviere_ouest': ([(16.7, 7.7), (15.4, 8.5), (15, 9.2), (15.8, 9.8), (14.8, 10.4), (14, 11), (14, 11.9), (14.4, 12.7),
                       (14.9, 13.3)], True),
    # Les rivières autour du plateau des Plaines Obsidiennes (son bout est arrondi : demande de l'utilisateur), puis
    # l'embouchure
    'plateau': ([(15, 13.5), (16.7, 14), (17.8, 14.4), (18.3, 15.0), (17.8, 15.8), (17.5, 16.1), (15.6, 16.35), (15, 16.7),
                 (15, 17.5)], True),
    # La rivière entre le Mont Couronné et la Côte Lazuli
    'est_couronne': ([(21.5, 6.6), (22.8, 7.9), (24.2, 9), (24.5, 9.5), (23.5, 9.8), (22.9, 10), (24.2, 11.3)], True),
    # La rivière à l'ouest du Marais Carmin, jusqu'à la mer
    'riviere_marais': ([(24.2, 11.3), (24.2, 12), (24.5, 12.8), (25, 13.6), (25.6, 14.5), (26.7, 15), (27.9, 15.4),
                        (28.4, 16.1), (28.3, 17.2)], True),
    # Le haut du Marais Carmin (les collines brunes sous les montagnes vertes de la Côte Lazuli)
    'haut_marais': ([(24.2, 11.3), (25.8, 11), (27.1, 11), (29, 11), (30, 11.3), (31.25, 10.8), (32.5, 11.3), (33.3, 12.2),
                     (33.5, 13), (33.3, 13.8), (34, 16)], False),
    # Sous Rusti-Cité (de la côte ouest à la rivière, sous les maisons du village) et au col de la presqu'île du sud-ouest
    'obsidienne_nord': ([(3, 13.4), (7, 13.2), (10, 13.6), (12, 14.5), (14.2, 14.3), (14.9, 13.3)], False),
    'obsidienne_sud_ouest': ([(9.6, 20.5), (9, 18), (7.6, 17.1), (5.5, 16.9), (3, 17.2)], False),
}


def river_pixel(rows, mask, x, y):
    """Pixel d'eau dans la terre (une rivière, un lac) ?"""
    if not (0 <= x < len(rows[0]) and 0 <= y < len(rows)):
        return False
    r, g, b = rows[y][x][:3]
    pad = gen3.PAD
    return g - r > 40 and b - r > 30 and mask[y // FACTOR + pad][x // FACTOR + pad]


def densify(chain, step):
    out = [chain[0]]
    for (x0, y0), (x1, y1) in zip(chain, chain[1:]):
        n = max(1, int(math.hypot(x1 - x0, y1 - y0) / step))
        out += [(x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n) for k in range(1, n + 1)]
    return out


def snapped(rows, mask, chain, radius=0.5):
    """Chaque point (sauf les bouts) va au milieu des pixels de rivière dans son rayon ; reste là s'il n'y en a pas."""
    pts = densify(chain, 0.25)
    out = [pts[0]]
    for x, y in pts[1:-1]:
        cx, cy, rr = int(x * CELL), int(y * CELL), int(radius * CELL)
        hits = [(i, j) for j in range(cy - rr, cy + rr + 1, 2) for i in range(cx - rr, cx + rr + 1, 2)
                if (i - cx) ** 2 + (j - cy) ** 2 <= rr * rr and river_pixel(rows, mask, i, j)]
        out.append((sum(i for i, _ in hits) / len(hits) / CELL, sum(j for _, j in hits) / len(hits) / CELL)
                   if len(hits) > 6 else (x, y))
    return out + [pts[-1]]


def chaikin(chain, rounds=3):
    """Coins arrondis, bouts gardés."""
    for _ in range(rounds):
        out = [chain[0]]
        for (x0, y0), (x1, y1) in zip(chain, chain[1:]):
            out += [(0.75 * x0 + 0.25 * x1, 0.75 * y0 + 0.25 * y1), (0.25 * x0 + 0.75 * x1, 0.25 * y0 + 0.75 * y1)]
        chain = out + [chain[-1]]
    return chain


def simplified(chain, tol=0.03):
    """Douglas-Peucker : moins de points, même courbe à tol case près."""
    if len(chain) < 3:
        return chain
    (x0, y0), (x1, y1) = chain[0], chain[-1]
    d = math.hypot(x1 - x0, y1 - y0) or 1e-9
    far, idx = max((abs((x1 - x0) * (y0 - y) - (x0 - x) * (y1 - y0)) / d, i) for i, (x, y) in enumerate(chain[1:-1], 1))
    if far <= tol:
        return [chain[0], chain[-1]]
    return simplified(chain[:idx + 1], tol)[:-1] + simplified(chain[idx:], tol)


def limits(rows, mask):
    out = {}
    for name, (chain, on_river) in LIMITS.items():
        c = snapped(rows, mask, chain) if on_river else densify(chain, 0.5)
        out[name] = [(round(x, 2), round(y, 2)) for x, y in simplified(chaikin(c))]
    return out


def regions(c):
    """Les cinq régions, chacune faite des limites qui la bordent (et de points en mer, que la côte coupe)."""
    def rev(chain):
        return chain[::-1]
    return {
        'Terres Immaculées': [(10, -1), (31, -1), (31, 4), (23, 5)] + rev(c['neige_est']) + rev(c['neige_ouest'])[1:]
        + [(10, 7.0)],
        'Plaines Obsidiennes': c['obsidienne_nord'] + c['plateau'] + [(15, 20.5)] + c['obsidienne_sud_ouest'],
        'Contrefort Couronné': c['neige_est'] + c['est_couronne'][1:] + c['riviere_marais'][1:]
        + [(28.3, 23.5), (15, 23.5), (15, 20.5)] + rev(c['plateau']) + rev(c['riviere_ouest'])[:-1],
        'Marais Carmin': c['haut_marais'] + [(28.3, 19)] + rev(c['riviere_marais'])[:-1],
        'Côte Lazuli': [(21.5, 6.6), (23, 5), (31, 4), (38.5, 4), (38.5, 16)] + rev(c['haut_marais'])
        + rev(c['est_couronne'])[1:-1],
    }


# Partie montrée de la carte (en cases) : le premier point d'une forme doit y être (les tests le demandent).
SHOWN = (3, 0, 38, 22)


def starting_inside(points):
    x0, y0, x1, y1 = SHOWN
    first = next(i for i, (x, y) in enumerate(points) if x0 <= x <= x1 and y0 <= y <= y1)
    return points[first:] + points[:first]


def number(v):
    return f'{v:g}'


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    sys.stdout.reconfigure(encoding='utf-8')  # les noms accentués, même redirigés sous Windows
    rows = sw.read_png(sys.argv[1])
    mask = land_mask(rows)
    if '--image' in sys.argv:
        pad = gen3.PAD
        sl.write_png(sys.argv[sys.argv.index('--image') + 1],
                     [[(60, 170, 60, 255) if v else (40, 110, 230, 255) for v in line[pad:-pad]] for line in mask[pad:-pad]], 1)
    print(bw.path(gen1.coast_loops(mask)))
    for name, points in regions(limits(rows, mask)).items():
        pts = ', '.join(f'({number(x)}, {number(y)})' for x, y in starting_inside(points))
        print(f'Area("{name}", {pts}),')
