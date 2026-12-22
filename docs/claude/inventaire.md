# Inventaire : argent des sauvegardes, paiements, sacs, objets, CT

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Code : `SaveBag`, `InventoryService`, `SaveMoney`, `Shared/SavePaymentPicker.razor`.

## Argent et paiements (refonte du 2026-12-03)
- Demande de l'utilisateur : plus de dépôt ni de retrait d'argent ou d'objets (peu utilisés). Il a vérifié qu'il ne
  restait rien dans le porte-monnaie ni dans les objets du site : la migration `PayWithSaves` supprime `Wallets` et
  `OwnedItems` sans rien reprendre. Gardés : le transfert entre sauvegardes, le journal (anciennes lignes lisibles :
  `WithdrawFromSave` s'affiche « Retrait d'une sauvegarde (ancien porte-monnaie) », son solde est celui du porte-monnaie).
- `StoredSave.Money` / `BattlePoints` : recopiés par `SaveMoney.Fill` dans `StoredSaveService.Fill` (envoi, mise à jour),
  `ApplyServerVersionAsync` et `InventoryService.SaveServerChangeAsync` (paiement, crédit, transfert, échange, GTS : tout
  ce qui réécrit le fichier). Remplis au démarrage par `FillMoneyAsync` (sauvegardes à `Money` null, hors mondes
  Minecraft) : un fichier illisible reste à null et sera relu au démarrage suivant (sans gravité).
- PCo lus dans PKHeX : `SAV3E.SmallBlock.BP`, `SAV4.BP`, `SAV5.BattleSubway.BP`, `SAV6.BP`, `SAV7.Misc.BP` (uint),
  `SAV8SWSH.Misc.BP`, `SAV8BS.BattleTower.BP` (uint) ; tous les autres jeux : null (pas de case PCo pour eux dans le
  détail). Testé jeu par jeu dans `SaveMoneyTests` et sur les vraies sauvegardes (`RealSavesTests`).
