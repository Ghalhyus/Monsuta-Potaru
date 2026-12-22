# Combats

Règles en bref : en fin de fiche (reprises du README le 2026-12-03).

## Musiques (aucune)
- Les cinq pistes « Battle! » de HeartGold / SoulSilver déposées le 2026-11-15 (jamais branchées) ont été **retirées le
  2026-12-15**, avant la bêta, avec celles de l'échange : musique protégée, que le site diffuserait à tous (dossier
  `/images` servi sans connexion). Seules des musiques libres (CC0, CC BY…, citées dans les « Crédits » du README) peuvent
  revenir.
- Pour plus tard, questions déjà posées sans réponse : piste au hasard (la même pour les deux) ou choisie dans
  « Préférences », boucle (les pistes finissent par un fondu : reprise au début ou points de boucle), fin du combat (fondu,
  victoire.mp3 si fournie). Le réglage du son existe déjà (`images.md`, « Réglage du son » : `son.js`, bouton à côté du
  titre de la page) : une musique de combat n'aura qu'à prendre `volume()` et `onSoundChange`. Modèle à
  suivre : `TradeSounds` et la classe `Music` de `wwwroot/js/echange.js` (`docs/claude/multijoueurs.md`).

## Moteur
- Simulateur de Pokémon Showdown (`showdown/`, `@pkmn/sim` en version fixée ; `npm ci --ignore-scripts --prefix showdown` en local et
  dans la CI ; étape `node` du `Dockerfile`). Aucune mécanique de combat réécrite en C# : le site traduit le protocole
  (`BattleView`) et dessine l'interface.
- Nouveau format (génération) : `BattleTeam.Format`.
- `combat.js` reçoit les Pokémon **par numéros** (PKHeX) et les traduit en noms de Showdown : `byNum` préfère l'entrée
  standard de la génération (un objet « Past » de la 2e génération partage parfois son numéro : « Berry » / « Oran Berry »).
- `combat.js` ne transmet que les choix et la fin forcée. `>eval` existe dans le simulateur : **jamais**.

## Protocole
- Lignes `|split|<camp>` suivies de la version secrète (pour ce camp) puis de la publique.
- Un choix peut être refusé (« [Unavailable choice] ») : Showdown renvoie une requête corrigée, à laquelle on répond de nouveau.
- Nouvelle ligne ou nouvel effet : `BattleView` note ce qu'elle ne sait pas traduire (`Unhandled`).
- Cas rares : monter temporairement le nombre de combats de `RandomBattles_EndAndAreFullyTranslated` (300 : ~2 min 30) ;
  relire les phrases : écrire le journal d'un combat (`Steps1`) dans un fichier.
- Recensement des lignes produites par Showdown : en Node (`BattleStreams`, équipes au hasard en « gen3customgame » :
  `@pkmn/sim` n'a pas le générateur d'équipes aléatoires).

## Choix de l'équipe
- Recherche et pastilles de « Ma collection » au-dessus des Pokémon (`PokemonPickerSearch`, `NoEggs`) : voir
  `multijoueurs.md`, « Recherche des Pokémon à choisir ». L'équipe (`team`) n'est jamais réduite par un filtre.

## Combat en direct
- `BattleHub` tient l'état sous `BattleSession.Gate` (le simulateur écrit sur son propre fil) ; les pages lisent par
  `Snapshot` et `Steps` (copies).
- Ordre des verrous : celui du hub, puis celui de la session, jamais l'inverse.
- `Leave` relit l'étape sous le verrou du hub : un « Annuler » arrivé pendant que `SubmitTeam` lance le simulateur attend
  la fin du lancement, puis abandonne (sinon le combat était annulé et le processus Node restait vivant pour toujours).
  Test : `BattleHubTests.Leave_WhileTheSimulatorStarts...`, avec le crochet interne `BattleHub.Starting`.
