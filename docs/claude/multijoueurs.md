# Multijoueurs : pages des joueurs, amis, échanges

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Multijoueurs, échanges et GTS.

## Pages vues par un visiteur
- Collection, Parc, Inventaire, Living dex et Complétion (liste et page de chacun) ont une seconde route `/joueurs/{Pseudo}/...` :
  `Visitor` (paramètre `Pseudo`), compte trouvé par `PlayerService.FindAsync(pseudo, page)` à la place du sien.
- Blazor garde le même composant d'une adresse à l'autre (`/joueurs/sacha/collection` → `/collection`) : `MainLayout`
  met `@key` = pseudo de l'adresse (`Routes.PageOwnerOf`) pour recréer la page quand le joueur change. Les pages peuvent
  donc lire le compte dans `OnInitializedAsync`. Testé par `RoutesTests` (routeur et menu rendus par bUnit).
- En visiteur :
  - tout le contenu dans le `else` d'un `@if (Visitor && player is null)` ;
  - boutons d'action masqués **et** méthodes d'action qui sortent tout de suite (`if (Visitor) return;`) ;
  - ni journal, ni noms de fichiers (`LabelAndFile` → `Label`, `PublicSaveLabel` des living dex), ni ID de dresseur
    (`PokemonCard.HideTrainerId`), ni téléchargement.
- Nouvelle action ou nouvelle donnée sur ces pages : décider ce qu'en voit un visiteur.
- Le premier rendu d'un visiteur a lieu avant que le joueur soit trouvé : ce qui touche aux éléments de la page dans
  `OnAfterRenderAsync` (parc, grille de l'inventaire) attend que le contenu soit affiché (`engineStarted`, `contentStarted`).

## Visibilité
- Trois valeurs (`ProfileAudience` : tout le monde, amis seulement, personne). `PlayerService.FindAsync` prend le compte
  qui regarde : un ami (ou le joueur lui-même) voit les pages d'un profil « Amis seulement » ; « Personne » reste
  introuvable, même des amis.
- Profil caché, page non visible, compte sans pseudo : même réponse (`PlayerHidden`), administrateurs compris.
- Une page de visiteur déjà ouverte revérifie la visibilité avant chaque lecture (`StillVisibleAsync` dans
  `Collection.razor` et `Park.razor` : liste, défilement, fiche, changement de parc, décor) ; les autres pages de
  visiteur la revérifient dans `OnParametersSetAsync`, et l'inventaire ne relit rien après son chargement.
- Pages visibles : `PublicPages` (drapeaux) et `PlayerService.Pages` (onglets du profil, ordre). Une nouvelle page : son
  drapeau dans `All`, sa case dans `Visibility.razor`, une migration SQL pour les comptes existants (`StatisticsVisibility`,
  cochée pour tous ; le modèle ne change pas), son étape dans `Breadcrumbs.Player`.

## Amis
- `FriendService` ; amitiés en double (une ligne par compte).
- Une action qui change les demandes passe par `FriendService.Notify` (le menu relit son compteur).

## Échanges
- `TradeService` : mécanique, testée sans navigateur. `TradeHub` : déroulé en direct, singleton ; tout changement passe
  par ses méthodes sous verrou, les pages s'abonnent à `TradeSession.Changed`.
- La page du second à valider écrit les deux sauvegardes.
- Validation liée à l'offre affichée : `TradeHub.Confirm(…, seenWants, seenGives)` ignore la validation si l'autre a
  changé de choix pendant le clic (les candidats sont des `record` : égalité de valeur).
- Empreinte d'un candidat : `TradeService.FingerprintOf` (identité `PokemonFingerprint` + SHA-256 des données stockées,
  `BankService.StoredData`). L'identité seule (PID et ID de dresseur) laissait passer un autre Pokémon mis à la même
  place par une mise à jour de la sauvegarde pendant l'échange.
- Un œuf a l'image de l'œuf (`TradeCandidate.SpriteUrl` = `PokemonSprites.EggUrl`, comme partout : voir `collection.md`,
  « Œufs ») : celle de son espèce, chromatique ou non, révélait ce qu'il contient. L'animation d'échange garde son œuf
  dessiné en CSS (`.trade-show-egg`).
- Amitié revérifiée à l'envoi de la demande (`Propose` relit la paire par `SavePairsAsync`, comme `Rematch`) ; de même
  pour les combats ; les échecs relisent la liste d'amis (`Invite`). Une page ouverte avant un retrait d'ami gardait sa liste.
- Pages de jeu en direct (échanges, combats, échecs, cache-cache) : la page quitte la partie en étant jetée (`Dispose`),
  seulement si elle a été rendue chez le navigateur (`interactive`, posé par `OnAfterRender`, jamais appelé au
  pré-rendu). Sinon un simple lien vers la page (pré-rendu, puis page jetée) faisait abandonner. Testé par une vraie
  requête (`SiteTests.OpeningALiveGamePage_ByALink_DoesNotLeaveTheGame`) : bUnit exige `SetRendererInfo` avant toute
  lecture des services, incompatible avec `HideSeekPageTests` qui remplace un service après `PageTestContext`.
