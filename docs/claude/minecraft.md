# Minecraft : All the Mons (Cobblemon)

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Code : `MonsutaPotaru/Services/Cobblemon/`,
`Components/Shared/WorldFolderPicker.razor`, `wwwroot/js/app.js` (`watchWorldFolder`).

## Format des fichiers (Cobblemon 1.8.4, NeoForge 1.21.1)
- Réglage `storageFormat: "nbt"` (`config/cobblemon/main.json`, par défaut) : `pokemon/playerpartystore/<2 premiers
  caractères de l'UUID>/<UUID du joueur>.dat` (équipe) et `pokemon/pcstore/.../<UUID>.dat` (PC), NBT compressé en gzip.
  Le format JSON est refusé (message clair).
- Équipe : `SlotCount` (6), `Slot0`…`Slot5`. PC : `BoxCount` (100 dans All the Mons), `BoxCountLocked`, `Box0`… avec
  `BoxWallpaper`, `BoxName` (facultatif) et `Slot0`…`Slot29` ; `BackupStore` (Pokémon en trop après une réduction du PC),
  `UnlockedWallpapers`, `UnseenWallpapers` : tout est gardé tel quel.
- Pokémon : `UUID` (4 entiers), `Species` (`cobblemon:fennekin`), `FormId` (`normal`, `alola`…), `Nickname` (texte, ou
  composant de texte), `Level`, `Gender` (`MALE` / `FEMALE` / `GENDERLESS`), `Shiny`, `Nature` / `MintedNature`
  (`cobblemon:quirky`), `Ability.AbilityName`, `MoveSet[].MoveName`, `IVs.Base` / `EVs` (`cobblemon:hp`…),
  `HeldItem` (pile d'objets : `id`), `CaughtBall`, `PokemonOriginalTrainer` (UUID du joueur, ou nom pour un dresseur non
  joueur : `PokemonOriginalTrainerName`), `TetheringId` (dans un enclos), `cobblemon:data_version`.
- `level.dat` (NBT gzip) : `Data.LevelName`, `Data.WorldGenSettings.seed` (`Data.RandomSeed` avant la 1.16),
  `Data.Player` (le joueur solo). `stats/<UUID>.json` : `stats["minecraft:custom"]["minecraft:play_time"]`, en ticks
  (20 par seconde), écrit quand le monde est enregistré.
- Noms des champs retrouvés dans le mod (`com/cobblemon/mod/common/util/DataKeys.class`, `PCStore`, `PCBox`,
  `PartyStore`) : chaînes du pool de constantes des `.class` (un petit script Python suffit, pas de décompilateur).
