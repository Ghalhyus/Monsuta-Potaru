# Qualité des tests

Suivi du score CRAP des méthodes et du test de mutation. Les parties entre balises `<!-- …:debut -->` et
`<!-- …:fin -->` sont réécrites par `outils\qualite-tests.cmd` ; le reste (cette introduction, la colonne « Notes » des
résultats, la section « Notes ») s'écrit à la main et reste tel quel.

- `outils\qualite-tests.cmd crap` : toute la suite avec la couverture (2 min environ, dans `%TEMP%`, hors de `bin`),
  puis ReportGenerator. Il réécrit le score CRAP, ajoute une ligne à l'historique, range la file d'attente des mutants,
  et le rapport complet est dans `coveragereport/index.html`.
- `outils\qualite-tests.cmd mutants <...\StrykerOutput\<date>\reports\mutation-report.json>` : après une passe de
  Stryker (lancée avec `--reporter json`, dans une copie du dépôt : `docs/claude/ci-cd.md`), une ligne par fichier muté
  dans les résultats, et la liste des survivants dans la console.

**Critères.** CRAP = complexité² × (1 − couverture des lignes)³ + complexité ; une méthode toute couverte vaut sa
complexité. Une méthode est **à risque** si son CRAP dépasse 30 en étant d'au moins 20 % au-dessus de sa complexité, ou
s'il dépasse 10 en valant au moins le double de sa complexité : il lui manque des tests. Au-dessus de 30 sans cela, elle
est seulement grande (grand `switch` de données, page Razor) : à découper, pas à tester davantage. Cible : 10. Code
écarté : migrations EF, code généré des `[GeneratedRegex]`.

**Score de mutation** = (tués + timeouts) / (tués + timeouts + survivants + non couverts), comme Stryker. Un timeout
compte comme tué mais vient souvent de la machine (lignes sans effet) : comparer mutant par mutant avec la passe
précédente avant de croire à un progrès. L'**empreinte** est celle du fichier source muté (fins de ligne ramenées à
LF) : quand le fichier change, la file d'attente le remet « à refaire ».

## Score CRAP

<!-- crap:debut -->
Passe du 2026-11-29 12:06, commit `01b9764 + modifications`, tests : 1639 / 1639. Rapport complet : `coveragereport/index.html`.

**3 531 méthodes**, 61 au-dessus de 30, 350 au-dessus de 10 ; **28 à risque**.

#### Méthodes à risque (28)

| Méthode | Fichier | CRAP | Complexité | Lignes couvertes |
|---|---|---:|---:|---:|
| `Chess.OnPieceOrEmptySquare` | [Components/Pages/Chess.razor](../MonsutaPotaru/Components/Pages/Chess.razor) | 58 | 20 | 54,5 % |
| `GtsService.Games` | [Services/GtsService.cs](../MonsutaPotaru/Services/GtsService.cs) | 49 | 20 | 58,3 % |
| `Chess.Highlight` | [Components/Pages/Chess.razor](../MonsutaPotaru/Components/Pages/Chess.razor) | 43 | 24 | 68,2 % |
| `PokemonSlot.BuildRenderTree` | [Components/Shared/PokemonSlot.razor](../MonsutaPotaru/Components/Shared/PokemonSlot.razor) | 43 | 34 | 80 % |
| `Gts.Failed` | [Components/Pages/Gts.razor](../MonsutaPotaru/Components/Pages/Gts.razor) | 42 | 6 | 0 % |
| `HideSeek.LeavingQuestion` | [Components/Pages/HideSeek.razor](../MonsutaPotaru/Components/Pages/HideSeek.razor) | 42 | 6 | 0 % |
| `HideSeek.NicknamedChanged` | [Components/Pages/HideSeek.razor](../MonsutaPotaru/Components/Pages/HideSeek.razor) | 42 | 6 | 0 % |
| `HideSeek.Quit` | [Components/Pages/HideSeek.razor](../MonsutaPotaru/Components/Pages/HideSeek.razor) | 42 | 6 | 0 % |
| `ItemTransferDialog.UnknownProblem` | [Components/Shared/ItemTransferDialog.razor](../MonsutaPotaru/Components/Shared/ItemTransferDialog.razor) | 42 | 6 | 0 % |
| `WorldFolderPicker.OnWorldChosen` | [Components/Shared/WorldFolderPicker.razor](../MonsutaPotaru/Components/Shared/WorldFolderPicker.razor) | 42 | 6 | 0 % |
| `CollectionFilterChips.Remove` | [Components/Shared/CollectionFilterChips.razor](../MonsutaPotaru/Components/Shared/CollectionFilterChips.razor) | 39 | 14 | 50 % |
| `Statistics.BuildRenderTree` | [Components/Pages/Statistics.razor](../MonsutaPotaru/Components/Pages/Statistics.razor) | 35 | 29 | 80,5 % |
| `Visibility.OnValidSubmitAsync` | [Components/Account/Pages/Manage/Visibility.razor](../MonsutaPotaru/Components/Account/Pages/Manage/Visibility.razor) | 31 | 16 | 61,5 % |
| `StoredSaveService.SlotTypeName` | [Services/StoredSaveService.cs](../MonsutaPotaru/Services/StoredSaveService.cs) | 30 | 5 | 0 % |
| `CollectionPicker.get_OrderLabel` | [Components/Shared/CollectionPicker.razor](../MonsutaPotaru/Components/Shared/CollectionPicker.razor) | 27 | 10 | 44,4 % |
| `Inventory.KindLabel` | [Components/Pages/Inventory.razor](../MonsutaPotaru/Components/Pages/Inventory.razor) | 25 | 9 | 41,7 % |
| `ParkLandscapes.Expansion` | [Services/ParkLandscapes.cs](../MonsutaPotaru/Services/ParkLandscapes.cs) | 24 | 8 | 36,4 % |
| `Bank.ShowResult` | [Components/Pages/Bank.razor](../MonsutaPotaru/Components/Pages/Bank.razor) | 22 | 8 | 40 % |
| `BattleHub.OnRefused` | [Services/Battle/BattleHub.cs](../MonsutaPotaru/Services/Battle/BattleHub.cs) | 20 | 4 | 0 % |
| `HideSeek.Copy` | [Components/Pages/HideSeek.razor](../MonsutaPotaru/Components/Pages/HideSeek.razor) | 20 | 4 | 0 % |
| `IdentityRevalidatingAuthenticationStateProvider.ValidateSecurityStampAsync` | [Components/Account/IdentityRevalidatingAuthenticationStateProvider.cs](../MonsutaPotaru/Components/Account/IdentityRevalidatingAuthenticationStateProvider.cs) | 20 | 4 | 0 % |
| `Inventory.SaveRows` | [Components/Pages/Inventory.razor](../MonsutaPotaru/Components/Pages/Inventory.razor) | 20 | 10 | 53,8 % |
| `ItemTransferDialog.NoneText` | [Components/Shared/ItemTransferDialog.razor](../MonsutaPotaru/Components/Shared/ItemTransferDialog.razor) | 20 | 4 | 0 % |
| `PokemonSlot.KeyDown` | [Components/Shared/PokemonSlot.razor](../MonsutaPotaru/Components/Shared/PokemonSlot.razor) | 20 | 4 | 0 % |
| `Chess.BeforeLeaving` | [Components/Pages/Chess.razor](../MonsutaPotaru/Components/Pages/Chess.razor) | 17 | 6 | 33,3 % |
| `Chess.ChooseTeam` | [Components/Pages/Chess.razor](../MonsutaPotaru/Components/Pages/Chess.razor) | 16 | 8 | 50 % |
| `TradePokemon.BuildRenderTree` | [Components/Shared/TradePokemon.razor](../MonsutaPotaru/Components/Shared/TradePokemon.razor) | 16 | 8 | 50 % |
| `HideSeek.BeforeLeaving` | [Components/Pages/HideSeek.razor](../MonsutaPotaru/Components/Pages/HideSeek.razor) | 12 | 6 | 44,4 % |

