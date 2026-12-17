---
name: carte-completion
description: Ajouter la carte d'une région à la complétion (100 %) d'autres jeux Pokémon, comme la carte de Kanto de Rouge, Bleu et Jaune (villes, routes, pastilles des donjons des routes, couleur par avancement, page réduite au lieu cliqué). À utiliser avec /carte-completion [jeux], ou quand l'utilisateur demande la carte de complétion d'un autre jeu ou d'une autre région (Johto, Hoenn, Sinnoh…).
---

# Carte de complétion d'une nouvelle région

Modèles : la carte de Kanto (Rouge, Bleu, Jaune) et celles de Johto et Kanto (Or, Argent, Cristal). **Lire d'abord**
`docs/claude/completion.md`, sections « Carte de Kanto » et « Cartes de Johto et de Kanto » (toutes les règles et leur
pourquoi), puis le code : `MonsutaPotaru/Services/Completion/CompletionMap.cs` (données et
logique), `MonsutaPotaru/Components/Shared/CompletionMapView.razor` (dessin), la page `CompletionPage.razor` (bouton,
`?carte=1&lieu=…`), le CSS `.completion-map*` de `app.css`, les tests `CompletionMapTests` et `CompletionPagesTests`
(`Map_…`). Le dessin, la page, les couleurs et les adresses servent tels quels : une nouvelle région, c'est surtout des
**données** (une `CompletionMap` de plus et sa ligne dans `CompletionMaps.For`).

Règles de `CLAUDE.md` qui comptent : c'est une nouvelle fonctionnalité → questions d'abord (en formulaire si
l'utilisateur le demande), puis attendre son « go » ; ne jamais commiter ; tout en français ; vérifier dans un vrai
navigateur (`docs/claude/navigateur.md`) ; SonarCloud sans nouveau problème ; fiche, guide du joueur et manuel du
développeur à jour en dernière étape (sous-agent, `replaceAllText`).

## Ce que l'utilisateur a déjà décidé (à reprendre sans redemander)

- Couleur d'un lieu : vert tout fait, jaune ≥ 50 %, rouge < 50 %, gris sans objectif ; toutes sections **sauf le
  Pokédex** ; une étape ratée compte comme pas faite. Le Pokédex n'apparaît jamais avec la carte.
- Carte SVG maison, **style des cartes de la 4e génération** pour les formes et les couleurs, mais **unie** : mer bleue,
  plage de sable le long de la côte, herbe verte, **ni vagues ni quadrillage**. Couleurs fixes (pas du thème).
- **Forme de la terre retracée d'une image modèle donnée par l'utilisateur** (« juste pour la forme ») : demander
  l'image de la région (carte de la 4e génération ou d'un remake : HGSS pour Kanto et Johto…) si elle n'est pas fournie.
  L'image n'entre pas dans le dépôt (asset Nintendo) ; ligne de crédit dans le README.
- **Routes** : rectangles droits (bandes de 0,62 case, `H` / `V`) ; à Alola, des courbes (voir l'étape 3), **jamais l'une sur l'autre, même leurs bords
  sombres** (écart `Gap`) ; numéro **au centre** de la plus longue bande (décalé avec `with { LabelY = … }` si une pastille
  est dessus).
- **Villes** : carrés (1, ou 1,3 pour les grandes) ; **nom collé au carré** (`Side`, en coin si des routes prennent les
  quatre côtés), sur aucune route, ville, pastille ni autre nom.
- **Donjons et bâtiments d'une route** : pastille ronde **au milieu de la route**, là où le lieu est dans le jeu (sauf
  s'il n'y a pas la place : la Centrale est à côté de la Route 10, la Grotte étant dessus) ; lieu à part (couleur et
  page) ; nom au survol ; dessinées en dernier.
- **Donjons et bâtiments d'une ville** : pas sur la carte ; `Inside` (lieu → ville) : une catégorie après celles de la
  ville dans la liste, leurs étapes comptent dans la couleur de la ville.
- Page d'un lieu : étapes rangées par sous-lieu (`SplitDetail`, `Kinds`, `VisitRank` : étages en montant, sous-sols en
  descendant).
- Bouton « Carte de <région> » (plein, à gauche de « Supprimer cette complétion »), aussi sur les pages publiques ; la
  carte à gauche (**40 % de la largeur de l'écran**, et toute visible dès l'ouverture, sous l'en-tête : `--map-ratio` et `--completion-map-top` d'`app.js`), le détail du lieu à droite.
- Carte recadrée sur les lieux (pas de bandes vides au bord).
- Un jeu à deux régions (Or, Argent, Cristal) : **deux cartes**, un bouton chacune (`CompletionMaps.For` rend la liste,
  `?carte=<nom de la carte>`) ; chaque lieu des tables sur une seule carte. Une région déjà faite pour une autre
  génération se refait d'après le modèle de la nouvelle (Kanto d'Or, Argent et Cristal : `Gen2Kanto`), l'ancienne carte
  ne change pas.