- Identifiants de Cobblemon = identifiants de Showdown : `CobblemonPokemon.Key` les retrouve dans les noms anglais de
  PKHeX (minuscules, sans accents ni ponctuation, ♀/♂ → f/m). Formes : noms anglais de `FormConverter` en 9e génération
  (`CobblemonPokemon.FormContext`). Inconnu de PKHeX (objet de Minecraft, espèce d'un autre mod) : 0, et l'identifiant
  affiché (`ShortId`).

## Formes (living dex All the Mons)
- `FormId` = `formOnlyShowdownId` de Cobblemon : nom de la forme en minuscules, sans ce qui n'est pas `[a-z0-9]`
  (« Rock-Star » → « rockstar », « 10%-C » → « 10c ») ; Zarbi « ! » et « ? » ont donc un identifiant vide : la lettre est
  dans le trait `character` (`Features`, `{"cobblemon:feature_id": "character", "character": "!"}`).
- `CobblemonPokemon.FormKey` : nom anglais de PKHeX cherché de la 9e à la 6e génération (Pikachu Cosplayeur : 6e ;
  Floette Éternelle : Légendes Z-A), après `FormAliases` (noms que Cobblemon écrit autrement : Bargantua « Blue-Striped »,
  Genesect « Douse », Amphinobi « Bond » = forme 1 « Ash » de PKHeX, Météno « Red » = « C-Red », Necrozma « Dusk-Mane »,
  Famignol « Four », Ogerpon « *-Tera »). Météno « Meteor » : noyau par le trait `core_color` ; formes « -Bias »
  (« Alola-Bias » : bébé ordinaire qui évoluera en forme régionale) = forme normale. Une forme propre à Cobblemon garde
  son identifiant (« matcha », « patrickyu »). `Form` (numéro de 9e génération, images de la collection) suit les mêmes
  alias, sauf Météno sous carapace (image de la carapace).
- `Sweet` (trait `decoration`, ordre de PKHeX), `CanGigantamax` (`GmaxFactor`), `DexNumber` (Piglich 9901, Creepyon
  9902 : `Species` reste 0, PKHeX ne les connaît pas).

## Zip ou dossier
- `CobblemonSave.TryRead(zip)` : les fichiers de l'équipe et du PC sont cherchés sous `<racine>/pokemon/…` (racine
  vide, ou le dossier du monde : « Kantalia/… », `\` de Windows acceptés) ; `level.dat` et `stats/<joueur>.json` sous
  la même racine. Tout le reste est ignoré et n'est pas gardé (`Bundle` : pokemon, level.dat, stats, succès, quêtes,
  chemins depuis le monde).
- Complétion All the Mons (2026-11-16, voir `completion.md`) : aussi `advancements/<joueur>.json` et les fichiers des
  équipes FTB, `ftbquests/<équipe>.snbt` et `ftbteams/party/<groupe>.snbt` (`KeepPlayerTeam` : seulement la progression
  du joueur et, s'il est membre d'un groupe, rang `owner` / `officer` / `member` dans `ranks`, le groupe et sa
  progression, prise en priorité : `CobblemonSave.Quests`), et le Pokédex `pokedex/<2 premiers caractères>/<joueur>.nbt`
  (NBT sans gzip ; pas sa copie `.nbt.old`). Facultatifs (`HasProgress` : les trois présents). SNBT lu par `Snbt.cs`
  (ensembles, listes, tableaux typés `[I; …]`, suffixes `L b s d f`, clés entre guillemets ou non, profondeur 64 ; null si
  illisible). `ftbteams/player/…` n'est jamais envoyé (rien d'utile). Zip piégé : 20 000 entrées, 64 Mo décompressés au plus, taille annoncée vérifiée (`CopyAtMost`). Fichiers NBT et SNBT piégés : voir « Plafonds de lecture ». Chaque boîte
  du PC cherchée une seule fois. Une forme inconnue de PKHeX n'entre pas dans le cache des formes (`FormIndex`).
- **Plafonds de lecture** (`NbtLimits` : octets décompressés, nombre de valeurs ; 2026-12-22) : équipe 4 Mo et 100 000,
  PC 16 Mo et 500 000, Pokédex 4 Mo et 200 000, le reste 32 Mo et un million ; SNBT 300 000 valeurs. Mesures à garder en
  tête avant de les baisser : un Pokémon a environ 70 valeurs (1,4 Ko), un PC plein 213 000 (4 Mo décompressés, 31 Mo en
  mémoire), le vrai `level.dat` **233 000** (2,6 Mo : registres des mods).
- `level.dat` : seuls le nom et la graine sont mis en mémoire (`Nbt.Read(..., only: LevelNames)`), le reste est parcouru et
  passé (`SkipPayload`). Un nouveau champ lu dans `level.dat` s'ajoute à `CobblemonSave.LevelNames`, avec ses parents.
- Une longueur annoncée par le fichier est vérifiée contre ce qui reste à lire (taille minimale du type,
  `SmallestSize`) et ne réserve **jamais** de mémoire d'avance : des listes imbriquées annonçant chacune tout le reste
  du fichier réservaient 800 Mo pour 1 Mo.
- `NbtCompound` : index par nom à partir de 16 noms seulement (un ensemble vide pèse un octet dans le fichier) ; une
  valeur retirée laisse sa place vide, qu'elle reprend si elle revient (renuméroter les suivantes serait quadratique).
- Le monde à stocker est écrit (`Bundle`) avant la transaction : la base n'attend pas la compression.
- **Taille d'un Pokémon** : gardé sans compression en base (`BankPokemon.Data`), il fait 32 Ko au plus
  (`CobblemonPokemon.MaxBytes`, marge pour un objet tenu qui a un contenu). Contrôlé à l'envoi d'un monde
  (`StoredSaveService.ReadWorld`, ajout et mise à jour), qui est refusé en citant la place du Pokémon ; un monde déjà
  stocké reste lisible. Le nom d'une boîte, recopié dans la place de chacun de ses Pokémon, est raccourci à 50 caractères
  (`PageName`), jamais dans le fichier du joueur.
- **Ce qui est stocké est exactement ce qui a été contrôlé** (2026-12-22) : un monde avec deux fichiers pour le PC ou pour
  l'équipe du joueur (autre dossier `xx`, autre casse, entrée en double) est refusé (`StoresProblem`), comme un fichier gardé
  présent deux fois à la casse près (`KeptFiles`) ; seules les copies `.old` de ces deux fichiers sont gardées. Sinon le zip
  gardé, trié par nom, faisait relire l'autre fichier, jamais passé par le contrôle des doublons et de la taille de la
  collection. Un nouveau fichier gardé suit la même règle.
- `Write()` : le zip rendu au joueur, seulement `pokemon/…` (avec les `.dat.old`). `level.dat` et `stats` ne sont jamais
  rendus : le joueur a pu rejouer, ses fichiers seraient remplacés par une vieille copie.
- **Dossier choisi** : `<input type="file" webkitdirectory>` (pas `InputFile` : Blazor enverrait au serveur le nom et la
  taille de chaque fichier du dossier). `watchWorldFolder` (app.js) : racine = premier segment de `webkitRelativePath` ;
  pas de `<racine>/level.dat` → code « pas-un-monde » sans rien lire ; sinon seuls les chemins attendus (même expression
  que `CobblemonSave.FolderFile`) sont ouverts (`arrayBuffer`), au plus 32 fichiers, 4 Mo chacun, 8 Mo en tout (code
  « trop-gros »). Envoi : « MPW1 », longueur de l'en-tête (petit-boutiste), en-tête JSON `[{n, s}]`, contenus. Le
  composant appelle `take` (flux `IJSStreamReference`, 8 Mo au plus), puis `ZipFromFolder` revérifie tout (chemins exacts,
  doublons, tailles, longueur totale) et en fait un zip ; le reste du site ne voit qu'un zip. `FolderFileName` : nom du
  dossier réduit aux lettres, chiffres, espaces, `-`, `_`, `.` (60 caractères), + `.zip`.
- Les refus venus du navigateur sont des codes fixes (`OnWorldRefused`), traduits côté serveur : jamais un texte de la page.

## Choix
- **Mondes séparés** (décision de l'utilisateur) : aucune conversion entre Minecraft et les jeux.
- Le NBT du Pokémon est gardé intact en base (`BankPokemon.Data`, sans gzip) ; les colonnes d'affichage et de filtres sont
  remplies à l'enregistrement (`BankService.CreateEntry(info, CobblemonPokemon…)`), `IsLegal` vrai (pas d'analyse : ne
  pas le compter « illégal » dans les filtres), `PokemonView.HasLegality` faux (ni « Légal » ni « Illégal » sur la fiche).
  Pas de migration : la marque est `Extension = "cobblemon"`, `Context` = Gen9 (noms des formes pour les images).
- `BankService.ToPkm` rend null pour eux : tout code qui lit les octets avec PKHeX les ignore. Écartés explicitement
  (requêtes) : GTS (`PickProblem`, `OwnedRowsAsync`), rubans (`UnavailableAsync`, `AddAsync`), parc (`Eligible`), living
  dex global (`GlobalCopiesAsync`). Le living dex All the Mons, lui, ne lit qu'eux (`WorldCopiesAsync`). Un nouveau service qui parcourt `BankPokemon` doit en faire autant.
- Dresseur affiché : `PokemonOriginalTrainerName`, sinon le pseudo du compte si l'UUID est celui du joueur du monde,
  sinon « Joueur Minecraft » (`BankService.TrainerName`).
- Pages de `SaveSession` : 0 = équipe, puis les boîtes ; un retrait sans case choisie commence au PC
  (`SaveSession.DefaultStart`). `Bank.razor` passe par `SlotAt` (case d'un format ou de l'autre) et `SlotIndex` /
  `SlotAtIndex` (boîtes de tailles différentes pour Maj+clic).
- `.dat.old` : copie de secours que Cobblemon relit si le `.dat` est illisible ; réécrite identique au `.dat`.

## Mondes stockés (« Mes sauvegardes »)
- `StoredSaveService.AddAsync` / `UpdateAsync` aiguillent un zip vers `AddWorldAsync` / `UpdateWorldAsync`. Identité
  `cobblemon:<joueur>:<graine>` (`CobblemonSave.IdentityPrefix`, `StoredSaveService.IsWorld`), `Generation` 0
  (`StoredSaveInfo.IsMinecraft`), `TrainerName` = nom du monde, `TrainerId` vide (la page n'affiche pas « () »).
- Seul « Transfert » modifie un monde sur le serveur (`StoredSaveService.ApplyServerWorldVersionAsync` : `Bundle()`
  de la session, Pokémon relus, trace `SaveModification` avec `PokemonMoved`). L'empreinte de la trace n'est pas celle du
  fichier mais celle de ses Pokémon (`WorldHash` : UUID triés de l'équipe et du PC) : le joueur ne récupère que le
  dossier pokemon et renvoie tout son monde, jamais identique octet pour octet. `WorldVersionRefusal` (mise à jour) et
  `AddWorldAsync` (après suppression) appliquent alors la règle des jeux : téléchargé d'abord, puis plus de temps de jeu,
  ou autant avec exactement ces Pokémon. Sans trace, l'anti-copie repose sur les UUID (doublons) et le temps de jeu
  (confirmation).
- PKHeX ne lit jamais un zip (`StoredSaveService.TryRead`). Listes qui l'écartent explicitement : inventaire
  (`ListMoneySourcesAsync`, `ListItemSourcesAsync`), échange interne (`InternalSavesAsync`, génération 0), 3DS
  (`ListForDeviceAsync`). Un nouveau service qui parcourt `StoredSaves` doit en faire autant.
- `ForPlayer` : « Télécharger » et la suppression rendent `Write()` (dossier pokemon seul) ; la copie de sécurité garde
  le paquet entier.

## Fermé par défaut (« Gestion des droits », 2026-12-16)
- Carte Trello 261 : All the Mons ne sort pas avec le site. Fonctionnalité `SiteFeatures.AllTheMons` de « Gestion des
  droits » (`docs/claude/comptes.md`) : **fermée** aux joueurs et aux visiteurs tant qu'on ne coche pas sa case,
  toujours ouverte aux administrateurs. Fermée, rien n'en paraît, même sur les pages d'un compte qui en a.
- **Serveur** (relu en base, `MenuRightsService.AllowsFeatureAsync`) : `StoredSaveService.AddAsync` / `UpdateAsync`
  refusent un zip de monde comme un fichier inconnu (« Fichier non reconnu comme une sauvegarde Pokémon. », sans parler
  de Minecraft) ; `LivingDexService.CreateAsync` et `CompletionService.CreateAsync` refusent All the Mons (cas d'un
  monde stocké avant une fermeture) ; cache-cache : les Pokémon de Minecraft ne sont tirés que si **tous** les joueurs
  l'ont (invités : case des visiteurs, `HideSeekService.PoolAsync`).
- **Pages** (`MenuRightsService.AllowsAllTheMonsAsync`, d'après celui qui regarde) : « Mes sauvegardes » (bouton
  « Ajouter un monde Minecraft » et son aide), « Transfert » sans sauvegarde (« ou ton monde Minecraft »), living dex
  (choix du jeu, groupe « Minecraft », message du mode Ultime, carte et page d'un living dex All the Mons : « Ce living
  dex n'existe plus. »), complétion (aide, choix, carte et page), « Ma collection » (`CollectionFilter.HideMinecraft`,
  mondes retirés du filtre des origines, fiche refusée), statistiques (`StatisticsService.LivingDexAsync` /
  `CompletionsAsync`, paramètre `allTheMons`), crédits (`Credit.AllTheMons` : Cobblemon, All the Mons). L'export des
  données ne cite les mondes que pour un compte qui en a ; le message d'un fichier illisible ne les cite plus.
- Restent tels quels, car on ne les voit qu'avec un monde : messages de mise à jour d'un monde, refus de la GTS et des
  rubans, aide du living dex All the Mons. Le README garde All the Mons (jeux testés, crédits).
- Guide du joueur : les passages sur All the Mons en sont retirés tant que c'est fermé ; leur texte est gardé plus bas
  (« Passages retirés du guide du joueur ») pour les remettre.
- Tests : `AllTheMonsAccessTests` ; les autres tests qui envoient un monde ouvrent All the Mons (`TestDatabase.OpenAllTheMons`).

## Tests
- `MonsutaPotaru.Tests/Sauvegardes/all-the-mons.zip` : vrai monde (Kantalia) : `pokemon` (un Feunnec dans l'équipe,
  PC vide, pris à 18 h 33), `level.dat` et `stats` (pris à 19 h 02 : 29 598 ticks), `advancements` et `ftbquests` (pris
  à 21 h 13 : 62 quêtes, 34 succès ; `AllTheMonsCompletionTests`), `pokedex` (pris le 17 novembre à 19 h 16 : 9 espèces,
  Feunnec seul capturé). `RealSavesTests` ignore les `.zip`.
  `CobblemonTests.Mon(espèce, n, modification)` fabrique d'autres Pokémon (UUID propre à `n`) ; `World(...)` les met
  dans la première boîte (paquet complet) ; `WorldVariant(graine, temps de jeu, sans level.dat, sans stats)` ;
  `InWorld(zip rendu)` refait ce que fait le joueur (décompresser dans le monde) ; `FolderPayload` / `RealFolderPayload`
  : ce qu'envoie le navigateur.
- Aller-retour NBT à l'octet près sur les vrais fichiers (`Nbt_RoundTrip_IsByteExact`).
- `StoredWorldTests` (service, exclusions), `StoredWorldPageTests` (pages ; le JavaScript est simulé en appelant
  `WorldFolderPicker.ReceiveAsync` et `OnWorldRefused`). Le vrai script : voir `navigateur.md`.

## Minecraft (All the Mons, Cobblemon) : règles en bref
- **Fermé par défaut** (« Gestion des droits », bloc « Fonctionnalités ») : sans la case, le serveur refuse les mondes
  (comme un fichier inconnu) et ce qui s'en sert, et aucune page n'en montre rien, même chez un autre joueur ; les
  administrateurs l'ont toujours. Tout texte, bouton ou donnée ajouté sur All the Mons suit cette règle.

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`Services/Cobblemon/`, fiche `docs/claude/minecraft.md`. « Mes sauvegardes » (puis « Transfert ») accepte un monde
Minecraft solo du modpack All the Mons (Cobblemon, format NBT, réglage par défaut) : l'équipe (« Équipe », 6 cases) puis
les boîtes du PC (100 dans All the Mons, 30 cases).

- **Fichiers lus** : le dossier `pokemon` (équipe, PC), `level.dat` (nom et graine du monde),
  `stats/<UUID du joueur>.json` (temps de jeu), et pour la complétion `advancements/<UUID du joueur>.json` (succès),
  `ftbquests/<UUID de l'équipe>.snbt` (livre de quêtes : l'équipe FTB du joueur, ou le groupe dont il est membre d'après
  `ftbteams/party/<UUID>.snbt`) et `pokedex/<xx>/<UUID du joueur>.nbt` (Pokédex). Le joueur **choisit le dossier du monde** (`WorldFolderPicker`, script
  `watchWorldFolder` d'`app.js`) ou envoie un zip de ces fichiers. `level.dat` est exigé partout, `stats` dans
  « Mes sauvegardes » seulement ; succès, quêtes et Pokédex sont facultatifs (ce qui manque n'est pas compté dans la
  complétion, avec un conseil). Seuls ces fichiers sont gardés (`CobblemonSave.Bundle`), ceux des autres équipes FTB sont écartés.
- **Sécurité du choix de dossier** : le navigateur n'ouvre et n'envoie que ces fichiers (pas `InputFile`, qui enverrait
  au serveur le nom de tous les fichiers du dossier) ; un dossier sans `level.dat` à sa racine est refusé sans rien lire ;
  le serveur revérifie tout (`CobblemonSave.ZipFromFolder` : chemins exacts, 32 fichiers et 4 Mo par fichier au plus,
  tailles annoncées) ; le nom du dossier, qui sert de nom de fichier, est réduit aux caractères sûrs
  (`CobblemonSave.FolderFileName`). Les messages de refus du navigateur sont des codes fixes.
- **Fichiers piégés** : tout fichier d'un monde se lit avec un plafond d'octets et de valeurs (`NbtLimits`, `Snbt`), aucune
  longueur annoncée ne réserve de mémoire, et `level.dat` ne livre que le nom et la graine. Un Pokémon de plus de 32 Ko
  fait refuser le monde envoyé ; tout texte du fichier recopié en base par Pokémon est borné.
- **Relectures** : un monde n'est pas relu à chaque affichage ; la complétion passe par `WorldStepsCache` (une lecture par
  version du monde, une seule à la fois sur le site). Toute écriture de `StoredSave.Data` change `Version`.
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

