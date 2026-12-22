# Parc

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Page `Park.razor`, service `ParkService`, affichage et animation `wwwroot/js/parc.js` (Phaser), modèle
sans affichage `wwwroot/js/parc-modele.js` (voir « Modèle sans affichage »).

Projet à venir (refuge, IA par espèce) : `docs/projet-parc.md`.

## Plusieurs parcs (`Parks`, `ParkLandscapes`)
- Table `Parks` (compte, `ParkLandscape`, `Expansions`), index unique (compte, paysage) ; `ParkMembers.ParkId` (clé
  `BankPokemonId` inchangée : un Pokémon dans un seul parc). Migration `ParkLandscapes` : une Forêt par compte avec
  l'ancienne colonne `AspNetUsers.ParkExpansions` (supprimée), ses Pokémon rattachés. Vérifiée sur une copie de la base de
  l'utilisateur le 2026-11-01 (Forêt à 3 agrandissements, 60 Pokémon gardés).
- **Piège de la migration** : EF reconstruit une table SQLite (clé étrangère ajoutée ou retirée) **à la fin** de la
  migration, quel que soit l'ordre des opérations. Dans le `Down`, la reconstruction de `ParkMembers` venait après
  `DROP TABLE Parks`, qui la vidait (cascade) : reconstruction écrite en SQL avant la suppression. Regarder le SQL avec
  `dotnet ef migrations script <après> <avant>` dans la copie du projet.
- La Forêt est créée à la première visite (`ListParksAsync` → `EnsureForestAsync`, `INSERT OR IGNORE`), pas à
  l'inscription. `BuyAsync` : `INSERT OR IGNORE` (0 ligne : déjà acheté) puis débit, dans la même transaction.
- Tout numéro de parc vient du navigateur (liste déroulante) : chaque méthode filtre sur `OwnerId` (« Ce parc n'existe
  pas. »). `ParkServiceTests.ParkOfAnotherPlayer_IsRefused`.
- Nouveau paysage : une valeur de `ParkLandscape`, ses cartes `{MapName}-{taille}.json`, une ligne dans chaque méthode de
  `ParkLandscapes` ; `ParkHabitats.Load` et la fenêtre d'achat le prennent d'eux-mêmes. Un paysage réservé à certains
  Pokémon : `ParkLandscapes.Refusal` (raison courte, ou null), repris par `ListCandidatesAsync` (`ParkCandidate.Refusal` :
  grisé) et revérifié par `SetAsync` (`ParkService.RefusalMessage`).
- Fenêtre de choix : `ParkCandidate.Locked` (pas de sprites ou `Refusal`) → `PokemonSlot Locked`, rangés après les
  autres (`OrderBy` stable : chaque groupe garde son ordre). Le gris (`.slot.locked img` : noir et blanc, opacité 0,45)
  est le style commun des cases verrouillées : il vaut aussi pour les cases bloquées de « Transfert ».
- **Règle de l'utilisateur pour tout nouveau parc (2026-11-01) : une bordure de carte comme celle de la forêt, 2 à 3
  cases de large à l'œil** (arbres, palmiers ou rochers serrés, sans trou), à vérifier sur l'aperçu de la dernière taille.
  Forêt : `foret` de `generer-parc.py`, 6 cases en haut, 5 ailleurs, ± 2,2 ; plage et volcan : `EPAISSEUR` = 4,4 ± 0,9
  dans `generer-plage.py`, `generer-volcan.py`, `generer-desert.py` et `generer-ocean.py` (2,4 donnait une seule rangée trouée) ;
  montagne : la forêt de sapins de la forêt (6 en haut, 5 ailleurs, ± 2,2), les massifs hors d'elle ;
  grotte : 3,6 ± 1 de roche (plus l'anneau de pierres, et le mur sous le bord du haut). Compter large : une case cachée sans décor reste libre, et
  un palmier ou un gros rocher prend deux cases de profondeur.

## Agrandissements (`ParkService`)
- Capacité `CapacityOf(Park.Expansions)` = 20 + 20 par agrandissement, `MaxExpansions` = 3, par parc. `ExpandAsync` :
  dans une transaction, `ExecuteUpdate` conditionnel sur la taille (`< MaxExpansions`) dans la transaction du paiement
  (`InventoryService.PayAsync`, payé par la sauvegarde choisie) ; taille déjà au maximum : l'achat renvoie une erreur et
  le paiement est annulé. Ligne de journal `WalletOperationKind.ExpandPark`
  (« Forêt : 20 → 40 Pokémon ») ; achat d'un parc : `BuyPark` (libellés dans `Inventory.razor`).
- `SetAsync` au-dessus de la capacité : accepté seulement si les Pokémon voulus sont tous déjà au parc (anciens parcs de
  30 ou de 25). La fenêtre de choix suit la même règle (`!c.InPark`).
- Après l'achat, `Park.razor` rafraîchit `WalletState` (Pokédollars de la barre du haut) et redémarre le parc (`StartEngine` : `dispose`
  puis `create` avec `map` = `ParkLandscapes.MapName` et `size = Expansions + 1`) ; de même après un achat ou un
  changement de parc dans la liste.
- **Planches gardées par le module** (`sheets`) d'un jeu de Phaser à l'autre : une texture doit être recréée dans chaque
  jeu (`shadowOf` vérifie `textures.exists`). Sans : la texture « manquante » de Phaser, un carré noir à la place des
  ombres (vu au redémarrage après un achat, et en revenant sur la page sans la recharger).

## Repris par le cache-cache (2026-11-23)
- `create` accepte `names: false` (pas de nom au survol) et `fill: true` (canvas sur toute la place qui reste, zoom
  de départ où toute la carte se voit, puis crans entiers ; voir `cache-cache.md`), et l'objet rendu a `focus(id)` (vue centrée, Pokémon arrêté face
  à nous, cercle jaune `spotlightRing` qui pulse ; `null` l'efface). Un changement de `parc.js` se vérifie aussi dans le
  cache-cache (`docs/claude/cache-cache.md`).

## Sprites
- `PokemonSprites.DonjonFolder` (forme, Méga, chromatique, femelle). Formes de SpriteCollab (`images/donjon/formes.json`,
  écrit par `outils/images.py donjon` depuis son `tracker.json`) rapprochées des noms de PKHeX : nom compacté (« Mega X »
  ↔ « Mega_X »), noms de PokéAPI, mots retirés à la fin (« Paldea Combat » ↔ « Paldea »), puis seul nom qui commence
  ainsi (« Dusk » ↔ « Dusk_Mane »). ~240 formes de PKHeX trouvent leur sprite ; les autres n'en ont pas encore chez
  SpriteCollab (casquettes de Pikachu, coupes de Couafarel...).