- Confirmation de départ (`NavigationLock`) : se teste en remplaçant `window.confirm` dans la page.
- Compatibilité : `TradeFamily` (contexte PKHeX + Time Capsule + région Game Boy), la même pour l'échange entre amis et
  l'échange interne. `SAV1.Japanese`, `SAV2.Japanese` / `Korean`. Conversion PK1 ↔ PK2 par `EntityConverter` ;
  `IsCompatiblePKM` ne suffit pas vers Rouge / Bleu : `ConvertFor` vérifie aussi `MaxSpeciesID`, `MaxMoveID` et refuse
  les œufs. Entre jeux du même format, une attaque absente de l'autre jeu est **oubliée** au lieu de refuser le Pokémon
  (`GenerationTransfer.WithoutAbsentMoves`, choix de l'utilisateur, 2026-12-08 : Lame Pangéenne d'un Groudon de Rubis
  Oméga vers Y). Time Capsule 1G → 2G : mêmes règles que la page
  « Transfert » depuis le 2026-12-11 (`GenerationTransfer.Complete` : attaques gardées ; aucun objet créé depuis le 2026-12-19).
  Time Capsule 2G → 1G : mêmes règles que « Transfert » depuis le 2026-12-18 (choix de l'utilisateur, « la même règle
  partout ») : attaques de la 2G oubliées (plus de refus ; PKHeX les retirait déjà en silence), un Pokémon qui tient un
  objet montré grisé, « Retire d'abord son objet (Restes) : la 1re génération n'en tient pas. »
  (`TradeService.HeldItemProblem`, un échange ne pouvant pas le rendre au sac ; la GTS le refuse par `GiveProblem`).
  Souvenir de la 2G (`Gen2Memories`, voir `collection.md`) : écrit dans `WriteAsync` (et à l'échange direct de la GTS),
  rendu par `ConvertFor(pk, to, memory)` au retour en 2G. Test : `InternalTradeServiceTests.RealSaves_TimeCapsule_ToRed_…`. Un Pokémon de 5e génération n'a pas de dresseur actuel (`HandlingTrainerName` vide).
- Mécanique commune : `PrepareAsync` (relecture, empreintes, œufs, conversion, évolution sur des copies) puis
  `WriteAsync` (transaction, copies, trace anti-copie ; ligne `TradeRecords` pour les amis seulement).
- Tests (`TradeServiceTests`, `InternalTradeServiceTests` ; test de mutation du 2026-11-29 : 70,4 % → 89,3 %, détail
  dans `docs/qualite-tests.md`) :
  - chaque refus comparé en entier (`TradeOutcome.Failed("…", retry: …)`), sauvegardes relues ensuite : rien n'a bougé ;
  - valeurs du navigateur trafiquées : case vide donnée avec l'empreinte de ce vide (des **deux** côtés : un seul côté
    testé laissait passer l'échange d'une case vide contre un Pokémon), case hors de la sauvegarde, sauvegarde d'un
    autre compte de chaque côté (pour que `&&` → `||` trouve une autre sauvegarde du joueur, il lui en faut deux),
    œuf annoncé comme n'en étant pas un, paire incompatible ;
  - copies de sécurité relues (avant : le Pokémon qui part ; après : celui reçu) ; conflit de concurrence par
    `InventoryServiceTests.BumpSaveVersionBeforeWrite` (`TestDatabase.Trades(intercepteur)`) ;
  - Time Capsule : vraie sauvegarde Argent complétée d'un Mew (dernière espèce de Rouge, borne de `MaxSpeciesID`) ; une
    sauvegarde de 1re ou 2e génération créée vide n'est pas relue (`pkhex.md`) ;
  - `ConvertFor` et `Get` sont `internal` sans `InternalsVisibleTo` : tests par les méthodes publiques.

## Échanges publics (demandés le 2026-12-17)
- Demande : comme une partie publique des mini-jeux, ouvrir un échange à tous ; celui qui rejoint doit avoir une
  sauvegarde compatible avec celle de l'hôte. Choix de l'utilisateur : liste réduite aux échanges **compatibles** avec
  une de ses sauvegardes (il choisit laquelle en demandant) ; **l'hôte accepte** une demande parmi celles reçues (file ;
  les autres tombent : « … a choisi un autre joueur. ») ; **pas d'expiration**, ouvert tant que la page de l'hôte l'est ;
  **« Recommencer » pour tous**, même sans être amis ; profil « Personne » admis, sous son pseudo (sans lien) ; **message
  libre** de 80 caractères (`TradeHub.PublicMessageLength`), sans modération (seul recours : la suspension) ; deux blocs en
  bas de la page, « Ouvrir un échange public » puis « Échanges publics ».