## Passages retirés du guide du joueur (2026-12-16)

Retirés tant qu'All the Mons est fermé dans « Gestion des droits » ; à remettre à leur place le jour où il est ouvert
aux joueurs. Les espaces insécables du guide (devant « : » et « ; », dans les guillemets, dans les nombres) sont notées
ici comme des espaces simples. Un « - » en tête de citation marque un élément de liste à puces.

### Ma collection

« La fiche d'un Pokémon », dernier paragraphe (juste avant « La taille de ta collection ») : phrase raccourcie.

Avant :

> Quand tu passes au Pokémon suivant sans fermer la fiche, l'onglet choisi reste ouvert. Un autre joueur voit la même
> fiche que toi, sauf ton ID de dresseur. Un Pokémon de Minecraft montre les IV et les EV de ton monde, et n'a pas de
> rubans.

Après :

> Quand tu passes au Pokémon suivant sans fermer la fiche, l'onglet choisi reste ouvert. Un autre joueur voit la même
> fiche que toi, sauf ton ID de dresseur.

### Transfert

« Choisir ta sauvegarde », premier paragraphe : phrase raccourcie.

Avant :

> En haut du bloc « Ma sauvegarde », choisis une de tes sauvegardes stockées dans « Mes sauvegardes » (jeux et mondes
> Minecraft All the Mons).

