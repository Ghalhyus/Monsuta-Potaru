# Monsuta Potaru

Banque Pokémon privée pour un cercle d'amis, basée sur [PKHeX.Core](https://github.com/kwsch/PKHeX). Anciennement
« PokeBank » (renommé pour s'éloigner de Pokémon Bank, le service de Nintendo) : le homebrew 3DS garde pour l'instant
son nom, **PokeBank Sync**, et les clés de connexion leur nom technique « PokeBank » (`SetApplicationName` dans
`Program.cs` : le changer déconnecterait tout le monde).

**Pour les joueurs** : le mode d'emploi du site est dans le [guide du joueur](https://docs.google.com/document/d/1cCz7BaDp5PWYgcoyKmB7m63tj9R6L9jGBg1o5HDLijM/edit)
(Google Doc). Ce README est pour les développeurs.

- **Stack** : ASP.NET Core 10 + Blazor Server (tout en C#, pas de JavaScript à écrire), SQLite, ASP.NET Identity.
- **Jeux testés** (vraies sauvegardes, `RealSavesTests` : voir plus bas) : Rouge, Bleu, Argent, Rouge Feu, Vert Feuille,
  Perle, HeartGold, SoulSilver, Noire, Noire 2, Y, Rubis Oméga, Ultra-Soleil, Épée ; Platine par la sauvegarde d'exemple. Pas encore de vraie
  sauvegarde de la 9e génération (Écarlate / Violet), ni de Let's Go, Diamant Étincelant ou Légendes Arceus : PKHeX sait
  les lire, à valider au cas par cas. Minecraft : modpack All the Mons (Cobblemon 1.8.4, NeoForge 1.21.1), monde solo
  (`all-the-mons.zip` : dossier `pokemon`, `level.dat`, `stats`, `advancements` et `ftbquests` ; `CobblemonTests`,
  `StoredWorldTests`, `AllTheMonsCompletionTests`).

## Lancer en local

Les images (Pokémon, objets, sprites Donjon Mystère, ~90 Mo) ne sont pas dans le dépôt Git : elles sont stockées sur le
serveur. Après avoir cloné, les récupérer par SSH (une archive, quelques secondes) :

```bash
outils\recuperer-images.cmd debian@IP_DU_VPS
```

Sans accès au serveur, `python outils/images.py` les reconstruit depuis leurs projets d'origine (~10 minutes). Sans images,
le site marche mais affiche des points d'interrogation, et les tests d'images échouent avec un message qui l'explique.

Les combats font tourner le simulateur de Pokémon Showdown avec Node.js (22 ou plus) : l'installer une fois après avoir
cloné (sans lui, le site marche mais les combats et leurs tests échouent avec un message qui l'explique) :

```bash
npm ci --ignore-scripts --prefix showdown
```

Sous PowerShell, si l'exécution des scripts est bloquée (« npm.ps1 ne peut pas être chargé »), appeler `npm.cmd` à la
place (`npm.cmd ci --ignore-scripts --prefix showdown`) : inutile de changer la politique d'exécution de Windows.

```bash
dotnet run --project MonsutaPotaru
```

Puis ouvrir http://localhost:5265. En développement, le code d'invitation de départ est `pokeamis`
(voir `MonsutaPotaru/appsettings.Development.json` ; ensuite, page « Administration »). La base SQLite est créée automatiquement dans `MonsutaPotaru/Data/app.db`.

Tests :

```bash
dotnet test
```

Trois sortes de tests (xUnit) : les **services** sur une base SQLite en mémoire (`TestDatabase`) ; les **pages et composants**
Blazor rendus par [bUnit](https://bunit.dev) avec les vrais services (`PageTestContext` : compte connecté, JavaScript du navigateur
simulé, deux joueurs sur la même page pour les échanges et les combats) ; le **site entier** démarré par `Program.cs`
(`SiteFactory`, WebApplicationFactory : base, copies et clés dans un dossier temporaire, jamais `Data/app.db`) pour
l'inscription, la connexion, les pages du compte (formulaires envoyés au serveur), le rendu serveur de chaque page et
l'API de la 3DS. Couverture mesurée par SonarCloud (lignes et conditions) : environ 88 %, objectif 70 % (voir « CI/CD »).
Le modèle du parc en JavaScript (`wwwroot/js/parc-modele.js` : carte, chemins, hasard, caractère, humeur) a ses tests
Node (`MonsutaPotaru.Tests/js/*.test.mjs`, `node --test`), lancés par `ParcJsTests` : `dotnet test` les passe aussi
(Node.js 22.12 ou plus).

`exemple-blanc2.sav` est une sauvegarde de test (Pikachu + Évoli) pour essayer le site sans vraie partie.
Pour la régénérer : `MONSUTA_POTARU_SAMPLE_OUT=chemin/fichier.sav dotnet test`.

`exemple-platine.sav` est une sauvegarde Platine (dresseur Lucas, 50 000 ₽) avec 50 Pokémon légaux d'espèces différentes,
tirés des vraies rencontres du jeu, et dans le sac 62 Pokéballs (Poké, Super, Hyper, Master, Luxe et Honor Ball),
26 médicaments (Potion, Super Potion, Total Soin, Rappel, Huile, Super Bonbon), 23 baies (Ceriz, Oran, Prine,
Sitrus, Enigma), 11 objets (Pierre Lune, Pierre Feu, Pépite, Restes, Attaque + dans la poche Objets de combat),
7 CT (2 CT01 Mitra-Poing, 3 CT06 Toxik, CT24 Tonnerre, CT26 Séisme), et ce que le site ne doit ni montrer ni toucher :
deux CS (Coupe, Surf), le Vélo (objet rare) et une Lettre Herbe.

Pour simuler « j'ai rejoué un peu » et passer la règle anti-copie de « Mes sauvegardes » (voir « Sauvegardes stockées » plus bas),
`MONSUTA_POTARU_ADD_PLAYTIME=chemin/fichier.sav dotnet test` ajoute une heure de jeu au fichier, modifié sur place (n'importe quel jeu). Pour la régénérer : `MONSUTA_POTARU_SAMPLE_PT_OUT=chemin/fichier.sav dotnet test`.

**Vraies sauvegardes de test** : les fichiers déposés dans `MonsutaPotaru.Tests/Sauvegardes/` (versionnés, malgré la règle `*.sav`) passent tout le parcours du site dans `RealSavesTests` : lecture et réécriture à l'identique,
dépôt d'un Pokémon de la sauvegarde stockée puis retour au même emplacement, stockage (tous ses Pokémon dans la collection), argent et PCo lus
puis paiement d'un achat, retrait de tous les objets du sac et du PC puis dépôt de retour (objets rares, CS et Cristaux Z intacts). Il suffit d'y ajouter un
fichier pour qu'il soit testé ; sans le dossier, ces tests ne vérifient rien. Actuellement : Rouge, Bleu, Argent (partie
randomisée : ses Pokémon sont signalés illégaux), Rouge Feu, Vert Feuille (2 parties de 3e génération, pour les combats ; PKHeX les reconnaît toutes deux comme Rouge Feu, `SaveVersion` reconnaît Vert Feuille d'après ses Pokémon), Perle (`perle.sav`, partie à 3 badges ; PKHeX la lit comme
« Diamant / Perle »), HeartGold (`heartgold.sav`, une partie de PokéAthlon gagnée), SoulSilver, Noire (`noir.sav`), Noire 2, Y (`y.sav`, partie à 1 badge), Rubis Oméga, Ultra-Soleil, Épée. 4e génération : les blocs
annexes jamais écrits par le jeu (Tour de Combat, vidéos, Panthéon de Perle...) restent à zéro, sans somme de contrôle
valide ; PKHeX leur en donne une à l'écriture (et marque toutes les boîtes de SoulSilver comme modifiées) : le fichier
change une fois, puis plus. En 1re et 2e génération, le fichier réécrit n'est pas identique octet pour octet (le contenu l'est) :
le jeu ne prépare ses boîtes qu'au premier changement de boîte et PKHeX les écrit vides en règle ; et une boîte y est une
liste sans trou, tassée à l'écriture comme le fait le jeu (un Pokémon déposé dans la banque laisse sa place au suivant).

## Fonctionnement

Le mode d'emploi du site, pour les joueurs, est dans le **[guide du joueur](https://docs.google.com/document/d/1cCz7BaDp5PWYgcoyKmB7m63tj9R6L9jGBg1o5HDLijM/edit)**
(Google Doc, un chapitre par rubrique du menu). Ici, seulement les règles que le code doit respecter et où elles sont ; le détail de
chaque sujet est dans sa fiche `docs/claude/` (voir `CLAUDE.md`).

1. L'utilisateur choisit une de ses **sauvegardes stockées** (jeu ou monde Minecraft) dans « Dépôt / Retrait »
   (`/transfert?sauvegarde=<id>`), dans une liste où l'on écrit pour filtrer (`Shared/StoredSaveCombobox.razor`). Aucun
   fichier ne s'envoie depuis cette page. `BankService.OpenAsync` revérifie que la sauvegarde est au joueur.
2. Il dépose / retire des Pokémon (glisser-déposer, ou « Déposer (N) » / « Retirer (N) » dans la barre de chaque boîte) :
   les changements restent **en attente** (en mémoire, `SaveSession`), montrés dans la colonne de droite (une case par
   Pokémon, « × » l'annule) ; pas d'autre sauvegarde tant que c'est en attente. Un double clic sur une case (sauvegarde,
   stockage interne, attente) ouvre la fiche du Pokémon dans une fenêtre, sans action.
3. « Valider » (`BankService.CommitAsync`) : dans une transaction, le stockage interne est mis à jour et la sauvegarde
   stockée réécrite sur le serveur (règle anti-copie : « modifiée sur le serveur », `SaveModification.PokemonMoved`).
   Refusé si elle a changé depuis son ouverture (`SaveSession.StoredVersion`, jeton de concurrence). Copies *avant/après*
   (`stockee-depot-avant/apres`) hors de la transaction. Un second clic arrivé pendant la validation est ignoré par le
   serveur. Tout se passe dans la collection : sa taille ne change pas.
4. Le message propose « Télécharger » ; l'utilisateur **remplace** sa sauvegarde par ce fichier (ou la récupère avec la 3DS).

Un retrait convertit le Pokémon au format du jeu si PKHeX le peut (PK4 → PK5) et refuse ce qui est incompatible (espèce,
même si son numéro existe dans le jeu, forme, attaques, talent ou objets absents du jeu, génération antérieure), avec un
message en français (`SaveSession.Incompatibilities`, pièges : `docs/claude/pkhex.md`). La page grise d'avance les Pokémon du stockage interne
incompatibles avec la sauvegarde chargée (`SaveSession.WithdrawalProblem`, les mêmes vérifications que `TryWithdraw`) :
ni sélectionnables ni glissables, un clic donne la raison, « Tout sélectionner » et « Retirer (N) » les sautent.

### Minecraft (All the Mons, Cobblemon)

`Services/Cobblemon/`, fiche `docs/claude/minecraft.md`. « Mes sauvegardes » (puis « Dépôt / Retrait ») accepte un monde
Minecraft solo du modpack All the Mons (Cobblemon, format NBT, réglage par défaut) : l'équipe (« Équipe », 6 cases) puis
les boîtes du PC (100 dans All the Mons, 30 cases).

- **Fichiers lus** : le dossier `pokemon` (équipe, PC), `level.dat` (nom et graine du monde),
  `stats/<UUID du joueur>.json` (temps de jeu), et pour la complétion `advancements/<UUID du joueur>.json` (succès) et
  `ftbquests/<UUID de l'équipe>.snbt` (livre de quêtes : l'équipe FTB du joueur, ou le groupe dont il est membre d'après
  `ftbteams/party/<UUID>.snbt`). Le joueur **choisit le dossier du monde** (`WorldFolderPicker`, script
  `watchWorldFolder` d'`app.js`) ou envoie un zip de ces fichiers. `level.dat` est exigé partout, `stats` dans
  « Mes sauvegardes » seulement ; succès et quêtes sont facultatifs (un monde sans eux a sa complétion à 0 %, avec un
  conseil). Seuls ces fichiers sont gardés (`CobblemonSave.Bundle`), ceux des autres équipes FTB sont écartés.
- **Sécurité du choix de dossier** : le navigateur n'ouvre et n'envoie que ces fichiers (pas `InputFile`, qui enverrait
  au serveur le nom de tous les fichiers du dossier) ; un dossier sans `level.dat` à sa racine est refusé sans rien lire ;
  le serveur revérifie tout (`CobblemonSave.ZipFromFolder` : chemins exacts, 32 fichiers et 4 Mo par fichier au plus,
  tailles annoncées) ; le nom du dossier, qui sert de nom de fichier, est réduit aux caractères sûrs
  (`CobblemonSave.FolderFileName`). Les messages de refus du navigateur sont des codes fixes.
- **Identité** : `cobblemon:<UUID du joueur>:<graine>` (`CobblemonSave.IdentityKey`), une fois sur tout le serveur.
- **Modifié sur le serveur** (dépôt, retrait) : même règle anti-copie qu'un jeu, mais à temps de jeu égal, c'est
  l'empreinte de ses **Pokémon** qui doit être celle de la version rendue (`StoredSaveService.WorldHash` : le joueur ne
  récupère que le dossier `pokemon`, le monde renvoyé n'est jamais identique octet pour octet).
- **Mes sauvegardes** : « All the Mons — Kantalia » (nom du monde à la place du dresseur, génération 0, sans numéro de
  dresseur) ; mise à jour par le même monde seulement, confirmation si moins de temps de jeu ; ses Pokémon comptent dans
  la taille de la collection. « Télécharger » et la suppression rendent le dossier `pokemon` seul.
- **Jamais lu par PKHeX** : `StoredSaveService.TryRead` refuse un zip ; échanges, GTS et combats l'ignorent donc ;
  l'inventaire, l'échange interne et la 3DS l'écartent de leurs listes. Le living dex et la complétion n'en ont qu'un :
  All the Mons (voir « Living dex » et « Complétion (100 %) »).

- **Mondes séparés** : un Pokémon de Minecraft ne retourne que dans un monde Minecraft, un Pokémon des jeux ne va jamais
  dans Minecraft (grisés dans un sens comme dans l'autre, `SaveSession.WithdrawalProblem`). Les Pokémon de Minecraft sont
  dans « Ma collection » (origine « All the Mons », filtres et tris), mais ni sur la GTS, ni dans les rubans, le parc ou
  le living dex global, et sans fichier à télécharger.
- **Gardés intacts** : le Pokémon est enregistré en NBT tel que Cobblemon l'a écrit (`BankPokemon.Extension` =
  `cobblemon`, `BankService.IsCobblemon`) et repart tel quel. Le zip rendu ne contient que le dossier `pokemon` (jamais
  `level.dat` ni `stats`) ; les copies `.dat.old` de Cobblemon sont réécrites comme le `.dat` (sinon le jeu pourrait
  relire l'ancienne version).
- **Doublons** : empreinte `cobblemon:<UUID du Pokémon>` ; un zip dont un Pokémon est déjà dans le compte est refusé,
  comme une sauvegarde de jeu.
- **Refusés** : monde à plusieurs joueurs, format JSON, zip sans équipe, sans PC ou sans `level.dat`, plusieurs mondes
  dans un zip. Un Pokémon dans un enclos (Pasture) est verrouillé (à reprendre dans le jeu).
- Le joueur décompresse le zip rendu dans le dossier du monde, **Minecraft fermé** (sinon le jeu réécrit ses fichiers).

### Comptes

`Services/AccountService.cs`, pages dans `Components/Account` (ASP.NET Identity, messages en français :
`FrenchIdentityErrorDescriber`). Détails : `docs/claude/comptes.md`.

- **Inscription** : pseudo, adresse, mot de passe, **code d'invitation** (en base, voir « Administration » ; majuscules,
  tirets et espaces ignorés). Rôle Standard. Mot de passe de 12 caractères au moins (`AccountService.PasswordMinLength`),
  majuscule, minuscule, chiffre, caractère spécial (un ancien compte garde le sien jusqu'au changement).
- **Pseudo** : 3 à 20 caractères (lettres, accents, chiffres, espaces, tirets, points, tirets bas), lettres d'un seul
  alphabet (latin, cyrillique, grec, japonais… : un « а » cyrillique imiterait le pseudo d'un autre), unique sans la casse,
  **définitif** ; c'est le `UserName` d'Identity. L'adresse n'est montrée à personne. Compte d'avant le pseudo (`UserName`
  = adresse, « @ » interdit dans un pseudo : `AccountService.HasPseudo`) : `Shared/PseudoGuard.razor` le renvoie sur
  `/Account/Pseudo` ; la 3DS continue de marcher.
- **Connexion** par l'adresse (`RequireUniqueEmail`), pas par le pseudo, sans double authentification. Contre les essais :
  5 échecs d'affilée bloquent le compte 5 minutes (`AccountService.FindForLoginAsync` ; échecs et blocage écrits en SQL
  et relus dans la base, pour que des connexions envoyées en même temps comptent toutes) ; 10 envois par minute et par IP
  pour la connexion, 10 par heure pour l'inscription (`AccountLimiter`, IP transmise par Caddy) ; les mauvais mots de
  passe de « Mon compte » (`CheckPasswordAsync`) comptent avec ceux de la connexion ; un seul message pour tout échec, et
  toute connexion ratée répond au bout d'une seconde au moins (`Bank:FailedLoginMinimumMs`), adresse connue ou non.
  Après la connexion, seule une adresse du site est suivie (`IdentityRedirectManager` : pas de `ReturnUrl=//autre.site`).
- **Mon compte** : Profil, Adresse mail (changée directement, aucun mail envoyé ; 5 essais par heure et par compte, car
  une adresse prise est refusée en le disant), Mot de passe, Thèmes, Préférences (tris par défaut, voir ci-dessous),
  Visibilité, Données personnelles (JSON ; suppression du compte et de tout ce qu'il contient, refusée au dernier
  administrateur). Un changement de mot de passe ou d'adresse **délie les 3DS** du compte (`AccountService.UnlinkConsolesAsync`).
- **Retirés** : téléphone, double authentification, connexions externes, mot de passe oublié, confirmation par mail
  (migration `RemovePhoneAndTwoFactor`). Un mot de passe oublié passe par l'administrateur.

### Multijoueurs

Détails et pièges (même composant pour deux adresses, valeurs trafiquées) : `docs/claude/multijoueurs.md`.

- **Rechercher un joueur** (`/joueurs`, `Pages/PlayerSearch.razor`) : 2 caractères du pseudo au moins, casse et accents
  ignorés, parmi les profils trouvables. Profil : `/joueurs/{pseudo}` (`Pages/PlayerProfilePage.razor`,
  `Shared/PlayerHeader.razor`). Collection, Parc, Inventaire, Living dex, Complétion et Statistiques ont une seconde adresse
  (`/joueurs/{pseudo}/collection`...) en **lecture seule** : aucun bouton qui modifie, copie ou télécharge (et les actions
  refusent un visiteur), ni journal, ni noms de fichiers, ni ID de dresseur (`PokemonCard.HideTrainerId`).
- **Visibilité** (colonnes `Audience` et `PublicPages`) : Tout le monde (défaut), Amis seulement (trouvable, pages pour
  les amis), Personne (introuvable, rien de visible, même des amis ; ami par code seulement). Un profil introuvable ou une
  page non visible répond comme un joueur inexistant, administrateurs compris (`Services/PlayerService.cs`). Revérifiée
  avant chaque lecture d'une page déjà ouverte (collection, parc) : cacher sa page ou retirer un ami coupe aussitôt.
- **Amis** (`/amis`, `Pages/Friends.razor`, `Services/FriendService.cs`) : code ami `ABCD-EFGH` permanent et
  régénérable (`FriendCode`), demandes reçues et envoyées, compteur rouge dans le menu. Deux demandes croisées sont
  acceptées d'emblée. Tables `FriendRequests` (une par sens et par paire) et `Friendships` (deux lignes par amitié),
  supprimées avec le compte.

### Combats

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
  « ABANDONNER », confirmé), départ de la page ou onglet fermé : défaite ; simulateur arrêté par erreur : combat annulé.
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
- **Recommencer** (`BattleHub.Rematch`, comme les échanges) : même ami, mêmes sauvegardes, même format ; les équipes
  se choisissent de nouveau.
- **Résultats** : table `BattleRecords` (`Services/Battle/BattleRecorder.cs`, événement `BattleHub.Finished`), sans clé
  étrangère.

### Échecs (Mini-jeux)

`/mini-jeux/echecs`, `Pages/Chess.razor`, rubrique « Mini-jeux » à la racine du menu ; détails : `docs/claude/echecs.md`.

- **Règles** (`Services/Chess/ChessGame.cs`, sans réseau ni affichage) : les pièces et les déplacements des échecs,
  roque et prise en passant compris ; chaque pièce est un Pokémon à **un seul type** (table des types depuis la 6e
  génération, `ChessTypes.cs`). Une pièce ne mange une autre que si son type est au moins **neutre** contre elle ;
  **super efficace** : la même pièce rejoue aussitôt (elle peut passer), **une fois seulement** (une prise super
  efficace pendant ce tour bonus n'en donne pas d'autre) ; un tour bonus qui **mange le roi** gagne. Sinon échec et mat : un roi n'est en échec que si une pièce adverse peut le manger
  (types compris), on ne peut pas laisser son roi mangeable, sauf par une prise super efficace dont le tour bonus le met
  à l'abri (ce tour bonus ne peut alors pas être passé) ; pat ou deux rois seuls : nulle. Un **pion au bout** du
  plateau prend la place d'un Pokémon K.O. de son camp (pas d'un pion), qui revient sur sa case ; sans K.O., il attend et
  l'échange se fera plus tard, à la place d'un coup.
- **Équipes** par défaut (`ChessTeams.cs`), nommées d'après leur roi (« Équipe Nidoking » ; identifiants gardés en
  base : `psy`, `feu`, `electrique`, `poison`, `eau`, `plante`, `sol`, `acier`, `dragon`, `fee`, `tenebres`, `normal`,
  `combat`, `vol`, `roche`, `glace`, `insecte`, `spectre` ; les onze dernières faites par l'utilisateur dans les brouillons de l'administration), un Pokémon par pièce, sauf les pions :
  **deux types** une colonne sur deux (Tarsal Psy en a, c, e, g, Lippouti Glace en b, d, f, h ; équipe Nidoking : Nidoran♂
  et Nidoran♀, Poison, à tour de rôle en a, c, e, g, Nosferapti Vol en b, d, f, h ; équipe Diancie : Flabébé Rouge et
  Flabébé Jaune). Une espèce peut revenir sous plusieurs formes (trois Motisma dans l'équipe Tokorico). Listes et tables de type : une ligne par
  pièce et par type (`ChessLine`), deux pour les pions. Choisies **à l'aveugle** : on sait seulement si
  l'autre a choisi (`ChessSession.TeamChoice`). La **même** prise par les deux : chacun la garde (`ChessHub.KeepTeam`) ou
  en change (`ClearTeam`) **en secret** : la décision de l'autre ne se dévoile qu'une fois la sienne prise
  (`ChessSameDecision`) ; puis celui qui change rechoisit (les deux, s'ils changent tous les deux), et reprendre l'équipe
  que l'autre a gardée lance la partie ; gardée par les deux, la partie se joue avec la même
  équipe, **les noirs en chromatique** (`ChessUnit.Shiny` ; Roserade, Minidraco, Dedenne, Météno N-Vert et Stalgamin n'ont pas de sprite
  Donjon chromatique : ordinaires sur le plateau). Pas encore d'équipe faite par les joueurs.
- **Déroulé** (`Services/Chess/ChessHub.cs`, singleton en mémoire, comme les combats) : l'hôte invite un ami (choisi dans
  sa liste lue sur le serveur) et choisit le **temps par coup** (30 s à 10 min, `ChessTiming.MoveSeconds`, revérifié) ;
  invitation valable 10 minutes ; l'ami accepte. Ou **partie publique** (`ChessHub.CreatePublic`) : un code de 8
  caractères (sans 0, O, 1, I ni L ; `RandomNumberGenerator`), valable 10 minutes et une seule fois, donné à l'adversaire
  (code ou lien `?code=`), qui le saisit dans la page (`JoinPublic`), **avec ou sans compte** : la page n'exige plus de
  connexion, mais sans compte elle ne montre que « Rejoindre une partie » (code et prénom de 2 à 20 caractères, affiché
  « Léo (invité) », identifiant d'invité tiré par le serveur pour la durée de la page). Essais de codes : 10 par minute
  et par adresse IP (`AccountLimiter.TryChessCode`, IP lue par App.razor et transmise en paramètre protégé). Partie
  contre un invité : comptée pour l'hôte seulement. Puis chacun choisit son équipe (il peut en changer tant que l'autre n'a pas choisi la sienne, voir « Équipes ») ; l'hôte joue les blancs. Une
  partie à la fois par joueur. Temps dépassé (`ChessHub.Tick`, il ne court qu'après les animations : `ChessTiming.Playback`),
  abandon, page quittée : défaite. Chaque coup venu du navigateur est revérifié par les règles.
- **Recommencer** (`ChessHub.Rematch`, comme les échanges) : même adversaire, invité sans compte compris (tant qu'il
  reste sur la page : en la quittant, il refuse la proposition), même temps par coup ; **les couleurs s'inversent**
  (les anciens noirs jouent les blancs, quel que soit celui qui propose : celui qui invite n'est alors plus l'hôte,
  `ChessSession.Inviter`) ; les équipes se choisissent de nouveau.
- **Plateau** (`wwwroot/js/echecs.js`, Phaser) en pixel art dessiné par le code (aucune image), sprites Donjon Mystère à
  la même échelle ; chaque joueur voit son camp en bas, les K.O. endormis sur les côtés. Un coup s'anime : marche (le
  cavalier en L), attaque et blessure pour une prise, puis le Pokémon mangé **marche jusqu'à sa place chez les K.O.**
  (entre les cases, pendant que le mangeur prend la case ; ce trajet compte dans `ChessTiming.Playback`, calculé côté
  serveur avec la même géométrie), échange de places pour un pion au bout (par le même chemin). **Pièce choisie** : ses
  cases ; les pièces adverses de tout le plateau auxquelles elle est super efficace ou qui lui résistent (elle ne peut
  pas les manger : `ChessGame.Matchups`) : par défaut **teintées** (rouge et bouclier gris cassé ; bleu et bouclier
  bleu ; ni animation ni demi-tour) ;
  case **« Contraste élevé »** : **cadre vert** et **cadre rouge** à la place (`SortPreferences.ChessContrast`, aussi
  dans « Préférences » ; sans compte, pour la partie en cours), avec une **croix rouge** sur celles qu'elle atteint
  mais ne peut pas manger (`Blocked` ; pas de croix par défaut : elles sont déjà bleues). Pendant le tour adverse, on peut choisir ses pièces pour cet **aperçu** (mêmes marques,
  sans cases : on ne peut pas jouer). **Pièce adverse choisie** (`ChessSession.Threats`, à tout moment sauf pendant son
  propre tour bonus) : les mêmes marques sur ses propres pièces, vues depuis elle (en danger : elle leur est super
  efficace ; bleues : elle ne peut pas les manger), d'après les types seulement, sans cases. Boutons **Pièces** et **Table de type des pièces** dans la couleur principale du
  thème. « Pièces » : les deux équipes (pièce, Pokémon, type, combien sur le plateau et K.O.). Table de type : qui mange
  qui, deux tableaux croisés (ses Pokémon contre ceux de l'adversaire, puis l'inverse ; ×2 / ✓ / ✗), d'après
  `ChessGame.CanEat` et la table des types (`ChessBalance.Mark`, comme l'onglet « Échecs » de l'administration, voir
  « Administration »). Case **« Désactiver les animations »** : cochée, les pièces du plateau restent
  sur la première image d'Idle, sauf la pièce sélectionnée, et les K.O. sur celle de Sleep (marche, attaque et blessure
  restent animées). Gardée dans le compte (`SortPreferences.ChessIdle`, aussi dans « Préférences ») ; sans compte, pour
  la partie en cours seulement. Bouton bascule **« Types »** (en contour éteint, plein allumé) : une étiquette de la
  couleur du type et trois lettres (FEU, PSY…) en bas à gauche de **toutes les pièces du plateau** (pas des K.O.) ; éteint
  à l'ouverture de la page, **jamais enregistré**. **« Abandonner »** seul en bas de la colonne, loin des autres boutons
  (confirmé).
- **Résultats** : table `ChessRecords` (`ChessRecorder`, événement `ChessHub.Finished`), sans clé étrangère ; comptés dans
  « Statistiques » (onglet Mini-jeux, bloc « Échecs »). Pièces mangées par chaque camp (`WhiteCaptures`,
  `BlackCaptures`, migration `ChessCaptures` : 0 pour les parties d'avant).

### Cache-cache (Mini-jeux)

`/mini-jeux/cache-cache`, `Pages/HideSeek.razor`, rubrique « Mini-jeux » ; détails : `docs/claude/cache-cache.md`.

- « Où est Charlie ? » avec des Pokémon, **de 2 à 8 joueurs** en direct (`Services/HideSeek/HideSeekHub.cs`, singleton en
  mémoire). L'hôte crée une **salle d'attente** (15 minutes), y choisit les réglages, invite des amis ou donne le **code**
  (8 caractères, lien `?code=`, comme les parties publiques des échecs : invités sans compte compris, essais limités par
  adresse IP), puis lance la partie. Une partie à la fois par joueur.
- **Réglages** (revérifiés par le serveur, `HideSeekSettings`) : 1 à 30 tours (5), 15 s à 5 min par tour (1 min), 20 à 80
  Pokémon (40 ; la carte suit : 20 par taille de parc), décompte de 3 à 10 s (5), Pokémon de la collection de l'hôte, de **tous les joueurs** qui
  ont un compte, ou **aléatoires** (hors collection) ; surnommés seulement (pas avec les aléatoires) ; un paysage de parc,
  ou un **au hasard à chaque tour** (les 8, sans les avoir achetés) ; **humeur des Pokémon** (tous, neutres et heureux,
  heureux seulement : calculée comme au Parc, sur la carte de la partie, pour tous les Pokémon du parc) ; compléter ou
  non par des aléatoires.
- **Tirage** (`HideSeekDraw`) : « Ma collection » entière (banque, sauvegardes, mondes Minecraft ; pas les œufs), telle
  quelle (chromatiques, formes), seulement les espèces qui ont des sprites Donjon (celles qui peuvent aller au parc) et
  qui peuvent vivre dans le paysage du tour (océan : type Eau). Dans un parc, **jamais deux Pokémon de même espèce et
  forme** ; une cible ne revient pas d'un tour à l'autre et vient toujours du choix de l'hôte ; s'il n'a pas assez de
  Pokémon différents pour remplir le parc, des Pokémon aléatoires complètent (sauf si l'hôte l'a refusé : le parc en a
  moins, sur la même carte). Il faut au moins une cible par tour :
  sinon « Lancer la partie » est grisé, avec le message.
- **Un tour** : un décompte réglable (3 à 10 s, 5 par défaut) où la cible est annoncée dans un pop-up, par son image et
  son nom (« Bob (Pikachu) » et son dresseur avec les surnoms), le parc caché derrière (chacun le charge) ; puis la
  recherche, le parc **sur toute la fenêtre** (au départ, toute la carte se voit sans la faire glisser ; on
  peut zoomer), le rappel de la
  cible, le temps et les scores dans un panneau par-dessus. Le premier qui clique dessus marque un point ; un
  **mauvais clic bloque 3 s** ; le temps écoulé, personne ne marque. La cible est ensuite montrée 5 s (vue centrée, cercle
  jaune). Les Pokémon se promènent comme au parc (`parc.js`, sans nom au survol ni humeurs), **de la même façon chez
  tous les joueurs** (hasard à graine tirée par le serveur pour le tour, pas de temps fixe compté depuis le début du
  tour ; la nuit d'après l'heure de Paris au début du tour, la même pour tous ; pas de curiosité pour la souris).
- **Fin** : le plus de Pokémon trouvés gagne ; plusieurs en tête : nulle. Un joueur qui part perd (les autres
  continuent ; seul restant, il gagne) ; l'hôte qui part arrête la partie, sans résultat. **« Recommencer »** (l'hôte) :
  nouvelle salle d'attente, mêmes réglages, les autres joueurs invités (proposition sur leur écran de fin).
- **Résultats** : table `HideSeekRecords` (une ligne par joueur, `GameId` commun ; `HideSeekRecorder`, événement
  `HideSeekHub.Finished`), sans clé étrangère ; bloc « Cache-cache » de l'onglet Mini-jeux des statistiques.

### Échanges

`/echanges`, `Pages/Trades.razor` ; mécanique `Services/TradeService.cs`, déroulé en direct `Services/TradeHub.cs`
(singleton : un redémarrage annule les échanges en cours).

- Entre deux sauvegardes stockées **qui échangent sur console** (`TradeFamily`, même règle pour l'échange interne) : même
  contexte de jeu de PKHeX (Noire ↔ Noire 2, Platine ↔ HeartGold ; pas Let's Go ↔ Soleil, ni Épée ↔ Diamant Étincelant),
  plus le Time Capsule (Rouge / Bleu / Jaune ↔ Or / Argent / Cristal : espèces et attaques de la 1re génération, sans
  œuf) ; en 1re et 2e génération, pas de japonais ↔ non japonais (Or / Argent coréens : avec les non japonais de 2e
  génération seulement). Les conditions de progression du jeu ne sont pas vérifiées. Avec un ami, en direct. Le serveur revérifie l'amitié avant de montrer les
  sauvegardes de l'autre (`TradeService.SavePairsAsync`), et de nouveau à l'envoi de la demande (de même pour les
  combats et les échecs). Demande valable 10 minutes, un échange à la fois.
- Chacun choisit le Pokémon qu'il **reçoit** (équipe et boîtes, hors cases verrouillées, œufs compris), parmi ceux que sa
  sauvegarde accepte (`SaveFile.IsCompatiblePKM` après conversion) ; un œuf de l'ami s'affiche sans l'image de son espèce.
  Validation par les deux, chacun de l'offre que sa page affiche (ignorée si l'autre vient d'en changer). Recherche et pastilles de
  « Ma collection » au-dessus des Pokémon de l'ami (voir « Filtres de « Ma collection » »).
- **Échange** : chaque Pokémon prend la place de l'autre, au format de l'autre jeu, avec le joueur comme dresseur actuel
  (`EntityImportSettings.All`) ; évolution par échange selon PKHeX (simple, objet tenu consommé, Carabing ↔ Escargaume ;
  ni œuf, ni Pierre Stase). Refusé si un Pokémon a changé depuis le choix (`TradeService.FingerprintOf` : identité et
  hachage de toutes ses données, pas seulement PID et ID de dresseur) ou si une équipe ne garderait que
  des œufs. Les deux sauvegardes sont écrites dans une même transaction (copies `echange-avant` / `echange-apres`) et
  marquées modifiées sur le serveur (`SaveModification.PokemonTraded`).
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
  accepte, tout de suite, le déposant en récupérant le Pokémon reçu. **Musiques de HeartGold / SoulSilver** (échange,
  évolution, fanfare : `wwwroot/images/sons/`, **hors Git**, `Services/TradeSounds.cs`) ; un fichier absent ne joue rien,
  sans aucun l'animation est muette. « Passer » et son coupé (retenu par le navigateur). L'échange est déjà
  écrit : l'animation ne fait que le montrer, l'évolution ne s'annule pas (seule la Pierre Stase l'empêche). Un œuf est
  dessiné, sans son image (elle révélerait l'espèce).
- Comptés dans les **statistiques** (voir « Statistiques ») : table `TradeRecords`.
- **Échange interne** (`/echange-interne?de=3&vers=5`, rubrique « Mes Pokémon », `Pages/InternalTrade.razor`) : entre deux
  sauvegardes stockées du même compte (deux parties du même jeu comprises, jamais une avec elle-même), en 4 étapes (les
  sauvegardes, le Pokémon envoyé par la première, celui qu'elle reçoit de la seconde, la confirmation avec les évolutions
  annoncées), « Retour » à chaque étape. Même mécanique et mêmes refus que l'échange entre amis
  (`TradeService.ExecuteInternalAsync`, sauvegardes revérifiées : au compte, différentes, compatibles) ; un œuf qui
  laisserait une équipe sans Pokémon est grisé (`InternalReceivableAsync`). Sauvegarde pas encore téléchargée acceptée
  (avertissement). Étapes 2 et 3 : recherche et pastilles de « Ma collection », propres à chaque étape et gardées au
  « Retour ». **Pas compté** dans `TradeRecords` ni dans les statistiques.

### GTS

`/gts`, `Pages/Gts.razor` ; mécanique `Services/GtsService.cs` (table `GtsPokemon`). Détails : `docs/claude/multijoueurs.md`.

- **Dépôt** : un Pokémon de toute « Ma collection » (stockage interne, ou équipe et boîtes d'une sauvegarde stockée ; ni œuf,
  ni pension, ni case verrouillée, ni dernier Pokémon hors œufs de l'équipe), choisi avec la recherche, l'origine, le tri et
  les pastilles de « Ma collection » (sans mode compact ; colonnes au curseur, sinon selon la largeur de la fenêtre, gardées le
  temps de la page ; `Shared/CollectionPicker.razor`, grisés : `GtsService.PickProblem`).
  Il quitte aussitôt sa place : sauvegarde modifiée sur le serveur (`SaveModification.GtsChanged`, « un passage par la
  GTS »), à télécharger. 5 offres en ligne par compte, 30 jours chacune.
- **Demande** : une espèce que le jeu du Pokémon connaît (`IsPresentInGame`), niveaux « de » / « à », sexe (refusé si
  l'espèce ne l'a pas), chromatique ou non, refus des illégaux (légalité PKHeX). Les mêmes critères pour **chercher** parmi
  les offres des autres (les 100 plus récentes), plus « Uniquement si je possède le Pokémon demandé ».
- **Échange** : comme sur console (`TradeFamily` de la sauvegarde d'où vient le Pokémon, ou de son format au stockage
  interne). Celui qui accepte donne un Pokémon de sa collection qui répond à la demande (revérifiée sur le Pokémon,
  légalité recalculée) et reçoit l'offre à sa place (même case, ou stockage interne) ; évolution par échange des deux côtés.
  L'offre est prise par une mise à jour conditionnelle : deux joueurs en même temps, un seul l'obtient. Compté dans
  `TradeRecords` (statistiques). Animation d'échange (voir « Échanges ») pour celui qui accepte, et pour le déposant en
  récupérant le Pokémon (gardée en JSON dans `GtsPokemon.TradeShow`).
- **Boîte de réception** : le Pokémon reçu par le déposant, et celui d'une offre expirée (`GtsExpiry`, toutes les heures,
  et à l'ouverture de la page), annulée ou retirée avec sa sauvegarde (suppression : la confirmation l'annonce). **Aucune
  sauvegarde n'est écrite sans son joueur** : il récupère le Pokémon dans le stockage interne ou dans une sauvegarde (première
  case libre des boîtes, règles d'un retrait du stockage interne : `SaveSession.PrepareFor`). Pastille du menu en direct
  (`GtsEvents`).
- Un Pokémon de la GTS (offre ou boîte) **reste au compte** : il compte dans la taille de la collection et dans les doublons
  (une vieille copie de sa sauvegarde est refusée, « (GTS) »).
- Pseudo du déposant et de celui qui accepte affichés, sauf profil « Personne » (« un dresseur »).

### Tris par défaut (« Mon compte » → « Préférences »)

`Account/Pages/Manage/Preferences.razor`, `Services/SortPreferences.cs` (`SiteSorts`, `SortPreferences`,
`PreferencesService`) ; détails : `docs/claude/comptes.md`.

- Un tri par défaut par onglet de l'inventaire, celui de « Ma collection » et ceux des vues générales des living dex, des
  complétions et des rubans, gardés dans le compte (colonne JSON `SortPreferences`, migration `SortPreferences` ; null ou illisible = tris d'origine ;
  seuls les tris différents de l'origine y sont écrits).
- **Priorité** : l'adresse (`?tri=`, `?ordre=`), sinon le compte. Un tri choisi sur la page s'écrit dans l'adresse, sauf
  s'il est celui du compte ; sinon en entier (`?tri=arrivee` quand le compte trie par nom). L'inventaire ne retient plus
  ses tris dans le navigateur ; un tri changé dans un onglet est gardé pendant la visite.
- Chez un autre joueur, ce sont les tris **du visiteur** ; ceux du propriétaire ne sont jamais lus.
- Formulaire et adresse lus par les mêmes fonctions (`SiteSorts.*FromQuery`) : une valeur inconnue donne le tri d'origine.
- La même page et la même colonne gardent la **disposition des écrans d'un combat** (`"combat":"empile"` ou `"cote"` ;
  absente : hybride) et leur **mode agrandi** (`"combatAgrandi":true`), voir « Combats », dans leur propre formulaire :
  enregistrer ou rétablir les tris ne les change pas, et inversement. De même pour l'**affichage des étapes d'une
  complétion** (`"completionVue":"grille"` ; absent : liste), aussi choisi par le bouton « Liste / Grille » de la page,
  qui l'enregistre dans le compte qui regarde (voir « Complétion (100 %) »). Et des **Pokémon des échecs au repos**
  (`"echecsRepos":false` ; absent : animés) et de leur **contraste élevé** (`"echecsContraste":true` ; absent : teintes et
  boucliers), aussi choisis par les cases de la page d'une partie (voir « Échecs »).

### Thèmes

`Account/Pages/Manage/Themes.razor`, liste et défaut dans `Services/SiteThemes.cs` ; détails : `docs/claude/comptes.md`.

- Choix gardé dans le compte (colonne `Theme`, null = défaut, jamais enregistré : un compte qui n'a rien choisi suit un
  changement de défaut). Le serveur pose la clé sur la page dès le premier rendu (`<html data-theme="...">`, `App.razor`).
- **Ardoise** (défaut, `wwwroot/themes/ardoise.css`) : le seul thème à cadre propre (`Components/Layout/ArdoiseLayout.razor`,
  choisi par `MainLayout` d'après la valeur en cascade `SiteTheme`) : menu repliable (cookie `menu=replie`, relu par
  `App.razor`), fil d'Ariane (`Components/Layout/Breadcrumbs.cs`), menu du compte en `details` dans la barre du haut
  **et** en bas du menu latéral (rubrique au pseudo ; sans compte : Inscription, Connexion) ; tout marche sans
  interactivité (clics gérés par `wwwroot/js/app.js`). **Pokédex** (`wwwroot/themes/pokedex.css`, tout sous
  `[data-theme="pokedex"]`) ; **Classique** (aucun style à lui).
- Les styles du menu sont isolés par composant (`NavMenu.razor.css`) : les sélecteurs d'un thème commencent par `html`
  pour passer devant. `app.css` fixe certaines couleurs en dur (`.btn-primary`, `.btn-link`, anneau du focus) : un thème
  doit les écraser explicitement.
- **Menu en rubriques**, le même dans les deux menus (`NavMenu`, `ArdoiseLayout`) : Accueil ; Mes Pokémon (Ma collection,
  Parc, Dépôt / Retrait, Échange interne) ; Inventaire (Banque d'objets, Transfert d'inventaire) ; Défis (Living dex) ;
  Multijoueurs (Rechercher un joueur, Amis, Échange, Combat) ; Sauvegardes (Mes sauvegardes, Synchronisation 3DS) ;
  Administration (administrateurs seulement). Chaque rubrique est fermée et s'ouvre d'elle-même sur l'une de ses pages
  (`SiteMenuBase`, `pokemonOpen`…), puis d'un clic. Le nom d'une page est le même dans le menu, son titre et le fil
  d'Ariane ; les adresses n'ont pas changé (`/transfert`, `/inventaire`, `/livingdex`, `/echanges`, `/combats`).
- Compteurs du menu (demandes reçues) : `Components/Layout/SiteMenuBase.cs`, communs aux deux menus. Le total des
  Pokédollars est dans la barre du haut, dans tous les thèmes (`Components/Layout/WalletLink.razor`).
- **Une nouvelle page** : un `Shared/PageHeader.razor` en tête (titre h1, nombre, aide, actions, icône), des
  `Shared/Block.razor` pour ses parties (titre h2 ; `Flush` : liste collée aux bords).
- **L'aide d'une page ou d'un bloc** va dans une infobulle (paramètre `Help` : icône « ? » à côté du titre, la bulle
  s'ouvre d'un clic et se referme d'un clic à côté ou avec Échap), pas en texte sous le titre, en courts paragraphes
  (`<p>`) et listes (`<ul>`, `<ol>` pour des étapes) plutôt qu'en un bloc ; une consigne courte
  peut rester affichée, avec son détail dans un `Shared/HelpTip.razor` à côté.

### Sécurité

- **Connexion et inscription** : voir « Comptes » (blocage après 5 échecs, limites par adresse IP).
- **En-têtes de toutes les réponses** (`SecurityHeaders.cs`, branché au début de `Program.cs`, fichiers statiques et API
  compris) : `X-Content-Type-Options: nosniff`, `Referrer-Policy: same-origin`, et une **politique de contenu (CSP)
  stricte** qui n'accepte que le site : scripts, images (plus les icônes `data:` du CSS), connexions (dont le WebSocket de
  Blazor), formulaires ; ni plugin, ni page du site dans le cadre d'un autre site. Les styles écrits dans la page restent
  permis (Blazor en écrit). La CSP que Blazor ajoute de lui-même est retirée (`ContentSecurityFrameAncestorsPolicy`) : la
  nôtre la contient. En `Development` seulement, les scripts de rechargement de Visual Studio (`localhost:*`) sont permis.
- **Aucun script écrit dans la page** : la CSP ne l'exécuterait pas. Les scripts du site sont dans `wwwroot/js` :
  `app.js` (chargé dans le `<head>` d'`App.razor` : images de remplacement, téléchargement, largeur d'écran, grille de
  l'inventaire, glisser-déposer, fermeture du menu sur téléphone), `parc.js` (qui importe `parc-modele.js`) et
  `transfert-objets.js` (modules chargés par leur page). Pas de `onerror` / `onclick` dans le
  HTML : une image absente prend `data-remplacement="images/…/inconnu.png"` (ou `data-cacher-si-absente`), un seul
  écouteur d'`app.js` s'en charge. Pas d'`<ImportMap />` (script écrit dans la page) : `parc.js` est chargé par son
  chemin, et charge Phaser par le sien (`wwwroot/lib/phaser`, servi par le site). Test
  `SecurityHeadersTests.Pages_HaveNoInlineScript`.
- **Fichiers envoyés** : 8 Mo au plus depuis le navigateur (« Mes sauvegardes » : `StoredSaveService.ReadUploadAsync`), 4 Mo depuis la 3DS (`SyncEndpoints.MaxSaveBytes`).
- **Ce que le navigateur envoie peut être trafiqué** (valeurs d'événements, arguments des méthodes appelées par
  JavaScript) : les services revérifient le compte, l'amitié (`TradeService.SavePairsAsync`) et la visibilité
  (`ParkService.GetMemberAsync`, `PlayerService.FindAsync`).

### Administration

Rôles Identity **exclusifs** (`Data/SiteSetting.cs`, `SiteRoles`, créés avec la base, identifiants fixes) : **Standard**
pour tous, **Administrateur** en plus pour ceux qui gèrent le site. Page `/administration` (`Components/Pages/Admin.razor`,
lien du menu pour les seuls administrateurs ; les autres lisent « Accès refusé »), en quatre onglets : « Général » (tout
ce qui suit, sauf les trois derniers points), « Échecs » (`?onglet=echecs`), « Brouillons d'échecs »
(`?onglet=brouillons-echecs`) et « Sauvegardes » (`?onglet=sauvegardes`) :

- **Code d'invitation** (`ABCD-EFGH`, sans caractères ambigus) : régénéré après confirmation, l'ancien ne marche plus.
  Table `SiteSettings` : au premier démarrage, il reprend `Bank:InviteCode` (`INVITE_CODE` du `.env`) ou est tiré au
  hasard ; ensuite la configuration n'est plus lue.
- **Comptes** : pseudo et rôle (jamais l'adresse), rôle administrateur donné ou retiré. Pas sur soi-même, et il en reste
  toujours un (vérifié dans la requête même du retrait). Un changement de rôle renouvelle le tampon de sécurité
  (déconnexion sous 30 minutes) ; chaque action revérifie le rôle en base (`AdminService`).
- **Premier administrateur** : le pseudo `Bank:AdminPseudo` (`ADMIN_PSEUDO` du `.env` ; « Test » seulement dans
  `appsettings.Development.json`), **tant que le site n'en a aucun** (au démarrage, à l'inscription ou au choix du
  pseudo) ; ignoré ensuite. Le dernier administrateur ne peut pas supprimer son compte (`AccountService.LastAdminMessage`).
- **Mode debug** (`Services/DebugService.cs`) : **en mémoire** (`DebugMode`), pour le compte, jusqu'à sa déconnexion ou au
  redémarrage ; chaque action revérifie en base que le compte est administrateur. Inventaire : +10 000, +100 000 et
  +1 000 000 ₽ ajoutés à une sauvegarde choisie (montants fixes, tout autre refusé, sans dépasser le maximum du jeu,
  écrits au journal) ; Parc : « + taille » / « − taille » (gratuits, hors
  journal ; réduit, le parc rend ses derniers arrivés à la collection), « Habitats (debug) », « Attaquer (debug) ».
- **Équilibrage des échecs** (onglet « Échecs », `Shared/ChessBalanceTables.razor`, calculs `Services/Chess/ChessBalance.cs`) :
  lecture seule, recalculé d'après `ChessTeams.All` et la table des types (rien en base). Parts **pondérées par le
  nombre de pièces** (8 pions, 4 de chaque type, 2 tours, 2 fous, 2 cavaliers, une reine, un roi : 16 × 16 paires) : part mangeable d'une
  équipe contre chaque autre et part super efficace, moyenne contre toutes les équipes, elle comprise (une case l'exclut) ; rois menacés (pièces sur 16 qui
  peuvent manger chaque roi) ; solde (part de A contre B moins celle de B contre A, en points) ; **types** (les 18 types,
  du plus fréquent au moins fréquent, au total et par pièce : une fois par pièce et **une fois par type de pion**, pas
  une par pion ; les équipes au survol). Puis, par équipe, deux
  tables contre les lignes (pièce et type, 7 par équipe) de toutes les équipes (ce qu'elle mange, qui la mange), même règle que les parties
  (`ChessGame.CanEat`) ; ✗₀ distingue « sans effet », le multiplicateur au survol. Case **« Avec les brouillons »**
  (`&brouillons=oui`) : chaque brouillon compté et complet remplace l'équipe qu'il modifie (à sa place) ou s'ajoute (nouvelle
  équipe, ajoutée à la moyenne) ; chaque chiffre montre son écart avec les équipes du jeu (« (+6) », vert s'il est favorable
  à l'équipe de la ligne ; sans couleur pour les types). Une case par brouillon pour le compter. Chaque section se
  replie (clic sur son titre, « Tout replier », « Tout déplier ») : repliée, elle n'est pas calculée ; l'état est gardé
  dans le navigateur (`localStorage`), un lien du menu déplie la section visée.
- **Brouillons d'échecs** (`Shared/ChessTeamDrafts.razor`, `Services/Chess/ChessDraftService.cs`, table
  `ChessTeamDrafts`) : équipes proposées par les administrateurs (communes à tous), **jamais jouées** : les parties ne lisent
  que `ChessTeams.All`, un brouillon équilibré est recopié dans le code (bouton « Copier pour Claude » : le texte de
  l'équipe ; affiché aussi, si la copie est refusée). Nouvelle équipe, ou copie d'une équipe du jeu qu'elle remplacera dans
  l'équilibrage. Cases : deux types de pion (a, c, e, g puis b, d, f, h), chacun à une ou deux espèces **du même type**
  (la 2e se joue à tour de rôle, comme Nidoran♂ et Nidoran♀), puis une pièce par case. Pokémon cherché par nom (sans
  accents) ou numéro parmi les 1 025 espèces et leurs formes (`ChessDex` : types de Écarlate/Violet, Méga-Évolutions de
  Légendes Z-A) ; il garde **un de ses vrais types**. Enregistré à chaque changement ; chaque action revérifie le rôle et
  chaque valeur (case, espèce, forme, type, équipe de départ). **Un seul brouillon compté par équipe du jeu** (en compter un
  décompte les autres). Remarques (sans bloquer) : cases vides (pas compté), pas d'image fixe, pas de sprites animés de la
  forme (le plateau ne pourrait pas le montrer), pas de sprites chromatiques, même espèce deux fois, deux pions du même type.
- **Sauvegardes** (onglet, `Shared/AdminStoredSaves.razor`) : une partie stockée par un autre compte (un fichier
  modifié peut prendre le nom et l'ID de dresseur d'un autre) se cherche par nom de dresseur, ID ou pseudo, puis se
  **libère** : retirée de ce compte avec ses Pokémon (copie de sécurité), trace de modification du site effacée
  (`StoredSaveService.ReleaseForAdminAsync`).

### Sauvegardes stockées (consultation)

`Pages/Saves.razor`, `Services/StoredSaveService.cs`. Les Pokémon d'une sauvegarde stockée (équipe, boîtes, pension...)
sont dans la collection en **lecture seule** (ni retrait vers un jeu, ni téléchargement `.pkX`) : seul « Dépôt / Retrait »
les déplace, en réécrivant la sauvegarde sur le serveur.

- **Une partie stockée une seule fois sur tout le serveur**, tous comptes confondus : génération + jeu + ID dresseur / ID
  secret + nom du dresseur (`SaveIdentity`) ; dissuasif, pas infaillible. Pas d'ID secret en 1re et 2e génération.
- « Dépôt / Retrait » ne travaille que sur les sauvegardes stockées : il les réécrit sur le serveur (voir plus haut).
- Mise à jour avec moins de temps de jeu : confirmation demandée.
- **Suppression** : « télécharger et supprimer » ou « supprimer sans télécharger », ce second choix refusé par le serveur
  (`StoredSaveService.DeleteWithoutDownloadAsync`) tant qu'une version modifiée sur le serveur n'a pas été téléchargée.
  Une copie est gardée dans `Data/backups/` à chaque fois (non mentionnée au joueur).
- **Copies de sécurité** : 20 au plus par sauvegarde (`BankService.KeptBackups`), les plus anciennes supprimées à chaque
  nouvelle. Nom préfixé par la sauvegarde : `s<id>_` (sauvegarde stockée, « Dépôt / Retrait » compris) ; les anciennes
  `t<empreinte de la partie>_` (fichiers envoyés dans « Dépôt / Retrait » avant qu'il ne prenne que des sauvegardes
  stockées) et les copies d'avant ce préfixe ne sont jamais purgées.
- **Nombre** : 100 sauvegardes et mondes stockés par compte au plus (`StoredSaveService.MaxSavesPerAccount`) ; la taille
  de la collection ne compte que les Pokémon, une partie vide passerait sinon toujours.
- **Nom de fichier** : il accompagne « Jeu — Dresseur » partout (en dessous, ou « Noire — Ghal · noir.sav » sur une
  ligne). Le journal garde le nom du moment de l'opération (`WalletOperation.SaveLabelOf` ; migration `JournalFileNames`).
- **Rouge Feu ou Vert Feuille** : même format, PKHeX répond toujours Rouge Feu. `SaveVersion` (à chaque lecture, rien
  d'écrit dans le fichier) nomme la sauvegarde Vert Feuille si les Pokémon du dresseur (même nom, ID et ID secret) en
  viennent en majorité ; son Deoxys prend alors la forme Défense en combat. `SaveIdentity` garde Rouge Feu pour les deux,
  pour que l'empreinte ne change pas. Les anciennes sont renommées au démarrage (`StoredSaveService.FillGameNamesAsync`).
- **Modifiée sur le serveur** (règle anti-copie, `SaveModification`, écrite par `InventoryService.SaveServerChangeAsync`) :
  après un paiement (ou un ancien retrait d'argent), un transfert d'objets, un échange, la GTS ou un dépôt / retrait de Pokémon
  (migration `PokemonMoved`), la mise à jour est bloquée tant que la version
  modifiée n'a pas été téléchargée, puis n'accepte qu'un fichier avec **plus** de temps de jeu, ou à temps égal le fichier
  exact rendu par le serveur (empreinte SHA-256 ; en Game Boy, la même mémoire du jeu, les 32 premiers Ko :
  `StoredSaveService.SameGameBoyMemory`). L'ancienne sauvegarde du jeu est refusée. Dissuasif, pas infaillible.

### Doublons (vieille copie d'une sauvegarde)

Un Pokémon déposé peut réapparaître dans une **vieille copie** de sa sauvegarde. Chaque Pokémon a une **empreinte**
(`BankPokemon.Fingerprint`, `Services/PokemonFingerprint.cs`), sans l'espèce, qui ne change pas à l'évolution :

- 3e génération et suivantes : PID + ID dresseur complet (ID + ID secret) ;
- 1re et 2e génération (sans PID) : IV + ID dresseur + nom du dresseur + famille d'évolution (environ 1 risque sur 65 000
  de confondre deux Pokémon du même dresseur et de la même famille).

Une sauvegarde dont un Pokémon est déjà **ailleurs dans le compte** (stockage interne ou autre sauvegarde stockée ;
**jamais entre comptes**) est **refusée**, avec 5 noms au plus dans le message : « Mes sauvegardes » (ajout et mise à
jour ; une mise à jour ne se compare pas à sa version précédente, et le contrôle passe avant la question du temps de jeu),
la 3DS (`raison` : `Duplicate`). « Dépôt / Retrait » refuse à la validation le dépôt d'un Pokémon déjà au stockage interne
(déposé entre-temps depuis un autre onglet), avant les retraits. Revers acceptés : Pokémon d'événement à PID fixe ou d'échange en jeu, et un
Pokémon échangé en jeu entre deux parties du même compte (l'« Échange interne » le fait sans ce souci : le Pokémon passe
d'une sauvegarde à l'autre sur le serveur). Empreinte calculée à l'enregistrement, et au démarrage pour les plus
anciens (migration `PokemonFingerprints`). Détails : `docs/claude/collection.md`.

### Synchronisation depuis une 3DS

Le homebrew **PokeBank Sync** (dépôt à part, `3DS_Saves_Synchronization`) envoie les sauvegardes d'une 3DS vers les
sauvegardes stockées et les récupère. Page `/sauvegardes/3ds` (`Pages/Sync3ds.razor`), service `SyncService`.

- **Liaison** : code de 8 caractères (`ABCD-EFGH`, sans 0/O ni 1/I/L), 10 minutes, une seule fois, échangé contre un
  **jeton longue durée** gardé sur la carte SD ; le site n'en garde que l'empreinte SHA-256. La page relit toutes les 3
  secondes tant que le code est affiché. **Retirer** une console rend son jeton inutilisable.
- **Envoi** : ajoute une partie, ou met à jour celle **de ce compte**, avec toutes les règles des sauvegardes stockées.
  Fichier identique ignoré (`inchangee` ; en Game Boy, même mémoire du jeu) ; sous un autre nom, seul le nom change. Rien
  n'est jamais forcé. Nom de fichier nettoyé (sans dossier ni caractère de contrôle, 100 caractères et 150 octets au
  plus : `SyncService.CleanFileName`, aussi pour les fichiers envoyés depuis le site). Emplacement sur la console (`cle`)
  noté à chaque envoi réussi (table `SyncSaveLocations`, 300 par console au plus, le plus ancien oublié).
- **Récupération** : la console fait **comparer** sa sauvegarde par le site avant de la remplacer : refusé si autre
  partie ou plus de temps de jeu sur la console ; identique : « à jour » ; sinon récupérable. Le téléchargement par la
  console vaut « Télécharger » (lève le blocage de « Mettre à jour »). Cas sans issue : la console a joué après une
  modification du site sans la récupérer.

API (JSON, messages en français prêts à afficher ; `MonsutaPotaru/Api/SyncEndpoints.cs`) :

| Requête | Réponse |
|---|---|
| `POST /api/sync/liaison` `{"code", "nom"}` | `{"jeton", "compte", "message"}` ; 400 si le code est faux ou expiré, 429 au-delà de 10 essais par minute depuis la même adresse IP (celle transmise par Caddy) |
| `GET /api/sync/compte` | 429 sur toutes les requêtes ci-dessous au-delà de 60 par minute pour un même jeton (`SyncEndpoints.ApiCallsPerMinute`). `{"compte", "console"}` : vérifie le jeton (`compte` : le pseudo, ou l'adresse d'un compte qui ne l'a pas encore choisi) |
| `POST /api/sync/sauvegardes?fichier=nom.sav&cle=...`, corps = fichier brut (4 Mo au plus) | `{"statut", "raison", "message"}` ; `statut` : `ajoutee`, `mise-a-jour`, `inchangee` ou `refusee` (`raison` : `StoreStatus`) |
| `GET /api/sync/sauvegardes` | `{"sauvegardes": [{"id", "jeu", "dresseur", "idDresseur", "fichier", "empreinte", "tempsDeJeu", "modifieeSurSite", "console", "famille", "cles"}]}` ; `console` : `3ds`, `ds`, `gba`, `gb` ou `autre` ; `famille` en DS : `DP`, `Pt`, `HGSS`, `B`, `W`, `BW`, `B2`, `W2`, `B2W2` ; en Game Boy : `RB` (Rouge, Bleu, Vert), `YW` (Jaune), `GS` (Or, Argent), `C` (Cristal), suivis de `-JP` ou `-KO` (versions japonaise et coréenne, de disposition différente) (`SyncService.DescribeForConsole`) |
| `POST /api/sync/sauvegardes/{id}/comparer`, corps = sauvegarde de la console | `{"verdict", "raison", "modifieeSurSite", "message"}` ; `verdict` : `recuperable`, `a-jour` ou `refusee` ; `raison` d'un refus : `autre-partie` (la console cherche alors une autre place), `plus-avancee`, `illisible`, `absente` |
| `GET /api/sync/sauvegardes/{id}?cle=...` | Fichier brut de la version du site (404 si elle n'existe plus) |

Toutes sauf la liaison demandent `Authorization: Bearer <jeton>` (401 sinon, jeton inconnu ou console retirée).

### Filtres de « Ma collection »

Pastilles de filtres (`Pages/Collection.razor`), aussi dans la fenêtre de choix du « Parc » : génération (d'après le
numéro de Pokédex), type (types récents de l'espèce et de la forme), sexe, nature, talent (ceux de la collection),
IV (minimum par statistique), niveau (« de » / « à », bornes comprises, inversées si besoin), forme, Méga-Évolution
(gemme ou orbe tenus), chromatique, surnom (différent du nom de l'espèce) et œuf. Valeurs d'un filtre en « ou », filtres
en « et » ; les œufs sont exclus dès qu'un autre filtre qu'« Œuf » est actif (leur espèce reste cachée). Tout est gardé
dans l'adresse avec la recherche, l'origine et le tri
(`?generation=1,2&type=feu,eau&sexe=f&iv=pv31,vit25&niveau=20-40&surnom=oui&mega=oui`, `niveau=-29`, `niveau=51-`).

Les mêmes pastilles et la même recherche (espèce ou surnom, casse et accents ignorés) sont au-dessus des Pokémon à
choisir de l'échange entre amis, de l'échange interne et de l'équipe de combat (`Shared/PokemonPickerSearch.razor`) :
ces Pokémon sont lus dans une sauvegarde, filtrés en mémoire avec les mêmes règles (`PokemonFilterTraits`,
`PokemonSearch.Filter`), dans l'ordre des boîtes, sans tri ; rien dans l'adresse (gardés le temps de la page). La
recherche ne trouve pas un œuf par son espèce, même chez l'ami. Sur les Pokémon d'un ami, nature et IV ne sont pas
affichés mais se devinent avec les filtres (voulu : choisir « le Pokémon aux bons IV »).

1re et 2e génération : IV ramenés à l'échelle actuelle (× 2 + 1 ; Atq. Spé. et Déf. Spé. = « Spécial »), nature de leur
transfert vers les jeux suivants (expérience modulo 25), pas de talent. Ces caractéristiques sont enregistrées avec
chaque Pokémon (`Services/PokemonTraits.cs`) : la collection filtre en base, sans relire les fichiers.

### Mode compact de « Ma collection »

Interrupteur « Mode compact » (`?compact=1`, désactivé par défaut) : un dossier par **espèce**, toutes formes réunies,
image de la forme de base non chromatique, nombre de Pokémon en bas à droite ; une espèce à un seul Pokémon garde une
case normale ; tous les œufs dans un dossier « Œufs », toujours à la fin. Recherche, origine et pastilles s'appliquent
d'abord ; dossiers et contenu suivent le tri (placés comme leur premier Pokémon). Tri en plus, en mode compact seulement :
**Quantité** (`?tri=quantite`), les dossiers les plus nombreux d'abord (inversable), à égalité par numéro de Pokédex
croissant, leur contenu par arrivée ; pas proposé dans les préférences ; en quittant le mode compact (ou par un lien sans
lui), le tri du compte reprend. Un dossier ouvert déroule ses Pokémon
dans les cases suivantes ; plusieurs à la fois, pas gardés dans l'adresse. Marche aussi chez un autre joueur. La liste
reste chargée au défilement : une requête regroupe par espèce (`BankService.GetGroupsAsync`), puis seules les cases
visibles sont lues (`CollectionFolderLayout`).

### Images des Pokémon

Partout, l'image suit la **forme**, la **femelle** quand elle diffère, le chromatique ; un Pokémon qui tient sa
**Méga-Gemme** (ou Kyogre / Groudon leur orbe) est montré méga-évolué (jamais Méga-Rayquaza, sans gemme). Une forme sans
image à elle prend celle de l'espèce (liste dans `PokemonSpritesTests`). Images Gigamax rassemblées mais pas encore
utilisées. Détails : `docs/claude/images.md`.

### Inventaire (Pokédollars et objets)

`Pages/Inventory.razor`, `Services/InventoryService.cs`, règles des sacs dans `Services/SaveBag.cs` ; détails :
`docs/claude/inventaire.md`.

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
  rares, Lettres (`SaveBag.MailItems`), Cristaux Z, Baie Enigma de 3e génération, baies plantées, objets d'Or / Argent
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

### Parc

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
  en cascade quand il quitte la collection). Nom, cartes et textes de chaque paysage : `ParkLandscapes`.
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
- Fenêtre « Choisir les Pokémon » : liste « Tous les Pokémon » (par défaut) / « Ceux de ce parc » / « Dans aucun parc »,
  d'après le parc enregistré (rien ne bouge avant « Valider ») ; un filtre d'affichage seulement, `SetAsync` revérifie.
- La fiche n'est donnée que pour un Pokémon de ce parc (`ParkService.GetMemberAsync`). Positions et déplacements à la
  souris ne sont pas enregistrés (navigateur seulement). Visiteurs : rien qui modifie.
- Déplacer un Pokémon : **appui d'une demi-seconde sans bouger** (souris ou doigt), un cercle se remplit à côté de lui ;
  bouger avant fait défiler la vue (on ne prend pas un Pokémon en voulant seulement bouger la vue).

### Living dex

`/livingdex`, `Pages/LivingDexes.razor` et `Pages/LivingDexPage.razor`, table `LivingDexes` (`Data/LivingDex.cs`), jeux
et modes dans `LivingDexGames` (`Services/LivingDexService.cs`), global dans `Services/GlobalLivingDex.cs`. Modes et cases
jeu par jeu, préférences de l'utilisateur, images : `docs/claude/living-dex.md`.

- Jeux de la 1re à la 9e génération (pas Colosseum, XD, ni Légendes Z-A). **Un living dex normal et un chromatique par
  jeu et par compte** (index unique compte + jeu + `Shiny`), une sauvegarde pour un seul living dex, même entre normal
  et chromatique (index unique) ; supprimer la sauvegarde supprime son living dex (cascade).
- PKHeX ne distingue pas Rouge de Bleu, Or d'Argent, Rubis de Saphir, Rouge Feu de Vert Feuille, ni Diamant de Perle :
  la sauvegarde est proposée pour les deux jeux. À partir de la 5e génération, chaque sauvegarde dit son jeu.
- **Comptage** : équipe et boîtes de la sauvegarde liée (pas les œufs), donc à jour à chaque mise à jour de la sauvegarde.
- **Modes** : Régional, National, Complet (chaque forme qu'une sauvegarde du jeu peut contenir, pas le sexe) ; en
  Régional et National n'importe quelle forme compte, en Complet la forme exacte. Un mode identique à un autre, ordre
  compris, est caché ; la 1re génération, où les trois sont identiques, garde le **Régional** (Kanto) : sa carte n'apparaît
  qu'en Régional dans la vue générale, et elle ne compte qu'en régional dans les statistiques (`LivingDexGames.RegionalOnly`).
  Cases qui demandent un exemplaire de plus (Méga, Primo, Gigamax), un objet dans le sac (Shaymin
  Céleste, Hoopa Déchaîné jusqu'à la 6e, Méga de Let's Go) ou une forme fixée par le jeu (Deoxys de 3e génération).
- **Chromatique d'un jeu** (`LivingDex.Shiny`, `LivingDexGames.Get(jeu, shiny: true)`) : pas en 1re génération
  (`HasShiny`) ; seulement les chromatiques de sa sauvegarde ; un seul mode, le Régional (Let's Go : son Pokédex, en
  National) ; sans les espèces de `GlobalLivingDex.ShinyLockedSpecies`, les autres cases gardent leur numéro régional ;
  sprites dans `chromatique/` (jusqu'à la 5e génération), sinon images chromatiques de la collection ; jaquette avec le
  Charme Chroma.
- Vue générale : `?mode=regional|complet|ultime`, `?filtre=chromatiques|normaux` (global chromatique compris dans
  « chromatiques », `LivingDexGames.Matches`), `?tri=generation|completion`, `?ordre=desc` (`LivingDexGames.Sort` : le chromatique
  d'un jeu suit son normal ; sans tri dans l'adresse, celui du compte, voir « Tris par défaut ») ; une carte sans le
  mode demandé compte en National, ou dans son seul mode (« Régional seul »), sauf la 1re génération, cachée hors du
  Régional ; pourcentage arrondi vers le bas (`LivingDexGames.Percent`). Page : `?filtre=manquants|possedes`, colonnes `?colonnes=12`
  (`Shared/GridColumns.cs`, commun avec « Ma collection »).
- **Global** (`LivingDexGame.Global`, `StoredSaveId` null) : stockage interne seulement, sans œufs ni chromatiques,
  chaque exemplaire pour une seule case ; formes reconnues par leur nom anglais chez PKHeX ; National 1 025, Complet
  1 284, Ultime 1 579. **Global chromatique** (`LivingDexGame.GlobalShiny`) : les chromatiques seulement, sans
  `GlobalLivingDex.ShinyLocked` (National 1 000, Complet 1 244, Ultime 1 508).
- Images : `outils/images.py livingdex` (sprites PokéAPI, jaquettes Bulbagarden Archives) ; sans elles, l'image de la
  collection (`LivingDexGames.Fallback`).
- **All the Mons** (`LivingDexGame.AllTheMons`, `Services/Cobblemon/AllTheMonsLivingDex.cs`) : un par compte, sur un
  monde Minecraft stocké (génération 0), qui ne sert à aucun autre living dex ; compte l'équipe et le PC du monde,
  **chromatiques compris** (pas encore de living dex chromatique) ; modes et règles du global (National, Complet, Ultime,
  exemplaire de plus pour les Méga et Gigamax), cases adaptées au modpack : sans ce que Cobblemon n'a pas (Pichu Troizépi,
  Dominants, Partenaires de Let's Go, capes de Papilord, motifs de Lépidonille et Pérégrain, Arceus Légende, Fragilady
  Reine) ; avec, en Complet et Ultime, toutes les Méga de Légendes Z-A (celles de PKHeX), Stari Patrickyu, Floette
  Éternelle, Piglich et Creepyon (espèces du modpack, n° 9901 et 9902, aussi en National) ; en Ultime, les coupes de
  Couafarel et trois motifs de Prismillon de Cobblemon. National 1 027, Complet 1 336, Ultime 1 594. Forme d'un Pokémon :
  `CobblemonPokemon.FormKey` (nom anglais de PKHeX, ou identifiant de Cobblemon). Jaquette et images propres au modpack
  versionnées dans `wwwroot/minecraft/` (rendus des modèles du mod : `outils/rendu-cobblemon.py`). Tables relevées dans
  les fichiers du modpack : à revoir à sa mise à jour (`docs/claude/living-dex.md`).

### Rubans

`/rubans`, `Pages/RibbonList.razor` et `Pages/RibbonPage.razor`, table `RibbonTrackers` (`Data/RibbonTracker.cs`,
migration `RibbonTrackers`), `Services/RibbonService.cs`, rubans comptés dans `Services/Ribbons.cs`. Détails :
`docs/claude/rubans.md`.

- **Suivi** d'un Pokémon de la collection (stockage interne ou sauvegarde stockée ; pas les œufs, pas un Pokémon sans
  empreinte), **retrouvé par son empreinte** (`BankPokemon.Fingerprint`) : les lignes d'une sauvegarde stockée sont
  recréées à chaque mise à jour. Un suivi par Pokémon et par compte (index unique compte + empreinte). L'identifiant
  envoyé par le navigateur est revérifié (Pokémon du compte).
- **Ajout** : choix dans toute la collection avec `Shared/CollectionPicker.razor` (comme le dépôt GTS : recherche, origine,
  tri, colonnes, pastilles de « Ma collection », rien dans l'adresse) ; œufs, Pokémon sans empreinte et déjà suivis grisés
  avec leur raison (`RibbonService.UnavailableAsync`, mêmes messages que `AddAsync`, qui revérifie).
- Chaque lecture reprend l'état du Pokémon dans le compte (le plus récent s'il y en a plusieurs) ; **parti** du compte, le
  suivi garde son dernier état connu (octets et affichage) et se remet à jour s'il revient. Arrêter le suivi ne touche pas
  au Pokémon.
- **Rubans comptés** (42, `Ribbons.All`, la même liste pour tous) : ceux que n'importe quel Pokémon peut obtenir en jouant,
  Colosseum / XD compris (National, Terre) ; pas les distributions, les anciens tournois, les Marques ni Exceptionnel. Les rubans de
  concours et de combat de 3e et 4e génération deviennent **Souvenir Concours** (sur 40) et **Souvenir Combat** (sur 8),
  un ruban chacun, obtenu dès le premier, doré au complet ; un Pokémon encore en 3e ou 4e génération est compté pareil
  (`Ribbons.MemoryCounts`). Un ruban que le Pokémon ne peut plus obtenir compte quand même (voulu).
- **Complétion sur 88** (`Ribbons.Total`) : les 40 rubans simples, et ceux des souvenirs un par un (40 + 8), d'après leur
  compteur (`RibbonState.Earned` / `Worth`). Un souvenir entamé est à la fois dans « Manquants » et « Possédés ».
- **Détail d'un souvenir** (fenêtre au clic, `Ribbons.ContestParts` / `BattleParts`) : chacun de ses rubans, obtenu ou
  manquant jusqu'à la 5e génération ; à partir de la 6e, le jeu ne garde que le compteur : « Inconnu », sauf à 0 ou au
  complet.
- Vue générale : recherche par surnom ou espèce (sans accents), `?tri=ajout|nom|completion`, `?ordre=desc` (sans tri
  dans l'adresse, celui du compte, voir « Tris par défaut »). Page : `?filtre=manquants|possedes`.
- Images : `outils/images.py rubans` (PKHeX), listes `RIBBONS` et `RIBBON_PARTS` à garder en accord avec `Ribbons` (testé).

### Complétion (100 %)

`/completion`, `Pages/CompletionList.razor` et `Pages/CompletionPage.razor`, table `Completions` (`Data/Completion.cs`,
migration `CompletionChallenge`), `Services/Completion/` : service (`CompletionService.cs`), sections, conditions et
textes communs (`Completion.cs`), lecture d'une partie (`Gen1Completion.cs` à `Gen9Completion.cs`), tables générées
(`Gen1CompletionData.cs` par `outils/completion_gen1.py`, et ainsi de suite jusqu'à `Gen9CompletionData.cs` par
`outils/completion_gen9.py`). Détails : `docs/claude/completion.md`.

- Pour l'instant **de la 1re à la 9e génération** (sans Légendes Z-A) : Rouge, Bleu, Jaune, Or, Argent, Cristal (versions internationales :
  une sauvegarde japonaise ou coréenne a d'autres adresses, pas proposée), Rubis, Saphir, Émeraude, Rouge Feu, Vert
  Feuille, Diamant, Perle, Platine, HeartGold, SoulSilver, Noire, Blanche, Noire 2, Blanche 2, X, Y, Rubis Oméga, Saphir
  Alpha, Soleil, Lune, Ultra-Soleil, Ultra-Lune, Let's Go, Pikachu / Évoli, Épée, Bouclier, Diamant Étincelant, Perle
  Scintillante, Légendes Arceus, Écarlate et Violet (toutes les langues : les drapeaux sont lus par PKHeX). 7e génération :
  section Dresseurs lue dans les ROM : dresseurs des routes et **combats lancés par un script** (hors histoire : Doyens,
  Capitaines, Conseil 4, dernier combat de la Ligue, Guzma au Manoir Chelou, Elsa-Mina au Paradis Æther), au premier de
  leurs lieux, « Lieu inconnu » sans lieu, variantes d'un combat (Pokémon de départ, version) en une ligne ; pas Let's Go ; 8e génération : pas de section Dresseurs (FlagsEditorEX ne donne pas leur lieu). Let's Go : une sauvegarde
  proposée pour les deux jeux (PKHeX ne les distingue pas).
  **Une complétion par jeu et par compte** (index unique compte + jeu), une
  sauvegarde pour une seule (index unique) ; la même sauvegarde peut avoir aussi son living dex ; supprimer la sauvegarde
  supprime sa complétion (cascade). Rouge / Bleu, Or / Argent, Rubis / Saphir, Rouge Feu / Vert Feuille et Diamant /
  Perle : la sauvegarde est proposée pour les deux jeux.
- **Lue dans la sauvegarde liée** à chaque affichage (drapeaux d'événements, objets ramassés, objets cachés, échanges,
  badges, Pokédex « capturé » du jeu, Panthéon, amitié de Pikachu) : à jour à chaque mise à jour de la sauvegarde. Rien
  à cocher à la main.
- **Sections** au même poids (pourcentage global = moyenne des sections, fractions exactes, arrondi vers le bas : 100 %
  seulement quand tout est fait) : Histoire (badges, étapes clés, Ligue ; Jaune : amitié de Pikachu au maximum ; 2e
  génération : les 16 badges, Red ; 7e génération : les épreuves par leur cristal Z, les Poké Montures), Pokédex (les
  151, les 251, ou le national de 386 en 3e génération, de 493 en 4e, de 649 en 5e, de 721 en 6e, de 802 en Soleil /
  Lune et de 807 en Ultra-Soleil / Ultra-Lune, Mew, Celebi, Jirachi, Deoxys, Arceus, Genesect et Marshadow compris ;
  Let's Go : les 151 de Kanto, Meltan et Melmetal ; Épée / Bouclier : les 584 des Pokédex de Galar, de l'Isolarmure et de
  Couronneige, les DLC comptent toujours ; Diamant Étincelant / Perle Scintillante : le national de 493 ; Légendes Arceus :
  les 242 de Hisui, chacun en trois étapes, capturé, recherche au niveau 10 et Parfait ; Écarlate / Violet : les 692
  présents dans le jeu, Paldea, Septentria, Myrtille et légendaires des Friandises, les DLC comptent toujours), Dresseurs (chacun, rival
  compris ; 1re génération : pas le Conseil 4, remis à zéro après le Panthéon ; 4e génération : seulement les dresseurs
  qui gardent une trace, pas les combats lancés par un script comme ceux du rival ; 6e génération : les dresseurs des
  cartes et ceux dont le script lève le drapeau (dresseurs d'arène, familles de la Route 111…), pas le rival, Lysandre
  ni les Teams ; en Rubis Oméga, les sbires Magma, en Saphir Alpha, les sbires Aqua ; 9e génération : les dresseurs
  des routes, de Septentria et du Terra-Dôme, et ceux des Arènes, faits d'office par le badge ; lieu d'après leur zone,
  classe traduite à la main, au genre épicène quand le jeu ne le dit pas), Objets (au sol, cachés, jetons cachés,
  cadeaux, CT, cannes ; 6e génération : chaque CT et CS, boutiques et Maison de Combat comprises, et chaque Méga-Gemme,
  comptées dès qu'elles sont dans le sac ou tenues par un Pokémon ; 7e génération : chaque CT et chaque cristal Z hors
  épreuves, Méga-Gemmes de Let's Go, dès qu'ils sont dans le sac ; 8e génération : chaque CT, et en Épée / Bouclier
  chaque DT, dès qu'elles sont dans le sac (une DT apprise en sort : l'étape redevient à faire, choix de l'utilisateur) ;
  pas de section Objets en Légendes Arceus, ses objets reviennent ; 9e génération : chaque objet au sol, les cadeaux des
  représentants de la Ligue et du Clan des Monstres, et les 229 CT, chacune faite dès que sa recette est débloquée, même
  utilisée ou jamais fabriquée), Rencontres uniques (légendaires, Ronflex, Pokémon offerts, échanges du jeu…). En 2e génération,
  une sixième : **Quêtes annexes** (4 puzzles et 26 Zarbi des Ruines d'Alpha, Fratrie des sept jours, Noigrumes de
  Fargas, Ranch Meumeu, pont Pépite, poupée de Copieuse… ; en 3e génération : tableaux des concours de rang Master,
  symboles de la Zone de Combat, Maîtres des capacités à usage unique, baies du Maître des Baies, et à Hoenn les
  **rubans** des 20 concours, Gagnant, Victoire et Effort ; en 4e génération :
  concours de rang Master, 28 Zarbi, formes de Motisma, Giratina et Shaymin en Platine, puzzles et salles des Ruines
  d'Alpha en HeartGold / SoulSilver, et les **rubans** des Super Concours Normal à Ultra (Diamant, Perle, Platine), les
  six Aptitude de la Tour de Combat et Effort ; un ruban compte s'il est sur un Pokémon **de la sauvegarde** (équipe ou
  boîtes : parti à la banque, l'étape redevient à faire, choix de l'utilisateur), et le **PokéAthlon** d'HG / SS (77 étapes :
  5 parcours gagnés, trophées et objets exposés des quatre salles du musée, recalculés d'après le bloc PokéAthlon de la
  sauvegarde, 27 Cartes Mémo ; pas les parcours en connexion ni la Coupe des Cracks) ; en 5e génération : Chefs du Métro de Combat, les 100 parures du Music-Hall, et en
  Noire 2 / Blanche 2 chaque tournoi du PWT et chacune des 254 médailles, dont celles du Gratte-Ciel Noir / de l'Arbre
  Creux Blanc et des films de Pokéwood ; en 6e génération : Maison de Combat (Châtelaines en normal et en Super), les 30
  épreuves du Super Training, en X / Y chaque noble du Château de Combat (son drapeau de dresseur), et en Rubis Oméga / Saphir Alpha la progression des Concours Live ; en 7e génération :
  Arbre de Combat (Red / Blue au 20e combat, puis 50 victoires en Super), Boîte, Cœurs et Cellules Zygarde (95 ou 100,
  chacune à son lieu), les 28 Pokémon du Scanner des Îles (par le Pokédex : rien d'autre ne les garde), et en Let's Go
  les 153 Experts, Grand Maître, Red, Green ; pas les Coachs, sans trace connue ; en 8e génération : les 149 Taupiqueur
  d'Alola d'Épée / Bouclier, chacun à son lieu ; en Diamant Étincelant / Perle Scintillante, la Tour de Combat (Magnat,
  rang 10 de la classe Expert), les concours de rang Master, les 28 Zarbi et les statues des Grands Souterrains ; en
  Légendes Arceus, les 107 Flammes Étranges (comptées par région), les 28 Zarbi et les rangs du Groupe Galaxie ; pas le
  rang de la Tour de Combat d'Épée / Bouclier, ni les missions ni les revanches des Monarques d'Arceus, sans trace
  connue ; en 9e génération : pieux des Fléaux, revanches d'Arène et de la Team Star, raids 3★ à 6★, glisse du Mont
  Nappé, Chasse aux Monstres, quête de Billy et O'Nare, diplômes du Pokédex, coachs spéciaux du Club de la Ligue,
  Gromago ; pas le Grand Tournoi ni les contrôles de l'Académie, sans trace connue). Les étapes des
  distributions comptent (choix de l'utilisateur) : GS Ball de Cristal et son Celebi, Ticket Éon, Mystique, Aurora et
  Vieille Carte en 3e génération ; en 4e, seulement celles qui ont été distribuées (Carte Membre et Lettre en Platine,
  GS Ball et Arceus en HeartGold / SoulSilver ; pas la Flûte Azur ; le Pass Liberté de Victini en Noire / Blanche ;
  en 6e, la Braségalite de X / Y et la Diancite ; pas la Latiasite ni la Latiosite de X / Y,
  qui ne viennent que d'un échange ; en 7e, les cristaux Z distribués ; en Let's Go, Meltan et Melmetal (Pokémon GO) ;
  en 6e et 7e génération, **pas les Pokémon reçus par cadeau mystère** (Diancie, Hoopa, Volcanion, ceux de Rubis Oméga /
  Saphir Alpha, Magearna, Marshadow, Zeraora, Pikachu Casquette Partenaire, et en Diamant Étincelant / Perle
  Scintillante Darkrai, Shaymin et Arceus), ni Mew de la Poké Ball Plus (Let's Go, DÉ/PS), qui restent dans le Pokédex ;
  les Pokémon débloqués par la sauvegarde d'un autre jeu comptent : Pikachu et Évoli Gigamax d'Épée / Bouclier, Jirachi
  de DÉ/PS, Darkrai et Shaymin d'Arceus).
  Rien à cocher à la main : une étape sans trace dans la sauvegarde (achats au Casino, Concours de
  Capture, rangs des concours en dessous de Master…) n'est pas comptée, ni un objet qui revient (objets cachés
  renouvelables de Rouge Feu / Vert Feuille, cadeaux quotidiens, nectars des jardins d'Alola).
- **Choix exclusifs** (fossile Dôme ou Nautile, Kicklee ou Tygnon) : une seule étape, faite dès que l'un est choisi.
  **Étapes ratées** (plus faisables dans la partie : les Rockets de la Sylphe SARL après Giovanni, le premier combat
  contre le rival sur la Route 22 après le badge de Pierre ; en 2e génération, les Rockets du Puits Ramoloss, du
  repaire d'Acajou et de la Tour Radio, les passagers du premier voyage de L'Aquaria ; en 3e et 4e génération, chaque
  dresseur visible au départ puis parti sans avoir été battu ; en 5e, sauf ceux d'une seule version, que le jeu
  cache dans l'autre) : comptées dans le total,
  marquées « raté » (choix de l'utilisateur : le 100 % reste strict).
- **Vue générale** : tri « Génération » (ordre des jeux, ou son exact inverse) ou « Complétion » (moyenne exacte des
  sections, en fractions : deux cartes affichées au même pourcentage restent départagées ; à égalité, l'ordre des jeux),
  ↑ / ↓ ; gardé dans l'adresse (`?tri=generation|completion`, `?ordre=desc`), sinon celui du compte (« Tris par
  défaut »). Création : jaquettes groupées par génération, repliées au départ, comme pour les living dex
  (`Shared/GamePicker.razor`).
- Page : `?section=pokedex|dresseurs|objets|rencontres|quetes` (Histoire sans rien), `?filtre=manquants|faits` ; étapes
  groupées par lieu dans l'ordre de l'aventure ; Pokédex et Zarbi en sprites du jeu, comme le living dex.
- **All the Mons** (`LivingDexGame.AllTheMons`, `Services/Cobblemon/AllTheMonsCompletion.cs`, tables
  `AllTheMonsCompletionData.cs` générées par `outils/completion_allthemons.py` sur une instance du modpack) : sur un monde
  Minecraft stocké, une par compte. Deux sections : **Quêtes** (`?section=` vide ; tout le livre de quêtes de FTB Quests,
  optionnelles et chapitres « WIP » compris, 4 656 quêtes ; sans les 60 notes « Tous droits réservés » d'All the Mods,
  invisibles hors du mode édition) et **Succès** (`?section=succes` ; les 1 735 succès affichés dans l'écran des progrès,
  cachés compris : Minecraft, mods, et ceux du script kubejs du modpack ; pas les recettes). **Chaque étape pèse autant**
  (choix de l'utilisateur : `CompletionProgress.ByStep`, le global est le total des étapes faites sur le total, pas la
  moyenne des sections ; idem pour le tri et les statistiques). Étapes rangées par chapitre (« Cobblemon — Evolution ») et
  par onglet ; quête ou succès caché pas encore fait : « Quête cachée » / « Succès caché ». **Titres seulement**, jamais
  les descriptions (licence du modpack), en français quand le modpack ou le mod les traduit, sinon en anglais. Tables
  relevées sur All the Mons 2.1.0 : une quête ou un succès ajouté par une mise à jour est ignoré jusqu'au prochain relevé.
  **Lisibilité** (essai sur All the Mons avant les autres complétions) : chaque chapitre (onglet) est une ligne repliée
  au départ, avec son avancement et sa barre ; un clic la déplie (`?ouverts=0,5`, rangs des chapitres de la section,
  vidé au changement de section) ; un chapitre sans étape à montrer avec le filtre disparaît. Étapes en **liste** ou en
  **grille** de cases (vertes si faites), réglage du compte qui regarde (« Préférences »), chez soi comme chez les autres.

### Statistiques

Détails : `docs/claude/statistiques.md`.

- `/statistiques` (menu du pseudo) et `/joueurs/{pseudo}/statistiques` (case « Statistiques » de « Visibilité », cochée
  pour tous les comptes à son arrivée : migration `StatisticsVisibility`). Onglets à gauche, en ligne au-dessus sur un
  écran étroit : **Générale**, **Défis**, **Multijoueurs**, **Mini-jeux** (`?onglet=defis`, `?onglet=multijoueurs`,
  `?onglet=mini-jeux`). Chaque onglet est
  calculé à son ouverture, sans cache (`Services/StatisticsService.cs`).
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
  illisible), puis de chaque section **sur les seules complétions qui l'ont** (pas de quêtes annexes en 1re génération) ;
  complétions à 100 %. Même comptage que la vue générale (`CompletionService.ListAsync`).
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

### Taille de la collection

Chaque compte a une limite (stockage interne + sauvegardes stockées + Pokémon de la GTS, œufs compris) : 1 000 au départ. Toute opération qui
la dépasserait est refusée **en entier** avec un message qui chiffre le manque : dépôt dans le stockage interne (dès le
glisser-déposer, puis à la validation), ajout ou mise à jour d'une sauvegarde stockée. Ce qui réduit la collection n'est
jamais bloqué. « Agrandir » achète des lots de 50 emplacements pour 10 000 ₽, payés par une sauvegarde choisie (journal de l'inventaire). Valeurs dans
`Services/CollectionCapacity.cs`. La jauge (`CollectionGauge`) a la même couleur dans tous les thèmes : verte sous 80 %,
jaune de 80 à 95 %, rouge au-delà.

## Organisation du code

| Fichier | Rôle |
|---|---|
| `MonsutaPotaru/Services/SaveSession.cs` | Sauvegarde stockée ouverte dans « Dépôt / Retrait » (sa version) + dépôts/retraits en attente (PKHeX, ou monde Minecraft) |
| `MonsutaPotaru/Services/Cobblemon/Nbt.cs` | Lecture et écriture des fichiers NBT de Minecraft (gzip, UTF-8 « modifié » de Java), à l'octet près |
| `MonsutaPotaru/Services/Cobblemon/CobblemonPokemon.cs` | Pokémon de Cobblemon : NBT gardé intact, lu pour l'affichage (identifiants de Showdown → numéros de PKHeX) |
| `MonsutaPotaru/Services/Cobblemon/CobblemonSave.cs` | Monde All the Mons (zip ou dossier choisi) : équipe et PC du joueur, level.dat (identité), stats (temps de jeu), succès et quêtes de l'équipe FTB (complétion), zip rendu (dossier `pokemon` seul), fichiers gardés, envoi du navigateur revérifié |
| `MonsutaPotaru/Services/Cobblemon/Snbt.cs` | Lecture du SNBT (NBT en texte) des fichiers de FTB Quests et FTB Teams |
| `MonsutaPotaru/Services/Cobblemon/AllTheMonsCompletion.cs` | Complétion All the Mons : quêtes faites (progression FTB de l'équipe) et succès obtenus, lus dans un monde stocké |
| `MonsutaPotaru/Services/Cobblemon/AllTheMonsCompletionData.cs` | Généré par `outils/completion_allthemons.py` : chapitres, quêtes, onglets et succès du modpack (identifiants et titres) |
| `outils/completion_allthemons.py` | Génère `AllTheMonsCompletionData.cs` d'après une instance All the Mons installée (quêtes de `config/ftbquests`, succès des jars des mods, de Minecraft et du script kubejs, exécuté par Node.js avec des fonctions simulées ; traductions fr_fr puis en_us) |
| `MonsutaPotaru/Components/Shared/WorldFolderPicker.razor` | Bouton « choisir le dossier du monde » (« Mes sauvegardes ») : reçoit du navigateur les seuls fichiers utiles, les fait revérifier |
| `MonsutaPotaru/Services/AdminService.cs` | Administration : rôles (donner, retirer, garde-fous), liste des comptes, code d'invitation (lecture, régénération), initialisation au démarrage (code, premier administrateur) |
| `MonsutaPotaru/Services/DebugService.cs` | Mode debug d'un administrateur : comptes actifs en mémoire (`DebugMode`, coupé à la déconnexion), argent ajouté (montants fixes, journal), parc agrandi ou réduit gratuitement |
| `MonsutaPotaru/Components/Pages/Admin.razor` | Page « Administration » : onglet « Général » (code d'invitation, mode debug, comptes et rôles), onglet « Échecs » (équilibrage, avec ou sans les brouillons) et onglet « Brouillons d'échecs » |
| `MonsutaPotaru/Services/PlayerService.cs` | Multijoueurs : recherche par pseudo, joueur consultable selon sa visibilité et le lien avec le visiteur, visibilité du profil |
| `MonsutaPotaru/Services/FriendService.cs` | Amis : code ami, demandes (par pseudo ou par code), acceptation, refus, annulation, retrait, listes, compteur du menu |
| `MonsutaPotaru/Components/Pages/Friends.razor` | « Multijoueurs » → « Amis » : onglets Amis (recherche, retrait) et Demandes (code ami, reçues, envoyées) |
| `MonsutaPotaru/Data/Friendship.cs` | Tables des amitiés (deux lignes par amitié) et des demandes d'ami |
| `MonsutaPotaru/Services/TradeService.cs` | Échanges entre amis et échange interne : sauvegardes compatibles (`TradeFamily`, Time Capsule), Pokémon proposés, évolution par échange, écriture des deux sauvegardes, statistiques |
| `MonsutaPotaru/Services/TradeSounds.cs` | Musiques de l'animation d'échange présentes sur le serveur (`images/sons/`, hors Git), regardées à chaque animation |
| `MonsutaPotaru/Services/TradeShow.cs` | Ce que montre l'animation d'échange à un joueur (`TradeShow`) : Pokémon envoyé, Pokémon reçu, évolutions (noms et images avant et après) |
| `MonsutaPotaru/Services/TradeHub.cs` | Échanges en direct (singleton, en mémoire) : demande, choix, validation, annulation, expiration, « Recommencer » |
| `MonsutaPotaru/Services/GtsService.cs` | GTS : dépôt (depuis la collection), recherche, échange, boîte de réception (annulation, expiration, sauvegarde supprimée, récupération) ; `GtsEvents` (pastille du menu) et `GtsExpiry` (offres expirées, toutes les heures) |
| `MonsutaPotaru/Data/GtsPokemon.cs` | Table des Pokémon de la GTS : offres en ligne et boîte de réception (`GtsStatus`) |
| `MonsutaPotaru/Components/Pages/Gts.razor` | « Multijoueurs » → « GTS » (`/gts`) : boîte de réception, mes offres, recherche, dépôt en deux étapes, échange (choix, confirmation) |
| `MonsutaPotaru/Components/Shared/CollectionPicker.razor` | Choix d'un Pokémon dans toute « Ma collection » (recherche, origine, tri, pastilles, colonnes au curseur ; grisés), par tranches : dépôt GTS, ajout d'un suivi de rubans |
| `showdown/` | Simulateur des combats : `package.json` (`@pkmn/sim`, version fixée), `combat.js` (pont : Pokémon par numéros, PP Plus, choix seulement ; ajoute à la requête les PP, PV maximum et types de chaque Pokémon de l'équipe) |
| `MonsutaPotaru/Components/Pages/Battles.razor` | « Multijoueurs » → « Combat » (`/combats`) : demandes, ami et sauvegardes, choix de l'équipe, combat en direct (deux écrans façon 4e génération, empilés, côte à côte ou hybride), fiche d'un Pokémon de l'équipe, « Recommencer » sur l'écran de fin |
| `MonsutaPotaru/Services/Battle/BattleSheet.cs` | Fiche d'un Pokémon de l'équipe pendant un combat, lue dans la requête : résumé, capacités, détail d'une capacité |
| `MonsutaPotaru/Services/Battle/BattleDexData.cs` | Généré : description française de chaque talent et de chaque capacité, catégorie, puissance et précision de la 3e génération |
| `outils/combats_textes.py` | Génère `BattleDexData.cs` (descriptions de PokéAPI, chiffres du simulateur installé) ; à relancer pour une nouvelle génération de combats |
| `MonsutaPotaru/Services/Battle/BattleHub.cs` | Combats en direct (singleton, en mémoire) : demande, équipes, simulateur, choix vérifiés, minuteur, abandon, fin, « Recommencer » |
| `MonsutaPotaru/Services/Battle/BattleService.cs` | Combats : sauvegardes compatibles entre amis, Pokémon proposés pour l'équipe, équipe vérifiée, statistiques |
| `MonsutaPotaru/Services/Battle/BattleSprites.cs` | Sprites d'un combat vus par un joueur : ceux de son jeu, de face et de dos, chromatiques, formes (Zarbi, Morphéo, Deoxys) |
| `MonsutaPotaru/Services/Battle/BattleRecorder.cs` | Résultat de chaque combat terminé écrit en base (statistiques) |
| `MonsutaPotaru/Data/BattleRecord.cs` | Table des combats terminés (vainqueur ou match nul) |
| `MonsutaPotaru/Components/Pages/Chess.razor` | « Mini-jeux » → « Échecs » (`/mini-jeux/echecs`, ouverte sans compte pour rejoindre une partie publique) : invitations, ami et temps par coup, partie publique (code, lien), « Rejoindre une partie », choix des équipes à l'aveugle (même équipe : la garder ou en changer), partie en direct (clics sur le plateau, pièce choisie et les pièces adverses faibles ou qui lui résistent, aperçu pendant le tour adverse, prises impossibles expliquées, tour bonus, pion au bout), fenêtres « Pièces » et « Table de type des pièces » (qui mange qui), bouton « Types » (étiquettes de type sur le plateau), cases « Désactiver les animations » et « Contraste élevé », « Abandonner » en bas de la colonne, « Recommencer » sur l'écran de fin |
| `MonsutaPotaru/Services/Chess/ChessGame.cs` | Règles des échecs Pokémon : coups permis, prises selon les types, tour bonus, échec et mat, roque, prise en passant, pion échangé avec un K.O., récit de chaque coup |
| `MonsutaPotaru/Services/Chess/ChessTypes.cs`, `ChessTeams.cs` | Table des types (efficacité, noms) ; équipes par défaut et noms des pièces |
| `MonsutaPotaru/Services/Chess/ChessDraftService.cs`, `ChessDex.cs`, `Data/ChessTeamDraft.cs` | Brouillons d'équipes d'échecs (administration) : cases, vérifications, équipes de l'équilibrage avec les brouillons, remarques, texte à copier ; catalogue des Pokémon et formes avec leurs types (PKHeX) |
| `MonsutaPotaru/Services/Chess/ChessBalance.cs` | Équilibrage des équipes d'échecs : marque de chaque case des tables de type (prise, multiplicateur, phrase), parts pondérées par le nombre de pièces, moyenne, solde, rois menacés, somme des types |
| `MonsutaPotaru/Services/Chess/ChessHub.cs` | Parties d'échecs en direct (singleton, en mémoire) : invitation, partie publique (code, invité sans compte), équipes (à l'aveugle, la même gardée ou changée), coups vérifiés, temps par coup, abandon, fin, « Recommencer » (couleurs inversées) |
| `MonsutaPotaru/Services/Chess/ChessRecorder.cs` | Résultat de chaque partie terminée écrit en base ; `ChessService` : statistiques |
| `MonsutaPotaru/Components/Pages/HideSeek.razor` | « Mini-jeux » → « Cache-cache » (`/mini-jeux/cache-cache`, ouverte sans compte pour rejoindre une partie par son code) : invitations reçues, salle d'attente (code, lien, amis invités, réglages de l'hôte, Pokémon disponibles), parc de chaque tour (`parc.js` sans noms), cible, temps, clics, blocage, scores, écran de fin et « Recommencer » |
| `MonsutaPotaru/Services/HideSeek/HideSeekDraw.cs` | Réglages du cache-cache ; tirage des tours (Pokémon uniques par espèce et forme, paysage et humeur respectés, cibles du choix de l'hôte, parc complété ou non par des aléatoires) |
| `MonsutaPotaru/Services/HideSeek/HideSeekHub.cs` | Parties de cache-cache en direct (singleton, en mémoire) : salle d'attente (8 joueurs, invitations, code), tours (préparation, recherche, cible montrée), clics vérifiés, blocage, départs, fin, « Recommencer » |
| `MonsutaPotaru/Services/HideSeek/HideSeekRecorder.cs` | Résultats des parties terminées écrits en base ; `HideSeekService` : Pokémon des collections à tirer, statistiques |
| `MonsutaPotaru/Data/ChessRecord.cs` | Table des parties d'échecs terminées (équipes, fin, vainqueur ou nulle) |
| `MonsutaPotaru/wwwroot/js/echecs.js` | Plateau des échecs avec Phaser : cases, bordure et lettres dessinées en pixel art, sprites Donjon Mystère, marques (coups, prises, pièces faibles ou qui résistent : teintes et boucliers en pixel art, ou cadres vert / rouge en contraste élevé (`setContrast`), croix rouge des prises impossibles en contraste élevé, dernier coup, échec), animations des coups (dont la marche des K.O. vers leur place), Pokémon figés au repos sauf la pièce sélectionnée (`setIdle`), étiquettes de type des pièces du plateau (`setTypes`) |
| `MonsutaPotaru/Services/Battle/ShowdownBattle.cs` | Un combat dans le simulateur : processus Node.js, envoi des choix, réception du protocole |
| `MonsutaPotaru/Services/Battle/BattleTeam.cs` | Pokémon d'une sauvegarde → Pokémon du simulateur (format par génération, forme de Deoxys) |
| `MonsutaPotaru/Services/Battle/BattleProtocol.cs` | Lecture du protocole de Showdown : lignes, parties secrètes de chaque joueur, requêtes |
| `MonsutaPotaru/Services/Battle/BattleView.cs` | Combat vu par un joueur : terrain, PV, statuts, météo, étapes à animer, messages en français |
| `MonsutaPotaru/Services/Battle/BattleNames.cs` | Noms anglais de Showdown → noms français de PKHeX (espèces, capacités, objets, talents, types) |
| `MonsutaPotaru/Components/Pages/Trades.razor` | « Multijoueurs » → « Échange » (`/echanges`) : demandes, choix de l'ami et des sauvegardes, échange en direct, « Recommencer » (bouton et proposition de l'ami sur l'écran de fin) |
| `MonsutaPotaru/Components/Pages/InternalTrade.razor` | « Échange interne » (`/echange-interne`) : deux sauvegardes du compte, Pokémon envoyé, Pokémon reçu, confirmation, « Retour » à chaque étape |
| `MonsutaPotaru/Components/Shared/TradePokemon.razor` | Pokémon choisi dans un échange (image, nom, place) |
| `MonsutaPotaru/Components/Shared/TradeSprite.razor` | Image d'un Pokémon proposé dans un échange ; un œuf dessiné, sans l'image de son espèce |
| `MonsutaPotaru/Components/Shared/TradeAnimation.razor` | Animation d'échange (échanges entre amis, échange interne, GTS) : la scène et les textes de chaque moment ; données dans `Services/TradeShow.cs` |
| `MonsutaPotaru/Components/Shared/PokemonPickerSearch.razor` | Recherche et pastilles de « Ma collection » au-dessus des Pokémon à choisir (échanges, équipe de combat) |
| `MonsutaPotaru/Components/Pages/Statistics.razor` | Statistiques du joueur (menu du pseudo, ou profil d'un joueur) : onglets Générale (argent), Défis (living dex, rubans, complétion), Multijoueurs (échanges, combats), Mini-jeux (général, échecs, cache-cache) |
| `MonsutaPotaru/Components/Shared/ChessTeamList.razor` | Les six Pokémon d'une équipe d'échecs (image, nom, type, pièce ; chromatiques pour les noirs d'une partie à même équipe) : choix des équipes, fenêtre « Pièces », équipe favorite des statistiques |
| `MonsutaPotaru/Components/Shared/ChessMarkCell.razor` | Case d'une table de type des échecs (×2, ✓, ✗, phrase au survol ; multiplicateur et « sans effet » en plus pour l'administration) : fenêtre « Table de type des pièces », onglet « Échecs » de l'administration |
| `MonsutaPotaru/Components/Shared/ChessBalanceTables.razor` | Onglet « Échecs » de l'administration : brouillons comptés (case « Avec les brouillons », écarts), synthèse, rois menacés, solde, types, puis les deux grandes tables de chaque équipe contre les lignes de toutes les équipes |
| `MonsutaPotaru/Components/Shared/ChessTeamDrafts.razor` | Onglet « Brouillons d'échecs » de l'administration : liste des brouillons, éditeur (cases, recherche d'un Pokémon, type, note, compté), remarques, « Copier pour Claude » |
| `MonsutaPotaru/Components/Shared/AdminStoredSaves.razor` | Onglet « Sauvegardes » de l'administration : recherche d'une sauvegarde stockée (dresseur, ID, pseudo) et libération |
| `MonsutaPotaru/Services/MiniGames.cs` | Statistiques des mini-jeux : une partie vue par un joueur, parties gagnées, perdues, nulles, joueurs différents (sans les invités), le plus joué ; `MiniGameService` pour l'onglet Mini-jeux |
| `MonsutaPotaru/Components/Shared/LivingDexStatsBlock.razor` | Statistiques d'un groupe de living dex (normaux ou chromatiques) : moyennes en barres, living dex complétés |
| `MonsutaPotaru/Components/Shared/RibbonStatsBlock.razor` | Statistiques des rubans des Pokémon suivis : rubans gagnés, par Pokémon, complétion moyenne, Pokémon complets |
| `MonsutaPotaru/Components/Shared/CompletionStatsBlock.razor` | Statistiques des complétions : moyenne générale et par section en barres, complétions à 100 % |
| `MonsutaPotaru/Services/StatisticsService.cs` | Statistiques : Pokédollars cumulés, possédés et dépensés, moyennes des living dex, rubans des Pokémon suivis, moyennes des complétions |
| `MonsutaPotaru/Data/TradeRecord.cs` | Table des échanges réussis (statistiques, succès) |
| `MonsutaPotaru/Components/Pages/PlayerSearch.razor` | « Multijoueurs » → « Rechercher un joueur » (`/joueurs`) |
| `MonsutaPotaru/Components/Pages/PlayerProfilePage.razor` | Profil d'un joueur (`/joueurs/{pseudo}`) : ses pages publiques en onglets |
| `MonsutaPotaru/Components/Shared/PlayerHeader.razor`, `PlayerHidden.razor` | En-tête des pages d'un joueur (pseudo, onglets, « lecture seule ») ; réponse d'un profil privé ou introuvable |
| `MonsutaPotaru/Components/Account/Pages/Manage/Visibility.razor` | « Mon compte » → « Visibilité » : profil public ou privé, pages publiques |
| `MonsutaPotaru/Services/SiteThemes.cs` | Thèmes du site (clé, nom, description) et thème par défaut |
| `MonsutaPotaru/Components/Account/Pages/Manage/Themes.razor` | « Mon compte » → « Thèmes » : choix du thème, miniatures en CSS |
| `MonsutaPotaru/Components/Account/Pages/Manage/Preferences.razor` | « Mon compte » → « Préférences » : tris par défaut de l'inventaire (un par onglet), de « Ma collection », des living dex, des complétions et des rubans ; disposition et mode agrandi des écrans d'un combat ; affichage des étapes d'une complétion ; Pokémon des échecs au repos |
| `MonsutaPotaru/Services/SortPreferences.cs` | Tris de l'inventaire, de la collection, des living dex, des complétions et des rubans (noms dans l'adresse, lecture : `SiteSorts`), tris par défaut du compte, disposition et mode agrandi des écrans d'un combat, affichage des étapes d'une complétion, Pokémon des échecs au repos en JSON (`SortPreferences`), et leur service (`PreferencesService`) |
| `MonsutaPotaru/wwwroot/themes/pokedex.css` | Thème Pokédex, sous `[data-theme="pokedex"]` : menu, barre du haut, contenu de toutes les pages |
| `MonsutaPotaru/wwwroot/themes/ardoise.css` | Thème Ardoise : son cadre (classes `ardoise-…`, menu replié, téléphone) et le contenu des pages sous `[data-theme="ardoise"]` |
| `MonsutaPotaru/Components/Shared/PageHeader.razor` | En-tête de chaque page : titre, nombre, aide en infobulle, actions, icône (bandeau dans le thème Ardoise) |
| `MonsutaPotaru/Components/Shared/Block.razor` | Partie titrée d'une page, avec son aide en infobulle et ses actions (panneau blanc dans le thème Ardoise) ; repliable (`Collapsible`, `Collapsed`) |
| `MonsutaPotaru/Components/Shared/HelpTip.razor` | Infobulle d'aide : icône « ? », bulle ouverte d'un clic (élément `details`, refermé par `wwwroot/js/app.js`) |
| `MonsutaPotaru/Components/Layout/ArdoiseLayout.razor` | Cadre du thème Ardoise (choisi par `MainLayout`) : menu repliable (le compte en bas, `ArdoiseLayoutTests`), barre du haut (fil d'Ariane, Pokédollars, menu du compte) |
| `MonsutaPotaru/Components/Layout/SiteMenuBase.cs` | Commun aux menus (`NavMenu`, `ArdoiseLayout`) : adresse de la page, solde, demandes reçues en direct, rubriques ouvertes (`SiteMenusTests`) |
| `MonsutaPotaru/Components/Layout/WalletLink.razor` | Porte-monnaie de la barre du haut (tous les thèmes), tenu à jour en direct |
| `MonsutaPotaru/Components/Layout/Breadcrumbs.cs` | Fil d'Ariane du thème Ardoise, déduit de l'adresse de la page (`BreadcrumbsTests`) |
| `MonsutaPotaru/Data/SiteSetting.cs` | Table des réglages du site (code d'invitation) et rôles des comptes (`SiteRoles`) |
| `MonsutaPotaru/Services/AccountService.cs` | Comptes : règles du pseudo, inscription, connexion par l'adresse (blocage après 5 échecs), choix du pseudo des anciens comptes, changement d'adresse ; réglages d'Identity, messages d'Identity en français |
| `MonsutaPotaru/Services/AccountLimiter.cs` | Limites d'envois par adresse IP : connexion (10 par minute), inscription (10 par heure), codes des parties d'échecs publiques (10 par minute) |
| `MonsutaPotaru/Components/Account/Pages/` | Pages du compte : connexion, inscription, « Choisis ton pseudo », « Mon compte » (`Manage/` : profil, adresse, mot de passe, données personnelles) |
| `MonsutaPotaru/Components/Account/Shared/PseudoGuard.razor` | Renvoie un compte sans pseudo sur « Choisis ton pseudo » (autour du contenu de `MainLayout`) |
| `MonsutaPotaru/Services/BankService.cs` | Accès base, validation transactionnelle, copies de sécurité |
| `MonsutaPotaru/Services/CollectionFolders.cs` | Mode compact de « Ma collection » : dossiers par espèce (clé, nombre, place dans le tri) et cases de la grille quand des dossiers sont ouverts |
| `MonsutaPotaru/Services/PokemonFingerprint.cs` | Empreinte d'un Pokémon et recherche de ses doublons dans le compte (vieille copie d'une sauvegarde) |
| `MonsutaPotaru/Services/PokemonInfo.cs` | Noms français (dont « Rouge / Bleu », « Or / Argent », « Diamant / Perle », « Or HeartGold / Argent SoulSilver » pour les groupes de jeux : une sauvegarde de ces jeux ne dit pas lequel des deux ; migrations `GameNames` et `GameGroupNames` pour les noms déjà enregistrés), sprites, légalité |
| `MonsutaPotaru/Components/Pages/Bank.razor` | Page « Dépôt / Retrait » (`/transfert?sauvegarde=<id>`, rubrique « Mes Pokémon ») : choix d'une sauvegarde stockée, boîtes, glisser-déposer, sélection multiple, modifications en attente (colonne de droite), fiche au double clic, « Télécharger » après validation |
| `MonsutaPotaru/Components/Pages/Park.razor` | Page « Parc » : carte où vivent de 20 à 80 Pokémon, liste déroulante des parcs, « Agrandir le parc » et « Acheter un parc » (confirmation, prix et solde), fenêtre de choix (« Seulement ceux du parc », « Tout retirer », Pokémon d'un autre parc), « Vider le parc », fiche au clic |
| `MonsutaPotaru/SecurityHeaders.cs` | En-têtes de sécurité de toutes les réponses : nosniff, Referrer-Policy, CSP stricte (plus aucun script écrit dans la page) |
| `MonsutaPotaru/wwwroot/js/app.js` | Scripts du site (chargés dans le `<head>`) : images de remplacement (`data-remplacement`), téléchargement, dossier d'un monde Minecraft (tri des fichiers envoyés), largeur d'écran, glisser-déposer, menu sur téléphone, cadre du thème Ardoise (repli du menu, rubriques, menu du compte) |
| `MonsutaPotaru/wwwroot/js/parc.js` | Parc avec Phaser : carte Tiled, brouillard hors de la zone « Départ », vue qu'on fait glisser ; animation et comportement des Pokémon (énergie, intentions, famille, nuit, curiosité, nage des types Eau et survol des types Vol, sommets de la montagne) ; pénombre des grottes ; `simulate` et `view` pour les essais ; repris par le cache-cache (`names: false`, `fill: true`, `focus`) |
| `MonsutaPotaru/wwwroot/js/parc-modele.js` | Modèle du parc sans affichage (ni Phaser ni navigateur), importé par `parc.js` : cases libres, eau et lave libres, sommets, chemins autour des obstacles (`Ground`), tirage à graine du cache-cache, caractère tiré de la nature, humeur abaissée par le malus, nuit |
| `MonsutaPotaru/wwwroot/lib/phaser/` | Phaser 3.90.0 (`phaser.esm.min.js`, module ES) et sa licence MIT |
| `MonsutaPotaru/wwwroot/parc/plage-1-1.json` … `plage-1-4.json` | Cartes de la plage, une par taille, même format |
| `MonsutaPotaru/wwwroot/parc/volcan-1-1.json` … `volcan-1-4.json` | Cartes du volcan, une par taille, même format (plus le calque « Bulles » et les tuiles animées) |
| `MonsutaPotaru/wwwroot/parc/desert-1-1.json` … `desert-1-4.json` | Cartes du désert, une par taille, même format (cascade et touffes d'herbe animées) |
| `MonsutaPotaru/wwwroot/parc/ocean-1-1.json` … `ocean-1-4.json` | Cartes de l'océan, une par taille, même format (rochers animés) |
| `MonsutaPotaru/wwwroot/parc/donjon-1-1.json` … `donjon-1-4.json` | Cartes du donjon, une par taille, même format (plus la couleur de fond, le calque d'objets « Lumières », les torches et les pics animés) |
| `MonsutaPotaru/wwwroot/parc/montagne-1-1.json` … `montagne-1-4.json` | Cartes de la montagne, une par taille, même format (plus les calques « Sommets » et « Survol », lus par `parc.js` pour les volants) |
| `MonsutaPotaru/wwwroot/parc/grotte-1-1.json` … `grotte-1-4.json` | Cartes de la grotte, une par taille, même format (plus la couleur de fond, le calque d'objets « Lumières » et les torches animées) |
| `MonsutaPotaru/wwwroot/parc/parc-1-1.json` … `parc-1-4.json` | Cartes de la forêt, une par taille (export de Tiled par `outils/carte-parc.py` : numéros de tuiles, calques, zones « Départ » et « Parc », types de cases) |
| `MonsutaPotaru/Services/ParkHabitats.cs` | Types de cases du parc : feuille « Habitat » (ce que chaque type de Pokémon aime ou non), types de chaque carte et leur nombre dans la zone « Parc » (lus au démarrage), humeur d'un Pokémon (`MoodOf`), façon de se déplacer (`MovementOf` : nage, vol ; à la montagne, tout type Vol vole) |
| `MonsutaPotaru/Services/ParkService.cs` | Parcs d'un joueur (la Forêt créée à la première visite, achat d'un autre paysage, agrandissements) et leurs Pokémon : liste, choix (20 à 80, avec des sprites Donjon Mystère, un parc par Pokémon), retrait, vidage, famille d'évolution ; malus « attaqué » (`RecordAttackAsync`, `ParkMalus`) |
| `MonsutaPotaru/Services/ParkLandscapes.cs` | Paysages des parcs (Forêt, Plage, Volcan, Désert, Océan, Grotte, Montagne, Donjon) : nom, carte, pictogramme, textes de la page, et qui ne peut pas y vivre (`Refusal` : l'océan, seulement les nageurs ; `ChooserNote` : la remarque de la fenêtre de choix, à l'océan et à la montagne) |
| `MonsutaPotaru/Data/Park.cs` | Table des parcs (un par paysage et par compte, avec ses agrandissements) et énumération `ParkLandscape` |
| `MonsutaPotaru/Data/ParkMember.cs` | Table des Pokémon au parc (leur parc, leur malus « attaqué » ; supprimée avec le Pokémon ou le parc) |
| `MonsutaPotaru/Components/Pages/LivingDexes.razor` | Page « Living dex » (rubrique « Défis ») : cartes des living dex du compte (progression dans le mode choisi, filtre Tous / Normaux / Chromatiques), création (normal ou chromatique, jeu, générations repliables, puis sauvegarde) |
| `MonsutaPotaru/Components/Shared/LivingDexProgress.razor` | Barre de progression d'un living dex, pourcentage au centre |
| `MonsutaPotaru/Components/Shared/GamePicker.razor` | Choix du jeu à la création d'un living dex ou d'une complétion : jaquettes groupées par génération, repliées au départ (le jeu choisi reste visible), jeux déjà pris grisés |
| `MonsutaPotaru/Components/Shared/LivingDexCover.razor` | Image d'un living dex : jaquette du jeu (avec le Charme Chroma pour un chromatique), ou Master Ball / Charme Chroma pour les globaux |
| `MonsutaPotaru/Components/Pages/LivingDexPage.razor` | Page d'un living dex : grille des sprites du jeu (silhouettes des manquants), progression, fiche au clic |
| `MonsutaPotaru/Services/LivingDexService.cs` | Living dex : jeux (`LivingDexGames` : jaquette, sprites, Pokémon de chaque mode, modes cachés), comptage dans la sauvegarde, création, suppression |
| `MonsutaPotaru/Data/LivingDex.cs` | Table des living dex (un normal et un chromatique par jeu et par compte, supprimé avec sa sauvegarde ; le global n'a pas de sauvegarde) |
| `MonsutaPotaru/Components/Pages/CompletionList.razor` | Page « Complétion (100 %) » (rubrique « Défis ») : cartes des complétions du compte (progression globale et par section), tri par génération ou par complétion, création (jeu, générations repliables, puis sauvegarde) |
| `MonsutaPotaru/Components/Pages/CompletionPage.razor` | Page d'une complétion : progression globale, une carte par section, étapes de la section choisie par lieu (faites, à faire, ratées), Pokédex en sprites, filtre, suppression |
| `MonsutaPotaru/Services/Completion/CompletionService.cs` | Complétions : liste, sauvegardes proposées, création, lecture dans la sauvegarde, suppression |
| `MonsutaPotaru/Services/Completion/Completion.cs` | Sections, étapes et progression (moyenne des sections), jeux pris en charge, lecture des conditions des tables dans une sauvegarde (1re à 9e génération ; rubans des Pokémon de la sauvegarde), textes des étapes (équipes, objets, CT) |
| `MonsutaPotaru/Services/Completion/Gen1Completion.cs` à `Gen9Completion.cs` | Étapes de chaque génération (table du jeu, Pokédex, noms des objets) |
| `MonsutaPotaru/Services/Completion/CompletionRibbons.cs` | Rubans de la complétion de 3e et 4e génération (concours, Tour de Combat, Effort), lus sur les Pokémon de la sauvegarde |
| `MonsutaPotaru/Services/Completion/CompletionPokeathlon.cs` | PokéAthlon de la complétion d'HG / SS : parcours, trophées et objets du musée, Cartes Mémo (conditions « PA:… »), lus dans le bloc PokéAthlon de la sauvegarde |
| `MonsutaPotaru/Services/Completion/Gen1CompletionData.cs` à `Gen4CompletionData.cs` | Tables générées des étapes de chaque jeu (lieu, condition, dresseur, objet, Pokémon) : ne pas modifier à la main |
| `MonsutaPotaru/Data/Completion.cs` | Table des complétions (une par jeu et par compte, supprimée avec sa sauvegarde) |
| `outils/completion_gen1.py`, `outils/completion_gen1_extract.py` | Génèrent `Gen1CompletionData.cs` d'après les désassemblages pokered et pokeyellow (lieux en français, ordre de l'aventure, étapes choisies à la main dans le script) |
| `outils/completion_gen2.py`, `outils/completion_gen2_extract.py` | Génèrent `Gen2CompletionData.cs` d'après pokegold et pokecrystal (même principe ; histoire, rencontres et quêtes d'après les check-lists de l'utilisateur) |
| `outils/completion_gen3.py`, `outils/completion_gen3_extract.py`, `completion_gen3_lieux.json`, `completion_gen3_ordre.json` | Génèrent `Gen3CompletionData.cs` d'après pokeruby, pokeemerald et pokefirered (constantes C, cartes JSON, scripts) ; noms français des lieux (PKHeX) et ordre des lieux des check-lists de l'utilisateur |
| `outils/completion_gen5.py`, `outils/completion_gen5_extract.py`, `outils/completion_gen5_rom.py`, `completion_gen5_ordre.json` | Génèrent `Gen5CompletionData.cs` d'après pokebw2 (Noire 2 / Blanche 2), les ROM de Pokémon Version Noire et Blanche 2 de l'utilisateur (Noire / Blanche : système de fichiers, archives NARC, textes chiffrés, scripts ; Blanche 2 : noms français des médailles et des parures) et les listes de drapeaux de FlagsEditorEX ; ordre des lieux des check-lists |
| `outils/completion_gen6.py`, `outils/completion_gen6_rom.py`, `completion_gen6_ordre.json` | Génèrent `Gen6CompletionData.cs` d'après les listes de drapeaux de FlagsEditorEX (objets au sol, cachés, cadeaux, drapeaux et variables de l'histoire), les ROM de X et de Rubis Oméga de l'utilisateur (dresseurs : RomFS, archives GARC, zones, scripts compilés, textes chiffrés) et les check-lists de l'utilisateur (CT / CS, Méga-Gemmes, distributions, ordre des lieux) |
| `outils/completion_gen8.py` | Génère `Gen8CompletionData.cs` (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) d'après les listes de drapeaux de FlagsEditorEX (objets au sol, cachés, Taupiqueur d'Alola, rencontres, drapeaux de l'histoire), les statues des souterrains de PKHeX et les check-lists de l'utilisateur (histoire et ordre des lieux, CT / DT, légendaires, cadeaux, échanges) |
| `outils/completion_gen9.py` | Génère `Gen9CompletionData.cs` (Écarlate / Violet, DLC compris) d'après la liste de drapeaux de FlagsEditorEX (objets au sol, dresseurs et leur zone, cadeaux, recettes des CT, drapeaux et variables de l'histoire, badges) et la check-list de l'utilisateur (Pokédex, CT, légendaires) ; ordre des lieux et classes des dresseurs écrits à la main |
| `outils/completion_gen7.py`, `outils/completion_gen7_rom.py`, `completion_gen7_ordre.json` | Génèrent `Gen7CompletionData.cs` (Soleil à Ultra-Lune, Let's Go) d'après les listes de drapeaux de FlagsEditorEX (objets au sol, cachés, cadeaux de Let's Go, rencontres, drapeaux de l'histoire), les lieux des cellules Zygarde de PKHeX, les ROM de Soleil, Lune et Ultra-Soleil de l'utilisateur (dresseurs des routes et combats lancés par un script : zones, aires, blocs d'événements, scripts AMX, textes chiffrés) et les check-lists de l'utilisateur (CT, cristaux Z, légendaires, Scanner des Îles, Experts) ; ordre des lieux écrit à la main |
| `outils/completion_gen4.py`, `outils/completion_gen4_extract.py`, `completion_gen4_lieux.json`, `completion_gen4_ordre.json` | Génèrent `Gen4CompletionData.cs` d'après pokeplatinum et pokeheartgold (constantes, cartes JSON, scripts) et pokediamond (fichiers binaires du jeu : événements des cartes, scripts compilés) ; noms français des lieux (PKHeX) et ordre des lieux des check-lists de l'utilisateur |
| `MonsutaPotaru/Services/Cobblemon/AllTheMonsLivingDex.cs` | Living dex All the Mons : cases du global adaptées au modpack (Méga de Légendes Z-A, formes et espèces du modpack), exemplaires d'un monde stocké |
| `MonsutaPotaru/wwwroot/minecraft/` | Jaquette du living dex All the Mons (logo du modpack) et images des espèces et formes propres au modpack (`pokemon/`, rendus de `outils/rendu-cobblemon.py`), versionnées |
| `MonsutaPotaru/Services/GlobalLivingDex.cs` | Living dex global : cases des modes National, Complet et Ultime, attribution des exemplaires du stockage interne |
| `MonsutaPotaru/Components/Pages/RibbonList.razor` | Page « Rubans » (rubrique « Défis ») : cartes des Pokémon suivis (rubans obtenus, où il est), recherche, tri, ajout d'un Pokémon de la collection (`CollectionPicker`) |
| `MonsutaPotaru/Components/Pages/RibbonPage.razor` | Page d'un suivi : rubans par famille (obtenus en couleur, manquants en gris, façon de les obtenir), détail d'un souvenir en fenêtre, filtre, fiche du Pokémon, arrêt du suivi |
| `MonsutaPotaru/Services/Ribbons.cs` | Les 42 rubans affichés (nom, famille, façon de les obtenir, image), la complétion sur 88 (rubans des souvenirs un par un), et leur lecture dans chaque format de PKHeX |
| `MonsutaPotaru/Services/RibbonService.cs` | Suivi des rubans : ajout, Pokémon retrouvé par son empreinte et mis à jour, Pokémon qui ne peuvent pas être ajoutés (grisés), tri et recherche de la vue générale |
| `MonsutaPotaru/Data/RibbonTracker.cs` | Table des suivis de rubans (empreinte du Pokémon et son dernier état connu ; un par Pokémon et par compte) |
| `MonsutaPotaru/Components/Pages/Collection.razor` | Toute la collection sur une page (chargée au fil du défilement), filtres en pastilles (`Shared/CollectionFilterChips.razor`), filtre par origine, tri par arrivée (les plus récents d'abord, par défaut), par nom d'espèce ou par numéro de Pokédex (croissants), inversable, gardé dans l'adresse (`?tri=nom&ordre=desc`), sinon celui du compte (« Tris par défaut ») ; les œufs toujours à la fin (leur espèce reste cachée), à égalité les plus récents d'abord ; le tri par nom ignore les accents (colonne `SortName`, remplie au démarrage pour les Pokémon plus anciens) ; 5 / 10 / 15 / 20 colonnes par défaut selon la largeur de la fenêtre en pixels physiques (téléphone, jusqu'à 1920, jusqu'à 2560, au-delà ; mise à l'échelle de Windows comprise), recalculées au redimensionnement, modifiables au curseur ; mode compact (un dossier par espèce, `?compact=1`, avec en plus le tri par quantité) |
| `MonsutaPotaru/Components/Pages/Saves.razor` | Gestion des sauvegardes stockées (ajout, mise à jour, suppression) |
| `MonsutaPotaru/Components/Pages/Sync3ds.razor` | « Synchronisation 3DS » : consoles reliées (code de liaison, attente de la console, retrait) |
| `MonsutaPotaru/Services/SyncService.cs` | Synchronisation 3DS : codes de liaison, jetons, envoi d'une sauvegarde (ajout, mise à jour ou « déjà à jour »), emplacements sur la console, liste, comparaison et téléchargement pour « Récupérer » |
| `MonsutaPotaru/Api/SyncEndpoints.cs` | API du homebrew PokeBank Sync (`/api/sync/...`) et limite d'essais de codes |
| `MonsutaPotaru/Services/StoredSaveService.cs` | Stockage, mise à jour et suppression des sauvegardes stockées |
| `MonsutaPotaru/Services/SaveIdentity.cs` | Empreinte d'une sauvegarde (unicité sur le serveur) |
| `MonsutaPotaru/Services/SaveVersion.cs` | Rouge Feu ou Vert Feuille : jeu d'une sauvegarde deviné d'après le jeu d'origine des Pokémon du dresseur |
| `MonsutaPotaru/Services/InventoryService.cs` | Inventaire : Pokédollars et PCo des sauvegardes stockées (totaux, détail), paiement d'un achat par une sauvegarde (`PayAsync`), crédit du mode debug, objets des sauvegardes, transfert direct entre deux sauvegardes, achat d'emplacements, journal |
| `MonsutaPotaru/Services/SaveMoney.cs` | Argent et PCo d'une sauvegarde (bloc de chaque jeu) recopiés dans les colonnes de `StoredSave` |
| `MonsutaPotaru/Services/SaveBag.cs` | Objets du sac et du PC d'une sauvegarde (objets, Pokéballs, médicaments, baies, CT/DT par capacité ; jamais les objets rares, Lettres ni CS) : lecture, retrait, dépôt (PKHeX, pour le transfert entre sauvegardes), conversion des numéros d'objets des jeux de 1re à 3e génération |
| `MonsutaPotaru/Services/CollectionCapacity.cs` | Taille maximale de la collection : règles, occupation, messages |
| `MonsutaPotaru/Components/Pages/Inventory.razor` | Page « Banque d'objets » (`/inventaire`, rubrique « Inventaire » ; « Inventaire » sur la page d'un autre joueur) (totaux des Pokédollars et des PCo avec leur détail par sauvegarde, objets en onglets avec recherche, tri par onglet, liste/grille (colonnes de la grille au curseur) et choix de la source — toutes les sauvegardes ou une seule —, journal et détail d'un objet en panneau latéral, crédit du mode debug) |
| `MonsutaPotaru/Components/Pages/InventoryTransfer.razor` | Page « Transfert d'inventaire » (`/inventaire/transfert`) : deux sauvegardes côte à côte, objets glissés de l'une à l'autre (compteurs, flèches, objets grisés, interrupteur qui les cache), récapitulatif, « Valider » / « Annuler » |
| `MonsutaPotaru/wwwroot/js/echange.js` | Déroulé de l'animation d'échange (envoi, voyage, arrivée, évolutions ; textes tapés lettre à lettre) et ses musiques (fondus, fanfare attendue) ; son coupé retenu (`localStorage`) |
| `MonsutaPotaru/wwwroot/js/transfert-objets.js` | Glisser-déposer de cette page (événements pointeur : souris, appui long au doigt ; image qui suit, défilement près des bords) |
| `MonsutaPotaru/Components/Shared/StoredSaveCombobox.razor` | Liste déroulante des sauvegardes stockées où l'on écrit pour filtrer (sans majuscules ni accents ; flèches, Entrée, Échap) : « Dépôt / Retrait » |
| `MonsutaPotaru/Components/Shared/SavePaymentPicker.razor` | Choix de la sauvegarde qui paie (emplacements, parcs, agrandissements, crédit du mode debug) : recherche, tri par argent ou par nom, sauvegardes trop pauvres grisées |
| `MonsutaPotaru/Components/Shared/ItemSprite.razor` | Image d'un objet ; celle de l'objet inconnu quand le site n'en a pas |
| `MonsutaPotaru/Services/PokemonCriteria.cs` | Filtres de « Ma collection » : valeurs choisies, requête en base, lecture et écriture dans l'adresse |
| `MonsutaPotaru/Services/PokemonFilterTraits.cs` | Caractéristiques des filtres d'un Pokémon lu dans une sauvegarde, recherche et filtres en mémoire (`PokemonSearch`) pour les Pokémon à choisir |
| `MonsutaPotaru/Services/PokemonTraits.cs` | Caractéristiques d'un Pokémon enregistrées pour ces filtres (types récents, nature, talent, IV, forme, Méga) |
| `MonsutaPotaru/Services/PokemonSprites.cs` | Choix de l'image d'un Pokémon : forme (noms de PKHeX → noms de PokéAPI), Méga-Évolution selon l'objet tenu, femelle, chromatique |
| `MonsutaPotaru/wwwroot/images/` | Hors du dépôt Git (voir « Lancer en local ») ; images servies par le site : `pokemon/<numéro d'espèce>.png`, `pokemon/<numéro>-<forme>.png` (`19-alola.png`, `6-mega-x.png`, `6-gmax.png`), `pokemon/femelle/`, `pokemon/chromatique/` (mêmes sous-dossiers), `objets/<numéro d'objet>.png`, `objets/ct-<type>.png` pour les CT/DT, un `inconnu.png` dans chaque dossier |
| `MonsutaPotaru/wwwroot/images/sons/` | Musiques (bande originale de HeartGold / SoulSilver ; hors Git, envoyées par `deploy/sons-serveur.cmd`) : animation d'échange (`echange.mp3`, `evolution.mp3`, `felicitations.mp3`) ; combats, rangées mais pas encore jouées (`combat-rival.mp3`, `combat-champion.mp3`, `combat-meneur-de-zone.mp3`, `combat-champion-arene-kanto.mp3`, `combat-champion-arene-johto.mp3`) |
| `MonsutaPotaru/wwwroot/images/parc/tuiles/` | Planches du pack Cute Fantasy utilisées par la carte du parc (hors Git : copiées par `outils/carte-parc.py`, envoyées par `deploy/fond-parc.cmd`) |
| `outils/generer-parc.py` | Génère les cartes du parc 1 (`Parc_1-1.tmx` à `Parc_1-4.tmx`, pour Tiled) : herbe, chemins et eau à bordures automatiques, forêt, arbres, bancs, rochers, fleurs et collisions, avec des aperçus en PNG (Python avec Pillow) |
| `outils/generer-plage.py` | Génère les cartes de la plage (`Plage_1-1.tmx` à `Plage_1-4.tmx`) : côte, îlots, ponton, palmiers, récif, environ 65 % de mer (la moitié à la taille 1) |
| `outils/generer-volcan.py` | Génère les cartes du volcan (`Volcan_1-1.tmx` à `Volcan_1-4.tmx`) : cascades de lave animées, coulées, mares, pont, bulles, champ de rochers autour, 15 à 25 % de lave |
| `outils/generer-desert.py` | Génère les cartes du désert (`Desert_1-1.tmx` à `Desert_1-4.tmx`) : dunes, plateau et escaliers, lac, cascade animée, oasis, prairies, acacias, cactus, champ de cactus et de rochers autour, ~70 % de sable |
| `outils/generer-ocean.py` | Génère les cartes de l'océan (`Ocean_1-1.tmx` à `Ocean_1-4.tmx`) : pleine mer, trois îlots de sable (aucun dans la vue de départ), rochers animés, récif autour |
| `outils/generer-donjon.py` | Génère les cartes du donjon abandonné (`Donjon_1-1.tmx` à `Donjon_1-4.tmx`) : salles et couloirs par taille, murs, bassins d'égout et ponts, piliers, tombes, objets, torches, candélabres et leurs lumières |
| `outils/generer-montagne.py` | Génère les cartes de la montagne (`Montagne_1-1.tmx` à `Montagne_1-4.tmx`) : vallée, rivière et pont, massifs à flancs de pierre sur deux étages, sapins, rochers, nids, calques « Sommets » et « Survol » |
| `outils/generer-grotte.py` | Génère les cartes de la grotte (`Grotte_1-1.tmx` à `Grotte_1-4.tmx`) : caverne, piliers de roche, lacs souterrains, cristaux, stalagmites, torches et leurs lumières |
| `outils/parc_carte.py` | Moteur commun des générateurs (forêt, plage, volcan, désert, océan, grotte, montagne, donjon) : jeux de tuiles, calques, formes, bordures automatiques, objets, poches enfermées, écriture des `.tmx` (couleur de fond, calque « Lumières ») et aperçus |
| `outils/rendu-cobblemon.py` | Rendu des modèles 3D du modpack All the Mons (Piglich, Creepyon, Stari Patrickyu, coupes de Couafarel et motifs de Prismillon de Cobblemon) en PNG pour le living dex All the Mons, depuis une instance installée (Python seul) |
| `outils/carte-parc.py` | Prépare une carte de Tiled pour le parc : vérifications, types de cases (`habitats`), carte dans `wwwroot/parc/`, planches dans `images/parc/tuiles/` (Python seul ; un `.tmx` est exporté par Tiled en ligne de commande) |
| `deploy/fond-parc.cmd` (`fond-parc.ps1`) | Envoie les planches du parc dans les images du serveur, par SSH |
| `deploy/sons-serveur.cmd` (`sons-serveur.ps1`) | Envoie les musiques (`images/sons/*.mp3` : animation d'échange, combats) dans les images du serveur, par SSH |
| `MonsutaPotaru.Tests/AllTheMonsLivingDexTests.cs` | Living dex All the Mons : cases de chaque mode (Méga de Légendes Z-A, formes et espèces du modpack, ce que Cobblemon n'a pas), images versionnées, formes de Cobblemon lues comme celles de PKHeX, création sur un monde seulement, comptage de l'équipe et du PC |
| `MonsutaPotaru.Tests/AllTheMonsCompletionTests.cs` | Complétion All the Mons : tables du modpack, lecteur SNBT, succès et quêtes gardés (équipe ou groupe FTB), étapes lues dans le vrai monde, poids par étape, service ; pages dans `CompletionPagesTests` |
| `MonsutaPotaru.Tests/ParkMapTests.cs` | Carte du parc : ce que `parc.js` lit, zone « Départ » dans la carte, chaque case libre accessible |
| `MonsutaPotaru.Tests/js/parc-modele.test.mjs` | Tests Node de `parc-modele.js` sur les vraies cartes (cases libres, eau et lave libres, écume, sommets, chemins de chaque façon de se déplacer, endroits au hasard), tirage à graine, caractère, humeur, nuit |
| `MonsutaPotaru.Tests/ParcJsTests.cs` | Lance les tests Node du parc (`node --test`) et écrit leur couverture en LCOV (`TestResults/parc-js.lcov`, lue par SonarCloud) |
| `MonsutaPotaru.Tests/ParkHabitatsTests.cs` | Types de cases : feuille « Habitat » recopiée, un type par case de chaque carte, d'après ses tuiles ; humeur (seuils, double type, cartes actuelles), choix du portrait |
| `MonsutaPotaru.Tests/PageTestContext.cs` | Base des tests de pages (bUnit) : vrais services sur une base temporaire, compte connecté, JavaScript simulé, aides (sauvegarde stockée, Pokémon au stockage interne, argent, amis, administrateur, page rendue pour un autre compte) |
| `MonsutaPotaru.Tests/PageTestExtensions.cs` | Aides des tests de pages : bouton par son texte, clic, texte affiché, attente d'un texte |
| `MonsutaPotaru.Tests/*PageTests.cs`, `AccountPagesTests.cs`, `LivingDexPagesTests.cs`, `RibbonPagesTests.cs`, `CompletionPagesTests.cs`, `ArdoiseLayoutTests.cs`, `SiteMenusTests.cs`, `HelpTipTests.cs` | Pages et composants rendus par bUnit : cadre Ardoise, menus en rubriques, infobulles d'aide, Banque d'objets, Transfert d'inventaire, Dépôt / Retrait, Parc, Combat, Échange, Ma collection (filtres), Living dex, Rubans, Complétion, Amis, Mes sauvegardes, 3DS, Administration, joueurs |
| `MonsutaPotaru.Tests/SiteTests.cs` | Site entier (`SiteFactory`, WebApplicationFactory) : inscription, connexion, pages du compte, rendu serveur de chaque page, thèmes, API de la 3DS, environnement de production |
| `outils/stryker-js.cmd`, `outils/stryker-js/` (`package.json`, `stryker.config.mjs`) | Test de mutation de `parc-modele.js` par StrykerJS (rapport dans `StrykerOutput/js/`) |
| `docs/qualite-tests.md`, `outils/qualite-tests.cmd` (`qualite-tests.ps1`) | Suivi de la qualité des tests : score CRAP des méthodes (`crap` : suite avec la couverture, puis ReportGenerator), file d'attente et résultats du test de mutation (`mutants <mutation-report.json>` d'une passe de Stryker) |
| `MonsutaPotaru/wwwroot/images/donjon/` | Sprites animés de SpriteCollab (Idle, Walk, Sleep, Charge, Attack, Hurt) dans les dossiers de SpriteCollab (`0025/`, `0025/0000/0001/` chromatique...) : planches `<Animation>-Anim.png` et `AnimData.xml` réduit à ces animations ; portraits Normal, Happy, Sad dans `portraits/<même dossier>/` ; `credits.txt` (auteurs) |
| `outils/recuperer-images.cmd` | Copie les images du serveur dans `wwwroot/images` par SSH (après un clonage) |
| `deploy/images-serveur.cmd` (`images-serveur.ps1`) | Remplit ou met à jour les images du serveur (`~/monsuta-potaru-images`) et redémarre le site |
| `outils/images.py` | Rassemble ces images (PokéAPI ; pour les objets, puis pokesprite et PKHeX par numéro d'objet ; rubans : PKHeX) ; à relancer pour en ajouter |
| `MonsutaPotaru/Data/BankPokemon.cs` | Table des Pokémon (octets bruts + métadonnées ; `StoredSaveId` si lecture seule) |
| `MonsutaPotaru/Data/StoredSave.cs` | Table des sauvegardes stockées (argent et PCo en colonnes) |
| `MonsutaPotaru/Data/SyncDevice.cs` | Tables des consoles 3DS reliées (empreinte du jeton), des emplacements des sauvegardes sur chaque console et des codes de liaison |
| `MonsutaPotaru/Data/Wallet.cs` | Table du journal des opérations de l'inventaire (paiements, crédits, transferts ; anciens retraits et dépôts) |

Ajouter une migration après modification du modèle :

```bash
dotnet tool restore
dotnet ef migrations add NomDeLaMigration --project MonsutaPotaru
```

## Mise en ligne sur un serveur

Sur un VPS Ubuntu / Debian, avec Docker : l'application tourne derrière **Caddy**, qui reçoit les visiteurs et gère
seul le certificat HTTPS (Let's Encrypt). Il faut un nom de domaine dont l'enregistrement DNS (type A) pointe vers
l'IP du VPS.

| Fichier | Rôle |
|---|---|
| `Dockerfile` | Image de l'application |
| `docker-compose.yml` | Application + Caddy, volume de données `monsuta-potaru_monsuta-potaru-data` |
| `Caddyfile` | Réglages de Caddy (le domaine vient de `.env`) : compression des réponses, journal des accès (`docker compose logs caddy`, 3 × 10 Mo au plus par conteneur) ; Caddy redémarre au déploiement s'il a changé |
| `.env.example` | Modèle des réglages : `DOMAIN`, `INVITE_CODE` (code de départ) et `ADMIN_PSEUDO` (premier administrateur) ; le vrai `.env` est créé sur le serveur |
| `deploy/publier.cmd` (`publier.ps1`) | Depuis Windows : envoie le code sur le VPS et le met à jour |
| `deploy/installer-serveur.sh` | Sur le VPS, une seule fois : pare-feu, sécurisation de SSH, Docker, `.env`, sauvegarde nocturne, démarrage |
| `deploy/securiser-serveur.sh` | Sur le VPS (lancé par `installer-serveur.sh`, relançable) : fail2ban pour SSH (5 échecs en 10 min : banni 1 h, plus à chaque récidive, une semaine au plus), SSH réservé à l'utilisateur courant (3 essais, 1 min pour s'identifier, sans X11), clé de GitHub bridée (`restrict`). Adresse bannie par erreur : `sudo fail2ban-client set sshd unbanip <IP>`, depuis une autre connexion (partage de connexion du téléphone) ou la console KVM d'OVH |
| `deploy/sauvegarder.sh` | Sauvegarde du volume de données (lancée chaque nuit par cron, gardée 14 jours) |
| `deploy/renommer-serveur.cmd` (`.ps1`, `.sh`) | Une seule fois : passage du serveur de « PokeBank » à « Monsuta Potaru » (voir plus bas) |
| `.github/workflows/ci.yml` | GitHub Actions, CI : tests à chaque push, et analyse SonarCloud (voir « CI/CD ») |
| `.github/workflows/cd.yml` | GitHub Actions, CD : déploiement par un bouton, après lecture du résultat de la CI (voir « CI/CD ») |

**Première installation**

1. Depuis Windows, dans le dossier du projet : `deploy\publier.cmd ubuntu@IP_DU_VPS`
2. Sur le VPS (`ssh ubuntu@IP_DU_VPS`) : `bash ~/monsuta-potaru/deploy/installer-serveur.sh`
   (demande le nom de domaine et le pseudo de ton compte, futur administrateur ; génère le code d'invitation de départ et
   l'affiche à la fin). Inscris-toi ensuite avec ce pseudo : le compte devient administrateur.
3. Depuis Windows : `deploy\images-serveur.cmd ubuntu@IP_DU_VPS` (images, voir plus bas), puis
   `deploy\fond-parc.cmd ubuntu@IP_DU_VPS` (planches du parc, copiées en local depuis le pack), puis
   `deploy\sons-serveur.cmd ubuntu@IP_DU_VPS` (musiques de l'animation d'échange).

**Mises à jour** : par GitHub (« CI/CD » ci-dessous), ou `deploy\publier.cmd ubuntu@IP_DU_VPS` depuis Windows. Les
migrations de la base s'appliquent au démarrage ; les données restent dans le volume Docker.

**Serveur installé avant les rôles** (une seule fois) : ajouter `ADMIN_PSEUDO=<ton pseudo>` au `.env` du serveur
(`~/monsuta-potaru/.env`) avant le déploiement. Si ton compte n'a pas encore choisi son pseudo, il devient administrateur
quand il le choisit.

**Changement de nom du serveur** (une seule fois, pour un serveur installé sous le nom « PokeBank ») : Docker préfixe ses
volumes du nom du projet, le nouveau nom repartirait donc d'une base vide. Après avoir poussé le code renommé :

1. `deploy\renommer-serveur.cmd ubuntu@IP_DU_VPS` : sauvegarde (comme chaque nuit), arrêt de l'ancien site, **copie**
   des volumes `pokebank_*` vers `monsuta-potaru_*` (base, copies de sécurité, clés de connexion, certificats HTTPS ;
   nombre de fichiers vérifié), `~/pokebank-images` déplacé en `~/monsuta-potaru-images`, `.env` copié dans
   `~/monsuta-potaru`, sauvegarde nocturne repointée. Relancé, il ne refait rien. Le site est arrêté à partir d'ici.
2. « Run workflow » : envoie le code dans `~/monsuta-potaru` et redémarre le site (sa sauvegarde du début est sautée
   cette fois-là : le dossier n'a encore que le `.env`).

`~/pokebank` et les volumes `pokebank_*` restent pour revenir en arrière ; le script affiche à la fin les commandes de
retour et de ménage (à faire une fois le site vérifié). Les anciennes archives `pokebank-*.tgz` de `~/sauvegardes`
partent au bout de 14 jours, comme les nouvelles.

**CI/CD** (GitHub Actions, deux workflows séparés : `.github/workflows/ci.yml` et `cd.yml`, l'un se lance sans l'autre) :

- **CI, tests** à chaque push (ou « Run workflow » du workflow « CI » pour les relancer), sur une machine Ubuntu propre (un fichier oublié dans un commit s'y voit) : .NET 10, simulateur de combat (`npm ci --ignore-scripts --prefix showdown`), images
  copiées depuis `~/monsuta-potaru-images` du VPS par SSH (exigées par les tests d'images), puis `dotnet test`. Résultat dans
  l'onglet « Actions » du dépôt et à côté de chaque commit. Attention : Linux distingue majuscules et minuscules dans les
  noms de fichiers, Windows non.
- **Qualité du code** : dans le même job, [SonarCloud](https://sonarcloud.io) (organisation `ghalhyus`, projet
  `Monsuta-Potaru`, clé `ghalhyus_monsuta-potaru`) analyse le code pendant la compilation des tests (`dotnet-sonarscanner` : début avant les tests,
  envoi après), avec la **couverture** des tests (coverlet, format OpenCover ; celle de `parc-modele.js` en LCOV, écrite
  par `ParcJsTests`). Exclus : `Data/Migrations` (généré), `wwwroot/lib` (Bootstrap) et `wwwroot/images` (copiées du
  VPS) ; pas de couverture comptée pour `outils`, `deploy` et les scripts de `wwwroot/js` sans tests (liste
  `SCRIPTS_SANS_TESTS` de `ci.yml`). **Pour information seulement** : un échec de l'analyse (jeton absent, SonarCloud injoignable, Quality Gate
  non passée) est signalé en avertissement, la CI reste verte si les tests passent, et le déploiement n'en dépend pas.
  Dans SonarCloud, l'**analyse automatique** doit rester désactivée (Administration → Analysis Method) : sinon l'envoi
  de la CI est refusé.
- **CD, déploiement** : onglet « Actions » → « CD » → « Run workflow » sur `main`. Il **ne relance pas les tests** : il lit
  le résultat de la CI déjà passée sur ce commit (API de GitHub, quelques secondes) et refuse de déployer si elle a
  échoué, n'a pas fini ou n'a jamais tourné, avec le motif en rouge ; la case **« Forcer »** du bouton déploie quand
  même (avertissement orange). Puis :
  sauvegarde des données (`sauvegarder.sh`, quelques secondes de coupure), envoi de la même archive que `publier.ps1`,
  **images manquantes** (`outils/images.py --sortie ~/monsuta-potaru-images`, comme `images-serveur` : les présentes sont gardées ;
  un échec ne bloque pas, avertissement orange et journal complet dans `~/monsuta-potaru-images.log` sur le VPS),
  `docker compose up -d --build`, nettoyage (anciennes images, cache de construction de plus de 3 jours : `docker builder prune`,
  comme `publier.ps1` ; sans lui, il atteignait 20 Go), et vérification que le site répond, script de Blazor compris (`_framework/blazor.web.js` ; une minute au plus, sinon échec). Le dépôt est
  public, ses journaux d'Actions aussi : ils n'affichent ni secret ni journal du site (à lire par SSH). Jamais deux déploiements à la fois. La première installation se fait toujours avec `publier.cmd`.

Mise en place (une fois), avec une clé SSH réservée à GitHub (révocable sans toucher à la tienne), dans PowerShell :

1. Créer la clé, sans phrase de passe (Entrée deux fois) :
   `ssh-keygen -t ed25519 -C github-actions-monsuta-potaru -f "$HOME\.ssh\monsuta-potaru-github"`
2. L'autoriser sur le VPS :
   `Get-Content "$HOME\.ssh\monsuta-potaru-github.pub" | ssh ubuntu@IP_DU_VPS "cat >> ~/.ssh/authorized_keys"`, puis
   la brider (ni terminal ni redirection ; `scp` et commandes marchent) :
   `ssh ubuntu@IP_DU_VPS bash ~/monsuta-potaru/deploy/securiser-serveur.sh`
3. Lire l'empreinte du VPS que ton PC connaît déjà (lignes sans `#`) : `ssh-keygen -F IP_DU_VPS`
4. Sur GitHub, « Settings » → « Secrets and variables » → « Actions » → « New repository secret » :
   `VPS_HOST` (IP du VPS), `VPS_USER` (`ubuntu`, `debian`...), `VPS_SSH_KEY` (tout le contenu de
   `$HOME\.ssh\monsuta-potaru-github`, la clé **privée**, lignes `-----BEGIN/END` comprises), `VPS_KNOWN_HOSTS` (les lignes
   de l'étape 3).
5. Pour SonarCloud : `SONAR_TOKEN` (jeton créé dans SonarCloud, « My Account » → « Security »).

Pour retirer l'accès de GitHub : effacer la ligne `github-actions-monsuta-potaru` de `~/.ssh/authorized_keys` sur le VPS
(`github-actions-pokebank` pour la clé créée avant le changement de nom : elle reste valable, rien à refaire).

**Images** : ni dans le dépôt ni dans la publication. Elles sont stockées sur le VPS dans `~/monsuta-potaru-images` (hors de la
sauvegarde nocturne : elles se retéléchargent), monté en lecture seule à la place de `wwwroot/images` (`docker-compose.yml`)
et servi depuis le disque (`Program.cs` : `MapStaticAssets` ne connaît que les fichiers présents à la compilation).
`deploy\images-serveur.cmd ubuntu@IP_DU_VPS` lance `outils/images.py --sortie ~/monsuta-potaru-images` sur le VPS (téléchargement
depuis les projets d'origine, ~10 minutes la première fois, les images présentes sont gardées), puis redémarre le site,
qui lit la liste des images au démarrage. À relancer pour mettre les images à jour. Les développeurs les copient depuis le
VPS avec `outils\recuperer-images.cmd` (voir « Lancer en local »). Exceptions, qui ne se téléchargent nulle part : les
planches du parc (pack acheté, `outils/carte-parc.py`, voir « Parc »), que `deploy\fond-parc.cmd ubuntu@IP_DU_VPS` envoie
depuis le PC, et les musiques de l'animation d'échange (`images/sons/`), envoyées par `deploy\sons-serveur.cmd
ubuntu@IP_DU_VPS` (jouées aussitôt, sans redémarrage).

**Sauvegardes** : la sauvegarde de l'hébergeur ne couvre souvent que 24 h, or la base est le seul endroit où sont les
Pokémon déposés. `deploy/sauvegarder.sh` archive chaque nuit le volume dans `~/sauvegardes` sur le VPS ; en garder aussi
une copie ailleurs, par exemple : `scp -r ubuntu@IP_DU_VPS:~/sauvegardes C:\Sauvegardes\Monsuta Potaru`.
Pour restaurer une archive : `docker compose stop monsuta-potaru`, puis
`docker run --rm -v monsuta-potaru_monsuta-potaru-data:/data -v ~/sauvegardes:/backup alpine sh -c "rm -rf /data/* && tar xzf /backup/ARCHIVE.tgz -C /data"`,
puis `docker compose start monsuta-potaru`.

Réglages avancés (variables d'environnement, jamais de secret dans `appsettings.json`) : `Bank__InviteCode`,
`ConnectionStrings__DefaultConnection`, `Bank__BackupPath`, `Bank__KeysPath` (clés de connexion ; par défaut dans
`Data/keys`, donc dans le volume).

## Points de vigilance

- Licence : PKHeX est sous GPL-3.0 ; si tu publies ce code, il doit l'être sous GPL aussi (voir « Crédits »).
- Les images des Pokémon et des objets sont servies par le site (`wwwroot/images`, stockées sur le serveur, voir « Images » de
  la mise en ligne) : le navigateur ne charge plus rien depuis GitHub. Les formes, femelles et Méga-Évolutions sont décrites plus haut (« Images des Pokémon »). Pour
  les objets, PokéAPI les nomme d'après le nom anglais, qui ne correspond pas toujours (pokesprite et PKHeX complètent, par numéro).
  Depuis le 17/10/2026, PokéAPI a aussi les objets d'Épée/Bouclier et suivants (bonbons de Let's Go, ingrédients...) : il
  ne reste sans image (~330) que des objets rares, Cristaux Z en double, objets de Légendes Arceus et accessoires de
  pique-nique, qui affichent l'objet inconnu en attendant qu'on dépose leur image sous leur numéro d'objet.
- Usage privé uniquement.
- Sur Noir 2 / Blanc 2, PKHeX accepte les Pokémon de génération 5 ou antérieure ; un Pokémon de génération 6+
  déposé depuis un autre jeu restera dans le stockage interne.

## Crédits

Monsuta Potaru s'appuie sur le travail d'autres projets :

| Projet | Utilisé pour | Licence |
|---|---|---|
| [Pokémon Showdown](https://github.com/smogon/pokemon-showdown) (Guangcong Luo et contributeurs), paquet [`@pkmn/sim`](https://github.com/pkmn/ps) | Simulateur des combats (`showdown/combat.js`) : règles, capacités, talents, objets de chaque génération ; catégorie, puissance et précision des capacités de la 3e génération (lues par `outils/combats_textes.py`, reprises dans `BattleDexData.cs`) | MIT |
| [PKHeX](https://github.com/kwsch/PKHeX) (Kaphotics et contributeurs), paquet `PKHeX.Core` | Lecture et écriture des sauvegardes, Pokémon, sacs, noms français (dont les noms des lieux de 3e et 4e génération repris dans `outils/completion_gen3_lieux.json` et `completion_gen4_lieux.json`, ceux de la 5e à la 9e génération, des objets et des espèces lus par `outils/completion_gen5.py` à `completion_gen9.py`, noms des épreuves du Super Training, lieux des cellules Zygarde de son éditeur `SAV_ZygardeCell.cs` lus par `completion_gen7.py`, statues des Grands Souterrains de DÉ/PS, `UgItemUtil.cs` et `text_ug_item_fr.txt`, lues par `completion_gen8.py`), légalité, bloc PokéAthlon d'HG / SS (`Pokeathlon4` : médailles, records, compteurs, seuils des trophées de l'Amitié, lus par `CompletionPokeathlon.cs`) ; images d'objets « Big Items » et « Artwork Items » (`outils/images.py`) ; images des rubans (`PKHeX.Drawing.Misc/Resources/img/ribbons`, `wwwroot/images/rubans`, par `outils/images.py rubans`) | GPL-3.0 ; images © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| [PokéAPI sprites](https://github.com/PokeAPI/sprites) | Images des Pokémon (normales et chromatiques, formes, femelles, Méga-Évolutions, Gigamax), de la plupart des objets et des CT (`wwwroot/images`) ; sprites de Rouge / Bleu, Jaune, Or, Argent, Cristal, Rubis / Saphir, Émeraude, Rouge Feu / Vert Feuille, Diamant / Perle, Platine, HeartGold / SoulSilver et Noire / Blanche des living dex, formes comprises (`versions/generation-i` à `generation-v`, `wwwroot/images/livingdex`) ; sprites de dos et chromatiques de Rubis / Saphir, Émeraude et Rouge Feu / Vert Feuille des combats (`back/`, `shiny/`) | CC0 1.0 pour le dépôt ; images © The Pokémon Company |
| [PokéAPI](https://github.com/PokeAPI/pokeapi) (données) | Liste des formes de chaque espèce et des espèces dont la femelle est différente (tables `pokemon`, `pokemon_forms`, `pokemon_species`, lues par `outils/images.py` ; `has_gender_differences` reprise dans `GlobalLivingDex.GenderDifferences`) ; ordre des Pokédex régionaux des living dex (`pokemon_dex_numbers`, Pokédex « original-johto », « hoenn », « original-sinnoh », « extended-sinnoh », « updated-johto », « original-unova », « updated-unova », « kalos-central », « kalos-coastal », « kalos-mountain », « updated-hoenn », « original-alola », « updated-alola », « letsgo-kanto », « galar », « isle-of-armor », « crown-tundra », « hisui », « paldea », « kitakami » et « blueberry », repris dans `LivingDexGames`) ; descriptions françaises des talents et des capacités de la fiche Pokémon des combats (`ability_flavor_text`, `move_flavor_text`, lues par `outils/combats_textes.py`, reprises dans `BattleDexData.cs`) | BSD-3-Clause ; textes des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| [PokéSprite](https://github.com/msikma/pokesprite) (msikma) | Images d'objets absentes de PokéAPI, retrouvées par numéro d'objet (`data/item-map.json`) | MIT ; images © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| [SpriteCollab](https://github.com/PMDCollab/SpriteCollab) (PMD Collab, [sprites.pmdcollab.org](https://sprites.pmdcollab.org)) | Sprites animés façon Donjon Mystère du « Parc » et des pièces des « Échecs », animations Idle, Walk, Sleep, Charge, Attack et Hurt, et portraits Normal, Happy et Sad (humeur dans la fiche d'un Pokémon du parc) (`wwwroot/images/donjon`, `donjon/portraits`, par `outils/images.py donjon`) ; auteurs de chaque sprite et portrait dans `wwwroot/images/donjon/credits.txt` | CC BY-NC 4.0 (usage non commercial, auteurs à citer) |
| [Cute Fantasy RPG](https://kenmi-art.itch.io/cute-fantasy-rpg) (Kenmi), version premium, et ses extensions | Tuiles des cartes du « Parc » (herbe, chemins, eau, arbres, décors ; plage et palmiers de l'extension Desert, et tout le désert (sable, falaises, eau, cascade, herbe, cactus, rochers, acacias, plantes) ; îlots et rochers animés de l'océan ; sol, parois, eau, cristaux, stalagmites et torches de la grotte ; herbes, hauteurs à flancs de pierre, rivière, pont de bois, sapins et nids de la montagne ; murs, dallage, bassins d'égout, piliers, pics, objets, or, coffres et petit pont de l'extension Dungeons ; roche, lave, cascades, pont, rochers et plantes de l'extension Volcano ; `wwwroot/images/parc/tuiles`, hors Git, copiées par `outils/carte-parc.py`) | Licence du pack (acheté) : usage dans tout projet, même commercial, modifications permises ; redistribution ou revente interdite, même modifié (ni le pack ni ses planches dans le dépôt) |
| Bande originale de *Pokémon HeartGold / SoulSilver* (GAME FREAK, 2009 ; Shota Kageyama, Junichi Masuda), pistes « Trade », « Evolution » et « Congratulations! Your Pokémon Evolved! », et « Battle! » (Rival, Champion, Frontier Brain, Gym Leader Kanto et Johto), fournies par l'utilisateur | Musiques de l'animation d'échange (`wwwroot/images/sons/` : `echange.mp3`, `evolution.mp3`, `felicitations.mp3`) ; musiques des combats rangées pour plus tard (`combat-*.mp3`) ; hors Git, jamais redistribuées avec le code | © Nintendo / GAME FREAK ; non libre |
| [Phaser](https://phaser.io) 3.90.0 (Richard Davey, Phaser Studio) | Moteur de jeu 2D du « Parc » (carte en tuiles, caméra, dessin) et du plateau des « Échecs » (`wwwroot/lib/phaser`) | MIT |
| [Tiled](https://www.mapeditor.org) (Thorbjørn Lindeijer) | Éditeur de la carte du « Parc » (format lu par Phaser ; outil seulement, rien de Tiled dans le site) | GPL-2.0 (l'éditeur ; les cartes faites avec appartiennent à leur auteur) |
| [Cobblemon](https://gitlab.com/cable-mc/cobblemon) (Cable MC et contributeurs), dans le modpack [All the Mons](https://www.curseforge.com/minecraft/modpacks/all-the-mons) | Format des fichiers de l'équipe et du PC (noms des champs NBT, lus dans le mod 1.8.4) pour `Services/Cobblemon/` ; formes, traits et noms des formes de chaque espèce (`data/cobblemon/species`), repris dans `CobblemonPokemon` et `AllTheMonsLivingDex` ; modèles et textures des coupes de Couafarel et des motifs de Prismillon propres à Cobblemon, rendus en images par `outils/rendu-cobblemon.py` (`wwwroot/minecraft/pokemon/`) | MPL-2.0 (le mod) ; modèles : CC BY-NC 3.0 (fichiers `license` des modèles) |
| [All the Mons](https://www.curseforge.com/minecraft/modpacks/all-the-mons) (modpack 2.1.0, mod `allthemons` de LobsterJonn), [Complete Cobblemon Collection](https://www.curseforge.com/minecraft/mc-mods/complete-cobblemon-collection) (Xcavalier), [Cobblemon: Mega Showdown](https://www.curseforge.com/minecraft/mc-mods/cobblemon-mega-showdown) et zamega (Yajat Kaul, Navas) | Logo du modpack, jaquette du living dex All the Mons (`wwwroot/minecraft/all-the-mons.png`, fourni par l'utilisateur) ; espèces et formes du modpack (Piglich, Creepyon, Stari Patrickyu ; espèces rendues disponibles ; Méga) relevées dans les mods pour `AllTheMonsLivingDex` ; modèles et textures de Piglich, Creepyon (texture du Creeper de Minecraft) et Patrickyu rendus en images (`wwwroot/minecraft/pokemon/`) | All Rights Reserved (`allthemons`, Complete Cobblemon Collection), Mega Showdown License v2.1 ; Minecraft © Mojang ; usage de fan, non commercial |
| Livre de quêtes d'All the Mons ([All the Mods Team](https://www.curseforge.com/minecraft/modpacks/all-the-mons), FTB Quests) et succès (advancements) de Minecraft et des mods du modpack | Identifiants et **titres seulement** (jamais les descriptions) des quêtes et des succès, relevés par `outils/completion_allthemons.py` dans `AllTheMonsCompletionData.cs` pour la complétion All the Mons | Quêtes : All Rights Reserved (All the Mods Team) ; succès : licences de chaque mod, Minecraft © Mojang ; usage de fan, non commercial |
| [Bootstrap](https://getbootstrap.com) | Mise en page et composants de l'interface (`wwwroot/lib/bootstrap`) | MIT |
| [Bootstrap Icons](https://icons.getbootstrap.com) | Icônes des menus (dessins SVG dans `wwwroot/app.css`, « Icônes des menus », dont dice-5-fill pour « Mini-jeux » et search pour « Cache-cache » ; sauf la Poké Ball de « Mes Pokémon » et le pion des « Échecs », dessins du site) et des boutons du « Parc » (`ICONS` dans `wwwroot/js/parc.js` : dash-lg, plus-lg, fullscreen, fullscreen-exit) | MIT |
| [ASP.NET Core, Blazor, Identity, Entity Framework Core](https://dotnet.microsoft.com) (Microsoft) | Site, comptes, accès à la base | MIT |
| [SQLite](https://sqlite.org) | Base de données | Domaine public |
| [xUnit](https://xunit.net), [coverlet](https://github.com/coverlet-coverage/coverlet) | Tests, couverture des tests (envoyée à SonarCloud) | Apache-2.0, MIT |
| [bUnit](https://bunit.dev) (Egil Hansen et contributeurs), avec [AngleSharp](https://anglesharp.github.io) | Tests des pages et composants Blazor (`PageTestContext`) ; AngleSharp lit aussi les pages HTML dans `SiteTests` | MIT, MIT |
| [Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) (Stryker Mutator), [ReportGenerator](https://github.com/danielpalme/ReportGenerator) (Daniel Palme) | Qualité des tests, lancés à la main (outils locaux de `dotnet-tools.json`, voir `docs/claude/ci-cd.md`) : test de mutation (le code est modifié, les tests doivent le remarquer) ; rapport de couverture et score CRAP de chaque méthode (complexité et couverture croisées) | Apache-2.0, Apache-2.0 |
| [StrykerJS](https://stryker-mutator.io/docs/stryker-js/introduction/) et son lanceur [tap-runner](https://stryker-mutator.io/docs/stryker-js/tap-runner/) (Stryker Mutator) | Test de mutation du JavaScript testé par Node (`parc-modele.js`), lancé à la main par `outils\stryker-js.cmd` (paquets npm de `outils/stryker-js`, hors du site et de l'image Docker) | Apache-2.0 |
| [Microsoft.AspNetCore.Mvc.Testing](https://learn.microsoft.com/aspnet/core/test/integration-tests) (Microsoft) | Site entier démarré dans les tests (`SiteFactory`, WebApplicationFactory) | MIT |
| [SonarScanner for .NET](https://github.com/SonarSource/sonar-scanner-msbuild) (SonarSource), [SonarCloud](https://sonarcloud.io) | Revue de la qualité du code dans la CI (`.github/workflows/ci.yml`), service en ligne gratuit pour les projets publics | LGPL-3.0 (scanner) |
| [Caddy](https://caddyserver.com), [Docker](https://www.docker.com) | Mise en ligne (HTTPS, conteneurs) | Apache-2.0 |
| [GitHub Actions](https://github.com/features/actions) : [actions/checkout](https://github.com/actions/checkout), [actions/setup-dotnet](https://github.com/actions/setup-dotnet) | Tests et déploiement (`.github/workflows/ci.yml`, `cd.yml`) | MIT |
| [pokered](https://github.com/pret/pokered) et [pokeyellow](https://github.com/pret/pokeyellow) (pret) | Désassemblages de Rouge / Bleu et de Jaune : numéros des drapeaux d'événements, objets du décor, objets cachés, équipes des dresseurs, échanges et adresses de la sauvegarde, lus par `outils/completion_gen1.py` pour les tables de la complétion (`Services/Completion/Gen1CompletionData.cs`) ; les dépôts ne sont pas copiés dans le projet | Aucune licence déclarée ; données des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| [pokegold](https://github.com/pret/pokegold) et [pokecrystal](https://github.com/pret/pokecrystal) (pret) | Désassemblages d'Or / Argent et de Cristal : drapeaux d'événements, objets, objets cachés, cadeaux, équipes des dresseurs, échanges et octets de la WRAM (scènes, Zarbi), lus par `outils/completion_gen2.py` pour `Services/Completion/Gen2CompletionData.cs` ; les dépôts ne sont pas copiés dans le projet | Aucune licence déclarée ; données des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| [pokeruby](https://github.com/pret/pokeruby), [pokeemerald](https://github.com/pret/pokeemerald) et [pokefirered](https://github.com/pret/pokefirered) (pret) | Désassemblages de Rubis / Saphir, d'Émeraude et de Rouge Feu / Vert Feuille : drapeaux, objets au sol et cachés, cadeaux, dresseurs et leurs équipes, sections des cartes, lus par `outils/completion_gen3.py` pour `Services/Completion/Gen3CompletionData.cs` ; les dépôts ne sont pas copiés dans le projet | Aucune licence déclarée ; données des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| [pokediamond](https://github.com/pret/pokediamond), [pokeplatinum](https://github.com/pret/pokeplatinum) et [pokeheartgold](https://github.com/pret/pokeheartgold) (pret) | Désassemblages de Diamant / Perle (fichiers binaires du jeu qu'il contient : événements des cartes, scripts compilés, table des objets cachés), de Platine et d'HeartGold / SoulSilver : drapeaux, objets au sol et cachés, cadeaux, dresseurs et leurs équipes, lieux des cartes, capacités des CT, lus par `outils/completion_gen4.py` pour `Services/Completion/Gen4CompletionData.cs` ; les dépôts ne sont pas copiés dans le projet | Aucune licence déclarée ; données des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| Check-lists de complétion d'Or / Argent, de Cristal, de Rubis / Saphir, d'Émeraude, de Rouge Feu / Vert Feuille, de Diamant / Perle, de Platine, d'HeartGold / SoulSilver, de Noire / Blanche, de Noire 2 / Blanche 2, de X / Y, de Rubis Oméga / Saphir Alpha, de Soleil / Lune, d'Ultra-Soleil / Ultra-Lune, de Let's Go, d'Épée / Bouclier, de Diamant Étincelant / Perle Scintillante, de Légendes Arceus et d'Écarlate / Violet (fichiers de l'utilisateur, d'après [Pokébip](https://www.pokebip.com), Eternia et Bulbapedia) | Choix des étapes de l'histoire, des rencontres uniques et des quêtes annexes de la 2e à la 9e génération, ordre des lieux de la 3e à la 8e, CT / CS et Méga-Gemmes de la 6e, CT, cristaux Z, Scanner des Îles et Experts de la 7e, CT, DT et lieux des Zarbi de la 8e, Pokédex, CT et lieux des légendaires de la 9e (`outils/completion_gen2.py` à `completion_gen9.py`, `completion_gen3_ordre.json` à `completion_gen7_ordre.json`) | Consultées, textes réécrits |
| [pokebw2](https://github.com/fuddlesworth/pokebw2) (fuddlesworth et contributeurs) | Désassemblage en cours de Noire 2 / Blanche 2 : zones, événements des cartes, scripts, dresseurs et leurs équipes, constantes (objets, espèces, lieux), macros des scripts (servent aussi à lire ceux de Noire / Blanche), lus par `outils/completion_gen5.py` pour `Services/Completion/Gen5CompletionData.cs` ; le dépôt n'est pas copié dans le projet | GPL-3.0 ; données des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| [FlagsEditorEXPlugin](https://github.com/fattard/FlagsEditorEXPlugin) (fattard) | Listes des drapeaux de Noire / Blanche, de Noire 2 / Blanche 2, de X / Y, de Rubis Oméga / Saphir Alpha, de Soleil / Lune, d'Ultra-Soleil / Ultra-Lune, de Let's Go, d'Épée / Bouclier, de Diamant Étincelant / Perle Scintillante, de Légendes Arceus et d'Écarlate / Violet (`flags_gen5bw_en.txt`, `flags_gen5b2w2_en.txt`, `flags_gen6xy_en.txt`, `flags_gen6oras_en.txt`, `flags_gen7sm_en.txt`, `flags_gen7usum_en.txt`, `flags_gen7blgpe_en.txt`, `flags_gen8swsh_en.txt`, `flags_gen8bdsp_en.txt`, `flags_gen8la_en.txt`, `flags_gen9sv_en.txt`) : noms internes des drapeaux et variables de l'histoire, contenu et lieu des objets au sol, cachés et (X / Y, Let's Go) des cadeaux, rencontres et échanges de la 7e et de la 8e génération, Taupiqueur d'Alola, dresseurs d'Écarlate / Violet, lus par `outils/completion_gen5.py` à `completion_gen9.py` ; blocs des objets cachés d'Épée / Bouclier repris de `FlagsGen8SWSH.cs`, listes des objets au sol et des dresseurs d'Écarlate / Violet de `FlagsGen9SV.cs` ; les fichiers ne sont pas copiés dans le projet | GPL-3.0 |
| ROM de Pokémon Version Noire et de Pokémon Version Blanche 2 (cartouches françaises de l'utilisateur) | Noire / Blanche n'a pas de désassemblage : zones, événements, scripts, dresseurs et noms des lieux lus dans la cartouche de Noire ; noms français des médailles et des parures lus dans celle de Blanche 2 (`outils/completion_gen5_rom.py`) ; rien des ROM n'est copié dans le projet, seulement les tables générées | Données des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| ROM de Pokémon X et de Pokémon Rubis Oméga (cartouches de l'utilisateur, déchiffrées) | Pas de désassemblage pour la 3DS : dresseurs (classes et noms français, équipes), zones où on les combat, scripts des zones (drapeaux levés, combats des champions) lus par `outils/completion_gen6_rom.py` ; rien des ROM n'est copié dans le projet, seulement les tables générées | Données des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| ROM de Pokémon Soleil, Lune, Ultra-Soleil et Ultra-Lune (cartouches de l'utilisateur, déchiffrées) | Dresseurs de la 7e génération (classes et noms français, équipes, zones où on les combat, lieux des zones ; combats lancés par les scripts d'événements et zones qui lancent ces scripts) lus par `outils/completion_gen7_rom.py` ; le format des blocs de dresseurs et la table des numéros de script ont été trouvés en désassemblant le module `FieldRo.cro` et le `code.bin` du jeu (devkitARM) ; Ultra-Lune a servi à vérifier qu'elle a les mêmes dresseurs qu'Ultra-Soleil ; rien des ROM n'est copié dans le projet, seulement les tables générées | Données des jeux © Nintendo / Creatures Inc. / GAME FREAK Inc. |
| [pk3DS](https://github.com/kwsch/pk3DS) (Kaphotics et contributeurs) | Formats de la 3DS consultés pour écrire `outils/completion_gen6_rom.py` (repris par `completion_gen7_rom.py`) : archives GARC, numéros des archives des dresseurs et des zones, données des dresseurs, textes chiffrés, décompression des scripts ; aucun code repris | GPL-3.0 |
| [Bulbapedia](https://bulbapedia.bulbagarden.net) | Référence consultée pour vérifier l'ordre des Noigrumes d'Or/Argent/Cristal | — |
| [Pokébip](https://www.pokebip.com/page/jeux-video/pokemon-heartgold-soulsilver/guide-pokeathlon/salles-musee), « Salles du musée » (guide du PokéAthlon) | Trophées et objets exposés des quatre salles du musée du Dôme Pokéathlon et leurs seuils (scores des parcours, records des épreuves, compteurs), comptés par la complétion d'HG / SS (`Services/Completion/CompletionPokeathlon.cs`) | Consultée, seuils repris, textes réécrits ; contenu © Pokébip |
| [Pokébip](https://www.pokebip.com/page/general/tous-les-rubans), « Tous les rubans » | Liste des rubans, leurs noms français et leurs familles (Panthéon, Concours, Installations de combat, Commémoratifs, Cadeaux), base de ceux que compte le suivi des rubans (`Services/Ribbons.cs` ; façons de les obtenir réécrites) | Consultée, rien de recopié tel quel ; contenu © Pokébip |
| [Bulbagarden Archives](https://archives.bulbagarden.net) | Jaquettes officielles de Pokémon Rouge, Bleu, Jaune, Or, Argent, Cristal, Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille, Diamant, Perle, Platine, HeartGold, SoulSilver, Noire, Blanche, Noire 2, Blanche 2, X, Y, Rubis Oméga, Saphir Alpha, Soleil, Lune, Ultra-Soleil, Ultra-Lune, Let's Go Pikachu, Let's Go Évoli, Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes Arceus, Écarlate et Violet (versions anglaises réduites, « Red/Blue/Yellow/Gold/Silver/Crystal/Ruby/Sapphire/Emerald/FireRed/LeafGreen/Diamond/Pearl/Platinum/HeartGold/SoulSilver/Black/White/Black 2/White 2/X/Y/Omega Ruby/Alpha Sapphire/Sun/Moon/Ultra Sun/Ultra Moon/Lets Go Pikachu/Lets Go Eevee/Sword/Shield/Brilliant Diamond/Shining Pearl/Legends Arceus/Scarlet/Violet EN boxart », Émeraude, Diamant, Perle, HeartGold et SoulSilver en JPEG), images des living dex (`wwwroot/images/livingdex/jaquettes`, par `outils/images.py livingdex`) | Images © Nintendo / Creatures Inc. / GAME FREAK Inc. ; usage de fan, non commercial |

Pokémon et tous les noms et images associés sont des marques et créations de Nintendo, Creatures Inc., GAME FREAK Inc. et
The Pokémon Company. Monsuta Potaru est un projet de fan privé, sans lien avec eux.
