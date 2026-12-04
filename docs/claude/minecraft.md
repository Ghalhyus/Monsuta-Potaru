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
  illisible). `ftbteams/player/…` n'est jamais envoyé (rien d'utile). Zip piégé : 20 000 entrées, 64 Mo décompressés au plus, taille annoncée vérifiée (`CopyAtMost`). Fichiers NBT piégés (`Nbt.Read`) : 32 Mo décompressés au plus (gzip lu par morceaux), un million de valeurs au plus
  par fichier ; `NbtCompound` indexé par nom (lecture linéaire même avec des centaines de milliers de noms) ; chaque boîte
  du PC cherchée une seule fois. Une forme inconnue de PKHeX n'entre pas dans le cache des formes (`FormIndex`).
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
- Seul « Dépôt / Retrait » modifie un monde sur le serveur (`StoredSaveService.ApplyServerWorldVersionAsync` : `Bundle()`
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

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`Services/Cobblemon/`, fiche `docs/claude/minecraft.md`. « Mes sauvegardes » (puis « Dépôt / Retrait ») accepte un monde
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