Après :

> En haut du bloc « Ma sauvegarde », choisis une de tes sauvegardes stockées dans « Mes sauvegardes ».

« Choisir ta sauvegarde », deuxième paragraphe : « le dresseur (ou le nom du monde) » devenu « le dresseur ».

Avant :

> Écris dans la liste pour ne garder que celles dont le jeu, le dresseur (ou le nom du monde) ou le nom du fichier
> contiennent tes mots, sans tenir compte des majuscules ni des accents. Choisis d'un clic, ou au clavier (flèches, puis
> Entrée ; Échap ferme la liste).

Sous-section entière retirée, entre la fin de « Le transfert entre générations » (paragraphe « Le même transfert se fait
quand tu retires de ton stockage interne… ») et le chapitre « Mes groupes ». Titre de niveau 3 « Minecraft (All the
Mons) », puis six paragraphes :

> Tu peux aussi déposer et retirer les Pokémon d'un monde solo du modpack All the Mons. Ajoute-le d'abord dans « Mes
> sauvegardes » (voir « Un monde Minecraft »), puis choisis-le dans la liste comme une sauvegarde. Le site affiche ton
> équipe, puis les boîtes de ton PC.
>
> Les Pokémon de Minecraft et ceux des jeux restent séparés : un Pokémon de Minecraft ne retourne que dans un monde All
> the Mons, et un Pokémon des jeux ne peut pas aller dans Minecraft (il est grisé).
>
> Les Pokémon de Minecraft sont dans « Ma collection », mais ils ne vont ni sur la GTS, ni dans le parc, les rubans ou
> le living dex global. Ils n'ont pas de fichier à télécharger. Ils ont leur propre living dex, All the Mons (voir le
> chapitre « Living dex »).
>
> Un Pokémon dans un enclos est verrouillé : reprends-le dans le jeu avant de le déposer. Les mondes à plusieurs joueurs
> ne sont pas pris en charge.
>
> Après validation, télécharge le monde puis, Minecraft fermé, décompresse le zip dans le dossier de ton monde en
> remplaçant les fichiers.
>
> Comme pour un jeu, le monde est marqué modifié sur le site jusqu'au téléchargement. Si tu rejoues sans remplacer les
> fichiers, il sera refusé comme vieille copie la prochaine fois.