#### Grandes méthodes bien couvertes (48)

CRAP au-dessus de 30 mais proche de la complexité : c'est la taille qui pèse, pas le manque de tests (grands `switch` de données, pages Razor).

| Méthode | Fichier | CRAP | Complexité | Lignes couvertes |
|---|---|---:|---:|---:|
| `Ribbons.Has` | [Services/Ribbons.cs](../MonsutaPotaru/Services/Ribbons.cs) | 190 | 190 | 97,7 % |
| `CompletionFlags.Atom` | [Services/Completion/Completion.cs](../MonsutaPotaru/Services/Completion/Completion.cs) | 122 | 122 | 98 % |
| `LivingDexGames.Name` | [Services/LivingDexService.cs](../MonsutaPotaru/Services/LivingDexService.cs) | 114 | 114 | 100 % |
| `InventoryTransfer.BuildRenderTree` | [Components/Pages/InventoryTransfer.razor](../MonsutaPotaru/Components/Pages/InventoryTransfer.razor) | 110 | 110 | 97,5 % |
| `BattleView.ActivateText` | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | 96 | 96 | 100 % |
| `Park.BuildRenderTree` | [Components/Pages/Park.razor](../MonsutaPotaru/Components/Pages/Park.razor) | 96 | 96 | 100 % |
| `ItemTransferDialog.BuildRenderTree` | [Components/Shared/ItemTransferDialog.razor](../MonsutaPotaru/Components/Shared/ItemTransferDialog.razor) | 91 | 86 | 91,1 % |
| `BattleView.EndText` | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | 90 | 90 | 100 % |
| `LivingDexes.BuildRenderTree` | [Components/Pages/LivingDexes.razor](../MonsutaPotaru/Components/Pages/LivingDexes.razor) | 90 | 90 | 97,8 % |
| `CompletionPage.BuildRenderTree` | [Components/Pages/CompletionPage.razor](../MonsutaPotaru/Components/Pages/CompletionPage.razor) | 88 | 88 | 100 % |
| `Inventory.BuildRenderTree` | [Components/Pages/Inventory.razor](../MonsutaPotaru/Components/Pages/Inventory.razor) | 76 | 76 | 98 % |
| `BattleView.StartText` | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | 74 | 74 | 100 % |
| `HideSeek.Lobby` | [Components/Pages/HideSeek.razor](../MonsutaPotaru/Components/Pages/HideSeek.razor) | 74 | 74 | 98 % |
| `LivingDexGames.Forms` | [Services/LivingDexService.cs](../MonsutaPotaru/Services/LivingDexService.cs) | 74 | 74 | 100 % |
| `LivingDexGames.FormLabel` | [Services/LivingDexService.cs](../MonsutaPotaru/Services/LivingDexService.cs) | 72 | 72 | 100 % |
| `HideSeek.SettingsForm` | [Components/Pages/HideSeek.razor](../MonsutaPotaru/Components/Pages/HideSeek.razor) | 70 | 70 | 96,7 % |
| `LivingDexGames.FormSuffix` | [Services/LivingDexService.cs](../MonsutaPotaru/Services/LivingDexService.cs) | 70 | 70 | 95,8 % |
| `Saves.BuildRenderTree` | [Components/Pages/Saves.razor](../MonsutaPotaru/Components/Pages/Saves.razor) | 68 | 58 | 85,5 % |
| `BattleView.FighterText` | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | 66 | 66 | 100 % |
| `Breadcrumbs.For` | [Components/Layout/Breadcrumbs.cs](../MonsutaPotaru/Components/Layout/Breadcrumbs.cs) | 66 | 66 | 100 % |
| `BattleView.BattleLineText` | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | 60 | 60 | 100 % |
| `GlobalLivingDex.ShinyLocked` | [Services/GlobalLivingDex.cs](../MonsutaPotaru/Services/GlobalLivingDex.cs) | 60 | 60 | 100 % |
| `LivingDexPage.BuildRenderTree` | [Components/Pages/LivingDexPage.razor](../MonsutaPotaru/Components/Pages/LivingDexPage.razor) | 60 | 58 | 91,2 % |
| `Chess.BuildRenderTree` | [Components/Pages/Chess.razor](../MonsutaPotaru/Components/Pages/Chess.razor) | 56 | 56 | 100 % |
| `CompletionList.BuildRenderTree` | [Components/Pages/CompletionList.razor](../MonsutaPotaru/Components/Pages/CompletionList.razor) | 56 | 56 | 96,9 % |
| `CollectionFilterChips.BuildRenderTree` | [Components/Shared/CollectionFilterChips.razor](../MonsutaPotaru/Components/Shared/CollectionFilterChips.razor) | 55 | 55 | 94,9 % |
| `RibbonPage.BuildRenderTree` | [Components/Pages/RibbonPage.razor](../MonsutaPotaru/Components/Pages/RibbonPage.razor) | 54 | 54 | 97 % |
| `GlobalLivingDex.UltimateName` | [Services/GlobalLivingDex.cs](../MonsutaPotaru/Services/GlobalLivingDex.cs) | 50 | 50 | 100 % |
| `Friends.BuildRenderTree` | [Components/Pages/Friends.razor](../MonsutaPotaru/Components/Pages/Friends.razor) | 45 | 44 | 93,1 % |
| `BattleView.DamageText` | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | 40 | 40 | 100 % |
| `SortPreferences.ToJson` | [Services/SortPreferences.cs](../MonsutaPotaru/Services/SortPreferences.cs) | 40 | 40 | 100 % |
| `Collection.BuildRenderTree` | [Components/Pages/Collection.razor](../MonsutaPotaru/Components/Pages/Collection.razor) | 39 | 38 | 92,5 % |
| `Breadcrumbs.Account` | [Components/Layout/Breadcrumbs.cs](../MonsutaPotaru/Components/Layout/Breadcrumbs.cs) | 38 | 38 | 93,1 % |
| `ChessGame.Reaches` | [Services/Chess/ChessGame.cs](../MonsutaPotaru/Services/Chess/ChessGame.cs) | 38 | 38 | 95 % |
| `ArdoiseLayout.BuildRenderTree` | [Components/Layout/ArdoiseLayout.razor](../MonsutaPotaru/Components/Layout/ArdoiseLayout.razor) | 37 | 34 | 85,7 % |
| `ChessGame.Castles` | [Services/Chess/ChessGame.cs](../MonsutaPotaru/Services/Chess/ChessGame.cs) | 34 | 34 | 93,3 % |
| `CobblemonSave.ZipFromFolder` | [Services/Cobblemon/CobblemonSave.cs](../MonsutaPotaru/Services/Cobblemon/CobblemonSave.cs) | 34 | 34 | 100 % |
| `CompletionGames.For` | [Services/Completion/Completion.cs](../MonsutaPotaru/Services/Completion/Completion.cs) | 34 | 34 | 100 % |
| `RibbonList.BuildRenderTree` | [Components/Pages/RibbonList.razor](../MonsutaPotaru/Components/Pages/RibbonList.razor) | 34 | 34 | 94,3 % |
| `BattleView.FailText` | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | 32 | 32 | 100 % |
| `Block.BuildRenderTree` | [Components/Shared/Block.razor](../MonsutaPotaru/Components/Shared/Block.razor) | 32 | 32 | 100 % |
| `ChessGame.Play` | [Services/Chess/ChessGame.cs](../MonsutaPotaru/Services/Chess/ChessGame.cs) | 32 | 32 | 100 % |
| `GtsService.PrepareAsync` | [Services/GtsService.cs](../MonsutaPotaru/Services/GtsService.cs) | 32 | 32 | 96,7 % |
| `HideSeekSettings.get_Error` | [Services/HideSeek/HideSeekDraw.cs](../MonsutaPotaru/Services/HideSeek/HideSeekDraw.cs) | 32 | 32 | 100 % |
| `InventoryService.TransferItemsAsync` | [Services/InventoryService.cs](../MonsutaPotaru/Services/InventoryService.cs) | 32 | 32 | 96,3 % |
| `SyncService.DescribeForConsole` | [Services/SyncService.cs](../MonsutaPotaru/Services/SyncService.cs) | 32 | 32 | 100 % |
| `TradeService.PrepareAsync` | [Services/TradeService.cs](../MonsutaPotaru/Services/TradeService.cs) | 32 | 32 | 100 % |
| `Snbt.Word` | [Services/Cobblemon/Snbt.cs](../MonsutaPotaru/Services/Cobblemon/Snbt.cs) | 31 | 30 | 88,9 % |
<!-- crap:fin -->