- Limites (constructeur, réglables dans les tests) : `maxBattles` (100) combats en cours sur le site, refus au second
  `SubmitTeam` qui le lancerait (son équipe n'est pas gardée, il peut réessayer) ; `maxTurns` (300) : `forcetie` envoyé
  au simulateur dès que `FirstView.Turn` l'atteint (combats sans fin de deux joueurs qui changent de Pokémon).
- Simulateur muet : si c'est à lui de répondre (aucun choix attendu d'un joueur, ou fin demandée) depuis `SimulatorSilence`
  (1 minute), le combat est annulé et son processus arrêté (`OnSilent`, dans `Tick`). `combat.js` s'arrête de lui-même à la
  première erreur. Tests : `BattleHubTests`.
- Délai de choix : à partir de la requête + la durée des étapes du tour (`BattleTiming.Playback`).
- Page : `PlayAsync` ne fait rien quand il n'y a pas d'étape nouvelle (un simple « l'autre a choisi » refermerait le menu
  ouvert sous le clic du joueur).
- Résultats : `BattleRecorder` (service hébergé) écoute `BattleHub.Finished` et écrit `BattleRecords` à côté du fil du
  simulateur. Tests : `BattleRecorder.RecordAsync` appelé directement. `Recorder_WritesEachFinishedBattle` attend le
  signal `SavedChanges` de son contexte (`SignalingFactory`) au lieu d'interroger la base : `TestDatabase` n'a qu'une
  connexion SQLite, que deux fils ne doivent jamais utiliser en même temps (échecs au hasard en CI, « SQLite Error 5:
  'not an error' » dans `CreateFunction`, le 2026-11-01).
- **Recommencer** (règles communes : `docs/claude/multijoueurs.md`) : dans `.battle-end` (écran du bas), le bouton
  « Recommencer avec … », ou la proposition de l'autre (`.battle-rematch-offer`, Accepter / Refuser). Mesuré à 2293×850
  avec une alerte : tient dans l'écran du bas en empilé (le plus serré : 3 px de marge), côte à côte et hybride (colonne).
  `.battle-end` est en `position: absolute` : `--dessus` ne change pas. Test de page rapide : combat annulé pendant le
  choix des équipes (accepté, donc on peut recommencer), sans lancer le combat.

## Interface (deux écrans, façon 4e génération)
- Tout est dessiné en CSS (`app.css`, « Combats ») d'après des captures d'écran fournies par l'utilisateur (carte
  Trello 108) : disposition, formes et couleurs reprises, **aucun graphisme découpé d'un jeu**, police du site (son choix).
- Les deux écrans ont la même largeur (`--ecran`) en 4:3 ; leur contenu se mesure en `em` (1em = 1/32 de la largeur) et
  en % : ne jamais y mettre de `rem` ni de `px` (les proportions casseraient à une autre taille).
- Disposition : `BattleLayout` (empilés, côte à côte, hybride par défaut depuis le 2026-11-14), boutons `.battle-layout`
  et « Préférences » ; retenue dans le compte (`docs/claude/comptes.md`, « Préférences »). `.battle-zone` est un conteneur CSS : sous 40rem de
  large, toujours empilés sur toute la largeur et boutons cachés, quel que soit le mode choisi.