### Living dex

Liste à puces après « Le site suit tes living dex : », dernier élément retiré ; l'élément d'avant finissait par
« stockage interne ; », il finit maintenant par « stockage interne. ».

> - un living dex All the Mons pour ton monde Minecraft.

Liste à puces après « Jeux pris en charge : », dernier élément retiré ; l'élément d'avant, « Écarlate et Violet ; »,
finit maintenant par un point.

> - sur Minecraft, le modpack All the Mons.

Sous-section entière retirée, entre « Le living dex global » (dernier paragraphe : « Le living dex global et le global
chromatique comptent chacun leur groupe… ») et « Les living dex chromatiques ». Titre de niveau 3 « Le living dex All
the Mons », puis trois paragraphes, une liste à puces et un paragraphe :

> Un par compte, sur un de tes mondes Minecraft stockés dans « Mes sauvegardes ». Il compte l'équipe et le PC du monde,
> chromatiques compris (il n'y a pas encore de living dex chromatique All the Mons).
>
> Pour le créer : « + Créer un living dex », « Normal », puis All the Mons dans le groupe « Minecraft », et ton monde.
>
> Les mêmes modes que le living dex global, adaptés à ce que le modpack contient :
>
> - National (1 027 cases) : les 1 025 espèces, puis Piglich et Creepyon, les deux Pokémon propres au modpack ;
> - Complet (1 336 cases) : comme le global, avec en plus toutes les Méga-Évolutions de Légendes Z-A (Méga-Raichu X,
>   Méga-Lugulabre…), Stari Patrickyu et Floette Éternelle. Sans Pichu Troizépi, que le modpack n'a pas ;
> - Ultime (1 594 cases) : comme le global, avec en plus les coupes de Couafarel (celles des jeux et six propres à
>   Cobblemon) et trois motifs de Prismillon propres à Cobblemon. Sans ce que le modpack n'a pas : Pokémon Dominants,
>   Pikachu et Évoli Partenaires de Let's Go, capes de Papilord, motifs de Lépidonille et de Pérégrain.
>
> Comme dans le global, une Méga-Évolution demande un exemplaire de plus qui tient sa gemme, et parfois une forme
> précise : une femelle pour Méga-Mistigrix ♀, une Floette Éternelle pour Méga-Floette. L'infobulle de la case le dit.

### Complétion (100 %)

Liste à puces après « Pour l'instant : » (début du chapitre), dernier élément retiré ; l'élément d'avant (« de Rouge /
Bleu à Écarlate / Violet (…) ; ») finit maintenant par un point.