### Historique

<!-- historique-crap:debut -->
| Date | Commit | Tests réussis | Méthodes | CRAP > 30 | CRAP > 10 | À risque | Pire |
|---|---|---|---:|---:|---:|---:|---|
| 2026-11-28 16:26 | `0c110d1 + modifications` | 1176 / 1176 | 3 522 | 66 | 354 | 38 | 480 (`BattleView.EndText`) |
| 2026-11-28 19:44 | `1c6b696 + modifications` | 1488 / 1488 | 3 522 | 62 | 349 | 29 | 190 (`Ribbons.Has`) |
| 2026-11-29 10:49 | `2b72425 + modifications` | 1612 / 1612 | 3 523 | 62 | 349 | 28 | 190 (`Ribbons.Has`) |
| 2026-11-29 12:06 | `01b9764 + modifications` | 1639 / 1639 | 3 531 | 61 | 350 | 28 | 190 (`Ribbons.Has`) |
<!-- historique-crap:fin -->

## Test de mutation

### File d'attente

Fichiers C# rangés par pire CRAP (Stryker ne mute pas les `.razor`), puis ceux déjà passés sans méthode au-dessus de 30
(dont `parc-modele.js`, par StrykerJS : `outils\stryker-js.cmd`).
Le statut vient de la dernière ligne des résultats pour ce fichier.