- `PayAsync(owner, saveId, prix, kind, achat)` : sauvegarde revérifiée (au joueur, lisible, assez d'argent), fichier
  réécrit (`ChangedMoney` : relu pour vérifier l'argent), puis `SaveServerChangeAsync` avec l'achat **dans** la
  transaction (`Func<ApplicationDbContext, Task<Purchase>>`) : un achat refusé (parc déjà acheté dans un autre onglet,
  taille maximale atteinte) annule le paiement. Trace `SaveModification.Withdrawn` (« un retrait de X ₽ » dans les
  messages de la règle anti-copie : le joueur doit remettre la sauvegarde téléchargée dans son jeu).
- `CreditAsync` (mode debug) : même chemin, plafonné à `sav.MaxMoney` ; refus si la sauvegarde a déjà le maximum. Pas de
  `Withdrawn` (rien n'est retiré), mais la sauvegarde est quand même modifiée sur le serveur.
- Choix de la sauvegarde : `SavePaymentPicker` (`@bind-SelectedId`), la fenêtre qui l'affiche garde le bouton « Payer »
  désactivé tant que la sauvegarde choisie n'a pas assez (`CanPay`). Sauvegardes chargées à l'ouverture de la fenêtre
  (`InventoryService.MoneyAsync`, colonnes : aucun fichier relu).
- Barre du haut : `WalletState.Balance` = `TotalMoneyAsync` (somme des colonnes) ; rafraîchie par la page qui paie ou
  crédite (`Wallet.RefreshAsync`). Une sauvegarde envoyée ou supprimée ailleurs ne la rafraîchit qu'au prochain chargement.

## Sac (PKHeX 26)
- `var bag = sav.Inventory` (un `PlayerBag`, copie du sac), modifier `bag.Pouches` (ou `bag.GetPouch(type)`,
  `pouch.GiveItem(bag, ...)`), puis **`bag.CopyTo(sav)`** ; `sav.Inventory` n'est plus affectable.
- PC d'objets (`InventoryType.PCItems`, 1re à 3e génération) : lu et modifié seulement comme `BagPlace.Pc`.
- Après un retrait, `ClearCount0()` seulement sur les poches vidées.
- Les poches changent d'un jeu à l'autre (Balls avec les objets en Noir 2, baies de Let's Go avec les Balls...) : chercher
  un objet dans toutes les poches avec `CanContain`, jamais par type de poche.
- Or/Argent/Cristal : PKHeX **n'écrit pas une quantité de CT tombée à zéro** (poche CT/CS, un octet par numéro) ;
  `SaveBag.ClearEmptiedMachines` remet ces octets à zéro (position de la poche lue par réflexion, champ interne `Offset`).

## Numéros d'objets
- 3e génération : `ItemConverter.GetItemOld3` / `GetItemFuture3` ; 2e : `GetItemFuture2` (128 : sans équivalent) /
  `GetItemOld2` ; Rouge/Bleu : table `SaveBag.Gen1Items` (PKHeX n'a rien).
- Depuis PKHeX 26, la 2e génération sort directement dans la numérotation des jeux suivants (Noigrumes Bleue/Jaune : 486/487).
- **Objet tenu** : `PKM.HeldItem` est le numéro du jeu du Pokémon (139 : Baie Oran en 3e génération, Lettre Invit
  ensuite ; 173 : la « Baie » d'Argent). Pour le nommer ou l'afficher, passer par `SaveBag.HeldItem(pk)` (numéro de 4e
  génération et suivantes, 0 sans équivalent) : `PokemonInfo.Describe` (fiche d'un Pokémon, choix de l'équipe d'un
  combat) et `BattleTeam.ToSet`. Bug corrigé le 2026-11-14 : la fiche affichait « Lettre Invit » pour une Baie Oran.
  Restent au numéro du jeu, exprès : `BankPokemon.HeldItem` et `RibbonTracker.HeldItem` (ils ne servent qu'à l'image
  d'une Méga-Évolution ou d'une Primo-Résurgence, objets de la 6e génération et suivantes, numéros au-delà de ceux des
  vieux jeux), l'évolution par échange (`TradeService.Everstone`, `evo.Argument` : numéros du jeu).

## CT
- Un même numéro n'apprend pas la même capacité selon le jeu : stockage par capacité (`SaveBag.MachineKey`).
- Correspondances dans `SaveBag` ; Épée/Bouclier et Écarlate/Violet ont un ordre particulier (commentés), vérifiés par
  des valeurs connues dans les tests (Séisme : CT26, DT10, CT149).
- Les CS ne sont jamais touchées.

## Tri d'un onglet
- Dans l'adresse (`?tri=nom&ordre=desc`, pour l'onglet affiché), sinon le tri par défaut du compte pour cet onglet
  (« Préférences », voir `comptes.md`) ; plus de `localStorage` (l'ancienne clé `monsuta-potaru.inventaire.tris` n'est
  plus lue). Un tri changé reste pour la visite (`sorts`) ; changer d'onglet réécrit `tri` / `ordre` pour le nouvel onglet.
- `ItemSortBy` / `ItemSort` sont dans `Services/SortPreferences.cs` ; les noms des onglets dans l'adresse :
  `SiteSorts.InventoryTabs` (aussi les clés des préférences).

## Ajouter une catégorie d'objets
Même modèle que les Pokéballs, médicaments, baies et CT :
- `ItemCategory` et la liste d'objets dans `SaveBag` (`CategoryOf`, `KeyOf`, `Capacity`) ;
- `ItemCategories.All` (onglet et texte de l'onglet vide) ;
- des tests dans `InventoryServiceTests`, des objets dans la sauvegarde d'exemple Platine, le manuel du développeur.
- « Objets » est la catégorie fourre-tout (tout ce qui n'est dans aucune autre, limité aux poches `SaveBag.ItemPouches`) :
  une nouvelle catégorie (les bonbons, envisagée) se teste avant elle dans `CategoryOf`.
- Objets rares, Lettres, Cristaux Z et CS : jamais touchés.
- Pas de migration : les objets ne sont lus que dans les sauvegardes.

## Transfert entre deux sauvegardes (`Pages/InventoryTransfer.razor`)
- Service : `InventoryService.TransferBetweenSavesAsync(owner, gauche, droite, SaveItemMove[])`, un déplacement par
  (sauvegarde de départ, endroit de départ, endroit d'arrivée, objet). Dans chaque sauvegarde : `SaveBag.Withdraw` de tous
  les endroits, puis `SaveBag.Deposit` (un objet envoyé libère sa place), fichier relu (`Written`), puis
  `SaveServerChangeAsync` avec **les deux** changements (liste) : une transaction, deux traces `SaveModification`.
- Page : les objets en attente sont gardés par (colonne, endroit de départ, endroit d'arrivée, objet). Renvoyer un objet
  vers l'endroit d'où il vient annule d'abord l'envoi inverse. Le maximum d'une ligne (`Sendable`) reprend
  `ItemSource.CapacityIn` et `LockedMachines` de l'autre sauvegarde, sur l'état après les envois en attente ; ce que la page
  ne voit pas (20 objets différents dans le sac de Rouge / Bleu, seuil de 80 CT avec l'autre endroit) est refusé par le
  service à la validation, avec son message.
- **Cacher les grisés** (demandé le 2026-11-15) : interrupteur au-dessus des colonnes, commun aux deux, dans l'adresse
  (`?invalides=caches`, absent : montrés). Cache **toutes** les lignes grisées (`Row.Problem` : inconnu de l'autre jeu,
  CT absente, refus du PC, sac plein, seuil de 80 CT : choix de l'utilisateur), **sauf celles qui bougent**
  (`Hideable` : badge + ou −, sinon la ligne envoyée disparaîtrait quand le sac d'en face se remplit). Compteur des
  grisés / cachés à côté (endroits affichés, tous onglets) ; pastilles des onglets sur les seules lignes visibles ;
  onglet vide par ce filtre : « Tous les objets de cet onglet sont cachés… » ; à l'ouverture, premier onglet qui a des
  objets visibles.
- Tri : un par colonne et par onglet, pour la visite seulement (pas dans l'adresse : deux colonnes), au départ celui du
  compte (`PreferencesService`, `SortPreferences.InventoryFor`), comme la page « Banque d'objets ».
- Glisser : `wwwroot/js/transfert-objets.js` (module, `init(root, dotnet)` → `dispose`), appelle `Drop(colonne, objet)`
  (`[JSInvokable]`, revérifié). Champ du compteur recréé à chaque saisie (`@key` avec `typed`) : sinon un nombre ramené
  dans les bornes à la même valeur qu'avant reste affiché tel que tapé (Blazor ne réécrit pas un attribut inchangé).
- Le glisser au doigt n'a pas pu être essayé sur un vrai téléphone (l'émulation du navigateur envoie des clics de souris).

## Tester
- Payer dans un test : `TestDatabase.SetMoneyAsync(owner, argent)` (sauvegarde « Bourse » de Noir 2 créée ou réécrite,
  rend son identifiant ; `GiveMoney` dans les tests de pages) et `TestDatabase.PayAsync` (achat sans effet).
- Les passes de mutation ci-dessous sont **d'avant la refonte** (porte-monnaie, retraits, dépôts) : à refaire.
- Test de mutation du 2026-11-26 (Stryker, voir `ci-cd.md`) sur `InventoryService.cs` et `SaveBag.cs`, avec les seuls tests
  de l'inventaire (`test-case-filter` `FullyQualifiedName~MonsutaPotaru.Tests.Inventory`, 17 min) : 68,9 % (service
  63,5 %, `SaveBag` 76 %). Les mutants non couverts de `BuyCollectionSlotsAsync` viennent du filtre (testé dans
  `CollectionCapacityTests`).
- Trous trouvés ce jour-là, bouchés par un test chacun dans `InventoryServiceTests` : crédit d'un objet déjà dans
  l'inventaire (`+` → `-` survivait), requêtes des sources et du transfert sans le filtre du propriétaire (`&&` → `||` :
  un autre joueur n'avait jamais de sauvegarde dans ces tests, ou le transfert en voyait trois), retrait d'un objet réparti
  sur plusieurs emplacements, octets des CT de la 2e génération au-delà de la CT01 (indice 0 : `offset + i` =
  `offset - i`), dépôt dans le PC jugé d'après le nombre du sac, débit concurrent et conflit de version jamais provoqués.
  Puis les refus vérifiés avec leur message exact (`Assert.Equal(new ItemTransferResult(false, "…"), …)` : avec `Ok ==
  false` seul, le refus pouvait venir d'une autre vérification) et les tests de pages qui passaient toujours.
- Seconde passe, le même jour : 75,0 % (service 71,7 %, `SaveBag` 79,5 %) ; 80,1 % sans `BuyCollectionSlotsAsync`, contre
  74,6 % avant. 43 mutants en `Timeout` cette fois (1 la première), sur des lignes sans effet (journalisation, textes) :
  la machine, pas les tests ; comparés mutant par mutant avec la passe précédente, ceux qui survivaient y sont comptés
  survivants. Rapports JSON : `StrykerOutput/<date>/reports/mutation-report.json` (`files[].mutants[].status`).
- Le test de Rouge Feu ne vérifiait le PC que s'il avait des objets : il est vide dans `rouge-feu.sav` (début de partie),
  le test y met donc 2 Potion. Son ancien `if` attrapait par hasard un autre mutant (objets rares de Cristal pris pour ceux
  d'Émeraude : Super Bonbon, Plongée Ball et Baie Ceriz cachés) : `SaveBag_ThirdGeneration_HidesOnlyItsOwnKeyItems`.
- Survivants restants, laissés exprès : textes (messages de réussite, onglets vides, libellés), filtres `> 0` / `>= 0`
  sur des listes déjà sans zéro, vérifications faites deux fois (PC refusé par le service puis par `SaveBag`), bornes des
  conversions de numéros, tables des CT de Noir / Blanc, Rubis Oméga, Let's Go et Légendes Z-A (libellé « CT », réutilisable).
- Passes du 2026-11-29 sur `InventoryService.cs` seul (tests de l'inventaire, de la capacité de la collection, de la banque,
  du parc, des mondes Minecraft, de la synchronisation 3DS et des statistiques) : 76,4 % → 90,8 %. Trous bouchés : achat
  d'emplacements (prix exact, porte-monnaie et limite d'un **autre joueur** qui en a, messages au singulier et au pluriel,
  100 000 lots au plus), sauvegarde illisible (`Data` remplacé en base : retraits, listes, transfert), conflits du retrait
  d'argent et du transfert, copies de sécurité du dépôt et du transfert relues, valeurs du navigateur (quantité négative
  pour le PC seulement, 0 pour le PC d'un jeu sans PC, réception seule dans le PC d'un jeu sans PC), solde noté au
  journal (un autre joueur avec un porte-monnaie), ordre des sources et des lignes de même heure, textes du journal
  comparés en entier (« PC : » ou « Reçu : » vides, « (sac) » / « (PC) »), textes des onglets vides (champ statique :
  vérifiés à la main). Restes, tous équivalents ou inaccessibles : `docs/qualite-tests.md`.
- Le nombre de lots d'un refus d'achat s'écrit sans espace (« 100000 lots coûtent… », `{lots}` sans format) : sans
  importance tant que personne n'en achète autant.
- Autre onglet au milieu d'une opération : `_db.Inventory(intercepteurs)` (`TestDatabase`), avec un `DbCommandInterceptor`
  qui vide l'inventaire juste avant le débit, ou un `SaveChangesInterceptor` qui change la `Version` juste avant
  l'écriture ; les deux agissent dans la transaction du service, annulée avec elle.
- Mutants sans doute équivalents : `reusable` des CT de la 5e à la 7e génération (Noir 2 et Soleil / Lune sont vérifiés à
  1 par sac et le mutant survit : la poche de PKHeX doit déjà s'arrêter à 1, non vérifié), `Version--` au lieu de `++`
  (le jeton change quand même), journalisation. Celui de Légendes Z-A n'est pas équivalent : aucun test ne lit ses CT.

## Inventaire (Pokédollars et objets) : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`Pages/Inventory.razor`, `Services/InventoryService.cs`, règles des sacs dans `Services/SaveBag.cs` ; détails :
`docs/claude/inventaire.md`.

- **Sacs affichés** (`ListItemSourcesAsync`) : lus une fois par version du fichier (`SaveSummaryCache.BagAsync` :
  `securite.md`, « Fichiers des sauvegardes »). Une nouvelle valeur tirée du sac s'ajoute à `SaveBagContent`. Une écriture
  (paiement, transfert) repart toujours du fichier.
- **Le site ne garde ni argent ni objet** (refonte du 2026-12-03 : plus de porte-monnaie, de retrait ni de dépôt ; tables
  `Wallets` et `OwnedItems` supprimées par la migration `PayWithSaves`). Tout reste dans les sauvegardes stockées.
- Page en **lecture seule** : deux cases, **Pokédollars** et **PCo** (Points Combat), totaux de toutes les sauvegardes
  stockées ; un clic ouvre le détail par sauvegarde (de la plus riche à la moins riche ; PCo : seulement les jeux qui en
  ont). Puis les objets des sauvegardes, un onglet par catégorie (`?onglet=baies`), source `?source=sauvegarde-3` (« Tout »
  par défaut, additionne les sauvegardes ; une source inconnue, comme l'ancienne `interne`, revient à « Tout »). Grille : colonnes automatiques mesurées par le navigateur (`.item-grid-probe`, `watchGridColumns` dans
  `wwwroot/js/app.js`) ou fixées au curseur ; vue et colonnes retenues par le navigateur ; tri de l'onglet dans l'adresse (`?tri=nom&ordre=desc`),
  sinon celui du compte (« Tris par défaut »).
- **Argent et PCo en colonnes** (`StoredSave.Money`, `StoredSave.BattlePoints`, `Services/SaveMoney.cs`) : recopiés à
  chaque écriture du fichier, remplis au démarrage pour les sauvegardes d'avant (`StoredSaveService.FillMoneyAsync`) ; null
  pour un monde Minecraft. PCo : Émeraude, 4e à 7e génération, Épée / Bouclier, DEPS ; ailleurs, pas de PCo. Barre du
  haut : le total des Pokédollars (`WalletState`, `WalletLink`).
- **Payer** (emplacements de la collection, parc, agrandissement) : le joueur choisit **une** sauvegarde
  (`Shared/SavePaymentPicker.razor` : recherche sans accents sur le jeu, le dresseur ou le fichier ; tri par argent ou par
  nom ; une sauvegarde qui n'a pas assez est grisée avec ce qui manque). `InventoryService.PayAsync` revérifie que la
  sauvegarde est à lui et son argent, puis paie et fait l'achat dans **une seule transaction** (un achat refusé annule le
  paiement), copie avant/après, sauvegarde **modifiée sur le serveur** (trace « un retrait de X ₽ ») et ligne de journal
  (solde : l'argent laissé dans la sauvegarde). Le message rappelle de la télécharger et de la remettre dans le jeu.
- **Mode debug** : les montants fixes vont dans une sauvegarde choisie de la même façon, sans dépasser le maximum de son
  jeu (`InventoryService.CreditAsync`).
- **Journal** : paiements, crédits du mode debug, transferts entre sauvegardes ; les anciennes lignes (retraits, dépôts)
  restent lisibles.
- **Objet tenu** par un Pokémon : nommé par son numéro de 4e génération et suivantes, comme dans l'inventaire
  (`SaveBag.HeldItem`), jamais par le numéro du jeu du Pokémon (la 2e et la 3e génération ont les leurs).
- Catégories : `SaveBag.ItemPouches` (objets ordinaires), `BallItems`, `MedicineItems`, `BerryItems`, CT et DT.
- **Jamais montrés ni touchés** (ne pas bloquer la progression) : CS (même quand toutes les CT sont retirées), objets
  rares, Lettres (`SaveBag.MailItems`), Cristaux Z (dans Let's Go, la poche de ce type a les PP Plus : seuls ceux d'une attaque
  oubliée y sont rendus, `SaveBag.GivePpUps`, voir `collection.md`), Baie Enigma de 3e génération, baies plantées, objets d'Or / Argent
  sans équivalent. Chaque jeu décide de la poche : un objet rare chez lui est refusé au dépôt. Rouge / Bleu (pas de poche
  « Objets rares ») : seuls les objets de la table de conversion passent.
- Un objet est repéré par son **numéro PKHeX de 4e génération et suivantes** ; la 2e et la 3e sont converties par PKHeX,
  Rouge / Bleu par une table du site ; baies d'Or / Argent / Cristal vers leur équivalent, Appât Ball ajoutée à la main,
  Noigrumes Bleue et Jaune remises dans l'ordre. Objet cherché dans toutes les poches.
- **CT et DT par capacité**, pas par numéro : au dépôt, celle qui apprend la capacité dans le jeu choisi ; aucune (ou une
  CS seulement) : refusé. Correspondances : listes PKHeX dans `SaveBag`.
- Pas de limite sur le site ; le jeu limite au dépôt (objet inconnu du jeu, maximum du sac : 999 en 4e et 5e, 99 de la 1re
  à la 3e et pour les CT de la 4e, 20 objets différents dans le sac de Rouge / Bleu, 50 dans le PC). CT réutilisable : 1
  par sac. **CT à usage unique** : à 80 exemplaires ou plus dans une sauvegarde (sac et PC), cette CT y est cachée et
  bloquée, un dépôt ne peut pas l'y amener (`SaveBag.LimitedMachineThreshold`).
- Après un transfert ou un paiement, la sauvegarde est **modifiée sur le serveur** (voir « Sauvegardes stockées »).
- **Transfert entre deux sauvegardes** (`/inventaire/transfert?gauche=3&droite=5`, `Pages/InventoryTransfer.razor`,
  `InventoryService.TransferBetweenSavesAsync`) : la seule façon de déplacer des objets, dans les deux sens, glisser-déposer
  (souris, ou appui long au doigt : `wwwroot/js/transfert-objets.js`) ou bouton flèche, compteur par objet (1 au départ,
  borné à ce que l'objet a et à la place dans l'autre). Mêmes règles qu'un retrait puis un dépôt : un objet refusé par
  l'autre jeu est grisé (raison au survol) ; un interrupteur cache les grisés des deux colonnes (`?invalides=caches`),
  sauf un objet qui bouge déjà, et les pastilles des onglets ne comptent alors que les visibles ; CT par capacité ; onglets Sac / PC de la 1re à la 3e génération. Rien n'est
  écrit avant « Valider » : dans chaque sauvegarde, retraits puis dépôts ; les deux écrites en **une seule transaction**
  (refus de l'une : aucune ne change), copies avant/après, **les deux modifiées sur le serveur**, une ligne de journal
  par sauvegarde (`TransferItemsBetweenSaves` : envoyé, reçu).