> - sur Minecraft, le modpack All the Mons (voir plus bas).

« La page d'une complétion », troisième paragraphe : « rangées par lieu (par chapitre ou par onglet pour All the
Mons). » devenu « rangées par lieu. ».

Avant :

> Dans les autres sections, les étapes sont rangées par lieu (par chapitre ou par onglet pour All the Mons). Chaque lieu
> est une ligne repliée, avec ses étapes faites sur le total et sa barre. Clique sur un lieu pour voir ses étapes, et de
> nouveau pour le replier. Un lieu qui n'a rien à montrer avec le filtre choisi disparaît.

Sous-section entière retirée, à la fin du chapitre (après la carte de Hisui de Légendes Arceus, juste avant le titre
« Multijoueurs »). Titre de niveau 3 « La complétion All the Mons », puis un paragraphe, une liste à puces et trois
paragraphes :

> Une par compte, sur un de tes mondes Minecraft stockés dans « Mes sauvegardes » : « + Ajouter une sauvegarde », All
> the Mons dans le groupe « Minecraft », puis ton monde. Elle a trois sections :
>
> - Quêtes : toutes les quêtes du livre de quêtes du modpack, optionnelles comprises, rangées par chapitre ;
> - Succès : tous les succès de l'écran des progrès (ceux de Minecraft et ceux des mods du modpack), rangés par onglet ;
> - Pokédex : les 1 025 espèces, puis Piglich et Creepyon, les deux espèces du modpack, en images comme le Pokédex des
>   jeux.
>
> Comme pour les jeux, chaque section compte pour un tiers du total. Une espèce du Pokédex compte dès que tu l'as
> capturée, sous n'importe quelle forme. Seulement vue, elle reste à faire : sa bulle dit « vu, pas encore capturé ».
>
> Une quête ou un succès secret s'affiche « Quête cachée » ou « Succès caché » tant que tu ne l'as pas fait. Les titres
> sont ceux du jeu, en français quand le modpack les traduit, sinon en anglais.
>
> Un monde stocké avant l'arrivée de la complétion n'a ni ses quêtes ni ses succès : mets-le à jour dans « Mes
> sauvegardes » avec le dossier du monde. De même, un monde envoyé avant l'arrivée du Pokédex n'a pas le sien : un
> conseil s'affiche et le Pokédex reste à 0. Renvoie-le avec « Mettre à jour » en choisissant le dossier du monde, ou un
> zip avec ses dossiers « advancements », « ftbquests » et « pokedex ».

