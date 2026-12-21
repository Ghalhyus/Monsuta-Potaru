# Pièges de PKHeX (sauvegardes, Pokémon)

Pour les sacs, objets et CT : `inventaire.md`.

- PKHeX 26 (C# 14) a des **propriétés d'extension** : `result.IsSuccess`, `context.IsValid`, sans parenthèses.
- Octets d'un Pokémon au format des boîtes : `BankService.StoredData(pk)` (`DecryptedBoxData` n'existe plus).
- PKHeX **écrit dans le tableau d'octets qu'on lui donne** : lui passer `data.ToArray()` quand l'original doit rester intact.
- Dans les tests : `SaveUtil.TryGetSaveFile` (les méthodes internes de PKHeX ne sont pas visibles).
- Sauvegardes créées vides :
  - 3e et 4e génération (`new SAV3E()`, `new SAV4Pt()`) : `Write()` plante. Tester en mémoire, ou partir d'un fichier brut
    valide (voir `CreatePlatinumSave`) ;
  - 1re et 2e génération (`new SAV1(...)`, `new SAV2(...)`) : **pas reconnues** par `SaveUtil` une fois écrites. Tester en
    mémoire (relire `sav.Inventory`), ou partir d'une vraie sauvegarde (`Sauvegardes/rouge.sav`, voir
    `InventoryServiceTests.RedFile`) ;
  - Let's Go, Légendes Arceus, Écarlate / Violet : voir `living-dex.md`.
  - Soleil / Lune (`new SAV7SM()`) : écrite, **pas reconnue** par `SaveUtil` (« Fichier non reconnu ») : la marque `BEEF`
    (0x42454546) de son bloc d'en-têtes manque. L'écrire à la main, 0x1F0 octets avant la fin : `SwitchSaves.Sun()`
    (2026-12-10), qui règle aussi la console sur l'Europe et le pays sur la France (sinon ses Pokémon sont
    `GeoHardwareInvalid`).
- Après une mise à jour de PKHeX.Core : relancer `outils/images.py` (nouvelles espèces, voir `images.md`).
- **Compatibilité d'un Pokémon avec un jeu** (`SaveSession.PrepareFor`, retraits et GTS) : `SaveFile.EvaluateCompatibility`
  répond en anglais et ne voit pas une espèce **absente du jeu** dont le numéro existe (dès la 8e génération : Plumeline,
  Flabébé dans Épée / Bouclier) ; sa forme de base passait, les autres donnaient « Form Count is out of range ».
  `SaveSession.Incompatibilities` refait ses contrôles en français et ajoute `Personal.IsPresentInGame(espèce, 0)`. La
  présence d'une **forme** (`IsPresentInGame(espèce, forme)`) n'est vérifiée que dès la 8e génération : avant, la table
  marque absents à tort les motifs d'événement de Prismillon (18, 19) et l'Arceus « ??? » de la 4e. Une espèce absente
  de Let's Go ou de Légendes Arceus est déjà refusée à la conversion (`IncompatibleSpecies`) ; un retrait PK7 → PK8
  dont l'objet tenu est inconnu du jeu est refusé (`GenerationTransfer.Complete`). Garde-fou : `RealSavesTests.EveryPokemonOfTheGame_CanGoBackIntoIt`.
