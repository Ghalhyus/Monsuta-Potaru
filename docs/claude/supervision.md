# Supervision (Administration)

Règles en bref : en fin de fiche. Page `/administration/supervision` (`Pages/Supervision.razor`), dans la rubrique
« Administration » du menu, après « Gestion des droits ». Demandée le 2026-12-04 pour suivre l'évolution du site.

## Choix de l'utilisateur (2026-12-04)
- Contenu : **Activité**, **Fréquentation** et **Erreurs**. **Pas de « Santé du serveur »** (version, mémoire, disque,
  dernière sauvegarde nocturne) ni d'adresse `/sante` pour une surveillance extérieure : proposés, écartés pour
  l'instant.
- **Relevé chaque nuit** des chiffres (courbes sur des mois), plutôt que l'état du moment seul.
- **Nouvelle page** de la rubrique Administration (pas un onglet de « Général »), onglets à gauche comme Statistiques.
- **Courbes en SVG dessinées par le site** (pas de bibliothèque : rien à changer à la CSP, rien à créditer).
- Totaux seulement dans « Activité » ; la seule liste par compte est « Dernières visites » (pseudo, jamais l'adresse).

## Activité
- Chiffres : catalogue `Services/Supervision/SupervisionMetrics.cs` (`SupervisionMetrics.All` : clé, nom, groupe, calcul).
  Groupes = blocs titrés de « Chiffres du site » ; le groupe `AttendanceGroup` (actifs sur 7 et 30 jours) n'y est pas
  (onglet Fréquentation), mais il est relevé et a sa courbe.
- Pièges de comptage : une amitié = **deux lignes** (`Friendships`, une par sens) ; une partie de cache-cache = **une
  ligne par joueur** (`HideSeekRecords`, compter les `GameId`) ; « Offres GTS en cours » = statut `Offered` seulement.
- **`BankPokemon` n'est pas que le stockage interne** : elle garde aussi une copie des Pokémon de chaque sauvegarde
  stockée (`StoredSaveId` renseigné). « Pokémon du stockage interne » = `StoredSaveId == null`, tous groupes confondus
  (erreur du 2026-12-04 : 947 affichés pour 29 réels ; test `InternalStorage_LeavesOutThePokemonOfStoredSaves`).
- **« Pokémon au total »** (`pokemon-total`, demandé le 2026-12-04, en tête du groupe) : le calcul des « Emplacements »
  de `CollectionCapacity`, pour tous les comptes : toutes les lignes de `BankPokemon` + celles de `GtsPokemon` (offres et
  boîte de réception). Test `TotalPokemon_IsEveryCollectionSlot` (égal à la somme des emplacements des joueurs).
- **Relevé quotidien** (`SupervisionSnapshot`, clé = jour UTC) : `SupervisionRecorder` (tâche de fond) au démarrage
  puis toutes les heures, s'il manque celui du jour ; donc peu après minuit UTC, ou au démarrage. Les chiffres sont en
  JSON (`{"comptes":3,…}`) : **un chiffre ajouté au catalogue ne demande pas de migration**, sa courbe commence au
  relevé suivant (les relevés plus anciens sont sautés). **Ne jamais renommer une clé** : les relevés passés la gardent.
- « Évolution » : liste des chiffres (`#supervision-courbe`), ligne d'après les relevés ; moins de deux relevés : texte
  d'attente (`.supervision-empty`) avec la date du premier.
- « Par semaine » : `SupervisionMetrics.Events` (échanges, combats, parties d'échecs, de cache-cache), calculés d'après
  les tables datées (pas besoin de relevés), **12 semaines**, du lundi au dimanche (UTC), cette semaine comprise
  (`SupervisionService.MondayOf`). Un événement de plus : une ligne dans `Events` (ses dates depuis un instant).
- « Sauvegardes par jeu » : `StoredSaves` groupées par `GameName`, le plus stocké d'abord.
- **Envois refusés** (2026-12-18, contrôle des hackroms : `collection.md`) : chiffre « Envois refusés en attente »
  (`envois-refuses`, groupe des Pokémon et sauvegardes : `RefusedUploads` en `Pending`) et événement « Envois refusés »
  par semaine (date de l'envoi, quel que soit son sort), pour repérer une série de fausses alertes.

## Fréquentation
- `PresenceTracker` (singleton, en mémoire, **vide au redémarrage**) : un circuit Blazor par onglet de navigateur ouvert
  sur une page interactive, avec son compte (null : visiteur) et sa page. Les pages du compte (rendu statique) n'ont pas
  de circuit : un visiteur sur « Connexion » n'est pas compté. Un circuit coupé reste quelques minutes (Blazor le garde
  pour une reconnexion) : le joueur reste « En ligne » pendant ce temps.
- `PresenceCircuitHandler` (`CircuitHandler`, un par circuit) : ouverture → `Open` ; connexion établie (ouverture ou
  reconnexion) → `LastSeenAt` du compte, **au plus une fois par heure** (`PresenceTracker.ShouldWrite` en mémoire, puis
  `ExecuteUpdate` conditionnel). D'où « à l'heure près » dans l'aide, et les actifs comptés sur `LastSeenAt`.
- `ApplicationUser.LastSeenAt` (migration `Supervision`) : null = **« Jamais vu »** (pas revenu depuis l'arrivée de la
  colonne, le 2026-12-04).
- La page s'abonne à `PresenceTracker.Changed` et relit l'onglet en direct (`InvokeAsync`) ; désabonnée dans `Dispose`.
- Le fournisseur du journal dépend de `PresenceTracker` : **il ne doit dépendre ni du journal ni de la base** (sinon
  dépendance circulaire au démarrage : `ILoggerFactory` → fournisseur → `ILogger`). D'où l'écriture de `LastSeenAt` dans
  le `CircuitHandler`, pas dans le tracker.

## Erreurs
- `SiteErrorLoggerProvider` (`ILoggerProvider` dans les services) garde les niveaux **Erreur et Critique** : message
  (2 000 caractères), exception (`ToString`, 8 000), catégorie, page. **Ni compte, ni adresse IP, ni chaîne de requête.**
- Page retrouvée, dans l'ordre : `SiteErrorLoggerProvider.CurrentPage` (posée par `CreateInboundActivityHandler` pour
  chaque action d'un circuit, dans une méthode **async** pour que la valeur ne fuie pas) ; le champ `CircuitId` du
  message (erreur non gérée d'une page, `CircuitHost`) → page du circuit ; la portée `RequestPath` d'une requête HTTP
  (sauf `/_blazor…`, la connexion des circuits). Sinon « Page inconnue ».
- Le journal **n'écrit pas en base lui-même** (il serait rappelé par EF pendant l'écriture) : file bornée
  (`SiteErrorQueue`, les plus anciennes perdues en cas d'avalanche) vidée par `SiteErrorRecorder` (tâche de fond), qui
  garde les **200** plus récentes. Pendant son écriture, `SiteErrorLoggerProvider.Suppress()` : une base en panne ne
  remplit pas la file de ses propres erreurs.
- « Tout effacer » demande une confirmation ; « Actualiser » relit (pas de mise à jour en direct).

## Courbes (`Shared/SupervisionChart.razor`)
- SVG 720 × 240, largeur bornée à 52rem (`.supervision-chart`) : sur le grand écran de l'utilisateur, une courbe pleine
  largeur grossissait tous les textes.
- **Pas de `<text>` en tête d'un bloc de code Razor** (`@foreach { <text …> }`) : Razor le prend pour sa propre balise
  (erreur RZ1023) ; l'envelopper dans un `<g>`.
- Nombres des attributs en culture invariante (`F`) : en `fr-FR`, « 12,5 » casserait le dessin.
- Axe vertical : `YStep`, le plus petit pas rond (1, 2, 5 × 10ⁿ) qui couvre le maximum en cinq pas au plus ; `YMax`, le
  premier multiple du pas qui l'atteint, 4 au moins (9 → 10 par pas de 2 ; 120 → 150 par pas de 50).
- Une série, couleur `--bs-primary` (suit les thèmes). Survol : `<title>` de chaque point (bulle native) ; au-delà de 31
  points, les points ne se montrent qu'au survol (`chart-dense`). « Valeurs » déplie le tableau des chiffres.
- Barres : coins arrondis en haut seulement, posées sur l'axe ; une semaine vide n'a pas de barre mais garde sa bulle.

## Tests
- `SupervisionServiceTests` (temps fixé : vendredi 4 décembre 2026, semaine du lundi 30 novembre) : comptages, rôle
  revérifié partout, relevé unique par jour, courbe, semaines, fréquentation, présence, journal (page, coupe, file),
  200 gardées.
- `SupervisionPageTests` : onglets, tuiles, courbes, fréquentation en direct, `PresenceCircuitHandler` (méthodes
  `OpenAsync` / `TouchAsync` internes : un `Circuit` ne se construit pas dans un test), erreurs, dessin des courbes.
- Menus : `SiteMenusTests`, `BreadcrumbsTests`, `MenuRightsTests` (page hors du catalogue des droits).
- `MigrationsTests` : une base migrée à une étape d'avant `Supervision` n'a pas `LastSeenAt` ; y ajouter un compte en
  SQL (`AddAccountBeforeSupervisionAsync`), jamais par `db.Users.Add` (le modèle actuel écrit la colonne).

## Supervision : règles en bref
- Administration → **Supervision** (`/administration/supervision`), administrateurs seulement ; chaque lecture revérifie
  le rôle en base (`SupervisionService`, null sinon).
- **Activité** : chiffres du moment par groupe (catalogue `SupervisionMetrics.All`), courbe d'un chiffre d'après le
  **relevé quotidien** (`SupervisionSnapshot`, JSON, un par jour UTC, pris au démarrage puis toutes les heures s'il
  manque), événements des 12 dernières semaines (`SupervisionMetrics.Events`), sauvegardes par jeu. Un chiffre ajouté :
  une ligne du catalogue, sans migration ; une clé ne se renomme jamais.
- **Fréquentation** : connectés et visiteurs en ce moment (`PresenceTracker`, circuits Blazor, en mémoire, en direct),
  actifs sur 7 et 30 jours et dernière visite de chaque compte (`LastSeenAt`, écrite au plus une fois par heure ;
  null = « Jamais vu »).
- **Erreurs** : les 200 dernières erreurs du journal (Erreur, Critique), avec la page quand elle est connue ; ni compte,
  ni IP. Le journal passe par une file (`SiteErrorQueue` → `SiteErrorRecorder`), jamais d'écriture en base depuis le
  journal ; le fournisseur ne dépend ni du journal ni de la base.
- Courbes : `SupervisionChart` (SVG, sans JavaScript), une série, couleur du thème, bulles natives, tableau « Valeurs ».