### Cache-cache

Paragraphe qui suit la liste du déroulé d'une partie : « banque, sauvegardes et mondes Minecraft, » devenu « banque et
sauvegardes, ».

Avant :

> Les Pokémon viennent de toute la collection choisie : banque, sauvegardes et mondes Minecraft, chromatiques et formes
> compris, mais seulement ceux qui peuvent aller au parc.

### Mes sauvegardes

« Ajouter une sauvegarde », quatrième paragraphe : « 100 sauvegardes et mondes Minecraft en tout » devenu « 100
sauvegardes en tout » (50 depuis le 2026-12-22 : remettre ce texte avec 50).

Avant :

> Tu peux stocker au plus 50 sauvegardes et mondes Minecraft en tout. Au-delà, l'ajout est refusé : supprimes-en une
> d'abord.

« Mettre à jour », paragraphe retiré le 2026-12-20, entre « Si le site a modifié cette sauvegarde et que tu ne l'as pas
encore téléchargée… » et « Si le nouveau fichier a moins de temps de jeu… » :

> Un monde Minecraft choisi par son dossier se met à jour depuis sa ligne.

Sous-section entière retirée, entre « Rouge Feu ou Vert Feuille » et le chapitre « Synchronisation 3DS ». Titre de
niveau 3 « Un monde Minecraft », puis neuf paragraphes :