- `TradeStage.Open` : session publique qui attend ; `Second` vaut `TradeHub.NoOne` (identifiant vide : `Cancel` refuse
  un identifiant vide, sinon `Involves("")` laissait n'importe qui la fermer) jusqu'à `AcceptJoin`, qui y met le joueur
  accepté et passe à `Choosing`. `ExpireRequests` ne touche que `Requested`. `IsPublic` (gardé par `Rematch`) : la
  page relit la paire par `TradeService.PublicPairAsync` (sauvegardes aux comptes, compatibles, sans amitié) au lieu de
  `SavePairsAsync`. `PublicFamily` : `TradeFamily` de la sauvegarde de l'hôte, lue sur le serveur à l'ouverture.
- Demandes : `TradeJoinRequest` (statut `Pending` / `Accepted` / `Refused`, `Notice`), liste `joins` du hub. `Busy`
  compte une demande en attente et un échange public ouvert : un seul échange (ou demande) à la fois. La page de celui
  qui demande suit `Session.Changed` (`Follow`, `OnJoinChanged`) : acceptée, elle entre dans l'échange ; refusée, elle
  affiche `Notice`. `RefuseJoin`, `WithdrawJoin` (bouton, page jetée si `interactive`), `Cancel` d'une session `Open`
  (« … a fermé son échange public. ») ; `PublicTradesChanged` (ouverture, acceptation, fermeture) fait relire la liste.
- Valeurs du navigateur : la sauvegarde choisie (ouverture, demande) est relue par `PublicSavesAsync` (au compte, ni
  monde Minecraft, ni illisible) et le hub revérifie la compatibilité (`RequestJoin` avec la famille lue sur le serveur).
  L'identifiant choisi est gardé **avant** la relecture (`LoadMySaves` remet la première sauvegarde quand la choisie
  n'existe plus : sinon on ouvrait en silence avec une autre).
- Compte suspendu : sa page est rechargée (`PseudoGuard`), donc jetée : son échange public se ferme, sa demande tombe.
- « Fermer l'échange public » reste sur la page (« Ton échange public est fermé. ») ; « Annuler l'échange » d'un échange
  commencé ramène toujours à l'accueil. Quitter la page avec un échange ouvert demande confirmation (`NavigationLock`).
- Tests : `TradeHubTests` (`PublicTrade_…` : liste, file, acceptation, refus, retrait, fermeture, sans expiration,
  message, « Recommencer » public), `TradeServiceTests` (`PublicSaves_…`, `PublicPair_…`), `TradesPageTests`
  (`PublicTrade_…` : trois joueurs sans amitié, échange fait puis recommencé, liste en direct, valeurs trafiquées).

## Recommencer (échange entre amis, combat, échecs ; demandé le 2026-11-22)
- But de l'utilisateur : ne pas renvoyer une demande pour refaire la même chose avec le même joueur. Choix de
  l'utilisateur : la proposition s'affiche **sur l'écran de fin de l'autre** (Accepter / Refuser, sans passer par la
  liste ; s'il a quitté la page, c'est une demande ordinaire : pastille du menu, « Demandes reçues », 10 minutes) ;
  bouton seulement après une activité **acceptée** (finie, abandonnée ou annulée en cours de route), jamais après une
  demande refusée ou expirée ; **tout est à rechoisir** (Pokémon de l'échange, équipes) ; échecs : **couleurs
  inversées**, invité sans compte compris.
- Hubs : `Rematch(précédente, …)` crée une demande ordinaire marquée `RematchOf` (id de la précédente) ; `Accepted`
  (posé par `Accept`, et `JoinWithCode` / `JoinPublic` aux échecs) dit si l'on peut recommencer ; `RematchOffer(précédente, joueur)` trouve
  la proposition reçue (affichée sur l'écran de fin, relue à chaque `RequestsChanged`). Si l'autre a déjà proposé,
  `Rematch` **accepte** sa demande (message vide) : deux clics croisés ne font pas deux demandes.
- Échange et combat : la page relit la paire par `SavePairsAsync` (amitié, sauvegardes encore là ; libellés à jour) avant
  `Rematch`, qui revérifie que les deux joueurs sont ceux de la précédente. Celui qui propose devient `First`.
- Pages : `Reset()` (comme « Nouvel échange » / « Nouveau combat », sans effacer le message) avant de rejoindre la
  nouvelle session ; sinon l'étape affichée (`shownStage`) ou les Pokémon de l'équipe (`candidates`, `team`) restaient
  ceux de l'activité finie. Bouton grisé pendant les animations (`Playing`, `animating`).
- Textes des listes : « te propose de recommencer votre échange / combat », « t'invite à recommencer votre partie ».

## Animation d'échange (`Shared/TradeAnimation.razor`, `wwwroot/js/echange.js`, `Services/TradeShow.cs`)
- Choix de l'utilisateur (2026-11-15) : à chaque échange (entre amis, interne, GTS), façon 4e génération ; entre amis,
  chacun voit ce qu'il reçoit (pas l'évolution du Pokémon donné) ; échange interne : les deux évolutions (reçu, puis
  envoyé) ; GTS : celui qui accepte tout de suite, le déposant à la récupération ; boutons « Passer » et du son.
- Musiques : `wwwroot/images/sons/echange.mp3`, `evolution.mp3`, `felicitations.mp3` (dossier des images, ignoré et
  monté depuis le serveur, **jamais dans Git**), envoyées par `deploy\sons-serveur.cmd`. **Aucune pour l'instant** : les
  pistes « Trade », « Evolution » et « Congratulations! » de HeartGold / SoulSilver (fournies le 2026-11-15) ont été
  retirées le 2026-12-15, avant la bêta (musique protégée, diffusée à tous : `/images` est servi sans connexion). Seules
  des musiques libres (CC0, CC BY…, citées dans les « Crédits » du README) peuvent revenir. Choix : sans fichier, rien
  (pas de jingle de remplacement) ; l'animation est donc muette, sans bouton du son.
- Bouton du son : `Shared/SoundControl.razor`, le réglage de tout le site (volume, son coupé, gardé dans le compte ;
  `images.md`, « Réglage du son ») ; les musiques prennent `volume()` de `son.js` et suivent le curseur (sauf pendant un
  fondu). L'ancien son coupé de l'animation (`localStorage` `echange-son`) est repris par `son.js`.
- `Services/TradeSounds` (`Load(webRoot)` dans `Program.cs`) regarde la présence à chaque animation : le composant ne met
  `data-musique-echange` / `-evolution` / `-felicitations` (les deux dernières seulement s'il y a une évolution) que pour un
  fichier présent, sans quoi aucune requête ; sans aucune musique, pas de bouton du son. `TradeAnimationTests` passe par
  `TradeSounds.Load` sur un dossier temporaire (état statique : ne pas s'y fier dans d'autres tests).
- echange.js (`Music`) : échange en boucle dès l'envoi ; à chaque évolution, fondu de l'échange (0,5 s) et évolution depuis
  le début ; à la nouvelle forme, l'évolution s'arrête (0,2 s) et la fanfare (5 s) joue ; le message « Félicitations ! »
  reste jusqu'à la fin de la fanfare (au plus 8 s). Sans évolution : fondu de 1,5 s après l'arrivée. `close()` à « Passer »
  et à la fermeture. Un `play()` refusé par le navigateur (pas de clic sur la page) ne bloque pas l'animation.
- `TradeShow(Partner, Sent, Received)` : `TradeShowPokemon` avec nom, image **avant** l'évolution et, s'il évolue, espèce
  et image après. L'image d'avant se prend avant `EvolveByTrade` (`PrepareAsync` des deux services). Œuf : pas d'image
  (`SpriteUrl` null, dessiné en CSS), elle révélerait l'espèce.
- Où il arrive : `TradeOutcome.FirstShow` / `SecondShow` (pseudos relus en base : `HasPseudo`, sinon « ton ami » ;
  interne : « « nom de la seconde sauvegarde » »), `GtsResult.Show` (`AcceptAsync`, `RetrieveAsync`). Le déposant de la
  GTS : JSON dans `GtsPokemon.TradeShow`, écrit à l'échange (null pour une offre expirée, annulée, ou reçue avant la
  migration `GtsTradeShow` : pas d'animation).
- Les pages : `show` (interne, GTS) ; entre amis, condition sur `TradeStage.Done` et `closedShow` (id de la session) pour ne
  pas la rejouer à chaque rendu. Composant hors du `Block` : `position: fixed`.
- Les textes sont dans le composant (`Lines`, clés `envoi`, `arrivee`, `evolution-<i>-debut` / `-fin`, éléments
  `data-ligne` cachés) ; echange.js les lit et ne fait que le minutage (Web Animations, `AbortController` pour « Passer »).
  Acteurs centrés par la propriété CSS `translate` : echange.js anime `transform` sans les décentrer.
- **Le fond ne bouge jamais** (demandé par l'utilisateur le 2026-11-15 : anneaux qui grossissaient pendant le voyage et
  étincelles qui montaient pendant l'évolution retirés). Seul l'assombrissement de l'évolution reste, en fondu.
- Navigateur intégré masqué : ses animations tournent ~3 fois trop lentement (500 ms en 1,7 s) ; ne pas en conclure un
  retard du code. Son clic réel peut échouer (« page did not finish rendering ») : cliquer par script ; les musiques ont
  quand même joué. Pour voir ce qui joue : envelopper `HTMLMediaElement.prototype.play` / `pause` dans la page (journal).
- Essai dans le navigateur : `noir.sav` + `noire-2.sav` (Carabing de Noir ↔ Escargaume de Noire 2 : deux évolutions ;
  Géolithe de Noir contre n'importe quoi : une).

## Recherche des Pokémon à choisir (échanges, équipe de combat)
- `Shared/PokemonPickerSearch.razor` (champ et `CollectionFilterChips`), sur les trois pages ; état dans la page
  (`InternalTrade.PickerFilter`, un par étape), rien dans l'adresse.
- `TradeCandidate.Traits` / `BattleCandidate.Traits` (`PokemonFilterTraits.Of`, calculé comme `PokemonTraits.Fill`) :
  valeurs simples, car les pages retrouvent le Pokémon choisi **par égalité des records** (`sent = sendable.FirstOrDefault(c
  => c == sent)`) : n'y mettre ni `BankPokemon` ni tableau.
- `PokemonSearch.Filter` applique `PokemonCriteria.Apply` (le code de la base) sur des `BankPokemon` faits en mémoire
  (`ToRow`) : une règle de filtre ajoutée à `PokemonCriteria` vaut ici aussi, si `PokemonFilterTraits` porte la valeur.
- Un œuf a `SpeciesName` vide dans ses caractéristiques : la recherche ne révèle pas son espèce.
- Combat : `NoEggs` retire la pastille « Œuf ».

## Grille des Pokémon à choisir : « Condenser » et fiche (échanges, GTS ; demandé le 2026-12-18)
- `Shared/PokemonPickerGrid.razor` (générique : `TradeCandidate` des échanges entre amis, publics et interne,
  `GtsCandidate` de la GTS « Choisis le Pokémon que tu donnes ») et sa barre `Shared/PokemonPickerBar.razor`, qui
  partagent un `Shared/PickerView.cs` (recherche, pastilles, origine, tri, colonnes ; gardé par la
  page, un par grille, rien dans l'adresse). La page donne toute la liste ; la grille filtre (origine,
  `PokemonSearch.Filter`) et trie. Chaque page donne `Traits` et `Describe` (→
  `Shared/PickerPokemon.cs` : image, nom, niveau, ligne de détail, place, raison du refus, pictogramme ;
  `PickerPokemon.Of` pour un `TradeCandidate`). Pas l'équipe de combat (choix de l'utilisateur : les échanges et la GTS).
- **La même barre dans les deux affichages** (demandé le 2026-12-19), celle de « Ma collection »
  (`.collection-toolbar.picker-toolbar` : recherche, origine, tri et sens, « Condenser » à la place de « Mode compact »,
  pastilles) ; seul le curseur « Colonnes » n'est là que condensé. `PokemonPickerSearch` ne sert plus qu'aux Combats.
- Deux affichages, même tri : grandes cases (`.trade-candidate`) ; ou, **condensé**, **les petites cases de « Ma
  collection »** (demandé le 2026-12-18 : « les mêmes filtres et options ») : sa grille (`.collection.picker-collection` > `.collection-row`, `PokemonSlot`, mêmes
  couleurs dans les thèmes) ; nom et place dans la bulle (`PickerPokemon.Tooltip`), un Pokémon impossible grisé.
- **Pas de mode compact** (choix de l'utilisateur, 2026-12-18 : « le bouton Condenser doit remplacer le bouton
  compact ») : l'interrupteur « Condenser » prend sa place et son allure (`.collection-compact`, `#picker-condense`) ;
  ni dossiers ni tri « Quantité » dans les échanges et à la GTS.
- **Même ordre que la collection** : `Services/PickerArrangement.cs` fait des lignes de collection en mémoire
  (`PokemonFilterTraits.ToRow`, avec `SortName` et `Form`) et leur applique `BankService.Sorted` (le tri de la base,
  `internal`). « Arrivée » : `PickerArrival` (date,
  place, identifiant) ; échanges : une seule sauvegarde, donc la place dans la liste (équipe, puis boîtes), comme la
  collection range une sauvegarde stockée ; GTS : date, place et id de la ligne (`GtsCandidate.Arrival`). Vérifié contre
  la base par `PickerArrangementTests` (mêmes ordres que `GetRangeAsync`). La recherche
  ignore les accents (en base : `LIKE`), comme avant.
- Choix de l'utilisateur : tout sauf « Origine » dans les échanges (une seule sauvegarde) ; à la GTS, « Origine » comme
  la collection (« Stockage interne », groupes, sauvegardes : `GtsCandidate.StoredSaveId` / `StorageGroupId`, valeurs
  `PickerView.BankOrigin`, `StorageGroupService.KeyOf`, id ; une valeur inconnue vaut « Tout ») et 💾 sur les Pokémon
  d'une sauvegarde. Tri de départ : celui du compte pour « Ma collection » ; colonnes selon la fenêtre
  (`watchScreenSize`, comme la collection). Les Pokémon que la sauvegarde ne peut pas recevoir restent absents.
- Interrupteur « Condenser » (`Shared/CondenseButton.razor`, aide derrière son « ? ») : après le tri. Réglage **du compte**
  (`SortPreferences.TradeCondensed`, JSON `echangesCondenses`, `PreferencesService.SetTradeCondensedAsync`), aussi dans
  « Préférences » (bloc « Échanges », case « Affichage condensé ») ; la page le lit à son ouverture (GTS : à
  « Échanger »).
- Un clic choisit, un **double clic ouvre la fiche** (`PokemonCard`, fenêtre de « Ma collection »), dans les deux
  affichages. Un Pokémon qu'on ne peut pas choisir (raison, action en cours, échange déjà validé) a `aria-disabled` et
  non `disabled` : un bouton `disabled` ne reçoit pas le double clic ; la grille ignore alors le clic.
- Fiche relue sur le serveur à chaque double clic : `TradeService.CardAsync` (même règle que `CandidatesAsync` :
  sauvegardes aux comptes, compatibles ; empreinte comparée, sinon « Ce Pokémon a changé depuis l'affichage de la
  liste ») ; GTS : `BankService.GetAsync` du joueur. Pokémon d'un autre joueur (échange entre amis ou public) : fiche
  sans l'ID du dresseur (`HideTrainerId`, comme sa collection) ; échange interne et GTS : ses propres Pokémon, fiche
  complète.
- Le double clic envoie aussi deux clics : `Trades.Choose` n'envoie pas au hub le Pokémon déjà choisi
  (`TradeHub.Choose` remet les validations à zéro : sinon revoir sa fiche annulait la validation de l'autre).
- Tests : `PickerArrangementTests` (tri et dossiers comparés à la base), `TradesPageTests` (`Grid_Condensed_…`,
  `DoubleClick_OnTheChosenPokemon_…`, `AfterValidating_…`, `Grid_CondensedFromTheStart_…`), `InternalTradePageTests`
  (`Condensed_HasTheCollectionBar_…`, `LargeCells_HaveTheSameBarAndSort_…`, `DoubleClick_…`, œuf grisé), `GtsPageTests` (origine), `TradeServiceTests.Card_…`,
  `SortPreferencesTests`, `SiteTests` (Préférences).

## Échange interne (`Pages/InternalTrade.razor`)
- Étapes : `Step` (Saves, Send, Receive, Confirm, Done). Seule la paire est dans l'adresse (`?de=&vers=`, traitée dans
  `OnParametersSetAsync`, une fois par paire : `shownPair`) ; les Pokémon choisis restent en mémoire. « Retour » de
  l'étape 2 navigue vers `echange-interne` sans paire : les listes gardent `firstId` / `secondId`.
- Choix revérifiés : liste du serveur pour les `<select>` (`Partners`), puis le service (`ReadPairAsync`, `PrepareAsync`
  avec le compte pour les deux côtés). La confirmation appelle `InternalPreviewAsync` (rien d'écrit) pour annoncer les
  évolutions et détecter un changement avant « Échanger ».
- Échec avec `Retry` : retour à l'étape 2, Pokémon relus ; sinon retour à l'étape 1, sauvegardes relues.
- Pas de visiteur, pas de `NavigationLock` (rien en cours chez un autre joueur).
- Étapes 2 et 3 : repère, titre, boutons, Pokémon choisi, recherche et pastilles dans `.internal-trade-sticky` (collé sous la barre
  du haut, 3,5 rem, à partir de 641 px de large et 600 px de haut, comme la barre de « Ma collection ») ; la grille est
  dans un second bloc. L'espace sous le bloc collé est un `padding` du bandeau (fond de la page), pas une marge du bloc :
  sinon la grille se voit entre les deux.

## GTS (`Services/GtsService.cs`, `Pages/Gts.razor`)
- Choix de l'utilisateur (2026-11-15) : boîte de réception (rien n'est écrit dans une sauvegarde sans son joueur : le
  Pokémon reçu, expiré, annulé ou d'une sauvegarde supprimée attend qu'il le récupère), dépôt depuis toute « Ma
  collection », offre retirée et Pokémon rendu quand sa sauvegarde est supprimée, 5 offres par compte.
- Une seule table `GtsPokemon` : `Status` `Offered` = offre, sinon case de la boîte de réception (au moment de l'échange,
  la ligne de l'offre reçoit les octets du Pokémon donné). Elle compte dans `CollectionCapacity` et dans
  `PokemonFingerprint.FindAsync` (étiquette `GtsLabel`) : sinon une vieille copie de la sauvegarde ferait revenir le
  Pokémon pendant qu'il est sur la GTS.
- Un Pokémon d'une sauvegarde se retrouve par `BankPokemon.Position` (ordre de `StoredSaveService.ReadAllPokemon` :
  équipe, boîtes, puis le reste) : `GtsService.SlotAt` ; l'empreinte confirme. Le reste (pension, Boîte Combat...) et les
  cases verrouillées ne partent pas. Dans la grille, les grisés se devinent d'après `BankListItem.Location` (`PickProblem`) ;
  le service revérifie.
- Famille de l'offre (`FamilyContext`, `FamilyRegion`) : celle de la sauvegarde, ou `TradeFamily.Of(PKM)` au stockage
  interne (région des cartouches Game Boy lue dans le Pokémon). Celui qui accepte depuis le stockage interne garde les
  deux formats tels quels.
- Demandes (2026-12-17, choix de l'utilisateur) : une à `GtsService.MaxWishes` (3) par offre, table `GtsWish` (cascade
  avec l'offre), toutes **équivalentes** (pas d'ordre de préférence : `Matches` sur l'une d'elles suffit), chacune avec
  ses critères. La même espèce deux fois est permise si les critères diffèrent ; deux demandes identiques sont refusées
  (`CheckWishes` : égalité du record `GtsWanted`). Toute requête qui lit une offre charge ses demandes (`Include`, ou
  projection `g.Wishes` recopiée dans `Offer.Wishes`) ; ordre d'affichage = ordre de saisie (`Id`). `OwnedAsync` et
  `CandidatesAsync` cherchent les espèces de toutes les demandes. Migration `GtsWishes` (écrite à la main) : les anciennes
  colonnes `Wanted…` de `GtsPokemon` deviennent la première demande ; le retour ne garde que la première.
  Texte : `Describe(IReadOnlyList<GtsWanted>)`, « « A », « B » ou « C » » dès deux demandes (leurs critères ont des
  virgules). Page : `wishForms` (liste de `WantedForm`), `@key` sur chaque bloc pour que « × Retirer » ne décale pas les
  champs ; une seule `datalist` partagée (`SpeciesList`) ; message « Demande 2 : … » quand il y en a plusieurs.
- Échange : les demandes sont revérifiées sur le Pokémon lu (niveau, sexe, chromatique, **légalité recalculée** : la colonne
  `IsLegal` n'est qu'un affichage). L'offre est prise par `ExecuteUpdateAsync` conditionnel (`Status == Offered`, pas
  expirée) dans la transaction : un second joueur reçoit « n'est plus disponible ». Le Pokémon donné évolue par échange
  avant d'aller dans la boîte du déposant.
- Onglets de la page (`searchTab`, `ShowTab`, fragments `Tabs`, `MineTab`, `SearchTab`) : la recherche n'est faite qu'à
  l'ouverture de son onglet, et refaite à chaque fois avec les critères gardés (les offres, et « Tu as ce Pokémon », ont pu
  changer). Un test qui cherche une offre clique d'abord « Rechercher une offre ».
- Expiration : `GtsExpiry` (`BackgroundService`, toutes les heures) et `ExpireAsync` à l'ouverture de la page ; la
  recherche ignore déjà une offre dont `ExpiresAt` est passé.
- Pastille du menu : `SiteMenuBase.gtsInbox`, relue à chaque navigation et sur `GtsEvents.InboxChanged` (échange accepté
  par un autre joueur, expiration, annulation, récupération). La page GTS s'y abonne aussi (boîte et offres relues).
- Suppression d'une sauvegarde : `GtsService.EndOffersOfSaveAsync` dans la transaction de `StoredSaveService.RemoveAsync`
  (avant la suppression : la clé étrangère `StoredSaveId` est en `SetNull`). « Mes sauvegardes » annonce les offres retirées.
- Taille des images (agrandies le 2026-12-19, trop petites avant) : 64 px pour le Pokémon déposé comme pour les
  demandes (`.gts-pokemon-sprite`, même taille : choix de l'utilisateur), 128 px dans la grille « Choisis le Pokémon que tu
  donnes » (`.gts-candidates`) : 1 fois et 2 fois l'image de 96 px à 150 %, donc des pixels nets. Les échanges gardent 56 px (`.trade-pokemon-sprite`).
- Tests : `GtsServiceTests` (service ; plusieurs demandes : `Deposit_UpToThreeWishes_NeverTwiceTheSame`,
  `Accept_APokemonForAnyOfTheWishes`), `GtsPageTests` (page, deux joueurs avec `RenderAs`, boîte mise à jour en direct ;
  `Tabs_SeparateMyOffersFromTheOthers_AndCountTheInbox`, `Accept_Abandoned_ComesBackToTheSearch`,
  `Deposit_SeveralWishes_AddedRemoved_AndShownWithOr`), `MigrationsTests.GtsWishes_TheWantedPokemonBecomesTheFirstWish`.
  Les Pokémon de test doivent avoir réellement le niveau demandé (pas seulement la colonne `Level`) : la légalité et le
  niveau sont relus dans les octets.
- Test de mutation du 2026-11-28 (Stryker, `GtsService.cs`, tests `Gts`, `StoredWorld`, `Cobblemon`) : 61,7 % puis
  82,0 % (suivi : `docs/qualite-tests.md`). Règles tirées des trous bouchés :
  - chaque requête filtrée par compte se vérifie avec **un autre joueur qui a des lignes du même genre** (offre d'une
    sauvegarde, boîte de réception, Pokémon au stockage interne, sauvegarde stockée) : un `&&` changé en `||` lui
    prenait son Pokémon, lui écrivait dans sa sauvegarde ou comptait ses Pokémon comme « à toi » sans qu'aucun test
    échoue ;
  - une offre annulée se vérifie aussi par `CandidatesAsync` et `PreviewAsync` : `AcceptAsync` revérifie l'offre en la
    prenant (`ExecuteUpdateAsync` conditionnel), ce qui cachait un `OnlineOfferAsync` qui en renvoyait une autre ;
  - un refus : `Assert.Equal(new GtsResult(false, "…"), …)`, `Ok` compris ;
  - notifications (`GtsEvents`) : vider la liste avant l'opération et vérifier qui est prévenu, pas seulement
    `Contains` ;
  - copies de sécurité « avant » / « après » relues (`Backup` des tests) ; famille Game Boy des Pokémon japonais du
    stockage interne lue dans leurs octets (`PK1(true)`, `PK2(true)`) ; première boîte pleine (boîte 2, puis départ
    de la boîte 2).
  - Non couverts restants : conflits de concurrence (deux onglets) et boîtes toutes pleines ; à faire avec un
    intercepteur comme pour l'inventaire (`inventaire.md`, « Tester ») si besoin.

## Valeurs trafiquées (Blazor Server)
- La valeur d'un événement (`<select>`, champ, `[JSInvokable]`) vient du navigateur. Un service appelé avec l'identifiant
  d'un autre compte revérifie la relation lui-même (amitié : `FriendService.RelationAsync`, visibilité :
  `PlayerService.FindAsync`), sans se fier à la liste affichée.
- Test d'un `<select>` : changer la `value` d'une option dans la page, puis déclencher `change`.
- Test d'un argument de `[JSInvokable]` (parc : `OnPokemonClicked`) : remplacer `WebSocket.prototype.send` en gardant
  l'original dans une variable, réécrire l'argument dans le message (« [137] » → « [136] », même longueur), puis
  **remettre l'original** (le supprimer casse la page). Le Pokémon du parc se clique en cherchant ses pixels dans le
  canvas (`getImageData`).

## Joueurs bloqués (2026-12-20)
- `PlayerBlock` (clé `BlockerId` + `BlockedId`, dans le sens de celui qui bloque ; cascade avec les comptes ; migration
  `PlayerBlocks`). Les deux peuvent se bloquer : débloquer d'un côté laisse l'autre blocage.
- Lu de deux façons : en base par les services (`BlockService.NotBlocked(db, userId)` sur les comptes,
  `OwnerNotBlocked` sur les offres de la GTS, `BetweenAsync`) ; en mémoire par les hubs, qui ne lisent pas la base
  (`PlayerBlocks`, singleton relu au démarrage, paramètre facultatif de `TradeHub`, `ChessHub` et `HideSeekHub` ;
  `Changed` fait relire les listes publiques des pages ouvertes). Les combats n'en ont pas besoin : entre amis seulement,
  amitié revérifiée par `BattleService.SavePairsAsync`.
- Au blocage, `LiveActivity.EndBetween` : celui qui bloque quitte ce qu'ils ont en cours, comme s'il fermait la page, avec
  les messages habituels. Un combat ou une partie d'échecs commencés sont donc **perdus pour lui** (bloquer n'évite pas une
  défaite) ; hôte d'un cache-cache où l'autre est joueur ou invité, il ferme la salle.
- Le refus d'un hub (échange, échecs, cache-cache) reprend **mot pour mot** le message d'un joueur occupé : un message à part
  dirait au joueur qu'il est bloqué.
- Limite : sans compte (code des mini-jeux), un joueur bloqué n'est pas reconnu.
- « Données personnelles » : les joueurs bloqués par le compte, jamais ceux qui l'ont bloqué.
- Tests : `PlayerBlockTests`.

## Essai à deux dans le navigateur
Cookies partagés entre onglets : un joueur sur `localhost:5299`, l'autre sur `127.0.0.1:5299` (un cookie est propre au
nom d'hôte).

## Multijoueurs : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Détails et pièges (même composant pour deux adresses, valeurs trafiquées) : `docs/claude/multijoueurs.md`.

- **Rechercher un joueur** (`/joueurs`, `Pages/PlayerSearch.razor`) : 2 caractères du pseudo au moins, casse et accents
  ignorés, parmi les profils trouvables. Profil : `/joueurs/{pseudo}` (`Pages/PlayerProfilePage.razor`,
  `Shared/PlayerHeader.razor`). Collection, Parc, Inventaire, Living dex, Complétion et Statistiques ont une seconde adresse
  (`/joueurs/{pseudo}/collection`...) en **lecture seule** : aucun bouton qui modifie, copie ou télécharge (et les actions
  refusent un visiteur), ni journal, ni noms de fichiers, ni ID de dresseur (`PokemonCard.HideTrainerId`). Chaque onglet
  suit aussi le menu du même nom (« Gestion des droits », `SiteMenuPage.PlayerTab` : « Collection » suit « Ma collection »,
  « Inventaire » suit « Banque d'objets ») et toutes ces pages suivent « Rechercher un joueur » (`docs/claude/comptes.md`).
- **Visibilité** (colonnes `Audience` et `PublicPages`) : Tout le monde (défaut), Amis seulement (trouvable, pages pour
  les amis), Personne (introuvable, rien de visible, même des amis ; ami par code seulement). Un profil introuvable ou une
  page non visible répond comme un joueur inexistant, administrateurs compris (`Services/PlayerService.cs`). Revérifiée
  avant chaque lecture d'une page déjà ouverte (collection, parc, fiche d'un living dex) : cacher sa page ou retirer un ami coupe aussitôt.
- **Amis** (`/amis`, `Pages/Friends.razor`, `Services/FriendService.cs`) : code ami `ABCD-EFGH` permanent et
  régénérable (`FriendCode`), demandes reçues et envoyées, compteur rouge dans le menu. Deux demandes croisées sont
  acceptées d'emblée. Tables `FriendRequests` (une par sens et par paire) et `Friendships` (deux lignes par amitié),
  supprimées avec le compte.
- **Joueurs bloqués** (choix de l'utilisateur, 2026-12-20 ; `Services/BlockService.cs`, table `PlayerBlocks`) : « Bloquer »
  (confirmé) sur un profil, un ami ou une demande reçue ; « Amis » → « Bloqués » pour débloquer. Effets **dans les deux
  sens** : introuvables l'un pour l'autre (recherche, profil, pages, code ami), offres de la GTS cachées et refusées,
  échanges et parties publics cachés, pas d'entrée dans la partie de l'autre, même par code. Bloquer retire l'amitié et les
  demandes ; débloquer ne les rend pas. **Le joueur bloqué n'est jamais prévenu** : un refus a le message d'un joueur,
  d'une offre ou d'une partie qui n'existe pas. Cache-cache : seul l'hôte compte (chez un troisième joueur, les deux
  peuvent se retrouver dans la même salle). **Toute nouvelle page ou action qui met deux joueurs en contact le vérifie.**
- **Noms insultants** (`docs/claude/noms-interdits.md`) : Pokémon et sauvegardes concernés absents de toutes ces pages, des
  échanges, de la GTS, des combats et du cache-cache.
- **Compte suspendu** (`docs/claude/comptes.md`, « Faire respecter le règlement ») : introuvable (`PlayerService.NotSuspended`,
  recherche, pages, demandes d'amis), offres GTS rendues, échanges et parties annulés ; chez ses amis, nom sans lien et
  badge « suspendu » (`FriendEntry.Suspended`), absent des listes d'échanges, de combats et de mini-jeux. Tout revient à
  la fin de la suspension.

## Échanges : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`/echanges`, `Pages/Trades.razor` ; mécanique `Services/TradeService.cs`, déroulé en direct `Services/TradeHub.cs`
(singleton : un redémarrage annule les échanges en cours et ferme les échanges publics).

- Familles des sauvegardes listées, et de celles de la recherche de la GTS : `SaveSummaryCache.FamiliesAsync`, chaque fichier
  lu une fois par version (`securite.md`, « Fichiers des sauvegardes »).
- Entre deux sauvegardes stockées **qui échangent sur console** (`TradeFamily`, même règle pour l'échange interne) : même
  contexte de jeu de PKHeX (Noire ↔ Noire 2, Platine ↔ HeartGold ; pas Let's Go ↔ Soleil, ni Épée ↔ Diamant Étincelant),
  plus le Time Capsule (Rouge / Bleu / Jaune ↔ Or / Argent / Cristal : espèces et attaques de la 1re génération, sans
  œuf) ; en 1re et 2e génération, pas de japonais ↔ non japonais (Or / Argent coréens : avec les non japonais de 2e
  génération seulement). Les conditions de progression du jeu ne sont pas vérifiées. Avec un ami, en direct. Le serveur revérifie l'amitié avant de montrer les
  sauvegardes de l'autre (`TradeService.SavePairsAsync`), et de nouveau à l'envoi de la demande (de même pour les
  combats et les échecs). Demande valable 10 minutes, un échange à la fois.
- Chacun choisit le Pokémon qu'il **reçoit** (équipe et boîtes, hors cases verrouillées, œufs compris), parmi ceux que sa
  sauvegarde accepte (`SaveFile.IsCompatiblePKM` après conversion) ; un œuf de l'ami s'affiche avec l'image de l'œuf.
  Validation par les deux, chacun de l'offre que sa page affiche (ignorée si l'autre vient d'en changer). La barre de
  « Ma collection » au-dessus des Pokémon de l'ami (recherche, tri, pastilles : voir « Filtres de « Ma collection » »).
  Bouton « Condenser » (ses petites cases et ses colonnes, sans mode compact ; réglage du compte) et fiche au double clic, sans l'ID du dresseur de l'ami, relue sur le
  serveur ; de même à l'échange interne et à la GTS (voir « Grille des Pokémon à choisir »).
- **Échange** : chaque Pokémon prend la place de l'autre, au format de l'autre jeu, avec le joueur comme dresseur actuel
  (`EntityImportSettings.All`) ; évolution par échange selon PKHeX (simple, objet tenu consommé, Carabing ↔ Escargaume ;
  ni œuf, ni Pierre Stase). Refusé si un Pokémon a changé depuis le choix (`TradeService.FingerprintOf` : identité et
  hachage de toutes ses données, pas seulement PID et ID de dresseur) ou si une équipe ne garderait que
  des œufs. Les deux sauvegardes sont écrites dans une même transaction (copies `echange-avant` / `echange-apres`) et
  marquées modifiées sur le serveur (`SaveModification.PokemonTraded`).
- **PP Plus d'une attaque oubliée** (2G → 1G, Rubis Oméga / Saphir Alpha → X / Y, Ultra-Soleil / Ultra-Lune → Soleil / Lune ;
  choix de l'utilisateur, 2026-12-20) : rendus au jeu qui donne, entre amis comme à l'échange interne ; sans place dans son sac
  ni son PC, Pokémon grisé et échange refusé (`PpUpsReturn`, voir `collection.md`). Annoncés à la confirmation de l'échange
  interne, et dans le message de celui qui les récupère.
- Quitter la page pendant un échange demande confirmation (`NavigationLock`) puis l'annule. Le pré-rendu d'une page de
  jeu en direct (échange, combat, échecs, cache-cache : un simple lien ouvert) ne quitte jamais la partie.
- **Recommencer** (`TradeHub.Rematch`, même règle pour les combats et les échecs ; détails :
  `docs/claude/multijoueurs.md`) : sur l'écran de fin d'un échange **accepté** puis fini ou annulé en cours de route
  (pas après une demande refusée ou expirée), « Recommencer avec … » envoie une nouvelle demande au même ami, entre les
  mêmes sauvegardes (amitié et paire revérifiées). L'ami la voit sur son propre écran de fin (Accepter / Refuser), ou
  dans ses demandes reçues s'il est parti ; si les deux proposent en même temps, c'est accepté.
- **Animation d'échange**, façon 4e génération (`Shared/TradeAnimation.razor`, `wwwroot/js/echange.js`), à chaque échange :
  le Pokémon envoyé part dans sa Poké Ball, l'autre arrive, puis chaque évolution par échange. Entre amis, chacun voit le
  Pokémon qu'il envoie et celui qu'il reçoit (et son évolution) ; échange interne : les deux évolutions ; GTS : celui qui
  accepte, tout de suite, le déposant en récupérant le Pokémon reçu. Musiques (échange,
  évolution, fanfare : `wwwroot/images/sons/`, **hors Git**, `Services/TradeSounds.cs`), **libres seulement** (celles de
  HeartGold / SoulSilver retirées avant la bêta) ; un fichier absent ne joue rien, sans aucun l'animation est muette
  (le cas aujourd'hui). « Passer » et bouton du son (le réglage de tout le site, voir « Images »). L'échange est déjà
  écrit : l'animation ne fait que le montrer, l'évolution ne s'annule pas (seule la Pierre Stase l'empêche). Un œuf est
  dessiné, sans son image (elle révélerait l'espèce).
- **Échange public** (détails : `docs/claude/multijoueurs.md`, « Échanges publics ») : n'importe quel joueur ouvre une de
  ses sauvegardes à tous (« Ouvrir un échange public », message facultatif de 80 caractères), sans limite de temps tant
  qu'il reste sur la page. Le bloc « Échanges publics » montre en direct ceux avec lesquels une de ses sauvegardes peut
  échanger (même règle `TradeFamily`) ; il demande à échanger avec la sauvegarde de son choix, l'hôte accepte une des
  demandes reçues (les autres tombent) ou les refuse. Ensuite, comme entre amis (sans exiger d'amitié, « Recommencer »
  compris). Sauvegarde choisie revérifiée sur le serveur (au compte, compatible).
- Comptés dans les **statistiques** (voir « Statistiques ») : table `TradeRecords` (échanges publics compris).
- **Échange interne** (`/echange-interne?de=3&vers=5`, rubrique « Mes Pokémon », `Pages/InternalTrade.razor`) : entre deux
  sauvegardes stockées du même compte (deux parties du même jeu comprises, jamais une avec elle-même), en 4 étapes (les
  sauvegardes, le Pokémon envoyé par la première, celui qu'elle reçoit de la seconde, la confirmation avec les évolutions
  annoncées), « Retour » à chaque étape. Même mécanique et mêmes refus que l'échange entre amis
  (`TradeService.ExecuteInternalAsync`, sauvegardes revérifiées : au compte, différentes, compatibles) ; un œuf qui
  laisserait une équipe sans Pokémon est grisé (`InternalReceivableAsync`). Sauvegarde pas encore téléchargée acceptée
  (avertissement). Étapes 2 et 3 : recherche et pastilles de « Ma collection », propres à chaque étape et gardées au
  « Retour ». **Pas compté** dans `TradeRecords` ni dans les statistiques.

## GTS : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`/gts`, `Pages/Gts.razor` ; mécanique `Services/GtsService.cs` (table `GtsPokemon`). Détails : `docs/claude/multijoueurs.md`.

- **Sauvegardes lues une fois** (`SaveSummaryCache` : `securite.md`, « Fichiers des sauvegardes ») : les sauvegardes
  proposées à chaque Pokémon de la boîte de réception (`InboxAsync`, `ArrivalsAsync` : réponses gardées par version et par
  Pokémon reçu ; un nouveau venu ne fait calculer que les siennes) et les Pokémon à donner (`CandidatesAsync`, `GiftsAsync` :
  par version et par offre ; une sauvegarde sans aucun Pokémon demandé n'est jamais lue). Ces réponses servent à l'affichage :
  `RetrieveAsync`, `PreviewAsync` et `AcceptAsync` repartent toujours du fichier. Le nom insultant se vérifie hors du cache
  (la liste de mots change sans que le fichier change).
- **Deux onglets** (choix de l'utilisateur, 2026-12-20) : « Mes offres », ouvert d'abord (la boîte de réception, puis ses
  offres et « Déposer un Pokémon » ; pastille rouge : Pokémon à récupérer, visible aussi depuis l'autre onglet) et
  « Rechercher une offre » (celles des autres). Pas d'onglets pendant les étapes d'un dépôt ou d'un échange ; on revient à
  l'onglet de départ. Rien dans l'adresse.
- **Dépôt** : un Pokémon de toute « Ma collection » (stockage interne, ou équipe et boîtes d'une sauvegarde stockée ; ni œuf,
  ni pension, ni case verrouillée, ni dernier Pokémon hors œufs de l'équipe), choisi avec la recherche, l'origine, le tri et
  les pastilles de « Ma collection » (sans mode compact ; colonnes au curseur, sinon selon la largeur de la fenêtre, gardées le
  temps de la page ; `Shared/CollectionPicker.razor`, grisés : `GtsService.PickProblem`). Double clic : la fiche du
  Pokémon (`PokemonCard`, relue par `BankService.GetAsync` du joueur), grisé compris, comme dans « Ma collection ».
  Il quitte aussitôt sa place : sauvegarde modifiée sur le serveur (`SaveModification.GtsChanged`, « un passage par la
  GTS »), à télécharger. 5 offres en ligne par compte, 30 jours chacune.
- **Demandes** : une à trois par offre (« + Ajouter une autre demande », « × Retirer » sauf la dernière restante),
  équivalentes (l'une suffit pour accepter), jamais deux identiques (même espèce permise avec d'autres critères ; table
  `GtsWish`). Chacune : une espèce que le jeu du Pokémon connaît (`IsPresentInGame`), niveaux « de » / « à », sexe (refusé
  si l'espèce ne l'a pas), chromatique ou non, refus des illégaux (légalité PKHeX). Les mêmes critères pour **chercher**
  parmi les offres des autres (les 100 plus récentes, sur le Pokémon proposé), plus « Uniquement si je possède le
  Pokémon demandé » (l'un des demandés).
- **Échange** : comme sur console (`TradeFamily` de la sauvegarde d'où vient le Pokémon, ou de son format au stockage
  interne). Celui qui accepte donne un Pokémon de sa collection qui répond à l'une des demandes (revérifiée sur le Pokémon,
  légalité recalculée) et reçoit l'offre à sa place (même case, ou même groupe du stockage interne) ; évolution par échange
  des deux côtés.
  L'offre est prise par une mise à jour conditionnelle : deux joueurs en même temps, un seul l'obtient. Compté dans
  `TradeRecords` (statistiques). Animation d'échange (voir « Échanges ») pour celui qui accepte, et pour le déposant en
  récupérant le Pokémon (gardée en JSON dans `GtsPokemon.TradeShow`).
- **PP Plus d'une attaque oubliée** : rendus à la sauvegarde où le Pokémon arrive (offre acceptée ou boîte de réception), le jeu
  de départ n'étant plus là ; refusé sans place (`PpUpsReturn`).
- **Boîte de réception** : le Pokémon reçu par le déposant, et celui d'une offre expirée (`GtsExpiry`, toutes les heures,
  et à l'ouverture de la page), annulée ou retirée avec sa sauvegarde (suppression : la confirmation l'annonce). **Aucune
  sauvegarde n'est écrite sans son joueur** : il récupère le Pokémon dans un groupe du stockage interne (« Stockage
  interne » par défaut ; `RetrieveAsync(…, groupId)`, groupe revérifié) ou dans une sauvegarde (première
  case libre des boîtes, règles d'un retrait du stockage interne : `SaveSession.PrepareFor`). Pastille du menu en direct
  (`GtsEvents`).
- Un Pokémon de la GTS (offre ou boîte) **reste au compte** : il compte dans la taille de la collection et dans les doublons
  (une vieille copie de sa sauvegarde est refusée, « (GTS) »).
- Pseudo du déposant et de celui qui accepte affichés, sauf profil « Personne » (« un dresseur »).