- **Mode hybride** (`.battle.hybride`, maquette de l'utilisateur du 2026-11-14) : même page, mêmes éléments, seul le CSS
  change (bloc `@container` « Mode hybride ») : le terrain en grand, `.battle-bottom` réduit à un panneau à droite (44 %
  de la largeur du terrain, même hauteur) où tout passe en colonne (`position: relative`, `inset: auto` sur les boutons
  placés en absolu ailleurs). Ce que la page change pour lui : ABANDONNER rendu après POKéMON (ordre de la colonne).
  La ligne des sauvegardes et les boutons de disposition restent **au-dessus** du combat, comme dans les autres modes
  (l'utilisateur a refusé de les passer dessous pour gagner de la hauteur, le 2026-11-14). Dans le panneau : barre des Pokéballs toujours affichée, sur deux lignes ; équipe sur
  une ligne par Pokémon, sans niveau ni boîte de message. Un bouton ajouté au menu doit aussi tenir dans cette colonne.
- **Mode agrandi** (maquette de l'utilisateur du 2026-11-14, « comme un plein écran sans cacher l'interface du site ») :
  bouton « Agrandir » / « Réduire » (`.battle-agrandir`, `aria-pressed`) dans les actions du bloc « Combat contre … »,
  **juste à côté du titre**, sur sa ligne (demandé par l'utilisateur le 2026-11-14 ; ni sous le titre, règle des autres
  blocs, ni collé à droite comme sur la maquette) : classe `.en-cours` du bloc, qui passe `.block-header` en ligne. Le
  bouton n'existe qu'une fois le combat commencé (pendant la demande et le choix des équipes : « Annuler le combat »,
  sous le titre comme ailleurs, et pas de classe `.agrandi`).
  Classe `.agrandi` sur le bloc (`.battle-block`, conteneur CSS nommé `combat-bloc`) : CSS seul (bloc « Mode agrandi »
  après le mode hybride) ; cache `.battle-saves` et `.battle-layout`, enlève les tailles maximales (34/48/56rem) et
  réduit `--dessus`. Le bouton est caché quand le bloc fait moins de 42.2rem (zone sous 40rem + marges intérieures
  d'Ardoise : rien à agrandir). Retenu dans le compte (`BattleEnlarged`).
- `.battle-btn` pose `gap` (donc `row-gap`) : dans une grille serrée (`.battle-member` du mode hybride), le remettre à
  zéro, sinon la dernière ligne déborde et se fait rogner.
- Zone large : la taille fait tenir les écrans dans la hauteur de la fenêtre, `--dessus` étant la hauteur de ce que la
  page affiche au-dessus et au-dessous (mesurée dans Ardoise ; `--alertes` compte les alertes, posé par la page) :
  24rem en taille normale, 19.1rem en mode agrandi (limites mesurées : 23.9 et 19.0). Un élément ajouté au-dessus des
  écrans : corriger `--dessus` (les deux), sinon la page défile ; mesure : `document.documentElement.scrollHeight` doit
  valoir `innerHeight`. À 2293×850 px CSS (écran de l'utilisateur), avec une alerte : terrain de 545 px CSS de large en
  hybride, 650 agrandi (la hauteur limite : marges sur les côtés).
- Boutons du jeu : `.battle-btn` (deux tons `--haut` / `--bas`, coins rouges au survol et au focus clavier). Les
  capacités prennent la couleur du type par `--type`. Plus de bouton SAC depuis le 2026-11-14 (inutile pour l'instant,
  choix de l'utilisateur) : ABANDONNER à gauche et POKéMON à droite se partagent le bas de l'écran tactile.
- Le menu de l'équipe prend tout l'écran du bas (`ShowsTeam`, classe `.equipe`) : la barre de Pokéballs, toujours
  rendue, est cachée par le CSS (sauf en mode hybride) et le minuteur passe dans la boîte de message. Un Pokémon K.O. n'a plus ses PV maximum dans la requête de Showdown (« 0 fnt ») : pas de « 0/159 ».

## Fiche d'un Pokémon de l'équipe (carte Trello 111)
- Quatre écrans de l'écran du bas (`Menu.Member`, `Summary`, `MemberMoves`, `MoveDetail`), ouverts depuis le menu
  POKéMON : sélection (`pokemon_selectionne.png`), résumé (`resume.png`), capacités (`move.png`) ; le détail d'une
  capacité n'a pas de maquette (proposé le 2026-11-14, à valider par l'utilisateur). Pas de ligne d'expérience sur le
  résumé (choix de l'utilisateur : les combats n'en donnent pas). Consultable pendant son propre choix seulement.
- `BattleSheet.Of(membre de la requête)` : rien n'est relu dans la sauvegarde. La requête de Showdown ne donne ni les PP
  d'un Pokémon resté dans sa Ball, ni les PV maximum d'un K.O. (« 0 fnt »), ni les types : `combat.js` les ajoute
  (`Pokemon.prototype.getSwitchRequestData` : `pp`, `maxhp`, `types`) et écrit la puissance de Puissance Cachée au bout
  de son identifiant (« hiddenpowerdark70 »). Statistiques : `stats` de la requête (hors modificateurs de combat).
- Identifiants de capacités de la requête : « return102 », « frustration1 », « hiddenpowerdark70 » ;
  `BattleNames.ParseMove` en tire le numéro, le type de Puissance Cachée et la puissance écrite. Catégorie de Puissance
  Cachée : d'après son type (règle de la 3e génération, `BattleSheet.PhysicalTypes`).
- `BattleDexData.cs` est généré par `outils/combats_textes.py` (réseau et `showdown/node_modules` nécessaires) : puissance,
  précision et catégorie du simulateur pour la génération donnée ; descriptions françaises de PokéAPI, du plus ancien jeu
  qui en a une : Rubis/Saphir pour 70 des 76 talents (style court, « Augmente attaques PLANTE. »), Noir/Blanc pour les
  six autres et pour toutes les capacités (PokéAPI n'a pas de texte français de capacité avant). Une nouvelle génération
  de combats : relancer le script avec son numéro (une seule table aujourd'hui).
- `BattleNames.Index` saute les noms sans lettre (« ??? ») : sinon un objet vide (« ») trouvait le premier numéro
  inutilisé (114) et la fiche demandait `images/objets/114.png`.
- CSS : `.battle-sheet*`, `.battle-stat`, `.battle-shift` (bloc « Fiche d'un Pokémon de l'équipe ») ; en mode hybride le
  résumé passe sur une grille à deux colonnes (`display: contents` sur ses deux blocs, ordre par `order`) et le minuteur
  des fiches est caché (il est déjà dans la barre des Pokéballs). Couleurs des types : `.type-<type>` pose
  `--type` (capacités du menu, capacités et types de la fiche) ; règles communes à tout le site depuis le 2026-12-05
  (échecs, fiche d'un Pokémon), Fée comprise.

## Cris (2026-12-04)
- `Battles.CryOf(step, cries)` : étape `SwitchIn` (envoi, `drag`, remplacement) ou `Faint`, Pokémon de son côté
  (`Mine` : `Scene.Me`, sinon `Scene.Foe` ; au K.O. il est encore sur le terrain, à 0 PV) ; cri de l'espèce (les formes
  de la 3e génération crient comme elle). `PlayAsync` appelle `window.playCry` (`app.js`, qui charge `cris.js`) après
  `StateHasChanged`, avant l'attente de l'étape. Les deux joueurs entendent les deux camps.
- Testé par `PokemonCriesTests` (étapes écrites à la main, K.O.) et `BattlesPageTests` (invocations `playCry` du début
  du combat) ; vérifié dans le navigateur le 2026-12-04 (envoi, K.O. de Pikachu, remplacement). K.O. : même cri, à
  vitesse normale (le cri ralenti des jeux a été refusé par l'utilisateur).

## Sprites (`BattleSprites`)
- Ceux du jeu **de celui qui regarde** (sa sauvegarde, connue quand son équipe est acceptée : `BattleTeamResult.Sprites`),
  dans les dossiers des living dex de 3e génération (`dos/`, `chromatique/`, `outils/images.py combats`).
- Forme qui ne change que l'image (lettre de Zarbi) : passe quand même par `forme` ; `combat.js` la donne à Showdown comme
  forme d'aspect (`cosmeticFormes`), qui la remet dans la description du Pokémon.
- Nouvelle génération de combats : ses dossiers dans `BATTLE_SPRITES` (PokéAPI a des dos jusqu'à la 5e).

## Tests
- Les tests de combat lancent le vrai simulateur (`BattleTests.Showdown()` : échec clair s'il n'est pas installé ; il faut Node 22+).
- La traduction (`BattleView`) se teste sans lui : `BattleViewTests` donne des lignes du protocole écrites à la main
  (Sacha / Pika contre Ondine / Abo) et compare la phrase entière, l'animation, le côté (`Mine`) et le terrain (PV,
  statut, Pokémon restants, météo, issue). Une nouvelle phrase de `BattleView` : un cas dans la théorie de son genre ; une
  ligne passée sous silence : `QuietLines_ShowNothing`. Les combats au hasard (`RandomBattles_…`) ne vérifient que
  l'absence de ligne non traduite : seuls, ils laissaient 23 % de mutants tués (Stryker, 2026-11-28) ; 97,8 % avec
  `BattleViewTests`. Restent des équivalents : bras de `StatusText` (`brn`, `frz`, `psn`, `tox`) qui donnent la même
  phrase que le cas par défaut, textes vides, `[of]` absent (Showdown le donne toujours). Une passe Stryker sur ce fichier
  prend 30 min sur 10 cœurs : chaque mutant relance les combats au hasard, qui couvrent tout.
- Les PV d'une ligne portent aussi le statut (« 70/110 brn ») : une ligne de PV sans statut l'efface (`SetHp`).
- Le simulateur tire au hasard (coups critiques, précision) : un test qui attend un menu choisit des attaques sans
  dégâts (`BattlesPageTests` : Sécrétion contre Groz'Yeux). Un K.O. force un remplacement, sans menu ni ABANDONNER (échec en
  CI le 2026-11-13 : Balayage critique de Férosinge sur Chenipan niveau 4).
- Sinon, une graine fixe : `BattleHub(..., seed: [1, 2, 3, 4])` rejoue toujours le même combat (`BattleHubTests` : Charge
  critique de Bulbidou au tour 1, premier Pokémon d'Ondine K.O. 3 fois sur 40, le « tour 2 » n'arrivait jamais ;
  2026-11-15). Le site garde `BattleSetup.NewSeed`.
- La page se redessine d'elle-même (messages du simulateur) : trouver un bouton puis cliquer en deux temps échouait
  parfois (« There is no event handler with ID … », CI du 2026-11-24, `Battle_TeamsThenMenus_ThenForfeit`, clic sur un
  panneau de l'équipe). Cliquer d'un seul tenant : `cut.Click("texte")` et `cut.ClickOn("sélecteur", n)`
  (`PageTestExtensions`, dans `InvokeAsync`), jamais `cut.Find(…).ClickAsync` sur cette page.

## Essai à deux dans le navigateur
- Sacha sur `127.0.0.1:5299`, Ondine sur `localhost:5299` ; chacune a une sauvegarde de 3e génération dans la base de
  test (Vert Feuille, Rouge Feu).
- Clics par `javascript_tool` (un script ne dépasse pas 45 s : découper les attentes). « ABANDONNER » : remplacer
  `window.confirm` avant de cliquer. Le minuteur se vérifie sans rien choisir pendant ~70 s.
- Le volet du navigateur est petit (environ 608×346 px CSS) : pour voir l'écran du bas en entier, réduire `--ecran`
  (370px) puis `scrollIntoView({block: 'end'})` ; pour le mode hybride, émuler une fenêtre de 900×512, replier le menu
  du site et forcer `--ecran` à 500px (la zone doit dépasser 40rem). Changer de disposition ou d'écran ne recharge rien.
- Taille de l'écran de l'utilisateur : `resize_window` 2293×850 (le volet réduit l'image) ; le bouton « Agrandir » y est
  visible. Mesurer `--dessus` dans les deux modes par `scrollHeight` (essai d'une valeur : `style.setProperty('--dessus', …)`
  sur `.battle`, sans recharger).
- Recharger la page pendant un combat le fait perdre (le circuit fermé quitte le combat) : une retouche de CSS se
  regarde au combat suivant. Pour voir les détails, agrandir les écrans le temps d'une capture
  (`.battle` : `style.setProperty('--ecran', '520px')`) ; chaque joueur n'a que 60 secondes par choix.
- Pas de champ pour demander en ami sur « Amis » sans code : passer par `/joueurs/<pseudo>`, « Demander en ami ».

## Combats : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`/combats`, `Pages/Battles.razor` ; détails : `docs/claude/combats.md`.

- 3e génération pour l'instant (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille) : combat simple, 6 Pokémon, niveaux
  réels, sans clause ; illégaux acceptés mais signalés ; égalité = match nul. Les sauvegardes ne sont jamais modifiées.
- **Moteur** : [Pokémon Showdown](https://github.com/smogon/pokemon-showdown) (`@pkmn/sim`, dossier `showdown/`), un
  processus Node.js par combat (`showdown/combat.js`, lancé par `Services/Battle/ShowdownBattle.cs`). Le pont ne
  transmet que les choix (« p1 move 2 ») et la fin forcée, **jamais `eval`** ; la graine est tirée par le serveur. PP Plus
  réels transmis. Deoxys a la forme du jeu de sa sauvegarde. Au plus 100 combats en cours sur le site
  (`BattleHub.MaxBattles`, « Trop de combats en cours ») ; égalité forcée au tour 300 (`BattleHub.MaxTurns`).
- **Déroulé** : avec un ami, en direct ; paire de sauvegardes de même génération (`BattleService.SavePairsAsync`, amitié
  revérifiée), demande valable 10 minutes, un combat à la fois. Équipe de 6 (équipe et boîtes, sans œufs), place et
  empreinte revérifiées au départ (`BattleService.TeamAsync`). Recherche et pastilles de « Ma collection » au-dessus
  des Pokémon (sans la pastille « Œuf ») ; un Pokémon déjà dans l'équipe y reste quand un filtre le cache.
- **Combat** (`Services/Battle/BattleHub.cs`, singleton en mémoire) : chaque choix est vérifié par le serveur sur la
  dernière requête de Showdown ; 60 secondes par choix (`BattleHub.Tick`), sinon défaite ; abandon (bouton
  « ABANDONNER », confirmé), départ de la page ou onglet fermé : défaite ; simulateur arrêté par erreur ou muet depuis une minute : combat annulé.
- **Affichage** sur deux écrans, façon 4e génération, dessinés en CSS (`app.css`, « Combats » ; aucune image reprise
  d'un jeu) : terrain en haut ; en bas, Pokéballs des deux équipes, menu principal (ATTAQUE, ABANDONNER, POKéMON ; pas
  de bouton SAC : pas de sac en combat de câble), capacités, équipe. Sprites du jeu de chaque joueur
  (`Services/Battle/BattleSprites.cs`), rythme dans `BattleTiming`, traduction française du protocole
  (`Services/Battle/BattleView.cs`, `BattleNames` ; test `BattleTests.RandomBattles_EndAndAreFullyTranslated`).
- **Disposition** des écrans : empilés, côte à côte ou **hybride** (par défaut ; les comptes créés avant le 2026-11-14
  gardent « Empilés », migration `HybridBattleDefault`). Bouton **Agrandir / Réduire** juste à côté du titre du combat : écrans
  sans taille maximale, sur toute la largeur du contenu sans dépasser la hauteur de la fenêtre, ligne des sauvegardes et
  boutons de disposition cachés, menu du site gardé. Les deux sont retenus dans le compte (« Préférences »).
- **Fiche d'un Pokémon de son équipe** (`Services/Battle/BattleSheet.cs`), pendant son propre choix seulement : un clic
  sur un Pokémon du menu POKéMON ouvre son écran de sélection (CHANGER, RÉSUMÉ, CAPACITÉS), y compris pour celui qui
  est au combat et pour un K.O. (CHANGER grisé) ; résumé (types, niveau, talent décrit, objet, PV, statistiques hors
  modificateurs), capacités (type, PP) et détail d'une capacité (catégorie, puissance, précision, description). Tout
  est lu dans la dernière requête de Showdown, complétée par le pont (PP de toute l'équipe, PV maximum, types). Le
  minuteur continue de courir ; le changement de Pokémon reste vérifié par le serveur (`BattleHub.Choose`).
  Descriptions françaises, puissances et précisions : table générée `BattleDexData.cs` (`outils/combats_textes.py`).
- **Disposition des écrans** : empilés (d'origine), côte à côte ou **hybride** (le terrain en grand, l'écran du bas
  réduit à un panneau à sa droite : Pokéballs, puis menu, capacités ou équipe en colonne), au choix du joueur, par les
  boutons de la page ou dans « Préférences » ; retenue dans le compte (`SortPreferences.Battle`, `PreferencesService.SetBattleLayoutAsync`).
  Sur un écran étroit, toujours empilés.
- **Cris** : un Pokémon envoyé (début, changement, remplacement) crie, un Pokémon mis K.O. aussi, du même cri à vitesse
  normale (`Battles.CryOf`, `wwwroot/js/cris.js`, cris de `images/cris`). Bouton du son à côté du titre de la page
  (volume, son coupé ; réglage du compte, voir « Images », « Réglage du son »).
- **Recommencer** (`BattleHub.Rematch`, comme les échanges) : même ami, mêmes sauvegardes, même format ; les équipes
  se choisissent de nouveau.
- **Résultats** : table `BattleRecords` (`Services/Battle/BattleRecorder.cs`, événement `BattleHub.Finished`), sans clé
  étrangère.
