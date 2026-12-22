# Statistiques

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Page `Components/Pages/Statistics.razor` (deux adresses : `/statistiques` et
`/joueurs/{pseudo}/statistiques`), service `Services/StatisticsService.cs`, blocs `Shared/LivingDexStatsBlock.razor`,
`Shared/RibbonStatsBlock.razor`, `Shared/CompletionStatsBlock.razor`.

## Choix de l'utilisateur (2026-11-09)
- Onglets à gauche comme « Mon compte » (`nav-pills flex-lg-column`, `col-lg-3 col-xxl-2`), en ligne au-dessus sous
  992 px CSS. Pourcentages en barres (`LivingDexProgress`, `Owned` = dixièmes de pour cent, `Total` = 1 000, `ValueText`
  pour le lecteur d'écran), nombres en tuiles (`.stat-tiles`). Pas « tous les living dex » dans le titre du général.
- **Pokédollars cumulés = possédés + dépensés** (nom choisi par l'utilisateur le 2026-12-03, ex-« Argent déposé » :
  le porte-monnaie n'existe plus). Possédés : somme de `StoredSaves.Money` (null exclus : mondes Minecraft). Dépensés :
  `Amount < 0` dans `WalletOperations` (tout achat futur y entre tout seul). Les entrées du journal (crédits du mode
  debug, anciens retraits) ne comptent pas à part : un crédit est déjà dans l'argent de la sauvegarde. Trois tuiles :
  cumulés, possédés, dépensés (`MoneyStats(Owned, Spent)`, `Cumulated`). Une tuile des PCo a été proposée, pas faite.
- Living dex : **moyenne** des pourcentages (pas le total des cases), **chromatiques à part**, le général dans le
  **plus grand mode** (`Modes[^1]`). Un mode caché parce qu'identique à un autre ne compte pas : même règle que les modes
  affichés. **1re génération** : seulement en régional (demandé le 2026-11-15 ; avant, en national).
- Visible sur le profil : `PublicPages.Statistics` (16). Migration `StatisticsVisibility` : `PublicPages | 16` pour
  **tous** les comptes existants (pas seulement ceux qui montraient tout). Les trois onglets pour un visiteur (le solde se
  voit déjà dans son Inventaire).
- **Rubans et complétion dans « Défis »** (demandés le 2026-11-15, « comme pour les living dex ») :
  - rubans sur les **Pokémon suivis** (pas toute la collection) : rubans gagnés, **chaque ruban d'un souvenir compte**
    (Souvenir Concours à 12 = 12, comme la complétion sur 88), rubans par Pokémon, complétion moyenne ; tuile « Pokémon
    complets » ajoutée (non demandée, proposée) ;
  - complétion : moyenne générale, puis les six sections, chacune **sur les complétions qui l'ont** (Rouge / Bleu / Jaune
    n'entrent pas dans « Quêtes annexes ») ; tuile « Complétions à 100 % » ajoutée (proposée) ;
  - visiteur : la case « Statistiques » suffit (les moyennes se voient même si ses pages Rubans ou Complétion sont
    cachées), sans lien.
- Pas de cache : chaque onglet calcule à sa première ouverture, gardé pour la visite (`??=` dans `OnParametersSetAsync`,
  remis à zéro si le joueur affiché change). Seul le monde de la complétion All the Mons est gardé (`WorldStepsCache`).

## Pièges
- Une seule moyenne exacte (`StatisticsService.Mean`, fractions `BigInteger`) pour les living dex, les rubans et les
  complétions ; le pourcentage d'une complétion vient de `CompletionProgress.AverageFraction` (celle du tri de la vue
  générale), pas de `Tenths` (déjà arrondi). Résultats réutilisés : `LivingDexAverage` (nombre, complets, dixièmes).
- Une sauvegarde illisible donne une complétion sans section : 0 % dans le général, **jamais complète**
  (`CompletionProgress.Complete` est vrai sur une liste vide).
- `RibbonService.ListAsync` remet à jour les suivis du joueur affiché (`RefreshAsync`), même pour un visiteur : voulu,
  ce sont les mêmes chiffres que sa page.
- Blazor retire les espaces en fin de texte avant un `@if` : « pour l'instant.Crée-en » ; l'espace s'écrit `@(" ")` au
  début du `<text>` (test `Challenges_RibbonsAndCompletions`).
- La moyenne se calcule en `BigInteger` (fractions exactes) : en `double` ou `decimal`, 1/3 + 2/3 donnait 49,9 %.
- `LivingDexGames.Percent` met une espace insécable avant « % » : dans les tests, comparer à `LivingDexGames.Percent(…)`,
  pas à une chaîne tapée.
- `LivingDexService.ProgressAsync` lit chaque sauvegarde une fois pour tous ses modes (`EntriesAsync` à plusieurs modes ;
  le sac seulement si un mode en a besoin) ; le global, ses exemplaires une fois (`GlobalCopiesAsync`). Tout changement
  du comptage d'un living dex passe par `Entries` / `GlobalEntries` : la vue générale, la page et les statistiques
  restent d'accord (test `LivingDex_SameCountsAsTheOverview_ShinyApart`).
- Le champ injecté ne peut pas s'appeler `Statistics` (nom du composant) : `Stats`.
- `MigrationsTests` : un compte ajouté en SQL après la migration `Friends` échoue (`Audience` sans valeur par défaut) ;
  l'ajouter à `ProfileVisibility`, puis migrer.
- Onglet Multijoueurs : **Échange** et **Combat** (test `Multiplayer_TradesAndBattles` : six tuiles). Le bloc Échecs y
  était du 2026-11-22 (arrivée des échecs) jusqu'à l'onglet Mini-jeux, le même jour.

## Onglet Mini-jeux (demandé le 2026-11-22)
- Demande : section Mini-jeux, groupes « Générale » (parties jouées, gagnées, perdues, nulles, joueurs différents, mini-jeu
  favori) et « Échecs » (les mêmes, pièces prises et perdues, équipe la plus jouée). `?onglet=mini-jeux`, après
  Multijoueurs.
- Choix de l'utilisateur : bloc Échecs **déplacé** de Multijoueurs (pas de chiffres en double) ; parties d'avant la
  migration `ChessCaptures` à **0 pièce**, sans mention ; **invités sans compte** hors des joueurs / adversaires
  différents (mais leurs parties comptent) ; favoris en **nom + nombre de parties** (`.stat-note` sous la valeur ;
  équipe sans « Équipe », `ChessTeam.ShortName`), à égalité le **plus récemment joué**, « — » sans partie.
- **Agencement** (demandé ensuite, le même jour) : groupes titrés (`.stat-group-title`) ; Générale : **Parties**
  (Jouées, Gagnées, Perdues, Nulles, Joueurs différents), **Favori** ; Échecs : **Parties** (les mêmes, Adversaires
  différents), **Pièces** (Prises, Perdues), **Équipe favorite** : **une seule carte** (`.stat-team`) avec le nom
  (« Psy »), le nombre de parties et le **détail de ses Pokémon** (`Shared/ChessTeamList.razor`, la liste du choix des
  équipes, sortie de `Chess.razor`).
- **Tuiles** (`.stat-tiles`, toute la page) : 12rem chacune, en flex, **à la ligne seulement quand la place manque**
  (demandé ensuite ; avant : une grille de 40rem au plus, trois par ligne).
- **Cache-cache** (ajouté le 2026-11-23, `docs/claude/cache-cache.md`) : bloc `.stat-hide-seek`, groupes **Parties**
  (Adversaires différents : tous les joueurs de ses parties qui ont un compte) et **Recherche** (Pokémon trouvés). Pour
  ce jeu à plusieurs, `MiniGamePlay` porte une **liste** d'adversaires (`Opponents`, vide pour un invité aux échecs).
- Code : `Services/MiniGames.cs` (`MiniGamePlay` : jeu, adversaires qui ont un compte, date, résultat ;
  `MiniGameStats.From`, `MostPlayed` ; `MiniGameService` : général, échecs et cache-cache). `ChessService.PlaysAsync`
  (ses parties vues de son côté), `ChessStats.From`. Un nouveau mini-jeu : ses parties en `MiniGamePlay` ajoutées dans
  `MiniGameService.StatsAsync`, et son bloc.
- Prises : `ChessRecorder.RecordAsync` compte les `ChessStep` avec `CapturedId` par couleur (`WhiteCaptures`,
  `BlackCaptures`). Migration `ChessCaptures` **écrite à la main** (pas de `dotnet ef` sur le poste) : designer = le
  snapshot mis à jour ; `MigrationsTests.Migrations_MatchTheModel_AndChessCapturesKeepsOldGames` vérifie
  `HasPendingModelChanges` (garde pour toute migration écrite à la main) et la partie déjà enregistrée.
- Tests : `MiniGameStatsTests` (égalités, invités), `ChessHubTests.FinishedGames_AreRecordedAndCounted` (une prise
  réelle), `StatisticsPageTests.MiniGames_GeneralChessAndHideSeek` (vingt tuiles, groupes, six Pokémon de l'équipe, notes,
  invité, égalité d'équipes, cache-cache).

## Statistiques : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Détails : `docs/claude/statistiques.md`.

- `/statistiques` (menu du pseudo) et `/joueurs/{pseudo}/statistiques` (case « Statistiques » de « Visibilité », cochée
  pour tous les comptes à son arrivée : migration `StatisticsVisibility`). Onglets à gauche, en ligne au-dessus sur un
  écran étroit : **Générale**, **Défis**, **Multijoueurs**, **Mini-jeux** (`?onglet=defis`, `?onglet=multijoueurs`,
  `?onglet=mini-jeux`). Chaque onglet est
  calculé à son ouverture, sans cache (`Services/StatisticsService.cs`), sauf la progression des complétions, gardée par
  version de leur sauvegarde (`SaveSummaryCache`).
- **Pokédollars possédés** : l'argent des sauvegardes stockées (colonne `Money`). **Pokédollars dépensés** : montants
  négatifs du journal (emplacements, agrandissements, parcs). **Pokédollars cumulés** : les deux additionnés (les entrées
  d'argent du journal, crédits du mode debug ou anciens retraits, ne comptent pas).
- **Living dex** : les normaux (globaux compris) et les chromatiques **à part**. Pourcentage = **moyenne** des
  pourcentages des living dex (chacun pèse autant ; fractions exactes, arrondi vers le bas comme les barres : 100 %
  seulement quand tous sont complets). Un living dex ne compte que dans les modes qu'il a (`LivingDexGames.Modes` : un
  Rouge, Régional seulement, n'entre ni dans le national ni dans le complet) ; le **général** prend chacun dans son plus
  grand mode (Complet, Ultime pour les globaux, Régional pour la 1re génération, son seul mode pour un chromatique d'un jeu). **Complété** : 100 % dans le
  mode. Même comptage que la vue générale (`LivingDexService.ProgressAsync`).
- **Rubans** (onglet Défis) : sur les **Pokémon suivis** seulement (« Rubans », les partis avec leurs derniers rubans
  connus) : rubans gagnés en tout, **chaque ruban réuni dans un souvenir compte** (comme la complétion sur 88), rubans
  par Pokémon (dixièmes, arrondi vers le bas), complétion moyenne (moyenne exacte, même règle que les living dex),
  Pokémon complets.
- **Complétion (100 %)** (onglet Défis) : moyenne des pourcentages globaux des complétions (un 0 % pour une sauvegarde
  illisible), puis de chaque section **sur les seules complétions qui l'ont** (pas de quêtes annexes en 1re génération ;
  le Pokédex d'All the Mons compte avec ceux des jeux ; Quêtes et Succès d'All the Mons n'apparaissent que si une
  complétion les a) ; complétions à 100 %. Même comptage que la vue générale (`CompletionService.ListAsync`).
- Un visiteur voit les rubans et les complétions dès que la case « Statistiques » est cochée, même si ses pages Rubans
  (jamais publiques) ou Complétion sont cachées : les moyennes seulement, sans lien.
- **Échange**, **Combat** (onglet Multijoueurs), **Échecs** et **Cache-cache** (onglet Mini-jeux) : tables `TradeRecords`,
  `BattleRecords`, `ChessRecords` et `HideSeekRecords`, sans clé étrangère (elles survivent à la suppression du compte du partenaire) ;
  l'échange interne n'y est pas.
- **Mini-jeux** (`Services/MiniGames.cs`, `MiniGameService`) : bloc **Générale** (tous les mini-jeux : parties jouées,
  victoires, défaites, nulles, joueurs différents, mini-jeu favori), puis un bloc par mini-jeu ; **Échecs**, en groupes
  Parties, Pièces (prises et perdues : roi et prise en passant compris, pas l'échange d'un pion au bout) et Équipe
  favorite (avec ses six Pokémon, `Shared/ChessTeamList.razor`) ; **Cache-cache**, Parties (adversaires : tous les
  joueurs de la partie qui ont un compte) et Pokémon trouvés.
  Favori = le plus joué, à égalité le plus récemment joué. Les **invités sans compte** comptent dans les parties, pas dans
  les joueurs différents (on ne sait pas les reconnaître d'une partie à l'autre).
