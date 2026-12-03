# Ma collection : colonnes calculées, doublons, mode compact

README : « Filtres de « Ma collection » », « Mode compact de « Ma collection » », « Doublons ».

## Colonnes remplies à l'enregistrement et au démarrage
- Filtres (`Type1`, `Nature`, `IvHp`... : `PokemonTraits.Fill`) : remplis à l'enregistrement (`BankService.CreateEntry`)
  et au démarrage pour les Pokémon plus anciens (`FillFilterDetailsAsync`, repère : `Nature` null). Un nouveau filtre qui
  demande une nouvelle colonne suit le même chemin.
- `BankPokemon.Fingerprint` (doublons, `PokemonFingerprint`) : même chemin (repère : null ; vide si illisible).
- `BankPokemon.Gender` et `HeldItem` : voir `images.md`.
- `StoredSave.Money` et `BattlePoints` (argent et PCo des sauvegardes stockées) : même chemin (`FillMoneyAsync`, repère :
  `Money` null), voir `inventaire.md`.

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

## « Dépôt / Retrait » : sauvegardes stockées seulement
- Aucun envoi de fichier : la page ouvre une sauvegarde stockée (`BankService.OpenAsync`, qui revérifie le compte) choisie
  dans `StoredSaveCombobox` (mots tapés cherchés chacun dans « Jeu — Dresseur · fichier », `CompareOptions.IgnoreCase |
  IgnoreNonSpace` ; une option se choisit sur `mousedown` avec `preventDefault`, sinon la perte du focus fermerait la liste
  avant le clic). Le choix va dans l'adresse (`?sauvegarde=<id>`, `NavigateTo(..., replace: true)`) ; une adresse
  trafiquée tombe sur « n'est plus dans Mes sauvegardes ».
- `SaveSession` est par circuit : en revenant sur la page sans rien en attente, la sauvegarde est **relue** (elle a pu
  changer : échange, GTS, mise à jour, achat payé par elle — `OnPurchase` la relit aussi). Avec des modifications en
  attente, la liste est grisée et la validation compare `SaveSession.StoredVersion` à `StoredSave.Version`.
- `CommitAsync` : dépôts et retraits, puis `ApplyServerVersionAsync` (jeu) ou `ApplyServerWorldVersionAsync` (monde) avec
  `PokemonMoved`, dans une seule transaction. Pas de contrôle de la taille de la collection : les Pokémon ne font que
  changer de place (la jauge n'a plus de « en attente »).
- Tests bUnit : deux pages rendues dans le même test reçoivent toutes deux un `NavigateTo` (paramètre d'adresse) et
  partagent la `SaveSession` ; vérifier sur la page déjà affichée. Double clic sur « Valider » : un intercepteur d'EF
  (`GateBeforeSave`, `TestDatabase.FactoryWith`) bloque la première validation.

## « Dépôt / Retrait » : Pokémon incompatibles grisés
- `Bank.razor` `Incompatibility(entry)` : `SaveSession.WithdrawalProblem` (espèce, conversion, `EvaluateCompatibility`,
  rien d'écrit ; `TryWithdraw` passe par la même méthode `Prepare`). Calculé à la demande pour la page affichée (30 au
  plus), gardé par identifiant tant que `Session.Save` (ou `Session.Minecraft`) est le même objet (`checkedSave` ; `Reset` et un nouveau
  chargement créent un autre `SaveFile` : le cache repart de zéro). Sans sauvegarde : rien n'est grisé.
- Gris : `PokemonSlot Locked` (style commun, voir `parc.md`). Un clic affiche la raison (`Show`), sans sélectionner ;
  Maj+clic, « Tout sélectionner », le glisser et « Retirer (N) » sautent les grisés. Le double clic ouvre quand même sa fiche.

## « Dépôt / Retrait » : disposition
- Trois colonnes : sauvegarde, stockage interne, modifications en attente (`PendingChanges` : déposés puis retirés, une
  `PokemonSlot` par Pokémon dans `.pending-item`, bouton `.pending-undo` « × » qui annule ; « Valider » / « Tout annuler »
  dessous). Un déposé se lit dans `PendingDeposit` (case d'origine dans le titre), un retiré dans sa case de la sauvegarde.
- Plus de vue « Détails » : « Déposer (N) » / « Retirer (N) » sont dans la barre de chaque boîte (sélection sans les
  verrouillés, grisés, déjà retirés). La fiche (`PokemonCard`, seule avec « Fermer », fenêtre `.collection-dialog`)
  s'ouvre au double clic (`PokemonSlot.OnDoubleClick`) : un double clic envoie d'abord deux clics, donc il ne doit rien
  faire d'irréversible au clic (d'où le « × » plutôt qu'un clic pour annuler) ; `.slot` en `user-select: none` (sinon
  surlignée). Pas de téléchargement du `.pkX` sur cette page (« Ma collection » le propose). bUnit : `DoubleClickAsync`
  ne déclenche que `dblclick`, sans les deux clics.