- **Tout Pokémon d'une autre génération vers la 3G : PKHeX ne rend jamais la main** (`EntityConverter.ConvertToType`
  vers PK3 depuis PK1 et PK2, vérifié le 2026-12-10 sur 26.10.18, et depuis PK4, PK5, PK6, PK7, PB7, PK8, PA8, PB8 et
  PK9, vérifié le 2026-12-18 : un Insolourdo de la 7G du stockage interne figeait « Transfert » dès l'ouverture d'une
  sauvegarde d'Émeraude ; seuls CK3 et XK3 y vont ; test `Gen2TransferTests.NewerPokemon_TowardGen3_AreRefusedWithoutHanging`).
  PK4 → PK3 est fait par le site (`Gen4Transfer`, 2026-12-19), comme PK5 → PK4 (`Gen5Transfer`) et PK5 → PK3 (les deux à la suite).
  PK6 → PK5 : `NoTransferRoute`, fait par le site (`Gen6Transfer`, 2026-12-20), comme PK6 → PK4 (puis `Gen5Transfer`) et PK6 → PK3 (puis `Gen4Transfer`). PK5 → PK6 met la constante de chiffrement au PID
  d'origine, inverse le bit 31 du PID si l'écart avec le dresseur va de 8 à 15, remplace les rubans de concours et de combat par
  leur nombre (`RibbonCountMemoryContest`, sans poser `HasContestMemoryRibbon`), perd `NSparkle`, et donne Tête de Roc aux
  Bargantua bleus qui ont Téméraire dans Noire / Blanche (légal en 5G). Noms : PK5 10 et 7 lettres, PK6 12 et 12, coupés sans
  erreur à l'écriture. EV : 252 au plus dès la 6G (`MaxEV`), 255 avant, non vérifié à l'écriture.
  `PK4.Nature` se lit dans le PID : l'écrire ne change rien, sans erreur. `PK4.Ball` ne garde une Ball d'HeartGold / SoulSilver que
  si `Version` (posée avant) est l'un des deux.
  Un PK3 a ses pièges : `Language` se pose **avant** les noms (il décide de leur alphabet), `IsNicknamed` se lit sur le nom,
  `Form` ne s'écrit pas (Zarbi : lettre du PID ; Deoxys : toujours 0), `Ball` n'a que 4 bits (24 devient 8).
  D'un PK1 ou d'un PK2 : vers CK3, XK3, PK4, BK4, PK5, PK6 : `NoTransferRoute` tout de suite ;
  vers PK7 et après : réussi, comme la Console virtuelle). Ne jamais l'appeler directement : passer par
  `GenerationTransfer.Convert`, qui fait PK2 → PK3 à PK9, PB7, PB8 et PA8 lui-même (`Gen2Transfer`, règles du site) et
  refuse le reste. PK7 → PK8 garde les attaques retirées d'Épée (Poursuite, Retour : `MoveInfo.IsDummiedMove`), PK7 →
  PB8 et PA8 remplacent toutes les attaques ; PA8 refuse une espèce absente de Hisui (`IncompatibleSpecies`). PK3 → PK4 (Parc des Amis) et PK4 → PK5 (Poké Fret)
  remettent le bonheur à la valeur de base de l'espèce, notent leur lieu (55, 30001) et retirent les CS ; PK5 → PK6
  (Poké Transporter) met un dresseur « PKHeX », un pays et une région à lui. En 5G, le talent (`AbilityNumber`) se lit
  dans le bit 16 du PID, pas dans le bit 0. En 6G, un PID est chromatique si l'écart avec le dresseur est sous 16 (8
  avant). Garde-fou : `Gen2TransferTests.GameBoyPokemon_TowardGen3_AnswerWithoutHanging`.
  Autres pièges de la 2G : un PK2 n'a pas de langue (0, ou devinée d'après un nom d'espèce : « PIKACHU » → anglais), une
  sauvegarde de 3G lue depuis ses octets non plus (`Language` à 0 : ses Pokémon, si), `PK2.Korean` se lit dans le premier
  octet du nom du dresseur, et une `SAV2` de Cristal vide écrite par PKHeX n'est pas reconnue par `SaveUtil`.
