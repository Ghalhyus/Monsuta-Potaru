# Ma collection : colonnes calculées, doublons, mode compact

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Transfert, sauvegardes stockées, doublons, filtres, mode compact et taille de la collection.

## Colonnes remplies à l'enregistrement et au démarrage
- Filtres (`Type1`, `Nature`, `IvHp`... : `PokemonTraits.Fill`) : remplis à l'enregistrement (`BankService.CreateEntry`)
  et au démarrage pour les Pokémon plus anciens (`FillFilterDetailsAsync`, repère : `Nature` null). Un nouveau filtre qui
  demande une nouvelle colonne suit le même chemin.
- `BankPokemon.Fingerprint` (doublons, `PokemonFingerprint`) : même chemin (repère : null ; vide si illisible).
- `BankPokemon.Gender` et `HeldItem` : voir `images.md`.
- `BankPokemon.OriginVersion` (jeu de capture, pour les living dex) : même chemin (`FillOriginVersionsAsync`, repère : null),
  voir `living-dex.md`.
- `StoredSave.Money` et `BattlePoints` (argent et PCo des sauvegardes stockées) : même chemin (`FillMoneyAsync`, repère :
  `Money` null), voir `inventaire.md`.
- Table `PokemonOrigins` (vrai jeu d'origine des Pokémon de 1G et 2G, « Transfert : règles en bref ») : remplie à chaque
  enregistrement d'une sauvegarde de 1G ou 2G, et au démarrage pour celles déjà stockées (`PokemonOrigins.FillAsync`,
  sans repère : une origine déjà connue ne change pas).

## Tri
- `?tri=` / `?ordre=` (sens réel, `asc` / `desc`), sinon le tri par défaut du compte (« Préférences », voir `comptes.md`).
  Sans tri par défaut, l'arrivée ; un ancien lien `?ordre=asc` seul reste l'arrivée, les plus anciens d'abord. Les choix
  du tri et leurs noms : `SiteSorts.CollectionChoices`.

## Doublons
- Une sauvegarde dont un Pokémon est déjà dans le compte est refusée.
- Les Pokémon de test `SaveSessionTests.CreatePk5(espèce, niveau)` ont **tous le même PID** : deux sauvegardes stockées
  par un même compte, ou un dépôt à côté de Pokémon déjà au stockage interne, sont alors refusés comme doublons. Utiliser
  `CreatePk5(espèce, niveau, dresseur, n°)` (PID propre au dresseur, stable : les tests de la 3DS renvoient des fichiers
  identiques) ou changer le PID (`CollectionCapacityTests.AddBankPokemon`).

## Œufs : rien de leur contenu
- Comme dans les jeux, un œuf ne montre rien de ce qu'il contient, à personne (propriétaire compris) : l'image de l'œuf
  (`PokemonSprites.EggUrl`, voir `images.md`), « Œuf » (`PokemonLabel.EggName`), ni espèce, ni niveau, ni sexe, ni
  étoile chromatique.
- Grille (« Ma collection », `CollectionPicker` de la GTS et des rubans) : `BankService.ListItem` rend un `BankListItem`
  sans espèce (vide), niveau 0 (pas de « N. ») ni chromatique ; bulle `BankListItem.Label` (`PokemonLabel.Of`).
- « Transfert » : cases de la sauvegarde et colonne d'attente par `Bank.SlotView` (`SaveSlotView.IsEgg`), cases du
  stockage interne par `BankSlotTitle`, `ShownLevel`, `ShownShiny`.
- Fiche (`PokemonCard`, pour toutes les pages) : « Œuf », format, légalité, dresseur et jeu d'origine seulement ; ni
  nature, talent, objet ni attaques, et pas d'onglets (ni statistiques ni rubans : `PokemonView.Stats` null). Le
  fichier `.pkX` téléchargé s'appelle « Œuf.pk5 » (pas de numéro d'espèce).
- Les données restent complètes en base (`SpeciesName`, `Level`...) : on cache à l'affichage, au plus près des services.
  Échanges : voir `multijoueurs.md`. Tests : `CollectionPageTests.AnEgg_ShowsTheEggSprite_AndHidesWhatItContains`,
  `BankPageTests.AnEgg_InTheSaveAndInTheBank_ShowsOnlyAnEgg` (œuf chromatique de test : `SaveSessionTests.CreateEgg`).

## Mode compact (dossiers par espèce)
- `BankService.GetGroupsAsync` : un `GROUP BY` (espèce, œuf) sur la requête filtrée ; l'ordre des dossiers est calculé en
  mémoire (`CollectionGroup.Order`), au plus un millier de lignes. Le contenu d'un dossier : `GetRangeAsync` avec
  `CollectionFilter.Group` ; les espèces seules : `GetItemsAsync` (une requête pour les cases visibles).
- Tri par quantité (`CollectionSortBy.Quantity`) : seulement en mode compact. `SiteSorts.CollectionCompactChoices` ajoute
  « quantite » à `CollectionChoices` (qui reste la liste des préférences) ; `CollectionFromQuery(query, compact: true)` le
  reconnaît, sans `compact` c'est une valeur inconnue (l'arrivée : préférences trafiquées). La page retombe sur le tri du
  compte hors mode compact (`SortFromAddress`, `CompactChanged` qui retire `tri` / `ordre` de l'adresse). L'ordre des
  dossiers : `CollectionGroup.Order` ; en base (`BankService.Sorted`), la quantité tombe sur l'arrivée : c'est l'ordre du
  contenu d'un dossier.
- `CollectionFolderLayout.Slice` traduit les cases demandées par `Virtualize` en dossiers et tranches de contenu. Ouvrir
  un dossier appelle `Virtualize.RefreshDataAsync` (et non `listVersion++`, qui recréerait la liste et remonterait en
  haut) : la hauteur de défilement est gardée.
- Une espèce seule n'est jamais « ouverte » (`IsOpen` l'ignore) : sa case est celle de son Pokémon.
- `PokemonSlot` a pour cela `Count` (pastille du nombre), `Expanded` (`aria-expanded`) et `Class`.

## « Transfert » : sauvegardes stockées seulement
- Aucun envoi de fichier : la page ouvre une sauvegarde stockée (`BankService.OpenAsync`, qui revérifie le compte) choisie
  dans `TransferPlaceCombobox` (mots tapés cherchés chacun dans « Jeu — Dresseur · fichier » ou le nom du groupe,
  `CompareOptions.IgnoreCase | IgnoreNonSpace` ; une option se choisit sur `mousedown` avec `preventDefault`, sinon la perte
  du focus fermerait la liste avant le clic). Le choix va dans l'adresse (`NavigateTo(..., replace: true)`) ; une adresse
  trafiquée tombe sur « n'est plus dans Mes sauvegardes ».
- `SaveSession` est par circuit : en revenant sur la page sans rien en attente, la sauvegarde est **relue** (elle a pu
  changer : échange, GTS, mise à jour, achat payé par elle — `OnPurchase` la relit aussi). Avec des modifications en
  attente, la liste est grisée et la validation compare `SaveSession.StoredVersion` à `StoredSave.Version`.
- `CommitAsync` : dépôts et retraits, puis `ApplyServerVersionAsync` (jeu) ou `ApplyServerWorldVersionAsync` (monde) avec
  `PokemonMoved`, dans une seule transaction. Pas de contrôle de la taille de la collection : les Pokémon ne font que
  changer de place (la jauge n'a plus de « en attente »).
- **Session figée pendant la validation** (2026-12-22) : `CommitAsync` prend `SaveSession.BeginCommit()` jusqu'à
  `MarkCommitted` compris ; d'ici là, tout ce qui change la session (déposer, retirer, transférer, déplacer, annuler, ouvrir,
  fermer) est refusé (`IsCommitting`, `CommittingMessage`), comme une seconde validation. Sinon un événement traité pendant une
  attente de la validation laissait dans la sauvegarde en mémoire un Pokémon encore au stockage interne, écrit à la validation
  suivante. Le verrou est dans la session, pas seulement dans la page (`busy`) : une page rouverte entre-temps partage la
  session, avec son propre `busy`. **Une nouvelle action de `SaveSession` commence par ce contrôle** (`IsFrozen`), et la page
  par `Locked`. Une annulation vérifie aussi que l'opération est encore en attente (clic arrivé après la validation).
- Tests bUnit : deux pages rendues dans le même test reçoivent toutes deux un `NavigateTo` (paramètre d'adresse) et
  partagent la `SaveSession` ; vérifier sur la page déjà affichée. Double clic sur « Valider » : un intercepteur d'EF
  (`GateBeforeSave`, `TestDatabase.FactoryWith`) bloque la première validation ; `GateAfterCommit` la bloque juste après
  l'écriture en base (`ActionDuringCommit_NeverDuplicates`).

## « Transfert » : deux colonnes, un groupe ou une sauvegarde chacune (2026-12-19)
- Demande de l'utilisateur : le déplacement entre groupes quitte « Mes groupes » pour « Transfert ». Choix (formulaire) :
  groupes **dans les deux sens**, deux sauvegardes **de gauche à droite avec « Inverser »** (dans les deux sens depuis le
  2026-12-20, voir plus bas), déplacements entre groupes **en
  attente puis « Valider »** (immédiats avant), « Mes groupes » garde la gestion avec un lien « Ranger ».
- `TransferPlace` (`Services/TransferPlace.cs`) : ce que montre une colonne (rien, groupe, sauvegarde) et sa valeur
  (`Key` / `Parse` : « stockage », « groupe-12 », « 34 »). `SaveSession.Places` garde les deux d'une visite à l'autre ; adresse
  `?gauche=…&droite=…` (sans « droite » : « Stockage interne », ou le premier groupe créé si « Stockage interne » est à
  gauche). Les anciennes `?sauvegarde=…&cible=…` sont encore lues, puis réécrites au premier choix.
- Une seule sauvegarde est toujours la **sauvegarde ouverte** de la session, quel que soit son côté (`Bank.SaveSide`) ; deux :
  celle d'où partent les Pokémon est ouverte, l'autre est la cible (`Bank.TargetSide`, `TransferTargetBoxes`), de quelque côté
  que ce soit ; deux groupes : `SaveSession.Close`.
  Tout changement passe par `Bank.Arrange` (refusé si une sauvegarde change avec des modifications en attente ; un groupe
  change toujours). Sauvegarde choisie qui ne mène pas à l'autre, et l'autre pas à elle non plus : la sauvegarde ouverte
  reste, « Stockage interne » en face.
- Liste d'une colonne (`Bank.Choices`) : groupes, puis sauvegardes (à droite d'une sauvegarde : seulement celles où ses
  Pokémon peuvent aller ; aucune avec des modifications en attente). Choisir ce que montre l'autre colonne les **échange**.
- « Inverser » (`SwapProblem` : grisé avec la raison en bulle) : pas avec des modifications en attente. Entre deux sauvegardes,
  il n'échange que les colonnes : le sens suit, rien n'est rouvert.
- **Deux sauvegardes, les deux sens, un seul à la fois** (demande de l'utilisateur, 2026-12-20 : « uniformiser » avec un
  groupe ; choix par formulaire : sens choisi **en glissant**, règle **pour deux sauvegardes seulement** (entre un groupe et une
  sauvegarde, dépôts et retraits restent mélangeables), « Inverser » **gardé**, titres = **nom du jeu**). Cliquer sur un
  Pokémon de la sauvegarde d'arrivée (`TransferTargetBoxes.OnPick` → `Bank.PickInTarget`), ou le glisser sur la sauvegarde
  ouverte (`OnDragFrom`, `DragSource.Target` → `Bank.SendBack`), change le sens (`Bank.Reverse` : les deux sauvegardes rouvertes
  rôles échangés, `Arrange(…, sourceOnRight)` ; chaque colonne garde sa boîte, `targetFirstBox`), puis le sélectionne ou le
  transfère à la case visée. Refusé avec la raison (`ReverseProblem`) s'il y a des modifications en attente (« Un seul sens à la
  fois : valide ou annule d'abord les modifications en attente. ») ou si l'autre sens n'existe pas (Épée → Noire 2). La colonne
  d'arrivée **grise aussi** les Pokémon qui ne peuvent pas faire le trajet inverse (demande de l'utilisateur, même jour) :
  `SaveSession.Reversed` ouvre une copie des deux sauvegardes rôles échangés (fichiers tels qu'ouverts, mêmes souvenirs), dont
  `TransferProblem` donne la raison (`Bank.ReverseProblemAt`, gardée jusqu'au prochain transfert, annulation ou chargement ;
  `TransferTargetBoxes.Problem`) ; sens impossible : tous grisés. Un clic sur un grisé donne la raison sans changer de sens ; il
  ne se glisse pas. Rien n'est grisé avec des modifications en attente (le clic dit « Un seul sens à la fois »). Sens par défaut (`Bank.SavesOf`) : celui des sauvegardes déjà ouvertes, sinon de gauche à droite, sauf si seul
  l'autre existe (`GenerationTransfer.MayLead`, d'après les noms de jeux des sauvegardes stockées). Annonce : « Autre
  sauvegarde : … Glisse des Pokémon d'une sauvegarde à l'autre, dans un sens à la fois. » ; titre de chaque colonne : le nom
  de la sauvegarde (« Ultra-Soleil — Cayt »), plus « Ma sauvegarde » / « Sauvegarde cible ». La liste en face de la sauvegarde
  ouverte propose aussi les sauvegardes dont seuls les Pokémon peuvent venir (« (5G → 8G) » écrit depuis elles). Tests :
  `TransferPlacesPageTests.TwoSaves_…` ; aide des tests `TransferPageTests.OpenPair` (choisir à gauche la sauvegarde d'arrivée
  ne change plus le sens : le premier clic, si).