- Un lieu « à part » qui n'est ni ville ni route mais a sa place sur la carte (Lac Colère) : une **pastille** (rond),
  pas un carré : un carré est réservé aux villes (correction de l'utilisateur).
- **Chaque route qui arrive à une ville passe par le milieu de son carré** (axe d'une bande `H` de la ligne `r` en
  `r + 0,5`, milieu d'une ville `(x, y)` en `(x + 0,5, y + 0,5)`) : avec des villes en demi-cases, aligner routes et
  villes (test `Maps_RoutesReachingATown_ComeToTheMiddleOfItsSquare`).
- **Aucune route ne s'arrête dans le vide** : à un virage entre deux routes, l'une descend jusqu'au bord de la bande de
  l'autre (`… + Band - Gap`) ; un bout sans rien au bout est à déclarer dans `DeadEnds`
  (test `Maps_EachEndOfARoute_ReachesATownARouteOrASpot`).

À demander quand même : quels jeux partagent la carte, le lieu de rattachement de chaque donjon ou bâtiment (proposer un
tableau), ce qui ne tient pas sur la carte (îles lointaines, zones d'après-jeu, deux régions dans un même jeu : Or,
Argent et Cristal ont Johto **et** Kanto → deux cartes ?).

## Étapes

1. **Lieux des tables** : lister les `Zone` distinctes des tables du jeu (`Gen<N>CompletionData`), et pour chacun : ville,
   route, donjon d'une route, bâtiment d'une ville. Les noms de la carte sont **exactement** ceux des tables. Les
   précisions (`Detail`) donnent les sous-lieux ; un nouveau mot de nature (« caché », « cadeau »…) va dans `Kinds`.
2. **Contour de la terre** : adapter `outils/completion_gen1_carte.py` (image nette, couleurs exactes) ou
   `outils/completion_gen2_carte.py` (image agrandie et compressée : blocs, couleurs sûres, avis des voisins, petites eaux
   fermées comblées, lac rempli) : taille des cases de l'image (`CELL`), couleurs des ponts (mer) et des icônes (terre)
   relevées sur l'image, `TOLERANCE`, `MIN_AREA`. Une image en WebP : la convertir en PNG avec le décodeur de Windows
   (`System.Windows.Media.Imaging.BitmapDecoder` puis `PngBitmapEncoder`, en PowerShell ; pas de Pillow sur le poste).
   Vérifier le tracé en le rastérisant sur l'image (eau en bleu vif) avant de le recopier. Le chemin sorti (en cases, `evenodd`) va dans le `Land` de la carte. Regarder l'image agrandie avec une
   grille (`Read` d'un PNG agrandi) pour placer chaque lieu sur sa case.
3. **Placer** routes (`Route`, `H`, `V`, `Band`, `E`, `Gap`), villes (`Town`, `Side`) et pastilles (`Spot`, `Side`) ;
   `Left`, `Top`, `Width`, `Height` : la partie montrée. Une case de croisement est à une seule route. Relever les
   positions sur des morceaux agrandis de l'image avec la grille des cases dessinée par-dessus ; une demi-case
   (`Town`, `H`, `V` prennent des nombres à virgule) quand une route de mer ou une ville côtière tombe sinon sur la côte.
   Hoenn, trois essais (fiche, « Carte de Hoenn ») : l'utilisateur veut une **côte précise au pixel** et **les
   proportions du modèle** (carte montrée en entier, rien de coupé) ; une image petite ou compressée ne suffit pas :
   demander tout de suite la plus grande image nette possible. Carte d'un jeu de pret : le tableau
   `src/data/region_map/region_map_layout.h` de pokeemerald (`curl` sur GitHub) donne la case exacte de chaque lieu.
   Méthode qui a marché : écrire les lieux, puis les dessiner par-dessus l'image agrandie (petit script Python qui lit
   les appels `Route`, `Town`, `Spot` en texte) et corriger ce qui s'écarte des routes et des villes du modèle.
   Routes de mer de Hoenn : `Sea(n, …)` (« Chenal n ») ; un lieu `Inside` peut avoir une route ou une pastille pour parent.
   **Jeu désassemblé par pret** (Rouge Feu / Vert Feuille, 2026-12-06) : mieux qu'une image, redessiner la carte du jeu
   au pixel près depuis `graphics/region_map` (tuiles `region_map.png`, palettes `.pal`, tilemaps `.bin`) : demander
   l'accord de télécharger ces fichiers (noms et tailles), hors dépôt ; `outils/completion_rfvf_carte.py` le fait.
   4e génération (Sinnoh, 2026-12-06) : pokeplatinum a la carte zoomée (`res/graphics/town_map/`, tilemaps NSCR en blocs
   d'écran de 32 × 32, tuiles sur 4 bits) et **la case de chaque lieu** (`res/town_map/town_map_data.json`, `blocks`) ;
   `outils/completion_gen4_carte.py` (fiche, « Carte de Sinnoh »). Montrer la disposition en **aperçu SVG** (côte, routes,
   villes, pastilles nommées) envoyé à l'utilisateur avant son « go ».
   HeartGold / SoulSilver : la carte du Pokématos de pokeheartgold (`pgmap_gra_00000010.png` 8 bits,
   `pgmap_gra_00000011.NSCR` ligne par ligne) et `sLocationSpecs` (`pokegear_map.c`) ; `outils/completion_hgss_carte.py`.
   Regarder un aperçu soi-même : le servir en local (petit serveur Python) et l'ouvrir dans le navigateur.
   **Noir / Blanc et Noir 2 / Blanc 2** (Unys, 2026-12-07) : pas de désassemblage, mais la carte est dans la ROM de
   l'utilisateur (archive a/0/8/5, a/0/8/4 en Noir 2 / Blanc 2 : fond peint 256 × 168, tuiles 8 bits en palette étendue ;
   table des lieux a/0/8/6, a/0/8/5 en Noir 2 / Blanc 2, en pixels : une case = 8 pixels) ; `outils/completion_bw_carte.py` (fiche, « Carte d'Unys »). Pour trouver la carte d'un autre jeu DS : les
   en-têtes de pokebw2 (`include/app/town_map/`) donnent l'archive et les numéros des fichiers, plus vite qu'une
   recherche à l'aveugle dans les écrans de la ROM. L'utilisateur a demandé une côte **lissée** (pas de dents de scie) et
   des rivières un peu plus larges ; **chaque route doit arriver à une ville** (pas seulement à une pastille), et une route
   part du côté de la ville où elle part dans le jeu. Un lieu des tables qui n'est pas un endroit (les médailles de Noir 2 /
   Blanc 2) : demander s'il va hors carte.
   **X / Y** (Kalos, 2026-12-08) : carte de la 3DS dans la ROM déchiffrée de l'utilisateur (GARC a/0/6/9, darc,
   `townmap_bg1.bclim` en ETC1 de 320 × 210 ; place des lieux et des routes : volets `bnd1` de `townmap_lower.bclyt`, noms en
   base 36 à reconnaître d'après Poképédia) ; `outils/completion_xy_carte.py` (fiche, « Carte de Kalos »). Routes et icônes
   y sont peintes sur le fond : les deviner d'après les voisins. Une ville où arrivent cinq routes : grand carré de 2 cases
   (exception `Beside` du test « milieu du carré »). **Rubis Oméga / Saphir Alpha** (Hoenn, 2026-12-08) : la carte du PokéNav,
   GARC a/0/6/7 (`poke_navi_map.bclim`, 380 × 270, cases de 11 pixels à partir du pixel (1, 5) ; calque `map_lower.bclyt`),
   même outil. Une carte 3DS sans nom évident : chercher les plus grandes textures `.bclim` des darc de la ROM. Quand la
   grille du jeu est celle d'une carte déjà faite (ici `HoennZones`), reprendre ses formes et les recaler sur les volets. Bulbapedia refuse les lectures automatiques : Poképédia pour savoir ce qu'un
   lieu relie.
   **Soleil / Lune** (Alola, 2026-12-10) : une carte par île, lue dans la ROM de Soleil (GARC a/2/3/4, calque ALYT / SARC,
   `land_0N.bflim` en ETC1A4 **transposé**, le cadre semi-transparent à compter comme de la mer) ; `outils/completion_sl_carte.py`
   (fiche, « Cartes d'Alola »). L'utilisateur a rejeté les bandes droites (« tu ne suis pas les routes ») : **routes en
   courbes** (`Road`, `Way` pour un chemin sans numéro) qui suivent les chemins du jeu ; liaisons relevées dans le **guide
   des lieux de Pokébip** (« À proximité » de chaque page : lieu voisin et direction ; c'est l'utilisateur qui l'a proposé).
   Ultra-Soleil / Ultra-Lune (2026-12-11) : mêmes îles (archive a/2/3/8), côtes refaites, et une 5e carte sans géographie
   (`Space` : l'Ultra-Dimension). Le guide des lieux de Pokébip d'Ultra a **les plans du guide officiel** (routes en rouge) :
   les chercher en premier. Pour un jeu 3D sans tuiles de routes, demander tout de suite les liaisons à Pokébip, contrôler les placements sur l'île
   agrandie (alpha compris) avec la grille des cases, et montrer l'aperçu sur l'image du jeu.
   **Let's Go** (Kanto, 2026-12-11) : un remake reprend la carte de son jeu d'origine (`Kanto with { … }`) : renommer les
   lieux d'après ses tables, refaire les pastilles dont le nom s'allonge (les théories `Maps_…` disent lesquelles), ajouter
   ou retirer les lieux qui diffèrent (fiche, « Carte de Kanto (Let's Go …) »). Même méthode pour **Diamant Étincelant /
   Perle Scintillante** (2026-12-12, `Sinnoh with { … }`, `BdspNames`) : comparer d'abord les lieux des deux tables
   (script Python sur les `new(CompletionSection.…, "Lieu"`) ; lieux sans objectif retirés (une route reste, grise),
   lieux nouveaux en pastilles sur leur route, Grands Souterrains hors carte.
   **Légendes Arceus** (Hisui, 2026-12-12) : carte du jeu de Pokébip, régions en surfaces. Sans carte des régions marquées,
   envoyer à l'utilisateur la carte avec des **secteurs numérotés** (page HTML) et lui demander la région de chacun ;
   limites communes recalées sur les rivières et lissées (`outils/completion_hisui_carte.py`). **Un lac doit être dans le
   même chemin de `Land` que sa terre** (sinon tache de terre). Pour regarder un aperçu local : petit serveur
   `http.server` par `launch.json` (le navigateur ne capture pas un fichier local).
   **Épée / Bouclier** (Galar, Isolarmure, Couronneige, 2026-12-11) : ROM Switch chiffrée, modèles pris sur Pokébip (plan de
   Galar et plan des Terres Sauvages du guide officiel, carte de l'Isolarmure) et capture de Couronneige donnée par
   l'utilisateur (`outils/completion_swsh_carte.py`). Zones ouvertes
   en **surfaces** (`Area`, `SeaArea` pour une mer, sous la terre et à moitié transparente) ; une carte bien plus haute que
   large **défile** (`Scroll`, choix de l'utilisateur). **Une image collée dans la conversation n'arrive pas sur le
   disque** : demander tout de suite le fichier (son chemin).
   **Écarlate / Violet** (Paldea, Septentria, Terra-Dôme, 2026-12-17) : les cartes de Pokébip et de Poképédia sont
   l'illustration officielle **en perspective** (inutilisable) : demander des **captures de la carte du jeu vue de dessus**
   (cette fois collées dans la conversation, elles étaient sur le disque, dossier `images` de la session). Un monde
   ouvert : zones découpées d'après des **graines** posées à la main (`outils/completion_sv_carte.py`), limites en
   chaînes communes lissées ; brouillon (zones en couleur, villes, pastilles numérotées sur la capture) validé par
   l'utilisateur avant le code. Les voisins de chaque lieu : « À proximité » de Pokébip, à relever pour tous les lieux
   d'un coup (`fetch` des pages depuis le site). Les tables écrivent « nº » (U+00BA), pas « n° ».
   Un jeu dont les îles sont sur plusieurs cartes (Îles Sevii) : groupes d'îles déplacés d'un nombre entier de cases,
   disposition proposée en aperçu texte dans le formulaire (un caractère par case) avant de coder. Chemins sans numéro :
   `Trail(nom, …)` (bandes sans texte). Nom de carte au pluriel : `CompletionMap.Title` (« Carte des Îles Sevii »).
4. **Tests** (copier ceux de Kanto pour la région) : tous les lieux des tables sur la carte ou dans `Inside`, formes dans
   la carte, routes sans chevauchement, pastilles au milieu de leur route sans rien toucher, noms des villes collés et
   libres, statuts, `ZoneSteps`, adresses. Les messages d'échec nomment la collision (« Le nom de Safrania couvre
   Route 8 ») : changer le côté du nom, la place de la pastille ou l'écart, et relancer. Largeur d'un nom estimée à
   0,22 case par lettre (villes) et 0,18 (pastilles), mesurée avec `getComputedTextLength` dans le navigateur.
5. **Navigateur** : instance de test, une sauvegarde du jeu (`MonsutaPotaru.Tests/Sauvegardes/`), la carte à 1280 × 900
   et à la taille de l'écran de l'utilisateur (3440 px à 150 % : 2293 × 960 en CSS). Les captures sont réduites à 800 px de
   large : pour juger, mettre le seul SVG dans la page (`document.body`) à 780 px (vue d'ensemble) ou 1 600 px (détails,
   en faisant défiler), dans une fenêtre de 800 × 600.
   Arrêter l'instance avant de lancer les tests (elle verrouille la DLL du dossier de compilation).
6. **Docs** : fiche `completion.md` (nouvelle section de la région, règles en bref), `organisation.md` si un fichier est
   créé, README (crédit de l'image modèle), guide du joueur et manuel du développeur (sous-agent).