- **Conversion vers un jeu relié à HOME** (`EntityConverter`, vérifié le 2026-12-06 sur PKHeX 26.10.18) : elle **retire
  toujours l'objet tenu** (PB8 / PK8 / PA8 → PK9, mais aussi PK7 → PK8), et ne pose pas de **traceur HOME** : PKHeX juge
  alors illégal un Pokémon légal (`TransferTrackerMissing`, plus `TransferHandlerFlagRequired` tant qu'il n'est pas rangé
  dans une sauvegarde : `SetBoxSlotAtIndex` note le dresseur actuel). Pour 8G → Écarlate / Violet, `GenerationTransfer`
  pose le traceur et remet l'objet (voir `collection.md`, « Transfert entre générations ») ; de même pour 7G → 8G
  et 7G → 9G (PK7 / PB7 → PK8, PB8, PA8, PK9, depuis le 2026-12-06). Ses **attaques** ne suivent pas de règle régulière : parfois seules les
  interdites partent (Rongourmand), parfois tout le jeu est remplacé par les dernières attaques apprises par niveau, même
  valides (Pikachu d'Épée perdait Vive-Attaque). `GenerationTransfer.KeepMoves` remet toutes celles qui existent dans le
  jeu (2026-12-20). La validité d'une attaque pour PKHeX se lit dans `new LegalityAnalysis(pk).Info.Moves[i].Valid`, pas dans
  `Results`. Attaques de Let's Go : `MoveInfo7b.IsAllowedMoveGG`, interne ; `MoveInfo.IsDummiedMove` n'en dit rien pour un PB7.
- **Analyse de légalité par catégorie** (contrôle des envois, `SaveScreening`, vérifié le 2026-12-18 sur 26.10.18) :
  `LegalityAnalysis(pk).Results` (`Identifier`, `Valid`, `Result`) ; les capacités dans `Info.Moves[i].Valid`. Une
  console d'une autre région donne `Geography:GeoHardwareInvalid`, un nom d'espèce d'une autre langue
  `Nickname:NickMatchLanguageFail` (4G ; rien en 5G pour un Pokémon non surnommé) : à ignorer. `ParseSettings.InitFromSaveFileData`
  (réglage global, partagé par tout le serveur) ne change rien aux résultats sur les vraies sauvegardes : jamais appelé.
  Une `SAV5B2W2` neuve a la version `Any` et la langue anglaise : la régler (`Version = GameVersion.B2`) avant
  `SwitchSaves.Legal`. Retouches qui déclenchent chaque catégorie sur un Pokémon légal : niveau de rencontre 60
  (`EncInvalid`), une capacité que l'espèce n'apprend pas (`Info.Moves`), un autre talent (`AbilityUnexpected`).
- **Analyse de légalité et jeu d'arrivée** : `LegalityAnalysis` juge le Pokémon seul. Lame Pangéenne (619) est valide sur
  un Groudon de Rubis Oméga, même rangé dans Y (dont la dernière attaque est 617). Vérifier aussi `move <= sav.MaxMoveID`.
- **Même génération** (vérifié le 2026-12-08, PKHeX 26.10.18) : **PB7 → PK7 n'existe pas** (`NoTransferRoute` : Let's Go
  ne va que vers HOME ; fait par le site depuis le 2026-12-21, comme depuis la 8G : `Gen8Transfer`), PK7 → PB7 oui. Entre PK8, PB8 et PA8, la conversion marche dans tous les sens et le Pokémon arrive
  légal avec le traceur, **sauf** PB8 / PA8 → PK8 rangé chez **le même dresseur** (même nom, TID et SID) :
  `TransferHandlerFlagRequired` (PKHeX ne note un dresseur actuel qu'en cas d'échange). Dans les tests, prendre une cible
  à un autre dresseur (`SwitchSaves.Sword(tid: 1)`) ; un vrai cas passerait illégal (règle : les illégaux passent).
- **5G → 6G** (2026-12-07) : PK5 → PK6 **retire toujours l'objet tenu** (comme le vrai Poké Transporter, qui le renvoie au
  sac) mais garde les attaques ; le Pokémon reste légal, objet remis compris (les 147 Pokémon de `noir.sav` et
  `noire-2.sav`, vers Y et Rubis Oméga). `GenerationTransfer.Complete` remet l'objet (choix de l'utilisateur). De même
  PK5 → PK7 (2026-12-08, vers Ultra-Soleil) ; PK5 → PB7 (Let's Go) se comporte comme PK6 → PB7 (ci-dessous). PK5 → PK8,
  PB8, PA8, PK9 (2026-12-08) : comme PK6 (traceur HOME posé par `GenerationTransfer`), espèce absente du jeu refusée.
- **6G → 7G** (2026-12-07) : PK6 → PK7 garde l'objet et les attaques, et le Pokémon reste légal sans traceur (Pokémon
  Bank n'en met pas : PK7 n'est pas `IHomeTrack`). Un **Pikachu Cosplay** (formes 1 à 6 de Rubis Oméga / Saphir Alpha)
  fait répondre `IncompatibleForm` (en 7G, ces numéros sont les Pikachu à casquette) : `SaveSession.ConversionRefusal`
  le disait en français ; depuis le 2026-12-20, le site le convertit sans son costume (`Gen6Transfer.WithoutCostume`). **PK6 → PB7** (Let's Go, choix de l'utilisateur, aucun vrai jeu) : la conversion laisse le Pokémon
  **sans aucune attaque**, et l'analyse de légalité rejette tout (Ball, Evolution), attaques comprises ; les attaques
  gardées se lisent donc dans `GameData.GetLearnSource(version).GetAllMoves` (ce que l'espèce apprend dans le jeu, sans
  regarder son origine), et s'il n'en reste aucune, `SetEncounterMoves` donne les dernières apprises par niveau. Let's Go
  n'a aucun objet tenu (`HeldItems` vide).