> « + Ajouter un monde Minecraft », Minecraft fermé, puis choisis le dossier de ton monde (dans « saves »).
>
> Ton navigateur te demande peut-être si tu veux envoyer tous les fichiers du dossier. Seuls partent vers le site les
> fichiers Pokémon du monde, son fichier level.dat, ton temps de jeu, tes succès, tes quêtes et ton Pokédex. Le reste ne
> quitte pas ton ordinateur.
>
> Un zip de ces fichiers marche aussi avec « + Ajouter une sauvegarde ».
>
> Le monde s'affiche avec son nom (« All the Mons — Kantalia »). Le site le reconnaît à ton joueur et à la graine du
> monde : un même monde n'est stocké qu'une fois.
>
> « Mettre à jour » n'accepte que ce monde, et te demande de confirmer s'il a moins de temps de jeu.
>
> Un dépôt ou un retrait dans « Transfert » le marque modifié sur le site, comme une sauvegarde (voir « Une sauvegarde
> modifiée sur le site »).
>
> Ses Pokémon sont dans « Ma collection » en lecture seule et comptent dans sa taille.
>
> Le monde ne sert ni aux échanges, ni aux combats, ni à l'inventaire : seulement à « Transfert », au living dex et à la
> complétion All the Mons.
>
> « Télécharger » et la suppression te rendent le dossier « pokemon » en zip, à décompresser dans le dossier du monde,
> Minecraft fermé.

### Mon compte

« Données personnelles », liste du contenu du zip, dernier élément : « (pour un monde Minecraft, le dossier pokemon) »
retiré.

Avant :

> - tes sauvegardes stockées, comme « Mes sauvegardes » les donne (pour un monde Minecraft, le dossier pokemon).

### Statistiques

Onglet « Défis », élément « Complétions (100 %) » : « , et le Pokédex compte aussi celui d'All the Mons » retiré
(l'élément finit maintenant par « quêtes annexes) ; »).

Avant :

> - Complétions (100 %) : la moyenne générale, puis celle de chaque section (histoire, Pokédex, dresseurs, objets,
>   rencontres uniques, quêtes annexes), et combien sont à 100 %. Chaque section est calculée sur les jeux qui l'ont
>   (Rouge, Bleu et Jaune n'ont pas de quêtes annexes), et le Pokédex compte aussi celui d'All the Mons ;

### Jeux pris en charge

Fin du guide. La phrase « La complétion (rubrique « Défis ») prend : » suivie de deux éléments à puces est devenue un
seul paragraphe : « La complétion (rubrique « Défis ») prend les jeux de la 1re à la 9e génération (de Rouge / Bleu à
Écarlate / Violet ; pas encore Légendes Z-A). ». Le dernier paragraphe du guide est retiré. Texte d'origine :

> La complétion (rubrique « Défis ») prend :
>
> - les jeux de la 1re à la 9e génération (de Rouge / Bleu à Écarlate / Violet ; pas encore Légendes Z-A) ;
> - les mondes du modpack All the Mons.
>
> Minecraft : les mondes solo du modpack All the Mons (voir « Minecraft (All the Mons) », dans « Transfert »).