<!-- file-mutants:debut -->
| # | Fichier | Pire CRAP | CRAP > 30 | À risque | Statut |
|---:|---|---|---:|---:|---|
| 1 | [Services/Ribbons.cs](../MonsutaPotaru/Services/Ribbons.cs) | 190 (`Has`) | 1 | 0 | fait (2026-11-28, 98,7 %) |
| 2 | [Services/Completion/Completion.cs](../MonsutaPotaru/Services/Completion/Completion.cs) | 122 (`Atom`) | 2 | 0 | fait (2026-11-28, 95,1 %) |
| 3 | [Services/LivingDexService.cs](../MonsutaPotaru/Services/LivingDexService.cs) | 114 (`Name`) | 4 | 0 | à refaire, modifié depuis (2026-11-28, 86,2 %) |
| 4 | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | 96 (`ActivateText`) | 7 | 0 | fait (2026-11-28, 97,8 %) |
| 5 | [Components/Layout/Breadcrumbs.cs](../MonsutaPotaru/Components/Layout/Breadcrumbs.cs) | 66 (`For`) | 2 | 0 | à refaire, modifié depuis (2026-11-29, 100,0 %) |
| 6 | [Services/GlobalLivingDex.cs](../MonsutaPotaru/Services/GlobalLivingDex.cs) | 60 (`ShinyLocked`) | 2 | 0 | à refaire, modifié depuis (2026-11-29, 48,4 %) |
| 7 | [Services/GtsService.cs](../MonsutaPotaru/Services/GtsService.cs) | 49 (`Games`) | 2 | 1 | fait (2026-11-28, 82,0 %) |
| 8 | [Services/SortPreferences.cs](../MonsutaPotaru/Services/SortPreferences.cs) | 40 (`ToJson`) | 1 | 0 | à faire |
| 9 | [Services/Chess/ChessGame.cs](../MonsutaPotaru/Services/Chess/ChessGame.cs) | 38 (`Reaches`) | 3 | 0 | à faire |
| 10 | [Services/Cobblemon/CobblemonSave.cs](../MonsutaPotaru/Services/Cobblemon/CobblemonSave.cs) | 34 (`ZipFromFolder`) | 1 | 0 | à faire |
| 11 | [Services/HideSeek/HideSeekDraw.cs](../MonsutaPotaru/Services/HideSeek/HideSeekDraw.cs) | 32 (`get_Error`) | 1 | 0 | à faire |
| 12 | [Services/InventoryService.cs](../MonsutaPotaru/Services/InventoryService.cs) | 32 (`TransferItemsAsync`) | 1 | 0 | fait (2026-11-29, 90,8 %) |
| 13 | [Services/SyncService.cs](../MonsutaPotaru/Services/SyncService.cs) | 32 (`DescribeForConsole`) | 1 | 0 | fait (2026-11-29, 86,5 %) |
| 14 | [Services/TradeService.cs](../MonsutaPotaru/Services/TradeService.cs) | 32 (`PrepareAsync`) | 1 | 0 | fait (2026-11-29, 89,3 %) |
| 15 | [Services/Cobblemon/Snbt.cs](../MonsutaPotaru/Services/Cobblemon/Snbt.cs) | 31 (`Word`) | 1 | 0 | à faire |
| 16 | [Services/StoredSaveService.cs](../MonsutaPotaru/Services/StoredSaveService.cs) | 30 (`SlotTypeName`) | 0 | 1 | à faire |
| 17 | [Services/Battle/BattleHub.cs](../MonsutaPotaru/Services/Battle/BattleHub.cs) | 26 (`Tick`) | 0 | 1 | à faire |
| 18 | [Services/ParkLandscapes.cs](../MonsutaPotaru/Services/ParkLandscapes.cs) | 24 (`Expansion`) | 0 | 1 | à refaire, sans empreinte (2026-11-26, —) |
| 19 | [Components/Account/IdentityRevalidatingAuthenticationStateProvider.cs](../MonsutaPotaru/Components/Account/IdentityRevalidatingAuthenticationStateProvider.cs) | 20 (`ValidateSecurityStampAsync`) | 0 | 1 | à faire |
| 20 | [Data/GtsPokemon.cs](../MonsutaPotaru/Data/GtsPokemon.cs) | — | 0 | 0 | fait (2026-11-28, 0,0 %) |
| 21 | [Services/CollectionCapacity.cs](../MonsutaPotaru/Services/CollectionCapacity.cs) | — | 0 | 0 | fait (2026-11-28, 62,5 %) |
| 22 | [Services/ParkHabitats.cs](../MonsutaPotaru/Services/ParkHabitats.cs) | — | 0 | 0 | à refaire, sans empreinte (2026-11-26, —) |
| 23 | [Services/ParkService.cs](../MonsutaPotaru/Services/ParkService.cs) | — | 0 | 0 | à refaire, sans empreinte (2026-11-26, 89,3 %) |
| 24 | [Services/SaveBag.cs](../MonsutaPotaru/Services/SaveBag.cs) | — | 0 | 0 | à refaire, sans empreinte (2026-11-26, 79,5 %) |
| 25 | [wwwroot/js/parc-modele.js](../MonsutaPotaru/wwwroot/js/parc-modele.js) | — | 0 | 0 | à refaire, modifié depuis (2026-11-28, 75,9 %) |
<!-- file-mutants:fin -->

### Résultats

Les passes du 2026-11-25 et du 2026-11-26 sont reprises des fiches (`ci-cd.md`, `inventaire.md`, `parc.md`) : leurs
rapports n'ont pas été gardés, d'où les comptes et empreintes manquants.

