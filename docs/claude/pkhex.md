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
- Après une mise à jour de PKHeX.Core : relancer `outils/images.py` (nouvelles espèces, voir `images.md`).
- **Compatibilité d'un Pokémon avec un jeu** (`SaveSession.PrepareFor`, retraits et GTS) : `SaveFile.EvaluateCompatibility`
  répond en anglais et ne voit pas une espèce **absente du jeu** dont le numéro existe (dès la 8e génération : Plumeline,
  Flabébé dans Épée / Bouclier) ; sa forme de base passait, les autres donnaient « Form Count is out of range ».
  `SaveSession.Incompatibilities` refait ses contrôles en français et ajoute `Personal.IsPresentInGame(espèce, 0)`. La
  présence d'une **forme** (`IsPresentInGame(espèce, forme)`) n'est vérifiée que dès la 8e génération : avant, la table
  marque absents à tort les motifs d'événement de Prismillon (18, 19) et l'Arceus « ??? » de la 4e. Une espèce absente
  de Let's Go ou de Légendes Arceus est déjà refusée à la conversion (`IncompatibleSpecies`) ; la conversion PK7 → PK8
  retire l'objet tenu que le jeu ne connaît pas. Garde-fou : `RealSavesTests.EveryPokemonOfTheGame_CanGoBackIntoIt`.
- **Conversion vers un jeu relié à HOME** (`EntityConverter`, vérifié le 2026-12-06 sur PKHeX 26.10.18) : elle **retire
  toujours l'objet tenu** (PB8 / PK8 / PA8 → PK9, mais aussi PK7 → PK8), et ne pose pas de **traceur HOME** : PKHeX juge
  alors illégal un Pokémon légal (`TransferTrackerMissing`, plus `TransferHandlerFlagRequired` tant qu'il n'est pas rangé
  dans une sauvegarde : `SetBoxSlotAtIndex` note le dresseur actuel). Pour 8G → Écarlate / Violet, `GenerationTransfer`
  pose le traceur et remet l'objet (voir `collection.md`, « Transfert entre générations ») ; PK7 → PK8 perd encore son
  objet sans le dire (à traiter à son tour). Ses **attaques** ne suivent pas de règle régulière : parfois seules les
  interdites partent (Rongourmand), parfois tout le jeu est remplacé par les dernières attaques apprises par niveau, même
  valides (Pikachu d'Épée perdait Vive-Attaque). `GenerationTransfer.KeepValidMoves` refait le tri : la validité de
  chaque attaque se lit dans `new LegalityAnalysis(pk).Info.Moves[i].Valid`, sur le Pokémon converti avec ses attaques
  d'origine.
- Une espèce absente du jeu cible fait répondre `IncompatibleSpecies` à `EntityConverter` : `SaveSession.Convert` le
  traduit en « Cette espèce n'existe pas dans ce jeu. ».

## Noire 2 / Blanche 2 : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

- Sur Noir 2 / Blanc 2, PKHeX accepte les Pokémon de génération 5 ou antérieure ; un Pokémon de génération 6+
  déposé depuis un autre jeu restera dans le stockage interne.