- Une espèce peut aller au parc si `images/donjon/<espèce sur 4 chiffres>/AnimData.xml` existe (`HasDonjonSprites`).
- SpriteCollab centre chaque image sur le même point, les pieds 4 à 10 px sous le centre (le dessin remonte l'image de
  6 px de sprite pour poser les pieds sur l'ombre).

## Carte (Tiled, pack Cute Fantasy)
- `wwwroot/parc/parc-1-1.json` à `parc-1-4.json`, une par taille (dans Git : numéros de tuiles seulement), écrites par
  `outils/carte-parc.py <carte .tmx>` (nom tiré du fichier : `Parc_1-2.tmx` → `parc-1-2` ; exporte le `.tmx` avec
  `tiled.exe --embed-tilesets --export-map json`, vérifie, copie les planches). Planches dans
  `images/parc/tuiles/<nom du fichier du pack>` : **jamais dans Git** (licence : ni redistribution ni revente, même
  modifié), envoyées par `deploy\fond-parc.cmd`, rapatriées par `recuperer-images.cmd`. Sans elles : herbe unie (`GRASS`).
- **Planches protégées par le jeton du jour** (2026-12-15, `Services/ParkTileTokens.cs`, singleton) : servies seulement
  avec `?jeton=…`, sinon **404** (Program.cs, avant `UseStaticFiles`). Le jeton = la date UTC signée par Data Protection
  (`CreateProtector("MonsutaPotaru.ParkTiles")`, clés du serveur : il survit à un redémarrage), **signé une fois par
  jour** (`Current`, gardé en mémoire : sinon un texte différent à chaque fois, et plus de cache du navigateur) ; celui
  de la veille reste bon (parc ouvert à minuit), avant-hier refusé. Donné par la page à `parc.js` (option `tilesToken`,
  ajoutée à `TILES_URL + tileset.image`) : `Park.razor` (`StartEngine`) et `HideSeek.razor` (`StartBoard`, **invités
  sans compte compris** : ils n'ont pas de cookie, c'est pourquoi ce n'est pas une affaire de connexion). Une planche est
  reconnue par **le fichier que UseStaticFiles servirait** (`IsTile` : chemin complet sous `images/parc/tuiles/`, sans
  la casse), pas par le début de l'adresse : `/images//parc/tuiles/…` y mène aussi. Limite connue (dite à
  l'utilisateur) : qui affiche un parc peut toujours garder les planches de son navigateur ; le jeton empêche les liens
  permanents, le téléchargement du pack par un script et les robots. Tests : `SiteTests.ParkTiles_AreServedOnlyWithTheTokenOfTheDay`
  (sans jeton, autre chemin, jeton inventé ou d'un autre usage, hier, avant-hier), `ParkPageTests`, `HideSeekPageTests`.
  Pour essayer une planche à la main : `/images/parc/tuiles/<fichier>?jeton=<celui de la page>` (onglet Réseau).
- Pack : `C:\Sources\Asset_Cute_Fantasy` (+ Desert, Dungeons, ShroomLands, Volcano), tuiles 16 px. Les jeux de couleurs
  vont par numéro : `Grass_Tiles_2`, `Grass_2_Middle` et `Water_Tile_2` ont la même herbe.
- Cartes de l'utilisateur : `C:\Sources\Parcs` (`Parc_1-1.tmx` à `Parc_1-4.tmx` = les cartes du site, `Plage_1-*` : la plage, sorties telles
  quelles de `outils/generer-parc.py` : les corriger dans le script, pas dans Tiled ; bordures d'eau et de chemin
  automatiques, forêt en quinconce, graine fixe ; `Parc_1.tmx` : l'ancienne carte unique). Python du système sans Pillow :
  un `venv` dans un dossier temporaire. Lancer
  `python outils/generer-parc.py C:/Sources/Asset_Cute_Fantasy/Cute_Fantasy C:/Sources/Parcs <dossier des aperçus>`,
  puis `python outils/carte-parc.py C:/Sources/Parcs/Parc_1-<n>.tmx` pour chacune ; comparer l'ancien et le nouveau JSON
  calque par calque (seules les cases voulues doivent changer). Objets de plusieurs lignes (bancs, gros rochers) : toutes
  leurs lignes bloquées (le 2026-10-31, le dossier des bancs ne l'était pas : on marchait dessus).
- **Tailles** (`ZONES` du générateur, rectangle « Parc » de chaque carte ; « Départ » reste la première, la dernière est
  la carte entière : l'utilisateur veut retrouver toute la carte d'origine une fois tout débloqué) : le parc entier
  est tiré une fois (objets enregistrés dans `objets`, tuiles et cases bloquées), puis `taille(zone, libres_avant)` :
  forêt hors de la zone avec une **lisière irrégulière** (0 à 2 cases vers l'intérieur, `LISIERE` ; moins que l'écart de
  5 cases au moins entre deux zones), qui contourne les objets et plans d'eau tenant dans la zone ; l'eau coupée devient forêt ;
  arbres de forêt tirés d'après leur case (les mêmes d'une taille à l'autre) quand les deux cases du tronc sont boisées
  (feuillage qui déborde en bas sur la zone : un objet de la zone qui le croise n'est pas posé) ; buissons sur le reste ;
  toute la forêt bloquée, sauf le bord sans arbre de la forêt d'origine (bordure, bosquets) dans la zone : de l'herbe où
  l'on marche, comme sur la carte du parc entier ; objets gardés s'ils sont tout entiers dans la zone et ne bloquent aucune case libre de la
  taille d'avant ; poches d'herbe enfermées → buissons. Le script s'arrête si une taille bloque une case libre de la
  précédente (`ParkMapTests` le vérifie aussi). Libres : 362, 999, 1 784, 3 062 cases (14 à 30 par
  Pokémon).
- **Moteur commun** `outils/parc_carte.py` (classe `Carte` : jeux de tuiles, `animer` (tuiles animées de Tiled, écrites
  dans le jeu de tuiles du `.tmx`), calques, `poser`, `essayer`, `boucher_poches(zone, decors, bloque, remplissage)`,
  `ecrire_carte` (`autres` : calques de tuiles en plus, après « Collisions » ; `fond` : couleur de fond ; `lumieres` : calque
  d'objets « Lumières » ; sans eux, le `.tmx` est le même qu'avant),
  `apercu` ; fonctions de formes). Les générateurs
  gardent leur paysage et l'ordre de leurs tirages. Refonte du moteur : régénérer les deux parcs dans un dossier
  temporaire et comparer avec `cmp` (`.tmx` et aperçus identiques ; seuls les chemins des planches changent si le dossier
  de sortie change). Chemins des planches normalisés (`../Cute_Fantasy_Desert/...` pour l'extension).
- Tiled 1.12 installé (`C:\Program Files\Tiled`, `tmxrasterizer.exe` rend une carte en PNG pour vérifier).
- Calques lus, **dessinés une seule fois** au démarrage : « Sol » + « Décors » dans une `RenderTexture` (profondeur 0),
  brouillard hors « Parc » dans une autre (3 ; `FOG.steps` marches superposées, une par case à partir de la deuxième :
  la lisière reste claire). Ombres (1,9). Nuit (4, cachée le jour), nom et « z » (6).
  « Collisions » : toute tuile = case bloquée, jamais dessiné. « Zones » : « Départ » (vue de départ : sa hauteur donne
  le zoom, son centre la position) et « Parc » (`ground.area` : les Pokémon y restent ; sans lui, « Départ »).
  `create(..., { map, size })` charge `{map}-{size}.json` (`MAP_URL` ; `parc-1` si `map` n'est pas un nom simple).
- **Feuillages triés** (`foliage`) : une tuile de « Devant » appartient au tronc = première case sous elle (même colonne)
  qui bloque ou n'a plus de feuillage. Profondeur `depthOf(ligne du tronc × 16 + 8,5)`, comme les Pokémon
  (`depthOf(pieds)`) : pieds au-dessus du milieu du tronc = derrière. Morceaux = feuillages d'une même ligne de troncs à
  moins de 4 cases d'écart (84 à 122 avec la forêt dense, texture de 1280 × 1272 au plus ; 0,04 ms par image sans
  Pokémon, mesuré le 2026-10-31), rangés par étagères dans une seule `DynamicTexture` « feuillages » (une
  `Image` par morceau). Dessin d'un morceau : toutes les tuiles du calque `visible = false` sauf les siennes,
  `setSkipCull(true)` (dessiné ailleurs qu'à sa place). Dans la forêt, deux arbres en quinconce se chevauchent : le haut
  d'un feuillage peut prendre le tronc d'un voisin (cases bloquées, aucun Pokémon : sans effet).
- `ParkMapTests` : calques en CSV, jeux de tuiles incorporés avec un simple nom de fichier, « Départ » dans la carte,
  toutes ses cases libres reliées (même règle de diagonale que `parc.js`).

## Plage (`outils/generer-plage.py`, `ParkLandscape.Beach`)
- `Plage_1-1.tmx` à `Plage_1-4.tmx` dans `C:\Sources\Parcs`, puis `carte-parc.py` → `plage-1-{taille}.json` (le nom vient
  du fichier). Mêmes arguments que `generer-parc.py` ; aperçus `plage-<n>.png` et `plage-<n>_collisions.png`.
- Types de cases vus sur le site le 2026-11-01 (zone de 40 × 31, la taille 2 depuis) : 806 eau, 418 sable, 16 aucun (le
  ponton).
- **65 % de mer, 35 % de sable** dans la zone des tailles 2 à 4 (choix de l'utilisateur, 2026-11-01 ; tolérance de
  `ParkMapTests.Beach_IsAboutTwoThirdsSea_AtEverySize` : 60-70 % de mer, 30-40 % de sable ; Eau heureux, Feu malheureux,
  Normal normal). Taille 1 = la vue de départ, moitié plage moitié mer : 52,5 % de mer (test : 51-55 %, les Eau encore
  heureux, plus de 50 %). Le script affiche les parts : 44,2 / 33,7 / 34,9 / 37,0 % de sable. Réglages : `COTE` (ligne de la
  côte, 20), `ZONES` (le haut de chaque zone placé pour que la côte en soit au tiers), anses aux deux bouts (moins de sable
  dans la dernière taille, que la bordure haute de palmiers enrichit en sable). Une ligne de `COTE` = ~1 à 3 points de
  sable selon la taille.
- La mer et l'écume (bord du sable, tuiles de bordure de `Beach_Tiles`) sont bloquées. **Zones choisies par
  l'utilisateur** (dans Tiled, 2026-11-01, puis reportées dans `ZONES`) : « Départ » (24 × 20), 40 × 31, 56 × 43, toute
  la carte, soit 8,2 / 8,0 / 10,2 / 13,2 cases de sable libres par Pokémon (le test en exige 7 pour la plage, 14 pour la
  forêt ; les types Eau nagent en plus dans la mer). Une zone déplacée dans Tiled : la reporter dans `ZONES` (arrondie à
  la case) et régénérer, sinon le sable et la mer hors de la nouvelle zone restent visibles et libres.
- Bordure de la carte entière (`bordure_carte`, visible à la taille 4) : `EPAISSEUR` = 4,4 ± 0,9 cases (2,4 avant le
  2026-11-01 : une seule rangée de palmiers, trouée). Une case de bordure sans palmier ni rocher reste du sable libre, et
  un palmier ou un gros rocher demande deux cases de profondeur : il faut ~4 cases pour en voir 2 à 3. Elle sert aussi de
  lisière aux objets : la changer déplace quelques objets à toutes les tailles.
- Bords du sable : le sable est la forme (`PLAGE`, premier des six groupes de `Beach_Tiles`, les autres sont des variantes
  de l'écume), prolongée hors de la carte (`hors_carte` : pas de bordure le long du bord). `nettoyer_cote` nettoie le
  sable puis la mer jusqu'à ce que rien ne change. Sol tiré case par case (`tirage`) : le même à chaque taille.
- Ce qui n'est pas acheté (`cache_de`) : cocoteraie en quinconce sur le sable (`Palm_Tree_2` de Desert, le droit 2 × 3 ou
  le penché 2 × 2 une case plus bas) avec des buissons, **récif** de gros rochers 2 × 2 d'`Outdoor_Decor` (colonnes 4-7,
  lignes 11-14) en quinconce dans la mer, petits rochers dans les trous et sur l'écume. Les îlots hors de la zone sont
  retirés du sable (rien à deviner) ; chaque îlot tient dans un seul anneau entre deux zones et porte un palmier.
- Ponton : `Wooden_Deck_Tiles` 0/1 et 5/6 (planches à cheval sur deux colonnes, fond transparent) dans « Décors » au-dessus
  du sable, de l'écume et de la mer ; ses cases sont débloquées (`debloque`), type de case « aucun ». Poteaux du bout
  (28/29) bloqués. Barque (`Boat`, lignes 1-2) à côté.
- Objets : grands palmiers (`Palm_Tree_1`, 3 × 4, pied bloqué en ligne 3 colonne 1), palmiers isolés (pied colonne 0),
  palmes tombées (2 × 2, on y marche), herbes des dunes, rochers du désert sur le sable, rochers dans la mer. Les noix de
  coco des planches de palmiers sont à cheval sur deux tuiles : pas utilisées.

## Volcan (`outils/generer-volcan.py`, `ParkLandscape.Volcano`, 2026-11-01)
- `Volcan_1-1.tmx` à `Volcan_1-4.tmx` dans `C:\Sources\Parcs`, puis `carte-parc.py` → `volcan-1-{taille}.json`. Mêmes
  arguments que les autres générateurs ; aperçus `volcan-<n>.png`. Zones du parc 1 (24 × 20, 40 × 30, 56 × 40, tout).
- Choix de l'utilisateur : **tout de type volcan** (la règle `Cute_Fantasy_Volcano/` de `carte-parc.py` ; le pont :
  aucun), **plateau et coulées**, lave pour les Feu « de temps en temps », cascades et bulles animées.
- **Modèle de l'utilisateur** (2026-11-01, après « un peu trop de lave ») : il a peint dans Tiled sa version de la
  taille 4, gardée dans `C:\Sources\Parcs\Volcan_1-4_modele.tmx` (puis sa version avec les deux ponts ;
  `Volcan_1-4.tmx` est réécrit par le générateur) : un
  **grand lac** en haut qui alimente trois cascades (gauche, départ, droite ; celle du milieu à droite retirée, il l'avait
  cachée sous des tuiles de « Devant »), la mare sous le pont agrandie, la mare de la cascade de gauche fondue avec sa
  voisine, une mare en bas au centre ; plus de mares à gauche ni en haut. Ses contours sont repris ligne par ligne
  (`bandes`) ; « corriger » = bords de lave, objets sous la lave, collisions. Comparer un modèle avec le générateur :
  différences calque par calque, puis rendu des deux (`tmxrasterizer.exe --hide-layer Collisions`).
- **Quantité de lave** : 16,9 / 19,7 / 30,8 / 18,7 % (la dernière avec la bordure ; 14 à 29 % de lave libre). Le grand
  lac déborde des zones 1 à 3 : sa lave est coupée à la lisière (on en voit le bas dès la vue de départ, au-dessus de la
  cascade). **Malentendu à ne pas refaire** (avant le modèle) : rétrécir toutes les mares de 15 % a été refusé, « pas
  réduire la surface des lacs, mais la présence totale de la lave ».
- **Règle de l'utilisateur pour toute cascade (eau ou lave, 2026-11-01) : jamais rien en amont ou en aval, « ça doit être
  logique »** : un lac au-dessus (ou la cascade collée à la bordure de la carte), et en aval une coulée ou un lac. Ici :
  `lac(cascade, rx, graine)` (4 lignes au-dessus, les 2 dernières pleines sur la largeur de la cascade, sans objet : un
  rocher de lave y barrait l'écoulement, rien n'est posé sur les 3 lignes au-dessus d'une cascade), coulée, mare. Vérifié
  par le script (lac, cascades, coulées et mares d'un seul tenant ; lac libre au-dessus et coulée en dessous de chaque
  cascade montrée) et par `ParkMapTests.Volcano_EveryCascade_HasALakeAbove_AndLavaBelow`.
- Planche `Volcano_Tiles` (29 colonnes) : sol = tuiles de roche craquelée qui se raccordent toutes (aucune tuile unie :
  `SOL_LISSE`, `SOL_CRAQUELE`, `SOL_BRULANT` fendue de lave près des coulées). Lave = la forme (`LAVE` : bords 181-241 avec
  la lueur rouge, coins rentrants 184/185/213/214, centre 211, croûtes 186-246) ; les piliers et murs de la planche (12-28,
  41-173) ne sont pas utilisés : ils ne se raccordent pas à la cascade.
- **Cascade** (`Volcano_Lavafall`, 54 colonnes : 18 images de 3 × 5 tuiles) : posée dans « Décors », bloquée, animée
  (`carte.animer`, 110 ms par image) ; le lac au-dessus déborde dans la cascade, la coulée part sous le bouillonnement. Pour les bords, la forme de la lave comprend les cases des cascades (`forme_de`).
- **Groupes** (le grand lac avec ses cascades, coulées et mares ; ou une mare seule) : un groupe tout entier dans la zone
  (`dans_la_zone`) est contourné par la lisière ; sinon sa lave est coupée à la lisière (`nettoyer(lave - cache)`), les
  cases retirées par le nettoyage portent un rocher (bloquées : elles redeviennent de la lave plus tard, une case libre ne
  doit pas être reprise). Une cascade n'est montrée que tout entière.
- **Toute case bloquée hors de la lave porte un décor** (le script s'arrête sinon, `ParkMapTests` le vérifie) : `parc.js`
  prend une case bloquée de type volcan sans décor pour de la lave libre. Les bulles sont dans le calque « Bulles », pas
  dans « Décors », pour cette raison.
- Ponts (`PONTS`, `Volcano_Bridge`, colonnes 3 à 7 : les poteaux sont à cheval sur deux cases) : celui de la coulée de
  départ, et deux posés par l'utilisateur dans Tiled (dans « Devant », le 2026-11-01 : repris dans « Décors ») sur les
  coulées de gauche et de droite. Coulée droite sur 4 lignes sous chaque pont (`sous_pont`), pas de lave aux deux bouts
  (`bouts_de_pont`), rien de posé devant ; tablier débloqué, seule la lave dessous bloquée : les poteaux des bouts
  laissent passer (le pont de droite commence sur la dernière colonne de la taille 2, où ses cases sont libres : des
  poteaux bloquants l'empêchaient d'être posé). Arbres de braise (`Volcano_Plants`) jamais à moins d'une case
  de la lave (`loin_de_la_lave` : un feuillage débordait sur une mare).
- Hors de la zone : champ de gros rochers 2 × 2 en quinconce (`Volcano_Rocks` : amas, buttes, tours), petits rochers
  ailleurs, toutes bloquées.

## Désert (`outils/generer-desert.py`, `ParkLandscape.Desert`, 2026-11-02)
- `Desert_1-1.tmx` à `Desert_1-4.tmx` dans `C:\Sources\Parcs`, puis `carte-parc.py` → `desert-1-{taille}.json`. Mêmes
  arguments que les autres générateurs ; aperçus `desert-<n>.png`. Zones du volcan.
- Choix de l'utilisateur : dunes, plateau et oasis ; cactus, plantes, rochers et acacias ; teinte 1 (planches `_1`) ; hors
  zone, cactus et rochers serrés ; zones du volcan. Puis (2026-11-03, « très laid ») : **aride, un seul point d'eau**, herbe
  seulement autour de l'eau, plateau plus petit et à deux étages, plus de végétation en haut. Sable 52 / 71 / 76 / 87 %
  (test : 50-56 / 68-80 / 68-80 / 82-90, et plus de la moitié).
- **Depuis le 2026-11-03 au soir, les quatre cartes sont retouchées à la main par l'utilisateur** (tailles 1 à 3 dans
  Tiled, acacias sans ombre « volants » remplacés partout par l'acacia avec ombre) : **ne plus relancer
  `generer-desert.py`** sur `C:\Sources\Parcs` (il les écraserait et pose encore l'acacia sans ombre une fois sur deux) ;
  après une retouche, seulement `carte-parc.py` sur chaque carte. Un acacia peint dans « Sol » laisse un trou : le
  ranger dans « Devant » (lignes 0-1) et « Décors » (tronc, ombre), sans le supprimer.
- **La taille 4 est sa carte** : il l'a retouchée dans Tiled (`Desert_1-4_modele.tmx` : marche du plateau ;
  `_modele2` : corniche, rebords ; `_modele3` : la version validée ; `_modele4` : la même avec des remous qu'il a refusés).
  Ses retouches sont reprises **telles quelles** dans le générateur (`SOL_FORCE`, `DEVANT_FORCE`, `BERGES`, corniche,
  marche) : `generer-desert.py --seulement 4` doit redonner `Desert_1-4_modele3.tmx` à l'identique (comparer calque par
  calque ; le 2026-11-03, identique octet pour octet). Toute retouche du générateur : refaire cette comparaison.
- **Leçons** (2026-11-03, plusieurs allers-retours ratés) : la planche des falaises du désert et les bords de plage ne se
  raccordent pas d'eux-mêmes ; les essais de raccord « à l'œil » sur des aperçus réduits ont été mauvais. Regarder chaque
  raccord agrandi (×6 à ×8) avant d'envoyer ; laisser l'utilisateur dessiner les raccords dans Tiled et les reprendre.
  Refusés : pointes de cascade entourées de rebords (blocs découpés), remous de `Desert_Water_Foam_Animation` (« immonde »),
  ronds de dunes (carrés clairs), prairies, deux petites oasis.
- Cascade : seule la chute (lignes 2, 3, 3 de la planche, 3 lignes du flanc ; les lignes 4-5 ont des cailloux, refusés).
  Le ruisseau se resserre à **une case** sur les deux lignes au-dessus (`GOULOTS`, posés après le nettoyage), avec les
  pointes de la cascade de part et d'autre (tuiles 1, 18, 20 dans « Sol », coins 79/81 dans « Devant ») ; une case de
  sortie en dessous, entre deux berges droites.
- Objet bloquant coupé par la lisière : son pied visible porte un petit décor bloqué (sinon il ne peut pas apparaître à la
  taille suivante, et la taille 4 perdait des acacias). Cacher l'objet entier se propageait d'objet en objet (moitié de la
  vue de départ cachée) : refusé.
- **Planches** (lues le 2026-11-02, aucun exemple fourni avec le pack) :
  - `Desert_Cliff_Tiles_1` (13 colonnes) : le **sol de sable** est dans cette planche (en bas à droite : 128 uni, 139/140
    à peine marqués, ronds de dunes 2 × 2 en (9, 5) et (9, 7)) : règle tuile par tuile `DESERT_CLIFF_TILES` de
    `carte-parc.py` (sable, escaliers = aucun, le reste falaise). Plateau rectangulaire seulement (pas de coin rentrant) :
    rebord **hors du dessus** (14 15 16 au-dessus, 27 et 29 sur les côtés : le dessus lui-même est transparent, le sable du
    sol), flanc de 3 lignes sous la dernière ligne du dessus (40-42, 53-55, 66-68, colonne du milieu répétée). Escaliers
    3 × 3 (22-24, 35-37, 48-50) à la place du flanc. Le groupe (colonnes 4-6) au rebord épais et 70/71 : pas utilisés.
  - `Desert_Cliff_Waterfall_1` : 6 images de 3 × 6 tuiles (18 colonnes), les pointes de roche à cheval entre deux images.
    Lignes 0-1 : le ruisseau entre deux pointes, faites pour avoir de l'eau des deux côtés ; 2-4 : la chute ; 5 : le pied
    (cailloux en 4 et 5). Animée à 120 ms. (Les variantes 2 et 3 n'ont que 5 lignes.)
  - Eau : bords dessinés **dans le sable** (`Desert_Beach_Tiles_1`, le sable est la forme, coins rentrants 3/4/8/9),
    eau unie `Desert_Water_Tiles_1` 10. Le bord (écume) est bloqué, les Eau y nagent comme à la plage.
  - Herbe `Desert_Grass` : son bord passe **au milieu des cases** : tuile choisie d'après les quatre coins (`HERBE`),
    pleine (11) dans « Sol », bords dans « Décors » (aucun objet sur un bord d'herbe : `bord_herbe`). Anneau autour de
    l'eau (`anneau`, distance à l'eau), mesuré depuis l'eau d'avant la berge de la corniche (dessin validé).
  - Petit rebord sans flanc (79-81, 92, 94, 105-107) : `carte-parc.py` lui fait garder le type du dessous.
  - Cactus de `Cactus.png` : 2 × 2, **à cheval sur deux colonnes** (colonnes 2k et 2k+1), haut dans « Devant ». Acacias
    5 × 4 (avec l'ombre) ou 5 × 3, tronc en colonne 2.
- **Piège** : avec des bords dans le sable, une eau qui apparaît à l'agrandissement rend son bord bloqué. Le sable au bord
  de l'eau encore cachée est donc bloqué (un rocher) dès la taille d'avant ; sinon le script s'arrête (cases libres perdues).
- Morceaux d'herbe (celle du lac, celle de l'oasis) montrés seulement si 60 % au moins sont hors de la lisière, avec une
  case de sable entre l'herbe et ce qui est caché (sinon 49,6 % de sable dans la vue de départ : Sol pas heureux).
- Vue de départ : 11,3 cases libres par Pokémon (`ParkMapTests` : 11 au désert, 14 ailleurs sauf la plage).
- Essai (première version, 2026-11-02 (instance de test, achat dans la vraie page puis 15 min simulées aux tailles 1, 2 et 4) : nageurs
  47-54 % du temps dans l'eau, volants 7-15 % au-dessus, marcheurs jamais, aucune case interdite ; types de cases lus par
  `parc.js` : flanc et rebord falaise, escaliers aucun, eau et cascade eau, herbe végétation.

## Océan (`outils/generer-ocean.py`, `ParkLandscape.Ocean`, 2026-11-03)
- `Ocean_1-1.tmx` à `Ocean_1-4.tmx` dans `C:\Sources\Parcs`, puis `carte-parc.py` → `ocean-1-{taille}.json`. Mêmes
  arguments que les autres générateurs ; aperçus `ocean-<n>.png`. Zones du volcan.
- Choix de l'utilisateur : **pas de plage** ; **seuls les nageurs** viennent (« les autres ne peuvent pas venir » ; pas les
  volants seuls), grisés dans la fenêtre de choix avec la raison ; des **îlots pas bloqués** ; récif de rochers autour ;
  rochers animés dans l'eau. Pas choisis : poissons animés, barque et rondins. Première version (~90 % d'eau, 20 îlots,
  remous d'écume) refusée : « beaucoup trop d'îlots, ça doit être un océan » → **trois îlots, aucun dans la vue de
  départ**, plus d'écume (2026-11-03). Eau : 100 / 99 / 96,7 / 98,2 % (test : 95 % au moins).
- **Sans terre** (taille 1) : `Ground.openLiquid` part de la case d'eau la plus proche du centre de « Départ » (sinon
  aucune eau libre : elle est comptée depuis la terre) ; `randomSpot(LAND)` rend de l'eau, `destination` toujours l'eau.
  Les tests partent aussi de ce centre. À la taille 2, l'îlot de gauche, coupé, n'a que 12 cases de terre : des
  nageurs s'y serrent parfois.
- **Îlots en sable depuis le 2026-11-07** (« les îlots doivent être en sable ») : deuxième groupe de `Beach_Tiles`
  (`RIVAGE`, tuiles 5-9/35-39/65-67, sable uni 36, détails `Beach_Decor_Tiles` 0-3), bord par case (`bordure`, comme la
  plage) : l'écume est de l'eau bloquée sans décor, où l'on nage (`BEACH_TILES` de `carte-parc.py` ; la plage garde le
  premier groupe, dont l'écume reste du sable), le sable du milieu est libre (type Sable). Plus de fleurs. Terre : 8 / 59 /
  68 cases aux tailles 2 / 3 / 4 (un peu moins qu'avec l'herbe : l'écume prend le tour). L'ancien bord (ci-dessous) n'est plus utilisé. Essai (20
  nageurs, 15 min simulées, tailles 2 à 4) : aucune case interdite, 69 / 73 / 80 % du temps dans l'eau. Simulation :
  `spriteFolder` est une adresse (`/images/donjon/0007/`), un simple numéro ne charge aucun Pokémon.
- **Îlots (avant le 2026-11-07)** : `Water_Stone_Tile_1` (même disposition que l'herbe du désert : le bord passe au milieu des cases, tuile
  d'après les quatre coins d'herbe, `RIVAGE`) + `Grass_1_Middle` (même vert). Case à 3 coins d'herbe ou plus (tuiles 0,
  2, 6, 8, ou herbe pleine) = terre libre, type végétation (`WATER_STONE_TILES` de `carte-parc.py`) ; 1 ou 2 coins = eau
  bloquée sans décor, où l'on nage. Fleurs sur l'herbe pleine. Placés **à la main** (`ILOTS_PLACES` : centre, rayons ; un ovale plus un ou deux lobes,
  nouvelle graine tant qu'il touche un voisin à moins de 3 cases ou la bordure à moins de 2). Les anneaux entre deux zones
  sont trop minces pour y tenir un îlot : un îlot qui déborde de la zone est **coupé à la lisière** (`nettoyer(îlot -
  caché)`, bouts de moins de 4 cases de terre retirés) ; un agrandissement ne fait que gagner des coins d'herbe (le script
  vérifie qu'aucune case libre n'est perdue). Le hasard (bruit fort, îlots tirés au hasard) donnait des bras fins sans terre
  et trop peu de terre.
- Les îlots sont séparés : le test d'accès de `ParkMapTests` (et le script) passe par la terre **et l'eau libre** pour
  l'océan ; cases libres par Pokémon : terre + eau libre (20 à 45).
- Écume retirée (`Water_Foam_Animation`) : son eau est (0, 152, 220), la mer (0, 149, 233), un carré se voyait ; une
  copie recolorée la raccordait (si elle revient).
- Rochers animés (`Water_Rocks/Rock_*_Water_Anim`, 8 images d'une tuile, 150 ms), bloqués, à 2 cases au moins des îlots.
  « Enlève 30 % des rochers » (2026-11-03) : 3 sur 10 retirés **dans chaque anneau** entre deux zones (sur toute la carte
  d'un coup, la vue de départ n'en perdait aucun), les autres gardent leur place : 5 / 11 / 23 / 49 rochers.
  Toute case cachée porte un rocher (aucune case bloquée sans décor hors de l'eau libre, comme au volcan).
- Essai du 2026-11-03 (instance de test, achat et choix dans la vraie page, puis 15 min simulées aux tailles 1, 2 et 4,
  20 nageurs) : taille 1, 100 % du temps dans l'eau, répartis sur toute la vue ; tailles 2 et 4, 72-77 %, tous montés sur
  un îlot ; aucune case interdite, la nuit endormis dans l'eau ou à terre. Plage inchangée (67 %).

## Grotte (`outils/generer-grotte.py`, `ParkLandscape.Cave`, 2026-11-03)
- `Grotte_1-1.tmx` à `Grotte_1-4.tmx` dans `C:\Sources\Parcs`, puis `carte-parc.py` → `grotte-1-{taille}.json`. Mêmes
  arguments que les autres générateurs ; aperçus `grotte-<n>.png`. Zones du volcan.
- Choix de l'utilisateur : **grotte naturelle** (pas de rails ni de wagonnets), **un lac souterrain** qui grandit avec les
  agrandissements, **pénombre et halos**, cristaux et minerais, stalagmites et rochers, torches animées. Tous les Pokémon
  peuvent y aller.
- **Planches** (`Cute_Fantasy/Tiles/Cave`, aucun exemple avec le pack, lues le 2026-11-03) :
  - `Cave_Walls` (7 × 8) : deux anneaux de pierres qui passent **au milieu des cases** du bord d'une forme au milieu
    transparent : colonnes 0-2 avec du sol autour (`BASSIN` : un creux, ici le lac, l'eau dans « Sol » dessous), colonnes
    4-6 avec la roche sombre autour (`SALLE` : la salle où l'on marche, le sol dessous). Coins rentrants : les anneaux
    2 × 2 des lignes 3-4 (SE SO NE NO = 21 22 28 29 et 25 26 32 33 : l'ovale est le dehors). Mur sous le bord du haut d'une
    salle : 2 rangées (42/43/46/47 sur 49/50/53/54). Tuile 3 transparente.
  - **Aucune tuile sombre unie** dans tout le pack (cherché) : la roche vue de dessus = tuile 3 transparente sur la couleur de
    fond de la carte (`FOND` = `#391f21`, `backgroundcolor` du `.tmx`, lue par `parc.js` pour le rectangle sous la carte).
  - `Cave_Water` : eau unie 6, pied du mur dans l'eau 32 (sous le bord du haut du lac, dans « Sol » : on y nage).
    `Cave_Water_Animation` : ses 8 images sont **identiques** à la planche fixe (aucune animation, pas utilisée).
  - Sol : `Cave_Floor_Middle` uni, plaques de fissures 3 × 3 de `Cave_Floor_1/2` (lignes 2-4, bords estompés ; les 2 × 2
    serrées des lignes 0-1 font des carrés : retirées), `Cave_Floor_Decoration`. Objets : `Ores` colonnes 1-4 (les
    colonnes 5-7 sont des objets ramassés), `Cave_Decorations` (rochers moussus, stalagmites), `Big_Torch_Anim` (1 × 3 :
    flamme animée à 110 ms, manche, pied).
- **Tuile animée sous un décor** : `parc.js` dessine les tuiles animées par-dessus « Décors ». D'où la flamme dans
  « Décors » sans rien dessus, et l'eau du lac jamais animée.
- **La salle de chaque taille** (`salle_de`) : la zone, plus une case dehors pour l'anneau (trois en haut : l'anneau et les
  deux rangées de mur), avec un écart de 0 à 2 cases ; la zone reste libre (14 cases par Pokémon exigées : sinon l'anneau et
  le mur prenaient un quart de la vue de départ). `adoucir` : salle et roche sans morceau de moins de 2 × 2.
- **Lac** : `large` (couvert par des carrés 3 × 3, sans île enfermée) ; coupé à la salle de la taille, morceaux de 30 cases
  au moins ; le sol d'un lac encore caché porte un éboulis (bloqué). **Les pierres du bord sont praticables** : `openLiquid`
  de `parc.js` relie l'eau libre à la terre case par case, un bord bloqué rendait le lac inaccessible. Les pierres qui
  deviendront de l'eau plus tard (bord d'un lac coupé) sont bloquées. Le script vérifie que toute l'eau touche le bord
  praticable (`ParkMapTests` aussi). Eau libre : 0 / 4,5 / 8,7 / 5,6 % de la zone (la vue de départ n'en a pas : le lac
  est dans l'anneau de la taille 2).
- **Torches** (« réparties de manière uniforme, trop sont collées », 2026-11-04 ; au hasard : 4 cases d'écart au plus près,
  rien à gauche) : grille en quinconce calée sur la vue de départ (`PAS_TORCHES` 15 × 12, trois dans la vue de départ),
  chacune sur la place libre la plus proche de son nœud, `ECART_TORCHES` (9) cases au moins entre deux ; puis, **à chaque
  taille**, une torche de plus au point le plus loin de celles qu'on y voit, tant qu'il dépasse `PORTEE_TORCHE` (14) : un
  nœud sur un lac n'en a pas, et la torche d'à côté peut être encore cachée. 3 / 5 / 13 / 21 torches, écart mini 13 / 12 / 11 /
  9,2 cases, case libre la plus loin 13,4 / 15,7 / 13,1 / 12,2 (`ParkMapTests` : 9 au moins, 16 au plus). Une torche à cheval
  sur deux tailles ne serait jamais posée (elle prendrait une case libre de la taille d'avant) : `place_de_torche` l'écarte.
  **L'ancien tirage reste dans le script** (`place_de_l_ancienne_torche`, cases rendues ensuite) : sans lui, le hasard de tous
  les objets suivants change. Comparé calque par calque : seules les torches ont bougé.
- **Pénombre** : calque d'objets « Lumières » (`ecrire_carte(lumieres=...)` : un point, propriétés `rayon` et `couleur`),
  une lumière par torche (88 px, orangée) et par bouquet de cristaux (56 px, sa couleur), seulement pour les objets posés à
  cette taille. `parc.js` (`shade`, `SHADE`) : une `RenderTexture` remplie du voile (profondeur 2,9 : devant les Pokémon,
  sous le brouillard), un dégradé rond effacé par lumière (`erase`), puis une image du dégradé teinte, en mode `ADD`.
  Dessinée une fois. La nuit s'ajoute par-dessus (vu le soir : plus bleu).
- Essai du 2026-11-03 (instance de test : achat de la Grotte dans la vraie page, puis 15 min simulées aux tailles 1, 2 et 4,
  8 Pokémon) : nageurs 61-65 % dans le lac (taille 2), 55-64 % (taille 4), 0 % à la taille 1 (pas d'eau) ; volant 4-9 %
  au-dessus ; marcheurs jamais ; aucune case interdite. Forêt inchangée. Moteur commun : océan et volcan régénérés avec
  l'ancien et le nouveau `parc_carte.py`, `.tmx` et aperçus identiques.

## Montagne (`outils/generer-montagne.py`, `ParkLandscape.Mountain`, 2026-11-07)
- `Montagne_1-1.tmx` à `Montagne_1-4.tmx` dans `C:\Sources\Parcs`, puis `carte-parc.py` → `montagne-1-{taille}.json`. Mêmes
  arguments que les autres générateurs ; aperçus `montagne-<n>.png`. Zones du volcan.
- Choix de l'utilisateur : **tous les Pokémon y vont, seuls les volants montent** (d'abord réservée aux volants, puis
  ouverte à tous le 2026-11-07 : pas de `Refusal`, `ChooserNote` le dit) ; **à la montagne, tout type Vol vole**, Feu/Vol et Eau/Vol compris (`ParkHabitats.MovementOf(type1, type2, paysage)`,
  appelé par `ListAsync` ; ailleurs, la règle de 2026-11-01 reste) ; montagnes vertes à flancs de pierre ; **deux étages
  sans escalier** ; **une rivière qui traverse** (avec un pont).
- **Planche des hauteurs** (`Grass_Tiles_n`, lue le 2026-11-07, aucun exemple avec le pack) : le bord passe au milieu des
  cases, tuile d'après les quatre coins (`REBORD`, comme les îlots de l'océan). Tour de pierre colonnes 11-13 : coins 11/13,
  haut 12, côtés 27/29, centre 28 transparent (l'herbe du plateau est dans « Sol ») ; ligne du bas 43-45 = fin de l'herbe
  et haut du flanc, puis 59-61 (répétée : le flanc fait 2 à 4 lignes) et 75-77 (pied, avec l'ombre). Coins rentrants du
  haut : l'anneau de pierre 115 (NE dehors) et 117 (NO dehors), même rebord que la tour (vérifié agrandi). **Aucun coin
  rentrant avec un flanc** : chaque colonne d'un plateau descend jusqu'à la même dernière ligne (bas plat, `plateau`), le
  haut est libre. Les murs 104-143 sont des murs de briques (pas utilisés). Colonnes 8-10 : la même tour en terre.
- **Une herbe par étage** (`HERBES`) : vallée n° 4 (bleutée, `Water_Tile_4` assorti), plateaux n° 1, sommets n° 3 ; chaque
  étage prend ses tuiles dans sa planche (rebord de son herbe), leur partie transparente montre le « Sol » de l'étage du
  dessous. Sous la forêt (ce qui est caché), l'herbe de la vallée : sinon les plateaux cachés se devinaient sous les sapins.
- `MASSIFS` : taille où il apparaît, plateau (x0, x1, haut, bas, lignes de flanc, graine) et sommet facultatif, qui doit
  tenir sur le dessus entier du plateau avec une case d'herbe autour. **Un massif n'est jamais montré coupé** (demande du
  2026-11-07, capture du parc 3 avec les massifs des coins coupés par la lisière) : `foret_de` cache tout entier un massif
  qui déborde de la zone, et le script s'arrête si un massif n'est pas entier à sa « taille » (le bruit du haut peut le
  faire déborder d'une ligne : le massif nord-est disparaissait). Tous tiennent dans la zone de la taille 3 (coins
  x 12-19 et 60-67) : la carte entière n'ajoute pas de massif (anneau trop mince entre la bordure et la taille 3 ;
  `ParkMapTests` : autant de sommets aux tailles 3 et 4). Les massifs du sud des coins n'ont pas de sommet (la rivière
  laisse trop peu de hauteur). Le script s'arrête si deux massifs sont à moins de 3 cases, si un massif touche
  la **forêt de bordure** (elle le coupait : trous dans le rebord, essai refusé du 2026-11-07) ou si la rivière passe à
  moins de 3 cases (la rivière se cale d'elle-même entre les massifs du nord et du sud, `couloir`, `COURS_MILIEU`).
- **Trois ponts** (`PONTS` : colonnes 15, 36, 62 ; demande du 2026-11-07) : la rivière est droite sous chacun (`pont_de`,
  une colonne de plus de chaque côté). Bridge_Wood 12-14 / 22 / 30-32, nord-sud, planches sur la colonne du milieu
  (débloquée), poteaux sur les berges (bloqués). Un pont n'est posé qu'à une taille où il est tout entier dans la zone et
  où ses poteaux étaient encore cachés à la taille d'avant (sinon ils prendraient des cases libres : jamais posé) : celui
  du milieu dans la vue de départ, ceux de l'ouest et de l'est à la taille 3 (cachés par la forêt à la taille 2).
- **La rivière n'est jamais sous la forêt** (`foret_de` rend la forêt sans la rivière ; demande du 2026-11-07 : coupée à
  la lisière, elle faisait « un lac bizarre ») : à chaque taille elle traverse les sapins jusqu'aux bords de la carte
  (bloquée hors de la zone ; dans la lisière de la zone, les nageurs y vont). Sol de chaque taille = celui de la carte
  entière (aucune berge ajoutée).
- **Pas de feuillage de la forêt sur un massif montré** (`planter_arbres`, `sur_un_massif` ; demande du 2026-11-07 : la
  rangée de sapins de la lisière du bas du parc 3 cachait le pied des flancs des massifs du sud) : le sapin n'est pas
  planté, ses buissons restent. Ailleurs, la lisière garde ses sapins (leur feuillage déborde de deux lignes dans la zone).
- **Volants** : calque « Sommets » (cases à trois coins au moins sur un plateau, sans objet bloquant) et « Survol » (le
  reste de l'emprise : rebords, flancs), tuile de collision dans les deux, toutes bloquées dans « Collisions ». `parc.js` :
  `SUMMIT` (8) et `AIR` (16) dans `walkable`, posés avant `openLiquid` (une case de sommet n'est jamais prise pour le
  bord de l'eau) ; `ground.summits` ; volant : `pass` = `LAND | LIQUID | SUMMIT | AIR`, `reach` et `bed` avec `SUMMIT` ;
  `destination` envoie un volant sur un sommet `SUMMIT_SHARE` (40 %) du temps, de même à l'arrivée ; `flightAt` (liquide
  ou `AIR`) le fait voler haut (`altitude`), posé sur un sommet il redescend. Le script relie tout (terre, sommets,
  survol, eau libre) à la vue de départ : la terre **à pied** (les marcheurs y vivent ; la bande entre la rivière et la
  lisière de la taille 1, qu'on n'atteignait qu'en volant, est devenue des buissons), les sommets en volant ; ce qui ne
  l'est pas devient buisson ou n'est plus un sommet.
- Le dessus des plateaux est étroit autour des sommets : les petits sapins des sommets sont posés **sans marge** (avec une
  marge d'une case, aucun ne trouvait de place).
- Cases de terre par Pokémon : 11,3 / 17,1 / 19,7 / 28,7 (`ParkMapTests` : 11, comme le désert ; plateau de la vue de
  départ rétréci d'une colonne de chaque côté pour y arriver), plus les sommets pour les volants (29 / 66 / 200 / 200).
- Essais du 2026-11-07 (instance de test : achat de la Montagne et choix dans la vraie page ; 15 min simulées aux tailles
  1, 2 et 4). 20 volants : 34 / 31 / 22 % du temps sur les sommets, tous y montent, aucune case interdite. Ouverte à tous
  (14 volants, 3 nageurs, 3 marcheurs) : volants 27 / 25 / 22 % sur les sommets, nageurs 64 / 69 / 55 % dans la rivière,
  marcheurs jamais en haut, aucune case interdite, 6 volants endormis sur les sommets la nuit. Plage inchangée (nageurs
  67 %, volants 19 %). Après les massifs entiers (tailles 1, 3, 4) : volants 29 / 28 / 25 % sur les sommets, nageurs
  59 / 62 / 58 % dans la rivière, marcheurs jamais en haut, aucune case interdite. Avec les trois ponts (tailles 1 et 3,
  10 volants, 3 nageurs, 7 marcheurs) : les marcheurs passent sur les deux rives (6 sur 7 au nord et au sud à la taille
  3), volants 25 % sur les sommets, nageurs 52 à 66 % dans l'eau, aucune case interdite, personne hors de la zone.

## Donjon (`outils/generer-donjon.py`, `ParkLandscape.Dungeon`, 2026-11-07)
- `Donjon_1-1.tmx` à `Donjon_1-4.tmx` dans `C:\Sources\Parcs`, puis `carte-parc.py` → `donjon-1-{taille}.json`. Mêmes
  arguments que les autres générateurs ; aperçus `donjon-<n>.png`. Zones du volcan.
- Choix de l'utilisateur : **souterrain délaissé**, **salles et couloirs** (chaque agrandissement ouvre de nouvelles salles),
  **canaux d'égout** avec de petits ponts, **pénombre et torches** ; tous les Pokémon y vont. Teinte Dungeon_1 (pierres
  rondes) choisie par défaut (Dungeon_2 : briques, même disposition).
- **Planche Dungeon_1** (13 colonnes, lue le 2026-11-07, aucun exemple) : roche = tuile 3 transparente sur `FOND`
  (`#16141f`, `backgroundcolor`). **La tuile 0 n'est pas vide** (coin du cadre 1-28) : prise d'abord, elle quadrillait la
  roche de petits carrés. Dessus du mur (`ANNEAU`) dans la case de roche voisine de la salle : 5 salle au sud, 31 au nord,
  19 à l'est, 17 à l'ouest, coins 4/6/30/32 (premier côté trouvé : pas de tuile de coin rentrant, les jonctions des
  couloirs passent bien). Face du mur sous chaque case du bord du haut : deux rangées 82-84 puis 108-110 (bout gauche,
  milieu, bout droit selon les voisines du bord), puis l'ombre 62-64 sur le dallage : **les trois bloquées** (l'ombre
  est à l'œil le bas du mur, « les pokémons peuvent marcher sur le bas des murs », 2026-11-07). Dallage
  88-90 / 101-103 / 114-116 répété en 3 × 3. Les murs 1 case (8/21/34, 56-58) et les cadres 1-54, 134-168 : pas utilisés.
- **Bassins** (`Dungeon_1_Sewer_Tileset`, 13 colonnes) : eau 16-18 (le haut : la paroi moussue du bassin), 29-31, 42-44 ;
  rebord de pierre d'une case autour (2-6, 15/28/41, 19/32/45, 54-58), où l'on marche. `carte-parc.py` :
  `SEWER_TILES` (l'eau = Eau, le reste donjon) ; `Small_Wooden_Bridge` (5 × 1, posé sur le rebord et l'eau, débloqué) =
  aucun.
- **Plan** (`PIECES` : taille, rectangle) : deux pièces qui ne se touchent pas ont au moins deux cases de roche entre elles,
  vérifié ; la forme d'une taille = les pièces de cette taille et des précédentes, toujours tout entières dans la zone.
  Ajouter une pièce ne fait jamais apparaître de face de mur sur du dallage (elle peut en faire disparaître, quand un
  couloir s'ouvre au-dessus) : les objets se posent hors des faces de toutes les tailles (`FACES_TOUJOURS`).
- **Objets** tirés taille par taille, seulement sur le dallage des pièces de cette taille (jamais sur une case libre d'une
  taille plus petite). Un objet bloquant a du dallage tout autour (`poser`) : dans un couloir de deux rangées où l'on
  marche, un pot coupait le passage et la suite devenait une poche de gravats (vu sur l'aperçu). Couloirs horizontaux et
  galeries : cinq rangées (face, face, ombre, puis deux où l'on marche).
  Torches contre le mur du haut (colonnes `x % 8 == 3`, flamme et manche sur la face, le pied sur l'ombre), toiles dans
  les coins du haut, piliers (1 × 3, chapiteau et fût dans « Devant ») en rangées dans la grande salle, tombes et statue
  dans les cryptes, or et coffres à la carte entière ; candélabres (`Dungeon_Objects` 11/20) sur la case de dallage la plus
  loin d'une lumière tant qu'elle est à plus de `PORTEE` (7) cases. Pics du sol (`Floor_spikes_1`, deuxième ligne, sans
  dallage dessous) animés : sortis 1,4 s, rentrés 0,9 s.
- Carte entière : les salles du nord et du sud vont d'un bord à l'autre, celles de l'ouest et de l'est les rejoignent (une
  galerie tout autour ; les coins pleins de roche « perdaient de la place », 2026-11-07).
- **Plan symétrique gardé** : un plan sans symétrie (grande salle en L, une salle à l'ouest et deux à l'est, cryptes et
  galeries de tailles différentes) a été essayé le 2026-11-07 (« un peu trop symétrique »), puis refusé (« j'aime moins,
  remets la map d'avant ») : ne pas le reproposer tel quel. **Peu d'objets au sol** (« trop d'objets au sol », gardé) :
  `n` = 1 / 1 / 2 / 3 par taille, os et gravats `2 n`, pots `2 n`, armoires `n`, moins de piliers, d'or et de coffres.
- Cases libres par Pokémon : 14,5 / 14,1 / 18,0 / 24,2 (`ParkMapTests` : 14). La taille 2 est juste : un objet bloquant
  de plus peut faire échouer le test.
- Essai du 2026-11-07 (instance de test : achat du Donjon et choix de 16 Pokémon dans la vraie page, puis 15 min simulées
  aux tailles 1, 3 et 4 avec 20 Pokémon) : nageurs 50 à 61 % dans les bassins, volants 4 à 6 % au-dessus, aucune case
  interdite, 12 / 46 / 64 secteurs de 8 × 8 cases parcourus, la plupart endormis la nuit. Après le blocage de l'ombre
  (tailles 1, 2, 4) : aucune des 3 600 positions relevées sur une face ou une ombre de mur. Plan d'avant, sol allégé (tailles 1 à
  4) : aucune case interdite, nageurs 49 à 59 % dans l'eau, 8 / 20 / 43 / 74 secteurs de 8 × 8 cases parcourus.

## Lave et tuiles animées (`parc.js`)
- `LAVA` (4) dans `Ground.walkable`, `LIQUID` = `WATER | LAVA`. `openLiquid(…, habitat, bit)` (l'ancien `openWater`) :
  une fois pour l'eau (5), une fois pour la lave (7) ; `ground.lava`, `ground.liquid` (survol), `liquidAt(x, y)`.
- `ParkHabitats.MovementOf` : « swim », « lava » (Feu, Feu/Vol compris), « swim-lava » (Feu/Eau), « fly », null.
  `Pokemon.reach` / `pass` / `bed` (où il dort : jamais la lave ; fatigué dans la lave, il marche vers `bed` avant de
  dormir). `destination` : eau 2/3 pour un nageur, puis lave `LAVA_BATH.share` (1/4) pour un Feu. Arrivée au parc : sur
  la terre pour un Feu. `wet` pour l'eau comme pour la lave ; `p.liquid` choisit les remous (`rippleOf(anim, lava)` : dorés).
- Essai du 2026-11-01 (15 min simulées, volcan taille 2) : Feu 21-22 % du temps dans la lave, volants 10 % au-dessus sans
  s'y arrêter, autres jamais, aucune case interdite ; 10 min de nuit : aucun Feu endormi dans la lave ; plage : nageurs
  67 %, volants 14 % (comme avant).
- **Tuiles animées** (`animatedTiles`, `animate`) : animations de Tiled lues dans `tilesets[].tiles[].animation` ; une
  `Image` par tuile animée de « Sol », « Décors » et « Bulles » à `ANIMATED_DEPTH` (0,5), frames ajoutées à la texture de la
  planche (`tuile<n>`) ; `setFrame` seulement quand l'image change. Bulles : un décalage au hasard chacune. Le calque
  « Bulles » n'est jamais dessiné dans la carte. Vu dans le navigateur : la cascade change d'image d'une capture à l'autre.

## Types de cases et bonheur
- Feuille Google « Gestion du parc » de l'utilisateur (id `1m_jWFdXRigcS3tdz2UUDggTtE8cK-1avN_mBvMoYoOE`, connecteur
  Google Sheets), onglet « Habitat » : 7 types de cases × 18 types de Pokémon, « o » aime, « x » n'aime pas. Recopiée
  dans `ParkHabitats.Sheet` (une chaîne par type, colonnes dans l'ordre de la feuille) : la feuille change → la
  recopier, et `ParkHabitatsTests.Sheet_MatchesTheSpreadsheet`. Autres onglets : « Taille », « IA » (à venir).
- Détection **par planche** (choix de l'utilisateur, pas de calque peint) : `HABITAT_RULES` de `outils/carte-parc.py`,
  première règle dont le motif est dans le chemin de la planche ; `DECOR` (objets, arbres, fleurs) = garde le type du
  dessous ; « Sol » puis « Décors », pas « Devant ». Planches d'herbe à bords (`Grass_Tiles_n`) : chemin de terre
  (80-82, 96-98, 112-114, 128, 129, 144, 145) et escaliers = aucun, flancs des hauteurs = falaise. Chemins = aucun (choix
  de l'utilisateur). Les règles des extensions (désert, volcan, donjons, ShroomLands) et des plages sont **devinées
  d'après les noms**, pas encore vues sur une carte : les vérifier avec « Habitats (debug) » à leur première utilisation
  (volcan : vu le 2026-11-01, tout en volcan, le pont en aucun ; désert : vu le 2026-11-02, voir « Désert »).
- Champ `habitats` du JSON (pas un calque : Phaser l'ignore) : une chaîne par ligne, chiffres 0 aucun, 1 sable, 2 cave,
  3 falaise, 4 végétation, 5 eau, 6 donjon, 7 volcan = enum `Habitat` = `Ground.habitats` de `parc.js`.
- L'eau est bloquée : aucun Pokémon ne s'y tient. D'où un bonheur selon ce que contient le parc
  (`ParkHabitatMap.Counts`, cases bloquées et sans type comprises : choix de l'utilisateur), pas selon sa case.
- `ParkHabitats.MoodOf(type1, type2, map)` (règles de l'utilisateur, 2026-10-31) : malheureux si un habitat détesté
  couvre ≥ 50 % de la zone, sinon heureux si un habitat aimé couvre > 50 % (seuils asymétriques voulus), sinon normal ;
  les deux à la fois (50/50 pile) : malheureux. Double type : « aime » l'emporte sur « n'aime pas » (choix de
  l'utilisateur, pas d'annulation). Types : `BankPokemon.Type1`/`Type2` (deux fois le même pour un seul type).
- **Cri** (2026-12-04, `images.md`, « Cris des Pokémon ») : `ParkPokemon.Cry` (`PokemonCries.Url`, null : muet), gardé
  par `Pokemon` dans `parc.js` (`this.cry`) et joué dans le clic lui-même (`release`, avant `OnPokemonClicked`) : le
  navigateur l'accepte sans attendre le serveur. Visiteur compris. Le cache-cache ne passe pas de cri à `parc.js` : seule la cible trouvée crie (`cache-cache.md`).
- Fiche (`Park.razor`, `OnPokemonClicked`) : `PokemonCard` avec `Portrait` (remplace le sprite, 40 px doublés,
  `data-remplacement` = le sprite) et `Summary` (la raison, `ParkMoodResult.Message`). Ma collection et la Living dex ne
  passent ni l'un ni l'autre. Visiteur : même humeur (parc du joueur, sa taille).
- **Fenêtre « Humeurs »** (2026-12-04, bouton de l'en-tête, propriétaire seulement : choix de l'utilisateur ; grisé parc
  vide) : composant `Shared/ParkMoods.razor`, liste de `ParkService.ListMoodsAsync` (relue à l'ouverture ; vide : la page
  se recharge sans fenêtre), groupes Heureux, Neutres, Malheureux (fenêtre plus large que les autres : 70 % de l'écran, 90rem au plus ; `PokemonSlot` dans une grille `.park-candidates
  .park-moods-grid`, sans hauteur maximale : c'est la fenêtre qui défile), raison sous chaque titre au singulier ou au
  pluriel (un seul habitat peut couvrir plus de la moitié du parc : une raison par groupe). Humeur de l'habitat
  (`MoodOf`), **sans le malus « attaqué »** (choix de l'utilisateur ; la fiche, elle, le montre). Clic sur un Pokémon :
  `PickFromMoods` → `OpenCard`, la même fiche que le clic dans le parc (revérifiée par `GetMemberAsync`), par-dessus la fenêtre restée ouverte (`.park .collection-dialog` : z-index plus haut que `.dialog-panel`, placé avant dans la page) ; `RemoveSelected` relit la liste si la fenêtre est ouverte.
- Portraits : `images/donjon/portraits/<dossier SpriteCollab>/{Normal,Happy,Sad}.png` (`DONJON_PORTRAITS` de
  `images.py`, 8 578 fichiers le 2026-10-31). `PokemonSprites.DonjonPortraitUrl` : premier dossier de
  `DonjonCandidates` (comme `DonjonFolder`) qui a l'expression ou Normal (un dossier de forme sans Happy donne son
  Normal, pas le Happy de l'espèce). Testé avec une liste de fichiers (`ChoosePortrait`) : la CI n'a les portraits
  qu'après le déploiement suivant.
- Coût : cartes lues une fois au démarrage (`ParkHabitats.Load` dans `Program.cs`), comptes faits une fois ; dans le
  navigateur un `Uint8Array`, `habitatAt` sans déchets ; couche de debug (`showHabitats(colors)`, profondeur 3,2)
  dessinée une fois dans une `RenderTexture`, redonnée par `Park.razor` après chaque redémarrage du parc.

## Affichage (Phaser 3.90.0, `wwwroot/lib/phaser/phaser.esm.min.js`)
- Importé par `parc.js` (module ES, CSP : rien à ajouter ; `img-src blob:` déjà permis pour le chargeur de Phaser ; son
  `new Function("return this")` est dans un `try`). Phaser 4 existe (4.2.1 le 2026-10-30), pas adopté.
- **Hauteur** (`parkSize` de `parc-modele.js`, testée par Node) : toute la place libre sous les en-têtes (moins la marge
  du bas de la page, `spaceBelow`, 24 px au moins ; jamais sous 240 px : la page défile alors), et le zoom entier le plus
  proche de « la zone « Départ » remplit cette hauteur » (au pire, ses trois quarts se voient). Téléphone (zone « Départ »
  limitée par la largeur) : hauteur = zoom × 320. Ne pas revenir à une hauteur multiple du zoom : jusqu'au 2026-12-20,
  l'en-tête d'un autre joueur (138 px) suffisait à faire tomber son parc d'un cran (427 → 213 px de haut, « écrasé »).
- `resize` : `scale.resize` **puis** `scale.setZoom`. Dans l'autre ordre, à 100 % (`devicePixelRatio` 1), Phaser ne met pas
  à jour la taille affichée du canvas : le parc garde celle d'avant, étiré.
- Netteté : canvas en pixels physiques (`scale.zoom = 1 / devicePixelRatio`, `Scale.NONE`), caméra à un zoom entier `k`
  (jamais d'étirement) : chez l'utilisateur `k` = 2 ou 3 selon la place. Sprites : `spriteK = round(k × 2/3)` pixels
  d'écran par pixel de sprite (jamais moins de 2 si `k` ≥ 2), positions arrondies au pixel d'écran (`snap`). Il a voulu
  les sprites 20 % plus petits que ×3 ; 2,4 n'étant pas net, il a choisi ×2. Ne pas revenir à un étirement.
- Tous les Pokémon à la même taille : des tailles selon l'espèce (ratio de 1 à 4 d'après la taille réelle, feuille
  Google de l'utilisateur) ont été essayées puis abandonnées le 2026-10-31 (« ça ne me plaît pas »). Ne pas les reproposer.
- Glisser : au-delà de 6 px CSS, un appui devient un glissement (pas de clic) ; `pointerupoutside` aussi ; vue bornée par
  la caméra à la zone « Parc » plus `VIEW_MARGIN` (6) cases de forêt (`applyZoom`). `touch-action: none` sur le canvas ; `.park-empty` laisse passer les appuis (sauf son bouton).
- Zoom (`zoomTo`, `applyZoom`) : crans entiers de ×1 à `maxZoom` (zoom de départ), point visé gardé fixe. Limites de la
  caméra recalculées à chaque zoom : Phaser colle la carte à gauche quand la vue est plus large qu'elle (`clampX`), d'où
  des limites élargies et centrées. Hors carte : `OUTSIDE` (couleur de fond) ; sous la carte : rectangle `GRASS`.
- Boutons `.park-controls` créés par `parc.js` dans le conteneur (DOM, pas Blazor ; icônes SVG de Bootstrap Icons en
  `innerHTML`, pas de script : CSP respectée). Plein écran : `requestFullscreen` sur le bloc `.park` (option `fullscreen` de
  `create`, `parkBlock` de `Park.razor`) et non sur le conteneur de la carte : la fiche d'un Pokémon (`.collection-dialog`,
  rendue dans `.park`) y reste visible (demande du 2026-10-31 : hors du bloc, elle était cachée en plein écran). CSS
  `.park:fullscreen .park-stage`. `fullscreenchange` → `resize` (zoom de départ recalculé sur la hauteur de l'écran).
  Molette : zoom dès que la souris est sur le canvas, en plein écran ou non (demande de l'utilisateur ; la page ne défile
  plus sous la souris), cumulée par 100 (pavé tactile). Pincement : `activePointers: 2`, un cran par écart ×1,35.
- **Le panneau de navigateur de l'app refuse le plein écran** (« Permissions check failed », même sur un vrai clic) : pour
  l'essayer, simuler (`Object.defineProperty(document, "fullscreenElement", …)` sur le bloc `.park`, mis en `position: fixed; inset: 0`,
  puis événement `fullscreenchange`), ou demander à l'utilisateur.
- Textures : planches de SpriteCollab ajoutées à Phaser (`textures.addImage`, une image par case) ; textes à
  `resolution: k` (nets à la caméra).
- **Redémarrage** (`StartEngine` de `Park.razor` : agrandissement, achat, changement de parc) : le parc se remesure, donc
  rien de passager ne doit compter dans sa taille (bug du 2026-11-08 : parc plus petit jusqu'à l'actualisation).
  - Le message au-dessus du parc porte `data-hors-mesure` : `measure` retire sa hauteur (`transientAbove`). Sans ça, il
    poussait le parc vers le bas, le zoom tombait d'un cran (×4 → ×3 en 1700 × 1320), et le fermer ne remesurait rien :
    la position change mais pas la taille, le `ResizeObserver` ne voit rien.
  - `dispose` retire l'ancien canvas tout de suite : `game.destroy` ne le fait qu'à l'image suivante, et pendant ce temps
    deux canvas allongeaient la page, la barre de défilement rétrécissait la nouvelle mesure.
  - Nouveau message ou bandeau au-dessus du parc : lui mettre aussi `data-hors-mesure`.
- **Panneau du navigateur caché** : `requestAnimationFrame` ne tourne pas, Phaser ne démarre pas sa scène (`started`
  jamais résolu, pas d'écoute de `resize`) ni ne détruit l'ancien jeu. On ne peut y vérifier que la mesure de départ
  (taille du canvas après `create`), pas les redimensionnements.

## Déplacer un Pokémon (`parc.js`, propriétaire)
- `create(container, component, { canMove })` : `Park.razor` passe `canMove = !Visitor`. Rien côté serveur (positions
  jamais enregistrées).
- `pointerdown` sur un Pokémon (`at`) : `drag.target`, `drag.offset` (écart pointeur-Pokémon à l'appui). Souris et doigt
  pareil (demande du 2026-11-14 : « qu'on ne prenne pas un Pokémon lorsque l'on souhaite juste bouger la caméra ») :
  `tick` soulève après `LONG_PRESS` (0,5 s, d'abord 1 s : trop long) sans avoir dépassé `DRAG_THRESHOLD` (`pressing()`) ; avant, un glissement fait
  défiler la vue. Il peut marcher pendant l'appui : `pickUp(p, pointer, drag.offset)` le ramène sous le pointeur à
  l'endroit où on l'avait pris. Clic sans bouger (relâché avant 0,5 s) : fiche, comme avant. (Avant : la souris le
  soulevait dès qu'on bougeait, le doigt après 0,3 s.)
- **Cercle de l'appui** (`ring`, `drawPressRing`, `PRESS_RING`) : à droite du Pokémon (à hauteur de son milieu, suit un
  volant), rempli selon `elapsed / LONG_PRESS` depuis midi, montré après `delay` (150 ms : rien sur un simple clic).
  Tailles en pixels CSS, converties par `devicePixelRatio / k` (le même à tous les zooms). Profondeur 6,2 (devant la nuit).
  Redessiné à chaque image tant qu'il est montré, caché dès que l'appui cesse, bouge ou soulève.
- `held` : `{ p, from, dx, dy, pointer }` ; état `"held"` (animation `Charge` par `ANIMATION_OF`, `OPTIONAL` : planche
  absente = Idle ; `update` ne fait rien), dessiné `LIFT` px plus haut, profondeur `HELD_DEPTH` (3,5 : devant le
  brouillard, sous la nuit). `carry` à chaque image (Vector2 gardé : pas de déchets) suit le pointeur même quand la vue
  défile (`edgeScroll`, `EDGE_SCROLL`). `marker` (Graphics redessiné seulement quand la case change de permise à
  interdite) : `ground.isFree`. `putDown` : case libre, sinon `from` ; puis `rest(2 à 4 s)`. Pincement : `putDown(true)`.
- Essais : `MouseEvent` (`mousedown`, `mousemove` sur le canvas, `mouseup` sur `window`) ; doigt : `resize_window`
  « mobile », recharger la page, `new Touch(...)` + `TouchEvent` sur le canvas. Panneau masqué : la caméra n'est à jour
  qu'après un dessin (capture d'écran) : sans, `getWorldPoint` vise à côté et le Pokémon n'est pas pris ; l'appui long
  attend aussi une image (`tick`). Essai du 2026-11-14 (panneau masqué, `create` dans une page, un Pikachu posé par
  `place`, avec 1 s) : capture, `mousedown`, 0,5 s → toujours `idle`, cercle visible ; après 1 s et une capture → `held` ;
  `mousedown` + `mousemove` de 30 px → vue défilée, toujours `idle` après 1,2 s ; clic de 80 ms → `OnPokemonClicked`.

## Nage et vol (`parc.js`, demande du 2026-11-01)
- `ParkHabitats.MovementOf(type1, type2)` → `ParkPokemon.Moves` : « swim » si l'un des types est Eau, sinon « fly » si
  l'un est Vol, sinon null (un Eau/Vol nage). Lévitation et Spectre : pas pour l'instant (à proposer si l'utilisateur
  le demande). `setPokemon` met aussi à jour `moves` des Pokémon gardés.
- `Ground.walkable` est un masque : `LAND` (1, terre libre), `WATER` (2, eau libre), 0 bloqué pour tous. Eau libre
  (`openWater`, calculée au chargement, sans toucher aux cartes) : case bloquée sans tuile dans « Décors » ni « Devant »
  et de type eau (5), plus les cases bloquées sans objet qui la touchent (8 voisines : l'écume de la plage, de type
  sable), seulement si c'est relié par les côtés à la terre libre (pas de flaque entre les rochers du récif). Les îlots :
  leur bord est de l'écume (on y nage), l'intérieur reste bloqué.
- Chaque Pokémon : `pass` (cases où il passe : `LAND | WATER` s'il nage ou vole) et `reach` (où il s'arrête : l'eau
  seulement pour un nageur). `nearestFree`, `path`, `lineFree`, `isFree` prennent un masque (`Ground.mask` garde celui
  de la recherche en cours pour `canStep` et `smooth`, sans fonction créée). `walkTo(x, y, intent, reach)`.
- Nageur : `ground.waterShare` de ses promenades et de ses arrivées au parc dans l'eau (`randomSpot(WATER)`), y
  dort : `WATER_SHARE` de `parc-modele.js` (2/3), ou plus quand la terre est rare (part de l'eau parmi les cases libres ; 2026-11-23 :
  à l'océan, les îlots de 8 à 68 cases attiraient un tiers des promenades, et avec 40 à 80 Pokémon au cache-cache tous
  s'y entassaient). Plage et lacs inchangés (la règle des 2/3 l'emporte). Océan, taille 3, 60 nageurs : 0 à 5 sur les
  îlots. Volant : arrêté au-dessus de l'eau (clic, chemin barré), `decide` l'envoie d'abord se poser ; pas de petite pause
  en chemin au-dessus de l'eau ; `FLY_OVER` (30 %) de ses promenades sont un **survol** (intent « soar » vers une case
  d'eau, puis directement vers la terre) : sans ça, sur la plage (terre d'un seul tenant), il ne passait au-dessus de
  l'eau que 3 s sur 900. `preyOf` : seulement une proie là où l'attaquant peut s'arrêter. `putDown` et le cadre :
  `reach`.
- Rendu : `wet` (0 à 1) et `altitude` (0 à `FLY_HEIGHT` = 10 px de carte) suivent en douceur dans `step`. Dans l'eau :
  sprite descendu de `SWIM.sink` (4) pixels de sprite, `setCrop` à la ligne des pieds (hauteur `fh − wet × (fh/2 − 6 +
  sink)`, `setCrop()` en sortant), `rippleOf` (deux ellipses claires, texture faite une fois par taille comme
  `shadowOf`) qui pulse avec `clock`. Volant : sprite monté de `altitude`, ombre plus petite restée sur l'eau ; `at`
  (clic) et le nom suivent l'altitude.
- Essai (2026-11-01, 15 min simulées sur la plage taille 2, puis parc 1 tailles 1 et 4) : nageurs 61 à 83 % du temps dans
  l'eau, volants 13 à 27 % au-dessus sans jamais s'y arrêter, marcheurs jamais, aucune case interdite (`simulate` rend
  `moves`, `water`, et `free` selon `pass`). Charger la plage sans la brancher : remplacer `window.fetch` dans la page
  (`parc/parc-1-N.json` → `parc/plage-1-N.json`) avant `import("/js/parc.js?v=…")`.

## Animation et comportement (`parc.js`)
- **Malheureux** (demande du 2026-10-31) : humeur dans `ParkPokemon.Mood` (« happy », « normal », « sad »,
  `ParkService.ListAsync` d'après la carte de sa taille), mise à jour des Pokémon gardés par `setPokemon`. Réglages `SAD`
  (attaque toutes les 45 à 90 s, nouvel essai après 5 à 10 s sans cible à portée `reach` = 8 cases, boude toutes les 30
  à 50 s : fréquence « modérée » choisie par l'utilisateur), `STRIKE_RANGE`, `FLEE`. Cibles (`preyOf`) : éveillées **ou
  endormies** (choix de l'utilisateur), pas sa famille, ni portées, ni déjà frappées ou en fuite. `charge` → marche
  (intent « attack », ×1,3) → `strike` (suit la proie 3 fois au plus si elle a bougé) → `play("attack")` et
  `prey.hit` (a mal au milieu de l'attaque) → `hurt` → `play("hurt", flee)` → intent « flee » (×2, sans pause en
  chemin). États joués une fois : `ONCE` (`play`, dernière image gardée, `then` ensuite). Soulever un Pokémon annule
  `prey`, `hit` et `then`. Debug : `attack(id)` (le plus proche, famille comprise, quel que soit le bonheur), bouton
  de la fiche dans `Park.razor`. Planches Attack / Hurt absentes : Idle (`OPTIONAL`).
- **Malus « attaqué »** (demande du 2026-11-14 ; choix de l'utilisateur : sur le serveur, un malheureux du malus attaque
  comme les autres, fiche + signe au parc) : `ParkMember.MalusUntil` / `MalusLevels`, migration `ParkAttackMalus` (écrite à
  la main : `dotnet ef` absent ; designer copié du snapshot). `RecordAttackAsync` : une seule `ExecuteUpdate` avec des
  `CASE` (malus en cours : niveau + 1 jusqu'à `MaxMalusLevels` = 2, fin + 15 min par `AddMinutes` de SQLite ; sinon 1
  niveau, maintenant + 15 min). **Arrondi** : la fin calculée par SQLite n'a que des millisecondes ; `SecondsLeft`
  arrondit au plus proche (au-dessus, un test donnait parfois « 26 min » au lieu de 25). `SetAsync` efface le malus d'un
  Pokémon qui change de parc.
  `ParkPokemon.Mood` reste l'humeur de l'habitat, `ParkPokemon.Malus` (`ParkMalusInfo` : niveaux, secondes restantes) à
  côté ; `parc.js` : `setMalus` (fin = `Date.now()` + secondes ; `skew` avance avec `simulate`), `moodOf(p)` (`loweredMood` et
  `MOODS` de `parc-modele.js`, même règle que `ParkHabitats.WithMalus`, mêmes cas dans les deux tests) partout où `p.mood` comptait, malus fini → `p.malus = null`.
  Frappé (`p.hit` → `hurt`) : `reportAttack` → `OnPokemonAttacked` de la page (rien si `canMove` est faux : visiteur),
  qui rend le nouveau malus. `StartEngine` relit la liste (temps restants à jour).
  Fiche : `GetMalusAsync`, portrait de l'humeur abaissée, ligne `.park-malus` (`ParkMalus.Message` : « Attaqué : neutre au
  lieu d'heureux encore 15 min. », « déjà malheureux, son malus dure encore… »), mise à jour si la fiche est ouverte.
- **Nuage d'orage** (`STORM`, `drawStorm`, `stormOf`) au-dessus de tout malheureux (`moodOf`, habitat ou malus) : dessin en
  pixels de sprite (une case de `spriteK` pixels, image à l'échelle 1/k, refaite si `spriteK` change, comme les ombres),
  pluie sur deux images qui alternent (0,25 s), éclair double toutes les 2,5 à 5 s, léger balancement ; profondeur 6 ; bas
  du nuage à `h × 0,6 + 2` au-dessus des pieds. Essai du 2026-11-14 (module dans une page, faux composant qui rend
  `{ levels: 2, seconds: 900 }`) : `attack(1)` → `OnPokemonAttacked(2)` appelé, Évoli « happy » → « sad » avec son nuage ;
  malus de 5 s fini → humeur de l'habitat, plus de nuage.
- **Cache du navigateur** (2026-10-31, « les animations ne se jouent pas ») : `/images` n'avait aucun `Cache-Control`,
  le navigateur gardait l'ancien `AnimData.xml` (sans Attack ni Hurt) des Pokémon déjà vus, et jouait Idle. Depuis :
  `loadSheets` demande `AnimData.xml?animations=<ANIMATIONS>` (nouvelle adresse dès que la liste change) et `Program.cs`
  met `no-cache` sur les `.xml` et `.json` de `/images` (middleware : en développement, c'est `MapStaticAssets` qui sert
  ces fichiers, `OnPrepareResponse` de `UseStaticFiles` n'est pas appelé). Une animation ajoutée : vérifier dans les
  requêtes réseau que ses planches sont demandées pour un Pokémon **déjà vu** avant.
- Unités : pixels de la carte (16 par tuile). Réglages en tête du fichier (`ENERGY`, `WALK_SPEED`...) et dans `decide` /
  `update` ; distances divisées par 1,5 lors du passage à la carte (anciennes unités : 1,5 par pixel).
- `Ground` : cases libres, `nearestFree`, `path` (A* 8 directions sans couper les coins, lissé en lignes droites,
  vérifiées tous les 4 px). En marchant, une case bloquée n'est jamais franchie (glisse le long, sinon s'arrête).
- Fluidité : la vitesse rejoint progressivement celle voulue, freine à l'arrivée ; l'animation de marche suit la vitesse.
- **Pas de déchets à chaque image** (l'utilisateur a senti des saccades : ramasse-miettes) : 2 Mo/s à 144 Hz suffisent à en
  causer. Mesuré le 2026-10-30 (30 Pokémon, 2750 × 960) : calques de tuiles redessinés + ombres en `Graphics` = 50-60 Ko
  et 0,6 ms par image ; carte en `RenderTexture`, ombres en images toutes faites (`shadowOf`, adoucies, en pixels
  d'écran), profondeur changée seulement au changement de ligne, nom redessiné seulement quand il change, heure lue une
  fois par seconde, A* sur des tableaux gardés (`Ground`) = 2-5 Ko et 0,18 ms. Ne pas remettre de `Graphics` vidé et
  redessiné à chaque image, ni de calque de tuiles affiché.
- **Simulation commune (`sync`, cache-cache, 2026-11-23)** : `create(..., { sync: { seed, startsIn } })`. Le hasard de la
  simulation passe par `rand` (module `parc.js`, donné aussi à `new Ground(data, rand)` et à `personalityOf(nature, rand)`) :
  `seeded(seed)` (mulberry32, `parc-modele.js`) au lieu de `Math.random` ; le dessin seul (éclairs,
  décalage des tuiles animées) garde `Math.random`, pour ne pas décaler la suite. Pas fixe `SYNC_STEP` (1/60 s) compté
  depuis le début du tour (`performance.now()` + `startsIn`), une fois les Pokémon posés (`syncReady`, une seule liste,
  posée dans le même ordre partout) ; retard (onglet en arrière-plan, page rechargée) rattrapé par morceaux de
  `SYNC_BUDGET` (30 ms) par image. Sans souris (`pointerForAI`), qui n'est que chez un joueur ; la nuit (`sync.night`,
  0 à 1) vient du serveur, pas de l'heure de chacun (elle change le sommeil : « Il faudrait quand même la nuit »,
  2026-11-23). Vérifié aussi la nuit (`night: 1`, forêt, 180 s) : Chromium et Firefox identiques.
  `Math.hypot` remplacé par `hypot` (racine exacte : `Math.hypot` peut différer au dernier chiffre d'un moteur à l'autre),
  `rand() ** 2` par `squared`. **Vérifié le 2026-11-23** : même graine, `simulate(180)` (qui prend aussi le pas fixe en
  mode `sync`) dans Chromium et dans Firefox (WebDriver BiDi, sans tête) : positions et états identiques à 0, 30, 60, 120
  et 180 s, océan (60 nageurs) et forêt (marcheurs, volants, nageurs) ; vraie partie à deux onglets : mêmes Pokémon aux
  mêmes endroits. Coût : 0,075 ms par pas avec 80 Pokémon (4,5 ms par seconde). Toute nouvelle source de hasard ou de
  temps dans la simulation doit passer par `rand` et `dt`, jamais `Math.random`, l'heure ou la souris (sinon les joueurs
  ne voient plus la même chose) ; Safari (autre bibliothèque mathématique) n'a pas été essayé.
- **Chargement lent sous Visual Studio (corrigé le 2026-11-23)** : en développement, `MapStaticAssets` ajoute une route
  qui sert tout fichier de `wwwroot`, choisie avant `UseStaticFiles` ; les images (hors de la compilation) passaient par
  elle, avec un avertissement de trois lignes par fichier (« not found in the built time manifest ») : des centaines au
  chargement du parc (AnimData.xml et planches de chaque Pokémon, planches de la carte). Sous le débogueur, chaque ligne
  du journal part aussi dans la fenêtre Sortie de Visual Studio, ce qui arrête l'appli un instant. `Program.cs` retire la
  route pour `/images` (`SetEndpoint(null)`) : servies par `UseStaticFiles`, comme en production
  (`SiteTests.Images_AreServedWithoutAWarningPerFile_InDevelopment`). Sans débogueur, Development et Production chargent
  pareil (mesuré dans Firefox : carte ~0,3 s, sprites de 80 Pokémon 0,4 à 0,8 s).
- Sprites absents (images pas récupérées) : le Pokémon n'apparaît pas, sans erreur (`loadSheets` échoue sur un
  `AnimData.xml` en 404 ou sans Idle ni Walk ; avant le 2026-10-31, un 404 donnait des animations vides et `addTextures`
  plantait). Planche `Charge` absente (images d'avant le 2026-10-31) : Idle quand on le soulève.
- **`setPokemon` est asynchrone** (planches à charger) : les Pokémon retirés sont détruits **et** sortis de `pokemon`
  avant l'attente. Le 2026-10-31, ils restaient dans la liste pendant le chargement : `draw` sur un objet détruit
  (« this.scene is undefined » dans `setTexture`) arrêtait la boucle de Phaser, parc figé (Firefox, choix qui retire et
  ajoute beaucoup de Pokémon). Une liste plus récente reçue pendant le chargement l'emporte (`lists`). Essai : `setPokemon`
  sans l'attendre, puis `simulate(0.05)` pendant le chargement (le panneau masqué ne dessine pas de lui-même).

## Tester
- **Après chaque modification de `parc.js`, recharger le parc et lire la console** : `node --check` ne voit que la
  syntaxe. Une constante passée par erreur dans un commentaire (`NIGHT is not defined`, 2026-10-30) arrêtait `build` :
  carte collée à gauche, aucun Pokémon, chez l'utilisateur.
- `place(id, x, y)` (essais) : pose un Pokémon immobile ; pour vérifier un tri, en poser un derrière et un devant un arbre
  puis agrandir une partie du canvas dans un `<canvas>` en `imageSmoothingEnabled = false` (`view()` donne la caméra :
  pixel du canvas = (carte − `view().x`) × `zoom`), juste après un `requestAnimationFrame`.
- Panneau du navigateur de test souvent **masqué** : Phaser ne dessine que pendant les captures (`camera.worldView` pas à
  jour : `view()` la recalcule). Pour juger le comportement : `import("/js/parc.js?v=…")` dans la page, `create` sur un
  `div` (en `position: fixed`) avec un faux composant `{ invokeMethodAsync }`, `setPokemon`, puis `simulate(secondes,
  heure)` (état, `free` : jamais sur une case bloquée) et `view()` (caméra). Clic et glissement : `MouseEvent` sur le canvas
  (`mouseup` sur `window` = relâché dehors). Netteté : copier le canvas juste après un `game.step(...)` (pas de
  `requestAnimationFrame` : panneau masqué) et compter les blocs `k × k` uniformes. Coût et déchets : exposer `game`
  le temps de l'essai, enchaîner des `game.step(performance.now(), 16.7)` (fin par un `gl.readPixels` pour attendre le
  GPU), déchets par `performance.memory.usedJSHeapSize` relevé tous les 50 pas (après un `setTimeout`, valeurs
  grossières : répéter).
- Sans les images : faux fichiers `MonsutaPotaru/wwwroot/images/donjon/<0001…1025>/AnimData.xml` (contenu `<AnimData/>`)
  pour que le parc accepte des Pokémon ; supprimer `wwwroot/images` après (vérifier d'abord qu'il ne contient que ces
  faux fichiers). Les tests les voient aussi (`TestAssemblySetup` charge `PokemonSprites` depuis `wwwroot` au démarrage),
  sauf `Sprites_AndFamilies`, qui exige les vrais fichiers.
- **Tests automatiques** (`ParkServiceTests`, `ParkHabitatsTests`, `ParkMapTests`, `ParkPageTests`), règles tirées du
  test de mutation du 2026-11-26 (Stryker sur `ParkService`, `ParkHabitats`, `ParkLandscapes`, avec les seuls tests du
  parc : `test-case-filter` `FullyQualifiedName~MonsutaPotaru.Tests.Park` dans `stryker-config.json` de la copie, 15 min ;
  score passé de 72,9 à 77,5 %, `ParkService` de 81,9 à 89,3 %, avant que les messages des refus faute d'argent soient
  vérifiés en entier) :
  - un refus se vérifie avec `Ok` **et** le message (`Outcome`) : la page affiche le message en erreur selon `Ok` ;
  - un ordre se vérifie avec des données qui le distinguent d'un autre (le Pokémon resté a un numéro plus grand que le
    nouveau venu : sinon un tri par numéro donne le même ordre) ; un compte, avec des parcs de tailles différentes ;
  - les bornes : somme exacte (agrandissement payé avec 25 000 ₽ pile), 60 min pile (« 1 h 00 ») ;
  - double type : « un type n'aime pas, l'autre sans avis » (Roche + Glace) est un cas à part de « les deux n'aiment
    pas » ;
  - page : ce qui part vers `parc.js` se lit dans `JSInterop.Invocations` (`Starts()` : carte, taille, `canMove` ;
    `ShownInThePark()` : dernier `setPokemon`), le mode `Loose` de bUnit rendant des références JavaScript factices ;
  - mutants sans intérêt : textes et couleurs de `ParkLandscapes` / `ParkHabitats`, `RollbackAsync` retiré (la
    transaction non validée est annulée de toute façon), retour anticipé d'`EnsureForestAsync` (`INSERT OR IGNORE`).
  - `ParkMapTests` refait certaines règles du modèle en C# (`FreeTiles`, `OpenWater`, diagonales) : `OpenWater` n'y
    prend que l'eau, pas son bord d'écume (`liquidTiles`) ni le lien avec la terre. Les tests Node (« Modèle sans
    affichage ») vérifient le vrai code ; une règle de `parc-modele.js` changée : vérifier aussi ces copies.

## Modèle sans affichage (`parc-modele.js`, tests Node, 2026-11-26)
- Sorti de `parc.js` pour être testé sans navigateur (choix de l'utilisateur : séparer le modèle du dessin, pas exporter
  l'intérieur de `parc.js` pour les tests) : `Ground` (cases libres, eau et lave libres avec l'écume, sommets, A*,
  lissage, endroits au hasard), masques `LAND`…`AIR`, `TILE`, `seeded`, `between`, `hypot`, `clamp`, `distance`,
  `MOODS` / `loweredMood`, `nightLevel`, `personalityOf`, `parkSize` (taille dans la page). N'exporte que ce que `parc.js` utilise ; rien ne dépend de
  Phaser ni de `document`. Le reste (décisions, attaques, dessin) est encore dans `create` de `parc.js`, sans tests :
  le séparer serait la suite (simulation à part du dessin), plus lourde à cause des règles « pas de déchets à chaque
  image » et du hasard commun.
- **Hasard** : `Ground` et `personalityOf` reçoivent le tirage (`rand`) en paramètre au lieu de lire une variable du
  module : `parc.js` leur donne le sien (`Math.random`, ou `seeded` au cache-cache). L'ordre des tirages n'a pas changé.
  Vérifié le 2026-11-26 : même graine, `simulate(120)` sur la forêt, l'océan, la montagne et le volcan (taille 3, 10
  Pokémon de chaque façon de se déplacer), positions, états et énergies identiques avant et après le découpage ; partie
  de cache-cache à deux onglets : mêmes Pokémon aux mêmes endroits. Pour refaire la comparaison : enregistrer la
  référence (`create` avec `sync: { seed }`, `setPokemon`, `simulate`) **avant** de toucher au code.
- **Tests** : `MonsutaPotaru.Tests/js/parc-modele.test.mjs` (`node:test`, aucun paquet), sur les 32 vraies cartes, lancés
  par `ParcJsTests` (`dotnet test`), couverture en LCOV pour SonarCloud (`ci-cd.md`). À la main :
  `node --test "MonsutaPotaru.Tests/js/*.test.mjs"` depuis la racine. Moins d'une seconde.
- **Chemins** : les lignes droites du lissage ne sont vérifiées que tous les 4 pixels (`lineFree`) : elles effleurent
  parfois le coin d'une case interdite (mesuré : 5 % des morceaux, 1,2 pixel au plus dans la case, 5,2 pixels de long),
  sans conséquence (la marche glisse le long des cases bloquées). Le test l'admet jusqu'à 2 pixels. Ne pas « corriger »
  sans raison : un autre lissage changerait les chemins, donc la simulation commune entre deux versions.
- À l'océan, seuls les nageurs ont des chemins entre les îlots (les autres n'y vivent pas : `ParkLandscapes.Refusal`).
- Test de mutation à la main (le module modifié, les tests doivent échouer) : diagonale sans vérifier les coins, part
  de l'eau, caractère, océan sans terre, écume : tous vus (l'écume seulement depuis le test de la plage).
- Fenêtre de choix : liste « Pokémon affichés » (`select.park-shown`, `ShownFilter`, 2026-11-08) d'après le parc
  **enregistré** (`ParkCandidate.InPark`, `OtherPark`), pas d'après les cases cochées : rien ne bouge avant « Valider »
  (un Pokémon décoché reste affiché pour le recocher). « Dans aucun parc » : `!InPark && OtherPark is null`, les trois
  choix même avec la Forêt seule ; « Tous » à chaque ouverture. Filtre dans la page seulement : `SetAsync` revérifie tout.
  `ParkPageTests.Chooser_ShowsAllPokemon_ThoseOfThisPark_OrThoseInNoPark`. « Tout retirer » ne change rien avant
  « Valider » ; « Vider le parc » : `ParkService.ClearAsync`, après confirmation.
- **Panneau du navigateur de test masqué** : Phaser ne démarre pas (pas de `requestAnimationFrame`), et « Valider » dans
  la fenêtre de choix fait tomber le circuit (`setPokemon` → `addTextures` : « Cannot read properties of null (reading
  'renderer') »). Faire une capture d'écran après le chargement du parc (la carte dessinée) avant d'essayer.

## Description complète (ancienne section « Parc » du README, déplacée le 2026-11-08)

Les règles en bref sont en fin de fiche ; le mode d'emploi pour les joueurs est dans le guide du joueur (Google Doc).
Peut recouper les sections ci-dessus : en cas de désaccord, le code fait foi, corriger la fiche.

Le menu « Parc » (`/parc`) est une carte en pixel art (forêt tout autour, chemins, étangs, prairie fleurie) qui prend
toute la largeur de la page, où vivent jusqu'à **20 Pokémon** de la
collection, stockage interne ou sauvegardes stockées, de **toutes les générations** (hors œufs ; `ParkService.BaseCapacity`).
La fenêtre de choix filtre aussi par origine (liste `park-origin` : toute la collection, un groupe du stockage interne, les
sauvegardes stockées ; `ParkCandidate.StorageGroupId`, filtrée en mémoire).
**Agrandir le parc** (bouton sous le titre, propriétaire seulement) : **25 000 ₽** payés par une sauvegarde stockée choisie (40 000 ₽ jusqu'au 2026-11-07 ; `ParkService.ExpansionPrice`) pour **20 Pokémon de
plus**, trois fois au plus pour l'instant (**80 Pokémon**, `ParkService.ExpandAsync`). Une fenêtre donne le prix et fait
choisir la sauvegarde qui paie (`SavePaymentPicker` : celles qui n'ont pas assez sont grisées ; « Payer » grisé tant
qu'aucune n'est choisie) ; la taille est vérifiée dans la mise à jour elle-même, dans la transaction du paiement (deux
achats simultanés ne dépassent pas la plus grande taille), l'achat entre au
journal de l'inventaire (« Agrandissement du parc », « Forêt : 20 → 40 Pokémon »), et le parc se recharge avec sa nouvelle
carte. Un parc qui avait déjà plus de Pokémon que sa capacité (30 avant les agrandissements, 25 ensuite) les garde : on peut en
retirer, pas en ajouter tant qu'il dépasse.
**Plusieurs parcs**, un par **paysage** (`ParkLandscape`, table `Parks`, index unique sur le compte et le paysage) : la
**Forêt** d'abord (créée à la première visite de la page ; la migration `ParkLandscapes` a fait du parc de chaque compte sa
Forêt, avec ses agrandissements et ses Pokémon), puis **« Acheter un parc »** (sous le titre, tant qu'il reste un paysage
à acheter) : une fenêtre propose les paysages pas encore achetés (la **Plage**, le **Volcan**, le **Désert**, l'**Océan**, la **Grotte**, la **Montagne** et le **Donjon**), au prix d'un agrandissement
(**25 000 ₽**, `ParkService.ParkPrice`), même choix de la sauvegarde qui paie. `ParkService.BuyAsync` revérifie le paysage (valeur
venue du navigateur), insère le parc (`INSERT OR IGNORE` : un paysage déjà acheté est refusé, même pour deux achats
simultanés) dans la transaction du paiement ; journal : « Achat d'un parc », « Nouveau parc : Plage ». Le nouveau parc
s'affiche, vide, avec 20 places ; **chaque parc a sa taille** et s'agrandit à part (3 fois). Une **liste déroulante**
(« Forêt (8 / 20) », « Plage (2 / 20) ») apparaît sous le titre dès le deuxième parc, pour le propriétaire comme pour les
visiteurs (sans adresse propre à chaque parc : on arrive sur la Forêt). « Agrandir », « Choisir », « Vider » et les
boutons debug agissent sur le parc affiché ; chaque méthode du service revérifie que le parc (numéro venu du navigateur)
est bien à ce joueur. **Un Pokémon vit dans un seul parc** : dans la fenêtre de choix, ceux d'un autre parc portent son
pictogramme (🌳 forêt, 🏝️ plage, 🌋 volcan, 🏜️ désert, 🌊 océan, 🦇 grotte, ⛰️ montagne, 🏚️ donjon, avec 💾 s'il y a lieu ; « vit à la plage » dans l'infobulle) et le choisir l'y fait
quitter (« Parc mis à jour : 2 Pokémon, dont 2 venus d'un autre parc. »). Nom, carte et textes de chaque paysage :
`ParkLandscapes` (un nouveau paysage : une valeur de l'énumération, ses quatre cartes, une ligne par méthode).
« Choisir les Pokémon » ouvre la collection avec la recherche, les pastilles de filtres de « Ma collection » (génération,
type, forme...) et le compteur. Les espèces dont SpriteCollab n'a pas encore les sprites (64, surtout de 9e génération)
y sont grisées (🔒) et refusées ; elles viendront quand il les aura (relancer `outils/images.py donjon`, puis
`images-serveur`). **Carte** : faite dans [Tiled](https://www.mapeditor.org) avec les tuiles du pack Cute Fantasy (voir
« Crédits »), 80 × 60 tuiles de 16 pixels, affichée par **Phaser** (moteur de jeu 2D, `wwwroot/lib/phaser`). Ses
calques : « Sol », « Décors », « Devant » (feuillages : un Pokémon plus haut que le tronc passe derrière l'arbre, plus bas devant), « Collisions » (cases où l'on ne
passe pas : eau, arbres, rochers, buissons, bancs) et « Zones » : le rectangle **« Départ »** (24 × 20 tuiles, la vue de
départ) et le rectangle **« Parc »**, où vivent les Pokémon. **Une carte par taille** (`wwwroot/parc/parc-1-1.json` à
`parc-1-4.json` : 24 × 20, 40 × 30, 56 × 40 tuiles centrées sur l'étang, puis toute la carte, entourée de sa forêt) :
chaque agrandissement fait reculer la forêt et dévoile un anneau de plus, sans rien reprendre de la taille d'avant. Autour de la zone, tout est de
la **forêt dense** (lisière irrégulière, buissons) qui s'assombrit en s'éloignant : on ne voit pas ce qu'il reste à
débloquer. On **fait glisser la carte** (souris ou doigt) pour parcourir le parc ; la vue s'arrête à 6 cases de forêt
au-delà de la zone. Le parc prend toute la hauteur libre de la fenêtre, chez toi comme chez un autre joueur, avec le zoom
entier où la zone « Départ » remplit à peu près cette hauteur ; sur un téléphone, pas plus que la zone entière en largeur. Les sprites sont dessinés aux deux tiers des pixels de
la carte, arrondis à un nombre entier de pixels d'écran (×2 quand la carte est à ×3, jamais moins de ×2) : dessin net,
sans pixels de tailles inégales. **Zoom et plein écran** : boutons **−**, **+** et **plein écran** en haut à gauche de la
carte (visiteurs compris). Le zoom va par crans entiers, du zoom de départ (le plus grand) jusqu'à ×1 ; les sprites
suivent en arrondi (à ×2 et ×1 ils sont un peu plus gros par rapport à la carte). Dézoomé au-delà des bords, la carte
est centrée (la forêt continue jusqu'au bord de la carte). La **molette** zoome autour du pointeur quand la souris est sur le parc (la page ne défile pas tant qu'elle y est). En
plein écran (la carte et la fiche d'un Pokémon cliqué), la hauteur de l'écran donne le zoom de départ (×4 sur un écran de
1440) ; Échap ou le même bouton en sort. Sur téléphone,
**pincement** à deux doigts (pas de plein écran sur iPhone : bouton caché). Le zoom n'est pas retenu d'une visite à
l'autre. **Nouvelle carte** : la dessiner dans Tiled (vue orthogonale, tuiles de 16 px, taille
fixe, jeux de tuiles incorporés, mêmes calques ; un feuillage dans « Devant » au-dessus de son tronc, posé dans
« Décors » et bloqué dans « Collisions »), puis `python outils/carte-parc.py <carte .tmx>` : la carte va dans
`wwwroot/parc/<nom du fichier>.json` (`Parc_1-2.tmx` → `parc-1-2.json` ; dans Git : rien que des numéros de tuiles), les
planches du pack qu'elle utilise dans `wwwroot/images/parc/tuiles/` (hors Git : le pack ne se redistribue pas), et
`deploy\fond-parc.cmd` les envoie sur le serveur. Sans les planches, le parc est sur de l'herbe unie, sans erreur.
`ParkMapTests` vérifie les quatre cartes de chaque parc (calques, « Départ » dans « Parc », dans la carte, au moins une
quinzaine de cases libres par Pokémon, chaque case libre accessible, et chaque taille garde les cases libres de la
précédente). Les cartes actuelles, `Parc_1-1.tmx` à `Parc_1-4.tmx`, sont faites par
`python outils/generer-parc.py <dossier Cute_Fantasy du pack> <dossier de sortie>` (Python avec Pillow ; mêmes tirages
à chaque fois : relancé sans changement, il redonne les mêmes cartes ; le parc entier est tiré une fois, chaque taille en
garde sa zone), puis passées une à une par `outils/carte-parc.py`.
**Plage** (deuxième paysage, à acheter) : `Plage_1-1.tmx` à
`Plage_1-4.tmx` (`plage-1-1.json` à `plage-1-4.json`), faites par `outils/generer-plage.py` (mêmes arguments). Une côte,
le sable au nord, la mer au sud : environ **65 % de mer et 35 % de sable** dans la zone des tailles 2 à 4 (les types Eau
y sont heureux ; Feu, Roche, Acier, Électrik, Sol et Fée malheureux), îlots, ponton et barque, palmiers (extension Desert
du pack), rochers. Zones : la vue de départ (24 × 20, moitié plage moitié mer : 52,5 % de mer, les Eau encore heureux),
40 × 31, 56 × 43, puis toute la carte. La mer et le bord du sable (écume) sont bloqués : 8 à 10 cases de sable libres par
Pokémon aux trois premières tailles (le test en exige 7 pour la plage), les types Eau nagent en plus dans la mer. Ce qui
n'est pas acheté est caché par une cocoteraie dense côté plage et un récif de gros rochers côté mer ; les îlots pas encore
achetés n'apparaissent pas. `ParkMapTests` vérifie aussi la part de mer (60 à 70 % des tailles 2 à 4, un peu plus de la
moitié à la taille 1).
**Volcan** (troisième paysage, à acheter) : `Volcan_1-1.tmx` à `Volcan_1-4.tmx` (`volcan-1-1.json` à `volcan-1-4.json`),
faites par `outils/generer-volcan.py` (mêmes arguments) avec l'extension Volcano du pack. Un plateau de roche volcanique
où un **grand lac de lave** déborde en trois **cascades** qui nourrissent des **coulées** finissant en **mares** (une
cascade a toujours un lac en amont et une coulée en aval, `ParkMapTests` le vérifie ; dessin repris de la carte retouchée
par l'utilisateur, `Volcan_1-4_modele.tmx`), un pont de pierre sur chaque coulée (celui de la
vue de départ, puis deux autres aux tailles 3 et 4), des arbres et des plantes de braise, des rochers (dans la lave aussi). Tout est de type **volcan** : les
Feu, Roche et Dragon y sont heureux, la plupart des autres malheureux (choix de l'utilisateur). Mêmes zones que la Forêt.
17 à 31 % de **lave** dans la zone (17 % dans la vue de départ : sa cascade, le bas du grand lac et la mare sous le pont),
bloquée : 14 à 20 cases de roche libres par Pokémon aux trois premières tailles (le test en exige 14, comme pour la
forêt). Ce qui n'est pas acheté est un champ de gros rochers ; la lave qui en sort est coupée à la lisière (le grand lac
continue sous les rochers), une cascade n'apparaît que tout entière. Les **cascades** et des **bulles** de lave (calque « Bulles »,
hors des décors) sont des tuiles animées de Tiled, jouées par `parc.js`. `ParkMapTests` vérifie le type volcan partout,
la part de lave libre, que toute case bloquée hors de la lave porte un décor (sinon `parc.js` la prendrait pour de la
lave) et les animations.
**Désert** (quatrième paysage, à acheter) : `Desert_1-1.tmx` à `Desert_1-4.tmx` (`desert-1-1.json` à
`desert-1-4.json`), faites par `outils/generer-desert.py` (mêmes arguments ; `--seulement <taille>` pour une seule) avec
l'extension Desert du pack (teinte 1, sable doré). Un désert **aride** avec **un seul point d'eau** : un **plateau** à deux
étages au fond (flanc de 3 cases au milieu, deux escaliers dans la vue de départ, une marche plus basse autour) porte un
**lac** qui se resserre en ruisseau et tombe en **cascade** (animée) dans l'**oasis** au pied du flanc, derrière une
corniche de sable. L'herbe n'est qu'autour de l'eau (palmiers) ; ailleurs, cactus, acacias, rochers, herbes sèches. La
taille 4 est la carte retouchée par l'utilisateur dans Tiled (plateau, raccords de la cascade), reprise à l'identique par le
générateur, qui en a tiré les autres tailles ; les quatre ont ensuite été retouchées à la main : **ne plus relancer le
générateur** sur ces cartes (il les écraserait), seulement `carte-parc.py` après une retouche. Sable : 52 / 71 / 76 / 87 % (plus de la moitié partout : les Sol heureux ;
Feu, Roche, Acier, Eau, Poison, Plante et Fée malheureux d'après la feuille « Habitat »). Mêmes zones que la Forêt. L'eau
et son bord de sable sont bloqués, les types Eau y nagent ; 11,3 cases libres par Pokémon dans la vue de départ (le test
en exige 11 au désert), 19 à 38 ensuite. Ce qui n'est pas acheté est un champ serré de cactus et de rochers ; l'eau qui en
sort est coupée à la lisière, son bord caché porte de petits rochers. `ParkMapTests` vérifie la part de sable, les humeurs,
les animations et la cascade (lac au-dessus, eau en dessous).
**Océan** (cinquième paysage, à acheter) : `Ocean_1-1.tmx` à `Ocean_1-4.tmx` (`ocean-1-1.json` à `ocean-1-4.json`),
faites par `outils/generer-ocean.py` (mêmes arguments). La **pleine mer, sans plage** : **trois îlots de sable** (bord d'écume de `Beach_Tiles`, compté comme de l'eau ; d'herbe bordée de
pierre avant le 2026-11-07),
placés à la main dans le générateur, **aucun dans la vue de départ** (toute en eau) ; 97 à 100 %
d'eau. **Seuls les
Pokémon qui nagent** (type Eau, Eau/Vol et Feu/Eau compris : `ParkLandscapes.Refusal`) peuvent y vivre : les autres sont
grisés dans la fenêtre de choix (« ne nage pas » dans l'infobulle, message au clic) et refusés par `ParkService.SetAsync`
(la liste vient du navigateur). Les îlots ne sont pas bloqués : les nageurs y sortent de l'eau (environ un quart du temps),
y vont d'un îlot à l'autre à la nage ; sans terre (la vue de départ), `parc.js` les garde dans l'eau (eau libre comptée
depuis le centre de la vue de départ). Des **rochers animés** (bloqués) dans l'eau. Mêmes zones que le volcan. Ce qui n'est pas acheté est un **récif** de
rochers serrés, qui fait aussi la bordure de la carte entière ; un îlot qui déborde de la zone est coupé à la lisière.
`ParkMapTests` vérifie la part d'eau, que la terre des îlots est exactement les cases libres (aucune dans la vue de
départ), qu'on va d'un îlot à l'autre par l'eau libre, et les animations.
**Grotte** (sixième paysage, à acheter) : `Grotte_1-1.tmx` à `Grotte_1-4.tmx` (`grotte-1-1.json` à `grotte-1-4.json`),
faites par `outils/generer-grotte.py` (mêmes arguments). Une **grotte naturelle** (planches `Tiles/Cave` du pack) : une
grande caverne au sol de terre, des **piliers de roche** (aucun dans la vue de départ), un **lac souterrain** qu'on
découvre à la taille 2 et qui s'étend aux tailles 3 et 4 (un deuxième, plus petit, à la taille 3), des **cristaux**
colorés, des **stalagmites**, des rochers et des **torches** (flamme animée) réparties régulièrement (grille en quinconce, 9 cases au moins entre deux). La roche vue de dessus n'a pas de tuile :
cases transparentes sur la **couleur de fond** de la carte (`backgroundcolor`, que `parc.js` met sous la carte à la place
de l'herbe). Le bord d'une salle est un anneau de pierres, avec un mur de deux rangées sous son bord du haut ; la salle de
chaque taille s'arrête juste hors de la zone, si bien que la zone reste libre (23 cases par Pokémon dans la vue de
départ, 24 à 32 ensuite). Les pierres du bord du lac sont **praticables** : les nageurs y entrent dans l'eau (`parc.js`
relie l'eau libre à la terre case par case) ; celles qu'un agrandissement changera en eau sont bloquées dès avant. Eau
libre : 0 / 4,5 / 8,7 / 5,6 % de la zone. Tout le reste est de type cave : Sol, Roche, Ténèbres, Spectre et Dragon heureux, Vol, Eau, Feu et Fée
malheureux. **Pénombre** : un calque d'objets « Lumières » (un point par torche ou bouquet de cristaux, avec son rayon et
sa couleur) ; `parc.js` y dessine une seule fois un voile sombre (`SHADE`, devant les Pokémon, sous le brouillard), éclairci
autour de chaque lumière et teinté de sa couleur. `ParkMapTests` vérifie la part de cave, les humeurs, que les nageurs
atteignent toute l'eau du lac depuis le bord, la couleur de fond, les lumières, l'écart entre les torches et leur animation.
**Montagne** (septième paysage, à acheter) : `Montagne_1-1.tmx` à `Montagne_1-4.tmx` (`montagne-1-1.json` à
`montagne-1-4.json`), faites par `outils/generer-montagne.py` (mêmes arguments). **Tous les Pokémon** y vont (ils marchent
dans la vallée, les Eau nagent dans la rivière), mais **seuls les volants** (type Vol) montent sur la montagne ; **à la
montagne, tout type Vol vole**, Feu/Vol et Eau/Vol compris (ailleurs, ils vont dans la lave ou nagent :
`ParkHabitats.MovementOf(type1, type2, paysage)`). Une
vallée d'herbe bleutée traversée d'ouest en est par une **rivière** qui entre et sort par les bords de la carte, à
toutes les tailles (la forêt de ce qui n'est pas acheté ne la couvre jamais), avec **trois ponts de bois** (un dans la vue
de départ, deux à la taille 3), des **massifs aux
flancs de pierre sur deux étages**, sans escalier : un plateau (herbe verte) et parfois un sommet posé dessus (herbe vert
jaune), des sapins, des rochers et des nids là-haut. Les plateaux viennent des tuiles de hauteur de `Grass_Tiles` : rebord
d'après les quatre coins de chaque case, flanc de 2 à 4 lignes sous le bord du bas (bas plat : la planche n'a pas de coin
rentrant avec un flanc). Le dessus des plateaux et des sommets est bloqué pour la marche, mais un volant s'y pose : calque
**« Sommets »** ; rebords et flancs, qu'il survole sans s'y arrêter (en hauteur, comme au-dessus de l'eau) : calque
**« Survol »** (`SUMMIT` et `AIR` dans `parc.js`). Ce qui n'est pas acheté est une **forêt de sapins**, qui fait aussi la
bordure de la carte entière (les massifs restent hors de cette bordure). **Un massif n'est montré que tout entier** : à
une taille où il déborde de la zone, la forêt le cache (un au départ, trois à la taille 2, neuf à la taille 3 ; la carte
entière n'en ajoute pas, l'anneau entre la bordure et la taille 3 est trop mince) ; aucun sapin de la forêt ne cache le
pied de leurs flancs. La vallée est reliée à pied (les ponts relient ses deux rives) : 11,3 / 17,1 / 19,7 / 28,7 cases de
terre par Pokémon, plus 29 à 200 cases de sommets pour les
volants. Surtout de la végétation et des flancs (falaise) : les
volants y sont heureux. Essai du 2026-11-07 (instance de test : achat et choix dans la vraie page, puis 15 min simulées aux
tailles 1, 2 et 4 avec 14 volants, 3 nageurs et 3 marcheurs) : volants 22 à 27 % du temps sur les sommets, 8 à 11 %
au-dessus des flancs ; nageurs 55 à 69 % dans la rivière ; marcheurs jamais en haut ; aucune case interdite.
`ParkMapTests` vérifie les calques « Sommets » et « Survol » (cases bloquées, toutes atteintes en volant), qu'aucun sommet
n'est perdu à l'agrandissement et les humeurs.
**Donjon** (huitième paysage, à acheter) : `Donjon_1-1.tmx` à `Donjon_1-4.tmx` (`donjon-1-1.json` à `donjon-1-4.json`),
faites par `outils/generer-donjon.py` (mêmes arguments), avec l'extension Dungeons du pack (teinte Dungeon_1, pierres
rondes). Un **souterrain délaissé** ouvert à tous : des **salles et des couloirs** de pierre creusés dans la roche (la
roche vue de dessus est la couleur de fond de la carte, comme la grotte), le dessus du mur tout autour, sa face sous le
bord du haut ; chaque salle et chaque couloir appartient à une taille et n'est montré que tout entier (la grande salle à
piliers de la vue de départ ; deux longues salles à la taille 2 ; quatre salles aux coins, deux cryptes et deux salles
d'égout, et deux galeries à la taille 3 ; à la carte entière, les grandes salles des bords, qui se rejoignent dans les
coins : une galerie tout autour). Des **bassins d'égout** (eau
bloquée, où les nageurs vont ; leur rebord de pierre se parcourt), deux avec un petit pont de bois ; des piliers brisés,
des tombes, une statue, quelques pots, caisses, os et gravats (peu : le sol reste dégagé), des pics du sol animés, de l'or
et des coffres oubliés. **Pénombre** comme la grotte : des torches contre les murs (flamme animée) et des candélabres jusqu'à ce
qu'aucune case de dallage ne soit à plus de 7 cases d'une lumière. La face des murs et l'ombre à son pied sont bloquées
(on ne marche pas au bas des murs) ; les couloirs horizontaux et les galeries ont cinq rangées, dont deux où l'on marche.
Un objet bloquant a toujours du dallage tout autour. 14,5 / 14,1 / 18,0 / 24,2 cases libres par Pokémon. Tout est de
type donjon (sauf l'eau des bassins et les ponts) : Spectre, Ténèbres, Poison, Psy, Acier et Dragon heureux, Normal, Vol,
Eau, Plante et Fée malheureux. `ParkMapTests` vérifie la part de donjon, les humeurs, que les nageurs atteignent l'eau de
chaque bassin, la couleur de fond, les lumières et les animations.
Les huit générateurs partagent leur moteur (`outils/parc_carte.py` : jeux de tuiles, tuiles animées, calques, formes,
écriture des cartes).
**Types de cases** (pour le bonheur des Pokémon, ci-dessous) : sable, cave, falaise, végétation, eau, donjon, volcan, ou
aucun (chemins, ponts). `outils/carte-parc.py` les déduit des planches (`HABITAT_RULES` : herbe, haies, arbres... → végétation ;
eau ; chemins → aucun ; falaises, caves, plages, et les extensions désert, volcan, donjons) et les écrit dans le champ
`habitats` de la carte (une chaîne par ligne, un chiffre par case). Une case prend le type de sa tuile de « Sol », qu'une
planche de sol dans « Décors » remplace ; objets, arbres et fleurs gardent le type du dessous. Une planche sans règle
arrête le script. Ce que chaque type de Pokémon **aime ou non** vient de la feuille « Habitat » de l'utilisateur, recopiée
dans `ParkHabitats` (par exemple Eau : aime l'eau, aucun autre habitat ; Roche : aime cave et volcan, pas le sable, la
végétation ni l'eau). `ParkHabitats.Map(paysage, taille)` donne le type de chaque case et leur nombre dans la zone « Parc »
(cartes lues au démarrage) ; dans le navigateur, `habitatAt(x, y)` de `parc.js`. En **mode debug**, le bouton
« Habitats (debug) » colore chaque case selon son type, avec la légende et le nombre de cases de chaque type.
**Bonheur** (`ParkHabitats.MoodOf`) : d'après les types du Pokémon, ce qu'il aime ou non (un double type aime un habitat
si l'un de ses types l'aime, même si l'autre le déteste). Il est **malheureux** si un habitat qu'il n'aime pas couvre
50 % ou plus de la zone « Parc » (toutes ses cases : chemins, eau et forêt de la lisière comprises), sinon **heureux** si
un habitat qu'il aime en couvre plus de 50 %, sinon **normal**. Le parc compte selon son paysage et sa taille. La fiche d'un Pokémon du
parc montre son **portrait** Donjon Mystère Happy, Normal ou Sad (SpriteCollab, dans le dossier le plus proche de sa
forme, chromatique, femelle ; sinon son portrait Normal ; sans portrait : le sprite) à la place du sprite, et la raison
sous son nom (« Heureux : aime la végétation (80 % du parc). »). Dans la Forêt (69 à 80 % de végétation) :
les Pokémon qui aiment la végétation sont heureux, les Roche et les Eau (sans second type qui l'aime) malheureux, les
autres normaux ; à la Plage (65 % d'eau), les Eau sont heureux, ceux qui n'aiment pas l'eau malheureux ; au Volcan (tout
de type volcan), les Feu, Roche et Dragon heureux, les autres malheureux sauf ceux qu'il laisse indifférents.
Pour gérer son parc : la liste déroulante de la fenêtre, à droite de la recherche, montre **« Tous les Pokémon »** (par
défaut, à chaque ouverture), **« Ceux de ce parc »** ou **« Dans aucun parc »** (ni ici ni dans un autre parc), avec la
recherche et les pastilles ; elle suit le parc enregistré : cocher ou décocher ne la change pas avant « Valider », un
Pokémon décoché reste affiché pour pouvoir le recocher. **« Tout retirer »** décoche tout (rien ne change avant « Valider »), et **« Vider le parc »**, à
côté de « Choisir les Pokémon », le vide d'un coup après confirmation (`ParkService.ClearAsync`) : ses Pokémon restent dans
la collection. Ni l'un ni l'autre pour un visiteur. Un clic sur un Pokémon du parc le fait se tourner vers toi et ouvre sa fiche, avec « Retirer du parc ». La fiche n'est
donnée que pour un Pokémon de ce parc (`ParkService.GetMemberAsync`) : le numéro vient du navigateur, et un visiteur ne
doit pas lire ainsi le reste de la collection.
Un Pokémon qui quitte la collection (retiré, sauvegarde supprimée) quitte le parc (table `ParkMembers`, suppression en
cascade). **Sauvegarde remplacée** (mise à jour sur le site ou par la 3DS, échange, GTS, « Transfert ») : ses Pokémon sont
effacés puis recréés en base, mais ceux qui y sont toujours **gardent leur place** (parc, ordre, malus) : `ParkStays`, relevé
avant l'effacement et rendu après par `StoredSaveService` (`UpdateAsync`, `ApplyServerVersionAsync`), reconnaît le même
Pokémon à son empreinte, même évolué ou changé de case (demandé le 2026-12-20 ; avant, le parc se vidait). Celui que le parc
n'accepterait plus (évolution sans sprites, ou qui ne nage pas, pour l'océan) le quitte. Les mondes Minecraft n'ont pas de
Pokémon au parc. Tests : `ParkSaveUpdateTests`.

Animation dans le navigateur (`wwwroot/js/parc.js`, Phaser), avec les sprites Donjon Mystère Idle, Walk, Sleep, Charge, Attack et Hurt (8 directions)
de la **forme** du Pokémon (Raichu d'Alola, Ponyta de Galar, Zarbi B...) ou de sa **Méga-Évolution** s'il tient sa gemme,
chromatique et femelle quand SpriteCollab les a, sinon ceux de l'espèce (`PokemonSprites.DonjonFolder` : noms de formes de
PKHeX rapprochés de ceux de SpriteCollab, `images/donjon/formes.json`). Pour qu'ils aient l'air de vivre :
- une **énergie** qui baisse en marchant et remonte en dormant (3 à 5 minutes d'activité, puis une sieste d'une minute) ;
- des **intentions** : explorer un endroit du parc, rendre visite à un Pokémon de sa famille d'évolution (`ParkService.Family`)
  et rester un moment avec lui, observer autour de soi, aller dormir près d'un congénère ;
- un **caractère** tiré de la nature (Vitesse augmentée : plus actif ; diminuée : plus dormeur ; Déf. Spé. : plus sociable) ;
- la **nuit** (heure de l'appareil, 22 h – 6 h, progressive le soir et à l'aube) : le parc s'assombrit, ils s'endorment plus
  tôt et dorment longtemps ;
- la **curiosité** : un Pokémon éveillé se tourne vers le pointeur de la souris, et vient souvent voir de près ;
- le **malheur** (humeur « malheureux », voir « Bonheur ») : toutes les 45 s à 1 min 30 environ, il marche jusqu'au
  Pokémon le plus proche à 8 cases au plus (pas de sa famille, éveillé ou endormi) et l'**attaque** (animation Attack) ;
  le Pokémon frappé a mal (Hurt, un dormeur se réveille), puis **s'enfuit** deux fois plus vite à 6 à 10 cases de
  l'attaquant, sans répliquer. Immobile, un malheureux **boude** aussi (Hurt seul) toutes les 40 s environ. Un **nuage
  d'orage** pleut au-dessus de chaque malheureux. Le Pokémon frappé prend le **malus « attaqué »** : un niveau de bonheur
  en moins pendant 15 min, un de plus et 15 min de plus s'il est attaqué de nouveau (jamais sous malheureux), enregistré
  par la page du propriétaire ; devenu malheureux, il attaque à son tour. L'humeur est
  donnée par la page (`ParkPokemon.Mood`, `Malus`) ; les attaques se passent dans le navigateur (un visiteur voit les siennes, sans malus). En
  **mode debug**, « Attaquer (debug) » dans la fiche d'un Pokémon le fait attaquer le plus proche, quel que soit son
  bonheur ;
- des **chemins** qui contournent les obstacles (recherche de chemin sur les cases de la carte, lissée en lignes droites) :
  jamais sur une case bloquée, ni hors de la zone « Parc » ;
- l'**eau** : les Pokémon de type **Eau** (l'un de leurs deux types) **nagent** dans l'eau libre (sans rocher, nénuphar
  ni récif ; plus le bord qui la touche, comme l'écume de la plage), environ deux promenades sur trois, et y dorment ; dans
  l'eau, le bas du sprite est caché et des remous remplacent l'ombre. Les types **Vol** la **survolent** (raccourci, et
  de temps en temps un tour au-dessus de l'eau), plus haut que leur ombre, mais ne s'y arrêtent pas : ils se posent et
  dorment sur la terre ferme. Un Eau/Vol nage. Les autres ne vont pas dans l'eau ; un malheureux qui ne nage pas
  n'attaque pas un Pokémon dans l'eau. La façon de se déplacer vient de la page (`ParkPokemon.Moves`,
  `ParkHabitats.MovementOf`) ;
- la **lave** (Volcan) : les types **Feu** y vont **de temps en temps** (une promenade sur quatre, `LAVA_BATH` dans
  `parc.js` : bien moins que les Eau dans l'eau, choix de l'utilisateur), s'y enfoncent comme un nageur, avec des remous
  dorés ; ils n'y dorment pas (fatigués, ils en sortent d'abord) et arrivent au parc sur la roche. Un Feu/Vol va dans la
  lave plutôt que de voler ; un Feu/Eau nage et va dans la lave. Les types **Vol** la survolent comme l'eau ;
- le nom au survol, des « z » au-dessus des dormeurs, les plus bas dessinés devant (devant les arbres aussi : chaque
  feuillage est trié selon la ligne de son tronc). Les positions ne sont pas gardées.

**Déplacer un Pokémon** (propriétaire du parc seulement ; pas les visiteurs) : un **appui d'une demi-seconde** sur lui sans
bouger (souris ou doigt) le **soulève**, un cercle se remplit à côté de lui pendant l'appui ; bouger avant fait défiler la
vue, relâcher avant ouvre sa fiche. Il
suit le pointeur, un peu au-dessus de son ombre, devant tout, avec son animation **Charge** (Idle quand SpriteCollab ne
l'a pas) ; la case visée est encadrée en clair si on peut l'y poser, en **rouge** sinon (eau, sauf pour un type Eau ; lave,
sauf pour un type Feu ; arbre, rocher, banc, hors de la zone « Parc »). Lâché sur une case interdite, il **revient à sa place** ; posé, il reste quelques secondes
immobile puis reprend sa vie (un dormeur soulevé se réveille). Près du bord de la vue, la vue défile. Deux doigts pendant
le transport : pincement, le Pokémon revient à sa place. Rien n'est enregistré : comme les positions, le déplacement ne
vaut que dans ce navigateur.

## Parc : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`/parc`, `Pages/Park.razor`, `Services/ParkService.cs`, affichage et animation `wwwroot/js/parc.js` (Phaser), cartes
faites dans [Tiled](https://www.mapeditor.org) avec le pack Cute Fantasy (voir « Crédits »). Tout le reste (cartes de
chaque paysage, générateurs, types de cases, comportement, tests) : `docs/claude/parc.md`.

- Pokémon de la collection, toutes générations, hors œufs. **20 places** (`ParkService.BaseCapacity`), **Agrandir** :
  25 000 ₽ pour 20 de plus, 3 fois (`ParkService.ExpansionPrice`, `ExpandAsync`), payés par une sauvegarde choisie
  (`InventoryService.PayAsync`, voir « Inventaire »). Taille vérifiée dans la mise à jour elle-même, dans la transaction
  du paiement (deux achats simultanés ne la dépassent pas ; refus : paiement annulé) ; achat au journal. Un parc déjà
  au-dessus de sa capacité garde ses Pokémon, sans pouvoir en ajouter.
- **Un parc par paysage** (`ParkLandscape`, table `Parks`, index unique compte + paysage) : Forêt créée à la première
  visite, puis Plage, Volcan, Désert, Océan, Grotte, Montagne et Donjon à **25 000 ₽** (`ParkService.ParkPrice`,
  `BuyAsync` : `INSERT OR IGNORE` dans la transaction du paiement). Chaque parc a sa taille. Chaque méthode revérifie que
  le parc (numéro venu du navigateur) est à ce joueur. **Un Pokémon dans un seul parc** (table `ParkMembers`, suppression
  en cascade quand il quitte la collection ; il y reste quand sa sauvegarde est remplacée, s'il y est toujours : `ParkStays`). Nom, cartes et textes de chaque paysage : `ParkLandscapes`.
- Océan : seuls les nageurs (`ParkLandscapes.Refusal`, revérifié par `ParkService.SetAsync`). Espèces sans sprites
  SpriteCollab : refusées. Dans la fenêtre de choix, un Pokémon qui ne peut pas venir (`ParkCandidate.Locked`) est
  grisé (sprite en noir et blanc, pâle) et rangé à la fin ; un clic donne la raison sans le cocher.
- **Bonheur** (`ParkHabitats.MoodOf`, d'après la feuille « Habitat » de l'utilisateur) : malheureux si un habitat qu'il
  n'aime pas couvre 50 % ou plus de la zone « Parc », sinon heureux si un habitat qu'il aime en couvre plus de 50 %, sinon
  normal ; un double type aime un habitat si l'un de ses types l'aime.
- **Malus « attaqué »** (`ParkService.RecordAttackAsync`, colonnes `MalusUntil` et `MalusLevels` de `ParkMembers`,
  migration `ParkAttackMalus`) : attaqué, un Pokémon perd un niveau de bonheur (heureux → neutre → malheureux) pendant
  15 min ; attaqué de nouveau pendant son malus, un niveau de plus (jamais sous malheureux) et 15 min de plus sur le même
  compteur ; fini, tout est oublié et l'habitat décide de nouveau. Enregistré seulement depuis la page du propriétaire
  (numéro revérifié : ce Pokémon, dans ce parc du joueur) ; changer de parc l'efface. Un malheureux (habitat ou malus)
  attaque et boude, avec un nuage d'orage au-dessus de lui.
- **Fenêtre « Humeurs »** (demande du 2026-12-04, propriétaire seulement, grisée parc vide) : Pokémon du parc en trois
  groupes, Heureux, Neutres, Malheureux (`ParkService.ListMoodsAsync`, `ParkMoodEntry`), **humeur de l'habitat seule,
  sans le malus « attaqué »** (choix de l'utilisateur) ; un clic sur l'un d'eux ouvre sa fiche par-dessus la fenêtre, qui reste ouverte (demande du 2026-12-04) ; retiré du parc depuis sa fiche, la fenêtre se met à jour.
- Fenêtre « Choisir les Pokémon » : liste « Tous les Pokémon » (par défaut) / « Ceux de ce parc » / « Dans aucun parc »,
  d'après le parc enregistré (rien ne bouge avant « Valider ») ; un filtre d'affichage seulement, `SetAsync` revérifie.
- Un clic sur un Pokémon joue son **cri** (`ParkPokemon.Cry`, `wwwroot/js/cris.js`), visiteur compris ; bouton du son
  après les boutons d'action sur son propre parc, à côté du titre sur celui d'un autre joueur (volume, son coupé : voir
  « Images », réglage du son).
- La fiche n'est donnée que pour un Pokémon de ce parc (`ParkService.GetMemberAsync`), et à un visiteur (`forVisitor`)
  seulement si son nom est permis (`NameHidden`). Positions et déplacements à la
  souris ne sont pas enregistrés (navigateur seulement). Visiteurs : rien qui modifie.
- Déplacer un Pokémon : **appui d'une demi-seconde sans bouger** (souris ou doigt), un cercle se remplit à côté de lui ;
  bouger avant fait défiler la vue (on ne prend pas un Pokémon en voulant seulement bouger la vue).
- **Planches du pack Cute Fantasy** (licence : ni revente ni redistribution) : servies seulement avec le jeton du jour
  que le serveur met dans la page d'un parc (`ParkTileTokens`, option `tilesToken` de `parc.js`, Parc et cache-cache,
  invités compris) ; sans lui, ou trop vieux (plus d'un jour) : 404. Détail : « Carte (Tiled, pack Cute Fantasy) ».