<!-- resultats-mutants:debut -->
| Date | Fichier | Tests | Score | Tués | Survivants | Non couverts | Timeouts | Empreinte | Notes |
|---|---|---|---:|---:|---:|---:|---:|---|---|
| 2026-11-25 | [Services/CollectionCapacity.cs](../MonsutaPotaru/Services/CollectionCapacity.cs) | toute la suite | 67,5 % | — | 10 | 3 | — | — | 37 mutants ; non couverts : `IsFull`, `Exceeds` quand le total ne change pas, message de `SaveFullMessage` pour une nouvelle version d'une sauvegarde déjà stockée |
| 2026-11-26 | [Services/InventoryService.cs](../MonsutaPotaru/Services/InventoryService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Inventory` | 63,5 % | — | — | — | 1 | — | 1re passe ; non couverts de `BuyCollectionSlotsAsync` dus au filtre (testé dans `CollectionCapacityTests`) |
| 2026-11-26 | [Services/SaveBag.cs](../MonsutaPotaru/Services/SaveBag.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Inventory` | 76,0 % | — | — | — | — | — | 1re passe |
| 2026-11-26 | [Services/InventoryService.cs](../MonsutaPotaru/Services/InventoryService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Inventory` | 71,7 % | — | — | — | 43 | — | 2e passe, après les tests ajoutés ; 80,1 % sans `BuyCollectionSlotsAsync` ; survivants laissés exprès : voir `inventaire.md`, « Tester » |
| 2026-11-26 | [Services/SaveBag.cs](../MonsutaPotaru/Services/SaveBag.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Inventory` | 79,5 % | — | — | — | — | — | 2e passe ; tables des CT de Noir / Blanc, Rubis Oméga, Let's Go, Légendes Z-A non vérifiées |
| 2026-11-26 | [Services/ParkService.cs](../MonsutaPotaru/Services/ParkService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Park` | 81,9 % | — | — | — | — | — | 1re passe |
| 2026-11-26 | [Services/ParkService.cs](../MonsutaPotaru/Services/ParkService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Park` | 89,3 % | — | — | — | — | — | 2e passe, avant que les messages des refus faute d'argent soient vérifiés en entier ; voir `parc.md`, « Tests automatiques » |
| 2026-11-26 | [Services/ParkHabitats.cs](../MonsutaPotaru/Services/ParkHabitats.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Park` | — | — | — | — | — | — | score du fichier non noté ; les trois fichiers du parc : 72,9 % puis 77,5 % ; survivants sans intérêt : textes et couleurs |
| 2026-11-26 | [Services/ParkLandscapes.cs](../MonsutaPotaru/Services/ParkLandscapes.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Park` | — | — | — | — | — | — | score du fichier non noté (voir la ligne au-dessus) ; survivants sans intérêt : textes et couleurs |
| 2026-11-28 | [Services/CollectionCapacity.cs](../MonsutaPotaru/Services/CollectionCapacity.cs) | `FullyQualifiedName~CollectionCapacity` | 62,5 % | 25 | 10 | 5 | 0 | `fc6437776a` | essai du script ; seuls les tests de `CollectionCapacity` (passe du 25 : toute la suite), d'où 2 non couverts de plus ; restent `IsFull` (l. 11), le filtre du propriétaire (l. 38), les messages de `SaveFullMessage` (l. 61-72) |
| 2026-11-28 | [wwwroot/js/parc-modele.js](../MonsutaPotaru/wwwroot/js/parc-modele.js) | `parc-modele.test.mjs (node:test)` | 75,9 % | 521 | 184 | 4 | 72 | `b76b35943d` | |
| 2026-11-28 | [Data/GtsPokemon.cs](../MonsutaPotaru/Data/GtsPokemon.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Gts\|FullyQualifiedName~MonsutaPotaru.Tests.StoredWorld\|FullyQualifiedName~MonsutaPotaru.Tests.Cobblemon` | 0,0 % | 0 | 6 | 0 | 0 | `7982a6f14b` | valeurs par défaut (`= ""`) des colonnes, toujours remplies avant l'écriture : équivalents |
| 2026-11-28 | [Services/GtsService.cs](../MonsutaPotaru/Services/GtsService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Gts\|FullyQualifiedName~MonsutaPotaru.Tests.StoredWorld\|FullyQualifiedName~MonsutaPotaru.Tests.Cobblemon` | 61,7 % | 293 | 116 | 90 | 39 | `898f30f8a2` | avant |
| 2026-11-28 | [Services/GtsService.cs](../MonsutaPotaru/Services/GtsService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Gts\|FullyQualifiedName~MonsutaPotaru.Tests.StoredWorld\|FullyQualifiedName~MonsutaPotaru.Tests.Cobblemon` | 82,0 % | 440 | 47 | 50 | 1 | `898f30f8a2` | après ; restent : textes et journalisation, sprites (`♀`, chromatique) des vues, bornes de l'heure d'expiration (`<` / `<=` à la milliseconde), égalités d'ordre (`ThenBy` sur l'id), mutants équivalents (bornes des boucles sur les cases, tables de `PersonalOf`, `??` de `MaxSpeciesID`, clone d'un Pokémon déjà au bon format), cases protégées (aucun jeu testé n'en a), conflits de concurrence (`TrySaveAsync` faux, non provoqués), `GtsExpiry` ; voir `multijoueurs.md`, « GTS » |
| 2026-11-28 | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Battle` | 23,1 % | 166 | 443 | 123 | 4 | `3630a6c0ec` | avant ; seuls tests : 25 combats au hasard (« aucune ligne non traduite »), aucune phrase ni état du terrain vérifiés ; 32 min sur 10 cœurs |
| 2026-11-28 | [Services/Battle/BattleView.cs](../MonsutaPotaru/Services/Battle/BattleView.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Battle` | 97,8 % | 717 | 13 | 3 | 3 | `3630a6c0ec` | après (`BattleViewTests`, 303 cas sans le simulateur) ; restent, tous équivalents ou inaccessibles : bras de `StatusText` (`brn`, `frz`, `psn`, `tox`) et `("", "")` de `HealText` qui donnent la même phrase que le cas par défaut, valeurs de `Effect(null)`, `SideOf` / `De` / `Capital` / `colon <= 0` sur un texte vide, `^=` de Balance (deux lignes au plus), `?? ""` sans `[of]` (Showdown le donne toujours) ; 27 min sur 10 cœurs ; voir `combats.md`, « Tests » |
| 2026-11-28 | [Services/Ribbons.cs](../MonsutaPotaru/Services/Ribbons.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Ribbon\|FullyQualifiedName~MonsutaPotaru.Tests.Statistics\|FullyQualifiedName~MonsutaPotaru.Tests.CompletionGen4Tests` | 91,4 % | 363 | 33 | 1 | 0 | `7ccd2cce61` |  avant ; noms des rubans des souvenirs non lus, Owned de Souvenir Combat, détail des souvenirs en 1re / 2e génération, Grâce et Intelligence à 0 dans le test, `Holds` jamais testé seul |
| 2026-11-28 | [Services/Ribbons.cs](../MonsutaPotaru/Services/Ribbons.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Ribbon\|FullyQualifiedName~MonsutaPotaru.Tests.Statistics\|FullyQualifiedName~MonsutaPotaru.Tests.CompletionGen4Tests` | 98,7 % | 392 | 4 | 1 | 0 | `7ccd2cce61` |  après ; restent, équivalents : `Any` / `All` de `PartsUnknown` (détail tout connu ou tout inconnu), `pk is null` de `Read` (`MemoryCounts(null)` vaut aussi 0), `First` / `FirstOrDefault` (la catégorie existe toujours), message de l'exception d'une clé inconnue (non couvert) ; le rang « Normal » de Sinnoh (l. 183) est vérifié depuis, après la passe |
| 2026-11-28 | [Services/Completion/Completion.cs](../MonsutaPotaru/Services/Completion/Completion.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Completion\|FullyQualifiedName~MonsutaPotaru.Tests.AllTheMonsCompletion\|FullyQualifiedName~MonsutaPotaru.Tests.Statistics\|FullyQualifiedName~MonsutaPotaru.Tests.SortPreferences` | 87,1 % | 230 | 23 | 11 | 0 | `284ea3fea0` | avant ; jamais vérifiés : conditions à plusieurs atomes (« + »), mode Super du Métro et de l'Arbre de Combat, Zarbi chromatiques et statues de DÉ/PS, fin des listes d'Écarlate / Violet et clés marquées 0, objet caché d'Épée « qui reviendra » (état 2), part des sections (« un quart »…), base du pourcentage, titre « Pokédex » ; 6 min sur 10 cœurs |
| 2026-11-28 | [Services/Completion/Completion.cs](../MonsutaPotaru/Services/Completion/Completion.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Completion\|FullyQualifiedName~MonsutaPotaru.Tests.AllTheMonsCompletion\|FullyQualifiedName~MonsutaPotaru.Tests.Statistics\|FullyQualifiedName~MonsutaPotaru.Tests.SortPreferences` | 95,1 % | 251 | 5 | 8 | 0 | `284ea3fea0` | après ; restent : équivalents (`>>>` au lieu de `>>` sur des valeurs positives : octet, badges, tampons ; `Count >= 1` : aucune table n'a `Count: 1` ; œufs comptés pour les rubans : un œuf n'en porte pas), messages des exceptions (conditions et champs inconnus, sauvegarde sans badges, drapeaux, variables, blocs ou Super Training : les tests des tables l'empêchent), bloc 0x28E475DE absent (sauvegarde d'avant la version 2.0.2 : PKHeX ne réécrit pas une sauvegarde vierge sans lui, aucune vraie sauvegarde) ; voir `completion.md`, « Tester » |
| 2026-11-28 | [Services/LivingDexService.cs](../MonsutaPotaru/Services/LivingDexService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.LivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.ShinyLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.GlobalLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.AllTheMonsLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.Statistics\|FullyQualifiedName~MonsutaPotaru.Tests.SaveVersion\|FullyQualifiedName~MonsutaPotaru.Tests.Completion\|FullyQualifiedName~MonsutaPotaru.Tests.StoredWorld` | 80,2 % | 633 | 144 | 14 | 6 | `ecb078a6e1` | avant ; jamais vérifiés : filtres par compte (sauvegardes proposées à la création, Pokémon d'une autre sauvegarde comptés, global d'un autre joueur), `Ok` des refus, libellés des sauvegardes (privé et public), ordre des exemplaires (position, dépôt), formes du global lues dans les octets (Gigamax, Méga-Rayquaza, Méga par la gemme tenue, décorations de Charmilly), gemme tenue par une autre espèce, Gigamax de Pikachu, numéros des Pokédex du DLC d'Épée / Bouclier, noms des jeux, jaquettes, quelques noms de formes ; 21 min sur 10 cœurs |
| 2026-11-28 | [Services/LivingDexService.cs](../MonsutaPotaru/Services/LivingDexService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.LivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.ShinyLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.GlobalLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.AllTheMonsLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.Statistics\|FullyQualifiedName~MonsutaPotaru.Tests.SaveVersion\|FullyQualifiedName~MonsutaPotaru.Tests.Completion\|FullyQualifiedName~MonsutaPotaru.Tests.StoredWorld` | 86,2 % | 675 | 98 | 12 | 12 | `ecb078a6e1` | après ; restent : 48 chaînes de la liste statique `All` (noms, jaquettes, dossiers de sprites : Stryker ne voit pas les mutants d'un champ statique, déjà initialisé ; vérifiés à la main, le test échoue), équivalents (`GetStrings("")` = anglais, `First` / `Single` qui trouvent toujours, bornes et gardes jamais atteintes, `AnyForm` des cases Méga, `<=` de Pikachu Cosplayeur déjà couvert par `==`, ordre de `ProgressAsync` (moyennes), octets lus pour tous, sac relu, `Except` d'une liste vide, `Count >= 0` du sac), Écarlate / Violet proposés (`Generation < 9` : aucune sauvegarde lisible), sprites (suffixes, `female`, images d'All the Mons), journalisation, conflits de concurrence ; voir `living-dex.md`, « Tests » |
| 2026-11-29 | [Services/SyncService.cs](../MonsutaPotaru/Services/SyncService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.SyncService\|FullyQualifiedName~MonsutaPotaru.Tests.SiteTests.SyncApi\|FullyQualifiedName~MonsutaPotaru.Tests.AccountPagesTests.Sync3ds` | 63,5 % | 146 | 54 | 30 | 0 | `03438bb886` | avant ; jamais vérifiés : variantes de `DescribeForConsole` (Platine, Blanc, Blanc 2, Jaune, versions japonaises et coréennes, numéros de version hors DS et Game Boy), codes encore valables des autres joueurs effacés par un nouveau code, code expiré pas consommé, ordre des consoles et des emplacements, emplacement noté sur une autre partie du compte ou repris à une autre console, clés vides, trop longues ou avec un caractère de contrôle, mondes Minecraft envoyés à la console, messages exacts (liaison, envoi, comparaison avec et sans modification par le site), extensions de 10 caractères ou plus ; 5 min 30 sur 10 cœurs |
| 2026-11-29 | [Services/SyncService.cs](../MonsutaPotaru/Services/SyncService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.SyncService\|FullyQualifiedName~MonsutaPotaru.Tests.SiteTests.SyncApi\|FullyQualifiedName~MonsutaPotaru.Tests.AccountPagesTests.Sync3ds` | 86,5 % | 199 | 22 | 9 | 0 | `03438bb886` | après ; restent : équivalents (bornes `<` / `<=` des expirations à la milliseconde, boucle des essais qui rend dès le premier, `Version - 1` : le jeton de concurrence n'a qu'à changer, `||` de l'emplacement : SQLite renvoie d'abord la ligne de l'empreinte, nom donné à `TryRead` sans extension, `Capitalize` d'un texte jamais vide, `<` de `CleanFileName` qui coupe au même endroit), code déjà donné (collision, 31⁸ codes : impossible à provoquer sans tirage injecté), sauvegarde stockée illisible (`("autre", "")`), journalisation ; 4 min 30 sur 8 cœurs ; voir `synchronisation-3ds.md`, « Tests » |
| 2026-11-29 | [Components/Layout/Breadcrumbs.cs](../MonsutaPotaru/Components/Layout/Breadcrumbs.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Breadcrumbs\|FullyQualifiedName~MonsutaPotaru.Tests.ArdoiseLayout` | 83,7 % | 118 | 13 | 10 | 0 | `4ce6c07ea4` | avant ; jamais vérifiés : pages du compte (Inscription, Choix du pseudo, Accès refusé, Adresse mail, Mot de passe, Visibilité, Données personnelles), « Administration », collection et living dex d'un joueur sans détail, liens vers « Mon compte » et « Données personnelles », lien de la complétion d'un joueur, adresse absente, `mini-jeux` seul (plantage avec `>=` ou `\|\|`) ; 3 min sur 8 cœurs |
| 2026-11-29 | [Components/Layout/Breadcrumbs.cs](../MonsutaPotaru/Components/Layout/Breadcrumbs.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Breadcrumbs\|FullyQualifiedName~MonsutaPotaru.Tests.ArdoiseLayout` | 100,0 % | 141 | 0 | 0 | 0 | `4ce6c07ea4` | après ; rien ne reste ; le problème SonarCloud S3220 de la l. 23 (`Split('?', '#')`) n'est pas un bug : l'ancre est bien coupée (test `statistiques#haut`) ; 2 min 30 sur 8 cœurs |
| 2026-11-29 | [Services/GlobalLivingDex.cs](../MonsutaPotaru/Services/GlobalLivingDex.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.GlobalLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.AllTheMonsLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.ShinyLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.LivingDexService\|FullyQualifiedName~MonsutaPotaru.Tests.LivingDexPages\|FullyQualifiedName~MonsutaPotaru.Tests.StatisticsService` | 55,1 % | 189 | 143 | 11 | 0 | `6276c71c60` | avant ; jamais vérifiés en appel direct : `ShinyLocked`, `FormKey` d'une forme sans nom, `CompleteKey` (Zygarde avec Rassemblement, clé de Minecraft), `Sprite`, `Note` (exemplaire de plus, forme ou sexe imposés), `Assign` (case de forme exacte laissée vide, Pokémon de Minecraft de forme par défaut) ; les cases (`Lazy`) et les tableaux statiques ne sont calculés qu'une fois par processus : Stryker ne voit leurs mutants que par hasard ; 6 min 30 sur 10 cœurs |
| 2026-11-29 | [Services/GlobalLivingDex.cs](../MonsutaPotaru/Services/GlobalLivingDex.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.GlobalLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.AllTheMonsLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.ShinyLivingDex\|FullyQualifiedName~MonsutaPotaru.Tests.LivingDexService\|FullyQualifiedName~MonsutaPotaru.Tests.LivingDexPages\|FullyQualifiedName~MonsutaPotaru.Tests.StatisticsService` | 48,4 % | 166 | 176 | 1 | 0 | `6276c71c60` | après ; score trompeur (baisse) : 37 mutants du code appelé à chaque fois tués en plus, 60 des `Lazy` tués « avant » par hasard (calcul fait sous le mutant) et plus maintenant ; 25 mutants des `Lazy`, des tableaux statiques et des règles de `ShinyLocked` (l. 49 à 356) vérifiés à la main dans la copie : tous tués ; restent, équivalents : `female` des images de Méga et des formes de combat (l. 370-373, forme montrée jamais 0), `FrenchForm` hors de la liste (l. 170, jamais atteint) ; 6 min 30 sur 10 cœurs ; voir `living-dex.md`, « Tests » |
| 2026-11-29 | [Services/TradeService.cs](../MonsutaPotaru/Services/TradeService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Trade\|FullyQualifiedName~MonsutaPotaru.Tests.InternalTrade\|FullyQualifiedName~MonsutaPotaru.Tests.Gts\|FullyQualifiedName~MonsutaPotaru.Tests.StatisticsPage` | 70,4 % | 196 | 67 | 16 | 1 | `a72dabca13` | avant ; jamais vérifiés : copies de sécurité de l'échange, conflit de concurrence (sauvegarde modifiée ailleurs), messages exacts (refus et réussite, surnom « Bob (Salamèche) », « un œuf », « ton ami » sans pseudo), case vide donnée en échange, sauvegarde d'un autre compte du premier côté, emplacement et affichage des œufs dans les listes, œuf reçu à la place d'un Pokémon de l'équipe quand il en reste un autre, œuf envoyé par la première sauvegarde (échange interne), Escargaume contre Carabing, talent et stats après l'évolution, mondes Minecraft dans l'échange interne, Mew par le Time Capsule, Pokémon de 2e génération vers Rouge, partenaires distincts des statistiques ; 5 min sur 10 cœurs |
| 2026-11-29 | [Services/TradeService.cs](../MonsutaPotaru/Services/TradeService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Trade\|FullyQualifiedName~MonsutaPotaru.Tests.InternalTrade\|FullyQualifiedName~MonsutaPotaru.Tests.Gts\|FullyQualifiedName~MonsutaPotaru.Tests.StatisticsPage` | 89,3 % | 250 | 26 | 4 | 0 | `a72dabca13` | après ; case vide donnée par le premier côté (l. 368) ajoutée depuis et vérifiée à la main dans la copie : tué (avec le mutant, l'échange d'une case vide contre un Pokémon réussit) ; restent, équivalents : bornes de `Get` (l. 245-247 : une case vide ou hors de la sauvegarde est refusée plus loin par `Species > 0` et l'empreinte, sans plantage), bornes des boucles sur l'équipe et les boîtes (l. 227-234, 272, et `>= 0` de la l. 274 : une case de l'équipe n'est jamais vide), `Move >= MaxMoveID` (l. 260 : Lutte, 165, qu'aucun Pokémon ne connaît), `IsCompatiblePKM` (l. 262 : ne refuse rien de plus dans les jeux pris en charge, essayé avec un objet de Noire 2 et Kyurem Blanc vers Noir), « Œuf » (l. 217 : `PokemonInfo` le donne déjà), Pierre Stase de la 1re génération (l. 281 : pas d'objet tenu), `Format > 3` (l. 324 : en 3e génération le talent se déduit de l'espèce), `>>>` (l. 325, valeur positive) ; journalisation (l. 449-450, 492-493) ; 5 min sur 10 cœurs ; voir `multijoueurs.md`, « Échanges » |
| 2026-11-29 | [Services/InventoryService.cs](../MonsutaPotaru/Services/InventoryService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Inventory\|FullyQualifiedName~MonsutaPotaru.Tests.CollectionCapacity\|FullyQualifiedName~MonsutaPotaru.Tests.BankPage\|FullyQualifiedName~MonsutaPotaru.Tests.ParkService\|FullyQualifiedName~MonsutaPotaru.Tests.StoredWorld\|FullyQualifiedName~MonsutaPotaru.Tests.SyncService\|FullyQualifiedName~MonsutaPotaru.Tests.StatisticsPage` | 76,4 % | 276 | 63 | 27 | 15 | `148b558e8e` || avant ; jamais vérifiés : achat d'emplacements (prix exact, porte-monnaie et limite d'un autre joueur, messages de refus au singulier et au pluriel, 100 000 lots au plus), messages des réussites (retrait d'argent, transfert), sauvegarde illisible (retraits, listes, transfert), conflits de concurrence du retrait d'argent et du transfert, copies de sécurité du dépôt et du transfert, quantité négative pour le PC seulement, 0 pour le PC d'un jeu sans PC, réception seule dans le PC d'un jeu sans PC, solde du journal (celui d'un autre joueur), ordre des sources et des lignes de même heure, textes du journal (« PC : » vide, « Reçu : » vide, « (sac) » / « (PC) »), PC d'une sauvegarde sans PC (`ItemsIn`, `CapacityIn`, `PcCapacity`), nom du fichier d'une ligne du journal ; 6 min sur 10 cœurs |
| 2026-11-29 | [Services/InventoryService.cs](../MonsutaPotaru/Services/InventoryService.cs) | `FullyQualifiedName~MonsutaPotaru.Tests.Inventory\|FullyQualifiedName~MonsutaPotaru.Tests.CollectionCapacity\|FullyQualifiedName~MonsutaPotaru.Tests.BankPage\|FullyQualifiedName~MonsutaPotaru.Tests.ParkService\|FullyQualifiedName~MonsutaPotaru.Tests.StoredWorld\|FullyQualifiedName~MonsutaPotaru.Tests.SyncService\|FullyQualifiedName~MonsutaPotaru.Tests.StatisticsPage` | 90,8 % | 346 | 18 | 17 | 0 | `148b558e8e` || après ; textes des onglets vides (l. 81-85, champ statique `ItemCategories.All` : Stryker ne les voit pas) testés depuis par `InventoryPageTests.Storage_EmptyInternalInventory_SaysWhereToGetEachKindOfItem` et vérifiés à la main dans la copie : les quatre tués ; restent : relectures qui n'échouent avec aucun jeu pris en charge (l. 211-212, 323, 536, 580, 615 : argent ou sac relus autrement qu'écrits), `Count >= 0` sur des listes déjà sans zéro (l. 245 : une ligne à 0 est effacée au dépôt ; l. 594, 596 : `Add` ne garde que des quantités positives), tri sans casse des capacités (l. 434 : noms tous en majuscule initiale, clé vide hors CT), `Version--` (l. 645 : le jeton change quand même), journalisation ; 3 min 30 sur 10 cœurs ; voir `inventaire.md`, « Tester » |
<!-- resultats-mutants:fin -->

## Notes

- Un test a échoué une fois sous couverture le 2026-11-28 (1175 / 1176) puis est passé sans elle : test instable, à
  identifier (le `.trx` est gardé depuis : la ligne de l'historique nomme le test).