- **6G → 8G et 9G** (2026-12-07) : PK6 → PK8, PB8, PA8, PK9 avec le traceur HOME : toute espèce présente dans le jeu cible arrive
  légale (vraies `y.sav` et `rubis-omega.sav`) ; les Pokémon de Rubis Oméga, illégaux en 6G par la région de la
  console, deviennent légaux en 8G (pas de contrôle de région). Les illégaux vus en essai étaient tous d'espèces absentes
  du jeu (`TransferBad`, `EncConditionBadSpecies`), grisées par `SaveSession.Incompatibilities`.
- **9G → 8G** (2026-12-21, PKHeX 26.12.2) : PK9 → PK8, PB8 et PA8 marchent et le Pokémon arrive légal avec le traceur (toutes les espèces
  communes essayées), sans objet tenu ni type Téracristal changé. PKHeX **convertit aussi une espèce ou une forme absente** du jeu
  (`Success`), et un œuf perd son état d'œuf : `Gen9Transfer.Refusal` vérifie avant. `Personal.IsPresentInGame(espèce, 0)` ne dit pas
  si une espèce est dans Légendes Arceus (16 n'y ont que leur forme de Hisui) : `SaveSession.HasSpecies`. Un PK9 avec traceur doit avoir
  `HeightScalar` = `Scale` ; Dialga, Palkia et Giratina Originels sans leur objet y sont illégaux (`FormItemInvalid`).
- Une espèce absente du jeu cible fait répondre `IncompatibleSpecies` à `EntityConverter` : `SaveSession.Convert` le
  traduit en « Cette espèce n'existe pas dans ce jeu. ». Une espèce au-delà de `MaxSpeciesID` d'un jeu de 8e génération
  ou plus (Brindibou vers Diamant Étincelant, 493 espèces) a le même refus, et non « n'existe pas dans cette génération ».
  Une espèce présente dont le numéro passe est convertie par PKHeX même vers PB8 sans y exister (attaques à zéro) :
  `Incompatibilities` la refuse (`IsPresentInGame`).
- **3DS, région de la console** : PKHeX juge illégal (`GeoHardwareInvalid`) un PK7 dont la région de la console
  (`ConsoleRegion`, 1 = Amériques) ne va pas avec le pays (`Country`, 77 = France). Tous les Pokémon de la vraie
  `ultra-soleil.sav` (émulateur réglé sur les Amériques) le sont ; ces données disparaissent à la conversion en 8G, ils y
  deviennent légaux. Choix de l'utilisateur : un Pokémon jugé illégal se transfère quand même.
- Let's Go : `new SAV7b()` vide a ses pointeurs d'équipe à zéro une fois relue (1re case protégée,
  `IsBoxSlotOverwriteProtected`) ; `PokeListHeader.RemoveStarter` / `ClearPartySlot` ne sont pas écrits par `Write()` :
  écrire les octets du bloc (`Blocks.Storage.Data`, voir `SwitchSaves.LetsGo`).

## Noire 2 / Blanche 2 : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

- Sur Noir 2 / Blanc 2, PKHeX accepte les Pokémon de génération 5 ou antérieure ; un Pokémon de génération 6
  passe par la conversion du site (`Gen6Transfer`) ; de génération 7+, il restera dans le stockage interne.