- Déplacement entre groupes : `SaveSession.TryMove` → `Moves` (`PendingMove` : le Pokémon et son groupe d'arrivée au moment
  du geste), écrits par `StorageGroupService.MoveAsync`. Un Pokémon qui part reste marqué dans son groupe
  (`IsLeavingGroup`). Refusé à la validation : les déplacements restent en attente. Aucune sauvegarde en jeu : ni mise en
  garde, ni copie de sécurité, ni téléchargement. Jamais mêlés à des dépôts ou des retraits (il faudrait changer de
  sauvegarde, refusé tant que c'est en attente).
- Droits : déplacer entre groupes suit « Transfert » (clé `depot-retrait`), plus « Mes groupes » ; « Ranger » disparaît si
  « Transfert » est fermé.
- Tests : `TransferPlacesPageTests`.

## « Transfert » : Pokémon incompatibles grisés
- `Bank.razor` `Incompatibility(entry)` : `SaveSession.WithdrawalProblem` (espèce, conversion, `EvaluateCompatibility`,
  rien d'écrit ; `TryWithdraw` passe par la même méthode `Prepare`). Calculé à la demande pour la page affichée (30 au
  plus), gardé par identifiant tant que `Session.Save` (ou `Session.Minecraft`) est le même objet (`checkedSave` ; `Reset` et un nouveau
  chargement créent un autre `SaveFile` : le cache repart de zéro). Sans sauvegarde : rien n'est grisé.
- Gris : `PokemonSlot Locked` (style commun, voir `parc.md`). Un clic affiche la raison (`Show`), sans sélectionner ;
  Maj+clic, « Tout sélectionner », le glisser et « Retirer (N) » sautent les grisés. Le double clic ouvre quand même sa fiche.

## Groupes du stockage interne (2026-12-04)
- Table `StorageGroups` (`Data/StorageGroup.cs` : propriétaire, nom, date), colonne `BankPokemon.StorageGroupId`
  (migration `StorageGroups`). **« Stockage interne », le groupe par défaut, n'a pas de ligne** : `StorageGroupId` null
  (les Pokémon d'avant les groupes y restent sans migration de données) ; il ne se renomme ni ne se supprime. Toujours null
  pour un Pokémon de sauvegarde stockée.
- Service `Services/StorageGroupService.cs` : `ListAsync` (« Stockage interne » d'abord, puis par nom en culture `fr-FR`
  sans la casse ; nombre de Pokémon et living dex globaux liés), `CreateAsync` / `RenameAsync` (nom coupé, 40 caractères au
  plus, ni vide, ni « Stockage interne », ni un nom déjà pris par le compte, casse ignorée ; index unique `OwnerId + Name`
  pour deux onglets à la fois ; 100 groupes au plus, `MaxGroups`), `DeleteAsync` (transaction : Pokémon rendus à « Stockage
  interne », living dex lié supprimé, puis le groupe ; les clés étrangères font de même : `SetNull` et `Cascade`),
  `MoveAsync` (les déplacements en attente de « Transfert », plusieurs groupes d'arrivée à la fois, tout ou rien : refusé si
  un Pokémon n'est plus au stockage interne du compte ou si un groupe a disparu ; `ExecuteUpdateAsync`, aucune sauvegarde
  réécrite, taille de la collection inchangée).
- Valeur d'un groupe dans une liste : `StorageGroupService.KeyOf` (« groupe-12 », « » pour « Stockage interne »), relue
  par `ParseKey` : distincte d'un numéro de sauvegarde dans les listes qui mêlent les deux (origine, destination GTS).
- `CollectionFilter.Storage(groupId)` : un groupe seul (`BankOnly` + `StorageGroupId`) ; `CollectionFilter.Bank` est
  « Stockage interne » seul. `BankService.ListAsync(owner, search, groupId)`.
- Page « Mes groupes » (`/groupes`, `Pages/StorageGroups.razor` : le nom `Groups` entrait en conflit avec le service
  injecté) : liste des groupes (création, « Renommer », « Supprimer » avec confirmation qui annonce le nombre de Pokémon et
  le living dex), et « Ranger » (`transfert?gauche=groupe-12`), s'il y a au moins deux groupes. Le déplacement lui-même est
  dans « Transfert » depuis le 2026-12-19 (« deux colonnes », plus haut).
- « Transfert » : les retraits se font depuis le groupe affiché, les dépôts y vont : le groupe est noté sur chaque
  dépôt en attente (`PendingDeposit.GroupId`, `SaveSession.TryDeposit(box, slot, groupId, out error)`), revérifié à la
  validation (`BankService.EnsureGroupsExistAsync` : refus si supprimé ou d'un autre compte). Bulle d'un dépôt en
  attente : « va dans « X » » quand le joueur a plusieurs groupes.
- Ailleurs : origine de « Ma collection » et de `CollectionPicker` (« Groupe « X » », adresse `?source=groupe-12`, bulle
  « — groupe « X » »), fenêtre de choix du Parc (liste `park-origin` : toute la collection, un groupe, les sauvegardes),
  GTS (récupération dans un groupe ; le Pokémon reçu en échange prend le groupe du Pokémon donné), living dex globaux
  (`docs/claude/living-dex.md`). Doublons et taille de la collection : tous les groupes comptent.
- Tests : `StorageGroupServiceTests` (service, filtre, validation, living dex), `StorageGroupsPageTests` (pages),
  `MigrationsTests.StorageGroups_LeavesEverythingInTheDefaultGroup`.

## « Transfert » : disposition
- Les deux colonnes sont **de même largeur** (demandé le 2026-12-17 : la sauvegarde était plus large, `col-xl-5` contre
  `col-xl-4`) : en `col-xl`, elles se partagent à parts égales la place laissée par les modifications en attente
  (`col-xl-3`) ; en dessous de 1200 px, `col-lg-6` chacune.
- Trois colonnes : gauche, droite (`section[data-side]`), modifications en attente (`PendingChanges` : déposés, retirés,
  déplacés, transférés, une `PokemonSlot` par Pokémon dans `.pending-item`, bouton `.pending-undo` « × » qui annule ;
  « Valider » / « Tout annuler » dessous). Un déposé se lit dans `PendingDeposit` (case d'origine dans le titre), un retiré dans
  sa case de la sauvegarde, un déplacé dans `PendingMove`.
- Plus de vue « Détails » : « Déposer (N) » / « Retirer (N) » sont dans la barre de chaque boîte (sélection sans les
  verrouillés, grisés, déjà retirés). La fiche (`PokemonCard`, seule avec « Fermer », fenêtre `.collection-dialog`)
  s'ouvre au double clic (`PokemonSlot.OnDoubleClick`) : un double clic envoie d'abord deux clics, donc il ne doit rien
  faire d'irréversible au clic (d'où le « × » plutôt qu'un clic pour annuler) ; `.slot` en `user-select: none` (sinon
  surlignée). Pas de téléchargement du `.pkX` sur cette page (« Ma collection » le propose). bUnit : `DoubleClickAsync`
  ne déclenche que `dblclick`, sans les deux clics.

## « Transfert » : transfert entre générations (2026-12-06)
- Page renommée (« Dépôt / Retrait » avant le 2026-12-06) ; adresse `/transfert` et clé de droits `depot-retrait`
  inchangées (droits déjà réglés gardés). Choix de l'utilisateur (carte Trello « transfert de la 8e génération ») : la
  colonne du milieu choisit sa **cible**, fidèle à HOME, objet gardé ou rendu au sac, confirmation, même règle partout.
  Carte suivante (2026-12-06, « 7G ») : 7G → 8G d'abord (puis 7G → 9G, une génération cible à la fois, validée et
  commitée par l'utilisateur entre deux) ; sources Soleil, Lune, Ultra-Soleil, Ultra-Lune **et** Let's Go ; cibles les
  trois jeux de 8G (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) ; un Pokémon jugé illégal
  par PKHeX passe quand même (voir `pkhex.md`, région de la console 3DS). 7G → 8G commité le 2026-12-06, puis 7G → 9G
  (Écarlate / Violet, mêmes règles) ajouté le même jour.
  Carte suivante (2026-12-07, « 6G ») : 6G → 7G d'abord (puis 6G → 8G, 6G → 9G, même cycle) ; sources X, Y, Rubis Oméga,
  Saphir Alpha ; cibles Soleil, Lune, Ultra-Soleil, Ultra-Lune **et Let's Go** (choix de l'utilisateur, aucun vrai jeu ne
  le fait) ; Pikachu Cosplay refusé (comme la vraie Pokémon Bank ; accepté sans son costume depuis le 2026-12-20) ; illégaux de départ acceptés ; objet et attaques : même
  règle. 6G → 7G commité le 2026-12-07, puis 6G → 8G (les trois jeux de 8G, mêmes règles que 7G → 8G : traceur
  HOME) ajouté le même jour, commité, puis 6G → 9G (Écarlate / Violet seulement, mêmes règles) le même jour.
  Carte suivante (2026-12-07, « 5G ») : 5G → 6G d'abord (puis 5G → 7G, 8G, 9G, même cycle) ; sources Noire, Blanche,
  Noire 2, Blanche 2 ; cibles X, Y, Rubis Oméga, Saphir Alpha ; **objet tenu gardé** (choix de l'utilisateur : le vrai
  Poké Transporter le renvoie au sac) ; attaques : même règle ; œufs grisés. 5G → 6G commité le 2026-12-07, puis 5G → 7G
  (2026-12-08) : Soleil, Lune, Ultra-Soleil, Ultra-Lune **et Let's Go** (comme pour la 6G : aucun vrai jeu, illégaux à
  l'arrivée, avertissement) ; mêmes règles. 5G → 7G commité le 2026-12-08, puis 5G → 8G (même jour) : les trois jeux de
  8G, mêmes règles que 6G → 8G (traceur HOME, objet gardé ou rendu au sac, espèces absentes grisées). 5G → 8G commité le
  2026-12-08, puis 5G → 9G (même jour) : Écarlate / Violet seulement, mêmes règles que 6G → 9G. La 5G a alors toutes ses
  cibles (sauf Légendes Z-A).
  **Même génération** (2026-12-08, choix de l'utilisateur) : de la 1re à la 9e, la liste propose aussi les jeux de la
  génération de la sauvegarde ouverte. Même format (Rouge → Bleu, HeartGold → Perle, Noire → Noire 2, Y → Rubis Oméga,
  Épée → Bouclier, Écarlate → Violet…) : **règles de HOME** sur la page « Transfert » seulement ; la 8e génération entre
  elle (Épée ↔ DE / PS ↔ Légendes Arceus) : comme HOME, partout ; Soleil / Lune / Ultra → Let's Go : comme depuis la 6e.
  Let's Go → Soleil / Lune / Ultra : laissé de côté (PKHeX répond `NoTransferRoute`), puis fait par le site le 2026-12-21 (plus bas).
  Carte suivante (2026-12-09, « 4G ») : 4G → 5G d'abord (puis 4G → 6G, 7G… une génération cible à la fois, même cycle ;
  le sens inverse plus tard) ; sources Diamant, Perle, Platine, HeartGold, SoulSilver ; cibles Noire, Blanche, Noire 2,
  Blanche 2. Choix de l'utilisateur (« recommandations ») : **objet tenu gardé** s'il existe en 5G et **CS gardées**, alors
  que le vrai Poké Transfer renvoie l'objet au sac et refuse un Pokémon qui connaît une CS ; œufs grisés, Pichu Troizépi
  refusé (comme le vrai jeu) ; ni mini-jeu ni limite de six. 4G → 5G commité le 2026-12-09, puis 4G → 6G (même jour) :
  X, Y, Rubis Oméga, Saphir Alpha, mêmes règles. 4G → 6G commité le 2026-12-09, puis 4G → 7G (même jour) : Soleil, Lune,
  Ultra-Soleil, Ultra-Lune **et Let's Go** (comme depuis la 5G et la 6G : aucun vrai jeu, illégaux à l'arrivée,
  avertissement), mêmes règles. 4G → 7G commité le 2026-12-09, puis 4G → 8G (même jour) : les trois jeux de 8G, mêmes
  règles que 5G → 8G (traceur HOME, objet gardé ou rendu au sac, espèces absentes grisées). 4G → 8G commité le
  2026-12-09, puis 4G → 9G (même jour) : Écarlate / Violet seulement, mêmes règles que 5G → 9G. La 4G a alors toutes ses
  cibles (sauf Légendes Z-A) ; le sens inverse viendra plus tard.
  Carte suivante (2026-12-09, « 3G ») : 3G → 4G d'abord (puis 3G → 5G, 6G… une génération cible à la fois, même cycle ;
  le sens inverse plus tard) ; sources Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille ; cibles Diamant, Perle,
  Platine, HeartGold, SoulSilver, **comme par le Parc des Amis**. Choix de l'utilisateur (« recommandations ») : objet
  tenu gardé (comme le vrai jeu), **CS gardées** (le vrai jeu refuse un Pokémon qui en connaît) ; ni Pokédex National,
  ni limite de six par jour, ni mini-jeu de capture ; **ni Colosseum, ni XD, ni Pokémon Box** comme jeu de départ (pas
  pour l'instant : Pokémon Obscurs, aucune sauvegarde pour essayer). Décidé d'office : œufs et Œufs ratés grisés, Lettre
  refusée (comme le vrai jeu). 3G → 4G commité le 2026-12-09, puis 3G → 5G (même jour) : Noire, Blanche, Noire 2,
  Blanche 2 (Parc des Amis puis Poké Transfer), mêmes règles ; une CT tenue (possible en 3G et en 4G) retourne au sac.
  3G → 5G commité le 2026-12-09, puis 3G → 6G (même jour) : X, Y, Rubis Oméga, Saphir Alpha (puis Poké Transporter),
  mêmes règles ; un Multi Exp (objet rare en 6G) retourne aussi au sac. 3G → 6G commité le 2026-12-09, puis 3G → 7G
  (même jour) : Soleil, Lune, Ultra-Soleil, Ultra-Lune (puis Pokémon Bank) **et Let's Go** (comme depuis la 4G : aucun
  vrai jeu, illégaux à l'arrivée, avertissement), mêmes règles. 3G → 7G commité le 2026-12-09, puis 3G → 8G (même
  jour) : Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes Arceus (puis HOME), comme depuis la 4G.
  3G → 8G commité le 2026-12-09, puis 3G → 9G (même jour) : Écarlate / Violet seulement (Z-A à part), comme depuis la
  4G ; la 3G a alors toutes ses cibles (sauf Z-A).
  Carte suivante (2026-12-10, « 2G ») : 2G → 3G d'abord (puis 2G → 4G, 5G… une génération cible à la fois, même cycle ;
  le sens inverse plus tard) ; sources Or, Argent, Cristal ; cibles Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille (ni
  Colosseum, ni XD, ni Pokémon Box). **Aucun vrai jeu** (les jeux Game Boy n'échangent pas avec la GBA) : comme Let's Go,
  avertissement, illégal pour PKHeX. Choix de l'utilisateur (formulaire) : **IV tirés des DV** (DV × 2 + 1), EV à 0 (tirés de
  l'entraînement depuis le 2026-12-22 : « Les mêmes règles partout »),
  **nature = expérience modulo 25** et talent au hasard (fixé par les DV et l'ID du dresseur depuis le 2026-12-11 :
  annuler puis refaire le transfert le relançait), **toutes les attaques gardées**, objet traduit sinon rendu au
  sac (Lettre et objets sans équivalent refusés), Pokémon coréens refusés (japonais acceptés), partout (page, retrait,
  échanges) ; jeu d'origine = jeu d'arrivée, lieu « Échange in-game », niveau de rencontre = niveau actuel, Poké Ball.
  2G → 3G commité le 2026-12-10, puis 2G → 4G (même jour) : Diamant, Perle, Platine, HeartGold, SoulSilver, mêmes règles
  (« go » de l'utilisateur) ; console nommée « Nintendo DS » ; Pokémon coréens acceptés en 4G (refusés en 3G parce
  qu'aucun jeu de la 3G n'est en coréen : la 4G en a), langue coréenne. 2G → 4G commité le 2026-12-10, puis 2G → 5G
  (même jour) : Noire, Blanche, Noire 2, Blanche 2, mêmes règles ; une CT tenue retourne au sac (elle ne se tient plus
  en 5G), une Masse Ball (Balls de Cristal) se tient ; jamais le talent caché. 2G → 5G commité le 2026-12-10, puis
  2G → 6G (même jour) : X, Y, Rubis Oméga, Saphir Alpha, mêmes règles ; console « Nintendo 3DS » ; un Multi Exp
  retourne aussi au sac. 2G → 6G commité le 2026-12-10, puis 2G → 7G (même jour) : Soleil, Lune, Ultra-Soleil,
  Ultra-Lune, **mêmes règles du site** alors qu'un vrai chemin existe (Or / Argent / Cristal en Console virtuelle de la
  3DS, puis Poké Transporter : 3 IV parfaits, talent caché, jeu d'origine de la 2G, lieu « Johto », légal pour PKHeX) :
  choix de l'utilisateur, qui garde les IV tirés des DV ; l'avertissement dit « seule la Console virtuelle de la 3DS y
  mène, par Poké Transporter, avec d'autres règles ». Objet : gardé s'il existe et se tient en 7G, sinon au sac
  (le vrai Poké Transporter ne transfère pas d'objet). Et Let's Go, comme depuis la 3G : espèces de Kanto seulement
  (les autres grisées, `IncompatibleSpecies`), attaques qui y existent, objet
  rendu au sac, avertissement de Pokémon GO. 2G → 7G commité le 2026-12-10, puis 2G → 8G (même jour) : Épée,
  Bouclier, Diamant Étincelant, Perle Scintillante, Légendes Arceus, mêmes règles plus celles de HOME : traceur HOME,
  espèce absente du jeu grisée (Gravalanch, Snubbull, Doduo, Ursaring de la vraie Argent vers Épée ; tout sauf Hisui
  dans Légendes Arceus), attaques que le jeu n'a plus oubliées (Frénésie, Clairvoyance dans Épée : `IsInGame`), Poké
  Ball de Hisui dans Légendes Arceus ; l'avertissement ajoute « Pokémon Bank et HOME ». 2G → 8G commité le
  2026-12-10, puis 2G → 9G (même jour) : Écarlate, Violet (pas Légendes Z-A), mêmes règles que vers la 8G ; PKHeX donne
  le type Téracristal (l'un de ceux de l'espèce : Fée pour Rondoudou) et le niveau d'obéissance (celui de rencontre) ; Coupe reste (PKHeX ne la
  compte pas comme retirée d'Écarlate). Les 9 Pokémon des boîtes d'Argent y passent tous.
  Carte suivante (2026-12-11, « 1G ») : 1G → 2G d'abord (puis 1G → 3G, 4G… une génération cible à la fois, même cycle ;
  le sens inverse plus tard) ; sources Rouge, Bleu, Vert, Jaune ; cibles Or, Argent, Cristal, **comme le vrai Time
  Capsule** (choix de l'utilisateur, formulaire) : conversion de PKHeX (`EntityConverter`, PK1 → PK2), **sans objet
  tenu** (`HeldItemIn` (1, _) = 0) : le vrai jeu, et PKHeX, en tirent un du taux de capture (Ronflex : Restes) ; le site l'a
  fait du 2026-12-11 au 2026-12-19, puis l'utilisateur a choisi de ne créer aucun objet, partout (Transfert, retrait, GTS,
  échanges) ; toutes les attaques gardées
  (`KeepsAllMoves`) ; bonheur de base de l'espèce (70), pas de lieu de rencontre ; légal pour PKHeX (sonde : tous les
  Pokémon de rouge.sav et bleu.sav, sauf les deux Mew de l'utilisateur, déjà illégaux au départ). **Refusé entre une
  cartouche japonaise et une non japonaise** (grisé, `SaveSession.TimeCapsuleRegionRefusal`, d'après `TradeFamily`,
  dans `GenerationTransfer.Convert` : aussi au retrait du stockage interne), et **Or / Argent coréens** jamais cible
  (`CanTransfer` faux : la sauvegarde est encore dans la liste, PKHeX ne disant pas qu'elle est coréenne sans la lire,
  mais son ouverture est refusée). Confirmation **avec « sans retour »** (choix de l'utilisateur) tant que 2G → 1G
  n'existait pas dans « Transfert » (retiré le 2026-12-18 : le retour existe). Pas de vérification que le Time Capsule est débloqué dans la partie. 1G → 2G commité
  le 2026-12-11, puis 1G → 3G (même jour) : Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille (ni Colosseum, ni XD, ni
  Pokémon Box), **aucun vrai jeu** (avertissement, illégal pour PKHeX). Choix de l'utilisateur : le Time Capsule d'abord
  (`PK1.ConvertToPK2`), puis les règles 2G → 3G du site (`Gen2Transfer`, voir plus haut), **sans objet tenu** (celui du
  taux de capture est retiré : en 1G il ne tenait rien) ; `GenerationTransfer.FromGen1`. Japonais acceptés (langue
  japonaise). Dresseur d'un échange in-game de la 1G (symbole « TRAINER » en une case, noté « * » par PKHeX, que la 3G
  ne sait pas écrire : le nom arrivait vide, Canarticho « DUX » de bleu.sav) → « TRAINER » (choix de l'utilisateur ;
  `Gen2Transfer.TradeTrainerName`). Vers Rubis / Saphir (version de groupe RS), le jeu d'origine noté est celui que
  le site reconnaît (`PokemonOrigins.ArrivalGame`, voir « Jeu exact d'une sauvegarde » ; 2026-12-17), sinon Émeraude
  (`LearnVersion`), comme depuis la 2G. 1G → 3G commité le 2026-12-11, puis 1G → 4G (même jour, « go » de
  l'utilisateur, mêmes règles) : Diamant, Perle, Platine, HeartGold, SoulSilver ; console « Nintendo DS », lieu « Échange
  Link (PNJ) » (2001). Vers une sauvegarde de Diamant / Perle (version de groupe DP), le jeu d'origine noté est celui que le site
  reconnaît (Perle pour `perle.sav`), sinon SoulSilver (`LearnVersion` : dernier jeu du format), comme depuis la 2G. 1G → 4G commité le 2026-12-11, puis 1G → 5G (même
  jour, « go », mêmes règles) : Noire, Blanche, Noire 2, Blanche 2 ; lieu « Échange Link (PNJ) » (30002), jamais le
  talent caché ; un Pokémon sans surnom prend le nom de l'espèce tel que l'écrit la 5G (« Diglett », plus en capitales).
  1G → 5G commité le 2026-12-11, puis 1G → 6G (même jour, « go », mêmes règles) : X, Y, Rubis Oméga, Saphir Alpha ;
  console « Nintendo 3DS », lieu « Échange Link (PNJ) » (30001), pays et région de la console d'arrivée. 1G → 6G commité
  le 2026-12-11, puis 1G → 7G (même jour) : Soleil, Lune, Ultra-Soleil, Ultra-Lune **et Let's Go**. Choix de
  l'utilisateur : **règles du site**, comme depuis la 2G, alors qu'un vrai chemin existe (Rouge / Bleu / Jaune en Console
  virtuelle de la 3DS, Poké Transporter : 3 IV parfaits, talent caché, légal ; PKHeX sait le faire) ; avertissement « seule
  la Console virtuelle de la 3DS y mène ». Let's Go comme depuis la 2G : toutes les espèces de la 1G y sont, attaques que
  l'espèce y apprend (les autres oubliées, listées dans la confirmation), avertissement de Pokémon GO. 1G → 7G commité
  le 2026-12-11, puis 1G → 8G (même jour, « go », règles de 2G → 8G) : Épée, Bouclier, Diamant Étincelant, Perle
  Scintillante, Légendes Arceus ; traceur HOME, espèce absente du jeu grisée (Chétiflor, Paras, Racaillou… de bleu.sav
  vers Épée ; à Hisui, Arcanin de Kanto aussi : seule la forme de Hisui y existe), attaques que le jeu n'a plus
  oubliées, Poké Ball de Hisui dans Légendes Arceus ; Diamant Étincelant a toutes les espèces de la 1G. 1G → 8G commité
  le 2026-12-11, puis 1G → 9G (même jour, « go », règles de 2G → 9G) : Écarlate, Violet (pas Légendes Z-A) ; type
  Téracristal donné par PKHeX (l'un des types de l'espèce : Fée pour Rondoudou), niveau d'obéissance = niveau de
  rencontre. La 1G a alors toutes ses cibles (sauf Z-A) ; le sens inverse viendra plus tard.
  Carte suivante (2026-12-18, « transfert descendant ») : **2G → 1G d'abord** (puis vers la 1G depuis la 3G, 4G… une
  génération source à la fois, même cycle : validée et commitée par l'utilisateur entre deux) ; sources Or, Argent,
  Cristal ; cibles Rouge, Bleu, Vert, Jaune, par le Time Capsule (`GenerationTransfer.ToGen1` : conversion de PKHeX
  `PK2 → PK1`). Choix de l'utilisateur (formulaires) : **attaques de la 2G oubliées** (numéro > 165, « comme le transfert
  montant » : `KeepsAllMoves` vrai aussi de la 2G vers la 1G, toutes les autres gardées même si l'espèce ne les apprend
  pas en 1G ; s'il ne reste rien, dernières attaques apprises par niveau en 1G ; PKHeX les retire déjà en silence) ;
  **objet tenu rendu au sac de la 2G** (`KeepsHeldItemOf` faux vers la 1G, `HeldItemIn` (2, 1) = 0) : **taux de capture
  0**, il ne tiendra rien s'il revient en 2G (la conversion de PKHeX copie l'objet dans cet octet ; il n'y est plus).
  Lettre refusée (`Gen2MailRefusal`) ; objet que le sac du site ne connaît pas (ADN Berzerk, Ruban à Pois… sans numéro
  national) refusé, « retire-le d'abord dans le jeu » (`HoldsLostItem`, `LostItemRefusal(pk, to)` ; un numéro au-delà
  de la liste de PKHeX, qui en a 255 : « objet n°255 »). **Même règle
  partout** : retrait du stockage interne et GTS (objet tenu : « Objet tenu absent de ce jeu : X. », pas de sac où le
  rendre), échanges (Time Capsule : voir `multijoueurs.md`). Japonais ↔ non japonais et Or / Argent coréens refusés
  (`KoreanWithoutTimeCapsule` dans les deux sens, `TimeCapsuleRegionRefusal`) ; espèce de la 2G grisée (« Ce Pokémon
  n'existe pas dans cette génération (espèce n°X). »). Légal pour PKHeX s'il l'était (sonde : les 3 Pokémon de la 1G
  d'argent.sav ; le Gravalanch, déjà illégal au départ, le reste). Pas d'évolution par échange (Gravalanch reste
  Gravalanch, comme les autres transferts).
  **Souvenir de la 2G** (choix de l'utilisateur, 2026-12-18 : « une ligne en base qui garde les informations du
  Pokémon ») : la 1G perd le bonheur, le Pokérus et les données de capture de Cristal (pour de bon dans le vrai jeu) ;
  le site les garde (`Data/Gen2Memory`, table `Gen2Memories`, une ligne par compte et par empreinte :
  « Souvenirs : à leur propriétaire » dans les règles en bref ; l'empreinte d'un Pokémon Game Boy est la même en 1G et en 2G et ne change ni à l'évolution ni avec
  l'expérience). Écrite à chaque arrivée d'un Pokémon de la 2G en 1G (`Gen2Memories.RecordAsync` : `BankService.CommitAsync`,
  `GtsService` à la récupération et à l'échange direct, `TradeService.WriteAsync`), remplacée à un nouvel envoi ;
  rendue quand il quitte la 1G (vers la 2G, et vers la 3G et après, qui passent par l'étape 2G : `FromGen1` →
  `Gen2Memories.Restore` avant `Gen2Transfer`), puis supprimée. Chargée par `BankService.OpenAsync`
  (`SaveSession.Memories`, `OfOwnerAsync`), `Gen2Memories.OfAsync` pour un échange ou la GTS. Ni les attaques oubliées
  (choix de l'utilisateur : jamais rendues), ni l'objet (au sac). Confirmation : « Gardés par le site, rendus s'il revient
  en 2G : bonheur (200), Pokérus, données de capture. » de la 2G vers la 1G, « Retrouve ce qu'il avait en 2G : … » en
  quittant la 1G (`PendingTransfer.Restored`) ; seulement ce qu'il a vraiment (`Gen2Memories.Describe`).
  2G → 1G commité le 2026-12-18, puis **3G → 2G** (même jour ; puis 3G → 1G, même cycle) : sources Rubis, Saphir,
  Émeraude, Rouge Feu, Vert Feuille (ni Colosseum, ni XD, ni Pokémon Box) ; cibles Or, Argent, Cristal ; **aucun vrai
  jeu** (avertissement « les jeux Game Boy Advance n'échangent pas avec ceux de la Game Boy », illégal pour PKHeX ;
  `Unofficial`). Conversion du site (`Services/Gen3Transfer.cs`, PKHeX ne sait pas). Choix de l'utilisateur
  (formulaire) : **garder l'apparence** : DV = IV ÷ 2 (Attaque Spéciale pour le Spécial), puis les plus proches qui
  gardent, dans l'ordre, chromatique (Défense, Vitesse, Spécial à 10), lettre de Zarbi, sexe (`Gen3Transfer.Dvs`,
  pénalités 10 000 / 1 000 / 100 > écart de 60 au plus) ; un Pokémon monté de la 2G (IV = DV × 2 + 1) retrouve ses DV ;
  pas de femelle chromatique d'une espèce à 87,5 % de mâles en 2G : elle devient mâle, annoncé (« Sera un mâle en 2G :
  … ») ; **EV → expérience de stats EV²** (Spécial : le plus grand des EV d'Attaque et de Défense Spéciales) ; **mêmes
  règles d'attaques et d'objet** : attaques de la 3G (> 251) oubliées, les autres gardées ; leur place
  est vidée dans `Gen3Transfer` avant la copie (numéro sur un octet : Surchauffe, 315, devenait Blizzard, 59, si aucune
  autre attaque ne restait ; corrigé le 2026-12-20, aussi depuis la 4G et la 5G), sinon dernières attaques par niveau ; objet
  gardé s'il existe en 2G (`SaveBag.HeldItemToGen2` : Restes, Baie Oran → « Baie », une CT → celle de la 2G qui apprend
  la même capacité), sinon rendu au sac de la 3G (Bandeau Choix), Lettre refusée (`MailRefusal`) ; au retrait du
  stockage interne, un objet absent de la 2G fait refuser. Gardés : expérience, surnom et dresseur (sosies,
  `Gen2Transfer.TargetText`, lettre accentuée sans accent), ID (sans l'ID secret), bonheur, Pokérus. Refusés : espèce de
  la 3G, œuf, Zarbi « ! » et « ? » (`FormAbsentRefusal`), japonais ↔ non japonais et vers Or / Argent coréens
  (`SaveSession.Gen3RegionRefusal` ; une sauvegarde coréenne n'est même pas proposée : `KoreanWithoutTimeCapsule`).
  **Souvenir de la 3G** (choix de l'utilisateur : « tout rendu ») : le Pokémon de la 3G entier (80 octets, `Data/Gen3Memory`,
  table `Gen3Memories`, une ligne par compte et par empreinte de la 2G, avec le nom reçu en 2G) ; écrit à chaque
  arrivée en 2G (`Gen3Memories.RecordAsync`, mêmes appelants que `Gen2Memories`), rendu quand il quitte la 2G (ou la 1G :
  même empreinte) vers la 3G et après (`GenerationTransfer.FromGen2` → `Gen3Memories.Restore`, puis les règles de la 3G :
  Parc des Amis, Poké Transfer…), puis supprimé. Il garde de la 2G : espèce (évolution), expérience, attaques et PP Plus,
  bonheur, Pokérus, objet, surnom s'il a été renommé (sinon celui de la 3G), et depuis le 2026-12-22 ce qu'il a gagné en
  entraînement (`GameBoyTraining.Gain`). Confirmation : « Gardés par le site, rendus s'il revient en 3G : nature X, talent Y, IV, EV, Ball, rubans et
  lieu de capture. » à l'aller, « Redevient le Pokémon qu'il était en 3G : nature X, talent Y. » au retour
  (`PendingTransfer.Restored3`), sans l'avertissement d'illégalité si tous les Pokémon redeviennent eux-mêmes (sauf
  vers Let's Go). **Jeu d'origine** : le Pokémon arrivé en 2G retient son jeu de la 3G sous son empreinte Game Boy
  (`PokemonOrigins.RecordFromNewerAsync`), sinon la sauvegarde d'Argent prendrait sa place à son enregistrement.
  **Nature affichée** (bug signalé le 2026-12-18 : en 2G, la fiche et les filtres donnaient la nature tirée de
  l'expérience, `PokemonTraits.Nature`, celle d'un transfert sans souvenir) : pour un Pokémon de la 1G ou de la 2G qui a
  un souvenir de la 3G, celle du souvenir, qu'il retrouvera. Fiche : `PokemonOriginService.Gen3NatureAsync` (avec le jeu
  d'origine, par empreinte) ; filtres de « Ma collection » : colonne `Nature` posée par
  `Gen3Memories.ApplyNaturesAsync` à chaque ligne ajoutée (`StoredSaveService.AddPokemonAsync`, dépôts, GTS), et au
  démarrage pour les lignes plus anciennes (`Gen3Memories.FillNaturesAsync`). Test :
  `PokemonOriginTests.Gen3PokemonInSilver_ShowsAndFiltersItsGen3Nature_WithoutAnyAbility`.
  Plus de « sans retour » de la 2G vers la 3G. Piège : deux Pokémon de la 3G du même dresseur, de la même famille et
  aux IV proches peuvent avoir la même empreinte en 2G (pris pour des copies).
  3G → 2G commité le 2026-12-18, puis **3G → 1G** (même jour, « go » ; la 3G a alors ses cibles descendantes) : sources de
  la 3G comme ci-dessus ; cibles Rouge, Bleu, Vert, Jaune. Choix de l'utilisateur : **les deux transferts enchaînés**
  (`GenerationTransfer.Convert` : `Gen3Transfer.Convert` vers un PK2, qui accepte aussi une sauvegarde de 1G pour la
  langue, puis `ToGen1`) : espèces de la 1G seulement, DV gardant chromatique et sexe (pour un passage en 2G ensuite),
  EV², attaques absentes de la 1G oubliées, objet tenu **toujours rendu au sac de la 3G**
  (`HeldItemIn` (_, 1) = 0 ; Lettre refusée ; au retrait du stockage interne : refusé), japonais ↔ japonais seulement,
  avertissement d'arrivée illégale. Souvenir de la 3G (`Gen3Memories.RecordAsync` : PK3 arrivé en 1G ou en 2G) rendu en
  revenant en 3G et après, depuis la 1G (`FromGen1` → `FromGen2`) ou depuis la 2G. **Escale en 2G** (choix de
  l'utilisateur) : de la 1G vers la 2G (transfert, retrait, échanges, GTS : `TradeService.ConvertFor(…, gen3)`), il y
  reprend le bonheur et le Pokérus de son souvenir (`Gen3Memories.RestoreInGen2`, puis le souvenir de la 2G s'il en a
  un, plus récent) ; le souvenir reste jusqu'à la 3G. Confirmation : « Gardés par le site, rendus s'il revient en 3G :
  … » (sans phrase de sexe : la 1G n'en a pas), « Retrouve ce qu'il avait en 3G : bonheur (180), Pokérus. » à l'escale
  (`PendingTransfer.Restored3`, posé dès que la cible est plus récente que la sauvegarde Game Boy ouverte). Plus de
  « sans retour » de la 1G vers la 3G.
  Carte suivante (2026-12-19, « 4G descendante ») : 3G → 1G commité le 2026-12-18, puis **4G → 3G** (puis 4G → 2G, 1G, même
  cycle) : sources Diamant, Perle, Platine, HeartGold, SoulSilver ; cibles Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille
  (ni Colosseum, ni XD, ni Pokémon Box) ; **aucun vrai jeu** (avertissement, `Unofficial`). Conversion du site
  (`Services/Gen4Transfer.cs` : PKHeX ne rend jamais la main vers la 3G). Les deux formats se ressemblent : PID, nature, sexe,
  chromatique, IV, EV, ID secret, langue, concours, marquages, rubans de la 3G (ceux des concours y redeviennent des
  compteurs), bonheur et Pokérus gardés. Choix de l'utilisateur (formulaire) : **Zarbi garde sa lettre** : la 4G la note à
  part, la 3G la lit dans le PID ; il reçoit un autre PID de même nature et de même chromatique (`LetterPid`, hasard fixé par
  le Pokémon), donc une autre empreinte. Changent aussi : talent ajouté en 4G (89 espèces) → le premier de l'espèce en 3G
  (`AbilityBit` : le bit n'est mis que si la 3G a ce second talent) ; Ball après l'Honor Ball → Poké Ball (la 3G n'a que 4
  bits : une Ball de HGSS y deviendrait une autre) ; forme de Deoxys (la 3G ne la note pas, le jeu la décide) ; Mew et
  Deoxys marqués « rencontre fatidique » (sinon ils n'obéissent pas). Attaques > 354 oubliées ; objet tenu sous son numéro de
  la 3G (`SaveBag.HeldItemToGen3`, 231 objets sur 396) sinon rendu au sac de la 4G ; Lettre refusée. Jeu noté : le sien s'il
  est né en 3G, sinon celui d'arrivée, et le site retient le vrai (`PokemonOrigins.RecordFromNewerAsync`, étendu à toute
  descente). Refusés : espèce de la 4G, œuf, Pichu Troizépi, Pokémon coréen (`SaveSession.Gen4KoreanRefusal`), Zarbi
  d'une lettre qui n'existe pas (forme 28 à 31 d'une sauvegarde trafiquée : aucun PID ne la donne, la recherche ne
  finissait jamais ; toute recherche de PID a une fin, `Gen2Transfer.MaxTries`, ou écarte d'abord les valeurs impossibles).
  **Deux souvenirs** dans **une seule table pour la 4G et les suivantes** (`Data/TransferMemory`, table `TransferMemories`, clé
  empreinte là où il est arrivé + génération retenue ; `Services/TransferMemories.cs`) : **4**, le Pokémon de la 4G descendu
  en 3G, qu'il redevient vers la 4G et après (`RestoreGen4`, puis les règles de la 4G), avec ce qu'il a gagné en 3G (espèce,
  expérience, EV, attaques même d'un donneur de capacités de la 3G, bonheur, Pokérus,
  concours, rubans, surnom changé) ; **3**, le Pokémon de la 3G **retenu dès sa montée** en 4G ou plus loin, qui retrouve en
  redescendant son lieu, son niveau et sa Ball de capture (de nouveau légal). `KeyFor` dit lequel sert. Ils **s'enchaînent**
  avec ceux de la Game Boy : 4G → 3G → 2G puis 2G → 4G ou 5G rend le Pokémon de la 4G (l'empreinte cherchée est celle du
  Pokémon de la 3G gardé dans `Gen3Memory`). Piège : `TransferMemories.RecordAsync` s'appelle **avant**
  `Gen2Memories.RecordAsync` et `Gen3Memories.RecordAsync`, dont il lit les souvenirs. Confirmation : « Aura le talent X en 3G. », « Sera dans une Poké
  Ball en 3G. », « Gardés par le site, rendus s'il revient en 4G : … » (seulement ce qui le concerne), « Redevient le Pokémon
  qu'il était en 4G : … », « Retrouve son lieu et son niveau de capture de la 3G. » (`PendingTransfer.Kept`), sans
  l'avertissement d'illégalité quand tous ont un souvenir. `GenerationTransfer.Convert` reçoit tout le passé d'un Pokémon
  dans un seul `PokemonPast` (ex-`GameBoyPast`).
  4G → 3G commité le 2026-12-19, puis **4G → 2G** (même jour ; puis 4G → 1G, même cycle) : cibles Or, Argent, Cristal (jamais
  les coréennes) ; aucun vrai jeu (avertissement). Choix de l'utilisateur : **les deux transferts enchaînés**
  (`GenerationTransfer.FromGen4` : `Gen4Transfer.Convert`, puis `Gen3Transfer.Convert`) ; objet de la 4G cherché
  directement en 2G (`SaveBag.HeldItemToGen2`, 158 objets sur 396, tous connus aussi de la 3G). Refusés en plus : Zarbi
  « ! » et « ? », japonais ↔ non japonais, coréens (`Gen4KoreanToGameBoyRefusal`). **Souvenirs** : les deux lignes sont
  écrites comme s'il s'était arrêté en 3G (`TransferMemories.DescendAsync` : `TransferMemories` sous l'empreinte du Pokémon de
  la 3G par lequel il passe, `Gen4Transfer.Stage`, toujours le même, et `Gen3Memories` avec lui) : tous les chemins de retour
  marchent sans code à eux. Né en 4G, ce Pokémon de passage n'a **pas de jeu d'origine** (`Version` à Any :
  `Gen3Memories.NeverInGen3`) : remonté en 3G, il y prend le jeu d'arrivée, avec l'avertissement d'illégalité et « Aura en 3G
  la nature X, talent Y ; le site garde le reste jusqu'à son retour en 4G. » au lieu de « Redevient… ».
  **Talent affiché** (choix de l'utilisateur, 2026-12-19) : celui que le Pokémon a vraiment dans le jeu où il est : Roucool
  de Perle montre Pieds Confus en 4G, Regard Vif en 3G. **En 2G et en 1G, aucun** (« ? » sur la fiche, absent du filtre
  « Talent »), d'où que vienne le Pokémon, comme celui qui y est né : le talent de son jeu d'origine, montré d'abord, a été
  retiré à sa demande (même jour ; `FillNaturesAsync` l'efface au démarrage des lignes déjà enregistrées). Le site le garde
  quand même et la confirmation du transfert le nomme (« rendus s'il revient en 4G : … talent Pieds Confus »). La nature
  reste la vraie.
  4G → 2G commité le 2026-12-19, puis **4G → 1G** (même jour, « go » ; la 4G a alors toutes ses cibles plus anciennes) :
  cibles Rouge, Bleu, Vert, Jaune ; mêmes règles que 3G → 1G, sans rien de nouveau à choisir : le 4G → 2G puis le Time
  Capsule (`FromGen4` → `FromGen3` → `ToGen1`), attaques > 165 oubliées, objet toujours rendu au sac de la 4G. Les deux
  souvenirs sont écrits et rendus comme depuis la 2G ; à une escale en 2G, bonheur et Pokérus reviennent tout de suite
  (« Retrouve ce qu'il avait en 4G : … », ou « en 3G » s'il s'y est arrêté). Vérifié sur deux vrais Pokémon de `perle.sav` :
  au retour, seules l'attaque oubliée et l'objet rendu au sac diffèrent.
  Carte suivante (2026-12-19, « 5G descendante ») : 4G → 1G commité le 2026-12-19, puis **5G → 4G** (puis 5G → 3G, 2G, 1G, une
  génération cible à la fois, même cycle) : sources Noire, Blanche, Noire 2, Blanche 2 ; cibles Diamant, Perle, Platine,
  HeartGold, SoulSilver ; **aucun vrai jeu** (avertissement, `Unofficial`). Conversion du site (`Services/Gen5Transfer.cs`,
  PKHeX ne sait pas). **Nature** : la 4G n'a aucune case pour elle (PID modulo 25 ; écrire `PK4.Nature` ne change aucun
  octet), la 5G la note à part (octet 0x41) : 24 Pokémon nés en 5G sur 25 en changeraient. Choix de l'utilisateur : la
  nature est gardée par **un autre PID** (`NaturePid` : même nature, sexe, chromatique, talent au bit 0, évolution de
  Chenipotte ; hasard fixé par le Pokémon ; environ 450 essais), **sauf Spinda**, dont les taches viennent du PID : il garde
  le sien et change de nature. PID gardé s'il donne déjà la nature (tout Pokémon venu de la 3G ou de la 4G). Piège : une
  nature ou un sexe impossibles (données trafiquées) feraient tourner la recherche sans fin, ils en sont exclus (test
  `ImpossibleNatureOrSex_AnswersWithoutHanging`). **Talent caché** → le premier de l'espèce ; **Rêve Ball** → Poké Ball ;
  **formes de Platine** (Motisma, Giratina, Shaymin) → la normale dans Diamant / Perle (`IsPlatinumForm`), rendue au retour,
  sauf Giratina, dont la forme suit l'Orbe Platiné (resté au sac) ; **Arceus** : sa forme suit sa Plaque et n'a pas le même
  numéro en 4G (un type « ??? » de plus) et en 5G (`HeldForm`). Attaques > 467 oubliées, objet absent de la 4G (68 des 372 de
  la 5G, 69 pour Perle) rendu au sac. Jeu noté : le sien s'il est né avant la 5G, sinon celui d'arrivée, et le site retient le
  vrai. Lieu « Échange Link (PNJ) » (2001), ou « Parc des Amis » pour un Pokémon né en 3G (alors légal). Refusés : espèce de
  la 5G, œuf ; les coréens passent (la 4G a des jeux coréens).
  **Souvenirs** (`TransferMemories`, même table, sans migration) : **5**, le Pokémon de la 5G descendu, qu'il redevient vers la
  5G et après (`RestoreGen5` : PID, nature, talent caché ou celui de son évolution, forme, Ball, lieu, marque de N) avec ce qu'il a
  gagné depuis ; **4**, aussi, le Pokémon de la 4G **retenu dès sa montée** en 5G ou plus loin, qui retrouve en redescendant lieu,
  date, niveau et Ball (de nouveau légal). Ils **s'enchaînent** (`ChainFor`, ex-`KeyFor` : une liste, lue par
  `PokemonPast.KeptOf(génération)`) : 5G → 4G → 3G, 2G ou 1G, puis tout droit vers la 5G ou plus loin. Un Pokémon né en 5G et
  remonté laisse aussi un souvenir 4 : pas pour son lieu (ignoré à la descente), pour son empreinte. En 2G et en 1G, la nature
  affichée est la sienne, pas celle tirée de l'expérience (`Gen3Memories.NatureOf`) ; aucun talent.
  **PID changé** : les **doublons** regardent aussi l'empreinte d'avant (`TransferMemories.CurrentOfAsync`, appelé par
  `PokemonFingerprint.FindAsync`, à l'aller comme au retour, de proche en proche ; couvre du même coup un Zarbi vers la 3G et un
  Pokémon de la 3G parti en 2G ou en 1G) ; le **suivi des rubans** prend la nouvelle empreinte (`RibbonService.FollowAsync`).
  Confirmation : `ToGen4Notes`. Vérifié dans le navigateur (aller et retour) : un vrai Magnézone de `noire-2.sav` revient
  identique octet pour octet. Tests : `Gen5ToGen4TransferTests`, `TransferPageTests.FromBlack2_IntoPearl_…`.
  5G → 4G commité le 2026-12-19, puis **5G → 3G** (même jour, « Passe à la 3G » ; puis 5G → 2G, 1G, même cycle) : cibles Rubis,
  Saphir, Émeraude, Rouge Feu, Vert Feuille ; aucun vrai jeu. Rien de nouveau à choisir : **les deux transferts enchaînés**
  (`GenerationTransfer.FromGen5` : `Gen5Transfer.Stage`, puis `FromGen4`), mêmes règles à chaque étape (nature par un autre PID
  sauf Spinda, Zarbi par un PID qui donne aussi sa lettre, talent de la 3G, Poké Ball) ; objet cherché directement en 3G
  (`SaveBag.HeldItemToGen3`) ; attaques > 354 oubliées ; coréens refusés (`Gen4KoreanRefusal`).
  **Souvenirs** écrits comme s'il s'était arrêté en 4G (`TransferMemories.DescendAsync` d'un PK5, qui appelle celui d'un PK4) :
  5 sous l'empreinte du Pokémon de la 4G de passage, 4 sous celle du Pokémon de la 3G. Né en 5G, celui de la 4G n'a **pas de
  jeu d'origine** (`Version` à Any : `TransferMemories.NeverInGen4`) : remonté en 4G, il prend le jeu d'arrivée, avec
  l'avertissement et « Aura en 4G la nature X, talent Y ; le site garde le reste jusqu'à son retour en 5G. » En descendant, un
  Pokémon peut rendre deux souvenirs (4 puis 3, `ChainFor`) ; la confirmation ne parle que de celui de la génération d'arrivée
  (`SaveSession.KeptMemory`). Un Pokémon né en 3G monté en 5G, d'un coup ou par la 4G, retrouve son lieu de capture (légal) ;
  né en 4G, il le retrouve à son retour en 4G. Vérifié dans le navigateur : un vrai Smogo de `noire-2.sav` revient identique
  octet pour octet. Tests : `Gen5ToGen3TransferTests`, `TransferPageTests.FromBlack2_IntoFireRed_…`.
  5G → 3G commité le 2026-12-19, puis **5G → 2G** (même jour, « Passe à la 2G » ; puis 5G → 1G, même cycle) : cibles Or, Argent,
  Cristal (jamais les coréennes) ; aucun vrai jeu. Rien de nouveau à choisir : **les trois transferts enchaînés** (`FromGen5` →
  `FromGen4` → `FromGen3`), objet cherché directement en 2G (`SaveBag.HeldItemToGen2`). Refusés : Zarbi « ! » et « ? », japonais ↔
  non japonais, coréens (`Gen4KoreanToGameBoyRefusal`, qui nomme la 4G et la 5G). **Souvenirs** : les trois lignes écrites comme
  s'il s'était arrêté à chaque étape (`Gen3Memories` et les générations 4 et 5 de `TransferMemories`) ; tous les retours marchent,
  tout droit ou pas à pas. Chaque jeu de passage est alors nouveau pour lui ; les phrases « jusqu'à son retour en 5G » et
  « Retrouve ce qu'il avait en 5G » (1G → 2G) nomment la bonne génération par `PendingTransfer.Home` (3, 4 ou 5, d'après ses
  souvenirs). En 2G, nature affichée : celle de la 5G ; aucun talent. Vérifié dans le navigateur : le vrai Smogo de `noire-2.sav`
  revient d'`argent.sav` identique octet pour octet. Tests : `Gen5ToGen2TransferTests`.
  5G → 2G commité le 2026-12-19, puis **5G → 1G** (même jour, « Passe à la 1G » ; la 5G a alors toutes ses cibles plus anciennes) :
  cibles Rouge, Bleu, Vert, Jaune ; mêmes règles que 4G → 1G, sans rien de nouveau à choisir : le 5G → 2G puis le Time Capsule,
  attaques > 165 oubliées, objet toujours rendu au sac de la 5G. Souvenirs écrits et rendus comme depuis la 2G ; à une escale en
  2G, bonheur et Pokérus reviennent tout de suite (« Retrouve ce qu'il avait en 5G : … »). Vérifié dans le navigateur : le vrai
  Smogo de `noire-2.sav` revient de `rouge.sav` identique octet pour octet. Tests : `Gen5ToGen1TransferTests`.
  Carte suivante (2026-12-20, « 6G descendante ») : 5G → 1G commité le 2026-12-19, puis **6G → 5G** (puis 6G → 4G, 3G, 2G, 1G,
  une génération cible à la fois, même cycle) : sources X, Y, Rubis Oméga, Saphir Alpha ; cibles Noire, Blanche, Noire 2,
  Blanche 2 ; **aucun vrai jeu** (avertissement, `Unofficial`). Conversion du site (`Services/Gen6Transfer.cs`, PKHeX ne sait
  pas). **PID** (`Pid`) : la 5G en tire le sexe, le chromatique (écart sous 8, pas 16) et le talent (bit 16), que la 6G note à
  part. Né avant la 6G : celui d'origine, que la 6G garde dans sa **constante de chiffrement** (elle change le PID de ceux dont
  l'écart va de 8 à 15). Né en 6G : le sien s'il convient, sinon un autre (hasard fixé ; Chenipotte garde son évolution, tirée de
  la constante en 6G). La nature a sa propre case dans les deux : gardée sans rien faire. **Spinda** (choix de l'utilisateur) :
  ses taches viennent de la constante en 6G, qui devient son PID ; si le sexe ne va pas, seul l'octet de droite change, du moins
  possible (une tache sur quatre) ; chromatique, il le reste avec d'autres taches. **Noms** : surnom coupé à 10 lettres, dresseur
  à 7 (« Ghalhyus » → « Ghalhyu »). **Talent** absent de la 5G (22 espèces : Battant, Infiltration, Protéen…) : celui du même
  emplacement, caché compris. **Formes** de Noire 2 / Blanche 2 (`IsBlack2Form` : Totémiques, Keldeo
  Décidé) : normales dans Noire / Blanche, rendues au retour. Kyurem Blanc et Noir y sont refusés depuis le 2026-12-22 (« Les mêmes règles partout »). Attaques > 559
  oubliées, 72 objets tenus sur 426 rendus au sac (Méga-Gemmes, Plaque Pixie : Arceus redevient normal). Bonheur : celui du
  dresseur actuel. Lieu « Échange Link (PNJ) » (30002) ; né avant la 6G, il garde le sien (légal).
  **Pikachu Cosplay** (choix de l'utilisateur : « il doit pouvoir aller dans les autres jeux », costume rendu dans Rubis Oméga /
  Saphir Alpha) : normal en 5G, puis partout ailleurs ; son souvenir reste tant qu'il n'a pas remis son costume
  (`ClimbFromGen5Async`, `TransferMemories.Dress`, y compris de X / Y vers Rubis Oméga, même format, et au retrait). 6G → 5G
  commité le 2026-12-20, puis, dans un commit à part (même jour), le **départ direct** de Rubis Oméga vers X, Y, la 7G et après,
  refusé jusque-là : même règle (`Gen6Transfer.WithoutCostume`, retrait et GTS compris) ; le souvenir 6 y est écrit au départ et
  attend son retour de la 7G (7G → 6G, même jour). Sans costume, PKHeX le juge illégal (`EncInvalid`, annoncé dans la confirmation) mais il garde
  ses attaques, celle du costume comprise (Poing Météore…), partout où elles existent (pas dans Let's Go ; règle du 2026-12-20). Les échanges (Échange interne, entre amis, GTS en direct)
  le refusent toujours vers X / Y : ils n'écrivent pas de souvenir, son costume serait perdu.
  **Souvenirs** (`TransferMemories`, sans migration) : **6**, le Pokémon de la 6G descendu (`RestoreGen6`, EV plafonnés à 252) ;
  **5**, aussi, le Pokémon de la 5G **retenu dès sa montée** en 6G ou plus loin : éclat de N, rubans de concours et de combat
  (la 6G n'en garde que le nombre), talent Téméraire des Bargantua bleus de Noire / Blanche, que la 6G change en Tête de Roc
  (`RestoreBeforeGen6`, qui lit aussi les souvenirs 3 et 4 : d'où `DescendingChain`, qui les donne tous depuis la 6G). Un Pokémon
  monté avant le 2026-12-20 n'a pas ce souvenir. Les souvenirs 3 et 4 suivent l'empreinte si le PID change. Confirmation :
  `ToGen5Notes`, `CostumeNotes`. Vérifié dans le navigateur : 24 vrais Pokémon de `rubis-omega.sav` (dont le Pikachu Cosplay)
  reviennent de `noire-2.sav` identiques, aux PP remis au maximum et aux attaques de la 6G près. Tests :
  `Gen6ToGen5TransferTests`, `TransferPageTests.FromOmegaRuby_IntoBlack_…`.
  Pikachu Cosplay commité le 2026-12-20, puis **6G → 4G** (même jour, « Passe à la 4G » ; puis 6G → 3G, 2G, 1G, même cycle) :
  cibles Diamant, Perle, Platine, HeartGold, SoulSilver ; aucun vrai jeu. Rien de nouveau à choisir : **les deux transferts
  enchaînés** (`GenerationTransfer.FromGen6` : `Gen6Transfer.Stage`, puis `FromGen5`). Le Pokémon de la 5G de passage garde son
  objet : il donne sa forme à Arceus (Plaque) et à Giratina. **Spinda** garde ses taches et change de nature (règle de la 5G vers
  la 4G) ; chromatique, ses taches changent de toute façon : son PID est tiré pour donner aussi sa nature (dès la 5G).
  **Souvenirs** écrits comme s'il s'était arrêté en 5G (`DescendAsync` d'un PK6, qui appelle celui d'un PK5) : 6 sous
  l'empreinte du Pokémon de la 5G de passage, 5 sous celle du Pokémon de la 4G. Né en 6G, celui de la 5G n'a **pas de jeu
  d'origine** (`Version` à Any : `TransferMemories.NeverIn`, ex-`NeverInGen4`) : remonté en 5G, il prend le jeu d'arrivée (« Aura
  en 5G la nature X, talent Y ; le site garde le reste jusqu'à son retour en 6G. »). Piège : `!pk.Gen5` ne veut pas dire « né
  avant la 5G » pour ce Pokémon de passage, d'où `Gen5Transfer.BornBefore`. Un Pokémon né en 5G, descendu en 4G puis monté en 6G,
  a un souvenir 4 qui ne sert qu'à son empreinte : ni `FromGen5` ni `SaveSession.KeptMemory` n'y cherchent un lieu de capture.
  Né en 4G et monté en 6G, il retrouve son lieu, sa Ball et ses rubans de concours. Vérifié dans le navigateur : 20 vrais Pokémon
  de `rubis-omega.sav` (dont le Pikachu Cosplay) reviennent de `perle.sav` identiques, aux PP, aux attaques oubliées et à l'objet
  rendu au sac près. Tests : `Gen6ToGen4TransferTests`, `TransferPageTests.FromY_IntoPearl_…`.
  6G → 4G commité le 2026-12-20, puis **6G → 3G** (même jour, « à la 3G » ; puis 6G → 2G, 1G, même cycle) : cibles Rubis, Saphir,
  Émeraude, Rouge Feu, Vert Feuille ; aucun vrai jeu. Rien de nouveau à choisir : **les trois transferts enchaînés**
  (`FromGen6` → `FromGen5` → `FromGen4`), objet cherché directement en 3G (`SaveBag.HeldItemToGen3`), attaques > 354 oubliées,
  coréens refusés (`Gen4KoreanRefusal`). **Souvenirs** 6, 5 et 4 écrits comme s'il s'était arrêté à chaque étape ; tous les retours
  marchent, tout droit ou pas à pas, même après la 2G. Né en 6G, il n'a été ni en 4G, ni en 5G : la phrase « jusqu'à son retour
  en 6G » vient de `PendingTransfer.Home` (`TransferMemories.HomeOf`, qui suit les souvenirs jusqu'à la première génération où il
  a vraiment été), rempli aussi pour un Pokémon de la 3G ou de la 4G qui remonte. Un Pokémon né en 3G et monté en 6G retrouve son
  lieu de capture (légal). Vérifié dans le navigateur : 26 vrais Pokémon de `rubis-omega.sav` (dont le Pikachu Cosplay) reviennent
  de `rouge-feu.sav` identiques, aux PP, aux attaques oubliées et à l'objet rendu au sac près. Tests : `Gen6ToGen3TransferTests`,
  `TransferPageTests.FromY_IntoFireRed_…`.
  6G → 3G commité le 2026-12-20, puis **6G → 2G** (même jour, « à la 2G » ; puis 6G → 1G, même cycle) : cibles Or, Argent,
  Cristal (jamais les coréennes) ; aucun vrai jeu. Rien de nouveau à choisir : **les quatre transferts enchaînés** (`FromGen6` →
  `FromGen5` → `FromGen4` → `FromGen3`), objet cherché directement en 2G (`SaveBag.HeldItemToGen2`), attaques > 251 oubliées,
  mêmes refus que depuis la 5G (Zarbi « ! » et « ? », japonais ↔ non japonais, coréens). **Souvenirs** 6, 5 et 4, et celui de
  `Gen3Memories`, écrits comme s'il s'était arrêté à chaque étape ; tous les retours marchent, par la 1G compris. La
  confirmation (`ToGameBoyNotes`) dit aussi les noms coupés et le costume d'un Pikachu Cosplay. Bonheur gardé : celui du dresseur
  actuel (dans la 6G, un Pokémon reçu d'un autre dresseur repart de la valeur de base). Vérifié dans le navigateur : les 11
  Pokémon de la boîte 1 de `rubis-omega.sav` qui existent en 2G (dont le Pikachu Cosplay) reviennent d'`argent.sav` identiques, aux
  PP et aux attaques oubliées près. Tests : `Gen6ToGen2TransferTests`.
  6G → 2G commité le 2026-12-20, puis **6G → 1G** (même jour, « à la 1G » ; la 6G a alors toutes ses cibles plus anciennes) :
  cibles Rouge, Bleu, Vert, Jaune ; mêmes règles que 5G → 1G, sans rien de nouveau à choisir : le 6G → 2G puis le Time Capsule,
  attaques > 165 oubliées, objet toujours rendu au sac de la 6G. Souvenirs écrits et rendus comme depuis la 2G ; à une escale en
  2G, bonheur et Pokérus reviennent tout de suite. Vérifié dans le navigateur : les 10 Pokémon de la boîte 1 de `rubis-omega.sav`
  qui existent en 1G (dont le Pikachu Cosplay) reviennent de `rouge.sav` identiques, aux PP et aux attaques oubliées près. Tests :
  `Gen6ToGen1TransferTests`.
  Carte suivante (2026-12-20, « 7G descendante ») : 6G → 1G commité le 2026-12-20, puis **7G → 6G** (puis 7G → 5G, 4G, 3G, 2G, 1G,
  une génération cible à la fois, même cycle : essai de l'utilisateur, son commit, la suivante) : sources Soleil, Lune, Ultra-Soleil,
  Ultra-Lune **et Let's Go** ; cibles X, Y, Rubis Oméga, Saphir Alpha ; **aucun vrai jeu** (avertissement, `Unofficial`).
  Conversion du site (`Services/Gen7Transfer.cs`, PKHeX ne sait pas) : le PK7 est un PK6 à quelques octets près (0xDE :
  entraînement ultime / terrain de la 4G, 0x16-0x17 : marquages / sac d'entraînement, 0x35-0x36 : rubans d'Alola), copié puis
  corrigé ; PID et empreinte ne changent pas. Choix de l'utilisateur (formulaires) :
  **formes de la 7G grisées** (`HasNewForm` : Alola, Dominants, Pikachu à casquette dont les numéros sont ceux du Cosplay, Amphinobi
  Synergie, Zygarde ; Pikachu et Évoli Partenaires) ; **entraînement ultime → vrais IV à 31** en 6G (la Puissance Cachée peut
  changer), les vrais IV reviennent en 7G ; **cristal Z tenu : il disparaît**, vers la 8G, la 9G et Let's Go aussi
  (`LosesZCrystal` : le Pokémon en tient une copie, numéros 776 et suivants, l'original reste dans sa poche ; Arceus perd la forme
  qu'il en tirait) ; **Pokémon chinois grisés** (`ChineseRefusal`). Talent absent de la 6G (17 espèces, Ectoplasma…) : celui du même
  emplacement ; Ultra Ball des Ultra-Chimères : Poké Ball. Né en 7G ou sur la Console virtuelle : jeu d'arrivée, lieu 30001
  (« Échange Link (PNJ) » en 6G ; 30002 en 5G) ; né avant : les siens, légal.
  **Let's Go** : ses EV (0 pour un Pokémon qui y est né), bonbons gardés ; région de la console de la sauvegarde d'arrivée ; il a un talent, même si le jeu ne le montre
  pas. Détour **permis** par la 6G vers Ultra-Soleil : il y retrouve ses vrais IV et son entraînement (`RestoreTraining`), ses bonbons
  attendent Let's Go ; en 8G et après, il redevient celui de Let's Go. Un Pokémon de la 6G allé dans Let's Go retrouve sa Ball,
  ses concours et ses souvenirs (`RestoreGen6(PB7, …)`) ; d'Ultra-Soleil vers Let's Go, le retour existe par la 6G (« Pas de retour
  direct »).
  **Souvenirs** (sans migration) : **7**, le Pokémon de la 7G descendu (`RestoreGen7`) ; **70** (`TransferMemories.LetsGo`), celui de
  Let's Go, à part car un Pokémon peut avoir les deux ; **6**, aussi, le Pokémon de la 6G **retenu dès sa montée** (costume, sac
  d'entraînement, souvenir du dresseur ; un Pikachu Cosplay remet son costume en revenant de la 7G dans Rubis Oméga). À la descente de la
  6G vers la 5G, seuls les souvenirs d'avant la 6G suivent l'empreinte : celui de la 7G reste sous celle de la 6G. Bonheur : en 6G et en
  7G, chaque dresseur a le sien (`RegainWithFriendships`). Confirmation : `ToGen6Notes`. Vérifié dans le navigateur : 22 vrais
  Pokémon de `ultra-soleil.sav` reviennent de `y.sav` identiques, aux PP près ; un Bulbizarre de Let's Go fait Y, Ultra-Soleil, Let's Go
  et retrouve ses bonbons. Pas de vraie sauvegarde Let's Go : fabriquée. Tests : `Gen7ToGen6TransferTests`,
  `TransferPageTests.FromUltraSun_IntoY_…`, `FromLetsGo_IntoY_…`.
  7G → 6G commité le 2026-12-20, puis **7G → 5G** (même jour, « Passe à la 5G » ; puis 7G → 4G, 3G, 2G, 1G, même cycle) : mêmes
  sources (Let's Go compris), cibles Noire, Blanche, Noire 2, Blanche 2 ; aucun vrai jeu. Rien de nouveau à choisir : **les deux
  transferts enchaînés** (`GenerationTransfer.DownFromGen7` : `Gen7Transfer.Stage`, puis `FromGen6`), mêmes refus. Le Pokémon de la
  6G de passage garde son objet, sauf un objet de la 7G ; né en 7G, il n'a **pas de jeu d'origine** (`Version` à Any), d'où
  `Gen6Transfer.BornBefore` à la place de « pas né en 6G ». **Souvenirs** écrits comme s'il s'était arrêté en 6G
  (`DescendFromGen7Async`, qui appelle celui d'un PK6) : 7 (ou 70) sous l'empreinte du Pokémon de la 6G de passage, 6 sous celle du
  Pokémon de la 5G. Remonté en 6G, il y arrive pour la première fois (« Aura en 6G la… ; le site garde le reste jusqu'à son retour en
  7G », ou « dans Let's Go » : `PendingTransfer.Home` peut valoir 70, `HomeName`) ; une étape sans jeu d'origine n'est pas retenue à la
  montée. Un Pokémon de Let's Go prend la région de la console de la sauvegarde où il arrive (`Gen7Transfer.SetConsole`), même
  par la 5G. Vérifié dans le navigateur : 19 vrais Pokémon de `ultra-soleil.sav` et un Bulbizarre de Let's Go reviennent de
  `noire-2.sav` identiques, aux PP et aux attaques oubliées près. Tests : `Gen7ToGen5TransferTests`,
  `TransferPageTests.FromUltraSunAndLetsGo_IntoBlack2_…`.
  7G → 5G commité le 2026-12-20, puis **7G → 4G** (même jour, « Passe à la 4G » ; puis 7G → 3G, 2G, 1G, même cycle) : mêmes
  sources, cibles Diamant, Perle, Platine, HeartGold, SoulSilver ; aucun vrai jeu. Rien de nouveau à choisir : **les trois
  transferts enchaînés** (`DownFromGen7` → `FromGen6` → `FromGen5`), mêmes refus. **Souvenirs** 7 (ou 70), 6 et 5 écrits comme s'il
  s'était arrêté à chaque étape ; tous les retours marchent, tout droit ou pas à pas. Un Pokémon né en 4G et monté en 7G retrouve son
  lieu, sa Ball et son terrain de rencontre (légal) ; né en 6G ou en 7G, les souvenirs de la 3G à la 5G ne sont que des passages : ils ne
  servent pas à redescendre (`TransferMemories.UsesOlder`). Vérifié dans le navigateur : 17 vrais Pokémon de `ultra-soleil.sav` et un
  Bulbizarre de Let's Go reviennent de `perle.sav` identiques, aux PP et aux attaques oubliées près. Tests :
  `Gen7ToGen4TransferTests`, `TransferPageTests.FromUltraSun_IntoPearl_…`.
  7G → 4G commité le 2026-12-20, puis **7G → 3G** (même jour, « Passe à la 3G » ; puis 7G → 2G, 1G, même cycle) : mêmes sources,
  cibles Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille ; aucun vrai jeu. Rien de nouveau à choisir : **les quatre transferts
  enchaînés** (`DownFromGen7` → `FromGen6` → `FromGen5` → `FromGen4`), mêmes refus, et les Pokémon coréens (`Gen4KoreanRefusal`). Objet
  tenu sous son numéro de la 3G (`SaveBag.HeldItemToGen3`), sinon rendu au sac de la 7G. **Souvenirs** 7 (ou 70), 6, 5 et 4 écrits comme
  s'il s'était arrêté à chaque étape ; tous les retours marchent, tout droit, pas à pas ou après la 2G. Né en 3G et monté en 7G ou dans
  Let's Go, il retrouve son lieu de capture. Vérifié dans le navigateur : 26 vrais Pokémon de `ultra-soleil.sav` et un Ectoplasma
  fabriqué reviennent de `rouge-feu.sav` identiques, aux PP, aux attaques oubliées et à l'objet rendu au sac près ; un Bulbizarre de
  Let's Go (fabriqué) fait Rouge Feu, Perle, Let's Go et retrouve ses bonbons. Tests : `Gen7ToGen3TransferTests`,
  `TransferPageTests.FromUltraSunAndLetsGo_IntoFireRed_…`.
  7G → 3G commité le 2026-12-20, puis **7G → 2G** (même jour, « Passe à la 2G » ; puis 7G → 1G, même cycle) : mêmes sources, cibles
  Or, Argent, Cristal (jamais les coréennes) ; aucun vrai jeu. Rien de nouveau à choisir : **les cinq transferts enchaînés** (`DownFromGen7` →
  … → `FromGen3`), mêmes refus que depuis la 6G (Zarbi « ! » et « ? », japonais ↔ non japonais, coréens). L'entraînement ultime vaut de
  vrais IV à 31, donc des DV à 15 (ajustés pour garder l'apparence) ; né dans Let's Go, sans EV : expérience de stats à 0. **Souvenirs** 7 (ou
  70), 6, 5 et 4, et celui de la 3G (`Gen3Memories`), écrits comme s'il s'était arrêté à chaque étape ; tous les retours marchent, par la
  1G aussi. **Confirmation** : l'entraînement ultime et les bonbons annoncés (`TrainingInGameBoy` ; PV et Défense Spéciale, sans DV à
  eux, non cités), Let's Go nommé (« n'envoie ses Pokémon que vers Pokémon HOME, pas vers la Game Boy »), « Retrouve ce qu'il avait dans
  Let's Go » à l'escale en 2G (`HomeName`). Vérifié dans le navigateur : 21 vrais Pokémon de `ultra-soleil.sav` et un Ectoplasma fabriqué
  reviennent d'`argent.sav` identiques, aux PP et aux attaques oubliées près ; un Bulbizarre de Let's Go (fabriqué) fait Argent, Rouge
  Feu, Let's Go et retrouve ses bonbons. Tests : `Gen7ToGen2TransferTests`.
  7G → 2G commité le 2026-12-20, puis **7G → 1G** (même jour, « Passe à la 1G » ; la 7G a alors toutes ses cibles plus anciennes) :
  cibles Rouge, Bleu, Vert, Jaune ; aucun vrai jeu. Rien de nouveau à choisir : le 7G → 2G puis le Time Capsule (`FromGen3` →
  `ToGen1`), attaques > 165 oubliées (aucune restante : les dernières apprises par niveau en 1G, gardées au retour), objet toujours
  rendu au sac, **sauf un cristal Z**, qui disparaît (bug corrigé : `KeepsHeldItemOf` le rendait au sac, la 1G ne tenant rien ; test
  `HeldZCrystal_Disappears_WithoutBeingReturned`). Mêmes souvenirs que vers la 2G ; à une escale en 2G, « Retrouve ce qu'il avait en
  7G » ou « dans Let's Go ». Vérifié dans le navigateur : 12 vrais Pokémon de `ultra-soleil.sav` et un Ectoplasma fabriqué reviennent de
  `rouge.sav` identiques, aux PP et aux attaques oubliées près ; un Bulbizarre de Let's Go (fabriqué) fait Rouge, Argent, Let's Go et
  retrouve ses bonbons ; un Taupiqueur de Rouge fait Ultra-Soleil et revient identique. Tests : `Gen7ToGen1TransferTests`.
  Consigne suivante (2026-12-21, « 8G descendante ») : 7G → 1G commité, puis **8G → 7G** (puis 8G → 6G, 5G, 4G, 3G, 2G, 1G, une
  génération cible à la fois, même cycle : essai de l'utilisateur, son commit, la suivante) : sources Épée, Bouclier, Diamant
  Étincelant, Perle Scintillante, Légendes Arceus ; cibles Soleil, Lune, Ultra-Soleil, Ultra-Lune **et Let's Go** (seule cible de
  Meltan et de Melmetal) ; **aucun vrai jeu** (avertissement, `Unofficial`). Conversion du site (`Services/Gen8Transfer.cs`, PKHeX ne
  sait pas : `NoTransferRoute`) : les trois formats (PK8, PB8, PA8) n'ont pas les octets du PK7, champs copiés un à un ; PID et empreinte
  ne changent pas. Choix de l'utilisateur (formulaire) : **menthe → vraie nature** (`StatAlignment` pour PKHeX, l'ancien
  `StatNature`) ; **formes de Galar et de Hisui grisées** (et Pikachu casquette Monde), sauf **Dialga et Palkia Originels**, normaux en
  7G ; **Balls de Hisui → celle du même nom** (Poké, Super, Hyper, Masse), les autres (et l'Étrange Ball) → Poké Ball ; Let's Go n'a que la
  Poké, la Super, l'Hyper, la Master et l'Honor Ball. Talent absent (Gaz Inhibiteur et Puanteur de Smogo et Smogogo) : celui du même
  emplacement. Né en 8G ou dans Pokémon GO (et né dans Let's Go, vers Soleil à Ultra-Lune) : jeu d'arrivée, lieu 30001 ; né avant : les
  siens, légal. **Let's Go** : EV (depuis le 2026-12-22), taille et poids gardés.
  **Souvenirs** (sans migration) : **8** (Épée / Bouclier), **81** (Légendes Arceus) et **82** (Diamant Étincelant / Perle
  Scintillante), le Pokémon de la 8G descendu (`Gen8Keys`, `FormatOf` donne la vraie génération ; un par jeu depuis la 9G → 8G, voir plus
  bas) ; dans un autre jeu de la 8G ou en 9G, il redevient celui du souvenir, puis PKHeX le convertit (`RestoreGen8`, `UpFromGen7`), aussi droit depuis la 6G et
  avant. **7** et **70** aussi, le Pokémon de la 7G ou de Let's Go **retenu dès sa montée** en 8G (région de la console, affection,
  bonbons) : il le redevient en redescendant, avec la nature, l'entraînement ultime, le talent et les marquages de la 8G
  (`KeepWhatGen8Changed`). Venu de Let's Go, le Pokémon de la 8G garde ses EV et ses concours. Les formes changées sans objet dans
  Légendes Arceus (Dialga, Palkia, Giratina, Arceus) ne reviennent que là (`ChangesFormWithoutItem`). Confirmation : `FromGen8Notes`.
  Vérifié dans le navigateur : 25 vrais Pokémon d'`epee.sav` reviennent d'Ultra-Soleil (dont 5 par Y, droit en 8G) identiques, au
  traceur HOME près, et légaux ; 6 de Légendes Arceus (fabriqués) de même ; 5 de Let's Go font Épée et reviennent identiques. Pas de
  vraie sauvegarde de Diamant Étincelant ni de Légendes Arceus. Tests : `Gen8ToGen7TransferTests`,
  `TransferPageTests.FromSword_IntoUltraSun_…`, `FromLegendsArceus_IntoLetsGo_…`.
  8G → 7G commité le 2026-12-21, puis **8G → 6G** (même jour, « passe à la 6G » ; puis 8G → 5G, 4G, 3G, 2G, 1G, même cycle) : mêmes
  sources, cibles X, Y, Rubis Oméga, Saphir Alpha ; aucun vrai jeu. Rien de nouveau à choisir : **les deux transferts enchaînés**
  (`GenerationTransfer.DownFromGen8` : `Gen8Transfer.Stage`, puis `DownFromGen7`), refus des deux (Galar et Hisui, puis Alola,
  casquettes et Pokémon chinois). Le Pokémon de la 7G de passage garde son objet, sauf un objet de la 8G ; né en 8G, il n'a **pas de jeu
  d'origine** (`Version` à Any). **Souvenirs** écrits comme s'il s'était arrêté en 7G (`DescendFromGen8Async`, qui appelle celui de la
  7G) : 8 (81 ou 82) et 7 sous la même empreinte, le PID ne changeant pas. Remonté en 7G, il y arrive pour la première fois (« Aura en
  7G la… ; le site garde le reste jusqu'à son retour en 8G ») ; une étape n'est pas retenue à la montée (`ClimbFromGen7Async`).
  Un Pokémon de la 6G monté **droit** en 8G retrouve en redescendant (6G ou 7G) sa région de console, son affection et ses souvenirs, que
  la 8G oublie : `KeptInGen7` part de son souvenir de la 6G, converti comme par Pokémon Bank. Confirmation : `FromGen8Notes`, avec les
  IV à 31 (`RealIvs`). Vérifié dans le navigateur : 24 vrais Pokémon d'`epee.sav` reviennent de `y.sav` identiques (dont 6 par
  Ultra-Soleil), au traceur HOME près, et légaux ; 5 de Légendes Arceus (fabriqués) de même. Tests : `Gen8ToGen6TransferTests`,
  `TransferPageTests.FromSword_IntoY_…`.
  8G → 6G commité le 2026-12-21, puis **8G → 5G** (même jour, « fais la 5G » ; puis 8G → 4G, 3G, 2G, 1G, même cycle) : mêmes sources,
  cibles Noire, Blanche, Noire 2, Blanche 2 ; aucun vrai jeu. Rien de nouveau à choisir : **les trois transferts enchaînés**
  (`DownFromGen8` → `DownFromGen7` → `FromGen6`), refus des trois. **Souvenirs** 8 (81 ou 82), 7 et 6 écrits comme s'il s'était arrêté à
  chaque étape ; le PID peut changer en arrivant en 5G (sexe, talent, chromatique), le 6 est donc sous l'empreinte de la 5G. Remonté en 6G ou
  en 7G, il y arrive pour la première fois. Confirmation : `FromGen8Notes`, avec les noms coupés, le PID et les taches de Spinda
  (`BeforeGen7Changes` ; `PidAndNames`, `SpindaSpots` et `KeepsItsPlace` servent aussi depuis la 6G et la 7G). Vérifié dans le navigateur :
  23 vrais Pokémon d'`epee.sav` reviennent de `noire-2.sav` identiques (dont 6 par Y), au traceur HOME et aux attaques oubliées près, et
  légaux ; 5 de Légendes Arceus (fabriqués) de même. Tests : `Gen8ToGen5TransferTests`, `TransferPageTests.FromSword_IntoBlack2_…`.
  8G → 5G commité le 2026-12-21, puis **8G → 4G** (même jour, « fais la 4G » ; puis 8G → 3G, 2G, 1G, même cycle) : mêmes sources, cibles
  Diamant, Perle, Platine, HeartGold, SoulSilver ; aucun vrai jeu. Rien de nouveau à choisir : **les quatre transferts enchaînés**
  (`DownFromGen8` → `DownFromGen7` → `FromGen6` → `FromGen5`), refus des quatre. **Souvenirs** 8 (81 ou 82), 7, 6 et 5 écrits comme s'il
  s'était arrêté à chaque étape. **Spinda** : la 4G tire sa nature du PID de ses taches, menthe ou pas ; la confirmation le dit au lieu de
  parler de sa menthe (`NatureOrMint`), et il retrouve nature et menthe en 8G. Un Pokémon de la 4G monté droit en 8G retrouve son lieu de
  capture en redescendant. Vérifié dans le navigateur : 14 vrais Pokémon d'`epee.sav` reviennent de `perle.sav` identiques (dont 5 par
  Noire 2), au traceur HOME et aux attaques oubliées près, et légaux ; 4 de Légendes Arceus (fabriqués) de même. Tests :
  `Gen8ToGen4TransferTests` (dont le suivi des rubans, vers la 5G aussi), `TransferPageTests.FromSwordAndDiamond_IntoPearl_…`.
  8G → 4G commité le 2026-12-21, puis **8G → 3G** (même jour, « fais la 3G » ; puis 8G → 2G, 1G, même cycle) : mêmes sources, cibles
  Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille ; aucun vrai jeu. Rien de nouveau à choisir : **les cinq transferts enchaînés**
  (`DownFromGen8` → … → `FromGen4`), refus des cinq, Pokémon coréens compris (`Gen4KoreanRefusal`) ; objet traduit en numéro de la 3G
  (`HeldItemToGen3`), Zarbi garde sa lettre, Deoxys prend la forme du jeu (`FormOfGen8`). **Souvenirs** 8 (81 ou 82), 7, 6, 5 et 4, puis
  celui de la 3G s'il va en 2G ou en 1G. Vérifié dans le navigateur : 12 vrais Pokémon d'`epee.sav` reviennent de `rouge-feu.sav`
  identiques (dont 4 par Perle), au traceur HOME et aux attaques oubliées près, et légaux ; 2 de Légendes Arceus (fabriqués) de même.
  Tests : `Gen8ToGen3TransferTests`, `TransferPageTests.FromSwordAndDiamond_IntoFireRed_…`.
  8G → 3G commité le 2026-12-21, puis **8G → 2G** (même jour, « fais la 2G » ; puis 8G → 1G, même cycle) : mêmes sources, cibles Or,
  Argent, Cristal ; aucun vrai jeu. Rien de nouveau à choisir : **les six transferts enchaînés** (`DownFromGen8` → … → `FromGen3`), refus
  des six : jamais vers Or / Argent coréens, ni entre une cartouche japonaise et une non japonaise ; objet traduit en numéro de la 2G
  (`HeldItemToGen2`). **Souvenirs** 8 (81 ou 82), 7, 6, 5 et 4, et celui de la 3G ; la fiche du Pokémon montre la nature de sa menthe,
  devenue la vraie dès la 7G. Confirmation : `ToGameBoyNotes`, avec la menthe et ce que seule la 8G connaît (`OnlyInGen8`). Vérifié dans
  le navigateur : 9 vrais Pokémon d'`epee.sav` reviennent d'`argent.sav` identiques (dont 3 par Perle), au traceur HOME et aux attaques
  oubliées près, et légaux ; 2 de Légendes Arceus (fabriqués) de même. Tests : `Gen8ToGen2TransferTests`.
  8G → 2G commité le 2026-12-21, puis **8G → 1G** (même jour, « fais la 1G » ; la 8G a alors toutes ses cibles plus anciennes) : cibles
  Rouge, Bleu, Vert, Jaune ; aucun vrai jeu. Rien de nouveau à choisir : le 8G → 2G puis le Time Capsule (`FromGen3` → `ToGen1`), attaques
  > 165 oubliées (aucune restante : les dernières apprises par niveau en 1G, gardées au retour), objet toujours rendu au sac. Mêmes
  souvenirs que vers la 2G ; à une escale en 2G, « Retrouve ce qu'il avait en 8G ». Vérifié dans le navigateur : 8 vrais Pokémon
  d'`epee.sav` reviennent de `rouge.sav` identiques (dont 3 par Argent), au traceur HOME et aux attaques oubliées près, et légaux ;
  Légendes Arceus et Diamant Étincelant par les tests seulement. Tests : `Gen8ToGen1TransferTests`.
  Consigne suivante (2026-12-21, « 9G descendante ») : 8G → 1G commité, puis **9G → 8G** (puis 9G → 7G, 6G… 1G, une génération cible à
  la fois, même cycle : essai de l'utilisateur, son commit, la suivante) : sources Écarlate, Violet (**pas Légendes Z-A**, à part) ;
  cibles Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes Arceus. **HOME le fait en vrai** : pas d'avertissement, le
  Pokémon arrive légal. Conversion de PKHeX, avec les règles du site (`Services/Gen9Transfer.cs`) : œufs, espèces et formes absentes
  grisés (Paldea ; Hisui hors de Légendes Arceus) ; menthe gardée ; talent absent (Incisif de Gallame) : celui du même emplacement ;
  Ball de Hisui : Poké Ball dans Épée / Bouclier seulement (choix : comme PKHeX) ; **Dialga et Palkia Originels** normaux hors de
  Légendes Arceus, **aussi depuis Légendes Arceus** vers les autres jeux (`UpFromGen8`, refusés avant). Forme liée à un objet
  (`HeldForm`) : celle de l'objet encore tenu à l'arrivée. **CT tenue** : rendue au sac entre Écarlate / Violet et Diamant Étincelant,
  dans les deux sens (`SaveBag.HoldsMachineOfAnotherMove` : mêmes numéros, autres capacités).
  **Souvenirs** (sans migration) : **9**, le Pokémon de la 9G descendu (`RestoreGen9` : type Téracristal, talent, Ball, lieu de
  capture) ; menthe, entraînement ultime, marquages et emplacement du talent changés en 8G restent (`KeepWhatChanged`). **8, 81 ou 82**
  aussi, le Pokémon de la 8G **retenu dès sa montée** (Gigamax, niveau Dynamax, Baron, niveaux d'effort). Il ne sert que dans **son**
  jeu ; dans un autre de la 8G, on part du Pokémon de la 9G (parti du souvenir d'Épée, il arrivait dans Légendes Arceus avec la Poké
  Ball d'Épée : vu dans le navigateur).
  **Un souvenir par jeu de la 8G** (demande de l'utilisateur, même jour : « un Pokémon doit récupérer son niveau de Dynamax en revenant
  dans Épée et Bouclier » ; avant, un seul à la fois, et un Pokémon de raid revenait à 0, illégal pour PKHeX). Chaque jeu quitté laisse le
  sien (8, 81, 82), **aussi d'un jeu de la 8G à un autre** (`EnterSwitchGameAsync`), supprimé seulement au retour dans ce jeu : niveau
  Dynamax et facteur Gigamax dans Épée / Bouclier, Baron, niveaux d'effort et Ball de Hisui dans Légendes Arceus, quels que soient les
  jeux traversés. En remontant de la 7G, le plus récent (`RecordedAt`) dit ce qu'il était en 8G, puis celui du jeu d'arrivée s'ajoute
  (`LatestSteps`, `UpFromGen8`). Confirmation : « Gardés par le site, rendus s'il revient dans Épée / Bouclier : … »
  (`BetweenGen8Notes`, `WaitingInGen8`).
  Piège : HOME met la taille cachée (`HeightScalar`) à celle que le jeu montre (`Scale`) ; sans cela, un Pokémon d'Écarlate qui en
  revient est illégal (`StatIncorrectScaleValue`).
  Bug corrigé au passage : **seize espèces dont Légendes Arceus n'a que la forme de Hisui** (Caninos, Voltorbe, Typhlosion, Zorua,
  Bargantua blanc…) étaient refusées partout, retrait et GTS compris : `SaveSession.HasSpecies` regarde toutes les formes.
  Vérifié dans le navigateur : 28 vrais Pokémon d'`epee.sav` passent par Écarlate (dont 7 aussi par Légendes Arceus) et reviennent
  identiques, aux attaques oubliées près, et 28 par Légendes Arceus seule (6 avec un niveau Dynamax, rendu) ; les 8 d'`exemple-ecarlate.sav` de même par Épée et Légendes
  Arceus. Pas de vraie sauvegarde d'Écarlate ni de Violet. Tests : `Gen9ToGen8TransferTests`, `TransferPageTests.FromScarlet_IntoSword_…`,
  `FromSword_ThroughScarlet_…`.
  9G → 8G commité le 2026-12-21, puis **9G → 7G** (même jour, « C'est commité » ; puis 9G → 6G, 5G, 4G, 3G, 2G, 1G, même cycle) : mêmes
  sources, cibles Soleil, Lune, Ultra-Soleil, Ultra-Lune **et Let's Go** ; **aucun vrai jeu** (avertissement, `Unofficial`). Rien de
  nouveau à choisir : les règles de la 8G → 7G (`Gen8Transfer.Convert`, qui prend aussi un PK9), **droit en 7G**, sans étape en 8G :
  aucun de ses jeux n'a toutes les espèces d'Écarlate (Plumeline). Paldea et Hisui grisées, menthe → vraie nature, Balls de Hisui → celle
  du même nom, CT tenue rendue au sac, EV gardés dans Let's Go (2026-12-22), où la taille est celle que montre la 9G (`Scale`).
  **Souvenirs** : **9** descendu, ceux de la 8G (8, 81, 82) attendent, 7 et 70 servent. En remontant, le plus récent de la 8G **et** de la
  9G (`SwitchKeys`, `PokemonPast.LastOnSwitch`) dit ce qu'il était ; vers la 8G, un Pokémon parti de la 9G redevient d'abord celui de la
  9G, puis descend comme par HOME (`UpFromGen7` → `Gen9Transfer`) : lieu et jeu d'origine de la 9G, pas d'Ultra-Soleil, et niveau Dynamax
  rendu dans Épée. `EnterSwitchGameAsync` écrit tous les passages entre jeux de la 8G et de la 9G. Vérifié dans le navigateur : 39 vrais
  Pokémon d'`ultra-soleil.sav` reviennent d'Écarlate identiques, aux attaques oubliées et aux PP près ; les 5 d'`exemple-ecarlate.sav` qui y
  vont, de même, aussi par Épée, et légaux. Tests : `Gen9ToGen7TransferTests`, `TransferPageTests.FromScarlet_IntoUltraSun_…`.
  9G → 7G commité le 2026-12-21, puis **9G → 6G** (même jour, « go 6g » ; puis 9G → 5G, 4G, 3G, 2G, 1G, même cycle) : mêmes sources,
  cibles X, Y, Rubis Oméga, Saphir Alpha ; aucun vrai jeu. Rien de nouveau à choisir : **les deux transferts enchaînés**
  (`GenerationTransfer.DownFromGen8`, qui prend aussi un PK9 : `Gen8Transfer.Stage`, puis `DownFromGen7`), refus des deux (Paldea et Hisui,
  puis Alola, casquettes et Pokémon chinois). **Souvenirs** 9 et 7 écrits comme s'il s'était arrêté en 7G ; de Y droit vers Épée, il
  arrive comme par HOME. Confirmation : `FromGen8Notes`. Vérifié dans le navigateur : 34 vrais Pokémon de `y.sav` reviennent d'Écarlate
  identiques, aux attaques oubliées, aux PP et au plaisir de la Poké Récré près ; les 5 d'`exemple-ecarlate.sav` qui y vont reviennent de
  Y par Ultra-Soleil, légaux. Tests : `Gen9ToGen6TransferTests`, `TransferPageTests.FromScarlet_IntoY_…`.
  9G → 6G commité le 2026-12-21, puis **9G → 5G** (même jour, « go 5g » ; puis 9G → 4G, 3G, 2G, 1G, même cycle) : mêmes sources,
  cibles Noire, Blanche, Noire 2, Blanche 2 ; aucun vrai jeu. Rien de nouveau à choisir : **les trois transferts enchaînés**
  (`DownFromGen8` → `DownFromGen7` → `FromGen6`), refus des trois. **Souvenirs** 9, 7 et 6 ; le PID peut changer en 5G (sexe, talent,
  chromatique). Une forme ajoutée par Noire 2 (Keldeo Décidé), normale dans Noire, revient en 9G : la confirmation ne la tait que si
  un objet tenu la donne (`Gen9Transfer.TakesItsFormFromItem`). Vérifié dans le navigateur :
  28 vrais Pokémon de `noire-2.sav` reviennent d'Écarlate identiques, aux attaques oubliées et aux PP près ; les 5
  d'`exemple-ecarlate.sav` qui y vont reviennent de Noire 2 par Y, légaux. Tests : `Gen9ToGen5TransferTests`,
  `TransferPageTests.FromScarlet_IntoBlack_…`.
  9G → 5G commité le 2026-12-21, puis **9G → 4G** (même jour, « go 4g » ; puis 9G → 3G, 2G, 1G, même cycle) : mêmes sources,
  cibles Diamant, Perle, Platine, HeartGold, SoulSilver ; aucun vrai jeu. Rien de nouveau à choisir : **les quatre transferts enchaînés**
  (`DownFromGen8` → `DownFromGen7` → `FromGen6` → `FromGen5`), refus des quatre. **Souvenirs** 9, 7, 6 et 5. Vérifié dans le navigateur :
  12 vrais Pokémon de `perle.sav` reviennent d'Écarlate identiques, aux attaques oubliées et aux PP près ; les 5 d'`exemple-ecarlate.sav`
  qui y vont reviennent de Perle par Noire 2, légaux. Tests : `Gen9ToGen4TransferTests`, `TransferPageTests.FromScarlet_IntoPearl_…`.
  9G → 4G commité le 2026-12-21, puis **9G → 3G** (même jour, « go 3g » ; puis 9G → 2G, 1G, même cycle) : mêmes sources, cibles Rubis,
  Saphir, Émeraude, Rouge Feu, Vert Feuille ; aucun vrai jeu. Rien de nouveau à choisir : **les cinq transferts enchaînés**
  (`DownFromGen8` → … → `FromGen4`), refus des cinq, Pokémon coréens compris (`Gen4KoreanRefusal`) ; objet traduit en numéro de la 3G
  (`HeldItemToGen3`), Deoxys prend la forme du jeu. **Souvenirs** 9, 7, 6, 5 et 4, puis celui de la 3G s'il va en 2G ou en 1G. Vérifié dans
  le navigateur : 13 vrais Pokémon de `vert-feuille.sav` reviennent d'Écarlate identiques, aux attaques oubliées et aux PP près ; les 3
  d'`exemple-ecarlate.sav` qui y vont (Gallame et Dialga sont de la 4G) reviennent de Vert Feuille par Perle, légaux. Tests :
  `Gen9ToGen3TransferTests`, `TransferPageTests.FromScarlet_IntoFireRed_…`.
  9G → 3G commité le 2026-12-21, puis **9G → 2G** (même jour, « go 2g » ; puis 9G → 1G, même cycle) : mêmes sources, cibles Or, Argent,
  Cristal ; aucun vrai jeu. Rien de nouveau à choisir : **les six transferts enchaînés** (`DownFromGen8` → … → `FromGen3`), refus des six :
  jamais vers Or / Argent coréens, ni entre une cartouche japonaise et une non japonaise. **Objet** traduit en numéro de la 2G
  (`HeldItemToGen2`) ; une CT devient celle de la 2G qui apprend la même capacité, d'après la table du **jeu de départ** (celle de la 3G
  servait pour tous : fausse pour Écarlate et pour 9 CT de Diamant Étincelant), sinon elle retourne au sac. **Souvenirs** 9, 7, 6, 5 et 4,
  et celui de la 3G. Confirmation : `ToGameBoyNotes`, avec le type Téracristal. Vérifié dans le navigateur : les 9 vrais Pokémon
  d'`argent.sav` reviennent d'Écarlate identiques, aux attaques oubliées, aux PP et au « × » d'un surnom près (« x » dès la 3G, comme par
  les autres jeux) ; les 3 d'`exemple-ecarlate.sav` qui y vont reviennent d'Argent par Vert Feuille, légaux. Tests :
  `Gen9ToGen2TransferTests`.
  9G → 2G commité le 2026-12-21, puis **9G → 1G** (même jour, « go 1g » ; la 9G a alors toutes ses cibles plus anciennes) : cibles Rouge,
  Bleu, Vert, Jaune ; aucun vrai jeu. Rien de nouveau à choisir : le 9G → 2G puis le Time Capsule (`FromGen3` → `ToGen1`), attaques > 165
  oubliées (aucune restante : les dernières apprises par niveau en 1G), objet toujours rendu au sac. Mêmes souvenirs que vers la 2G ; à
  une escale en 2G, « Retrouve ce qu'il avait en 9G ». Vérifié dans le navigateur : 17 vrais Pokémon de `rouge.sav` reviennent d'Écarlate
  avec leurs DV, leur expérience et leur nom (taux de capture à 0 ; l'entraînement, remis à zéro alors, revient depuis le 2026-12-22) ; les 3
  d'`exemple-ecarlate.sav` qui y vont reviennent de Rouge par Argent, légaux. Tests : `Gen9ToGen1TransferTests`.
  **Let's Go → Soleil à Ultra-Lune** (2026-12-21, demande de l'utilisateur ; la dernière paire, sans question : règles déjà choisies),
  qu'aucun vrai jeu ne fait et que PKHeX ne sait pas faire : comme depuis la 8G (`Gen8Transfer.Convert`, branche `PB7 when to is SAV7` de
  `GenerationTransfer.Convert`). Champs copiés un à un, EV compris (ni concours, ni souvenirs : Let's Go n'en a pas), formes d'Alola
  gardées, Pikachu et Évoli Partenaires (formes 8 et 1) et Meltan / Melmetal grisés, attaques de partenaire (après 728) oubliées ;
  né dans Let's Go ou dans GO : « Échange Link (PNJ) » au niveau actuel dans le jeu d'arrivée ; né avant : son jeu et son lieu.
  Souvenirs : la conversion part de celui de la 7G (Pokémon monté d'Ultra-Soleil : il le redevient, EV et concours compris), sinon
  de celui de la 6G (monté de Y : celui que Pokémon Bank aurait mené en 7G) ; `EnterSunAsync` supprime celui de la 7G et écrit
  celui de Let's Go (bonbons, taille, poids), rendu au retour (`RestoreLetsGo`). Confirmation : « … n'envoie ses Pokémon que vers
  Pokémon HOME, pas vers la Nintendo 3DS », « Arrivera avec 0 EV » (né dans Let's Go avec des bonbons), « Gardés par le site, rendus s'il revient dans Let's Go : lieu et
  date de capture, bonbons, taille et poids », ou « Redevient le Pokémon qu'il était en 7G » ; plus de « Pas de retour direct »
  d'Ultra-Soleil vers Let's Go. Vérifié dans le navigateur : les 6 Pokémon d'`exemple-lets-go.sav` reviennent d'Ultra-Soleil
  identiques, 3 vrais d'`ultra-soleil.sav` reviennent de Let's Go identiques (attaques oubliées mises à part), aucun devenu illégal.
  Tests : `LetsGoToGen7TransferTests`. Le choix automatique du sens d'une paire à sens unique (`Bank.SavesOf`) n'a plus de cas : son
  test est retiré (il resservira avec Légendes Z-A ; Or / Argent coréens ne se reconnaissent pas au nom du jeu). **Toutes les paires
  existent maintenant**, sauf Légendes Z-A, et rien ne va vers Or / Argent coréens (`KoreanWithoutTimeCapsule`).
  **CT tenue, règle générale** : elle retourne au sac dès que le même numéro apprend une autre capacité dans le jeu d'arrivée
  (`SaveBag.HoldsMachineOfAnotherMove`, qui compare les capacités) : entre Écarlate / Violet et la 3G, la 4G ou Diamant Étincelant (91 des
  92 premières diffèrent ; un Pokémon de la 3G ou de la 4G y arrivait avec une autre CT), et 9 CT entre la 4G et Diamant Étincelant (CT10,
  21, 27, 43, 49, 62, 63, 78, 83 ; les cinq premières depuis la 3G aussi). Tests : `Gen9ToGen8TransferTests.HeldMachine_NeverChangesItsMove`.
  **Région de la console** (bug corrigé le 2026-12-21, vu dans le navigateur) : un Pokémon né en 5G ou avant, passé par Let's Go, la 8G ou la
  9G, redescendu puis monté en 6G, y arrivait sans région, donc illégal (`GeoHardwareInvalid`) : `FromGen5` ne la posait qu'aux Pokémon
  arrivés en 6G pour la première fois (`NeverIn`). `Gen7Transfer.SetConsole` la pose maintenant toujours, si elle manque. Tests :
  `Gen9ToGen5TransferTests.BackFromTheSwitch_…`.
  **Bonheur** (demande de l'utilisateur, 2026-12-21 : « Tous les pokémon gardent le bonheur en transitant entre les jeux »), pour **toutes**
  les paires, dans les deux sens, et entre jeux du même format : le Pokémon arrive avec son bonheur, et revient avec **le dernier** (monté
  ou baissé ailleurs), au lieu de la valeur de base que donnent les vrais jeux, et PKHeX, chez un nouveau dresseur (avant : un Pokémon de
  la 2G à la 5G revenait à 50 ou 70). `Services/PokemonHappiness.cs` le remet juste après que le jeu a rangé le Pokémon
  (`SetBoxSlotAtIndex` note le dresseur actuel et remet son bonheur à la base) : « Transfert », retrait du stockage interne, **Échange
  interne**. **Pas entre deux joueurs** (échanges, GTS : choix de l'utilisateur). La 1G n'en a pas : celui du souvenir de la 2G ou de la
  3G, que les étapes (`Gen8Transfer.Stage`, `Gen7Transfer.Stage`) écrivent à jour. Un œuf garde ses pas avant l'éclosion (même octet).
  Reste légal pour PKHeX. Vérifié dans le navigateur : les 54 Pokémon de `noire-2.sav` ont le leur dans Y, dont 28 passés par Écarlate.
  Tests : `PokemonHappinessTests`.
- **Paires prises en charge** (`GenerationTransfer.Routes`, par contexte de PKHeX) : Gen9 → Gen8, Gen8a et Gen8b (`Gen9Transfer`), Gen7 et Gen7b (`Gen8Transfer`), Gen6 (puis `Gen7Transfer`), Gen5 (puis `Gen6Transfer`), Gen4 (puis `Gen5Transfer`), Gen3 (puis `Gen4Transfer`), Gen2 (puis `Gen3Transfer`) et Gen1 (puis `ToGen1`) ; Gen8, Gen8a et Gen8b → Gen7 et Gen7b (`Gen8Transfer`), Gen6 (puis `Gen7Transfer`), Gen5 (puis `Gen6Transfer`), Gen4 (puis `Gen5Transfer`), Gen3 (puis `Gen4Transfer`), Gen2 (puis `Gen3Transfer`) et Gen1 (puis `ToGen1`) ; Gen7 et Gen7b → Gen6 (`Gen7Transfer`), Gen5 (puis `Gen6Transfer`), Gen4 (puis `Gen5Transfer`), Gen3 (puis `Gen4Transfer`), Gen2 (puis `Gen3Transfer`) et Gen1 (puis `ToGen1`) ; Gen6 → Gen5 (`Gen6Transfer`), Gen4 (puis `Gen5Transfer`), Gen3 (puis `Gen4Transfer`), Gen2 (puis `Gen3Transfer`) et Gen1 (puis `ToGen1`) ; Gen5 → Gen4 (`Gen5Transfer`), Gen3 (puis
  `Gen4Transfer`), Gen2 (puis `Gen3Transfer`) et Gen1 (puis `ToGen1`) ; Gen4 → Gen3 (`Gen4Transfer`), Gen2
  (puis `Gen3Transfer`) et Gen1 (puis `ToGen1`) ; Gen2 → Gen1 (Time Capsule, pas
  depuis Or / Argent coréens ; `GenerationTransfer.ToGen1`) ; Gen3 → Gen2 (conversion du site, `Gen3Transfer`, jamais
  vers Or / Argent coréens) ; Gen3 → Gen1 (`Gen3Transfer` puis `ToGen1`) ; Gen1 → Gen2 (Time Capsule ; pas
  vers Or / Argent coréens : `KoreanWithoutTimeCapsule`), Gen3, Gen4, Gen5, Gen6, Gen7, Gen7b, Gen8, Gen8a, Gen8b, Gen9 (Time Capsule puis
  `Gen2Transfer`, sans objet) ; Gen2 → Gen3, Gen4, Gen5, Gen6, Gen7, Gen7b, Gen8, Gen8a, Gen8b, Gen9 (pas vers une
  sauvegarde de Colosseum, XD ou Pokémon Box : `Leads` exclut `IsGameCube` à l'arrivée) ; Gen3 → Gen4, Gen5, Gen6, Gen7, Gen7b, Gen8, Gen8a, Gen8b, Gen9 (sauf depuis une
  sauvegarde de Colosseum, XD ou Pokémon Box, `IsGameCube`, et pour un Pokémon CK3 / XK3, qui garde la conversion de
  PKHeX seule : `IsSupportedTransfer`) ; Gen4 → Gen5, Gen6, Gen7, Gen7b, Gen8, Gen8a, Gen8b, Gen9 ; Gen5 → Gen6, Gen7, Gen7b, Gen8, Gen8a, Gen8b, Gen9 ; Gen6 → Gen7, Gen7b, Gen8, Gen8a, Gen8b, Gen9 ; Gen7 →
  Gen7b, Gen8, Gen8a, Gen8b, Gen9 ; Gen7b → Gen8, Gen8a, Gen8b, Gen9 ; Gen8, Gen8a, Gen8b → les deux autres et Gen9
  (Écarlate / Violet ; Légendes Z-A est Gen9a, exclu). Plus **le même format** (`SameFormat`) : deux sauvegardes de jeux
  principaux du même contexte (`GenerationTransfer.Games` : versions de chaque format, versions de groupe comprises
  — RB, GS, RS, FRLG, DP, HGSS : une sauvegarde ne dit pas toujours laquelle des deux ; ni Colosseum, ni XD, ni Pokémon
  Box). Une nouvelle paire : une ligne dans `Routes` (et `Games` pour un nouveau format), puis ses tests.
- **Même format, règles de HOME** (`SaveSession.PrepareFor(sav, pk, transfer: true, …)`, appelé par `PrepareTransfer`) :
  pas de conversion, une copie passe par `GenerationTransfer.Finish` (traceur HOME dès la 8e génération, objet remis,
  attaques absentes du jeu oubliées : `KeepMoves`). Le retrait du stockage interne, la GTS et l'Échange interne gardent
  le Pokémon tel quel entre jeux du même format (`IsSupportedTransfer` ne regarde que `Routes`) ; entre formats
  différents (8G entre elle, 7G → Let's Go), la conversion de HOME sert partout, comme les autres paires. Exception :
  une attaque absente du jeu part aussi au retrait et aux échanges (voir « Attaques » plus bas).
- **Confirmation** : « Sans retour pour l'instant » seulement si le chemin inverse n'existe pas
  (`!GenerationTransfer.CanTransfer(cible, source)`) ; dans la même génération, elle nomme le jeu de départ (« il ne
  pourra plus revenir dans Ultra-Soleil » vers Let's Go), sinon la génération (« dans un jeu de 6G »).
- **2G → 3G à 9G, conversion du site** (`Services/Gen2Transfer.cs`, appelée par `GenerationTransfer.Convert`) : PKHeX
  (26.10.18) **ne rend jamais la main** en convertissant un PK1 ou un PK2 vers le format PK3 (les autres formats
  répondent `NoTransferRoute` ou réussissent) ; un tel Pokémon du stockage interne figeait le site dès l'ouverture d'une
  sauvegarde de 3G (`WithdrawalProblem` sur chaque Pokémon), et la GTS de même. Toute conversion passe donc par
  `GenerationTransfer.Convert` (retrait, page, `TradeService.ConvertFor`) : un Pokémon Game Boy vers PK3 n'est jamais
  confié à PKHeX, ni aucun autre Pokémon qui n'est pas de la 3G (2026-12-18 : PK4 à PK9 bloquent aussi ; seuls PK3, CK3
  et XK3 lui sont confiés vers PK3) (PK1 → `NoTransferRoute`, PK2 coréen vers la 3G → `IncompatibleLanguageGB` →
  `SaveSession.KoreanRefusal`, œuf → `EggTransferRefusal`) ; PK2 → PK4, que PKHeX refuse (`NoTransferRoute`), passe aussi
  par `Gen2Transfer`, comme PK2 → PK5, PK6, PK7, PB7, PK8, PB8, PA8 et PK9 (PKHeX saurait faire PK2 → PK7, comme la Console virtuelle :
  pas utilisé, choix de l'utilisateur). **Vers la 4G et après** : le Pokémon est bâti en PK3 (PID, IV,
  expérience), converti par PKHeX (comme par le Parc des Amis, puis Poké Fret, Poké Transporter, Pokémon Bank, HOME ;
  vers Let's Go et Légendes Arceus, PKHeX refuse une espèce absente : `Gen2Transfer.Convert` rend alors null et
  `IncompatibleSpecies` ; vers Épée et Diamant Étincelant, il convertit, et `SaveSession` grise l'espèce absente), puis
  `Gen2Transfer.Arrive` refait ce que ces transferts changent : lieu (55 « Parc des Amis » ou 30001 « Poké Fret » →
  « Échange Link (PNJ) », l'« Échange in-game » : 2001 en 4G, 30002 en 5G, 30001 en 6G à 9G (« Échange en réseau (PNJ) »), où ce numéro n'est plus Poké
  Fret), pays et région de la console (ceux de la sauvegarde d'arrivée dès la 6G, `CopyRegionOrigin` ; PKHeX met les
  siens), jeu d'origine, bonheur (remis à la valeur de base de l'espèce par PKHeX), CS
  (retirées par PKHeX : Surf, Coupe gardées), talent (parmi les deux de l'espèce **dans le jeu d'arrivée**, jamais le
  caché : Tygnon a Poing de Fer dès la 4G ; choisi par le bit 0 du PID, le bit 16 dès la 5G, comme le jeu, pour que
  `AbilityNumber` concorde), noms. Dès la 5G, la nature a son propre octet : la conversion de PKHeX la prend du PID.
  **Chromatique** : le seuil passe de 8 à 16 en 6G (`ShinyAsIn` : un PID non chromatique a un écart d'au moins 16 avec
  le dresseur, sinon il deviendrait chromatique en 6G). Test : `Gen2TransferTests.GameBoyPokemon_TowardGen3_AnswerWithoutHanging` (délai de 10 s).
  Règles de `Gen2Transfer.Convert` : voir l'historique plus haut ; **PID** tiré au hasard jusqu'à donner la nature, le
  sexe (`EntityGender.GetFromPIDAndRatio`), le chromatique (dresseur de la 2G, ID secret 0) et la lettre de Zarbi
  (`EntityPID.GetUnownForm3`) ; talent selon le bit 0 du PID (bit 16 dès la 5G) si l'espèce en a deux. **Hasard fixé**
  (`PidRandom`, SplitMix64 semé par l'ID du dresseur et les DV, qui ne changent jamais) : le talent (premier ou second,
  bits 0 et 16 du PID imposés, sauf Zarbi qui n'en a qu'un et dont la lettre n'en laisserait que des paires) est tiré une
  fois pour toutes ; annuler puis refaire le transfert redonne le même PID, gagner de l'expérience dans le jeu de la 2G
  change la nature, pas le talent (tests `TransferUndoneThenRedone_KeepsTheSameAbility`,
  `AbilityFromDvsAndTrainer_KeptWhenTheGen2PokemonGainsExperience`). Jamais `RandomNumberGenerator` ni `Random` ici ; Mew marqué « rencontre fatidique »
  (sinon il n'obéit pas dès la 3G). **Langue** : ni une sauvegarde de 2G, ni une de 3G (lue par PKHeX depuis ses octets), ni
  un PK2 ne disent la leur : japonaise ou coréenne pour une cartouche japonaise ou coréenne, sinon celle du nom de l'espèce si le Pokémon porte
  celui d'une autre langue (« CYNDAQUIL »), sinon la plus fréquente parmi les Pokémon du jeu d'arrivée (ni japonaise ni
  coréenne), sinon l'anglais.
  **Surnom** : un nom qui n'est celui de l'espèce dans aucune langue (`SpeciesName.IsNicknamedAnyLanguage`) ; les
  caractères que le Pokémon arrivé ne sait pas écrire (essai caractère par caractère sur une copie,
  `Gen2Transfer.TargetText`) prennent un sosie (× → x, [ ] → ( ), ’ → ', pleine chasse → ASCII : « Nezuko V× » de la
  vraie `argent.sav` devenait « Nezuko V » en 3G ; « × » existe dès la 4G et reste). **Objet** : `GenerationTransfer.HeldItemIn`
  donne le numéro du jeu (`SaveBag.HeldItemFromGen2`, une CT devient celle du jeu qui apprend la même capacité : CT26
  Séisme gardée en 3G et 4G, CT01 Dynamopoing rendue au sac) ; absent du jeu ou impossible à tenir (Noigrumes, Balls
  de Cristal dans HeartGold / SoulSilver, où PKHeX ne les laisse pas tenir, mais tenues en 5G ; toute CT en 5G ; CT sans
  équivalent ; Multi Exp en 6G) : rendu au sac de la 2G
  (`KeepsHeldItemOf`, `ReturnedItem` en numéro de la 4G et suivantes), refusé au retrait du stockage interne ; sans
  équivalent du tout (Lettres, ADN Berzerk, Ruban à Pois, Morceau Brique…) : refusé partout
  (`HoldsLostItem` / `LostItemRefusal`, comme la Lettre de la 3G). **Attaques** : toutes gardées (PP
  Plus compris, CS comprises), sauf dès la 8G celles que le jeu n'a plus (`MoveInfo.IsDummiedMove`, comme HOME ; aucune
  restante : les dernières apprises par niveau) : règle commune à tous les
  transferts depuis le 2026-12-20 (`KeepMoves`, `IsInGame`). **Confirmation** : « les jeux Game Boy n'échangent pas avec ceux de la Game Boy Advance »
  (« … de la Nintendo DS » en 4G et 5G, « … de la Nintendo 3DS » en 6G ; en 7G « seule la Console virtuelle de la 3DS
  y mène, par Poké Transporter, avec d'autres règles » ; en 8G « … par Poké Transporter, Pokémon Bank et HOME, avec
  d'autres règles », de même en 9G ; vers Let's Go, le message de Pokémon GO), et pour
  chaque Pokémon « Nature X, talent Y. » et « Son entraînement devient N EV. » (`TransferConfirmation.FromGen2`, pas d'Or vers
  Cristal). Les boîtes de la 2G sont des listes : après la validation, les Pokémon suivants remontent d'une case. Tous
  les vrais Pokémon des boîtes d'`argent.sav` (9 ; les 6 de l'équipe ne passent pas par « Transfert ») arrivent dans
  Rouge Feu, Vert Feuille, Rubis, Perle, HeartGold, SoulSilver, Noire, Noire 2, Y, Rubis Oméga, Ultra-Soleil, Épée
  (5 sur 9 : les autres espèces n'y sont pas) et un Écarlate fabriqué, sauvegardes
  réécrites et relues, chromatiques ou non comme avant.
- **3G → 4G, comme le Parc des Amis** (sauf les CS, voir plus haut) : pas de traceur HOME. Les objets n'ont pas les
  mêmes numéros en 3G et ensuite (Restes : 200 puis 234) : `GenerationTransfer.HeldItemIn` donne le numéro de l'objet
  tenu dans le jeu cible (le sien dans la même génération, sinon `SaveBag.HeldItem`), pour `Complete`, `Finish` et
  `PrepareTransfer` (l'objet rendu au sac, `ReturnedItem`, est en numéro de la 4G et suivantes, comme le sac). PKHeX
  note le lieu de rencontre « Parc des Amis » (`Locations.Transfer3`) et traduit l'objet, mais **retire les CS**
  (Coupe du vrai Sablaireau de Vert Feuille) : `KeepMoves` les remet ; Flash et Plongée, CT en 4G, restent légales.
  Tous les vrais Pokémon des boîtes de Rouge Feu et Vert Feuille (et ceux de Rubis et d'Émeraude ajoutés à `rubis.sav`,
  boîtes vides) arrivent légaux dans Perle, HeartGold, SoulSilver et la Platine fabriquée. **Lettre** (12 objets de la
  3G sans équivalent ensuite ; PKHeX leur donne 128, `SaveBag.HeldItem` 0) : refusée partout
  (`GenerationTransfer.HoldsGen3Mail`, `MailRefusal` : page, retrait du stockage interne, Échange interne), comme le vrai
  jeu, son message serait perdu. **Œuf raté** (`PK3.FlagIsBadEgg`, marque du jeu sur des données abîmées) : grisé
  (`BadEggTransferRefusal`) ; PKHeX efface cette marque en recalculant la somme de contrôle et en rangeant un Pokémon (le
  test la pose dans `SAV3.Storage`). Une sauvegarde d'Émeraude vide ne s'écrit pas avec PKHeX (`SAV3E.Write` plante) :
  Émeraude n'est vérifiée que par ses versions (`TargetVersions`) et des Pokémon d'Émeraude dans `rubis.sav`.
  **3G → 5G** (puis par Poké Transfer) : mêmes règles. PKHeX (par PK4) garde l'objet, note le lieu « Poké Transfer »
  (`Locations.Transfer4`) et retire encore les CS, remises. Les CT tenables en 3G (et en 4G) ne se tiennent plus en 5G :
  rendues au sac de la 3G (rangées par capacité, `SaveBag.BagKey`), refusées au retrait du stockage interne (« Objet tenu
  absent de ce jeu : CT01. »). Tous les vrais Pokémon de Rouge Feu, Vert Feuille et Rubis complétée arrivent légaux dans
  Noire et Noire 2.
  **3G → 6G** (puis par Poké Transporter) : mêmes règles. Comme depuis la 4G, la conversion de PKHeX (par PK5) **retire
  l'objet** et les CS : `Complete` remet l'objet (numéro de la 4G, `HeldItemIn`), `KeepMoves` les attaques. Objets
  tenus de la 3G absents de la 6G, rendus au sac de la 3G (refusés au retrait du stockage interne) : CT et **Multi Exp**
  (objet rare en 6G). Tous les vrais Pokémon de Rouge Feu, Vert Feuille et Rubis complétée arrivent légaux dans Y et
  Rubis Oméga, Coupe du Sablaireau comprise.
  **3G → 7G** (puis par Pokémon Bank) : de même (objet et CS remis, CT et Multi Exp rendus au sac), tous les vrais Pokémon
  légaux dans Ultra-Soleil. **Vers Let's Go** : comme depuis la 4G (`Unofficial` a la paire Gen3 → Gen7b) : seules les
  espèces de Let's Go, illégales à l'arrivée, objet rendu au sac (refusé au retrait du stockage interne), attaques que
  l'espèce y apprend.
  **3G → 8G** (puis par HOME) : comme 4G → 8G : traceur HOME, espèces absentes du jeu grisées, attaques absentes du jeu
  retirées (Coupe reste : Épée et Diamant Étincelant la connaissent), objet gardé sous son numéro de la 4G et après (rendu
  au sac s'il est absent du jeu, toujours vers Légendes Arceus). Tous les vrais Pokémon de Rouge Feu, Vert Feuille et
  Rubis complétée présents dans Épée et Diamant Étincelant (et ceux de Vert Feuille dans Légendes Arceus) arrivent légaux.
  **3G → 9G** (Écarlate / Violet, puis par HOME) : de même ; Coupe, que Sablaireau n'apprend pas dans Écarlate, y existe : elle
  reste depuis le 2026-12-20. Tous les vrais Pokémon de Rouge Feu, Vert Feuille et Rubis complétée présents dans Écarlate arrivent légaux,
  objet compris (Baie Oran, Restes).
- **4G → 5G, comme Poké Transfer** (sauf l'objet et les CS, voir plus haut) : pas de traceur HOME. PKHeX garde lui-même
  l'objet tenu et les attaques ; tous les vrais Pokémon de Perle, HeartGold et SoulSilver (et les 50 de la Platine
  fabriquée) arrivent légaux, CS comprises (PKHeX ne reproche pas une CS en 5G, sauf Escalade, oubliée). Une **CT tenue** (possible en 4G, pas en
  5G) retourne au sac de la source ; le sac range les CT par capacité (`SaveBag.MachineKey`), d'où `SaveBag.BagKey` (clé
  dans le sac d'un objet tenu) dans `SaveSessionTransfer` (dépôt, annulation, place dans le sac). Depuis le stockage
  interne, une CT tenue est refusée (« Objet tenu absent de ce jeu : CT01. »). **Pichu Troizépi** : PKHeX répond
  `IncompatibleForm`, traduit en `SaveSession.SpikyPichuRefusal`.
  **4G → 6G** (Poké Transfer puis Poké Transporter) : mêmes règles. La conversion de PKHeX (par PK5) **retire l'objet** et
  **les CS de la 4G** (Coupe, Éclate-Roc…), que PKHeX juge pourtant légales en 6G : `Complete` remet l'objet,
  `KeepMoves` les attaques (tous les vrais Pokémon de Perle, HeartGold et SoulSilver arrivent légaux dans Y et Rubis
  Oméga, attaques et objets intacts). Objets tenus de la 4G absents de la 6G, rendus au sac de la source : CT, Multi Exp
  (objet rare en 6G), Fertipousse et autres engrais, Clé de Voûte ; Lettres : jamais dans une boîte en 4G.
  **4G → 7G** (puis par Pokémon Bank) : de même, tous les vrais Pokémon légaux dans Ultra-Soleil, objets (mêmes objets
  rendus au sac qu'en 6G) et CS remis. **Vers Let's Go** : comme depuis la 5G (`Unofficial` a la paire) : seules les
  espèces de Let's Go (7 de Perle, 28 de HeartGold, 16 de SoulSilver), illégales à l'arrivée, objet rendu au sac.
  **4G → 8G** (puis par HOME) : comme 5G → 8G, traceur HOME ; toute espèce présente dans le jeu cible arrive légale
  (vrais Pokémon de Perle, HeartGold, SoulSilver et Platine fabriquée vers Épée, Diamant Étincelant, Légendes Arceus ;
  vérifié aussi dans la vraie `epee.sav`), attaques absentes du jeu oubliées, objet rendu au sac
  vers Légendes Arceus. **4G → 9G** : de même vers Écarlate / Violet (23 des 50 Pokémon de la Platine d'exemple ; leurs
  attaques absentes d'Écarlate, comme Patience ou Poursuite, oubliées et annoncées).
  Attaques apprises par niveau (`SetLevelUpMoves`, quand aucune attaque d'origine ne reste) : PKHeX veut un jeu précis ;
  une sauvegarde qui n'en dit pas (version de groupe, ou `Any` d'une Noire 2 vide fabriquée) prend le dernier jeu de son
  format (`GenerationTransfer.LearnVersion`, cas de `SaveSessionTests.Withdraw_ConvertsGen4Pokemon`, PK4 sans attaque).
- **5G → 6G, comme Poké Transporter puis Pokémon Bank** : pas de traceur HOME (PK6 n'en a pas). La conversion de PKHeX
  retire l'objet tenu, `GenerationTransfer.Complete` le remet (tous les objets tenus de la 5G existent en 6G) ; attaques
  gardées (les CS comprises, comme le vrai Transporter). Les vrais Pokémon de Noire et Noire 2 arrivent tous légaux.
  **5G → 7G** : de même (PK5 → PK7, objet remis), tous légaux dans Ultra-Soleil. **Vers Let's Go** : comme depuis la 6G
  (ci-dessous, `Unofficial` a les deux paires) ; seules 7 espèces de Noire 2 (aucune de Noire) y vont. **5G → 8G** :
  comme 6G → 8G (traceur HOME) ; toute espèce présente dans le jeu cible arrive légale (Épée : 67 de Noire, 47 de Noire 2 ;
  Diamant Étincelant : 0 et 21, aucune espèce d'Unys ; Légendes Arceus : 1 et 11). **5G → 9G** : de même (Écarlate : 39
  de Noire, 36 de Noire 2, objets gardés ; attaques absentes d'Écarlate retirées).
- **6G → 7G, comme Pokémon Bank** : pas de traceur HOME (PK7 n'en a pas), PKHeX garde l'objet et les attaques ; le
  Pokémon reste légal. Pikachu Cosplay : sans son costume (`Gen6Transfer.WithoutCostume` ; PKHeX, avec lui, répond
  `IncompatibleForm`). **Vers Let's Go** (`GenerationTransfer.Unofficial`, `ArrivesIllegal`) : seules les
  espèces de Let's Go, illégales pour PKHeX à l'arrivée (presque toutes : un Mystherbe de Rouge Feu y passe depuis qu'il a une Ball) ; pas d'objet tenu dans ce jeu (rendu au
  sac de la source, ou retrait refusé depuis le stockage interne) ; attaques gardées : celles qui existent
  dans Let's Go (`LetsGoMoves`), sinon les dernières apprises par niveau
  (`SetLevelUpMoves` : PKHeX n'en laisse aucune). La confirmation l'annonce (`.transfer-illegal`, « Transfert impossible
  dans le vrai jeu »).
- **Cible** : la sauvegarde de la colonne de droite (`#transfert-droite`) quand une autre est à gauche ; la liste ne propose
  que celles d'un jeu où vont les Pokémon de la sauvegarde ouverte (`GenerationTransfer.TargetGameNames`, comparé à
  `StoredSaveInfo.GameName` ; Bleu occidental et Vert japonais ont la même version dans PKHeX, « GN » : les deux noms
  comptent, sinon Bleu n'est jamais proposé, bug corrigé le 2026-12-19), « epee.sav (7G → 8G) » sous leur nom. Bloquée avec des modifications en attente.
- **Session** (`Services/SaveSessionTransfer.cs`, `SaveSession` est `partial`) : `OpenTarget` (refus en français si la
  paire n'est pas prise en charge, `GenerationTransfer.CanTransfer`), `TransferProblem` (grisage, rien d'écrit),
  `TryTransfer` (case choisie ou première libre de la cible), `UndoTransfer`, `CloseTarget` (refusé avec des transferts
  en attente). `TransferTarget` garde la cible en mémoire et ses `PendingTransfer` (original, cases, objet rendu).
  `Reset` relit les deux sauvegardes. `BankService.OpenTargetAsync` revérifie le compte.
- **Conversion fidèle à HOME** (`Services/GenerationTransfer.cs`, appelé par `SaveSession.PrepareFor` — retrait, GTS —
  et `TradeService.ConvertFor` — Échange interne) : `EntityConverter` puis **traceur HOME** (nombre au hasard non nul,
  gardé s'il y en a déjà un). Le dresseur actuel est noté par PKHeX au rangement (`SetBoxSlotAtIndex`, réglages par
  défaut). Sans traceur, PKHeX juge illégal un Pokémon légal (`TransferTrackerMissing`). La conversion de PKHeX
  **retire toujours l'objet tenu** : `GenerationTransfer.Complete` le remet s'il existe dans le jeu
  (`KeepsHeldItem` : `MaxItemID` et `HeldItems`), sinon refus (« Objet tenu absent de ce jeu : X. ») ; dans
  « Transfert » vers une sauvegarde, l'objet est d'abord rendu au sac de la source (`SaveBag.Deposit`, refusé si le sac
  est plein ou ne prend pas cet objet : `SaveBag.Capacity`). Un œuf est refusé vers un autre format (`EggTransferRefusal`), accepté entre jeux du même (2026-12-22). Espèce absente :
  `SpeciesAbsentRefusal` (aussi quand PKHeX répond `IncompatibleSpecies`, plus de message anglais).
- **Attaques** (choix de l'utilisateur, 2026-12-20, une seule règle partout : « un Pokémon garde les attaques qui existent
  dans le jeu cible ; au retour, il ne les réapprend pas ») : `GenerationTransfer.KeepMoves` garde toutes celles d'origine qui
  existent dans le jeu (`IsInGame`), **même si son espèce ne les y apprend pas** (il les connaît déjà), dans leur ordre, avec
  leurs PP Plus et PP au maximum. Dans les deux sens, entre toutes les générations, entre jeux de la même, au retrait et à la
  GTS. Seules partent les absentes : numéro au-delà de `MaxMoveID` (Lame Pangéenne, Draco-Ascension de Rubis Oméga vers X / Y),
  retirées du jeu dès la 8G (`MoveInfo.IsDummiedMove` : Poursuite, Flair dans Épée), hors de la liste de Let's Go (226 attaques,
  `LetsGoMoves` : celles qu'une de ses espèces apprend, plus Étrennes, Célébration et Mains Jointes ; PKHeX a la liste, mais
  interne, `MoveInfo7b`). S'il n'en reste aucune : celles de la conversion de PKHeX, sinon les dernières apprises par niveau
  (`SetLevelUpMoves`). Une attaque oubliée **ne revient pas** au retour, même si un souvenir garde le Pokémon d'origine.
  **Remplace** la règle du 2026-12-06 (`KeepValidMoves`, `LegalMoves`, `LearnableMoves`, `KeepsAllMoves`, supprimés), qui
  retirait en montant et dans la même génération celles que PKHeX jugeait impossibles ; les passages plus anciens de cette fiche
  qui en parlent sont de l'histoire. Écarté par l'utilisateur : ne garder que ce que l'espèce apprend dans le jeu cible
  (illogique, il connaît déjà l'attaque), et faire comme HOME (attaques remplacées à l'arrivée).
  **Conséquence** : un Pokémon légal peut arriver avec une attaque que PKHeX lui reproche (Coupe d'un Sablaireau dans Écarlate) ;
  parfois PKHeX ne retrouve même plus sa rencontre (Roulade du Ronflex de HeartGold vers Écarlate : rencontre, PID et Ball
  reprochés ; sans elle, il est légal, vérifié par `Gen4TransferTests.AssertLegalExceptKeptMoves`).
  Sans effet sur les envois : un Pokémon écrit par le site est connu (`SitePokemon`), ses attaques ne sont pas jugées. Les
  **talents** ne suivent pas cette règle : un talent que l'espèce n'a pas dans le jeu est remplacé (la 3G ne note que
  « premier » ou « second »), et le site rend le vrai au retour.
  **Au retrait** du stockage interne (et à la boîte de réception de la GTS) vers un jeu du même format, et aux échanges
  (`TradeService.ConvertFor`), de même (`GenerationTransfer.WithoutAbsentMoves`, sur une copie).
- **PP Plus des attaques oubliées** (choix de l'utilisateur, formulaires, 2026-12-20) : rendus (`Services/PpUpsReturn.cs`).
  À qui : « Transfert », Échange interne et échange entre amis → le jeu d'où part le Pokémon ; retrait du stockage interne et
  GTS (boîte de réception, offre acceptée), où ce jeu n'est pas là → le jeu où il arrive. Où : le sac, sinon le PC d'objets
  (1G à 3G), tous au même endroit ; sinon refus (Pokémon grisé, « Ses 3 PP Plus (attaque oubliée) n'ont plus de place… »),
  revérifié au moment d'écrire. Légendes Arceus et Z-A n'ont pas cet objet (`SaveBag.HasPpUps`) : PP Plus perdus, dit dans la
  confirmation. Un PP Max compte pour trois PP Plus (le Pokémon ne garde pas l'objet), trois au plus par attaque (octets
  trafiqués). `PpUpsReturn.Lost` compare les attaques avant et après (`KeepMoves` n'a rien à noter). Écrit par
  `SaveBag.GivePpUps` / `TakePpUps`, pas par `Deposit` / `Withdraw` : dans Let's Go, les PP Plus sont dans la poche que PKHeX
  nomme `ZCrystals`, jamais touchée par l'inventaire. En attente, gardés dans `PendingTransfer.PpUps` et
  `PendingWithdrawal.PpUps` ; l'annulation les reprend (aussi quand le Pokémon est reglissé vers le stockage). L'objet tenu est
  rendu d'abord : s'il prend la dernière place, le transfert est refusé et l'objet repris. Rien pour les transferts d'avant.
  Tests : `PpUpsReturnTests` (Ronflex d'Argent avec Malédiction, Groudon de Rubis Oméga avec Lame Pangéenne, tous les jeux).
- **Page** : la cible remplace le stockage interne par ses boîtes (`Shared/TransferTargetBoxes.razor`, grille
  `.transfer-target-grid` ; lâcher sur une case libre : à partir d'elle ; ailleurs dans la colonne : à partir de la boîte
  affichée). Dans la sauvegarde ouverte, « Déposer (N) » devient « ⇄ Transférer (N) » ; les Pokémon qui ne peuvent pas
  aller dans la cible sont grisés (`TransferProblemAt`, gardé jusqu'au prochain transfert, annulation ou chargement :
  `transferEpoch`). Colonne de droite : « ⇄ Transférés (N) », titre « 8G → 9G, Boîte 1, case 3 » (les générations des deux jeux).
- **Validation** : « Valider » ouvre `Shared/TransferConfirmation.razor` (sans retour si le chemin inverse n'existe pas, attaques
  oubliées, objet rendu), « Transférer » / « Annuler » (`.transfer-confirm .btn-primary` / `.btn-secondary`).
  `CommitAsync` réécrit les deux sauvegardes dans la même transaction (`LoadForCommitAsync` : refus si l'une a changé),
  trace `PokemonMoved` sur les deux, copies `stockee-transfert-avant/apres`. Deux boutons « Télécharger « Jeu —
  Dresseur » » ensuite.
- Tests : `GenerationTransferTests`, `Gen2ToGen1TransferTests` (2G → 1G, souvenir de la 2G), `Gen3ToGen2TransferTests`
  (3G → 2G, souvenir de la 3G), `Gen3ToGen1TransferTests` (3G → 1G, escale en 2G),
  `Gen4ToGen3TransferTests` (4G → 3G, les deux souvenirs, chaîne avec la 2G, stockage interne et GTS),
  `Gen4ToGen2TransferTests` (4G → 2G, retours vers la 3G, la 4G et la 5G, talent affiché), `Gen4ToGen1TransferTests`
  (4G → 1G, mêmes retours, escale en 2G), `Gen5ToGen4TransferTests` (5G → 4G), `Gen5ToGen3TransferTests` (5G → 3G), `Gen5ToGen2TransferTests` (5G → 2G), `Gen5ToGen1TransferTests` (5G → 1G), `Gen6ToGen5TransferTests` (6G → 5G), `Gen6ToGen4TransferTests` (6G → 4G), `Gen6ToGen3TransferTests` (6G → 3G), `Gen6ToGen2TransferTests` (6G → 2G), `Gen6ToGen1TransferTests` (6G → 1G), `Gen7ToGen6TransferTests` à `Gen7ToGen1TransferTests` (7G et Let's Go → 6G, 5G, 4G, 3G, 2G, 1G), `Gen6TransferTests`, `Gen5TransferTests`, `Gen4TransferTests`, `Gen3TransferTests`, `Gen2TransferTests`, `Gen1TransferTests` et `SameGenerationTransferTests` (service), `TransferPageTests` (page), sauvegardes Switch fabriquées et vraies sauvegardes 3DS et DS
  (`SwitchSaves`, voir `tests.md`). Les noms de boîtes d'une sauvegarde vide de PKHeX sont « Box 1 »...

## Envois refusés : hackroms et Pokémon modifiés (2026-12-18)
Choix de l'utilisateur : à l'envoi d'une sauvegarde venue du joueur, repérer une hackrom ou des Pokémon modifiés (PKHeX…)
et refuser l'envoi avec la raison ; l'envoi est gardé de côté pour l'administration, qui l'accepte (fausse alerte) ou le
rejette.
- **Contrôlé** : `StoredSaveService.AddAsync` et `UpdateAsync`, donc « Mes sauvegardes » (ajout, mise à jour) et la 3DS
  (`SyncService.UploadAsync`, refus `Refused` avec `raison` `Suspicious`). **Pas contrôlé** : les écritures du site
  (`ApplyServerVersionAsync` : Transfert, retraits, échanges, GTS ; `InventoryService.SaveServerChangeAsync`), les mondes
  Minecraft, les sauvegardes déjà stockées (pas d'analyse rétroactive). Toutes les générations lues par PKHeX.
- **Ordre** : l'analyse se fait avant la transaction (Épée pleine, 960 Pokémon : moins de 0,3 s), le refus seulement
  après les autres (déjà stockée, doublons, temps de jeu, modifiée sur le serveur, collection pleine) : rien n'est gardé
  de côté pour un envoi refusé d'abord pour autre chose.
- **Indices** (`Services/SaveScreening.cs`, chacun suffit) : `LegalityAnalysis(pk).Results` lus **par catégorie**, jamais
  `.Valid` d'un bloc :
  1. numéro hors des limites **de la sauvegarde** (`MaxSpeciesID`, `MaxMoveID`, `MaxItemID`, `MaxAbilityID` dès la 3G),
     Pokémon (tous, même connus) et objets des sacs ;
  2. rencontres impossibles (`CheckIdentifier.Encounter`) des Pokémon **capturés par le joueur** (même nom, ID, ID secret
     dès la 3G, hors œufs) : refus à partir de `ImpossibleEncounterMinimum` (5) **et** de `ImpossibleEncounterShare` (20 %)
     des captures contrôlées (signature des hacks de Drayano) ;
  3. capacités (`Info.Moves[i].Valid`) ou talent (`CheckIdentifier.Ability`) impossibles : un seul Pokémon suffit.
  Ignorés : géographie et région de la console (`GeoHardwareInvalid`), langue et surnom (`NickMatchLanguageFail`),
  mémoires, rubans, sexe, PID, tout le reste. Pas d'appel à `ParseSettings.InitFromSaveFileData` (état global de PKHeX,
  partagé par toutes les requêtes ; mêmes résultats sans lui sur les vraies sauvegardes).
- **Pokémon venus du site** (le site en fabrique d'illégaux : 2G → 3G, Time Capsule, 6G → Let's Go…) : ni rencontre, ni
  capacités, ni talent jugés pour un Pokémon **connu** : empreinte (`PokemonFingerprint`) dans la version stockée qu'on
  met à jour, ou dans la table `SitePokemon` (`Data/RefusedUpload.cs`), remplie par `ApplyServerVersionAsync` avec les
  Pokémon absents de la version précédente (pour tout le serveur, sans fin : un Pokémon du site passé en jeu dans une
  autre partie, ou une sauvegarde supprimée puis renvoyée, passe). Revers accepté : un Pokémon connu retouché dans PKHeX
  sans changer de PID passe (sauf numéro hors limites).
- **Message** (`SaveScreening.PlayerMessage`) : « Ta sauvegarde a été refusée : 3 Pokémon ont des capacités impossibles
  (Boîte 2, case 5 : Lucario, Ultralaser ; …). L'administration va l'examiner… » ; un motif par catégorie, 5 Pokémon cités
  au plus (« et 3 autres »), emplacement d'après `ReadAllPokemon` (nom de boîte du jeu : « BOX 1 » dans un jeu anglais).
- **Gardé de côté** (`RefusedUploadService.KeepAsync`, `WriteFileAsync`) : ligne `RefusedUploads` (joueur, partie, nom
  du fichier, sauvegarde mise à jour ou null, `AcceptOlder`, indices en JSON, état `Pending` / `Accepted` / `Rejected`,
  date et pseudo de qui a décidé ; migration `EnvoisRefuses`) et fichier dans `<copies de sécurité>/<joueur>/envois-refuses/`
  (écrit après la transaction ; effacé avec le compte). **Un seul envoi en attente par joueur et par partie** : un nouveau
  refus remplace le précédent (ligne et fichier supprimés). **Cinq en attente par joueur** (`MaxPendingPerAccount`, 2026-12-22) :
  le suivant est refusé sans être gardé (`KeptUpload.Row` null, `SaveScreening.NotKeptMessage`), le joueur le renvoie après
  une décision.
- **L'analyse vient en dernier** : coûteuse (elle occupe un processeur à chaque envoi), elle n'a lieu que si rien d'autre ne
  refuse l'envoi (`AddRefusalAsync`, `CapacityRefusalAsync`, revus ensuite dans la transaction). Un nouveau refus s'ajoute
  là, pas après l'analyse. Test : `SaveScreeningTests.CostlyAnalysis_…`.
- **Administration**, onglet « Envois refusés » (`Shared/AdminRefusedUploads.razor`, `?onglet=envois-refuses`) : envois en
  attente (les plus anciens d'abord ; indices dépliables par motif), « Accepter » / « Rejeter » sous chaque envoi, avec
  confirmation ; 20 derniers envois traités ; « Sauvegardes dispensées du contrôle » avec « Rétablir le contrôle »
  (confirmé). Chaque action revérifie le rôle et va au journal (`AdminActionKind.UploadAccepted`, `UploadRejected`,
  `ScreeningRestored`).
  - **Accepter** : le fichier passe par le chemin normal (`AddAsync` / `UpdateAsync` avec `acceptedByAdmin`), sans
    contrôle ; une mise à jour dont la sauvegarde a disparu devient un ajout ; si le chemin normal refuse (partie stockée
    entre-temps, collection pleine…), l'envoi reste en attente avec la raison. La sauvegarde reçoit
    `StoredSave.ScreeningExempt` : ses mises à jour suivantes ne sont plus contrôlées (une sauvegarde supprimée puis
    renvoyée repart sans dispense).
  - **Rejeter** : fichier supprimé, ligne gardée (historique). Deux administrateurs à la fois : `ExecuteUpdate`
    conditionnel sur `Pending`, un seul l'emporte.
- **Interrupteur** `Bank:ScreenUploads` (`StoredSaveService.ScreenUploadsSetting`) : allumé sauf « false » (fausses alertes
  en série). Coupé dans `TestDatabase` et `SiteFactory` (la plupart des tests fabriquent des Pokémon illégaux), rallumé par
  `TestDatabase.ScreenUploads()`.
- Export des données personnelles : « Envois refusés » (date, fichier, partie, état, motifs ; ni le fichier, ni
  l'administrateur). Supervision : chiffre « Envois refusés en attente », événement « Envois refusés » par semaine.
- Vraies sauvegardes (`RealSavesTests.Screening_PassesEveryRealSave_ExceptTheForgedDeoxysOfRuby`) : toutes passent sauf
  `rubis.sav` (5 Deoxys au nom du joueur, niveau 100, PID 0, rencontrés au niveau 0 au lieu 0 : fabriqués, refusés pour les
  rencontres impossibles ; seuils gardés, refus confirmé par l'utilisateur le 2026-12-18). `argent.sav` (partie randomisée) passe de justesse : 3 rencontres impossibles
  sur 14 captures (21 %), sous le minimum de 5. Hackroms de l'utilisateur (hors dépôt) : Renegade Platinum refusée
  (230 rencontres sur 259, 206 capacités, 70 talents), Moemon Black 2 aussi (39 rencontres sur 133, 3 capacités).
- Tests : `SaveScreeningTests` (indices, ce qui ne compte pas, Pokémon du site Y → Let's Go, administration, 3DS, temps
  d'analyse), `RefusedUploadPagesTests` (message, onglet, mise à jour d'une sauvegarde acceptée), `PersonalDataTests`.

## Transfert : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

1. Chaque colonne de « Transfert » montre un **groupe du stockage interne** ou une **sauvegarde stockée** (jeu ou monde
   Minecraft), choisi dans une liste où l'on écrit pour filtrer (`Shared/TransferPlaceCombobox.razor`) et noté dans l'adresse
   (`/transfert?gauche=<place>&droite=<place>`). Aucun fichier ne s'envoie depuis cette page. `BankService.OpenAsync`
   revérifie que la sauvegarde est au joueur. Le numéro de boîte vient du navigateur et PKHeX ne le vérifie pas (après la
   dernière boîte, il lit le reste du fichier) : `HasSlot` (`SaveSession`, `TransferTarget`) rend une case qui n'existe
   pas vide et verrouillée. « Inverser » échange les colonnes (entre deux sauvegardes, le sens suit).
2. Il dépose, retire ou déplace des Pokémon d'une colonne à l'autre (glisser-déposer, ou « Déposer (N) », « Retirer (N) »,
   « Déplacer (N) » dans la barre de chaque boîte) ; entre deux sauvegardes, dans un sens ou dans l'autre, un seul à la fois
   jusqu'à la validation (« Transférer (N) ») :
   les changements restent **en attente** (en mémoire, `SaveSession`), montrés dans la dernière colonne (une case par
   Pokémon, « × » l'annule) ; pas d'autre sauvegarde tant que c'est en attente. Un double clic sur une case ouvre la fiche
   du Pokémon dans une fenêtre, sans action.
3. « Valider » (`BankService.CommitAsync`) : dans une transaction, le stockage interne est mis à jour et la sauvegarde
   stockée réécrite sur le serveur (règle anti-copie : « modifiée sur le serveur », `SaveModification.PokemonMoved`).
   Refusé si elle a changé depuis son ouverture (`SaveSession.StoredVersion`, jeton de concurrence). Copies *avant/après*
   (`stockee-depot-avant/apres`) hors de la transaction. Un second clic, ou toute autre action, arrivé pendant la validation
   est ignoré par le serveur (session figée : `SaveSession.IsCommitting`). Tout se passe dans la collection : sa taille ne change pas. Des déplacements entre groupes : seul
   `StorageGroupService.MoveAsync` est appelé, aucune sauvegarde n'est réécrite.
4. Le message propose « Télécharger » ; l'utilisateur **remplace** sa sauvegarde par ce fichier (ou la récupère avec la 3DS).

Un retrait convertit le Pokémon au format du jeu si PKHeX le peut (PK4 → PK5) et refuse ce qui est incompatible (espèce,
même si son numéro existe dans le jeu, forme, talent ou objets absents du jeu, génération antérieure sans transfert prévu ; une attaque absente du jeu est seulement oubliée), avec un
message en français (`SaveSession.Incompatibilities`, pièges : `docs/claude/pkhex.md`). La page grise d'avance les Pokémon du stockage interne
incompatibles avec la sauvegarde chargée (`SaveSession.WithdrawalProblem`, les mêmes vérifications que `TryWithdraw`) :
ni sélectionnables ni glissables, un clic donne la raison, « Tout sélectionner » et « Retirer (N) » les sautent.

**Transfert entre générations** (ajouté le 2026-12-06) : la colonne de droite peut montrer une autre
sauvegarde stockée au lieu d'un groupe, d'un jeu plus récent pris en charge : depuis la **1re génération**
(Rouge, Bleu, Vert, Jaune) vers la **2e** (Or, Argent, Cristal), comme le vrai Time Capsule (sans l'objet
qu'il tire du taux de capture ; toutes les attaques gardées ; refusé entre cartouches japonaises et non japonaises, jamais vers Or /
Argent coréens ; pas de « sans retour » : le retour existe), et vers la **3e** (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille)
la **4e** (Diamant, Perle, Platine, HeartGold, SoulSilver), la **5e** (Noire, Blanche, Noire 2, Blanche 2), la **6e**
(X, Y, Rubis Oméga, Saphir Alpha), la **7e** (Soleil, Lune, Ultra-Soleil, Ultra-Lune ; Let's Go), la **8e** (Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes Arceus : règles de HOME, espèces
absentes grisées) et **Écarlate / Violet** (de même), qu'aucun vrai jeu ne fait (sauf la Console virtuelle vers la 7e et après, que le site n'imite que pour le jeu d'origine noté, voir plus bas) : le Time Capsule puis les mêmes règles que depuis la 2e, sans objet tenu, dresseur « TRAINER »
pour un Pokémon d'échange in-game ; depuis la **2e génération** (Or,
Argent, Cristal) vers la **3e** (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille), la **4e** (Diamant, Perle,
Platine, HeartGold, SoulSilver), la **5e** (Noire, Blanche, Noire 2, Blanche 2), la **6e** (X, Y, Rubis Oméga, Saphir
Alpha), la **7e** (Soleil, Lune, Ultra-Soleil, Ultra-Lune ; et Let's Go, espèces de Kanto seulement,
objet rendu au sac) et la **8e** (Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes
Arceus : en plus, comme par HOME, traceur HOME, espèces absentes du jeu grisées, attaques que le jeu n'a plus oubliées)
et **Écarlate / Violet** (de même), qu'aucun vrai jeu ne fait sauf la Console virtuelle vers la 7e et après, que le site
n'imite pas (conversion du site, illégal pour PKHeX, la confirmation le
dit : IV tirés des DV, EV tirés de l'entraînement, nature d'après l'expérience, talent au hasard mais toujours le même pour un Pokémon, toutes les attaques gardées, CS comprises,
objet traduit ou rendu au sac, Lettre refusée, Pokémon coréens refusés en 3G),
depuis la **3e génération**
(Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille ; ni Colosseum, ni XD, ni Pokémon Box) vers la **4e** (Diamant,
Perle, Platine, HeartGold, SoulSilver, comme par le Parc des Amis : objet tenu gardé, CS gardées, Lettre refusée) et
vers la **5e** (Noire, Blanche, Noire 2, Blanche 2, puis par Poké Transfer, mêmes règles ; une CT tenue retourne au
sac) et vers la **6e** (X, Y, Rubis Oméga, Saphir Alpha, puis par Poké Transporter, mêmes règles ; un Multi Exp retourne
aussi au sac) et vers la **7e** (Soleil, Lune, Ultra-Soleil, Ultra-Lune, puis par Pokémon Bank, mêmes règles ; et Let's
Go, comme depuis la 4e) et vers la **8e** (Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes Arceus, puis
par HOME, comme depuis la 4e : traceur HOME, attaques absentes du jeu oubliées) et vers **Écarlate / Violet** (puis par
HOME, mêmes règles), depuis
la **4e génération**
(Diamant, Perle, Platine, HeartGold, SoulSilver) vers la **5e** (Noire, Blanche, Noire 2, Blanche 2, comme par Poké
Transfer, mais objet tenu gardé s'il existe dans le jeu, une CT tenue retournant au sac, et CS gardées ; Pichu Troizépi
refusé) et vers la **6e** (X, Y, Rubis Oméga, Saphir Alpha, puis par Poké Transporter, mêmes règles ; un Multi Exp
retourne aussi au sac) et vers la **7e** (Soleil, Lune, Ultra-Soleil, Ultra-Lune, puis par Pokémon Bank, mêmes règles ;
et Let's Go, comme depuis la 5e) vers la **8e** et vers **Écarlate / Violet** (comme depuis la 5e, par HOME : traceur HOME), depuis la **5e
génération**
(Noire, Blanche, Noire 2, Blanche 2) vers la **6e** (X, Y, Rubis Oméga, Saphir Alpha) et la **7e** (Soleil, Lune, Ultra-Soleil, Ultra-Lune, comme par
Poké Transporter et Pokémon Bank : sans traceur HOME, objet tenu gardé ; et Let's Go, comme depuis la 6e), et vers la
**8e** et **Écarlate / Violet** (comme ci-dessous pour la 6e), depuis la **6e génération** (X, Y,
Rubis Oméga, Saphir Alpha) vers la **7e** (Soleil, Lune, Ultra-Soleil, Ultra-Lune, comme par Pokémon Bank : sans
traceur HOME ; et Let's Go, que le vrai jeu n'accepte pas : le Pokémon y arrive illégal, la confirmation le dit, il garde
les attaques qui existent dans Let's Go ; un Pikachu Cosplay y devient un Pikachu normal et le site garde son costume,
de même vers X / Y et la 8e et après), vers la **8e** et vers **Écarlate / Violet**
(comme ci-dessous pour la 7e, par Pokémon Bank puis HOME), depuis la **7e génération**
(Soleil, Lune, Ultra-Soleil, Ultra-Lune, Let's Go Pikachu / Évoli) vers la **8e** (Épée / Bouclier, Diamant Étincelant /
Perle Scintillante, Légendes Arceus) et vers **Écarlate / Violet**, et depuis la **8e** vers **Écarlate / Violet**. **Vers une génération plus
ancienne** (2026-12-18) : depuis la **2e** (Or, Argent, Cristal) vers la **1re** (Rouge, Bleu, Vert, Jaune), par le
Time Capsule (espèces de la 1G seulement, attaques de la 2G oubliées, objet tenu rendu au sac de la 2G et il ne tiendra
rien au retour, Lettre refusée, mêmes refus de région que l'aller) ; bonheur, Pokérus et données de capture de Cristal,
que la 1G n'a pas, sont gardés par le site et rendus quand le Pokémon quitte la 1G (« souvenir de la 2G », annoncé dans
la confirmation) ; depuis la **3e** (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille) vers la **2e** (Or, Argent,
Cristal), qu'aucun vrai jeu ne fait (avertissement) : DV tirés des IV en gardant chromatique, lettre de Zarbi et sexe
(une femelle chromatique d'une espèce à 87,5 % de mâles devient mâle, annoncé), EV changés en expérience de stats,
attaques de la 3G oubliées, objet gardé s'il existe en 2G sinon rendu au sac, Lettre refusée ; le site garde le
Pokémon de la 3G entier et le rend quand il quitte la 2G (« souvenir de la 3G » : même PID, nature, talent, IV, EV,
Ball, rubans, avec ce qu'il a gagné en 2G) ; et vers la **1re** (Rouge, Bleu, Vert, Jaune), de même puis par le Time
Capsule (espèces de la 1G, objet toujours rendu au sac), le souvenir de la 3G rendu au retour en 3G, et son bonheur et
son Pokérus dès une escale en 2G ; depuis la **4e** (Diamant, Perle, Platine, HeartGold, SoulSilver) vers la **3e**, qu'aucun
vrai jeu ne fait (avertissement) : tout ce que la 3G connaît est gardé, Zarbi garde sa lettre, un talent ou une Ball de la 4G
sont remplacés, attaques de la 4G oubliées, objet gardé s'il existe en 3G sinon rendu au sac ; le site garde le Pokémon de la
4G et le rend quand il y remonte (« souvenir de la 4G »), et retient dès la montée le lieu de capture d'un Pokémon né en 3G ;
et vers la **2e** (Or, Argent, Cristal), de même puis comme depuis la 3e (sa fiche n'y montre aucun talent) ;
et vers la **1re** (Rouge, Bleu, Vert, Jaune), de même puis par le Time Capsule (objet toujours rendu au sac) ; depuis la **5e**
(Noire, Blanche, Noire 2, Blanche 2) vers la **4e**, qu'aucun vrai jeu ne fait (avertissement) : la nature est gardée grâce à un
autre PID (sauf Spinda, qui garde ses taches et change de nature), talent caché, Rêve Ball et formes absentes de Diamant /
Perle remplacés, attaques de la 5G oubliées, objet gardé s'il existe en 4G sinon rendu au sac ; le site garde le Pokémon de
la 5G et le rend quand il y remonte, et retient dès la montée le lieu de capture d'un Pokémon né en 4G ; et vers la **3e** (Rubis,
Saphir, Émeraude, Rouge Feu, Vert Feuille), de même puis comme depuis la 4e ; et vers la **2e** (Or, Argent, Cristal), de même ;
et vers la **1re** (Rouge, Bleu, Vert, Jaune), de même puis par le Time Capsule (objet toujours rendu au sac) ; depuis la
**6e** (X, Y, Rubis Oméga, Saphir Alpha) vers la **5e** (Noire, Blanche, Noire 2, Blanche 2), qu'aucun vrai jeu ne fait
(avertissement) : sexe, chromatique et talent gardés, par un autre PID s'il le faut, taches de Spinda gardées (une seule se
décale pour garder son sexe), surnom et nom de dresseur trop longs coupés, talent absent de la 5G remplacé par celui du même
emplacement, formes absentes de Noire / Blanche normales, Pikachu Cosplay normal jusqu'à son retour dans Rubis Oméga / Saphir
Alpha, attaques de la 6G oubliées, objet gardé s'il existe en 5G sinon rendu au sac ; le site garde le Pokémon de la 6G et le
rend quand il y remonte, et retient dès la montée l'éclat de N et les rubans de concours d'un Pokémon de la 5G ; et vers la
**4e** (Diamant, Perle, Platine, HeartGold, SoulSilver), de même puis comme depuis la 5e ; et vers la **3e** (Rubis, Saphir,
Émeraude, Rouge Feu, Vert Feuille), de même puis comme depuis la 4e ; et vers la **2e** (Or, Argent, Cristal), de même puis
comme depuis la 3e ; et vers la **1re** (Rouge, Bleu, Vert, Jaune), de même puis par le Time Capsule (objet toujours rendu au
sac) ; depuis la **7e** (Soleil, Lune, Ultra-Soleil, Ultra-Lune, Let's Go) vers la **6e** (X, Y, Rubis Oméga, Saphir Alpha),
qu'aucun vrai jeu ne fait (avertissement) : formes de la 7G (Alola, casquettes, Dominants, Zygarde…) et Pokémon chinois grisés,
entraînement ultime changé en vrais IV à 31, talent absent de la 6G remplacé par celui du même emplacement ; le
site garde le Pokémon de la 7G et le rend quand il y remonte (bonbons au retour dans Let's Go) ; et vers la **5e** (Noire, Blanche,
Noire 2, Blanche 2), de même puis comme depuis la 6e ; et vers la **4e** (Diamant, Perle, Platine, HeartGold, SoulSilver), de même
puis comme depuis la 5e ; et vers la **3e** (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille), de même puis comme depuis la 4e
(Pokémon coréens refusés) ; et vers la **2e** (Or, Argent, Cristal), de même puis comme depuis la 3e ; et vers la **1re** (Rouge, Bleu, Vert, Jaune), de même
puis par le Time Capsule ; depuis la **8e** (Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes Arceus) vers la **7e**
(Soleil, Lune, Ultra-Soleil, Ultra-Lune, Let's Go), qu'aucun vrai jeu ne fait (avertissement) : formes de Galar et de Hisui grisées
(Dialga et Palkia Originels y sont normaux), une menthe devient la vraie nature, talent absent remplacé par celui du même emplacement,
Ball de Hisui remplacée par celle du même nom ou une Poké Ball ; le site garde le Pokémon de la 8G (Gigamax, niveau
Dynamax, rubans et marques, statut de Baron, niveaux d'effort) et le rend quand il y remonte, et retient dès la montée celui de la 7G ou de
Let's Go (bonbons) ; et vers la **6e** (X, Y, Rubis Oméga, Saphir Alpha), de même puis comme depuis la 7e ; et vers la **5e** (Noire, Blanche, Noire 2, Blanche 2), de même puis comme depuis la 6e ; et vers la **4e** (Diamant, Perle, Platine, HeartGold, SoulSilver), de même puis comme depuis la 5e ; et vers la **3e** (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille), de même puis comme depuis la 4e (Pokémon coréens refusés) ; et vers la **2e** (Or, Argent, Cristal), de même puis comme depuis la 3e ; et vers la **1re** (Rouge, Bleu, Vert, Jaune), de même puis par le Time Capsule ; depuis
**Écarlate / Violet** vers la **8e** (Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes Arceus), **comme par Pokémon
HOME** (pas d'avertissement) : formes de Paldea et de Hisui grisées si le jeu ne les a pas, Dialga et Palkia Originels normaux hors de
Légendes Arceus, menthe gardée, talent absent remplacé par celui du même emplacement, Ball de Hisui changée en Poké Ball dans Épée /
Bouclier, CT tenue rendue au sac ; le site garde le Pokémon de la 9G (type Téracristal, talent, Ball, lieu de capture) et le rend quand il y
remonte, et retient dès la montée celui de la 8G. **Entre jeux de la 8G et de la 9G**, le site garde un souvenir par jeu de la 8G : un
Pokémon retrouve toujours son niveau Dynamax et son facteur Gigamax en revenant dans Épée / Bouclier, son statut de Baron et ses niveaux
d'effort dans Légendes Arceus, quels que soient les jeux traversés ; et vers la **7e** (Soleil, Lune, Ultra-Soleil, Ultra-Lune, Let's Go),
qu'aucun vrai jeu ne fait (avertissement), aux règles de la 8e vers la 7e, droit en 7G, même pour une espèce qu'aucun jeu de la 8G n'a ; et vers la **6e** (X, Y, Rubis Oméga,
Saphir Alpha), de même puis comme depuis la 7e ; et vers la **5e** (Noire, Blanche, Noire 2, Blanche 2), de même puis comme depuis la 6e ; et vers la **4e** (Diamant, Perle,
Platine, HeartGold, SoulSilver), de même puis comme depuis la 5e ; et vers la **3e** (Rubis, Saphir, Émeraude, Rouge
Feu, Vert Feuille), de même puis comme depuis la 4e (Pokémon coréens refusés) ; et vers la **2e** (Or, Argent,
Cristal), de même puis comme depuis la 3e ; et vers la **1re** (Rouge, Bleu, Vert, Jaune), de même puis par le Time Capsule.
Un **cristal Z** tenu disparaît en
quittant la 7G (une copie : l'original reste dans le sac).
Un Pokémon y passe directement
(glisser-déposer ou « Transférer (N) »), converti **comme par Pokémon HOME** : traceur HOME et dresseur actuel, un
Pokémon jugé illégal par PKHeX passe quand même. **Attaques** (2026-12-20, une seule règle, dans les deux sens et partout) : il
garde toutes celles qui existent dans le jeu cible, même si son espèce ne les y apprend pas ; les autres sont oubliées et ne
reviennent pas au retour (s'il n'en reste aucune, il prend ses attaques apprises par niveau). Leurs **PP Plus** reviennent au jeu
de départ (retrait du stockage interne : au jeu d'arrivée), au sac, sinon au PC d'objets, sinon refus. Son objet tenu le suit si le jeu
cible le connaît, sinon il retourne dans le sac de la sauvegarde de départ (Légendes Arceus n'a pas d'objet tenu). Espèces et
formes absentes du jeu cible, et œufs vers un autre format : grisés. « Valider » demande confirmation (« sans retour » seulement si le
chemin inverse n'existe pas : départ d'Or / Argent coréens), puis réécrit les deux sauvegardes ensemble ; deux « Télécharger ». **Même génération**
(depuis le 2026-12-08), de la 1re à la 9e : la cible peut aussi être un jeu de la génération de la sauvegarde ouverte
(Rouge → Bleu, HeartGold → Perle, Noire → Noire 2, Y → Rubis Oméga, Épée → Bouclier ou Légendes Arceus, Ultra-Soleil →
Let's Go, Écarlate → Violet), avec les mêmes règles (attaques absentes du jeu oubliées, traceur en 8G et 9G, objet
inconnu rendu au sac), sans avertissement « sans retour » quand le chemin inverse existe ; Let's Go → Soleil / Lune /
Ultra, que PKHeX ne sait pas faire, se fait comme depuis la 8G (aucun vrai jeu : avertissement ; formes d'Alola gardées,
Partenaires et Meltan grisés ; bonbons, taille et poids gardés par le site jusqu'au retour dans Let's Go ; un Pokémon venu
d'Ultra-Soleil ou de Y redevient celui qu'il était). La même conversion sert
au retrait du stockage interne, à la GTS et à l'Échange interne pour ces paires (un objet inconnu y fait refuser le
Pokémon). Les autres paires de générations gardent la conversion de PKHeX seule, jusqu'à leur tour. Détails :
« « Transfert » : transfert entre générations ».

**Les mêmes règles partout** (choix de l'utilisateur, 2026-12-22, après une relecture de toutes les règles) :
- **Let's Go** : un Pokémon y garde ses **EV**, d'où qu'il vienne, et les a encore en repartant. Les bonbons sont à part : ils
  restent dans le souvenir de Let's Go (70). Sa **Ball**, si Let's Go ne l'a pas (`Gen8Transfer.BallIn`), devient une Poké Ball, et
  il la retrouve en partant, dans n'importe quel jeu qui l'a (`PokemonPast.Ball`, lue dans ses autres souvenirs). Avant, PKHeX le
  laissait sans Ball. Un Pokémon arrivé avant cette date, sans EV, retrouve ceux de son souvenir (`KeepOldEvs`).
- **Formes de Platine** (Motisma, Giratina, Shaymin) et **de Noire 2 / Blanche 2** (Totémiques, Keldeo Décidé) : la forme normale dans un jeu
  qui n'a pas la leur, même de la même génération (Platine → Perle, Noire 2 → Noire), avec le talent de cette forme. Le site garde
  l'autre et la rend dans tout jeu qui la connaît (`TransferMemories.Dress`, `PokemonPast.Form`), sauf Giratina, qui suit son orbe.
  Une fois rendue, c'est la forme choisie dans le jeu qui compte. Alola, Galar, Hisui et Paldea restent refusées, comme une forme
  qu'aucun jeu n'a, et les échanges (Échange interne, amis) refusent toujours une forme absente : ils n'écrivent pas de souvenir.
- **Kyurem Blanc et Noir** : grisés vers Noire / Blanche, d'où qu'ils viennent (`Gen6Transfer.IsFusedKyurem`, choix de l'utilisateur),
  « Cette forme n'existe pas dans ce jeu. » Partout ailleurs, ils passent fusionnés, sans avertissement : le dragon absorbé (Reshiram ou
  Zekrom) est rangé à part par le jeu et reste dans la sauvegarde de départ. Un Kyurem déjà devenu normal dans Noire avant ce choix
  retrouve toujours sa forme en repartant.
- **Entraînement Game Boy ↔ 3G et après** (`GameBoyTraining`) : un EV vaut la racine carrée de l'expérience de stats, le Spécial
  compte pour les deux stats spéciales, et au-delà de 510 au total tout est réduit en proportion. Dans l'autre sens, le carré. Ce qui
  est gagné d'un côté est gardé de l'autre.
- **Souvenir de la Game Boy** (génération **2** de `TransferMemories`, sans migration) : un Pokémon de la 1G ou de la 2G est retenu
  dès qu'il monte en 3G ou plus loin, au format de la 2G. En y redescendant, il retrouve son expérience de stats, ses données de
  capture de Cristal, son nom exact et celui de son dresseur, avec ce qu'il a gagné ; un EV baissé entre-temps compte. Le souvenir
  le suit sur Game Boy au lieu d'être supprimé : il sert de point de départ au voyage suivant. Un Pokémon né après la 2G en laisse
  un aussi quand il remonte de la Game Boy. Il ne vaut que pour les transferts faits depuis cette date. Effet voulu : une vieille
  copie de la sauvegarde Game Boy est reconnue comme doublon, même si le Pokémon a changé de format (`CurrentOfAsync`).
- **Œufs** : acceptés entre jeux du même format (Noire → Noire 2, Épée → Bouclier), tels quels et sans traceur HOME ; refusés
  vers un autre format. La confirmation dit seulement « Œuf ».
- Laissés exprès différents : les Balls de Hisui deviennent des Poké Balls dans Épée / Bouclier (règle de HOME), et un objet tenu
  absent du jeu bloque un retrait du stockage interne (pas de sac où le rendre).
- `TransferMemories.PastFor` réunit tout ce que le site sait d'un Pokémon ; `SaveSession` et la GTS passent tous deux par là. Tests :
  `TransferHarmonyTests`.

**Vrai jeu d'origine des Pokémon de la 1re et de la 2e génération** (2026-12-11, bug signalé par l'utilisateur : un
Pokémon de Rouge transféré prenait le jeu d'arrivée) :
- **Jeu d'une sauvegarde Game Boy** (`SaveVersion.GameBoyGame`) : PKHeX ne distingue pas Rouge et Bleu, ni Or et Argent
  (même sauvegarde ; lue par son contenu, comme sur le site, PKHeX ignore le nom du fichier : `rouge.sav` → « RB »).
  Jaune et Cristal sont reconnus. D'abord **le nom du fichier** (choix de l'utilisateur, 2026-12-11), dans les langues
  des titres officiels, sans accents et en minuscules : anglais, français (« Version Bleue »), allemand (« Rote
  Edition »), espagnol (« Edición Roja »), italien (« Versione Rossa »), japonais (rōmaji « aka », « midori », « ao »,
  « kin », « gin » ; kanji 赤 緑 青 金 銀, cherchés partout dans le nom) et coréen (금, 은). Un mot entier compte (« or »
  de « Version Or », pas de « original ») ; un nom qui cite deux jeux (« rouge-bleu ») ne compte pas. Vert et Bleu
  japonais seulement sur une cartouche japonaise (« Bleu » y est le Bleu japonais, « BU »). Nom du fichier : celui de la
  sauvegarde stockée (`StoredSave.FileName`, celui de l'envoi). Puis les **exclusivités du dresseur**, à la majorité
  (Pokémon de la boîte et de l'équipe à son nom et son ID, œufs exclus ; familles d'après les tables de rencontres de
  PKHeX, `Encounters1.SlotsRD/GN`, `Encounters2.SlotsGD/SI`). Égalité ou aucun indice : la version de groupe reste
  (« Rouge / Bleu »). Cartouche japonaise de 1G : le nom seul, pas les exclusivités (le Bleu japonais en a d'autres). Le Bleu
  occidental est « GN » pour PKHeX (même valeur que le Vert japonais) : nommé « Bleu », ou « Vert » pour une cartouche
  japonaise (`PokemonOrigins.GameName`). Pièges : un Pokémon d'exclusivité reçu en œuf d'un parent échangé (2G) ou
  venu d'une autre cartouche au même nom et même ID fausse le compte. `argent.sav` de l'utilisateur sort **Or** sans son nom
  (Sabelette et Ursaring de David, propres à Or), **Argent** avec : le nom passe avant. Le jeu est lu **à l'ouverture** de la sauvegarde (`SaveSession.GameBoyOrigin`) :
  les Pokémon qui la quittent ne le changent pas.
- **Écrit dans le Pokémon dès la 7G** (Soleil à Écarlate, pas Let's Go), comme Poké Transporter depuis la Console
  virtuelle : `PokemonOrigins.ArrivalVersion`, appelé par `Gen2Transfer.Arrive` (`GenerationTransfer.Convert` reçoit
  `origin`). Jeu inconnu ou de groupe : le jeu d'arrivée, comme avant. De la 2G à la 6G, le format ne le permet pas
  (aucune case en 2G, 4 bits pour les jeux GBA en 3G, jeux inconnus de la 4G à la 6G) : le jeu d'arrivée, celui que le
  site reconnaît (Rubis, Perle… : `PokemonOrigins.ArrivalGame`), sinon le dernier jeu du format.
- **Retenu par le site** (`Data/PokemonOrigin`, table `PokemonOrigins`, une ligne par empreinte pour tout le serveur : le
  souvenir suit le Pokémon chez un autre joueur, choix de l'utilisateur) : à chaque enregistrement d'une sauvegarde de 1G
  ou 2G (`StoredSaveService` : envoi, mise à jour, écriture par le serveur), le jeu de la sauvegarde pour chacun de ses
  Pokémon encore inconnus (une origine de groupe devient exacte si une sauvegarde du même groupe la précise ; une origine
  exacte ne change jamais) ; à chaque arrivée dans un autre format (`BankService.CommitAsync` : transferts et retraits ;
  `GtsService.RetrieveAsync`), sous l'empreinte du Pokémon arrivé (`RecordArrivalsAsync`, SQL `INSERT … ON CONFLICT`
  dans la transaction de l'appelant : deux validations simultanées ne se gênent pas). Les échanges (Échange interne,
  entre amis, GTS) ne vont que de Game Boy à Game Boy : l'empreinte ne change pas. `BankService.OpenAsync` charge les
  origines du compte (`SaveSession.Origins`) pour le retrait du stockage interne vers la 7G et après.
- **Fiche** : la case « Jeu d'origine » montre le jeu retenu s'il y en a un (`PokemonCard`, `PokemonOriginService`,
  `PokemonView.Fingerprint`), sinon celui du Pokémon. Un Pokémon de 1G ou 2G déposé au stockage interne avant le
  2026-12-11 dont la sauvegarde n'est plus stockée n'a pas de souvenir. Le nom des sauvegardes dans « Mes sauvegardes »
  ne change pas (« Rouge / Bleu »). Tests : `PokemonOriginTests`.

## Fiche d'un Pokémon : règles en bref

Ajouté le 2026-12-05. `Shared/PokemonCard.razor`, la même fiche sur toutes les pages (« Ma collection », « Dépôt /
Retrait », « Mes groupes », Parc, living dex, rubans), données lues par `Services/PokemonSheet.cs` dans
`PokemonInfo.Describe` (`PokemonView.Stats`, `Ribbons`, `Marks`). Choix de l'utilisateur : des onglets, un seul tableau,
tous les rubans portés, la même fiche pour un visiteur (seul l'ID du dresseur reste caché).

- **Trois onglets** sous le nom et le sprite : « Générale » (ouvert d'abord : nature, talent, objet, dresseur, jeu
  d'origine — le vrai jeu retenu par le site pour un Pokémon venu de 1G ou 2G, voir « Transfert : règles en bref » —,
  attaques), « Statistiques », « Rubans (N) ». L'onglet choisi reste quand la fiche passe à un autre Pokémon
  sans se fermer ; un œuf n'a pas d'onglets. Les onglets sont des `button[role=tab]` : un test qui compte les boutons
  d'action de la fiche les exclut (`BankPageTests.CardButtons`).
- **Générale** (refaite le 2026-12-05, « plus jolie ») : types de l'espèce en pastilles sous son nom
  (`PokemonView.Types`, table d'Écarlate / Violet, aucun pour un œuf) ; des cases (`.pokemon-fact`) : Nature, Talent,
  Objet par trois (image de l'objet : `HeldItemImage`, `ItemSpriteUrl`), Dresseur et Jeu d'origine par deux (`wide`) ;
  sous la nature, « ▲ stat » et « ▼ stat » qu'elle change, « Neutre » sinon, rien en 1re / 2e génération. Attaques en
  cases de la couleur de leur type, deux par ligne, avec le nom du type (`MoveTags` ; capacité d'un mod : grise, sans
  type). Couleurs des types : classes `.type-<nom anglais>` communes à tout le site (`app.css`, « Couleurs des types »).
- **Pastille « Illégal »** (2026-12-19, `Shared/IllegalBadge.razor`) : les raisons de PKHeX au survol, en français, une
  par ligne ; la même sur la GTS et dans le choix d'équipe des Combats. Textes : `IllegalityReason.Of` (traduction `fr`
  de PKHeX, capacités citées par leur nom), calculés à l'affichage, jamais gardés en base. Un œuf ne donne pas la raison
  (PKHeX citerait ses attaques). Noté illégal en base mais jugé légal depuis (PKHeX mis à jour) : texte général seul.
  Tests : `IllegalityReasonTests`.
- **Statistiques** : un tableau, une ligne par statistique dans l'ordre des jeux (PKHeX range la Vitesse avant Atq. Spé. :
  `PokemonSheet.PkhexIndex`), colonnes Valeur / IV / EV, « Total des EV » en bas. Valeur calculée par PKHeX
  (`GetStats`, un Pokémon de boîte ne la garde pas). La statistique montée par la nature : ligne teintée de rouge, texte
  rouge en gras et « ▲ » ; baissée : bleu et « ▼ » (`stat-up` / `stat-down`, couleurs `--stat-up`… sur `.pokemon-card` ;
  les premières, en simple texte coloré, ne se voyaient pas assez : demandé le 2026-12-05). D'après `StatAlignment` : la
  menthe à partir de la 8e génération.
- **1re et 2e génération** (`PokemonStats.Legacy`) : colonnes « DV » (0 à 15) et « Exp. Stat. » (jusqu'à 65 535), sans
  total ni couleur (pas de nature avant la 3e). 1re génération : une ligne « Spécial » (5 lignes) ; 2e : Atq. Spé. et
  Déf. Spé. à part, avec le même DV et la même expérience.
- **Minecraft** : IV (`IVs.Base`) et EV (`EVs`) lus dans le NBT, valeurs par la formule des jeux et la table d'Écarlate /
  Violet (`PersonalTable.SV`) ; Munja 1 PV ; espèce d'un autre mod : valeurs « ? ». Pas de rubans.
- **Rubans** : tous ceux que porte le Pokémon (`PKHeX.Core.RibbonInfo.GetRibbonInfo`, attention au nom : notre
  `RibbonInfo` le cache dans l'espace de noms), en images de 40 px, nom au survol ; puis « Marques (N) »
  (`RibbonMark…`). Nom : celui de nos rubans comptés, puis des rubans des souvenirs (« Sang-Froid Méga (Sinnoh) »),
  sinon celui de PKHeX (`GameStrings.Ribbons`, espaces retirés). Rang de concours de Hoenn d'un Pokémon de 3e génération
  (`RibbonCountG3Cool`, 0 à 4) : un ruban par rang atteint. Souvenir : son compteur au survol (« 23 / 40 »), image dorée
  au complet ; seulement à partir de la 6e (`IRibbonSetMemory6`) : un PK3 a aussi chez PKHeX un compteur déduit de ses
  rubans, déjà montrés un par un. Aucun : « Aucun ruban. ».
- Images : `outils/images.py rubans` télécharge tous les rubans et Marques de PKHeX (liste `text_Ribbons_fr.txt`).
- Tests : `PokemonSheetTests` (valeurs d'un Carchacrok connu, menthe, 1re / 2e génération, rubans de chaque format,
  Pyrane de `rubis-omega.sav`, fiche bUnit), `CobblemonTests.Pokemon_Stats_FromIvsAndEvs`.

## Groupes du stockage interne : règles en bref

Ajouté le 2026-12-04. Le stockage interne se range en **groupes**, sans limite de taille (page « Mes groupes »,
`/groupes`, rubrique « Mes Pokémon »). « Stockage interne » est le groupe par défaut : il ne se renomme ni ne se supprime.
Le joueur crée, renomme et supprime ses groupes (nom unique dans son compte, 40 caractères au plus) ; un groupe supprimé
rend ses Pokémon à « Stockage interne » et emporte son living dex global. Il déplace ses Pokémon d'un groupe à l'autre
dans « Transfert », un groupe dans chaque colonne (« Ranger » y mène) : en attente jusqu'à « Valider », aucune sauvegarde
n'est réécrite. « Transfert » dépose dans le groupe affiché et retire depuis lui. « Ma collection », le choix d'un Pokémon de la
GTS et des rubans, et le Parc filtrent par groupe ; la GTS récupère dans le groupe choisi. Un living dex global compte un
seul groupe, et un groupe ne sert qu'à un living dex. Doublons et taille de la collection : tous les groupes comptent.
Détails : « Groupes du stockage interne ».

## Sauvegardes stockées (consultation) : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`Pages/Saves.razor`, `Services/StoredSaveService.cs`. Les Pokémon d'une sauvegarde stockée (équipe, boîtes, pension...)
sont dans la collection en **lecture seule** (ni retrait vers un jeu, ni téléchargement `.pkX`) : seul « Transfert »
les déplace, en réécrivant la sauvegarde sur le serveur.

- **Une partie stockée une seule fois sur tout le serveur**, tous comptes confondus : génération + jeu + ID dresseur / ID
  secret + nom du dresseur (`SaveIdentity`) ; dissuasif, pas infaillible. Pas d'ID secret en 1re et 2e génération.
- « Transfert » ne travaille que sur les sauvegardes stockées : il les réécrit sur le serveur (voir plus haut).
- Mise à jour avec moins de temps de jeu : confirmation demandée.
- **« Mettre à jour une sauvegarde »** (en haut de la page, dès qu'une sauvegarde est stockée ; choix de l'utilisateur,
  2026-12-20) : le joueur ne choisit qu'un fichier (un seul à la fois), `StoredSaveService.FindMatchAsync` trouve la
  sauvegarde du compte par l'empreinte de la partie (`SaveIdentity`, ou celle du monde pour un zip), puis le chemin normal
  (`UpdateAsync`, tous ses contrôles). Partie pas encore stockée : « Ajouter » ou « Annuler », jamais ajoutée sans
  confirmation ; celle d'un autre compte : `OtherAccountMessage`. Modifiée sur le serveur et pas téléchargée : refusée par
  `FindMatchAsync`, avant le contrôle des doublons (qui donnerait une autre raison au joueur), avec un bouton
  « Télécharger » dans le message. Messages et questions en haut, avec le nom de la sauvegarde (`PendingUpdate.FromTop`).
  Les boutons « Mettre à jour » des lignes restent (ils refusent une autre partie) ; un monde par son dossier : sa ligne
  seulement. Tests : `SavesPageTests`.
- **Suppression** : « télécharger et supprimer » ou « supprimer sans télécharger », ce second choix refusé par le serveur
  (`StoredSaveService.DeleteWithoutDownloadAsync`) tant qu'une version modifiée sur le serveur n'a pas été téléchargée.
  Une copie est gardée dans `Data/backups/` à chaque fois (non mentionnée au joueur).
- **Copies de sécurité** (choix de l'utilisateur, 2026-12-22, à réduire après la bêta) : 10 au plus par sauvegarde
  (`BankService.KeptBackups`) et 250 Mo par compte (`MaxBackupMegabytes`, sans les envois refusés), les plus anciennes
  supprimées à chaque nouvelle. Celles d'une sauvegarde supprimée : effacées toutes ensemble 30 jours après la suppression
  (`StoredSaveService.ForgetDeletedBackupsAsync`, appelée chaque jour et au démarrage par `BackupCleanup` ; l'âge est celui
  de la plus récente, « supprimee »). Changer un de ces nombres : page « Confidentialité » (elle les lit) et registre des
  traitements. Nom préfixé par la sauvegarde : `s<id>_` (sauvegarde stockée, « Transfert » compris) ; les anciennes
  `t<empreinte de la partie>_` (fichiers envoyés dans « Transfert » avant qu'il ne prenne que des sauvegardes
  stockées) et les copies d'avant ce préfixe ne partent qu'au-delà des 250 Mo du compte. Tout le dossier du joueur est effacé avec son compte
  (`docs/claude/comptes.md`, « Suppression du compte »).
- **Rythme des envois** (`AccountLimiter`, site et 3DS réunis, compté dans `StoredSaveService.InTurnAsync`) : 120 ajouts et
  mises à jour par compte et par heure, un seul traité à la fois par compte, 4 en attente ; au-delà,
  `StoreStatus.TooManyUploads`. Pas pour un envoi accepté par l'administration. Tests : `StoredSaveServiceTests.Uploads_…`.
- **Nombre** : 50 sauvegardes et mondes stockés par compte au plus (`StoredSaveService.MaxSavesPerAccount`, 100 avant le
  2026-12-22 : un compte qui en a plus les garde et les met à jour, sans pouvoir en ajouter) ; la taille
  de la collection ne compte que les Pokémon, une partie vide passerait sinon toujours.
- **Nom de fichier** : il accompagne « Jeu — Dresseur » partout (en dessous, ou « Noire — Ghal · noir.sav » sur une
  ligne). Le journal garde le nom du moment de l'opération (`WalletOperation.SaveLabelOf` ; migration `JournalFileNames`).
- **Jeu exact d'une sauvegarde** (choix de l'utilisateur, 2026-12-17 : partout sur le site, en secours de PKHeX).
  PKHeX ne donne que le groupe pour Rouge / Bleu, Or / Argent, Rubis / Saphir et Diamant / Perle (même format), et
  « Rouge Feu » pour Vert Feuille. `SaveVersion.Exact(sav, nom du fichier)` devine le jeu (rien d'écrit dans le fichier) :
  - Rubis / Saphir, Diamant / Perle, Rouge Feu / Vert Feuille : d'abord **les Pokémon du dresseur** (même nom, ID et
    ID secret, œufs exclus), qui gardent leur jeu d'origine (majorité ; venu d'Émeraude ou de Platine : pas un indice),
    puis **le nom du fichier** (« rubis.sav », « Rubin-Edition », « Version Vert Feuille », « パール » ; mot entier, nom de
    deux mots comme deux mots qui se suivent, japonais partout dans le nom, accents latins retirés mais pas les signes du
    japonais). Choix de l'utilisateur : les Pokémon d'abord, l'indice le plus sûr ;
  - Rouge / Bleu, Or / Argent : `GameBoyGame` (nom du fichier, puis exclusivités : voir « Vrai jeu d'origine… ») ;
  - sans indice, ou à égalité : **le groupe reste** (« Rubis / Saphir », choix de l'utilisateur).
  **Jeu d'arrivée** d'un Pokémon de la 1G ou de la 2G transféré jusqu'à la 6G (aucune case pour les jeux Game Boy) :
  le jeu reconnu de la sauvegarde d'arrivée (`PokemonOrigins.ArrivalGame` : `Exact` sans le nom du fichier, inconnu à
  cet endroit ; les Pokémon du dresseur suffisent pour Rubis / Saphir et Diamant / Perle), sinon le dernier jeu du format
  (Émeraude, SoulSilver). Les attaques apprises restent cherchées dans ce dernier (`LearnVersion`, sans changement).
  La **version de PKHeX ne change pas** (`SAV4DP.Version` ignore toute écriture, `SAV2` lit ses adresses d'après elle,
  `SaveIdentity` en fait l'empreinte) : seul le nom change, `PokemonInfo.GameName(sav, nom du fichier)` (Bleu occidental
  / Vert japonais : `PokemonOrigins.GameName`). Exception, Vert Feuille : `SaveVersion.Refine` change la version (à chaque
  lecture : `StoredSaveService.TryRead`, `SaveSession.Load`, `SaveSession.ReadGameSave` pour une cible), pour son Deoxys
  en forme Défense en combat ; `SaveIdentity` garde Rouge Feu pour l'empreinte.
  Où : `StoredSave.GameName` (enregistrement : listes, Transfert, GTS, échanges, inventaire, synchronisation 3DS ; la
  famille envoyée au homebrew ne change pas), sauvegarde ouverte et cible de « Transfert » (`SaveSession.GameName`,
  `TransferTarget.GameName`), living dex et complétion (sauvegarde reconnue en tête, voir `living-dex.md`). Les
  sauvegardes déjà notées sous un groupe ou « Rouge Feu » sont relues au démarrage (`StoredSaveService.FillGameNamesAsync` ;
  une sauvegarde sans indice garde son nom et sera relue au démarrage suivant). Vérifié sur les vraies sauvegardes :
  `rubis.sav` → Rubis, `perle.sav` → Perle, `argent.sav` → Argent, `rouge.sav` → Rouge, `bleu.sav` → Bleu,
  `vert-feuille.sav` → Vert Feuille (`SaveVersionTests`).
- **Modifiée sur le serveur** (règle anti-copie, `SaveModification`, écrite par `InventoryService.SaveServerChangeAsync`) :
  après un paiement (ou un ancien retrait d'argent), un transfert d'objets, un échange, la GTS ou un dépôt / retrait de Pokémon
  (migration `PokemonMoved`), la mise à jour est bloquée tant que la version
  modifiée n'a pas été téléchargée, puis n'accepte qu'un fichier avec **plus** de temps de jeu, ou à temps égal le fichier
  exact rendu par le serveur (empreinte SHA-256 ; en Game Boy, la même mémoire du jeu, les 32 premiers Ko :
  `StoredSaveService.SameGameBoyMemory`). L'ancienne sauvegarde du jeu est refusée. Dissuasif, pas infaillible.

- **Partie d'un autre compte** : refusée (`OtherAccountMessage`), et signalée à l'administration (`SaveConflicts.RecordAsync`, dans
  `HeldRefusalAsync` et `FindMatchAsync`) : `comptes.md`, « Administration ».

## Souvenirs : à leur propriétaire (2026-12-22)

- Une empreinte se fabrique (PID et ID de dresseur sont publics) : les souvenirs des transferts (`Gen2Memories`, `Gen3Memories`,
  `TransferMemories`, interface `IOwnedMemory`) ont un **propriétaire** (`OwnerId`, dans la clé). Un compte ne lit, n'écrit et
  n'efface que les siens ; toute nouvelle lecture prend `ownerId`, celui du compte qui a le Pokémon (`PokemonCard.OwnerId`).
  `PokemonOrigins` reste commun au serveur (le jeu d'origine seulement).
- Un Pokémon qui change de joueur **emporte ses souvenirs** (`MemoryOwners.GiveAsync` : échange, GTS), sans écraser ceux du
  receveur s'il a déjà le même Pokémon. Compte supprimé : souvenirs effacés (`ForgetAsync`).
- Souvenirs d'avant cette version : donnés au démarrage aux comptes qui ont le Pokémon (`FillAsync`) ; ceux que personne n'a
  restent sous `MemoryOwners.Unknown` (« ? »), gardés et jamais rendus. Pas de clé étrangère, à cause d'eux.
- Tests : `TransferMemoryOwnerTests`, `MigrationsTests`.

## Pokémon donnés à un autre joueur (2026-12-22)

- Choix de l'utilisateur : une vieille copie d'une sauvegarde ne ramène plus un Pokémon donné. `PokemonGifts` retient chaque
  don (échange avec un autre joueur, GTS) : table `GivenPokemon` (donneur, empreinte donnée, receveur, empreinte
  actuelle). Une sauvegarde du donneur (ajout, mise à jour, 3DS) qui contient un Pokémon donné **et toujours chez un autre
  joueur** est refusée en le nommant (`StoredSaveService.GivenRefusalAsync`, statut `Duplicate`).
- Rendu, ou plus chez personne : la sauvegarde passe. Une empreinte que la version stockée de cette sauvegarde contient déjà
  n'est pas comptée (Pokémon revenu). L'empreinte actuelle suit les transferts entre générations (`FollowAsync`, appelé par
  `BankService` et `GtsService`).
- Limites acceptées : un receveur qui retire sa sauvegarde du site libère l'ancienne copie ; dons d'avant cette version non
  retenus ; Pokémon d'événement au même PID confondus. Tests : `GivenPokemonTests`.

## Doublons (vieille copie d'une sauvegarde) : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Un Pokémon déposé peut réapparaître dans une **vieille copie** de sa sauvegarde. Chaque Pokémon a une **empreinte**
(`BankPokemon.Fingerprint`, `Services/PokemonFingerprint.cs`), sans l'espèce, qui ne change pas à l'évolution :

- 3e génération et suivantes : PID + ID dresseur complet (ID + ID secret) ; un transfert descendant peut changer le PID
  (5G → 4G, Zarbi vers la 3G) : le site cherche aussi l'empreinte d'avant, lue dans les souvenirs
  (`TransferMemories.CurrentOfAsync`, 2026-12-19) ;
- 1re et 2e génération (sans PID) : IV + ID dresseur + nom du dresseur + famille d'évolution (environ 1 risque sur 65 000
  de confondre deux Pokémon du même dresseur et de la même famille).

Une sauvegarde dont un Pokémon est déjà **ailleurs dans le compte** (stockage interne ou autre sauvegarde stockée ;
entre comptes, seuls les **Pokémon donnés** comptent : section ci-dessus) est **refusée**, avec 5 noms au plus dans le message : « Mes sauvegardes » (ajout et mise à
jour ; une mise à jour ne se compare pas à sa version précédente, et le contrôle passe avant la question du temps de jeu),
la 3DS (`raison` : `Duplicate`). « Transfert » refuse à la validation le dépôt d'un Pokémon déjà au stockage interne
(déposé entre-temps depuis un autre onglet), avant les retraits. Revers acceptés : Pokémon d'événement à PID fixe ou d'échange en jeu, et un
Pokémon échangé en jeu entre deux parties du même compte (l'« Échange interne » le fait sans ce souci : le Pokémon passe
d'une sauvegarde à l'autre sur le serveur). Empreinte calculée à l'enregistrement, et au démarrage pour les plus
anciens (migration `PokemonFingerprints`). Détails : `docs/claude/collection.md`.

## Filtres de « Ma collection » : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Pastilles de filtres (`Pages/Collection.razor`), aussi dans la fenêtre de choix du « Parc » : génération (d'après le
numéro de Pokédex), type (types récents de l'espèce et de la forme), sexe, nature, talent (ceux de la collection),
IV (minimum par statistique), niveau (« de » / « à », bornes comprises, inversées si besoin), forme, Méga-Évolution
(gemme ou orbe tenus), chromatique, surnom (différent du nom de l'espèce) et œuf. Valeurs d'un filtre en « ou », filtres
en « et » ; les œufs sont exclus dès qu'un autre filtre qu'« Œuf » est actif (leur espèce reste cachée). Tout est gardé
dans l'adresse avec la recherche, l'origine et le tri
(`?generation=1,2&type=feu,eau&sexe=f&iv=pv31,vit25&niveau=20-40&surnom=oui&mega=oui`, `niveau=-29`, `niveau=51-`).

Les mêmes pastilles et la même recherche (espèce ou surnom, casse et accents ignorés) sont au-dessus des Pokémon à
choisir des échanges et de la GTS (`Shared/PokemonPickerBar.razor`, avec le tri : voir `multijoueurs.md`, « Grille des
Pokémon à choisir ») et de l'équipe de combat (`Shared/PokemonPickerSearch.razor`, dans l'ordre des boîtes, sans tri) :
ces Pokémon sont lus dans une sauvegarde, filtrés en mémoire avec les mêmes règles (`PokemonFilterTraits`,
`PokemonSearch.Filter`) ; rien dans l'adresse (gardés le temps de la page). La
recherche ne trouve pas un œuf par son espèce, même chez l'ami. Sur les Pokémon d'un ami, nature et IV ne sont pas
affichés mais se devinent avec les filtres (voulu : choisir « le Pokémon aux bons IV »).

1re et 2e génération : IV ramenés à l'échelle actuelle (× 2 + 1 ; Atq. Spé. et Déf. Spé. = « Spécial »), nature de leur
transfert vers les jeux suivants (expérience modulo 25), pas de talent. Ces caractéristiques sont enregistrées avec
chaque Pokémon (`Services/PokemonTraits.cs`) : la collection filtre en base, sans relire les fichiers.

## Mode compact de « Ma collection » : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Interrupteur « Mode compact » (`?compact=1`, désactivé par défaut) : un dossier par **espèce**, toutes formes réunies,
image de la forme de base non chromatique, nombre de Pokémon en bas à droite ; une espèce à un seul Pokémon garde une
case normale ; tous les œufs dans un dossier « Œufs » (image de l'œuf), toujours à la fin. Recherche, origine et pastilles s'appliquent
d'abord ; dossiers et contenu suivent le tri (placés comme leur premier Pokémon). Tri en plus, en mode compact seulement :
**Quantité** (`?tri=quantite`), les dossiers les plus nombreux d'abord (inversable), à égalité par numéro de Pokédex
croissant, leur contenu par arrivée ; pas proposé dans les préférences ; en quittant le mode compact (ou par un lien sans
lui), le tri du compte reprend. Un dossier ouvert déroule ses Pokémon
dans les cases suivantes ; plusieurs à la fois, pas gardés dans l'adresse. Marche aussi chez un autre joueur. La liste
reste chargée au défilement : une requête regroupe par espèce (`BankService.GetGroupsAsync`), puis seules les cases
visibles sont lues (`CollectionFolderLayout`).

**Survol** des cases de « Ma collection » et des boîtes de « Transfert » (`app.css`, sous `.collection-row` :
`:is(.collection, .box-grid) .slot`) : fond blanc et contour à la couleur du thème (`--bs-primary-rgb`), sauf la case
choisie et le dossier ouvert (qui gardent leur contour), une case vide, verrouillée ou en cours de glissement. Ailleurs
(parc, `CollectionPicker`), le survol discret commun à toutes les `.slot`.

## Taille de la collection : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Chaque compte a une limite (stockage interne + sauvegardes stockées + Pokémon de la GTS, œufs compris) : 1 000 au départ. L'ajout ou la
mise à jour d'une sauvegarde stockée qui la dépasserait est refusé **en entier**, avec un message qui chiffre le manque
(`StoredSaveService`). Un dépôt dans « Transfert » n'est jamais refusé pour dépassement : le Pokémon change seulement de
place. Ce qui réduit la collection n'est jamais bloqué. « Agrandir » achète des lots de 50 emplacements pour 10 000 ₽, payés par une sauvegarde choisie (journal de l'inventaire). Valeurs dans
`Services/CollectionCapacity.cs`. La jauge (`CollectionGauge`) a la même couleur dans tous les thèmes : verte sous 80 %,
jaune de 80 à 95 %, rouge au-delà.

## Œufs : règles en bref

Ajouté le 2026-12-04. Comme dans les jeux, un œuf ne dit rien de son contenu, à personne, propriétaire compris : partout
sur le site, l'image de l'œuf (la même pour tous, Manaphy compris, jamais chromatique) et « Œuf », sans espèce, niveau,
sexe ni étoile ; sa fiche ne montre que le format, la légalité, le dresseur et le jeu d'origine ; son fichier `.pkX`
s'appelle « Œuf ». La recherche et les filtres ne le trouvent pas par son espèce ; la recherche le trouve par « Œuf »
(`BankService.Filtered`, comme `PokemonSearch`). Détails : « Œufs : rien de leur contenu ».

## Envois refusés (hackroms, Pokémon modifiés) : règles en bref
- Contrôle à l'envoi d'une sauvegarde venue du joueur (« Mes sauvegardes », 3DS), jamais sur les écritures du site ni
  les mondes Minecraft ; refus après les autres contrôles. Interrupteur `Bank:ScreenUploads` (coupé dans les tests).
- Refus si un indice : numéro inconnu du jeu (Pokémon, sacs) ; rencontres impossibles d'au moins 5 et 20 % des Pokémon
  capturés par le joueur ; une capacité ou un talent impossible. `LegalityAnalysis` lue par catégorie : géographie,
  région de la console, langue et le reste ne comptent jamais.
- Pokémon connus (version stockée qu'on met à jour, table `SitePokemon` des Pokémon écrits par le site) : seuls les
  numéros hors limites sont contrôlés.
- Message au joueur avec les motifs et les Pokémon (5 par motif) ; envoi gardé (ligne `RefusedUploads`, fichier dans
  `envois-refuses/` de ses copies de sécurité), un seul en attente par joueur et par partie, cinq en tout par joueur.
- Administration → « Envois refusés » : Accepter (chemin normal sans contrôle, sauvegarde dispensée ensuite :
  `ScreeningExempt`), Rejeter (fichier supprimé), Rétablir le contrôle ; confirmés, notés au journal.
