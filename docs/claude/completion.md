# Complétion (100 %)

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Code : `Services/Completion/` (`Completion.cs` commun aux générations) ; pages `CompletionList.razor` (le nom `Completions`
entrerait en conflit avec le service injecté) et `CompletionPage.razor`.

## Check-lists de l'utilisateur
- Toutes dans son dossier Drive « Complétion » (https://drive.google.com/drive/folders/1wuhnIzmkGup6pyYONKr0Bdg8x9gDjUDW,
  privé : se connecter à Google dans le navigateur intégré pour lister les fichiers ; chaque fichier se télécharge
  ensuite sans connexion, `curl -L --ssl-no-revoke "https://drive.google.com/uc?export=download&id=<ID>"`). Écrites
  d'après Pokébip, une par jeu ou paire de jeux, de Or / Argent à Écarlate / Violet (pas de 1re génération).
- Noms attendus par les générateurs, quand ils diffèrent de ceux du Drive : 7e génération
  `suivi_completion_pokemon_soleil_lune.csv`, `_ultra_soleil_ultra_lune.csv`, `_lets_go.csv` ; 8e
  `suivi_completion_pokemon_epee_bouclier.csv`, `_diamant_etincelant_perle_scintillante.csv`, `_legendes_arceus.csv` ;
  9e `suivi_completion_pokemon_ecarlate_violet.csv` (le Drive les a sous leur nom d'origine,
  `Completion_Pokemon_Soleil_Lune.csv`, `Pokemon_Epee_Bouclier_suivi_completion.csv`, `completion_ecarlate_violet.csv`…).
- **Ce qu'elles listent et que le site ne compte pas** : `completion-ecarts.md` (comparaison du 2026-11-16, jeu par jeu).

## Choix de l'utilisateur (2026-11-11)
- Sections au **même poids** : le pourcentage global est la moyenne des sections (le Pokédex et ses 151 étapes
  n'écrasent pas l'histoire). Sections de la 1re génération : Histoire, Pokédex, Dresseurs, Objets, Rencontres uniques.
- **Pikachu de Jaune dans l'Histoire** (une section d'une seule étape pèserait trop lourd).
- **Pokédex sur 151**, Mew compris (pas le diplôme sur 150).
- **Choix exclusifs** (fossile, Kicklee / Tygnon) : une seule case, faite dès que le choix est fait.
- **Ratés** (plus faisables dans la partie) : comptés, marqués « raté » ; le 100 % reste strict, même s'il devient
  impossible.
- Pages publiques (`/joueurs/{pseudo}/completion`, case « Complétion (100 %) » de « Visibilité », `PublicPages.Completion`,
  cochée pour tous par la migration `CompletionChallenge`). Dans les statistiques depuis le 2026-11-15 (onglet « Défis »,
  voir `statistiques.md`).

## Vue générale : tri et création (2026-11-14, « les mêmes fonctionnalités que Living dex »)
- **Tri** « Trier par » Génération / Complétion et ↑ / ↓, comme les living dex : `?tri=generation|completion`,
  `?ordre=desc`, `CompletionGames.Sort`, noms `SiteSorts.CompletionChoices`, `CompletionOrder` / `CompletionSort` ;
  sans tri dans l'adresse, celui du compte (« Préférences », clé `completion`, voir `comptes.md`).
- **Mode compact** (2026-12-03) : interrupteur `#completion-compact` à côté du tri ; cartes sans la ligne de la
  sauvegarde ni `.completion-card-sections`, il reste le jeu et la barre totale. Réglage du compte qui regarde
  (`"completionCompact":true`, voir `comptes.md`) ; la page d'une complétion ne change pas.
- Par complétion : **moyenne exacte** (choix de l'utilisateur), `CompletionProgress.CompareAverages` compare les
  moyennes en fractions (`BigInteger`) : un `decimal` arrondirait 1 / 3 + 2 / 3, et `Tenths` (arrondi de l'affichage)
  laisserait des égalités. À égalité, l'ordre des jeux, dans les deux sens (`Order` est stable).
- **Création** : `Shared/GamePicker.razor`, le même que les living dex (générations repliées au départ, celle du jeu
  choisi le montre encore ; un jeu déjà pris grisé, « (déjà créée) »). Les tests ouvrent une génération
  (`.livingdex-generation-toggle`) avant de choisir un jeu.

## Tables de Rouge / Bleu / Jaune
- `Gen1CompletionData.cs` est **généré** : `python outils/completion_gen1.py <dossier> MonsutaPotaru/Services/Completion/Gen1CompletionData.cs`,
  où `<dossier>` contient les clones de https://github.com/pret/pokered et https://github.com/pret/pokeyellow
  (`git clone --depth 1`). Les étapes choisies à la main (histoire, rival, cadeaux, rencontres), les lieux en français
  (`PLACES`) et l'ordre de l'aventure (`ZONES`) sont dans le script ; le reste est lu dans les dépôts.
- Les numéros des drapeaux **diffèrent entre Rouge / Bleu et Jaune** : deux tables.
- Conditions : `E:n` drapeau d'événement (`SAV1.GetEventFlag`), `T:n` objet à interrupteur caché (`EventSpawnFlags` :
  ramassé, Pokémon battu), `R:octet:bit` octet de la sauvegarde (objets cachés `0x299C`, jetons cachés `0x29AA`, cannes
  `0x29D4`, Lokhlass `0x29DA`, échanges `0x29E3` ; mêmes adresses dans Jaune, versions internationales), `B:n` badge,
  `D:n` Pokédex capturé, `F` Panthéon, `P` amitié de Pikachu à 255 ; `+` toutes, `|` une seule.
- Pièges vus en écrivant le générateur :
  - les macros (`MACRO add_tm … ENDM`) contiennent des `const` : ne pas les compter (sinon CT décalées de 2) ;
  - Jaune coupe certains scripts en deux fichiers (`BillsHouse_2.asm`) ;
  - drapeaux du **Conseil 4** remis à zéro après le Panthéon (`HallOfFame.asm`) : pas dans « Dresseurs », le Panthéon
    compte dans l'Histoire ;
  - **dresseurs d'arène** : le champion battu lève les drapeaux de tous ses dresseurs (`SetEventRange`) : faits d'office ;
  - Arène de Cramois'Île (quiz) : pas d'en-tête de dresseur, drapeaux `EVENT_BEAT_CINNABAR_GYM_TRAINER_0` à `6` dans
    l'ordre des objets ;
  - **rival du S.S. Anne** : aucun drapeau ; il barre l'escalier du capitaine, donc fait avec la CS01 ;
  - Scope Sylphe et Clé Ascenseur : objets cachés au départ (`OFF`), ramassés = cachés **et** l'événement qui les fait
    apparaître ;
  - carte inutilisée (`UNUSED_MAP_6F`) : son objet caché ne compte pas.
- **Ratés** connus (1re génération) : les 30 Rockets de la Sylphe SARL (disparus après Giovanni au 11e étage, `SilphCo11F.asm`), le premier
  combat contre le rival sur la Route 22 (plus proposé après le badge de Pierre, `PewterGym.asm`). Un nouveau raté : son
  `Missed` dans le générateur.
- Textes : équipe des dresseurs (« Rattata, Abo (niv. 11) » ; pas de noms de classes : ni PKHeX ni un site lisible ne les
  donnent en français), objets (noms français de PKHeX, `ItemFixes` pour ses fautes : « Acienne Canne »), CT / CS avec leur
  capacité (`TmMoves`).
- Vérifié sur `rouge.sav` (4 badges, 35,8 %) et `bleu.sav` ; Jaune seulement en mémoire (pas de vraie sauvegarde).

## Or / Argent / Cristal (2026-11-11)
- Choix de l'utilisateur : les 5 sections de la 1re génération **plus « Quêtes annexes »** ; rien à cocher à la main
  (une étape sans trace dans la sauvegarde est laissée de côté : Casino, Concours de Capture, Show du Bon Numéro, Nina,
  Tour de Combat, Maître des capacités, Écaillerouge contre Multi Exp) ; **tout** (chaque dresseur, chaque objet), comme en
  1re génération ; **26 étapes** pour les Zarbi. Ses check-lists (Or / Argent, Cristal ; CSV sur son Drive, d'après
  Pokébip) ont servi pour l'histoire, les rencontres et les quêtes ; exclu d'office : l'Œuf Bizarre (impossible sur
  cartouche française). **GS Ball et Celebi de Cristal comptés** (2026-11-12, choix de l'utilisateur, comme les
  distributions de la 3e génération) : la GS Ball du Centre Pokémon de Doublonville (`EVENT_GOT_GS_BALL_FROM_GOLDENROD_POKEMON_CENTER`,
  celle que Fargas rend est le même objet) dans les objets ; Celebi dans les rencontres par le Pokédex (`D:251` : le script
  de l'autel ne garde aucun drapeau). PKHeX nomme l'objet « GS Ball* » : astérisque retiré (`Gen2Completion.ItemName`).
- `Gen2CompletionData.cs` : `python outils/completion_gen2.py <dossier> MonsutaPotaru/Services/Completion/Gen2CompletionData.cs`,
  avec les clones de pokegold et pokecrystal. Deux tables : Or / Argent (même source, PKHeX ne les distingue pas) et
  Cristal (autres drapeaux, autres objets).
- Bien plus simple qu'en 1re génération : chaque objet au sol (`itemball`), objet caché (`hiddenitem`) et dresseur
  (`trainer CLASSE, ID, EVENT_BEAT_…`) a son drapeau ; les cadeaux : `verbosegiveitem` puis le `setevent` qui suit
  (corrigés à la main : Arcenci'Aile ; PP Plus de Kenji sans drapeau durable, laissé de côté). Équipes : `party_pointers`
  donne le groupe de chaque classe, l'identifiant (`JOEY1`) son rang. Rematchs : même drapeau, une seule étape.
- Adresses (versions internationales) : drapeaux d'événements Or / Argent `0x261F`, Cristal `0x2600` (`GetEventFlag` de
  PKHeX) ; badges `0x23E4` / `0x23E5` (Johto) et l'octet suivant (Kanto), ordre du jeu : Zéphyr, Essaim, Plaine, Brume,
  **Minéral, Choc**, Glacier, Lever ; Pokédex des Zarbi juste après le Pokédex « vu » (`0x2A8C` / `0x2A67`, 26 octets :
  forme + 1 dans l'ordre des captures, vérifié sur `argent.sav` par `UnownFirstSeen`) ; échanges (`wTradeFlags`) et
  scènes des cartes (`wXxxSceneID`) comptés depuis `wEventFlags` dans la WRAM (`before_events` de l'extracteur).
- Pièges :
  - **le rival** n'a pas de drapeau durable (son objet est caché avant comme après) : Ville Griotte, Écorcia et le
    souterrain se lisent par l'étape qu'il barre (Œuf rendu, CS01, Carte Magn.) ; Tour Cendrée et Route Victoire par la
    **scène de la carte** (`S:octet:1`, 0 = combat à venir) ; Mont Sélénite a son drapeau ;
  - **Red** : son drapeau (`EVENT_RED_IN_MT_SILVER`) est levé au départ, effacé au Panthéon (accord du Prof. Chen),
    relevé quand il part : battu = drapeau levé **et** accord du Prof. Chen. Repasser au Panthéon le fait revenir (et
    l'étape redevient à faire) ;
  - **Conseil 4** : chaque membre ou la Ligue déjà gagnée (`EVENT_BEAT_ELITE_FOUR`), leurs drapeaux servent aux revanches ;
  - Lokhlass revient chaque vendredi, les chiens légendaires errent (Or / Argent) : comptés par le Pokédex (`D:n`) ;
  - **chiens légendaires** rangés là où on les lâche, la **Tour Cendrée** (« errant dans Johto »), sauf le Suicune de
    Cristal, affronté à la Tour Ferraille (correction de l'utilisateur, 2026-12-18 : ils étaient sur la Route 29) ;
  - drapeaux levés au départ : `InitializeEventsScript` (`engine/events/std_scripts.asm`) ;
  - Or / Argent : on peut passer à côté du sous-sol de la Tour Cendrée (chiens légendaires) ;
  - les macros de `item_constants.asm` (`add_tm`) : celles de la 1re génération, même lecteur.
- **Ratés** : dresseur dont l'objet est visible au départ puis caché (Puits Ramoloss, repaire d'Acajou, premier voyage
  de L'Aquaria) ; Rockets de la Tour Radio : cachés au départ, visibles pendant l'occupation, partis ensuite (raté =
  caché et Tour Radio libérée). Les passagers des voyages suivants de L'Aquaria, les dresseurs de l'Arène d'Azuria et du
  Lac Colère apparaissent plus tard : jamais ratés.
- Vérifié sur `argent.sav` (8 badges de Johto, Ligue battue : 34,7 %) ; Or et Cristal seulement en mémoire.

## Rubis / Saphir / Émeraude / Rouge Feu / Vert Feuille (2026-11-12)
- Choix de l'utilisateur : les 6 sections de la 2e génération, **concours et installations de combat dans les quêtes
  annexes** ; **Pokédex national de 386** ; **distributions comptées** (Ticket Éon, Mystique, Aurora, Vieille Carte ; la GS Ball
  de Cristal aussi, depuis) ; **Maîtres des capacités** à usage unique comptés.
- `Gen3CompletionData.cs` : `python outils/completion_gen3.py <dossier> MonsutaPotaru/Services/Completion/Gen3CompletionData.cs`
  (clones de pokeruby, pokeemerald, pokefirered). Trois tables : Rubis / Saphir, Émeraude, Rouge Feu / Vert Feuille.
  À côté du script : `completion_gen3_lieux.json` (noms PKHeX des sections de carte) et `completion_gen3_ordre.json`
  (lieux des étapes d'histoire des check-lists de l'utilisateur, dans leur ordre : celui des zones ; voir « Ordre des
  lieux »).
- Projets en C : `completion_gen3_extract.py` évalue les `#define` et les `enum` des en-têtes (`c_constants`), lit
  chaque `data/maps/*/map.json` (objets `ITEM_BALL` → `finditem` du script ; `hidden_item` ; dresseurs par
  `trainerbattle_* TRAINER_X`, drapeau = `TRAINER_FLAGS_START` + numéro) et les cadeaux (`giveitem` / `giveitem_msg` /
  `additem` suivis d'un `setflag`). Drapeaux lus par PKHeX (`SAV3.GetEventFlag` : 2 304, 2 400 en Émeraude).
- Pièges :
  - **numéros d'espèces internes** (Arcko : 277) : convertis par le nom (`SPECIES_X` → `NATIONAL_DEX_X`) ;
  - Rouge Feu / Vert Feuille : **objets cachés renouvelables** (`src/renewable_hidden_items.c`) levés d'office puis tirés
    au hasard : exclus ; Émeraude : **cadeaux quotidiens** (drapeaux `DAILY`) exclus ;
  - Rubis / Saphir n'a pas de drapeau « vaincu » pour les légendaires : leur drapeau `FLAG_HIDE_…` (levé après le combat,
    pas au départ : vérifié) ;
  - les noms PKHeX des sections ont des précisions de jeu (« (RSE) », « Tour de Combat (RS) / Zone de Combat (E) ») :
    retirées (`clean`) ; les sections de Rubis / Saphir se lisent dans la liste d'Émeraude (même numérotation) ;
  - champions, Conseil 4 et Maîtres (classes `LEADER`, `ELITE_FOUR`, `CHAMPION`) : dans l'histoire, pas dans les
    dresseurs ; le rival sous plusieurs identifiants (Pokémon de départ, Flora / Brice) : une étape ;
  - `trainer_parties.h` de Rouge Feu / Vert Feuille a des équipes vides sur une ligne (`{DUMMY_TRAINER_MON};`) : lire
    chaque équipe jusqu'au premier `};` sans traverser de `;`, sinon l'équipe vide prend la suivante et le vrai dresseur
    s'affiche « Dresseur » (`CompletionGen3Tests` vérifie que chaque dresseur a son équipe) ;
  - un seul chien légendaire erre dans Rouge Feu / Vert Feuille (selon le starter) : une étape, par le Pokédex ;
  - un caractère invisible (retour arrière) s'est glissé dans une expression régulière écrite par un heredoc : écrire
    ces scripts avec l'outil d'écriture de fichiers ; les heredocs avec des apostrophes cassent aussi la commande.
- Concours : seuls les **tableaux du musée** (rang Master, 5 catégories) laissent une trace dans la sauvegarde ; les
  rangs sont sur les rubans des Pokémon : voir « Rubans (3e et 4e génération) ».
- **Corrigé le 2026-11-15** (comparaison avec les check-lists, `Suivi_Pokemon_Rubis_Saphir.csv`, `_Emeraude.csv`,
  `_RougeFeu_VertFeuille.csv`) :
  - **Émeraude sans aucune CT ni CS** : pokeemerald les nomme par leur capacité dans les scripts (`ITEM_TM_STEEL_WING`,
    alias des macros `FOREACH_TM` / `FOREACH_HM` de `include/constants/tms_hms.h`) ; objet inconnu, écarté en silence.
    `completion_gen3_extract.py` crée ces alias (+46 lignes) ;
  - **rival de Rubis / Saphir triplé** : pokeruby le numérote selon le Pokémon de départ (`TRAINER_MAY_1`, `_4`, `_7` sur la
    Route 103), pas par un suffixe `_TREECKO` : trois lignes « Rival » par combat, deux à jamais à faire. Regroupés par
    carte (`TRAINER_RIVAL_\d+`) ;
  - **cadeaux sans `setflag` juste après** (`EXTRA_GIFTS` du générateur, trace cherchée à la main) : CT47 (drapeau de la
    Lettre), CT43 (`data/scripts/secret_power_tm.inc`, hors des cartes), Cherch'Objet (drapeaux du rival de la Route 110),
    Vélo Course ou Cross (une étape, `FLAG_RECEIVED_BIKE`), Sac à Suie et les 7 récompenses de la Maison des Pièges
    (variables : `W:n:v`, **lu en 3e génération depuis** : `SAV3.GetWork`, 0x4000 retiré) ; Rouge Feu / Vert Feuille :
    CT42 du Mémorial, Bon Commande (drapeau levé avant le cadeau), Bicyclette, Memorydex, TV ABC, Carte
    de Kanto (variable de la maison du rival à 2 : donnée par sa sœur ou par Ciléo).
  - Laissés de côté : la Luxe Ball de Thémis (Île 5, objet au hasard d'une liste, `field_specials.c`), les foulards du
    Fan Club et l'Élixir d'Atalanopolis (sans trace durable), les CT des boutiques, du casino et des boissons du toit.
- Vérifié sur `rouge-feu.sav` (début de partie) et `vert-feuille.sav` (12,7 %) ; Rubis, Saphir et Émeraude
  seulement en mémoire.

## Rubans (3e et 4e génération, 2026-11-15)
- Choix de l'utilisateur : dans les **quêtes annexes** ; un ruban compte s'il est sur un Pokémon **de la sauvegarde**
  (équipe et boîtes, `SaveFile.GetAllPKM`, sans les œufs) : parti à la banque ou dans un autre jeu, l'étape redevient à
  faire ; un Pokémon reçu d'un autre jeu avec ses rubans compte. Condition `RB:clé` (clés de `Ribbons.ContestParts`,
  `BattleParts` et `All` : `G3CoolSuper`, `Winning`, `Effort`), lue par `Ribbons.Holds`.
- Les étapes ne sont **pas dans les tables générées** (la même liste pour toutes les parties) :
  `Services/Completion/CompletionRibbons.cs`, ajoutées à la fin des quêtes par `Gen3Completion.Rows` / `Gen4Completion.Rows`.
- 3e génération (Rubis, Saphir, Émeraude ; aucun à Kanto) : les **20 de concours** (5 catégories × Normal, Super, Hyper,
  Master ; Rubis / Saphir : Vergazon, Autéquia, Poivressel, Nénucrique ; Émeraude : tous à Nénucrique, les autres salles
  sont fermées, contrairement à la check-list), **Gagnant** et **Victoire** (Tour de Combat), **Effort** (marché de
  Poivressel). Pas Champion ni Artiste (déjà comptés par le Panthéon et les tableaux). Le rang Master **et** le tableau
  du musée comptent tous deux (choix de l'utilisateur : les 20).
- 4e génération : Super Concours **Normal, Méga, Ultra** (Diamant, Perle, Platine ; le rang Master a déjà son drapeau,
  « Gagner le concours … de rang Master » : pas en double), les **six Aptitude** de la Tour de Combat (Aire de Combat en
  Diamant / Perle, Zone de Combat en Platine et HG / SS ; Aptitude Monde demande le défi Wi-Fi), **Effort** (marché de
  Rivamar, maison d'Ébènelle en HG / SS : `scr_seq_0947_T30R0301.s` de pokeheartgold, `sunyshore_market` de pokeplatinum).

## Diamant / Perle / Platine / HeartGold / SoulSilver (2026-11-12)
- Choix de l'utilisateur : les 6 sections ; **Pokédex national de 493** ; **distributions réelles seulement** (Carte
  Membre et Lettre en Platine, GS Ball et Arceus d'HG / SS ; pas la Flûte Azur ; Darkrai et Shaymin pas en Diamant /
  Perle, jamais distribués pour eux) ; quêtes annexes **seulement ce qui laisse une trace** (concours Master, 28 Zarbi,
  formes de Motisma, Giratina, Shaymin, puzzles et salles des Ruines d'Alpha, Photos des Meneurs ; pas les rubans de
  Claudie, tuteurs à tessons, loterie, Pokéwalker). Check-lists (CSV sur son Drive, d'après Pokébip) : histoire,
  rencontres, ordre des lieux (`completion_gen4_ordre.json`, lieux des étapes « Histoire » : voir « Ordre des lieux »).
- `Gen4CompletionData.cs` : `python outils/completion_gen4.py <dossier> MonsutaPotaru/Services/Completion/Gen4CompletionData.cs`
  (clones de pokediamond, pokeplatinum, pokeheartgold). Trois tables : Diamant / Perle (PKHeX ne les distingue pas),
  Platine, HG / SS. Lieux : numéro de section → `completion_gen4_lieux.json` (PKHeX), noms abrégés du jeu corrigés
  (`PLACE_FIXES`).
- **Platine** (`extract_pt`) : constantes dans `generated/*.txt` (énumérations), cartes `res/field/maps/*/` (`events.json` :
  objets `VisibleItems_*` → `visible_items.s`, dresseurs `trainer.id`, objets cachés `hidden_item` →
  `include/data/field/hidden_items.h` ; `scripts.s` : combats, cadeaux « SetVar VAR_0x8004, ITEM_X » puis `SetFlag`) ;
  équipes `res/trainers/data/*.json` ; lieu : `header.json` → rang dans `location_names.json`.
- **HG / SS** (`extract_hgss`) : `#define` de `include/constants/`, cartes `files/fielddata/eventdata/zone_event/*.json`
  (`std_trainer(TRAINER_X)`, `std_itemball_*` = script 7000 + n → `scr_seq_0141_n`, `std_hiddenitem_*` →
  `FLAG_HIDDENITEM_*` et `src/data/fieldmap/hidden_items.h`), scripts `scr_seq_*.s`, équipes `trainers.json`, lieu par
  `src/data/map_headers.h`. Départ : `scr_seq_0149.s`.
- **Diamant / Perle** (`extract_dp`) : non désassemblé, **fichiers binaires** : `arm9/src/map_header.c` (pour chaque carte :
  fichier de scripts, d'événements, section) ; événements `zone_event_release/narc_XXXX.bin` (u32 nombre puis décors de
  20 octets, objets de 32 octets, structures de `pokeplatinum/include/struct_defs/events.h`) ; numéros de script :
  3000 + n dresseur n+1 (5000 en duo), 7000 + n objet au sol (n-ième script de `scr_seq_release/narc_0370.bin`,
  « SetVar 0x8008/0x8009 »), 8000 + n objet caché (drapeau 730 + n, table `UNK_020F2DB4` de `arm9/asm/unk_02038C78.s` ;
  `sub_02039694` le montre) ; scripts compilés : décalages u32 jusqu'à 0xFD13, commandes u16 (SetFlag 0x1E, CheckFlag
  0x20, SetVar 0x28, combat 0xE5, SetTrainerFlag 0x23 : mêmes numéros qu'en Platine, liste dans
  `arm9/asm/unk_02038C78.s`, commentaires de `arm9/src/scrcmd.c`). Cadeaux : « SetVar 0x8004, objet » puis le premier
  SetFlag dans les 60 octets. **Drapeaux de l'histoire** : ceux de Platine de même nom (même numéro pour 201 des 215
  drapeaux que PKHeX nomme dans les deux jeux), vérifiés : un script de Diamant / Perle doit le lever ou le tester, sinon
  le générateur s'arrête ; écarts dans `DP_FLAGS` (Dialga / Palkia 351, Mars aux Éoliennes 452, trouvé par le premier
  SetFlag après le combat). Aire de Combat : pas de drapeau connu, étape absente en Diamant / Perle.
- Pièges :
  - **combats lancés par un script** (champions, Team Galaxie, rival, Conseil 4) : le jeu ne lève pas le drapeau du
    dresseur (vérifié sur `perle.sav`) ; pas dans « Dresseurs » sauf si un script le lève (`SetTrainerFlag`, les
    champions le font pour leurs dresseurs d'arène) ; l'histoire passe par les drapeaux et variables qui suivent ;
  - **raté** : drapeau qui cache le dresseur levé, sauf s'il l'est au départ ou si un script l'efface quelque part
    (`cleared` : dresseurs qui ne viennent qu'à certaines heures, comme les policiers de la Route 212 ; sans cette
    règle, 9 faux ratés dans `perle.sav`) ;
  - **badges** : un masque de bits (`Badges` = 7 → 3 badges) ; HG / SS : Kanto dans `Badges16`, 8 bits malgré son nom ;
  - drapeaux 1 à 64 : propres à la carte (exclus) ; objets cachés au départ (Aile Lune, Clé Stockage) et cadeaux suivis
    d'un drapeau `FLAG_HIDE_*` levé au départ (CS01 d'HG / SS) : exclus ;
  - PKHeX : une sauvegarde vierge (`new SAV4Pt()`) a des zéros au Pokédex des Zarbi (Zarbi A « vu ») et
    `SAV4.SetCaught` n'y fait rien : dans les tests, `Dex.ClearUnownForms()` et `Dex.SetCaught` ;
  - conditions nouvelles : `B:n`, `N` (Pokédex National), `W:var:v` (variable, 0x4000 retiré), `Z:n` (Zarbi vu),
    `ZK:n` (Zarbi capturé, HG / SS), `M:espèce:forme`.
- **Zarbi** (corrigé le 2026-12-17) : comptés **capturés** en HG / SS, comme le jeu (« Capturer Zarbi A ») ; le Pokédex
  y garde deux listes de 28 octets (0xFF pour une place vide), formes vues (`unownSeenOrder`, la seule que lit PKHeX :
  `Zukan4.GetUnownForm`) puis formes capturées (`unownCaughtOrder`, à `0x128` du Pokédex, `Completion.UnownCaught`),
  celle que lisent les scripts des Ruines d'Alpha (`ScrCmd_CheckSeenAllLetterUnown`, `src/pokedex.c` de pokeheartgold).
  Diamant / Perle / Platine n'ont que la liste des vues : « Zarbi A au Pokédex » (`Z:n`). Vérifié sur `soulsilver.sav`
  (G et D vus, D seul capturé). En 2e génération, le Pokédex des Zarbi n'est rempli qu'à l'entrée dans l'équipe ou une
  boîte (`UpdateUnownDex`, appelé par `move_mon.asm`) : déjà des captures (`argent.sav` : Zarbi vu, aucune étape faite).
- **PokéAthlon** (HG / SS, 2026-11-16, choix de l'utilisateur : « tout débloquer » au musée, d'après
  [Pokébip](https://www.pokebip.com/page/jeux-video/pokemon-heartgold-soulsilver/guide-pokeathlon/salles-musee)) :
  `Services/Completion/CompletionPokeathlon.cs` (écrit à la main, pas dans la table générée), 77 étapes à la fin des quêtes,
  lieu « Dôme Pokéathlon » : 5 parcours gagnés, Coopération (2 trophées par parcours, 420 et 450 points), Confiance
  (10 trophées : 1 à 200 espèces aux 5 médailles ; Chaussures, Jogging, Drapeau), Potentiel (record de chaque épreuve ;
  Pokématos, Poké Ball), Amitié (10 trophées : total de points, seuils `FriendshipTrophyThresholds` de PKHeX, 3 000 à
  4 500), 27 Cartes Mémo (« Data Card », `FlagsDataCard`). Pas les ouvertures des salles (doublons), ni les parcours en
  connexion (une 2e console), ni la Coupe des Cracks (seule son ouverture laisse une trace :
  `FLAG_HIDE_POKEATHLON_SUPREME_CUP_RECEPTIONIST` effacé).
  - Lecture : `SAV4HGSS.Pokeathlon` de PKHeX (`Pokeathlon4`, 0xB80 octets à 0xD9D4 du bloc général ; `SAVE_POKEATHLON`
    de pokeheartgold, dont les commentaires de structure diffèrent de PKHeX : suivre PKHeX, vérifié sur `heartgold.sav`).
    Médailles par espèce (5 bits, ordre `PokeathlonStat4` : Vitesse, Force, Habileté, Endurance, Saut ; une victoire les
    donne aux trois Pokémon de l'équipe), `GetCourseRecord(n).ScoreMax`, compteurs `GlobalCounters` (indexeur : premières
    places par épreuve), 5 records par épreuve (`GetEventSelf(e).GetRecord(i).Record`).
  - Le jeu **ne garde pas les trophées** : recalculés (règles de Pokébip). Les salles et objets du musée ont peut-être
    leurs drapeaux (`FLAG_UNK_0EF` à `0F1` testés par les scripts des salles, `scr_seq_0127_D49R0106.s`) : pas utilisés.
  - **Records** : vide = 65 535 (zéro dans une sauvegarde vierge de PKHeX : on exige `Attempts > 0`). Unités déduites, pas
    lues dans le code (le PokéAthlon n'est pas décompilé) : Cours'Obstacles en images à **30 par seconde** (3 018 dans
    `heartgold.sav` = 100,6 s, juste au-dessus du record de l'ordinateur, 100,0 s ; à 60 par seconde, 50 s, invraisemblable
    pour trois tours), plus bas c'est mieux ; Course de Relais en **millièmes de tour** (14 222) ; les autres en nombre.
    À vérifier sur une partie qui a ces trophées.
  - Vérifié sur `heartgold.sav` (les 5 parcours gagnés, 14 étapes faites sur 77).
- **Red** (HG / SS, corrigé le 2026-12-20) : variable `VAR_UNK_4131` (`W:305:1`), mise à 1 à la première victoire (les
  starters de Kanto chez le Prof. Chen, puis 2 à 6 selon le choix), jamais remise à 0. Pas le drapeau 607
  (`FLAG_UNK_25F`) : il cache Red, et chaque victoire contre la Ligue le baisse (`scr_seq_0825_T10R0701.s`), l'étape se
  décochait. Avant de prendre un drapeau « caché » comme preuve, chercher ses `ClearFlag` dans tous les scripts : en
  HG / SS, seuls ceux du Conseil 4 sont aussi effacés (couverts par `FLAG_GAME_CLEAR`).
- Vérifié sur `perle.sav` (3 badges), `soulsilver.sav` (2 badges) et `heartgold.sav` (16 badges, Ligue et Red battus ;
  remplacée le 2026-12-20, l'ancienne avait 3 badges) ; Platine seulement en
  mémoire.

## Noire / Blanche / Noire 2 / Blanche 2 (2026-11-12)
- Choix de l'utilisateur : les 6 sections ; **Pokédex national de 649** ; **chaque médaille** de Noire 2 / Blanche 2 (254 :
  la 255e de PKHeX, « Hint Medal », n'en est pas une) ; quêtes : Chefs du Métro de Combat, chaque tournoi du PWT
  (`PWTRecordID` de PKHeX : 17 types, Port Yoneuve, Champions…, Location, Mix et leurs versions Expert), Gratte-Ciel /
  Arbre Creux et Pokéwood **par leurs médailles** (« Tower Master », « … Movie Master ») ; distribution réelle : Victini
  (Pass Liberté) ; **les 100 parures du Music-Hall** dans les quatre jeux (2026-11-12, toutes, même celles qui ne
  s'obtenaient que par le Global Link ou une distribution). Check-lists (CSV sur son Drive : `suivi_completion_pokemon_noir_blanc.csv`, `_noir2_blanc2.csv`, d'après
  Pokébip) : histoire, rencontres, ordre des lieux (`completion_gen5_ordre.json`, lignes « Histoire »).
- `Gen5CompletionData.cs` : `python outils/completion_gen5.py <dossier> <ROM de Noire> <ROM de Blanche 2> MonsutaPotaru/Services/Completion/Gen5CompletionData.cs`
  (contenu de `<dossier>` : docstring du script). Quatre tables (Black, White, Black2, White2) : objets, dresseurs et
  rencontres diffèrent selon la version.
- Sources :
  - **Noire 2 / Blanche 2** : désassemblage en cours [pokebw2](https://github.com/fuddlesworth/pokebw2) (pas pret) :
    `res/field/zones` (lieu : `place` → rang dans `generated/places.txt` = liste des lieux de PKHeX
    `text_bw2_00000_fr.txt`), `res/field/events` (`order.json` : zone n), scripts `.s` lisibles, `res/trainers/data` ;
    drapeaux presque tous **sans nom** (`EVENT_FLAG_0x03db`) ;
  - **Noire / Blanche** : aucun désassemblage ; la **ROM de l'utilisateur** (Pokémon Version Noire française, code IRBF,
    dans son dossier de jeux DS : lui demander le chemin), lue par `completion_gen5_rom.py` : en-têtes des zones
    `a/0/1/2` (48 octets : [3] scripts, [5] textes, [13] & 0x3FF lieu), événements `a/1/2/5` (indice = zone ; décors de
    20 octets, personnages de 36 : type, drapeau d'apparition, script), scripts `a/0/5/7` (commandes de pokebw2 :
    `include/asm/field_script.inc`, mêmes numéros pour les commandes de base), dresseurs `a/0/9/2` / `a/0/9/3`, textes
    `a/0/0/2` (89 : lieux, 191 : classes) et `a/0/0/3` (chiffrés : clé de 16 bits tournée de 3 bits, en partant du
    dernier caractère). La ROM contient aussi la Forêt Blanche (inaccessible dans Noire) ;
  - **Blanche 2** : ROM française de l'utilisateur (code IRDF, même dossier, sous-dossier `FR`), seulement pour les
    noms : médailles (textes système, fichier 83 ; la 255e, « Médaille Aide », n'en est pas une) et parures (fichier
    93, lignes 3 à 102 = parures 0 à 99, les mêmes que dans Noire : fichier 79) ;
  - **les deux** : listes de drapeaux de [FlagsEditorEX](https://github.com/fattard/FlagsEditorEXPlugin) (noms internes
    du jeu : `SYS_FLAG_BIGFOUR_GHOSTWIN`, `FE_LEGEND1_GET`…, et contenu des objets au sol / cachés en anglais, rapproché
    des constantes `ITEM_` de pokebw2).
- Numéros : dresseur = script 3000 + numéro (5000 + : second d'un duo), drapeau 0x58C (Noire / Blanche) ou 0x5F0 + numéro ;
  objet au sol = personnage au script 7000 + n, son drapeau d'apparition ; objet caché = décor au script 8000 + n,
  drapeau 0x384 / 0xB04 + n ; cadeau = `WorkSet 0x8000, objet` puis `RTCallGlobal` 2800 à 2811, et le `FlagSet` suivant ;
  jour (`TMFLG`) : 0xAA0 à 0xB03 (exclus), 1 à 0x5F : propres à la carte.
- Histoire : **badges**, drapeaux système nommés (`SYS_FLAG_FIRST_POKE_GET`, `ZUKAN_GET`, `BIGFOUR_*WIN`, `GAME_CLEAR`,
  `CHAMPION_WIN`), Pokédex National (`Zukan.IsNationalDexUnlocked`), et **objets rares dans le sac** (`K:n` : CS,
  Bicyclette, Boîte Médailles… ne se jettent pas). Les combats scénarisés (champions, rival, N) ne lèvent **ni le drapeau
  du dresseur ni un drapeau juste après** (vérifié sur `noir.sav`) : pas d'étape « battre le rival ».
- Pièges :
  - **dresseurs d'une seule version** : le script de la carte teste la version (`GameGetVersion`, puis
    `VMStackPushConst 23` = Noire 2, `VMJumpIf`) et cache ceux de l'autre (`FlagSet`) : `version_flags` les retire de la
    table de cette version (sans cette règle, 5 faux « ratés » à la Route Victoire de Noire 2) ; Ville Noire, Forêt
    Blanche, Gratte-Ciel, Arbre Creux : `EXCLUSIVE_PLACES` ; objets propres à une version : « (B2) », « (W) » dans
    FlagsEditorEX, sur le nom ou sur le lieu (« White Forest (W) ») ;
  - un objet que les cartes ne montrent pas (Forêt Blanche, Couronne Relique posée par un script) : lieu de
    FlagsEditorEX traduit par la liste des lieux de PKHeX (anglais → français) ;
  - cadeaux exclus : lettres de la Route 13 (`ITEM_GRAM_*`, rendues), Vokit (selon le héros) ; choix selon le starter ou
    exclusif (Graine Miracle / Eau Mystique / Charbon, fossiles) : une étape « A ou B » ;
  - échange de Maillard (Noire / Blanche) et de la Route 4 (Noire 2 / Blanche 2) : Chlorobule reçu dans les versions
    Noire, Doudouvet dans les Blanche ;
  - Trompignon et Gaulet déguisés : `FV_FLDMONS_n`, zone du personnage qui a ce drapeau (FlagsEditorEX n'en nomme qu'une
    partie en Noire 2 / Blanche 2) ;
  - médailles et parures : certaines demandaient le Wi-Fi, le Global Link ou une distribution (non triées, choix de
    l'utilisateur : toutes comptent) ; parures : bit n du bloc Musical (`Musical5.GetHasProp`), ordre vérifié sur
    `noir.sav` (20, les premières de la Boîte Parure) et `noire-2.sav` (16) ;
  - Gratte-Ciel Noir / Arbre Creux Blanc : les drapeaux `FE_INF_AREA*_ARRIVAL` sont des scènes d'arrivée, pas une
    progression fiable : comptés par les médailles ; Pokémon de N : aucune trace trouvée (seulement `SYS_FLAG_NPOKE_OPEN`).
- Conditions nouvelles : `K:n`, `SB:champ:v` (Métro de Combat : `SuperSingle`… ouvert = Chefs battus au 21e combat ;
  `SuperSingleRecord`… ≥ 49 = Chefs du mode Super battus), `PW:n`, `MD:n`, `PR:n` (parure) ; badges `Misc.Badges`, drapeaux
  `EventWork.GetEventFlag` ; CT par `PersonalInfo5BW.MachineMoves` de PKHeX.
- Vérifié sur `noir.sav` (partie finie : 52,2 % avec les parures, aucun raté) et `noire-2.sav` (2 badges : 21,0 %) ; Blanche et Blanche 2
  seulement en mémoire.

## X / Y / Rubis Oméga / Saphir Alpha (2026-11-13)
- Choix de l'utilisateur : Pokédex **national de 721** ; **Méga-Gemmes dans « Objets »**, à leur lieu, distributions
  réelles comptées (Braségalite de X / Y, Diancite) ; **pas les Pokémon reçus par cadeau mystère** (2026-11-13 :
  Diancie, Hoopa, Volcanion, et en Rubis Oméga / Saphir Alpha les 14 de sa check-list, retirés des « Rencontres » ;
  toujours dans le Pokédex) ; pas la Latiasite ni la Latiosite de X / Y (échange seulement) ;
  quêtes : **Maison de Combat** (Châtelaine au 20e combat, puis au 50e en Super : `FE_BTLHOUSE_CLEAR_*`,
  `FE_BTLHOUSE_MONUMENT_*`), **Super Training** (les 30 épreuves de la cartouche, noms `trainingstage` de PKHeX ; réussie =
  `SuperTrainBlock.GetTime1(n) > 0`), **Concours Live** (Rubis Oméga / Saphir Alpha : variable `WK_SCENE_CONTEST`, 7 à 21) ;
  enquêtes de Beladonis (X / Y) voulues mais **aucune trace trouvée** (variables sans nom dans FlagsEditorEX : à chercher
  sur une sauvegarde de X / Y qui les a faites) ; **ratés** : petite liste à la main (aucun pour l'instant).
  Check-lists : `suivi_completion_pokemon_x_y.csv`, `suivi_completion_pokemon_rubis_omega_saphir_alpha.csv`.
- `Gen6CompletionData.cs` : `python outils/completion_gen6.py <dossier> <ROM de X ou Y> <ROM de Rubis Oméga ou Saphir Alpha> MonsutaPotaru/Services/Completion/Gen6CompletionData.cs`
  (contenu de `<dossier>` : docstring du script). Quatre tables (X, Y, OmegaRuby, AlphaSapphire). ROM de l'utilisateur
  (2026-11-13) : `C:\Users\ghalh\Documents\FanGame\Jeux\3DS\Pokemon X.3ds` et
  `…\Pokemon Omega Ruby (Europe) (En,Ja,Fr,De,Es,It,Ko) (Rev 2).3ds`, déjà **déchiffrées** (Y, Soleil, Lune, Ultra-Soleil
  aussi, même dossier ; Rubis Oméga aussi installé dans Citra).
- **Pas de désassemblage pour la 3DS**, scripts compilés illisibles : tout vient des listes de **FlagsEditorEX**
  (`flags_gen6xy_en.txt`, `flags_gen6oras_en.txt` : drapeaux et variables, objets au sol `FV_FLD_ITEM_n`, cachés
  `FLAG_HIDEITEM_n`, cadeaux décrits en X / Y « Received … from … ») et des check-lists. Lieux anglais → PKHeX
  (`text_xy_00000_en/fr.txt`, une liste pour les quatre jeux) ; apostrophe typographique de PKHeX remplacée.
- **Dresseurs** (2026-11-13) : lus dans les ROM par `outils/completion_gen6_rom.py` (formats dans sa docstring : RomFS,
  GARC, LZ11, conteneur « ZO » des zones, scripts Pawn / AMX compressés, textes chiffrés). Drapeau = 0x6CC + numéro du
  dresseur (`TRID_NULL` de FlagsEditorEX, le même dans les quatre jeux). Comptés :
  - les **personnages des cartes** dont le script est 3000 + numéro (5000 + : second d'un duo) : le jeu lève le drapeau
    (287 dans rubis-omega.sav) ;
  - ceux dont un **script de zone lève le drapeau** : une fonction locale fait `add.c 0x6CC` puis appelle la native
    `0x13413496` (lever un drapeau ; `0x133daa6a` le teste, `0xaccbbbd7` l'efface : déduit des usages et de la
    sauvegarde) : arènes de Rubis Oméga (lancées par script), familles de la Route 111, et en X / Y les dresseurs d'arène
    (levés d'office par le champion, comme en 1re génération ; quatre Kinésistes de l'Arène de Flusselles n'existent
    qu'ainsi) ;
  - ceux que FlagsEditorEX situe et que la ROM ne montre pas : Dresseurs Aériens, dresseurs d'Illumis, Pat & Joe ;
  - **pas les combats lancés par script sans cet appel** (natives de combat `0x179b019f`, `0x0b144ec1`, qui ne lèvent
    rien elles-mêmes : les familles de la Route 111 sont combattues par `0x0b144ec1` puis levées une à une) : rival,
    champions de X / Y, Lysandre, Team Flare, Amaryllis, sbires de Poivressel ; pas les classes Champion(ne)(s),
    Conseil 4, Maître (Histoire), ni les revanches (« Rematch » dans FlagsEditorEX).
  Lieu : en-tête de la zone (lieu de PKHeX) ; arène reconnue à sa musique (17) → « Arène de … » de la liste d'ordre, rangée
  avec son badge. X et Y : mêmes données (comparées) ; Saphir Alpha : la ROM de Rubis Oméga, sbires Aqua et Magma échangés
  (`OTHER_TEAM` ; 29 de chaque, aucun Aqua battu dans rubis-omega.sav). Combats multiples (7 arguments) : le premier est
  le partenaire. Équipe affichée, pas le nom (comme les autres générations), bien que la ROM donne classes et noms
  français.
- Arène de Lem (X / Y) : ses dresseurs (quiz) n'ont pas de drapeau levé : aucun dresseur à la Tour Prismatique.
- Histoire : badges (`SAV6.Badges`), objets rares du sac (`K:n`), drapeaux nommés (`SYS_FLAG_GAME_CLEAR`,
  `SYS_FLAG_CAPTURE_*` en Rubis Oméga / Saphir Alpha), **variables de scène** nommées de FlagsEditorEX (`W:n:v`,
  `EventWork6.GetWork`, numéro direct). X / Y : **Conseil 4** par les drapeaux `FE_PLR0302_BIGFOUR2_01` à
  `FE_PLR0602_BIGFOUR3_01` (0x177 à 0x17A, levés par le script de chaque salle : 251 Brasier / Malva → 0x177, 252
  Barrage / Narcisse → 0x178, 253 Alliage / Thyméo → 0x179, 254 Guivre / Dracéna → 0x17A), « ou Panthéon » (sans doute
  effacés pour les revanches) ; la plupart des autres drapeaux de la seconde moitié n'ont pas de nom ; Rubis Oméga / Saphir Alpha : `SYS_FLAG_ZENKOKU_SET` n'est pas levé dans
  `rubis-omega.sav` (Panthéon et Delta faits) : pas d'étape « Pokédex National ».
- Objets : **chaque CT et CS** (boutiques, Maison de Combat, cadeaux sans drapeau) par **possession** (`K:n`, elles ne se
  jettent pas), sauf celles qu'un drapeau d'objet au sol compte déjà ; Méga-Gemmes par possession **au sac ou tenue**
  (`H:n` : la plupart n'ont pas de drapeau nommé ; les 12 `FE_FLD_MEGASTONE_GET_n` de X / Y ne disent pas laquelle).
  Exclus : objets cachés « (recurring) », cadeaux quotidiens « [Daily] », diplômes, échanges d'objets.
- Pièges :
  - un nom d'objet repris d'une génération précédente (Clé Hangar, Passe Bateau, Météorite) a plusieurs numéros : le
    générateur prend le dernier jusqu'à 775 (sinon « Clé du Hangar (DPPt) ») ;
  - planques : Magma seulement en Rubis Oméga, Aqua seulement en Saphir Alpha (`HIDEOUTS`) ;
  - Lati@s : `SYS_FLAG_CAPTURE_RATHIOSU` levé par le cadeau de l'Île du Sud (vérifié sur `rubis-omega.sav`) ;
  - Rayquaza : `SYS_FLAG_CAPTURE_REKKUUZA` pas levé dans `rubis-omega.sav` alors que Deoxys l'est : `|D:384` ;
  - Badge de Norman : lieu « Arène de Clémenti-Ville » (Clémenti-Ville est déjà un lieu du début : la page regroupe par lieu) ;
  - X / Y : la Bicyclette a deux numéros (450, 713) ; l'oiseau légendaire errant dépend du starter : une étape à trois.
- Vérifié sur `rubis-omega.sav` (partie finie, Delta : 41,0 %, aucun raté) dans le navigateur ; X, Y et Saphir Alpha
  seulement en mémoire (pas de sauvegarde, promise par l'utilisateur).

- **Ratés** des dresseurs : aucun (choix de l'utilisateur, 2026-11-13). Les personnages cachés au départ ne se savent pas
  (scripts compilés) : des sbires cachés après l'histoire donneraient de faux ratés en début de partie. Dans
  rubis-omega.sav, 2 sbires Magma de la planque non battus et cachés (drapeau d'apparition 537) restent « à faire ».
- Vérifié sur `rubis-omega.sav` : 291 dresseurs sur 375, toutes les arènes ; et sur `y.sav` (2026-11-13, début de
  partie : 1 badge, 11 h) : 50 dresseurs sur 261, l'Arène de Neuvartault complète (levée par le jeu), **aucun** drapeau
  pour Violette, le rival, Sannah, Tierno ni la Team Flare (la règle des combats lancés par script tient), Conseil 4 pas
  encore. Rien d'autre de levé hors de la table, sauf le Château de Combat.
- **Château de Combat** (X / Y, choix de l'utilisateur, 2026-11-13 : dans les **quêtes annexes**) : ses nobles lèvent
  leur drapeau de dresseur (20 dans `y.sav`) sans être sur une carte ni dans un script de zone. Une étape par noble
  (classes `NOBLES` du générateur, sans lieu dans la ROM) : 75, les doublons de même titre et même nom (champions en
  Marquis, deux équipes chacun) en « l'un ou l'autre », faute de savoir si les deux viennent. Restaurants d'Illumis et
  Maison de Combat : aucun drapeau de dresseur vu.
- Guide du joueur (chapitre « Complétion ») à jour pour la 6e et la 7e génération (2026-11-13).
- **Méga-Gemmes de Rubis Oméga / Saphir Alpha** : Dracaufite Y et Mewtwoïte Y gardées (choix de l'utilisateur,
  2026-11-13), bien que sa check-list les note absentes de la liste des Méga-Gemmes et que Mewtwo soit introuvable dans
  ces jeux (`ORAS_MEGA` du générateur).

### Médailles du PGL (2026-12-05)
- Choix de l'utilisateur : dans les **quêtes annexes**, un lieu par catégorie (« Médailles : Aventure / Combat /
  Passe-temps »), une étape par palier, **toutes celles qui laissent une trace** ; seuils « souvent » / « beaucoup »
  cherchés (laissées de côté sans seuil trouvé) ; médailles en ligne comptées quand le compteur le montre (le PSS par
  Internet n'existe plus : elles restent « à faire »).
- Le jeu ne garde pas les médailles : le PGL les déduisait de la sauvegarde. Table écrite à la main dans `Gen6Medals.cs`
  (pas dans le générateur, dont les fichiers ne sont pas sur ce PC), ajoutée aux tables de `Gen6CompletionData` par
  `Gen6Completion.Steps`. Noms : Pokébip (« Médailles » de X / Y : 168 ; de Rubis Oméga / Saphir Alpha : 158 sur 159,
  la « 50 Panthéons » manque, reprise de Serebii) ; seuils des « souvent » : **Poképédia** (« Médaille », X / Y seulement,
  repris pour les mêmes médailles de Rubis Oméga / Saphir Alpha ; 2026-12-05, sur indication de l'utilisateur ; Bulbapedia
  refuse les lectures automatiques). Écart : « Sociable par Profession » à 100 000 sur Poképédia, 10 000 sur Pokébip,
  Serebii et PokéWiki : 10 000 gardé. PokéWiki met Vol, poubelles et télévision à une fois, Poképédia à 10 : 10 gardé.
- Conditions propres (`Gen6Medals.Test`, docstring de la classe) : **compteurs du jeu** `RC:i:n` (bloc des records,
  `RecordBlock6`, noms de `RecordLists.RecordList_6` de PKHeX ; `RC:i/j:n` = somme), entrées au **Panthéon** `HF:n`
  (`HallOfFame6.GetInsertIndex(out clears)` : 2 dans `rubis-omega.sav`, record 100 « Champion Title Defense » à 1),
  meilleure série de la **Maison de Combat** `MS:style:n` (normal ou Super), **O-Aura** `OP` (les 17 de niveau 1, pas
  Soin Total), records du **Super Training** `SR:n`, points de **Style** `SY:n` (X / Y, `Situation6.Style` : Illumis à
  25, 90, 190, 255), **Pokédex** `PD:dex[:type]` (capturés, sans les fabuleux,
  `SpeciesCategory.IsMythical` ; listes de Kalos et de Hoenn de `LivingDexGames`, types de la 6e génération).
- Compteurs retenus (index PKHeX) : pas 0, sauvegardes 1, vélo 3, combats 4, pêche 8, œufs 9, évolutions 10, échanges
  12+16+20, combats en Link 13+17+21, argent dépensé au Poké Mart 25, poubelles 69, télévision 26, surnoms 32, achats 24,
  soins au Centre 11, Pension 27, Trempette 102 (tous au seuil 10), pourboires 37 à 58 (somme en Pokédollars, 10 000 ;
  `y.sav` : 100 au cameraman, à la soubrette et au majordome, comme les « Last Tip » 130, 138, 139), Honor Ball 33,
  maison natale 101, PSS 61+62, O-Aura utilisées 78, fossiles 118, 50 captures en un jour 112,
  Vol 146 (seuil 10), Lutte 103 (« Irréductible »), attaque sur un adversaire immunisé 104 (« Roi de la Gaffe »), Tests de Combat 120, score 122,
  expérience en un jour 29, Points Combat gagnés 34, baies 74, mutations 75, Poké Récré 155, Super Training 66,
  anniversaire 60, Poké Miles reçus 64, Safari des Amis / Parc Safari 77 ; Rubis Oméga / Saphir Alpha : Cherch'Objet
  176, mode discret 84, Plongée 172, **Pokémon cachés = utilisations du DexNav (88, « Times DexNav Used »)** (supposé : 300 dans
  `rubis-omega.sav`), chromatique 179, bases secrètes 168+169, Registre Dresseurs 177, concours 81, drapeaux 80 ;
  Épisode Delta fini = Deoxys (`E:2938`), « Concours Live Niveau Master » = `W:215:17`, « Héritier en Herbe » (X / Y) =
  Méga-Anneau reçu.
- **Titres du Château** (X / Y) : un noble de ce titre ou d'un titre supérieur battu (on ne combat que des nobles de son
  titre ou en dessous) ; un titre gagné sans avoir encore battu un noble de ce rang reste « à faire » (aucune trace du
  titre trouvée). `y.sav` : Vicomte.
- **Laissées de côté** (liste complète : `docs/medailles-pgl.csv`) : sans compteur trouvé (Superbement Efficace,
  100 attaques super efficaces) ; en X / Y Roi de la Fashion (40 vêtements : format du bloc de la mode inconnu) et
  Maître des Figures (seuil non donné) ;
  sans trace (classements des matchs classés, compétitions Internet, Dream World, liste d'amis de la console, étoiles
  des jeux de la Poké Récré, Club Poké Miles et photo du PGL, vidéo PR diffusée) ; rangs du Club de Combat (codage du
  record 121 inconnu) ; Conquérant du Ciel (X / Y : Dresseurs Aériens pas repérés dans la table) ; Fabuleux
  Explorateurs (aucun compteur de Mirages trouvé : les records 91 à 99 sont à 0 dans `rubis-omega.sav`).
- Vérifié sur `rubis-omega.sav` (40 médailles sur 126) et `y.sav` (18 sur 116) ; X / Y avancé : seulement en mémoire.

## Soleil / Lune / Ultra-Soleil / Ultra-Lune / Let's Go (2026-11-13)
- Choix de l'utilisateur : les trois paires de jeux ; **dresseurs des routes** (2026-11-19) **et combats lancés par un
  script** (2026-11-20 ; voir « Dresseurs » ; pas Let's Go) ;
  **cristaux Z dans « Objets »**, à leur lieu, par possession (ceux des épreuves comptent déjà dans l'histoire, pas en
  double) ; quêtes : **Arbre de Combat**, **Zygarde** (Boîte, Cœurs, chaque Cellule), **Scanner des Îles** (déconseillé :
  seule trace, le Pokédex ; voulu quand même), **Experts et Coachs de Let's Go** (Coachs : aucune trace trouvée, laissés
  de côté) ; Pokédex national (802, 807 ; Let's Go : les 151, Meltan, Melmetal) ; distributions réelles comptées
  (cristaux Z distribués, Meltan / Melmetal de Pokémon GO) ; **pas les Pokémon reçus par cadeau mystère** (2026-11-13 :
  Magearna et le Pikachu Casquette Partenaire par code QR, Marshadow, Zeraora ; `MYSTERY_GIFT` du générateur), **ni Mew
  de la Poké Ball Plus** (Let's Go, même jour) ; tous toujours dans le Pokédex. Ces retraits ont été faits dans
  `Gen7CompletionData.cs` à la main (14 lignes) faute des check-lists pour relancer le générateur, modifié pour donner le
  même résultat. Check-lists : `Completion_Pokemon_Soleil_Lune.csv`, `_UltraSoleil_UltraLune.csv`,
  `_LetsGo_Pikachu_Evoli.csv`.
- `Gen7CompletionData.cs` : `python outils/completion_gen7.py <dossier> <ROM de Soleil> <ROM de Lune> <ROM d'Ultra-Soleil> MonsutaPotaru/Services/Completion/Gen7CompletionData.cs`
  (contenu de `<dossier>` : docstring du script ; ROM : `C:\Users\ghalh\Documents\FanGame\Jeux\3DS\Pokemon Sun (USA)…3ds`,
  `Pokemon Moon (USA)…`, `Pokemon Ultra Sun (USA)…`, déchiffrées ; environ 3 minutes). Six tables (Sun, Moon, UltraSun, UltraMoon, LetsGoPikachu,
  LetsGoEevee). `completion_gen7_ordre.json` : **tous** les lieux dans l'ordre de l'aventure, écrits à la main (un lieu
  absent arrête le script) ; les quêtes sont groupées par activité (« Arbre de Combat », « Zygarde », « Scanner des Îles »,
  « Experts Pokémon », « Après la Ligue »), le lieu dans la précision.
- Sources : listes de **FlagsEditorEX** (`flags_gen7sm_en.txt`, `flags_gen7usum_en.txt`, `flags_gen7blgpe_en.txt`) ;
  lieux et noms de PKHeX ; lieux des cellules Zygarde dans l'éditeur de PKHeX (`PKHeX.WinForms/.../SAV_ZygardeCell.cs`,
  anglais, seul le lieu principal est traduit, plus jour / nuit).
- Numéros : Soleil / Lune et Ultra : `SAV7.EventWork.GetEventFlag(n)`, n = numéro de FlagsEditorEX (4 000 drapeaux en
  Soleil / Lune, 4 960 en Ultra : numéros différents entre les deux paires). Let's Go : `EventWork7b.GetFlag(n)`, n brut
  de FlagsEditorEX (`FSYS_GAME_CLEAR` = 0x80, début des drapeaux système).
- Histoire : les **épreuves par leur cristal Z** dans le sac (`K:n`, poche des cristaux, 807 à 835 et 927 à 932 ; le
  numéro « tenu », 776 et suivants, n'est jamais dans le sac) : `FE_SIREN_COMPLETE_01` à `08` existent mais leur ordre
  (Feu / Plante ?) n'est pas sûr. Grandes épreuves : cristal **ou** tampon du Passe Dresseur (`PS:n`, `Misc7.Stamps`,
  `Stamp7` de PKHeX : 1 Mele-Mele à 4 Poni) ; Poké Montures (`SYS_FLAG_*_RIDE_OPEN`), Bracelet Z, flûtes, Canne, Ligue
  (`SYS_FLAG_GAME_CLEAR`), Necrozma (Ultra : `SYS_FLAG_CAPTURE_NECROZMA`). Let's Go : badges `FSYS_GYM_CLEAR_*`,
  Techniques Secrètes `FSYS_HIDEN_OPEN_*`, Scope Sylphe et Poké Flûte (sac), `FSYS_GAME_CLEAR`.
- Objets : au sol (« … item ball disappeared ») et cachés de FlagsEditorEX, cadeaux décrits de Let's Go (pas les tenues) ;
  exclus : `[unused?]`, « (recurring) », cadeaux quotidiens, nectars ; CT restantes par possession (lieux de la
  check-list) ; Méga-Gemmes de Let's Go par possession (poche Combat).
- Conditions nouvelles : `PS:n`, `BT:mode:super:n` (`BattleTree7.GetTreeStreak`, meilleure série : 0 Solo, 1 Duo,
  2 Multi), `ZC:n` (cellule ramassée : `GetZygardeCell(n) == 2` ; 1 = seulement visible), `TF:n` (titres de Let's Go,
  `EventWork7b.GetTitleFlag` : 1 à 153 les Experts dans l'ordre du Pokédex de Let's Go, 154 Grand Maître, 155 Maître de
  Combat ; d'après le commentaire de PKHeX, pas vérifié sur une sauvegarde).
- Pièges :
  - des descriptions de FlagsEditorEX sont fausses : `FV_SUB423_LUNASOL` « Solgaleo/Lunala Captured » est levé dans
    `ultra-soleil.sav` en début de partie (pas utilisé) ; « Found Found Max Elixir » ; noms anglais à corriger
    (`ITEM_FIXES` : « Health Wing », « Leach Life »…) ;
  - PKHeX ajoute des précisions aux noms en double (« Normazélite [Z] », « Passe Bateau (GP/GE) ») : retirées
    (`Gen7Completion.Clean`) ; ses noms de capacités ont l'apostrophe typographique (« CT01 Coup d’Boule ») ;
  - Ultra : les cellules Zygarde se ramassent **avant** la Boîte (20 dans `ultra-soleil.sav`, sans la Boîte) ;
  - Let's Go : échanges contre une forme d'Alola, drapeaux `FE_FIELD_TRADE_FIRST_01` à `08` sans description, **ordre
    supposé** (celui du voyage) ; Cœurs de Zygarde d'Ultra : lieux inconnus (« Zygarde » sans précision).
- Vérifié sur `ultra-soleil.sav` (début d'Akala : 13,1 %, aucun raté, 80 objets tous à Mele-Mele et au début d'Akala) dans
  le navigateur ; Soleil, Lune, Ultra-Lune et Let's Go seulement en mémoire.

### Dresseurs (2026-11-19, 2026-11-20)
- Dresseurs des routes (180 en Soleil / Lune, 239 en Ultra) et combats lancés par un script (81 et 140 lignes, depuis le
  2026-11-20 ; hors combats déjà dans l'histoire ; « Lieu inconnu » sans lieu ; variantes en une ligne) ; Ultra-Lune =
  Ultra-Soleil (vérifié sur sa ROM) ; pas Let's Go. Lus dans les ROM par `outils/completion_gen7_rom.py`. **Tout le détail
  pour reprendre** (état, ROM, formats, code du jeu, méthodes, impasses, pistes) : `completion-gen7-dresseurs.md`.

### Reprendre sur un autre PC (7e génération)
- **Régénérer la table** : rien du `<dossier>` n'est dans le dépôt. Le recréer (un dossier temporaire) avec :
  - `flags_gen7sm_en.txt`, `flags_gen7usum_en.txt`, `flags_gen7blgpe_en.txt` :
    `https://raw.githubusercontent.com/fattard/FlagsEditorEXPlugin/main/flagslist/<fichier>` (sous Windows, `curl` a
    besoin de `--ssl-no-revoke`) ;
  - de PKHeX (`git clone --depth 1 --filter=blob:none --sparse https://github.com/kwsch/PKHeX.git`, puis
    `git sparse-checkout set PKHeX.Core/Resources/text "PKHeX.WinForms/Subforms/Save Editors/Gen7"`) :
    `text/locations/gen7/text_sm_00000_en.txt`, `_fr.txt`, `text_gg_00000_en.txt`, `_fr.txt`,
    `text/items/text_Items_en.txt`, `_fr.txt`, `text/other/en/text_Species_en.txt`, `text/other/fr/text_Species_fr.txt`,
    `PKHeX.WinForms/Subforms/Save Editors/Gen7/SAV_ZygardeCell.cs` ;
  - les trois check-lists de l'utilisateur, **renommées** : `Completion_Pokemon_Soleil_Lune.csv` →
    `suivi_completion_pokemon_soleil_lune.csv`, `Completion_Pokemon_UltraSoleil_UltraLune.csv` →
    `suivi_completion_pokemon_ultra_soleil_ultra_lune.csv`, `Completion_Pokemon_LetsGo_Pikachu_Evoli.csv` →
    `suivi_completion_pokemon_lets_go.csv`.
  - les ROM déchiffrées de Soleil, Lune et Ultra-Soleil (voir plus haut).
  - Puis `python outils/completion_gen7.py <dossier> <ROM de Soleil> <ROM de Lune> <ROM d'Ultra-Soleil> MonsutaPotaru/Services/Completion/Gen7CompletionData.cs` : la table
    régénérée doit être identique à celle du dépôt (`git diff` vide) ; sortie attendue : Sun / Moon `Story 28,
    Trainers 261, Items 408, Encounters 25, Quests 134`, Ultra `30, 379, 482, 58, 140`, Let's Go `17, —, 331, 29, 158`
    (comptes repris par `CompletionGen7Tests`).
- **Explorer une sauvegarde** : un petit projet console dans un dossier temporaire, avec le paquet `PKHeX.Core` de la
  même version que `MonsutaPotaru.csproj` (26.10.18) ; `SaveUtil.GetSaveFile(octets)`, puis lister
  `EventWork.GetEventFlag(n)` levés (SAV7) ou `EventWork.GetFlag(n)` (SAV7b) avec les noms de FlagsEditorEX (colonne 7),
  `EventWork.GetWork(n)`, le sac (`Inventory.Pouches`), `Misc.Stamps`, `GetZygardeCell(n)`, `BattleTree.GetTreeStreak`.
- **Tester** : `dotnet test … --filter "FullyQualifiedName~Completion"` ; sans `showdown/node_modules`, les tests des
  combats échouent (`npm ci --prefix showdown` les fait passer).
  - Test de mutation de `Completion.cs` (2026-11-28, `docs/qualite-tests.md`) : 87,1 % → 95,1 %. Chaque sorte de
    condition se vérifie dans les deux sens, avec une valeur voisine qui ne compte pas : une condition « + » avec un
    atome de moins (Hangar Frigorifique de Noir) ; mode Super du Métro et de l'Arbre de Combat ; Zarbi de DÉ/PS vu
    seulement chromatique ; statue voisine non possédée ; objet caché d'Épée à l'état 2 (« il reviendra », compte) et à
    l'état 1 (non) ; listes d'Écarlate / Violet lues jusqu'à la dernière place, clé présente mais marquée 0 non comptée.
    Statues de DÉ/PS dans un test : `Underground.ReadItems()`, `Count` changé, puis `WriteItems`.
  - Non testable : une sauvegarde d'Écarlate / Violet sans le bloc 0x28E475DE (avant la version 2.0.2). `SwishCrypto.Encrypt`
    refuse les blocs sans type d'une sauvegarde vierge, et aucune vraie sauvegarde n'est dans le dépôt.

## Épée / Bouclier / Diamant Étincelant / Perle Scintillante / Légendes Arceus (2026-11-13)
- Choix de l'utilisateur : les trois jeux d'un coup ; **DLC d'Épée / Bouclier toujours comptés** (Isolarmure et
  Couronneige dans les sections normales, à leur lieu) ; Pokédex d'Épée / Bouclier = **Pokémon présents dans le jeu**,
  c'est-à-dire les trois Pokédex régionaux (584 espèces, une forme suffit : `Gen8Completion.SwordShieldPokedex`, d'après
  `PokeDexIndex`, `ArmorDexIndex` et `CrownDexIndex` de PKHeX ; pas ceux qui ne viennent que de HOME, comme Mew) ;
  DÉ/PS : national de 493 ; Légendes Arceus : les 242 de Hisui, **trois étapes par espèce** (capturé, recherche au
  niveau 10, Parfait : `PokedexSave8a.IsComplete` / `IsPerfect`), soit 726 étapes dans la section Pokédex (texte
  « #722 Brindibou », l'étape en précision ; **une case par espèce** dans la grille, à trois pastilles : voir « Pokédex
  de Légendes Arceus : une case, trois pastilles ») ; **pas de
  dresseurs** ; **CT et DT par possession** (une DT apprise sort du sac et redevient « à faire » : choix assumé) ;
  missions d'Arceus laissées de côté en attendant une sauvegarde ; quêtes : Tour de Combat, collections (Taupiqueur,
  Flammes Étranges, Zarbi), concours et souterrains de DÉ/PS, rangs et Monarques d'Arceus, **quand une trace existe**.
- Check-lists : une par jeu ou paire, renommées pour le générateur (voir « Check-lists de l'utilisateur »).
- `Gen8CompletionData.cs` : `python outils/completion_gen8.py <dossier> MonsutaPotaru/Services/Completion/Gen8CompletionData.cs`
  (contenu de `<dossier>` : docstring du script : FlagsEditorEX `flagslist/flags_gen8*_en.txt` ; de PKHeX
  `Resources/text/locations/gen8`, `gen8b`, `gen8a`, `text/items`, `text/other/en` et `fr`,
  `text/game/underground_bdsp/text_ug_item_fr.txt`, `Saves/Substructures/Gen8/BS/UgItemUtil.cs`). Cinq tables (Sword,
  Shield, BrilliantDiamond, ShiningPearl, LegendsArceus) ; sortie attendue : Épée / Bouclier `Story 30, Items 525,
  Encounters 71, Quests 149`, DÉ/PS `20, 562, 34, 469`, Arceus `16, 0, 17, 145` (comptes repris par `CompletionGen8Tests`).
  Ordre des lieux : ceux des lignes « Histoire » de la check-list (`story_order`) et `ANCHORS` du script (un lieu sans
  rang arrête le générateur). Les fichiers du `<dossier>` ne sont pas dans le dépôt.
- **Lecture** :
  - Épée / Bouclier et Arceus : sauvegarde en **blocs** (`SCBlockAccessor`) ; un drapeau de FlagsEditorEX (clé de 64 bits)
    est le bloc des 32 bits du bas, booléen (`Bool2` levé, `Bool1` baissé) : condition `X:clé` ; valeur numérique
    `XV:clé:n` (rang du Groupe Galaxie `0x50FE632A`, Flammes Étranges par région `0x8B18ADE5`… : `SaveBlockAccessor8LA.cs`
    de PKHeX). Une **sauvegarde vierge de PKHeX n'a pas ces blocs** (et ses blocs numériques sont sans type :
    `ChangeStoredType` dans les tests) : le test d'Épée part de `epee.sav` ;
  - objets cachés d'Épée / Bouclier : **trois blocs de 512 × 4 octets** (`0x6148F6AC` jeu, `0xE479EE37` Isolarmure,
    `0xE579EFCA` Couronneige ; repris de `FlagsGen8SWSH.cs` de FlagsEditorEX), état au premier octet (2 : ramassé,
    reviendra ; 3 : pour de bon) : `HI:n`. Exclus : « (recurring) », « random », sans lieu. `epee.sav` vient d'une version
    sans DLC : les deux autres blocs manquent (jamais faits), et son Pokédex ne connaît que Galar ;
  - **badges d'Épée / Bouclier** : `SAV8SWSH.Badges` est un **masque de bits** (`epee.sav` : 7 = 3 badges, comme
    `FSYS_GYM_CLEAR_FIRST` à `THIRD`) ;
  - DÉ/PS : `FlagWork8b` (`E:n` = `GetFlag`, `SF:n` = `GetSystemFlag`, numéros de FlagsEditorEX) ; **badges** = drapeaux
    système 124 à 131 (`FlagWork8b.BadgeCount`), supposés dans l'ordre des arènes de Diamant / Perle ; concours Master
    `SYS_FLAG_CON_*_MASTER` (9 à 13) ; Tour de Combat : `FE_TOWER_MASTER_WINED` et `BattleTowerWork8b.MasterRankMax` ≥ 10
    (`BTM:10`) ; Zarbi : `Zukan8b.GetHasFormFlag(201, forme)` (`UF:n`) ; statues : `UndergroundItemList8b.ReadItems()`
    (`UG:n`, 434 statues d'après `UgItemUtil.cs`) ; Pokédex National : `Zukan8b.HasNationalDex` (`N`) ;
  - Arceus : Zarbi par le Pokédex (`PokedexSave8a.HasAnyPokeObtainFlags(201, forme)`, `LF:201:n`) ; Flammes Étranges
    comptées par région (Rusti-Cité 7, chaque région 20) : l'ordre des 107 drapeaux `MKRG_ID_*` n'est pas sûr, la n-ième
    étape d'une région est faite dès que n Flammes y sont trouvées.
- CT : Épée / Bouclier, `Tm` 1 à 100 = CT00 à CT99 (`PersonalInfo8SWSH.MachineMovesTechnical`), 101 à 200 = DT00 à DT99
  (`MachineMovesRecord`) ; DÉ/PS : CT01 à CT100 = `Gen4CompletionData.TmMoves` (les CS de Diamant / Perle devenues CT93 à
  CT100, dans le même ordre ; `PersonalInfo8BDSP.MachineMoves` est interne à PKHeX). En DÉ/PS, une même CT peut être au
  sol à deux endroits (route et Grands Souterrains) : deux étapes.
- Pièges :
  - **caractère invisible** dans une expression régulière écrite par un heredoc Python (le `\1` d'un remplacement devenu
    l'octet 0x01) : sous-lieux des Grands Souterrains vides ; et un heredoc avec des apostrophes a cassé la commande :
    écrire ces textes avec l'outil d'écriture ou d'édition de fichiers ;
  - objets d'une seule version dans FlagsEditorEX : « (Sw) », « (Sh) », « (BD) », « (SP) » en fin de description ;
    « (fossil spot) » (fossile au hasard) exclu ; apostrophe typographique dans les noms d'objets de PKHeX (« King’s Rock ») ;
  - échanges d'Épée / Bouclier : `FSYS_NPC_TRADE_01` à `11` rapprochés des lignes E001 à E011 de la check-list
    (**ordre supposé**, aucune description ; les lignes d'une seule version ont chacune leur drapeau) ; ceux de
    l'Isolarmure (position variable, sans drapeau) laissés de côté ; DÉ/PS : les 4 drapeaux `IN-GAME TRADE` dans l'ordre ;
  - drapeaux **« z_… »** de FlagsEditorEX (« KReceivedGiftCharmander », « KCapturedVirizion ») : apparition d'un objet
    ou d'un Pokémon sur la carte, pas le cadeau ni la capture (celui de Salamèche est levé dans `epee.sav` au 3e badge) :
    ces rencontres passent par le Pokédex ; les objets au sol (« z_r0101_ItemNormal_0 ») restent justes (ramassés) ;
  - montures d'Arceus : `FSYS_RIDE_OPEN_01` (Cerbyllin), `03` (Ursaking), `05` (Paragruel) et `07` (Farfurex) ont un nom
    dans FlagsEditorEX ; Gueriaigle (sans doute `09`) pas compté ;
  - Pokémon débloqués par la sauvegarde d'un autre jeu (Pikachu / Évoli Gigamax de Let's Go, Jirachi de DÉ/PS, Darkrai et
    Shaymin d'Arceus) comptés ; cadeaux mystère de DÉ/PS (Darkrai, Shaymin, Arceus) et Mew de la Poké Ball Plus non
    (`MYSTERY_GIFT` du générateur) ;
  - **pas de trace trouvée** : rang de la Tour de Combat d'Épée / Bouclier (seulement victoires et séries), missions
    d'Arceus (11 drapeaux `FEVE_SUB*` seulement), revanches des Monarques (bloc `KNobleRematchRecords` au format inconnu),
    Pokémon fixes d'Épée / Bouclier (ils reviennent), dresseurs (pas de lieu).
- Vérifié sur `epee.sav` dans le navigateur (3 badges, sans DLC : 18,6 %, aucun raté ; histoire 10/30, 202 Pokémon sur
  584, 117 objets, 2 rencontres) ;
  Bouclier, DÉ/PS et Arceus seulement en mémoire.
- Guide du joueur (chapitre « Complétion (100 %) ») à jour pour la 8e génération (2026-11-14).

## Écarlate / Violet (2026-11-14)
- Choix de l'utilisateur : **Écarlate / Violet seulement** (Légendes Z-A plus tard, avec sa check-list) ; **DLC toujours
  comptés**, à leur lieu (Le Masque Turquoise, Le Disque Indigo) ; Pokédex = les **692 espèces présentes dans le jeu**
  (catégorie « Pokédex » de sa check-list : Paldea, Septentria, Myrtille, légendaires des Friandises ; pas Mew ni ce qui
  ne vient que de HOME) ; **dresseurs**, **chaque objet au sol**, **CT par recette débloquée** (les CT d'Écarlate /
  Violet s'usent : la recette reste), **quêtes annexes qui laissent une trace** ; pas de Pokémon de cadeau mystère.
- Check-list : `completion_ecarlate_violet.csv`, renommée pour le générateur (voir « Check-lists de l'utilisateur »).
- `Gen9CompletionData.cs` : `python outils/completion_gen9.py <dossier> MonsutaPotaru/Services/Completion/Gen9CompletionData.cs`
  (contenu de `<dossier>` : docstring du script : `flags_gen9sv_en.txt` de FlagsEditorEX ; de PKHeX
  `Resources/text/locations/gen9/text_sv_00000_en.txt` et `_fr.txt`, `text/items/text_Items_en.txt` et `_fr.txt`,
  `text/other/en/text_Species_en.txt`, `text/other/fr/text_Species_fr.txt` ; la check-list). Deux tables (Scarlet,
  Violet) et le Pokédex (`Pokedex`). Sortie attendue : `Pokédex 692`, chaque jeu `Story 53, Trainers 383, Items 3750,
  Encounters 37, Quests 78` (comptes repris par `CompletionGen9Tests`). Ordre des lieux : `ORDER` du script, **tous** les
  lieux écrits à la main (route conseillée : Arènes, Dominants et Team Star mêlés, puis Septentria, puis la Myrtille).
- **Lecture** (d'après `FlagsGen9SV.cs` de FlagsEditorEX) :
  - drapeaux : un **bloc booléen** par drapeau, clé = 32 bits du bas de FlagsEditorEX (`X:clé`, comme Épée / Bouclier) ;
    **un drapeau jamais levé n'a souvent pas de bloc** (une sauvegarde vierge de PKHeX n'en a aucun : 0 sur 1 526) ;
  - variables : blocs numériques ; **badges** = « Index for received Badge … » (`WEVT_GYM_*_CLEAR`, `WEVT_NUSHI_*_CLEAR`,
    `WEVT_DAN_*_CLEAR`) : rang d'obtention, 0 tant qu'il manque (`XV:clé:1`) ; Adorables battus pareil
    (`WEVT_S1_*_CLEAR_NUM`) ;
  - **objets au sol** : liste du bloc `0x2482AD60` (paires u64 clé de FlagsEditorEX, u64 1 = ramassé ; `FI:clé`) ;
  - **dresseurs** : listes des blocs `0xF018C4AC` et `0x28E475DE` (depuis la version 2.0.2), même format, place libre
    `0xCBF29CE484222645` (`TR:clé`) ;
  - CT : `FSYS_UI_WAZA_MACHINE_RELEASE_nnn` (recette débloquée) ; nom par `PersonalInfo9SV.MachineMoves[n]` (CT001 Bélier).
- Dresseurs : FlagsEditorEX ne donne ni lieu ni équipe. **Lieu** : la zone de leur nom interne (`area09_trainer_…`) prend
  le lieu de la plupart des objets au sol de la même zone (`itemball_area09_…` ; `_dlc1` : Septentria, objets
  `itemball_su1_areaNN` ; `_dlc2` : Terra-Dôme, objets `su2_areaNN`, le biome devient le lieu) ; Clan des Monstres
  (`sp_trainer_0n`) à Jaderaude. **Texte** : classe traduite à la main (`CLASSES`, pas de source française) et prénom
  anglais de FlagsEditorEX ; genre d'après le nom interne (`_f`, `girl`, `ol` ; `_m`, `boy`, `businessman`), sinon forme
  épicène (« Musicien(ne) Noelia »), jamais d'après le prénom. **Dresseurs d'Arène** (type EVENT, `gym_*_0n`) : leur
  clé **ou** le badge (le champion ne se combat qu'après eux). Pas les combats de scénario (rival, Pepper, Team Star,
  Conseil 4 : type EVENT), ni les revanches (« _strong »), ni 66 dresseurs sans description.
- Histoire : badges, Dominants et Team Star par leur variable, pouvoirs de la monture (`FSYS_RIDE_*_ENABLE`), appli
  Pokédex, entretien de la Ligue (`FEVT_CHAMP_PASS_1ST_INTERVIEW`), fins d'histoire (`FSYS_SCENARIO_GAME_CLEAR`, `_SU1`,
  `_SU2`), Pokédex de Septentria / Myrtille, Ogerpon, Terapagos et Pêchaminus par le Pokédex. **Combats de scénario**
  (Conseil 4, Alisma, Pania, Conseil 4 de Myrtille, Kassis) : clé de dresseur de FlagsEditorEX (type EVENT, peut-être
  jamais écrite) **ou** l'histoire finie : à vérifier sur une sauvegarde.
- Objets : 4 362 objets au sol moins les CT au sol (comptées par la recette, au lieu de leur premier objet au sol, sinon
  « Machine à CT » avec le lieu de la check-list), cadeaux non-CT des représentants de la Ligue et de Muramasa (Clan des
  Monstres). Pas les objets cachés (scintillements quotidiens).
- Rencontres : Koraidon / Miraidon du Laboratoire, Dominants capturés (`NUSHI_*_AFTER_PERMANENT`), Adorables
  (`FEVT_S1_SUB_01x_CAPTURED`), Fléaux (à leur sanctuaire), Paradoxes, Meloetta, légendaires des Friandises (version de la
  check-list : `*` = version), Wushours / Shifours, Ursaking Lune Vermeille (`D:901` : un Ursaking ordinaire compte aussi),
  les trois échanges de Paldea (`FEVT_SUB_044_TRADE_A` à `C`). **Laissés de côté, sans trace** : échanges du Club de la
  Ligue (30), Miaouss de Galar de Salvio, Œuf de Jacq, Caninos de Hisui, Goinfrex chromatique (le Pokédex ne distingue
  pas la forme ni le chromatique), Fléaux montrés à Mora.
- Quêtes : pieux des Fléaux (32), revanches d'Arène (`gym_*_leader_02`, précision : la ville de l'Arène) et de la Team
  Star (`dan_*_boss_02`, `botan_02` ; précision : le repaire du chef, Pania à Mesaledo, pour la carte, 2026-12-17) :
  **clés de dresseur de type EVENT, à vérifier**, raids 3★ à 6★ débloqués, glisse du Mont Nappé (3 parcours), Chasse aux
  Monstres (3 modes), quête de Billy et O'Nare (3), diplômes du Pokédex (3), coachs spéciaux du Club de la Ligue (15),
  Gromago. Pas de trace trouvée : Grand Tournoi, contrôles de l'Académie, biomes du Terra-Dôme.
- Pièges :
  - FlagsEditorEX **inverse les lieux** de `WEVT_NUSHI_HAGANE_CLEAR` (Acier : Ferdeter, Zone Est nº 3) et
    `WEVT_NUSHI_JIMEN_CLEAR` (Sol : Désert Rôtissable) : se fier au nom ;
  - la Team Star Feu s'écrit `hono` dans les dresseurs (`dan_hono_boss_02`), `honoo` dans les drapeaux ;
  - « Glaseado » (lieu sans équivalent PKHeX) = Mont Nappé ; apostrophe typographique de PKHeX (« Grotte d’Alforneira »)
    remplacée ;
  - **heredoc** : une référence arrière de remplacement écrite par un heredoc est encore devenue l'octet 0x01, et un
    heredoc avec des apostrophes a cassé la commande (2026-11-14) : écrire ces scripts avec l'outil d'écriture de
    fichiers, et préférer une fonction (`lambda m: m.group(1)`) aux références arrière.
- **Sauvegarde vierge** (`new SAV9SV()`) : listes et variables présentes (sans type : `ChangeStoredType` dans les tests),
  drapeaux absents ; pas reconnue par `SaveUtil` une fois écrite : **pas de vérification dans le navigateur** au-delà de
  la liste des jeux. Testé en mémoire (`CompletionGen9Tests`) ; aucune vraie sauvegarde.

## All the Mons (Minecraft, 2026-11-16)
- `Services/Cobblemon/AllTheMonsCompletion.cs`, tables `AllTheMonsCompletionData.cs` générées :
  `python outils/completion_allthemons.py "<instance All the Mons>" MonsutaPotaru/Services/Cobblemon/AllTheMonsCompletionData.cs`
  (instance CurseForge, `Install` de CurseForge à côté pour le jar de Minecraft 1.21.1 et sa traduction française, dans
  `assets/objects` d'après l'index ; Node.js pour le script kubejs). Lecture du monde : `minecraft.md`.
- Choix de l'utilisateur : **toutes les quêtes** (optionnelles, chapitres « WIP » et Créatif compris) ; **tous les
  succès affichés, cachés compris** ; **titres seulement** (quêtes « Tous droits réservés » d'All the Mods, dépôt
  public), français s'il existe, sinon anglais.
- **Pokédex** (2026-12-04, choix de l'utilisateur) : troisième section, **en dernier** (Quêtes, Succès, Pokédex :
  `CompletionSections.AllTheMons`, `CompletionSections.For(jeu)` donne l'ordre de la page ; l'adresse sans `section`
  reste les quêtes). Espèces : le National du living dex All the Mons (1 025, puis Piglich 9901 et Creepyon 9902), une
  case par espèce quelle que soit la forme. **Faite si capturée** (une de ses formes à `knowledge: "OWNED"` dans
  `pokedex/xx/<UUID>.nbt`, NBT **non compressé** : `speciesRecords` → espèce → `formRecords` → forme) ; « SEEN » :
  seulement vue, précision `AllTheMonsCompletion.Seen` (« vu ») dans la bulle (« vu, pas encore capturé »). Identifiant
  d'espèce → numéro : `CobblemonPokemon.DexNumberOf`. Images : celles des cases du living dex
  (`AllTheMonsLivingDex.NationalSprite` ; Piglich et Creepyon dans `wwwroot/minecraft/pokemon`).
- **Poids** : **chaque section pour un tiers** (choix de l'utilisateur du 2026-12-04, à l'ajout du Pokédex ; avant :
  chaque étape pesait autant, `CompletionProgress.ByStep`, supprimé). Le Pokédex d'All the Mons entre dans la ligne
  « Pokédex » des statistiques, avec ceux des jeux.
- Écartées par nous (signalé à l'utilisateur) : les 60 **notes de licence** d'All the Mods, une par chapitre (invisibles,
  optionnelles, seulement des cases à cocher : visibles en mode édition seulement, jamais faisables). Les 6 vraies quêtes
  secrètes (invisibles jusqu'à être faites : trident d'Allthemodium, « But why? »…) restent.
- Quêtes (`config/ftbquests/quests`, SNBT) : chapitres triés comme le livre (sans groupe d'abord, puis
  `chapter_groups.snbt`, puis `order_index`) ; quêtes d'un chapitre par position (y puis x). Titres : `quest.<id>.title`
  des fichiers `lang/fr_fr(.snbt|/…)` puis `en_us` (fusionnés par ftbquestslangsplitter) ; sans titre, comme le jeu,
  celui de la première tâche (`task.<id>.title`, sinon nom de l'objet ×quantité, du monstre, du succès, de la
  structure…). Codes `&6` retirés. Progression : `completed` du fichier de l'équipe (identifiants de quêtes, tâches et
  chapitres faits, avec la date).
- Succès : `data/<mod>/advancement(s)/**.json` du jar de Minecraft, des 394 jars (jars imbriqués compris), des
  datapacks, `global_packs` et `kubejs/data` (le dernier chargé gagne), plus ceux créés par
  `kubejs/server_scripts/modpack/advancements.js` (`ServerEvents.generateData` : script exécuté par Node avec
  `Utils.newMap`, `Java.loadClass`… simulés ; 26 succès « Pika Star »). Compté s'il a un `display`, remonte à une
  racine qui en a un (les 24 450 recettes, sous `minecraft:recipes/root` sans écran, tombent) et ses
  `neoforge:conditions` sont remplies (`mod_loaded` d'après les `mods.toml` ; condition inconnue = remplie : 5 succès de
  Gateways écartés). Onglets : ceux de Minecraft dans l'ordre du jeu, puis par titre ; dans un onglet, l'arbre en
  profondeur. Progression : `"done": true`.
- Relevé du 2026-11-16 (All the Mons 2.1.0) : 71 chapitres, 4 656 quêtes ; 50 onglets, 1 735 succès (929 titres en
  français). Monde de test Kantalia : 62 quêtes, 34 succès, 1 espèce capturée et 8 vues, 1,1 %.
- Pages : sections `ModpackQuests` (« Quêtes », adresse sans `section`, la première), `Advancements` (`?section=succes`)
  et `Pokedex` (`?section=pokedex`, grille d'images comme les jeux) ; `CompletionSections.FromSlug` prend les sections de
  la complétion (sa première par défaut, plus l'histoire). Étape cachée pas faite : « Quête cachée » / « Succès caché ».
  Monde sans l'un de ces fichiers (succès, quêtes ou Pokédex : `CobblemonSave.HasProgress`, un monde stocké avant le
  2026-12-04 n'a pas son Pokédex) : `CompletionService.NoProgressNotice` (pas pour un visiteur). 4 656 étapes s'affichent en 0,2 s (vérifié). Statistiques : les deux sections n'apparaissent
  que si une complétion les a, nommées « (All the Mons) ».
- Corrigé au passage : `ListCandidatesAsync` ne proposait aucune sauvegarde de 9e génération (`Generation <= 8`).
- **Lisibilité (2026-11-17 sur All the Mons, étendue à tous les jeux le 2026-12-04 ; choix de l'utilisateur)** : voir
  « Lieux repliables, liste ou grille » plus bas. « Intro » (Circuit Dresseur) n'a plus de quête une fois sa note de
  licence écartée : pas de ligne (70 chapitres).

## Lieux repliables, liste ou grille (toutes les complétions, 2026-12-04)
- `CompletionPage` range chaque section, **sauf le Pokédex** (sa grille d'images, sans bouton Liste / Grille), en lieux
  (`Zone` : lieu d'un jeu, chapitre du livre de quêtes ou onglet des succès d'All the Mons) repliables, **tous repliés**
  à l'ouverture : ligne = bouton (▸ / ▾, `aria-expanded`), « fait / total » (tout le lieu, filtre ou pas), barre. Lieux
  ouverts dans l'adresse (`?ouverts=` : rangs des lieux de la section dans l'ordre, sans filtre ; vidé au changement de
  section). Le filtre retire les lieux sans étape à montrer.
- **Tout déplier / Tout replier** (choix de l'utilisateur, les jeux ayant beaucoup de petits lieux) : écrivent tous les
  rangs de la section dans `?ouverts=`, ou l'enlèvent ; grisés quand il n'y a rien à faire (`AllOpen`, aucun ouvert).
- Bouton **Liste / Grille** (`SortPreferences.CompletionView`, voir `comptes.md`) : grille = `.completion-grid` de
  `.completion-tile` (`app.css`). Une case (`StepTile`) : coche, image du Pokémon s'il y en a une (silhouette s'il
  manque, comme en liste), texte, précision dessous (`.completion-tile-detail`) ; une étape ratée en rouge (`.missed`,
  ✗). Bulle (`title`) : texte entier, précision comprise, et « raté : plus faisable dans cette partie ».
- Découpage pour SonarCloud (complexité de chaque `RenderFragment`) : `Chapter` (ligne d'un lieu), `ChapterSteps`
  (liste ou grille), `StepItem` / `StepTile` (une étape).
- **Tri des lieux** (2026-12-04, choix de l'utilisateur) : « Trier par » Par défaut / Complétion (`#placeSort`) et ↑ / ↓,
  comme la vue générale ; dans l'adresse (`?tri=defaut|completion`, `?ordre=desc`), sinon le tri du compte qui regarde
  (`SortPreferences.CompletionPlaces`, ligne « Lieux d'une section » des « Tris par défaut »). Lieux : `CompletionPlace`
  (`CompletionGames.Places`), triés par `CompletionGames.SortPlaces` : par défaut l'ordre de l'aventure ou son exact
  inverse ; par complétion la part exacte d'étapes faites de **tout** le lieu (filtre ou pas ; `CompareShares`, 1 / 3 =
  2 / 6), à égalité dans l'ordre de l'aventure dans les deux sens. Le rang (`Index`, celui de `?ouverts=`) ne change pas
  avec le tri : un lieu ouvert le reste. Le tri ne touche que les lieux (étapes dans l'ordre de l'aventure) ; pas de tri
  pour le Pokédex. Garde le tri au changement de section.

## Carte de Kanto (Rouge, Bleu, Jaune, 2026-12-04)
- Bouton **« Carte de Kanto »** (plein, en gras, icône de carte en SVG : `.completion-map-button`) sur la page d'une complétion de Rouge, Bleu ou Jaune, sous le titre, à gauche de
  « Supprimer cette complétion » (choix de l'utilisateur ; `CompletionMaps.For`, null pour les autres jeux) ; il devient « Toute la partie », qui referme la carte (enlève `carte`, `lieu`, `section`,
  `ouverts`). Navigation sans `replace` : « Précédent » revient au lieu d'avant. Aussi sur les pages publiques.
- Dessin (`Services/Completion/CompletionMap.cs`, `CompletionMaps.Kanto` ; rendu `Shared/CompletionMapView.razor`) : SVG
  à nous. **Forme de la carte de Kanto de HeartGold / SoulSilver** (2026-12-05 : l'utilisateur a donné une image de 192 ×
  144 pixels « juste pour la forme de la map », pas pour les couleurs ; elle n'est pas dans le dépôt, crédit dans le
  README). 24 × 18 cases de 8 pixels, **montrées sans deux cases à gauche, en haut et à droite** (demande de
  l'utilisateur : `Left`, `Top`, 20 × 16 ; le `viewBox` coupe la côte au bord) ; villes et routes placées comme sur ce
  modèle. Avant (même jour) : la
  carte de pokered case par case, trouvée trop différente du modèle. **Côte** (`Land`) retracée par
  `outils/completion_gen1_carte.py <image>` : chaque pixel mer (bleu, ponts clairs de la Piste Cyclable et de la Route 18)
  ou terre (le reste, bleu des icônes compris), bords suivis en boucles, simplifiés (Ramer-Douglas-Peucker, 0,9 pixel),
  restes d'icônes de moins de 16 pixels² laissés ; remplissage `evenodd`. Dessinée deux fois (`.completion-map-coast`
  trait épais, puis
  `.completion-map-land`) pour n'avoir que la côte. **Style des cartes de la 4e génération** (2026-12-05, demande de
  l'utilisateur) : couleurs fixes comme une image, mer bleue, plage de sable, herbe verte, unies
  (vagues et quadrillage retirés le 2026-12-05 à la demande de l'utilisateur) ; chaque lieu dessiné deux fois, un bord sombre
  (`.completion-map-edge`, qui sert aussi à viser ; couleur du thème au survol et pour le lieu choisi) puis sa couleur ;
  villes au liseré blanc. Couleurs des lieux fixes aussi (vert foncé `#1f8f45`, pour se détacher de l'herbe ;
  jaune, rouge ; légende pareille). **Routes** (`Route` : bandes `H` / `V` de 0,62 case au milieu de leurs cases, d'après
  les tuiles de route de la carte du jeu) : rectangles qui **n'empiètent jamais** sur une autre route (l'utilisateur
  trouvait qu'elles débordaient les unes sur les autres) : une case de croisement est à une seule route, l'autre s'arrête
  au bord de sa bande, moins l'écart `Gap` (0,16 : la largeur des bords sombres des deux routes, qui se touchent sans se
  couvrir ; l'utilisateur voyait encore des routes empiéter) ; test `Kanto_RoutesNeverOverlap_NotEvenTheirDarkEdges`
  (sans exception). Dessinées d'abord, sous les villes.
  **Villes** (`Town` : leur case et la taille de leur carré, 1,3 pour Azuria, Céladopole, Safrania, Carmin sur Mer et
  Parmanie) ; une case par ville (test). **Nom d'une ville collé à son carré** (2026-12-05, demande de l'utilisateur) :
  `Town` prend un côté (`Side` : au-dessus, en dessous, à gauche, à droite, ou en coin quand les routes prennent les
  quatre côtés : `AboveRight` pour Azuria et Safrania, `BelowLeft` pour Lavanville), le nom est à 0,12 du bord
  (`LabelGap`), centré sur le côté (`dominant-baseline: central`), en gras de 0,4 case (Bourg Palette, coincé entre les
  Routes 1, 21, 17 et le bord, n'avait pas la place en 0,44). Test `Kanto_TownNamesNextToTheirSquare_OnNoRouteTownOrSpot` :
  nom collé au carré, dans la carte, sur aucune route, ville, pastille ni autre nom (largeur estimée à 0,22 case par
  lettre, mesurée dans le navigateur).
  **Donjons et bâtiments** (2026-12-05, l'utilisateur : d'abord tous en pastilles, puis « les zones dans d'autres zones
  ne doivent pas apparaître sur la map », puis « remets les sous-zones, mais que pour les routes ») : **ceux des routes
  en pastilles** (`Spot` : cercle de rayon `SpotRadius` 0,28 au liseré blanc, **au milieu de la largeur de sa route**,
  là où il est dans le jeu, sauf la Centrale, à côté de la Route 10 où est déjà la Grotte (2026-12-05, l'utilisateur :
  « à part la Centrale, les pastilles doivent se trouver sur la route ») ; nom au survol, au clavier ou choisi, sur le
  côté donné à `Spot` (comme les villes) ; lieu à part, avec sa couleur et sa page ; **dessinées en dernier**, sinon le
  nom passait sous la ville suivante) : Route Victoire (Route 23), Forêt de Jade (Route 2), Mont Sélénite (Route 3),
  Souterrain (Route 5), Grotte (Route 10), Îles Écume (Route 20), Centrale. Le numéro des Routes 5 et 10 est décalé
  (`with { LabelY = … }`) pour ne pas être sous la pastille. Test `Kanto_SpotsInTheMiddleOfTheirRoute_ButThePowerPlant_TouchingNothingElse` :
  centre au milieu d'une bande de sa route, entière dans sa longueur, numéro de la route libre, aucune autre route, ville
  ni pastille touchée, nom dans la carte sans couvrir une ville ni son nom. **Ceux des villes pas sur la carte** : `Inside` (lieu des tables → ville,
  dans l'ordre de leurs catégories) : Caverne Azurée (Azuria), S.S. Anne (Carmin sur Mer), Tour Pokémon (Lavanville),
  Repaire Rocket (Céladopole), Parc Safari (Parmanie), Sylphe SARL (Safrania), Manoir Pokémon (Cramois'Île) ; leurs
  étapes comptent dans la couleur de leur ville (`CompletionMap.Parent`). La Cave Taupiqueur, sans objectif, n'est
  nulle part. Dessin : routes, villes, pastilles. Nombres
  écrits avec un point et trois décimales au plus (`CompletionMapZone.Number`, culture invariante).
- **Couleur** (`CompletionMapArea.Status`, choix de l'utilisateur) : toutes les étapes du lieu, toutes sections
  confondues **sans le Pokédex** (lieu « Pokédex »), filtre ou pas ; vert tout fait, jaune à partir de la moitié (50 %
  pile compris), rouge en dessous ; une étape **ratée compte comme pas faite** (le lieu ne redevient jamais vert) ; gris
  sans objectif (Route 7 : une forme `<g>`, pas un lien). Bulle (`<title>`) et `aria-label` : « Argenta :
  5 / 8 objectifs faits ». Couleurs fixes (`#1f8f45`, `#ffc61a`, `#e0403a`, gris `#e4e0d2`), lieu choisi entouré de
  `--bs-primary` (`aria-current="location"`).
- Adresse : `?carte=kanto` (carte seule, « Clique sur un lieu… » à sa droite ; `?carte=1` reste compris : la première
  carte du jeu), lieu
  `?lieu=argenta` (`CompletionMaps.Slug` : minuscules sans accents, tirets ; un lieu inconnu est ignoré). Un lien de lieu
  vide `section` et **déplie toutes les catégories** de sa première section (`ouverts` : tous leurs rangs, `EveryPlace` ;
  demande de l'utilisateur, 2026-12-11) ; changer de section dans un lieu les déplie toutes aussi (`SetSection`), alors que
  sans lieu (toute la partie) tout reste replié. « Tout replier » reste possible.
- **Numéro d'une route au centre de sa plus longue bande** (calculé par `Route`, texte sombre au liseré blanc,
  `dominant-baseline: central`), demande de l'utilisateur.
- **Détail à droite de la carte** (demande de l'utilisateur) : `.completion-map-layout`, grille carte (**40 % de la largeur
  de l'écran**, `40vw`, demande de l'utilisateur, la moitié étant trop grande ; le détail garde 18rem au moins ; `position: sticky` : elle
  reste en vue en faisant défiler les étapes ; **toute la carte visible dès l'ouverture de la page, sans défiler** depuis le
  2026-12-10, demande de l'utilisateur, les îles hautes d'Alola débordaient en bas : le SVG porte ses proportions,
  `--map-ratio` = largeur / hauteur ; `app.js` mesure le haut de la grille qui la contient, `--completion-map-top`, la carte
  étant « sticky », quand une carte apparaît, par un MutationObserver, et quand la fenêtre change de taille ; sa largeur est
  `min(100%, max(100vh - --completion-map-top - 2,5rem, 18rem) × --map-ratio)`, la légende comprise. Une première version
  bornée à la seule fenêtre ne suffisait pas : l'en-tête de la page cachait le bas au chargement. Vaut pour toutes les
  cartes : une carte large comme Kalos rétrécit aussi sur un écran peu haut) | détail du lieu (`MapZoneDetail` : nom, avancement,
  puis `Details`) ; l'un sous l'autre sous 1 200 px de large. La page est découpée en fragments (`Details`,
  `SectionButtons`, `FilterButtons`, `PlaceTools`, `StepList`, `DexGrid`) pour servir aux deux cas et rester sous la
  complexité de SonarCloud.
- **Page réduite à un lieu** : `CompletionMaps.ZoneSteps` ; les boutons de section (`CompletionProgress.Of` des étapes du
  lieu) n'ont que les sections du lieu, jamais le Pokédex (`?section=pokedex` retombe sur la première) ; le total en haut
  reste celui du jeu. Étapes rangées par **sous-lieu** (choix de l'utilisateur) : la précision est coupée en sous-lieu et
  nature (`SplitDetail` : « sous-sol 2, caché » → sous-lieu « Sous-sol 2 », précision « caché » ; natures de la 1re
  génération dans `Kinds` : caché, cachés, cadeau, échange, au choix, premier / second combat), sans sous-lieu : le nom
  du lieu. Ordre (`VisitRank`, tri stable) : le lieu, les autres sous-lieux dans l'ordre des tables, rez-de-chaussée,
  étages en montant, sous-sols en descendant. Puis, pour une ville, **une catégorie par donjon ou bâtiment** (choix de
  l'utilisateur : « des catégories dans la liste »), dans l'ordre d'`Inside`, ses étapes rangées par étage (sinon le
  rival du 6e étage de la Sylphe passait devant le 1er), leur précision entière (« 2e étage, caché »). Filtre, tri,
  liste ou grille, Tout déplier : comme d'habitude, sur les catégories.
- Une autre région plus tard (méthode et choix déjà faits par l'utilisateur : skill `carte-completion`,
  `.claude/skills/`) : une `CompletionMap` de plus et sa ligne dans `CompletionMaps.For` ; un nouveau mot de
  nature dans les précisions : l'ajouter à `Kinds`. Tests : `CompletionMapTests` (tous les lieux des deux tables sur la
  carte, couleurs, sous-lieux ; formes, routes, pastilles et noms : théories sur toutes les cartes, `Maps`),
  `CompletionPagesTests` (`Map_…`).

## Cartes de Johto et de Kanto (Or, Argent, Cristal, 2026-12-05)
- **Deux cartes** (choix de l'utilisateur) : `CompletionMaps.For` rend une liste (Kanto pour la 1re génération ; Johto
  puis Kanto pour la 2e ; vide sinon). Un bouton par carte (« Carte de Johto », « Carte de Kanto ») ; celui de la carte
  ouverte devient « Toute la partie », l'autre reste pour passer de l'une à l'autre. Carte ouverte : `CompletionMaps.Open`
  (`?carte=johto|kanto`, `?carte=1` la première ; sans carte connue, celle qui a le lieu de `?lieu=`). Liens des lieux et
  boutons écrivent le nom de la carte (`Slug(map.Name)`), en 1re génération aussi (`?carte=kanto`).
- **Modèles** (images hors dépôt, crédits dans le README). Le 2026-12-05, d'abord une seule image pour les deux : la carte
  de Johto et Kanto de HeartGold / SoulSilver, 2000 × 795 pixels en WebP compressé, coupée en deux, retracée par blocs de
  5 × 5 pixels. L'utilisateur a trouvé le tracé « très hasardeux » et refait les cartes **une par une**, avec une image
  nette par carte : **Kanto** d'après la carte de Rouge Feu / Vert Feuille, **Johto** d'après la carte de Johto de
  HeartGold / SoulSilver. Méthode qui a marché : relever la grille du modèle (les routes passent au milieu des cases),
  superposer les lieux à l'image pour vérifier, tracer la côte pixel par pixel.
- **Johto, d'après la carte de Johto de HeartGold / SoulSilver** (174 × 141 pixels) : routes larges de 4 pixels au milieu
  de cases de 8 pixels, grille décalée d'un demi-pixel en x et de 2,5 pixels en y (case = ((x + 0,5) / 8, (y + 2,5) / 8),
  relevé sur les colonnes et lignes blanches des routes). **Côte** (`JohtoLand`) retracée par
  `outils/completion_gen2_carte.py <Johto en PNG> <Johto et Kanto en PNG>` : chaque pixel mer (bleu de la mer, des routes
  de mer, du lac), terre (vert, ocre... ; blanc des routes et rouge des villes aussi) ou incertain (gris des bords, qui
  prend l'avis de ses voisins). Le modèle s'arrête juste après Bourg Geon : la terre est **prolongée à droite** (Routes 27
  et 26, Chutes Tohjo ; choix de l'utilisateur) par la première image (WebP converti en PNG avec le décodeur de Windows,
  `System.Windows.Media.Imaging.BitmapDecoder` en PowerShell : pas de Pillow sur le poste), recalée par les routes des
  deux images : une case du modèle = 0,904 case de 40 pixels de la première en x, 0,9 en y. **Route 27 raccourcie** de 3
  cases (demande de l'utilisateur : la carte était trop allongée, donc petite) : à partir de la case 23, la première image
  est lue 3 cases plus loin (`SPLICE`), là où la côte est droite le long de la route. Les petites eaux fermées (moins de
  80 pixels : la cascade des Chutes Tohjo) deviennent de la terre. Le **Lac Colère** : l'eau du modèle autour (des filets
  autour d'une grande île carrée) devient de la terre jusqu'à 1,3 fois une ellipse (`LAKE`, `LAKE_CLEAR`), puis le lac est
  ajouté à la fin du chemin, un trou de plus dans la terre (`evenodd`) : **depuis le 2026-12-06, celui de HeartGold /
  SoulSilver** (demande de l'utilisateur ; voir « Cartes de Johto et de Kanto (HeartGold, SoulSilver) »), son échancrure
  dans l'axe de la Route 43 (x = 15,5) ; avant, une ellipse lisse en deux arcs (`A`), et encore avant une ellipse peinte
  pixel par pixel, aux bords en marches. La pastille du Lac Colère est au milieu du lac. La côte, comme en
  1re génération (boucles, Ramer-Douglas-Peucker).
- **Villes du modèle en blocs de 2 cases** (Doublonville 3 × 2, Irisia 1 × 2) : nos carrés (1 ou 1,3) sont posés près
  d'eux, d'où des **demi-cases** (`Town`, `H` et `V` prennent des nombres à virgule) ; les routes vont jusque sous le carré.
  **Chaque route qui touche une ville passe par le milieu de son carré**, comme en Kanto (demande de l'utilisateur : des
  routes arrivaient à une demi-case du centre de Rosalia, Mauville, Oliville, Ébènelle et Griotte) : une bande
  horizontale de la ligne `r` a son axe en `r + 0,5`, une ville en `(x, y)` son milieu en `(x + 0,5, y + 0,5)`. Pour y
  arriver, Mauville est montée d'une demi-case (Route 31 sur la ligne de la Route 36), les Routes 38 et 39 se sont
  décalées vers Oliville, la Route 40 vient au milieu d'Oliville. **Oliville est au bord de l'eau** (demande de
  l'utilisateur) : descendue en (7 ; 9,5), la mer à sa gauche et sous elle, son nom à droite. Test
  `Maps_RoutesReachingATown_ComeToTheMiddleOfItsSquare` (toutes les cartes). La Route 45 passe au milieu d'Ébènelle
  (colonne 19,5 : à la colonne 19, son bord touchait celui de la Route 44).
- **Johto** (`CompletionMaps.Johto`, montrée de la case 3 à 26 et de 1 à 17) : d'Irisia à Bourg Geon comme le modèle, sans
  la Zone Safari, les Routes 47 et 48 ni le Parc des Combats (HeartGold / SoulSilver seulement : la terre reste, sans
  lieu), puis les Routes 27 et 26. Le Lac Colère est une **pastille** (un lieu, pas une ville : choix de l'utilisateur,
  qui en avait d'abord fait un carré), au bout de la Route 43, qui la dépasse un peu comme la Route 28 le Mont Argenté.
  Pastilles, aux points verts du modèle quand il y en a : Antre Noir (bout de la Route 31), Ruines d'Alpha (haut de la
  Route 32) et Caves Jumelles (bas de la Route 32), Parc Naturel (Route 35), Bois aux Chênes (au bout de la Route 34,
  qui tourne vers Écorcia et y arrive : comme sur le modèle, le bois est entre la route et la ville ; avant, Écorcia
  restait seule), Tourb'Îles (bas de la Route 41), Mont Creuset (Route 42), Route de Glace (bout est de la Route 44),
  Chutes Tohjo (Route 27). La Route 33 est le petit bout qui va du bas de la Route 32 à Écorcia ; la Route 32
  descend jusqu'au bord de sa bande (sans ça, un vide entre les deux : correction de l'utilisateur). Test
  `Maps_EachEndOfARoute_ReachesATownARouteOrASpot` (toutes les cartes) : chaque bout de bande touche une ville, une
  pastille ou une autre bande, à l'écart des bords près, sauf les bouts connus (`DeadEnds` : Route 25 de Kanto, haut de
  la Route 26 de Johto). Dans les villes
  (`Inside`) : Tour Chétiflor (Mauville), Puits Ramoloss (Écorcia), Tour Cendrée et Tour Ferraille (Rosalia), Phare
  d'Oliville et L'Aquaria (Oliville : le bateau en part), Repaire Rocket (Acajou), Antre du Dragon (Ébènelle).
- **Kanto** (`CompletionMaps.Gen2Kanto`, cases 0 à 22 et 2 à 18) : d'après la **carte de Kanto de Rouge Feu / Vert
  Feuille** (second modèle, demande de l'utilisateur ; la carte de Rouge, Bleu et Jaune ne change pas). C'est la carte du
  jeu (192 × 144 pixels, cases de 8 pixels) agrandie à 1142 × 857 en vrai pixel art : **la même grille de 24 × 18 cases
  que la carte de la 1re génération**, routes et villes tombant exactement sur les siennes (vérifié en les superposant à
  l'image) ; elles sont reprises telles quelles. Côte retracée par `outils/completion_gen1_carte.py` (image ramenée à
  192 × 144 par le milieu de chaque pixel d'origine ; deux bleus rayés de la mer et bleu des routes de mer : mer ; Piste
  Cyclable et Route 18 beiges rayées : pont sur la mer ; le reste, icônes des villes comprises : terre). En plus : la
  **Route 28 et le Mont Argenté à gauche de la Route 22** (le modèle n'en a pas ; la carte montre donc ses deux cases de
  gauche, `Left` 0). Pastilles : Mont Argenté (bout de la Route 28), Route Victoire (Route 23), Cave Taupiqueur (Route 2,
  à la place de la Forêt de Jade), Mont Sélénite (Route 3), Souterrain (Route 5), Grotte (Route 10), Centrale (à côté de
  la Route 10, comme en 1re génération), Îles Écume (Route 20). Rien dans les villes. **Gris** : Lavanville, Routes 7,
  16, 22, 23, 24 (et la Route 6 en Or et Argent : ses dresseurs ne sont qu'en Cristal).
- Chaque lieu des tables est sur une seule des deux cartes (test) : Routes 26, 27 et Chutes Tohjo sur Johto ; Route 28,
  Mont Argenté, Route Victoire, Plateau Indigo sur Kanto.
- **Natures** ajoutées à `Kinds` : œuf, distribution, le vendredi, chromatique, errant dans Johto, GS Ball, et « Fratrie
  des sept jours » (des dresseurs, pas un endroit : leurs étapes restent avec le lieu).
- **Bâtiment à étages dans une ville** (`CompletionMaps.Building`) : « Tour Radio, 2e étage » → bâtiment « Tour Radio »,
  niveau du 2e étage ; tri : rang du sous-lieu, puis premier rang du bâtiment **dans sa section** (la page montre une
  section à la fois ; sur toutes les sections, le Dojo de Safrania passait derrière l'Arène, vue d'abord dans l'Histoire),
  puis le niveau (le bâtiment seul, le rez-de-chaussée, les étages, les sous-sols).
- Tests : `JohtoAndKanto_HaveEveryPlaceOfTheTables_EachOnOneMapOnly`, `For_…`, `Open_…`, les théories `Maps_…` (formes
  dans la carte, routes sans chevauchement, pastilles au milieu de leur route, noms des villes), `ZoneSteps_OfGoldSilver_…` ;
  pages : `Map_SecondGeneration_…` (`argent.sav`). Vérifié dans le navigateur sur `argent.sav` (1 280 × 900 et
  2 293 × 960) ; Or et Cristal seulement par les tests.

## Carte de Hoenn (Rubis, Saphir, Émeraude, 2026-12-05)
- **Depuis le 2026-12-08, le dessin de Rubis Oméga / Saphir Alpha** (demande de l'utilisateur : « il est bien mieux ») :
  la carte du PokéNav (`HoennLand`, voir « Carte de Hoenn (Rubis Oméga, Saphir Alpha) »), montrée de la case 0 à 34 et de
  1 à 23. Les lieux communs aux cinq jeux sont partagés (`HoennRoutes`, `HoennTowns(myokara)` : « Village Myokara » en 3e
  génération, `HoennSpots`) ; la 3e génération y ajoute la Grotte Island et l'Épave (aux places de la Grotte de l'Îlot et
  de Lavandia Sea) et la **Route Victoire**, une pastille sans route au nord de l'île d'Éternara (pas de Ligue Pokémon
  dans ses tables). Émeraude : Tour Mirage (Route 111), Grotte Terra (Route 118), Grotte Marine (Chenal 129, numéro décalé
  à droite), Zone de Combat à la place de l'Atoll de Combat, îles des distributions en rangée sous l'île d'Éternara. Le
  reste de cette section (modèle de Rubis / Saphir, `completion_gen3_carte.py`, places) décrit l'ancien dessin.
- **Une carte, deux versions** (choix de l'utilisateur) : `CompletionMaps.Hoenn` (Rubis, Saphir) et
  `CompletionMaps.EmeraldHoenn` (`Hoenn with { Zones, Inside }`), même nom (`?carte=hoenn`), même dessin. Émeraude a en
  plus : la **Zone de Combat** (pastille au milieu de l'île encadrée en rouge par l'utilisateur sur le modèle ; la Grotte Atelier dedans), la **Tour
  Mirage** (Route 111), la **Grotte Terra** (Route 118) et la **Grotte Marine** (Chenal 129) (dans le jeu, elles changent
  de route : place fixe choisie par l'utilisateur), et les îles des distributions (**Roc Nombri, Île Lointaine, Île
  Aurore**), trois pastilles alignées dans la mer en bas à droite, sous l'île d'Éternara (choix de l'utilisateur). La **Planque Magma**
  est dans Nénucrique en Rubis / Saphir (la Planque du repaire, Électrode compris), dans le **Sentier Sinuroc** en
  Émeraude ; la Planque Aqua d'Émeraude et la Planque de Rubis / Saphir dans Nénucrique.
- **Modèle : la carte de Hoenn de Rubis / Saphir** (2026-12-06, troisième essai ; image de l'utilisateur, hors dépôt,
  crédit dans le README) : la carte du jeu entière, 256 × 160 pixels en cases de 8 pixels (32 × 20 cases), agrandie à
  2000 × 1241 en WebP avec un **trait fin autour de chaque pixel d'origine**, le cadre « HOENN » en haut à droite et un
  cadre rouge ajouté par l'utilisateur autour de l'île de la Zone de Combat. Ses cases sont celles de
  `sRegionMap_MapSectionLayout` de pokeemerald (`src/data/region_map/region_map_layout.h`, 28 × 15), décalées d'une
  case à droite et de deux en bas, sans autre décalage : une case de la carte = 8 pixels d'origine. Essais d'avant :
  l'écran de la carte d'Émeraude (2026-12-05, « moyen » : 240 pixels de large seulement, l'île d'Éternara coupée à
  droite, côte simplifiée à 0,9 pixel), puis la carte du PokéNav de Rubis Oméga / Saphir Alpha (320 × 210 compressée,
  « pas assez précis » : côte et proportions). **Côte** (`HoennLand`) retracée par `outils/completion_gen3_carte.py` :
  traits de la grille retrouvés (creux fins de la luminosité moyenne des lignes et des colonnes : le pas n'est pas
  constant, 7 à 9 pixels), milieu de chaque pixel d'origine ; mer (bleus : rayé, routes de mer, sombre autour
  d'Atalanopolis ; le cadre « HOENN » aussi), terre (verts, ocre, beige), incertain (rouge et blanc des icônes, gris de
  leur bord, bleu plus sombre des icônes des petites villes, cadre rouge), qui prend l'avis de ses voisins
  (`completion_gen2_carte.settle`) ; petites eaux fermées comblées ; image prolongée de 8 pixels (bords recopiés) ;
  **simplifiée à 1 pixel** (à 0,5, les marches des pixels se voyaient trop : l'utilisateur l'a demandée « un peu
  lissée » ; elles deviennent des diagonales). Vérifiée en rastérisant le chemin sur l'image (310 pixels d'écart sur
  40 960, le long des côtes en marches ; 32 à 0,5). **Montrée en entier** : de la case 0
  à 32 et de 0 à 19 (proportions du modèle ; avant, recadrée de 1 à 18 et coupée à 30).
- **Villes** : les villes de deux cases du modèle (Mérouville, Lavandia, Poivressel, Nénucrique, Algatia, Éternara) sont un
  carré de 1,3 posé là où leurs routes passent par son milieu (Nénucrique et Algatia en demi-case) ; **Clémenti-Ville un
  dixième de case à droite** (x = 2,1 : son nom, aligné sur le bord gauche du carré, touchait sinon la Route 104 ; le
  2026-12-05, elle avait été décalée d'une case entière). Routes de mer : `Sea(n, …)`, nommées « Chenal n », numéro écrit
  dessus. Les zones de mer du modèle (Chenaux 124, 126, 127) deviennent des bandes : le 124 de Nénucrique à Algatia (en
  Z), le 126 descend du 124 à Atalanopolis puis va au 127, le 125 monte d'Algatia à la Grotte Tréfonds ; le 129 remonte
  au 128.
- **Pastilles** : Bois Clémenti (104), Grotte Island (105), Grotte Granite (106), Épave (108), New Lavandia (110),
  Ruines Désert (111), Sentier Sinuroc, Mont Chimnée et Chemin Ardent (Route 112, qui monte vers le Mont Chimnée), Site
  Météore (114), Tunnel Mérazon (bout de la 116, au-dessus de Vergazon), Grotte Zénith et Tombeau Antique (120), Parc
  Safari (121), Mont Mémoria (Chenal 122, gris : aucun objectif), Grotte Tréfonds (125), Caverne Fondmer (128), Pilier
  Céleste (131) ; **sans route** : Route Victoire, à côté d'Éternara (choix de l'utilisateur), Île du Sud (dans la mer,
  comme sur le modèle). Le haut de la Route 115 tourne jusqu'au bord de la Route 114, à côté du Site Météore (avant, il s'arrêtait dans le vide : correction de l'utilisateur).
- **Dans un lieu** (`Inside`) : fonds marins dans leur chenal (une catégorie après les étapes du chenal ; le parent
  n'est donc pas toujours une ville), Ferry à Poivressel, Grotte Origine à Atalanopolis, plus les planques et la Grotte
  Atelier (voir plus haut).
- **Natures** ajoutées à `Kinds` : fossile, errant dans Hoenn, Maître des capacités, femme du Maître des Baies, les
  billets (Ticket Éon, Mystique, Aurora, Vieille Carte), « épreuve 1 » à « épreuve 7 » (Maison des Pièges : sous-lieu).
- Tests : `Hoenn_HasEveryPlaceOfTheTables_OnTheMapOrInsideAPlaceOfIt`, `ZoneSteps_OfEmerald_…`, les théories `Maps_…`
  (les deux versions) ; pages : `Map_ThirdGeneration_…` (`rubis.sav`). Vérifié dans le navigateur sur `rubis.sav`
  (1 280 × 900 et 2 293 × 960) ; la version d'Émeraude vue en passant la complétion de test à Émeraude dans la base de
  test (sauvegarde illisible : tout en gris), sans vraie sauvegarde d'Émeraude ni de Saphir.

## Cartes de Kanto et des Îles Sevii (Rouge Feu, Vert Feuille, 2026-12-06)
- **Deux cartes** (choix de l'utilisateur ; le jeu en a quatre : Kanto, Îles 1-2-3, 4-5, 6-7) : `CompletionMaps.FireRedKanto`
  (`?carte=kanto`) puis `CompletionMaps.Sevii` (« Îles Sevii », `?carte=iles-sevii`). Bouton et nom de la carte :
  `CompletionMap.Title` (« Carte de Kanto », « **Carte des** Îles Sevii »). Chaque lieu de la table sur une seule carte.
- **Modèle : les cartes du jeu, redessinées au pixel près d'après pret/pokefirered** (`graphics/region_map` :
  `region_map.png`, ses tuiles en PNG indexé 8 bits, indices 0 à 15 ; `region_map.pal`, cinq palettes de 16 couleurs ;
  les tilemaps `kanto.bin`, `sevii_123.bin`, `sevii_45.bin`, `sevii_67.bin`, 30 × 20 tuiles, 2 octets chacune : numéro sur
  10 bits, retournements, palette sur 4 bits), téléchargés hors dépôt avec l'accord de l'utilisateur : une image exacte
  de 240 × 160 pixels, sans compression ni grille à retrouver. Cases du jeu (`src/data/region_map/region_map_layout_*.h`,
  22 × 15) à partir du pixel (32, 32). L'écran « choisir une carte » du jeu (`switch_map_kanto_sevii_all.bin`) n'est qu'un
  menu de quatre cadres : il ne donne pas la place réelle des îles.
- **Kanto** : la même grille et la même côte que `Gen2Kanto` (déjà tracée d'après la carte de Rouge Feu / Vert Feuille :
  `Land` repris tel quel), montrée comme celle de Rouge, Bleu et Jaune (cases 2 à 22 et 2 à 18 : pas de Route 28) ;
  routes, villes et pastilles de la 1re génération, avec les noms de la table : **Chenaux 19, 20 et 21** (`Sea`), **Ligue
  Pokémon** à la place du Plateau Indigo, pas de Souterrain (aucune étape). Pastilles : Route Victoire (23), Forêt de Jade
  (2), Mont Sélénite (3), Grotte (10), Centrale (à côté de la 10), Îles Écume (Chenal 20). Dans les villes : Caverne
  Azurée (Azuria), **L'Océane** (le S.S. Anne, Carmin sur Mer), Tour Pokémon, Repaire Rocket, Parc Safari, Sylphe SARL,
  Manoir Pokémon.
- **Îles Sevii** : les îles des trois cartes réunies en une par `outils/completion_rfvf_carte.py` : chaque groupe (une
  boîte en cases du jeu : l'Île 1 avec la Route Tison et la Plage Trésor, l'Île 2, l'Île 3, l'Île 4, le Roc Nombri, l'Île
  5, l'Île 6, l'Île 7, l'Île Aurore) **déplacé d'un nombre entier de cases**, forme exacte gardée ; disposition proposée
  en aperçu et validée par l'utilisateur (dans l'ordre des numéros : 1, 2, 3, 4 et 5 en haut, 6 et 7 en bas), 23 × 19
  cases, plus une case de mer tout autour (25 × 21 : sinon le Mont Braise touche le bord). Couleurs exactes : mer (deux
  bleus rayés, deux bleus des routes de mer, beige pâle des routes posées sur l'eau), icônes des villes (magenta : avis
  des voisins), terre ; simplifiée à 1 pixel comme Hoenn ; les points d'arbres dans l'eau (moins de 16 pixels²) laissés.
  Vérifiée en rastérisant le chemin sur l'image recomposée. Lieux sur leurs cases du jeu, déplacés avec leur groupe.
- **Chemins sans numéro** (Route Tison, Plage Trésor, Cap Falaise, Pont du Lien, Chemin Île 3, Camp de Vacances,
  Labyrinthe d'O, Pré de l'Île 5, Mémorial, Île du Lointain, Chemin Vert, Agualcanal, Vallée Ruine, Tour Dresseurs
  (extérieur), Entrée Canyon, Canyon Sesor, Ruines Tanoby) : `Trail(nom, …)`, des bandes de route **sans rien d'écrit**
  (choix de l'utilisateur : un nom n'y tient pas), nom au survol. Leurs bouts dans le vide (`DeadEnds`) sont des bouts
  d'île : plage, cap, port, labyrinthe, pilier, îlot, vallée, tour, ruines.
- **Pastilles** : Mont Braise (haut de la Route Tison), Source Braise (Route Tison), Bois Baies (bout du Pont du Lien),
  Grotte Perdue (bout du Camp de Vacances), Entrepôt (Pré de l'Île 5), Forbuissons (Chemin Vert) ; **dans la mer** : Roc
  Nombri, Île Aurore. Dans une ville : la Grotte de Glace (Île 4, sur la même case). Le Labyrinthe d'O de la table est le
  Water Labyrinth (Île 5, l'œuf) ; le Dotted Hole et la Caverne Altérée n'ont pas d'étape.
- **Natures** ajoutées à `Kinds` : acheté (Magicarpe du Centre Pokémon de la Route 4), Vieil Ambre, errant dans Kanto.
- Tests : `FireRedLeafGreen_HaveEveryPlaceOfTheTable_EachOnOneMapOnly`, `Title_…`, `For_…`, `Open_…`, les théories `Maps_…`
  (les deux cartes ; sur une route sans numéro, une pastille peut être au centre) ; pages : `Map_FireRed_…`
  (`rouge-feu.sav`). Vérifié dans le navigateur sur `rouge-feu.sav` (1 280 × 900 et 2 293 × 960 : la carte des îles,
  plus haute que large, dépasse un peu de l'écran à cette taille) ; Vert Feuille seulement par les tests.

## Carte de Sinnoh (Diamant, Perle, Platine, 2026-12-06)
- **Une carte, deux versions** (choix de l'utilisateur) : `CompletionMaps.Sinnoh` (Diamant, Perle) et
  `CompletionMaps.PlatinumSinnoh` (`Sinnoh with { Zones, Inside }`), même nom (`?carte=sinnoh`), même dessin. Diamant /
  Perle en plus : Grotte Ruinemaniac et Grotte Retour (pastilles de la Route 214), Féli-Télé (Féli-Cité), Centre
  Commercial de Voilaroc ; Platine en plus : Tunnel Ruinemaniac (Route 214), Ruines Iceberg (Route 217), Ruines Pic Roche
  (Route 228), Île Nouvellune et Paradis Fleuri (îles sans route) ; dans un lieu : Monde Distorsion (Mont Couronné),
  Ruines de Fer (Île de Fer), Bâtiment Galaxie de Vestigion et « Sinnoh » (Artikodin, Électhor, Sulfura errants, lâchés par
  le Prof. Chen : choix de l'utilisateur) dans Vestigion.
- **Modèle : la carte du jeu de Platine, redessinée d'après pret/pokeplatinum** (téléchargée hors dépôt avec l'accord de
  l'utilisateur ; crédit dans le README). La carte zoomée de l'écran du bas : `res/graphics/town_map/`
  `bottom_screen_map_tiles.png` (tuiles en niveaux de gris sur **4 bits** : indices 0 à 15, la palette ne sert pas),
  `bottom_screen_region_bg_tilemap.NSCR` (la terre, 512 × 512 pixels, 64 × 64 tuiles en **quatre blocs d'écran de 32 × 32**
  ; en-tête NSCR de 36 octets), `bottom_screen_region_map_tilemap.NSCR` (le calque des lieux du jeu, aligné sur la terre :
  `graphics.c` fait défiler les deux calques ensemble) ; îles cachées (Île Pleine Lune, Île Nouvellune, Paradis Fleuri) :
  `hidden_location_bottom_screen.NSCR`, recopiée aux rectangles de `ShowHiddenLocation` (`src/applications/town_map/graphics.c`).
  **Place de chaque lieu** : `res/town_map/town_map_data.json`, `blocks` (la case `(x, z)` de chaque lieu ou bâtiment du
  jeu, avec son nom anglais : `route_201`, `jubilife_tv`…) ; la case `(x, z)` occupe les pixels `(16x + 16, 16z + 8)` de la
  carte zoomée (relevé sur le calque des lieux : la Route 217 en colonne 9, le Mont Couronné en colonne 12) : c'est la
  case `(x, z)` de la carte, sans décalage. L'écran du haut (`top_screen_*`, 7 pixels par case) est plus petit : pas
  utilisé. La matrice des cartes du jeu (le nom de chaque case au curseur) est dans la ROM, pas dans le dépôt.
- **Côte** (`SinnohLand`) : `outils/completion_gen4_carte.py <dossier>` ; indices 11 (mer) et 14 (lacs) = eau, le reste
  terre (0 et 7 plaine, 4 montagnes) ; petites eaux fermées comblées ; **les lacs restent des trous** (Vérité, Courage,
  Savoir, l'étang de la Source Adieu) ; simplifiée à 2 pixels (16 pixels par case : le lissage de Hoenn en cases). Montrée
  de la case 0 à 30 et de 5 à 30 (recadrée sur les lieux : la terre continue au-delà du bord).
- **Villes** : un carré par ville sur sa case du jeu ; les villes de deux cases du jeu (Féli-Cité, Charbourg, Vestigion,
  Unionpolis, Voilaroc, Verchamps, Rivamar, Aire de Combat) en carré de 1,3 là où leurs routes passent par son milieu ;
  Floraville (deux cases en hauteur) en demi-case (y = 19,5) ; les trois Aires de la Zone de Combat et la Ligue Pokémon
  sont des villes. Féli-Cité, des routes des quatre côtés : nom en coin (`BelowLeft`).
- **Pastilles** : Lac Vérité (bout ouest de la 201), Entrée Charbourg (203 ; son nom remonté au-dessus des carrés de
  Féli-Cité et de Charbourg, `with { LabelY = 22.55 }` : sinon il les couvre), Chemin Rocheux (204), Forge Fuego (bout d'un
  embranchement de la 205), Forêt Vestigion et Les Éoliennes (205), Grotte Revêche (206), Café (210), Manoir
  Pokémon (212), Grand Lac (213), Lac Courage (bout de la 214, la 213 repart dessous), Lac Savoir (217, nom à gauche de
  Frimapic), Route Victoire (Chenal 223, sous la Ligue), Mont Abrupt (bout de la 227) ; **dans la mer** : Île de Fer, Île
  Pleine Lune (et Île Nouvellune, Paradis Fleuri en Platine). Bouts de route sans rien (`DeadEnds`) : Route 221 (Parc
  des Amis), Route 224 (vers le Paradis Fleuri). Chenaux : 220, 223, 226, 230.
- **Mont Couronné : un chemin sans numéro** (`Trail`, comme aux Îles Sevii ; demande de l'utilisateur, d'après la carte du
  jeu : d'abord une pastille entre les Routes 207 et 208, la Route 216 n'était alors reliée à rien), sur ses cases du
  jeu : colonne 12 du bout de la Route 216 à la ligne 19, puis colonne 11 jusqu'aux Routes 207 et 208, qui s'arrêtent de
  part et d'autre ; la Route 211 le traverse (deux bandes, coupées au bord du chemin).
- **Dans un lieu** (`SinnohInside`) : rives des lacs dans leur lac, le Restaurant au Lac Courage, Vieux Château (Forêt
  Vestigion), Colonnes Lances (Mont Couronné), École de Dresseurs (Féli-Cité), Mine Charbourg, Fleuriste et Pré Floraville
  (Floraville), Boutique de Vélo (Vestigion), Ruines Bonville, Square Paisible (Unionpolis), QG Galaxie (Voilaroc), Grand
  Marais (Verchamps), Temple Frimapic, Parc des Combats (Aire de Combat).
- **Natures** ajoutées à `Kinds` : errant dans Sinnoh, « errant, après la Ligue », après la Ligue, « œuf, Armand »,
  « œuf, Cynthia » (entières : sinon « œuf » devenait un sous-lieu), Clé de Voûte (la Tour Perdue reste un sous-lieu de
  la Route 209), Gracidée, Orbe Platiné, avec Regigigas, Carte Membre, Lettre.
- Méthode : aperçu SVG de la disposition (côte, routes, villes, pastilles avec leurs noms) envoyé à l'utilisateur avant
  de coder (rastérisé aussi en PNG pour le juger soi-même : le navigateur ne capture pas un fichier local).
- Tests : `Sinnoh_HasEveryPlaceOfTheTables_OnTheMapOrInsideAPlaceOfIt`, `ZoneSteps_OfPlatinum_…`, les théories `Maps_…`
  (les deux versions) ; pages : `Map_FourthGeneration_…` (`perle.sav`). Vérifié dans le navigateur sur `perle.sav`
  (1 280 × 900 et 2 293 × 960 : la carte, presque carrée, dépasse un peu de la hauteur de l'écran, comme celle des îles) ;
  la version de Platine vue en passant la complétion de test à Platine dans la base de test (sauvegarde illisible : tout
  en gris), sans sauvegarde de Platine ni de Diamant.

## Cartes de Johto et de Kanto (HeartGold, SoulSilver, 2026-12-06)
- **Deux cartes** (choix de l'utilisateur, comme Or, Argent et Cristal) : `CompletionMaps.HgssJohto` (« Johto », d'après
  la carte du Pokématos, `HgssLand`) puis `HgssKanto` (« Kanto », **la forme de la carte de Kanto d'Or, Argent et
  Cristal**, voir plus bas) ;
  chaque lieu de la table sur une seule carte : Routes 26, 27, Chutes Tohjo sur Johto ; Route 28, Mont Argenté, Route
  Victoire, Plateau Indigo sur Kanto.
- **Modèle : la carte du Pokématos, redessinée d'après pret/pokeheartgold** (téléchargée hors dépôt avec l'accord de
  l'utilisateur ; crédit dans le README) : `files/application/pokegear/map/pgmap_gra/pgmap_gra_00000010.png` (tuiles en
  **PNG indexé 8 bits**, sa palette dedans) et `pgmap_gra_00000011.NSCR` (512 × 512 pixels, rangée **ligne par ligne sur
  64 tuiles**, pas en blocs d'écran comme celle de Platine : sinon des bandes une ligne sur deux) ; Johto et Kanto
  ensemble dans son coin haut gauche (376 × 160 pixels, 47 × 20 tuiles), le reste sert aux morceaux affichés par-dessus.
  **Place de chaque lieu** : `sLocationSpecs` de `src/application/pokegear/map/pokegear_map.c` (100 lieux : `mapId`, x, y,
  largeur, hauteur) ; **une tuile = une case**, la case (x, y) est le pixel (8x, 8y), c'est la case (x, y) des cartes.
- **Côte** : `outils/completion_hgss_carte.py <dossier>` ; eau = indices 7, 13, 37 à 40 de la palette (mer, routes de mer,
  icône bleue), gris sombre du bord des routes et des villes (16) incertain, le reste terre ; le cadre du Lac Colère
  (rectangle de lieu posé sur le lac) rendu à l'eau ; suite de Hoenn (simplifiée à 1 pixel). Johto montrée de la case 1
  à 27 et de 1 à 19 : **Route 27 raccourcie de 2 cases** (demande de l'utilisateur, comme celle d'Or), la Route 26 en
  colonne 26 au lieu de 28, la terre coupée au bord ; les Chutes Tohjo au début de la Route 27, nom à droite. **Ce Lac Colère est aussi celui du Johto d'Or, Argent et Cristal** (demande de l'utilisateur, même
  jour) : sa boucle recopiée, décalée de (−1 ; −0,9) case, son échancrure du bas dans l'axe de la Route 43 (x = 15,5),
  à la place de l'ellipse (`completion_gen2_carte.LAKE_OUTLINE`, `lake_path`).
- **Johto** : les villes de plusieurs cases du jeu en carré de 1,3 là où leurs routes passent par son milieu (Mauville et
  Oliville en demi-case, y = 9,5 : les Routes 31 et 36 sur la ligne 9,5) ; Chenaux 40 et 41 ; les Routes 47 et 48 à l'ouest
  d'Irisia. Pastilles : Lac Colère (bout de la 43), Antre Noir (31), Ruines d'Alpha et Caves Jumelles (32), Bois aux
  Chênes (bout de la 34, à côté d'Écorcia), Parc Naturel (35), Dôme Pokéathlon (36), Zone de Combat (bout du Chenal 40 ;
  l'Atrium de Combat dedans), Tourb'Îles (Chenal 41), Mont Creuset (42), Route de Glace (44), Chutes Tohjo (27), Portail
  Falaise, Grotte Falaise et Tour Enfouie (47), Portail Safari (bout de la 48) ; **sans route** : Ruines Sinjoh et Aquaria
  (dans la mer), à leur place du Pokématos. Dans les villes : Tour Chétiflor, Puits Ramoloss, Tour Radio et
  Doublon-Tunnel, Tour Cendrée (et les chiens errants, Raikou et Entei), Tour Carillon, Sentier Carillon (Rosalia), Phare, Repaire
  Rocket, Antre du Dragon. Bout dans le vide : le haut de la Route 26 (vers Kanto).
- **Kanto : la forme de la carte d'Or, Argent et Cristal** (`HgssKanto = Gen2Kanto with { Zones, Inside }` : même côte,
  routes et villes sur sa grille ; demande de l'utilisateur, le 2026-12-06 : le premier Kanto, d'après le Pokématos,
  n'était « pas très beau »), **mais les lieux de HeartGold / SoulSilver seulement** (correction de l'utilisateur : « la
  forme, pas toutes les zones » ; une première reprise gardait la Route 23 d'Or, grise). Chenaux 19 à 21 ; la Cave
  Taupiqueur **et** la Forêt de Jade sur la Route 2 (son numéro descendu, `LabelY = 9.35`) ; ni Souterrain ni Route 23 :
  la **Route 22 monte au Plateau Indigo** (la bande de l'ancienne Route 23), la Route Victoire sur ce coude ; la Centrale à
  côté de la Route 10 (la Route 10 d'Or est trop courte pour deux pastilles et son numéro). Dans un lieu : Caverne Azurée
  (Azuria), Grotte Argentée (Mont Argenté), errant « Kanto » (Bourg Palette, chez le Prof. Chen). **Gris** : Lavanville,
  Routes 16, 22, 24. Bout dans le vide : la Route 25.
- **Chiens légendaires** (`hgss_encounters`) : Raikou et Entei dans la Tour Cendrée, où on les lâche (« errant », par le
  Pokédex), Suicune sur la **Route 25**, où on l'affronte (correction de l'utilisateur, 2026-12-18 : Suicune était à la
  Tour Chétiflor, les deux autres dans un lieu « Johto » posé dans Rosalia, retiré de la carte).
- **Natures** ajoutées à `Kinds` : errant, prêt, Léo, Doyen, Karatéka, Prof. Chen, Pierre Rochard (« Sylphe SARL, Pierre
  Rochard » : sous-lieu Sylphe SARL), les orbes, avec Arceus, et entières « échange, Jasmine / Major Bob / Pierre / Pierre
  Rochard », « œuf, Centre Pokémon », « œuf, assistant du Prof. Orme » (sinon « échange » ou « œuf » devenait un
  sous-lieu). « puzzle » et « salle cachée » (Ruines d'Alpha) restent des sous-lieux.
- Méthode : aperçus SVG des deux cartes envoyés à l'utilisateur avant son « go » ; pour les regarder soi-même, les servir
  sur un petit serveur local (`serve.py` avec CORS) et les ouvrir dans le navigateur.
- Tests : `HeartGoldSoulSilver_HaveEveryPlaceOfTheTable_EachOnOneMapOnly`, `ZoneSteps_OfHeartGold_…`, les théories
  `Maps_…` ; pages : `Map_HeartGold_JohtoAndKanto` (`heartgold.sav`). Vérifié dans le navigateur sur `heartgold.sav`
  (1 280 × 900) ; SoulSilver seulement par les tests (même table, mêmes cartes). Le lac du Johto d'Or vu en passant une
  complétion de test à Argent dans la base de test.

## Carte d'Unys (Noire, Blanche, 2026-12-07)
- **Une carte, deux versions** (choix de l'utilisateur) : `CompletionMaps.Unova` (Noire, avec Ville Noire) et
  `CompletionMaps.WhiteUnova` (`Unova with { Zones }`, la Forêt Blanche au même carré : 23 ; 11), même nom (« Unys »,
  `?carte=unys`), même dessin. Titre **« Carte d'Unys »** : `CompletionMap.Title` élide devant une voyelle. Noire 2 /
  Blanche 2 : leur propre carte, voir « Carte d'Unys (Noire 2, Blanche 2) ».
- **Modèle : la carte du jeu, lue dans la ROM de Noire de l'utilisateur** (pas de désassemblage de Noir / Blanc ; la même
  cartouche que pour les tables, `completion_gen5_rom.py` ; hors dépôt, crédit dans le README). Trouvée le 2026-12-07 :
  l'archive **a/0/8/5** (celle que pokebw2 appelle `ARCID_TOWNMAP_GRA` en Noir 2 / Blanc 2, `townmap_grh.c` : deux
  calques en 256 couleurs qui zooment ensemble) : palette étendue 0 (16 palettes de 256), tuiles 7 + tilemap 16 = le
  **fond peint** (256 × 168 pixels utiles), tuiles 5 + tilemap 17 = le calque des routes et des lieux (pour comparer). Les
  pistes qui n'ont rien donné : chercher les plus grands écrans de la ROM par couleurs, les textures 3D.
  **Place de chaque lieu** : archive **a/0/8/6**, la table des lieux de la carte (61 lieux de 27 nombres de 16 bits :
  zone, rayon, x, y en pixels…, comme `townmap_data.h` de pokebw2) ; nom par l'en-tête de la zone (a/0/1/2, octet 26 &
  0x3FF → textes 89). **Une case = 8 pixels** : le lieu (x, y) est au milieu de la case (x / 8, y / 8) ; carte montrée en
  entier, 32 × 21 cases.
- **Côte** (`UnovaLand`) : `outils/completion_bw_carte.py <ROM> [--lieux]` ; eau = les bleus ; les traits sombres des
  ponts posés sur une rivière rendus à l'eau ; les petites eaux fermées (reflets bleus des montagnes, anneau d'Heylink)
  comblées. Demandes de l'utilisateur sur l'aperçu : **rivières un peu plus larges** (l'eau fine, que l'ouverture 3 × 3
  efface, élargie d'un pixel de chaque côté) et **côte lissée** là où elle était en dents de scie (vote des 25 voisins,
  deux passes, puis tracé simplifié à 1 pixel et angles arrondis par deux passes de Chaikin ; les sommets sur les bords
  recopiés restent, sinon les coins de la carte s'arrondissaient). Résultat jugé « parfait » par l'utilisateur.
- **Disposition** : le centre de chaque ville est sa place du jeu, arrondie pour aligner routes et villes (anneau du haut
  sur l'axe 5,5, anneau du bas sur l'axe 11,5) ; les diagonales du calque des routes deviennent des coudes. **Chaque route
  relie ses villes** (correction de l'utilisateur : la Route 6, la Route 7 et le Pont Sagiciel s'arrêtaient à une pastille
  avant la ville) ; la **Route 6 part de la gauche de Port Yoneuve** (demande de l'utilisateur), puis monte à Parsemille.
  **Chemins sans numéro** (`Trail`) : Pont Sagiciel et Pont Yoneuve (gris, aucun objectif, pour relier les routes), Pont
  Ferroviaire, Pont du Hameau, Pont de l'Inconnu, et la **Forêt d'Empoigne** (du Pont Sagiciel à Maillard : d'abord
  proposée en pastille, elle devait relier le pont à la ville). Gris : Arabelle et les deux ponts. Rotombourg (le train
  seulement) n'a pas de route ; la Route 18 (une île) s'arrête au bout du Chenal 17 (`DeadEnds`).
- **Pastilles** : Veine Souterraine (Route 3), Désert Délassant (Route 4), Grotte Électrolithe et Grotte Parsemille
  (Route 6), Tour des Cieux et Mont Foré (Route 7, le Mont Foré contre Flocombe), Tourbière Flocombe (Route 8), Antre
  d'Entraînement et Centre Commercial (Route 9), Route Victoire (Route 10, avant la Ligue), Grotte Cyclopéenne (bout d'une
  branche de la Route 13), Autel Abondance (Route 14), Bois des Illusions (bout d'une branche de la Route 16), Labo P2
  (Chenal 17) ; **dans la mer** : Île Liberté, Baie Vaguelone. **Dans un lieu** : Vestiges du Rêve (Ogoesse), Music-Hall
  et Métro de Combat (Méanville), Hangar Frigorifique (Port Yoneuve), Tour Dragospire (Flocombe), Château de N et Palais
  de N (Ligue Pokémon), Château Enfoui (Désert Délassant), Espace Guide (Grotte Parsemille), Ruines des Abysses (Baie
  Vaguelone), errants « Unys » (Route 7, où on les lâche). Simple, Double, Multi (Métro de Combat) restent des sous-lieux.
- **Natures** ajoutées à `Kinds` : Pass Liberté, Bonbon Rage, déguisé en objet, achat, parure.
- Tests : `Unova_HasEveryPlaceOfTheTable_OnTheMapOrInsideAPlaceOfIt` (Noire et Blanche), `ZoneSteps_OfBlack_…`, `Title_…`,
  `For_…`, les théories `Maps_…` (les deux versions) ; pages : `Map_FifthGeneration_…` (`noir.sav`). Vérifié dans le
  navigateur sur `noir.sav` (1 280 × 900 et 2 293 × 960) ; Blanche seulement par les tests.

## Carte d'Unys (Noire 2, Blanche 2, 2026-12-07)
- **Une carte, deux versions**, comme Noire / Blanche : `CompletionMaps.Unova2` (Noire 2, Ville Noire) et
  `CompletionMaps.WhiteUnova2` (la Forêt Blanche au même carré), même nom que celle de Noire / Blanche (« Unys »,
  `?carte=unys`), mais son propre dessin (`Unova2Land`).
- **Modèle : la carte du jeu, lue dans la ROM de Blanche 2 de l'utilisateur** (code IRDF ; celle de Noire 2 donne le même
  tracé) par `outils/completion_bw_carte.py` (`ARCHIVES` : fond a/0/8/4, lieux a/0/8/5 avec 85 lieux, noms au fichier de
  textes 109 ; un numéro d'archive plus tôt que Noir / Blanc, comme le dit pokebw2 : `ARCID_TOWNMAP_GRA` 84). Le fond peint
  est celui de Noir / Blanc, changé sur environ 2 400 pixels (sud-ouest : Pavonnay, Amaillide, Ondes-sur-Mer ; est :
  Papeloa) ; même traitement (rivières élargies, côte lissée). Les lieux communs gardent leur place de Noir / Blanc.
- **Code partagé** : `UnovaRoutes`, `UnovaTowns`, `UnovaSpots` (communs aux quatre jeux), `UnovaInside()` ; puis
  `BlackWhiteZones(ville)` et `Black2White2Zones(ville)` (la ville de la version en paramètre). Vaguelone y est à part :
  nom à gauche en Noir / Blanc, en dessous à gauche en Noir 2 / Blanc 2 (le Mont Renenvers arrive à sa gauche).
- **Différences avec Noir / Blanc** : plus de Route 10 (la Ligue par les Routes 22 et 23 depuis Papeloa : la Grotte
  Cyclopéenne sur la 22, la Route Victoire sur la 23) ; au sud-ouest, Routes 19 et 20 (Pavonnay, Amaillide,
  Ondes-sur-Mer : reliées au reste par le bateau, qui n'est pas dessiné) ; Chenal 21 de Papeloa à la Grotte Littorale
  (qui mène à la Baie Vaguelone) ; **chemins sans numéro** en plus : Route Bardane (Port Yoneuve → Flocombe, le Mont Foré
  dessus, à sa place du jeu), Mont Renenvers (Arpentières → Vaguelone, le Manoir de l'Étrange « au pied du mont »,
  Poképédia), Aquatube (Vaguelone → Papeloa, par la droite) ; pastilles sans route : Chemin Enfoui (du PWT aux Égouts de
  Volucité), Frégate Plasma (à sa place du jeu), **Réserve Naturelle** (on n'y va qu'en volant : un îlot dans la mer,
  choix de l'utilisateur). Gris : le Pont Ferroviaire. Bout dans le vide : la Route 18.
- **Dans un lieu** (en plus de `UnovaInside()`) : port et Z.I. à Ondes-sur-Mer, Ranch à Amaillide, Quai Prime et Égouts à
  Volucité, PWT à Port Yoneuve, Ruines Enfouies dans la Route Bardane, Bureau d'Étude des Saisons dans la Route 6, Porte
  de Pont dans le Pont Sagiciel.
- **Les médailles** (lieu « Médailles », 254 étapes) ne sont sur **aucune carte** (choix de l'utilisateur) : comme le
  Pokédex, elles ne comptent que dans « Toute la partie » (`Areas` ignore un lieu qui n'est ni sur la carte ni dans
  `Inside`).
- **Natures** ajoutées à `Kinds` : « Goyah, chromatique », Sage Carmine, le lundi, le jeudi, « fossile, Aloé ».
- Sources des liaisons (Bulbapedia refuse les lectures automatiques : Poképédia) : Grotte Littorale entre la Baie
  Vaguelone et le Chenal 21, Aquatube entre Vaguelone et Papeloa, Chemin Enfoui du PWT aux Égouts de Volucité (et vers le
  Château Enfoui), Route Bardane entre Port Yoneuve et le Mont Foré.
- Tests : `Unova2_HasEveryPlaceOfTheTable_ButTheMedals` (Noire 2 et Blanche 2), `ZoneSteps_OfBlack2_…`, `For_…`, les
  théories `Maps_…` (les deux versions) ; pages : `Map_FifthGeneration_Unova2_…` (`noire-2.sav`). Vérifié dans le
  navigateur sur `noire-2.sav` (1 280 × 900 et 2 293 × 960) ; Blanche 2 seulement par les tests.

## Carte de Kalos (X, Y, 2026-12-08)
- **Une carte pour X et Y** : `CompletionMaps.Kalos` (« Kalos », `?carte=kalos`, « Carte de Kalos »), mêmes lieux dans
  les deux versions (les tables de X et de Y ont les mêmes 74 lieux).
- **Modèle : la carte du jeu, lue dans la ROM de X de l'utilisateur** (déchiffrée, hors dépôt, crédit dans le README) par
  `outils/completion_xy_carte.py <ROM> [--lieux]`, avec `completion_gen6_rom.py` (`RomFS`, `garc`, `lz11`) : archive GARC
  **a/0/6/9**, membre 0, une archive **darc** (noms en UTF-16) ; `townmap_bg1.bclim` = le fond, **320 × 210 pixels en
  ETC1** (format 10 ; blocs de 4 × 4 pixels rangés par tuiles de 8 × 8 ; largeur, hauteur et format dans le bloc `imag`,
  à la fin) ; `townmap_lower.bclyt` = le calque : chaque volet `bnd1` est un lieu ou un morceau de route, en (x, y) depuis
  le centre, y vers le haut → pixel (x + 160, 105 − y). Les noms des volets sont des numéros en base 36 : les lieux ont
  été reconnus d'après les routes que décrit Poképédia (icône de 12 × 12 : une ville ; 10 × 10 : un donjon). **Une case =
  10 pixels** : carte montrée en entier, 32 × 21 cases.
- **Côte** (`KalosLand`) : les routes et les icônes sont **peintes sur le fond** ; les pixels gris, sombres ou orange (et
  2 pixels autour : sinon l'icône de la Baie Azur devenait un îlot) prennent l'avis de leurs voisins sûrs, de proche en
  proche ; puis petites eaux fermées comblées et lissage d'Unys (`completion_bw_carte.py`). **Pas de rivières** : la carte
  n'a que des ruisseaux d'un pixel, que la compression ETC1 casse en morceaux (les détecteurs prenaient aussi les ombres du
  relief) ; l'utilisateur avait demandé « comme Unys », prévenu sur l'aperçu.
- **Disposition** : lieux à leur place du calque, diagonales en coudes. **Illumis** (cinq routes) : un **grand carré de 2
  cases** (choix de l'utilisateur) ; Routes 4 (bas), 14 (haut), 16 (droite) par le milieu, Routes 5 et 13 sur la moitié
  basse et la moitié haute du côté gauche (exception du test « milieu du carré » : `Beside`). La Route 7 va de Fort-Vanitas
  à Relifac-le-Haut, la Route 8 descend de Relifac à Roche-sur-Gliffe. **Route Victoire** : un chemin sans numéro de la
  jonction des Routes 21 et 22 à la Ligue (choix de l'utilisateur). Gris : Bourg Croquis et la Route 1 (aucune étape).
  Batisques (TMV) sans route.
- **Pastilles** : Forêt de Neuvartault (Route 2), Palais Chaydeuvre (bout de la 6), Cave Connecterre (7), Grotte
  Étincelante (bout de la 9), Grotte Miroitante (11), Centrale de Kalos (13, posée sur la route), Hôtel Désolation (16),
  Caverne Gelée (17), Grotte Coda (18), Village Pokémon (bout de la 20), Chambre Néant (bout d'une branche de la 22) ;
  sans route : Usine de Poké Balls, Baie Azur (dans la mer). **Dans un lieu** : les « Arène de … » dans leur ville ; le
  labo, le Labo Platane, la gare du TMV, les Labos Lysandre et le Repaire Team Flare à Illumis ; Tour Maîtrise
  (Yantreizh), Fort de Vanitas, les portes de Roche-sur-Gliffe et de Port Tempères, le cadran solaire (Flusselles), Grotte
  Inconnue (Village Pokémon), Château de Combat (Route 7), Maison de Combat (Batisques). **Sur aucune carte** (choix de
  l'utilisateur, seulement dans « Toute la partie ») : « Kalos » (errants, distributions), Hôtels de Kalos, Super Training.
- **Natures** ajoutées à `Kinds` : Méga-Gemme (seule, avec l'heure « 20h-21h » ou la personne : rival, Lucario, Prof.
  Platane ou Joyau d'Illumis, Tarsal de Dianthéa, distribution), Champion / Championne (CT données), les heures du cadran
  (4h-11h…), starter de Kanto, Cornélia, les prix (« 10 000 P », « 48 PCo »). `SplitDetail` prend maintenant **la nature
  la plus longue** (première virgule dont la suite est une nature) : « Arène, 20h-21h, Méga-Gemme » → (Arène, 20h-21h,
  Méga-Gemme).
- Tests : `Kalos_HasEveryPlaceOfTheTable_ButKalosTheHotelsAndSuperTraining` (X et Y), `ZoneSteps_OfX_…`, `Title_…`,
  `For_…`, les théories `Maps_…` ; pages : `Map_SixthGeneration_Kalos_PlacesInsideIllumis` (`y.sav`). Vérifié dans le
  navigateur sur `y.sav` (1 280 × 900 et 2 293 × 960).

## Carte de Hoenn (Rubis Oméga, Saphir Alpha, 2026-12-08)
- **Une carte, deux versions** : `CompletionMaps.OmegaRubyHoenn` et `AlphaSapphireHoenn` (`with { Inside }`), même nom que
  la carte de Rubis, Saphir et Émeraude (« Hoenn », `?carte=hoenn`, « Carte de Hoenn ») et, depuis le 2026-12-08, le même dessin
  (`HoennLand` : celui de ces jeux, repris pour la 3e génération à la demande de l'utilisateur). Seule différence : la planque du Sentier Sinuroc (Planque Magma en Rubis Oméga, Planque Aqua en
  Saphir Alpha) ; la Planque Aqua/Magma de l'histoire est à Nénucrique.
- **Modèle : la carte du PokéNav, lue dans la ROM de Rubis Oméga** (choix de l'utilisateur, plutôt que de reprendre le
  dessin de Rubis / Saphir ; il avait trouvé « pas assez précise » une capture de 320 × 210 de cette carte, mais la
  texture de la ROM est entière) : `outils/completion_xy_carte.py` (le jeu reconnu à ses fichiers, `MAPS`) ; GARC
  **a/0/6/7**, darc ; `poke_navi_map.bclim`, **380 × 270 pixels en ETC1, sans icônes peintes** (routes en bandes plus
  claires, côte cernée d'un trait blanc, deviné comme les icônes de Kalos) ; calque `map_lower.bclyt` : volets depuis le
  centre de la carte, pixel (x + 190, 135 − y). **Une case = 11 pixels à partir du pixel (1, 5)** : la grille des volets
  est celle de la carte de Rubis / Saphir (`HoennZones`), avec une ou deux lignes de plus au sud ; l'outil coupe l'image
  de ces pixels, la case (0, 0) de la carte est donc celle du jeu. La carte va de la case 0 à 34 et de 1 à 23 (sans la
  marge vide du jeu). Trouvée en cherchant les grandes textures des darc de la ROM (pas de fichier « townmap » comme en
  X / Y ; a/0/7/0 `BG01` est un autre écran).
- **Disposition** : formes de `HoennZones`, recalées sur les volets. En plus : la **Ligue Pokémon**, une ville au nord de
  l'île d'Éternara, et la **Route Victoire**, un chemin sans numéro entre les deux ; le **Chenal 122** dans le lac, le
  Mont Mémoria sur son île ; Lavandia Sea (Chenal 108, à la place de l'Épave), Centre Météo (Route 119), Grotte de
  l'Îlot (Chenal 105) ; l'**Atoll de Combat** sur l'île au sud-est d'Atalanopolis (un point de vol du calque, pas vérifié
  dans le jeu) ; les **dix lieux des mirages** (Île, Forêt, Grotte et Mont Mirage, Forêt Impénétrable, Grotte Oubliée, Île
  de l'Arc, Grotte Évanescente, Gouffre Informe, Plaine sans Nom) en une rangée de pastilles dans la mer, en bas à droite
  (choix de l'utilisateur). Gris : Rosyères et le Chenal 122.
- **Dans un lieu** : le labo et les arènes dans leur ville, la Faille à Myokara, Le Marina (le bateau) à Poivressel, la
  Grotte Origine à Atalanopolis, la Maison des Pièges sur la Route 110, le Désert sur la Route 111, le Sanctuaire dans le
  Chenal 134, la Maison de Combat dans l'Atoll de Combat. **Sur aucune carte** (choix de l'utilisateur) : « Hoenn »
  (l'Épisode Delta, les distributions), l'Espace, le Grand Envol, le Super Training, les Salles Concours Live.
- **Natures** ajoutées à `Kinds` : les Méga-Gemmes données (Beladonis, Delta, Pierre Rochard…, « marée basse »), Champions,
  Flûte Éon, « après New Lavandia », « au-dessus de Myokara », mirage, nuages noirs, premier concours, les starters des
  autres régions, « invisible » (et ses variantes). Avec la nature la plus longue de `SplitDetail`, « Piste Cyclable,
  Méga-Gemme » garde son sous-lieu.
- Tests : `OrasHoenn_HasEveryPlaceOfTheTable_…` (Rubis Oméga et Saphir Alpha), `ZoneSteps_OfOmegaRuby_…`, `Title_…`,
  `For_…`, les théories `Maps_…` (les deux versions ; `Mirages` est une propriété : `SpotRoutes`, déclaré avant, en a
  besoin) ; pages : `Map_SixthGeneration_OmegaRubyHoenn_…` (`rubis-omega.sav`). Vérifié dans le navigateur sur
  `rubis-omega.sav` (1 280 × 900 et 2 293 × 960) ; Saphir Alpha seulement par les tests.

## Cartes d'Alola (Soleil, Lune, 2026-12-10)
- **Une carte par île** (choix de l'utilisateur : les îles sont loin les unes des autres, le jeu les montre une par une) :
  `CompletionMaps.MeleMele`, `Akala`, `UlaUla` (Lune : `MoonUlaUla`), `Poni` (Lune : `MoonPoni`), dans
  `Services/Completion/CompletionMapAlola.cs` ; boutons « Carte de Mele-Mele », « Carte d'Akala », « Carte d'Ula-Ula »,
  « Carte de Poni » (`?carte=mele-mele`…). Le Paradis Æther : une pastille dans la mer, au sud de Mele-Mele (où le met la
  vue d'ensemble du jeu). Ultra-Soleil / Ultra-Lune : voir « Cartes d'Alola et de l'Ultra-Dimension ».
- **Modèle : la carte du jeu, lue dans la ROM de Soleil** (déchiffrée, hors dépôt) par `outils/completion_sl_carte.py` :
  GARC **a/2/3/4**, membre 0, un calque **ALYT** qui contient une archive **SARC** (noms ASCII) ; `timg/land_01.bflim` à
  `land_05.bflim` = Mele-Mele, Akala, Ula-Ula, Poni, Paradis Æther, 256 × 256 en **ETC1A4** (format 11 du BFLIM : 8 octets
  d'alpha sur 4 bits puis le bloc ETC1, par tuiles de 8 × 8 ; dimensions et format dans le bloc `imag`, 0x28 octets avant
  la fin). L'île est une vue de dessus du terrain en 3D, posée sur une carte de mer bleu nuit, le reste transparent.
  **Piège : l'image est transposée** (lignes et colonnes échangées) : vérifié sur les cartes du jeu de Poképédia
  (« Localisation … USUL »), le nord en haut une fois remise droite. **Piège 2** : le cadre de la carte est semi-transparent
  (alpha < 128) et, affiché sans tenir compte de l'alpha, ressemble à de la terre sombre (deux pastilles ont d'abord été
  posées dessus). Eau : alpha < 128, ou bleu (b > r + 40 et b > g + 8) ; côte lissée comme Unys. **Une case = 8 pixels**,
  la case (0, 0) en haut à gauche de l'image. Les masques des zones du jeu (`zone_mask_XX_YY.bflim`, posés par les volets
  `mask_XX_YY` de `blyt/TownMap_MAP_LOW_000.bflyt`, transposés aussi ; « --zones ») donnent la zone de chaque route et
  ville (ce que le jeu entoure quand on la choisit) : ils ont servi à placer les lieux. Les places des icônes ne sont pas
  dans ce calque (posées par le code du jeu) : non trouvées.
- **Routes en courbes** (demande de l'utilisateur : « tu ne suis pas les routes, la carte n'a pas de sens », les bandes
  droites ne pouvaient pas suivre les chemins d'Alola) : forme `CompletionMapShape.Road`, une suite de points ;
  `CompletionMapZone.Path` en fait une courbe de Catmull-Rom (Bézier cubiques, `Curve`) qui passe par chacun ; trait de
  `RoadWidth` (0,62 case), bord sombre 0,16 plus large, bouts arrondis (`.completion-map-zone.road`). Numéro à la moitié de
  la longueur (`Halfway`), ou posé à la main (`with { LabelX, LabelY }`) quand il tombe sous une pastille (Routes 1, 2, 3,
  12, 14, 15). Une courbe finit au **milieu d'une ville**, au **centre d'une pastille** (cachés dessous) ou **sur un point
  d'une autre route** ; une pastille peut être posée sur un de ses points (Mont Ardent sur la Route 12, Champ de Baies…).
  **Jonctions** : la vue dessine les routes en courbes, puis leur couleur une seconde fois sans bord
  (`.completion-map-joint`, hors des liens), puis leurs numéros : sinon le bord sombre de l'une coupait l'autre là où
  elles se rejoignent. Les autres cartes gardent leurs bandes droites.
- **Liaisons d'après Pokébip** (demande de l'utilisateur : « regarde les cartes de Pokébip ») : chaque page du guide des
  lieux de Soleil / Lune (`pokebip.com/page/jeux-video/pokemon-soleil-lune/guide-des-lieux/<lieu>`) a la carte scannée du
  lieu et « À proximité » (lieux voisins et direction : « Nord-est : Route 3 ») ; relevées pour les 80 lieux. Ce que ça a
  corrigé : la Route 3 relie la Route 1 à la Route 2 ; la Baie de Kala'e ne s'atteint que par la Grotte Verlamer ; à Akala,
  une boucle (Ho'ohale, Route 4, Ohana, Ranch, Route 5, Route 8, Route 7, Rue du Dôme Royal, Route 6) ; le Tunnel
  Taupiqueur de Ho'ohale à la Route 9 ; la Route 15 part du Village Toko vers le nord. Les directions de Pokébip collent à la
  carte remise droite (le nord en haut).
- **Lieux de passage en chemins** (sans numéro, nom au survol, comme les chemins de Poni que l'utilisateur avait choisis) :
  Abords d'Ekaeka, Sentier de Mahalo, Ranch Ohana, Rue du Dôme Royal, Tunnel Taupiqueur, Colline Memento, Côte Reculée
  d'Akala, Plage Hano-Hano, Jardin d'Ula-Ula, Mont Lanakila (jusqu'à la Ligue) ; à Poni, Prairie, Vieille Route, Récif,
  Grand Canyon, Forêt, Plaine, Jardin, Côte, Chemin du Défi. Un lieu au bout (grotte, ruines, mont, désert) reste une
  pastille. La Plage Hano-Hano finit sur la plage, sans rien au bout (`CurvedDeadEnds` des tests).
- **Dans un lieu** : la Caldeira Toutofon dans la Colline Dicarat ; le Dôme Royal dans sa rue ; le Club Hano-Hano dans la
  Plage Hano-Hano ; le Parc de Malié à Malié ; l'Observatoire dans le Mont Hokulani ; les Ruines de l'Essor dans le Désert
  Haina ; le Manoir Chelou à Kokohio. Lune : la CT du lac est rangée sous « Lac du Halo Solaire » dans sa table (le nom de
  FlagsEditorEX), alors que le lac de Lune est le Lunaire : dans le Lac du Halo Lunaire (`MoonUlaUla.Inside`). **Sur aucune
  carte** : « Alola » (distributions), « Lieu inconnu » (dresseurs sans lieu), « Ultra-Abysses ».
- **Activités à leur lieu** (choix de l'utilisateur) : les Cellules et Cœurs de Zygarde et les Pokémon du Scanner des Îles
  sont rangés par activité dans les tables (« Zygarde », « Route 1, jour ») ; sur la carte, `CompletionMap.Activities` et
  `Located` les mettent au lieu du début de leur précision (« Route 1 », précision « jour »), s'il est sur cette carte ou
  dans un de ses lieux ; « Toute la partie » ne change pas. Natures ajoutées à `Kinds` : les cristaux Z (et qui les
  donne), « ou Parc de Malié » et les autres lieux au choix, « Œuf, Garderie », jour, nuit, les jours de la semaine.
- Tests : `Alola_HasEveryPlaceOfTheTables_…` (Soleil et Lune : chaque lieu sur une seule île, les 128 étapes des activités
  sur une île, aucun lieu sans objectif), `Alola_Moon_…`, `ZoneSteps_OfSun_…`, `Curve_…`, la théorie
  `Maps_CurvedRoads_EndAtATownASpotOrAnotherRoad_TouchNothingElse` (bouts, pastilles et villes non touchées, numéros
  visibles, routes qui ne se couvrent pas hors des jonctions : la courbe est relue dans le tracé SVG), les théories `Maps_…`
  (noms des villes hors des courbes : `RoadBoxes`) ; page : `Map_SeventhGeneration_Sun_…` (une sauvegarde de Soleil
  fabriquée : voir `pkhex.md`, la marque `BEEF`). Vérifié dans le navigateur sur une sauvegarde de Soleil fabriquée
  (1 280 × 900 et 2 293 × 960) ; Lune seulement par les tests.

## Cartes d'Alola et de l'Ultra-Dimension (Ultra-Soleil, Ultra-Lune, 2026-12-11)
- **Cinq cartes** : les quatre îles (`CompletionMaps.UltraMeleMele`, `UltraAkala`, `UltraUlaUla` ou `UltraMoonUlaUla`,
  `UltraPoni`) et l'**Ultra-Dimension** (`UltraSpace`, choix de l'utilisateur), à la fin de `CompletionMapAlola.cs`
  (l'ordre d'initialisation des champs statiques n'est garanti que dans un même fichier : elles partent de celles de
  Soleil / Lune avec `with`).
- **Carte du jeu** : dans la ROM d'Ultra-Soleil, GARC **a/2/3/8** (pas a/2/3/4 : `completion_sl_carte.py` prend l'archive
  qui a les îles), les mêmes `land_0N.bflim`. Les îles sont **redessinées** (plages en plus, 3 à 6 % de terre en plus ou en
  moins, mer plus claire) mais sur la **même grille** : la disposition de Soleil / Lune tombe juste ; seules les côtes
  changent (`UltraMeleMeleLand`…). Les masques des zones sont aux mêmes places (de tailles différentes : « --zones » lit
  leur taille).
- **Plans du guide officiel** : le guide des lieux d'Ultra de Pokébip a un plan de chaque île
  (`…/pokemon-ultra-soleil-ultra-lune/guide-des-lieux/maps/mele-mele-plan.jpg`, `akala-`, `ula-ula-`, `poni-plan.jpg`), routes
  en rouge : ils confirment la disposition des cartes d'Alola. Pour une autre région, les chercher d'abord.
- **Lieux en plus** (d'après « À proximité » et les plans) : la Plage Big Wave (Mele-Mele, tout à l'ouest, par la Route
  2 ; la Grotte de la Plage dedans), le Château Rocket dans le Paradis Æther (55 étapes, l'épisode RR), la Plage d'Ho'ohale
  (à l'ouest de la ville) et la Plaine des Pikachu (par la Route 4), les deux autels (les deux sont dans les tables
  d'Ultra), la Plage de Poni (à l'ouest de la Prairie), la Grotte de la Plaine (au nord-ouest de la Plaine de Poni). Lacs :
  les deux en Ultra-Soleil, de part et d'autre de l'anneau d'eau ; le Solaire seul en Ultra-Lune (comme les tables).
  Disparus en Ultra : la Caldeira Toutofon, l'Observatoire, les Ultra-Abysses. **Les Abords d'Ekaeka** n'ont plus de lieu
  dans les tables d'Ultra (leurs étapes sont dans la Route 1) : le chemin reste, gris (choix de l'utilisateur).
- **Ultra-Dimension** : `CompletionMap.Space` : pas de géographie, fond violet nuit (`svg.space`), le nom des pastilles
  toujours écrit (ailleurs au survol) ; les cinq Ultra-Brèches en colonne à gauche, l'Ultra-Mégalopole, l'Ultra-Centrale et
  l'Ultra-Forêt à droite. Titre « Carte de l'Ultra-Dimension » (`Title` : un nom en « Ultra- » prend « de l' »),
  `?carte=ultra-dimension`.
- Tests : `UltraAlola_HasEveryPlaceOfTheTables_TheUltraSpaceOnAFifthMap` (les deux versions), les théories `Maps_…` et
  `Maps_CurvedRoads_…` sur les cartes d'Ultra ; page : `Map_SeventhGeneration_UltraSun_FiveMaps_TheUltraSpace`
  (`ultra-soleil.sav`). Vérifié dans le navigateur sur `ultra-soleil.sav` (1 280 × 900) ; Ultra-Lune seulement par les
  tests.

## Carte de Kanto (Let's Go Pikachu, Let's Go Évoli, 2026-12-11)
- **La carte de Rouge, Bleu et Jaune reprise** (choix de l'utilisateur : Let's Go est le remake de la 1re génération) :
  `CompletionMaps.LetsGoKanto = Kanto with { … }` (même côte, mêmes villes, mêmes routes), bouton « Carte de Kanto »,
  `?carte=kanto` ; la même pour les deux versions (mêmes lieux dans les deux tables). Rouge, Bleu et Jaune gardent la leur.
- **Noms de Let's Go** (`LetsGoNames`) : L'Océane (dans Carmin sur Mer, ex-S.S. Anne), Chenal 19, 20 et 21 (numéro gardé
  sur la carte) ; pastilles refaites pour la longueur de leur nom, sinon les théories `Maps_…` refusent : la **Grotte
  Sombre** remontée sur la Route 10 (19,5 ; 6,6), son numéro dessous (7,45) (son nom couvrait celui de Safrania), la
  **Centrale abandonnée** à la même place, son nom écrit vers la gauche (il sortait de la carte).
- **En plus : la Grotte Taupiqueur** (demande de l'utilisateur ; « tu as le droit de modifier la carte pour qu'elle colle
  au jeu ») : deux Experts y sont ; une pastille sur la Route 11 (16,6 ; 11,5), à l'est de Carmin sur Mer, où est son
  entrée, son nom vers la droite (hors du carré de Carmin). **En moins** : le Souterrain (aucun lieu des tables : ses Experts,
  « Route 5, Souterrain », vont sur la Route 5, le numéro revenu au milieu de la bande) et le Parc Safari (remplacé par le
  Parc GO). La **Route 1** n'a aucun objectif dans les tables de Let's Go : grise.
- **À leur lieu** (`Activities`, comme Zygarde à Alola ; choix de l'utilisateur) : « Experts Pokémon » (154 titres) et
  « Après la Ligue » (4 étapes), leur lieu au début de la précision (« Route 4 », « Plateau Indigo, entrée »).
  « Kanto » (Meltan et Melmetal par Pokémon GO, « Pokémon GO (GO Park) ») : dans Parmanie (`Inside`), où est le Parc GO,
  une catégorie « Kanto » de sa page.
- Tests : `LetsGoKanto_HasEveryPlaceOfTheTables_…` (les deux versions), les théories `Maps_…` ; page :
  `Map_LetsGo_TheKantoOfRedAndBlue_…` (`SwitchSaves.LetsGo`, l'Expert Bulbizarre battu). Vérifié dans le navigateur sur
  `exemple-lets-go.sav` (`WriteSwitchSamples`), à 2 293 × 960.

## Cartes de Galar, de l'Isolarmure et de Couronneige (Épée, Bouclier, 2026-12-11)
- **Trois cartes** (choix de l'utilisateur : le jeu les montre à part) : `CompletionMaps.Galar` (« Carte de Galar »,
  `?carte=galar`), `IsleOfArmor` (« Carte de l'Isolarmure » : `Title` prend « de l' » pour elle, `?carte=isolarmure`) et
  `CrownTundra` (« Carte de Couronneige », `?carte=couronneige`). Mêmes lieux en Épée et Bouclier : une carte pour les
  deux. Dans `Services/Completion/CompletionMapGalar.cs`. **Piège** : une image collée dans la conversation n'arrive pas
  sur le disque ; il a fallu demander à l'utilisateur de l'enregistrer en fichier (Téléchargements).
- **Modèles** (ROM Switch chiffrée, pas de désassemblage ; choix de l'utilisateur, images hors dépôt, crédit dans le
  README) : le **plan de Galar du guide officiel** (Pokébip, guide des lieux, `carte-galar.jpg`, 1402 × 2079, un scan,
  routes en rouge) ; le **plan des Terres Sauvages** du guide (`terres-sauvages-objets.jpg`, limites des zones en
  pointillés) ; la **carte du jeu de l'Isolarmure** (Pokébip, quête des Taupiqueur, `carte.png`, 2694 × 2695) ; la **carte
  du jeu de Couronneige**, donnée par l'utilisateur (`couronneige.png`, 950 × 1002, fond transparent, dessinée en blocs ;
  Pokébip n'en a qu'une miniature). JPEG →
  PNG avec le décodeur de Windows (PowerShell, `BitmapDecoder` / `PngBitmapEncoder`). Côtes : `outils/completion_swsh_carte.py
  <image> galar|isolarmure` : image réduite (majorité des pixels sûrs), eau = bleus avec g − r > 55 (**piège** : le sol
  enneigé gris-bleu du nord de Galar passait pour de l'eau), blanc et gris incertains (nuages, étiquettes, neige,
  bâtiments : avis des voisins), **étiquettes des villes** du plan (cadres blancs sur la mer) déclarées incertaines
  (`LABELS`), petites terres et petits lacs retirés (`MAPS` : plus petite surface gardée), côte lissée comme Unys.
  Couronneige : le canal alpha gardé (`read_png` : celui de `completion_gen1_carte.py` le jette, le fond transparent
  donnait des îlots parasites), le cadre bleu-vert est de la mer, les chemins de glace de la Mer Banquise forcés en mer
  (`SEA`), lacs et rivières comblés (`CLOSED` : le Lac Poké Ball est une zone, pas un trou).
  Vérifiée en dessinant le tracé sur l'image (PowerShell, `System.Drawing`).
- **Galar** : cases de 28 pixels du plan, montrée de la ligne 10 (Winscor : le haut du plan n'est que la ville) à 74
  (Paddoxton), 29 × 64 cases. **Plus haute que l'écran** : 2,5 fois plus haute que large, montrée entière elle ferait
  ~270 px de large sur l'écran de l'utilisateur ; il a choisi qu'elle **défile** (`CompletionMap.Scroll` : figure
  `.completion-map.scroll`, toute la largeur de sa colonne, plus « sticky ») ; c'est alors le **détail du lieu** qui
  reste en vue (sticky à 4,5rem, sous la barre du haut de 3,5rem, défilant seul s'il est plus haut que la fenêtre).
  Routes en **courbes** (comme Alola) sur les tracés rouges, liaisons d'après « À proximité » du guide des lieux de
  Pokébip : Route 7 de Kickenham au Tunnel de la Route 9 (chemin gris), Route 8 de la Route 7 à Ludester, Route 9 de
  Ludester à Smashings par la Baie de Ludester (pastille sur elle), Route 10 de Winscor à la gare de White Hill et Route 2
  de Brasswick au labo de Magnolia (bouts sans rien : `CurvedDeadEnds`). Chemins : Mine de Galar (Routes 4 → 3), Mine de
  Galar nº 2 et Abords de Motorby (Skifford → Motorby), Forêt de Lumirinth (Old Chister → Corrifey). Pastille seule : la
  Forêt de Sleepwood, à l'ouest de Paddoxton. Dans les villes (`In(ville, lieux…)`) : stades et arènes, Marché de
  Skifford, Centre Pokémon Sud de Motorby, Toit d'Old Chister, Sommet de la tour (Kickenham), Tour de Combat (Winscor).
- **Zones ouvertes en surfaces** (choix de l'utilisateur, plutôt que des pastilles) : `CompletionMapShape.Area` (un
  polygone, `Area(nom, points…)`), nom **au survol seulement** (choix de l'utilisateur) à son **centre de gravité**
  (`Centroid`, pondéré par la surface), ou posé à la main (`with { LabelX, LabelY }`) quand ce centre tombe en mer, hors de
  la forme (Plaine Verdoyante, en U autour de la gare) ou sur une île posée dessus. Les **Terres Sauvages** : zones
  découpées **sur le plan de Galar lui-même** (sa bande vert foncé, ses pointillés, ses numéros ; demande de
  l'utilisateur, 2026-12-11 : une première version, tirée du plan séparé des Terres Sauvages et posée dans deux
  rectangles, « ne collait pas à l'image ») : au nord, sous Kickenham, Plateau en haut, Lac Ouragan et Coiffe à gauche,
  Fosse des Sables au milieu (le rectangle en pointillés), Miroir à droite, Plaine Rocheuse en bas ; la Prairie
  Entre-Ponts sous le pont de la Route 5 et dans la bande qui longe Motorby à l'est, les Berges de Motorby au bout de
  cette bande (la route des Abords passe dessus) ; au sud, Tour en ruines, les deux lacs Coupenotte (l'**Œil du Lac**, une
  île dans le Lac Coupenotte Est, dessinée après lui : `SurfaceIslands` des tests), les deux Milobellus, le Siège, le Bois
  de Clairjour, la Plaine Verdoyante et le Sentier de la Gare (la gare en saillie au sud). Sommets partagés entre
  voisines (ni trou ni chevauchement) ; les zones sans objectif en gris (choix de l'utilisateur).
  **L'Isolarmure** toute en surfaces (cases de 80 pixels, 34 × 33), placées d'après « À proximité » : Sables de Kudsac,
  Voie des Étirements, Plaine des Efforts, Route de l'Épreuve (Tour des Ténèbres dedans), Forêt Flexion, Plage de
  l'Épreuve, Grotte du Pugilat, Lande Boldair (les mares), Caverne Pugnacité, Lagune Circulaire (Sulfura, « Isolarmure »,
  dedans), Plaine Salutation (le Dojo dedans), l'Îlot Calméole ; les **quatre mers** en `CompletionMapShape.Water`
  (`SeaArea`) : sous la terre, elles se partagent toute la mer, leurs limites passant sous l'île.
  **Couronneige** toute en surfaces (cases de 32 pixels, 30 × 31), découpées le long des chemins et des pointillés de la
  carte du jeu, placées d'après « À proximité » : Temple Couronne, Sentier Blanche-Cime, Galeries Monte-Pic (au nord),
  Plateau Beau-Gant (la gare, le Grand Antre Dynamax dedans) et Hameau Gelé (à l'ouest), Pente Enneigée (Ruines Iceberg),
  Cavernes Gronde-Mer, Croisée Trois-Voies (Ruines du Choix), Plaine Granfroy, Repos du Géant (Ruines Pic Roche et de Fer ;
  le Cimetière Ancien posé dessus), Empreinte du Géant, Grotte du Lac, Lac Poké Ball (la Butte du Dynarbre, son île,
  posée dessus) ; la Mer Banquise en demi-disque à l'est (mer). Les montagnes du nord-est n'ont pas de zone (terre).
  Le nom d'une zone qui porte une île est décalé hors de l'île (`with { LabelX, LabelY }` : Lac Coupenotte Est, Repos du
  Géant, Lac Poké Ball).
- **Dessin des surfaces** (`CompletionMapView.Surfaces`) : en **deux couches**, d'abord leurs couleurs
  (`.completion-map-fill`, hors des liens, bord sombre fin), puis par-dessus toutes leurs liens (forme transparente,
  contour seulement au survol, au clavier ou choisie, et le nom) : sinon la voisine dessinée après cachait le nom et le
  contour. Les zones ouvertes, coupées à la côte (`clipPath#completion-map-clip`, la terre) : leurs contours peuvent
  déborder dans la mer. **Seule leur forme est coupée, jamais leur nom** (l'utilisateur : « beaucoup de noms de lieu ne
  sont pas visibles » à l'Isolarmure ; le nom, au centre d'une forme qui déborde, tombait en mer et la découpe l'effaçait).
  Le nom d'une mer est en mer sur toute sa largeur (dessiné sous la terre, il y serait caché : Mer Eau-Hisse au large). Les mers **avant la terre**, leur couleur **à moitié transparente** (vu dans le navigateur : sans
  DLC tout est rouge, des mers coloriées à plein noyaient l'île).
- **Hors carte** (choix de l'utilisateur) : « Terres Sauvages » (les DT des raids de tous les antres, DLC compris, les
  marchands, le Moti-Rallye), « Couronneige » (Artikodin, à des places au hasard). **Taupiqueur d'Alola** : une activité
  (`Activities` de l'Isolarmure), chaque étape à la zone de sa précision. Natures ajoutées à `Kinds` : boutique,
  fossiles, « ou Tour de l'Eau », la sauvegarde de Let's Go, les CT d'une seule version des arènes (« Épée, ou Corrifey
  (Bouclier) »…).
- Tests : `SwordShield_HaveEveryPlaceOfTheTables_…` (Épée et Bouclier), `Maps_Surfaces_NeverOverlap_ButAnIslandInsideItsLake`
  (points tous les dixièmes de case ; nom dans sa surface, sur aucune autre sauf le lac d'une île, sur la terre pour une
  zone ouverte, en mer sur toute sa largeur pour une mer : `OnLand` lit les contours de `Land` ; îles : `SurfaceIslands`),
  `Surface_PolygonPath_LabelAtItsCentroid`, `ZoneSteps_OfSword_…`, les théories `Maps_…` ; page :
  `Map_EighthGeneration_Sword_…` (`epee.sav`). Vérifié dans le navigateur sur `epee.sav` (sans DLC : Isolarmure et
  Couronneige toutes rouges), à 2 293 × 960.

## Carte de Sinnoh (Diamant Étincelant, Perle Scintillante, 2026-12-12)
- **La carte de Diamant et Perle reprise** (choix de l'utilisateur : « la map de la 4g, elle est très bien ») :
  `CompletionMaps.BdspSinnoh = Sinnoh with { … }` (même côte, mêmes villes, mêmes routes), bouton « Carte de Sinnoh »,
  `?carte=sinnoh` ; la même pour les deux versions (mêmes lieux dans les deux tables). Diamant, Perle et Platine gardent
  la leur.
- **Noms du remake** (`BdspNames`, pastilles et lieux d'`Inside`, parents compris) : Entrée de Charbourg, Forêt de
  Vestigion, Parc Éolien (Les Éoliennes), Grotte des Égarés (Grotte Revêche), Grotte du Ruinophile et Grotte du Retour
  (Route 214), Rive du Lac Vérité / Courage / Savoir, Mine de Charbourg, Pré de Floraville, Ruines de Bonville, QG Team
  Galaxie, Temple de Frimapic. Aucun nom allongé ne gêne les théories `Maps_…` (noms des pastilles au survol).
- **En moins** (aucun objectif dans les tables, choix de l'utilisateur) : le Café (Route 210) et le Grand Lac
  (Route 213, son numéro revenu au milieu de la bande) ; dans une ville : Féli-Télé, École de Dresseurs, Fleuriste,
  Boutique de Vélo, Centre Commercial, Restaurant (Lac Courage). La **Route 201** reste, grise : elle mène au Lac Vérité.
- **En plus** : le **Parc Rosa Rugosa** (légendaires ; il remplace le Parc des Amis) au bout de la Route 221, allongée
  jusqu'à la case 10 (elle n'est plus un bout dans le vide) ; la **Tour Perdue** (un lieu à part dans les tables, un
  sous-lieu de la Route 209 en Diamant / Perle) sur la bande verticale de la Route 209, sous Bonville. Dans leur ville
  (`Inside`) : les huit arènes, le Musée Minier de Charbourg, la Tour de Combat (Aire de Combat).
- **À leur lieu** (`Activities`) : « Concours » (précision « Unionpolis, Salle de Concours » → Unionpolis, catégorie
  « Salle de Concours ») et « Zarbi » (précision « Ruines de Bonville » → dans Bonville).
- **Hors carte** (choix de l'utilisateur) : « Grands Souterrains » (objets des cavernes) et « Statues des Grands
  Souterrains » (434 statues) : sous toute la région, ils ne comptent que dans « Toute la partie ».
- Tests : `BdspSinnoh_HasEveryPlaceOfTheTables_…` (les deux versions), les théories `Maps_…` ; page :
  `Map_BrilliantDiamond_…` (`SwitchSaves.BrilliantDiamond`, badge de Pierrick et Concours Beauté). Vérifié dans le
  navigateur sur `exemple-diamant-etincelant.sav` (`WriteSwitchSamples`, sauvegarde vide : tout en rouge, la Route 201
  en gris), à 2 293 × 960.

## Carte de Hisui (Légendes Arceus, 2026-12-12)
- **Une carte** (`CompletionMaps.Hisui`, `Services/Completion/CompletionMapHisui.cs`), « Carte de Hisui », `?carte=hisui`.
  L'utilisateur a choisi une **carte redessinée** d'après la carte du jeu, plutôt que la côte de Sinnoh reprise.
- **Modèle** : la carte de Hisui du jeu, sur Pokébip (guide des lieux de Légendes Arceus, `hisui.png`, 1920 × 1080,
  téléchargée hors dépôt avec l'accord de l'utilisateur, crédit dans le README). Les plans des régions du même guide
  (`plaines-obsidiennes.png`…) sont tournés et à leur propre échelle : ils ne se superposent pas à la carte. Aucune carte
  avec les régions marquées trouvée (ni Pokébip ni Poképédia).
- **Côte** (`HisuiLand`) : `outils/completion_hisui_carte.py <hisui.png>`, cases de 48 pixels, partie montrée de la case
  3 à 38 et de 0 à 22. Eau = turquoise (g − r > 40, b − r > 30) ; nuages et contours sombres incertains. Les quatre
  nuages du large sont forcés en mer (`SEA`). Celui du sud-ouest cache la côte : elle y est **devinée** (`hidden_coast`,
  la terre rejoint la presqu'île du bas). Les lacs Vérité, Courage et Savoir restent des trous (`CLOSED_SEA` = 60).
- **Piège** : chaque chemin de `Land` est dessiné à part (`evenodd` dans le chemin seul). Un lac mis dans un autre chemin
  que sa terre y devient une tache de terre, et la couleur des régions le couvre (vu dans le navigateur). La côte de
  Hisui est donc **un seul chemin**. Le test `Maps_ALakeIsInThePathOfItsLand_NotDrawnAsAPatchOfLand` le vérifie pour
  toutes les cartes. Il a trouvé un contour sur la terre dans Hoenn (3e chemin de `HoennLand`, cases x 18,7 à 21,1,
  y 8,9 à 10,2), plus ancien : laissé tel quel (`LoopsOnLand`), signalé à l'utilisateur.
- **Les cinq régions en surfaces** (`Area`, comme les Terres Sauvages). L'utilisateur les a placées sur une image
  numérotée de 13 secteurs :
  - **Terres Immaculées** : le nord enneigé ;
  - **Contrefort Couronné** : le Mont Couronné et le grand massif du sud ;
  - **Plaines Obsidiennes** : le Lac Vérité, le plateau entre les rivières, l'île du sud ;
  - **Marais Carmin** : la zone brune autour du Lac Courage ;
  - **Côte Lazuli** : la plaine au nord-est du Mont Couronné, les montagnes de l'est, la « main », l'île Crache-Feu.

  Le nord-ouest au-dessus de Rusti-Cité et la presqu'île du sud-ouest ne sont dans **aucune région** (terre grise).
- **Limites** : des chaînes communes aux deux régions qu'elles séparent (`LIMITS` de l'outil), donc sans chevauchement.
  L'utilisateur a jugé la première version « pas assez propre ». Les limites qui suivent une rivière sont recalées sur
  le milieu de la rivière (pixels d'eau dans la terre, rayon d'une demi-case). Toutes sont lissées (Chaikin, trois
  passes) puis simplifiées (Douglas-Peucker à 0,03 case) ; les bouts ne bougent pas. Le bout est du plateau des Plaines
  Obsidiennes est arrondi (demande de l'utilisateur : « la petite pointe à droite »). L'outil sort les appels
  `Area(...)` ; le nom de chaque région est posé à la main (`with { LabelX, LabelY }`), car le milieu de sa forme,
  mer comprise, tombe ailleurs.
- **Noms des régions en grand** (demande de l'utilisateur : à 0,32 case, la taille des zones de Galar, « trop petit ») :
  `CompletionMap.Regions` met la classe `regions` sur le SVG, et `app.css` y écrit le nom des surfaces à 0,55 case
  (toujours au survol seulement ; 0,75 était « un peu trop gros »). Largeur mesurée dans le navigateur
  (`getComputedTextLength`) : 0,3 case par lettre en gras, plus le contour blanc ; le test vérifie que chaque nom tient dans sa région et sur la terre (noms déplacés pour
  ça : Terres Immaculées plus bas, Plaines Obsidiennes au-dessus du Lac Vérité, Contrefort Couronné hors du plateau,
  Côte Lazuli à l'ouest de ses montagnes).
- **Rusti-Cité** : un carré de ville, son nom à gauche. **Dans leur région** (`Inside`, choix de l'utilisateur) : les cinq
  arènes des Nobles, le Temple de Sinnoh (Contrefort Couronné), la Vallée Enneigée (Terres Immaculées), le Siège Groupe
  Galaxie et « Rangs du Groupe Galaxie » (Rusti-Cité). **À leur région** (`Activities`) : « Flammes Étranges »
  (précision = la région) et « Zarbi » (« Plaines Obsidiennes, Bocage Agité » : rangé dans la page sous son sous-lieu).
- Tests : `Hisui_FiveRegionsAsSurfaces_…`, les théories `Maps_…` (surfaces sans chevauchement, noms sur la terre) ; page :
  `Map_LegendsArceus_…` (`SwitchSaves.Arceus`, deux Flammes des Plaines Obsidiennes). Vérifié dans le navigateur sur
  `exemple-legendes-arceus.sav` (sauvegarde vide : tout en rouge), à 2 293 × 960 ; les trois lacs visibles.

## Cartes de Paldea, de Septentria et du Terra-Dôme (Écarlate, Violet, 2026-12-17)
- **Trois cartes** (choix de l'utilisateur) : `CompletionMaps.Paldea` (`VioletPaldea` pour Violet : l'Académie Raisin
  au lieu de l'Académie Orange), `Septentria` et `TerraDome`, dans `Services/Completion/CompletionMapPaldea.cs` ; « Carte
  de Paldea », « Carte de Septentria », « Carte du Terra-Dôme » (`CompletionMap.Title` : « du » pour lui),
  `?carte=paldea`, `septentria`, `terra-dome`.
- **Modèles** (choix de l'utilisateur, après refus des images de Pokébip et Poképédia : la carte de Paldea y est
  l'illustration officielle **en perspective**, les cartes des DLC de Pokébip font 365 pixels) : **captures de la carte du
  jeu vue de dessus**, données par l'utilisateur (WebP, converties en PNG avec le décodeur de Windows) : Paldea 1024 ×
  1024, Septentria 1200 × 1200, le Terra-Dôme (une carte interactive Leaflet du Disque Indigo, filigrane NGA, coupée en
  haut et en bas). Hors dépôt, crédit dans le README. Cette fois, les images collées dans la conversation sont arrivées
  sur le disque (dossier `images` de la session).
- **Placement validé sur un brouillon** (image des zones en couleur, villes et pastilles numérotées, sur la capture) :
  les zones d'après les voisins de chaque lieu du guide des lieux de Pokébip (« À proximité », relevés pour tous les
  lieux ; Poképédia pour les sanctuaires : Bois Mourant dans la Zone Sud nº 1, Froid Cruel dans la Zone Ouest nº 1, Sol
  Corrompu dans la Forêt Toastée, Feu Ravageur dans la Zone Nord nº 2).
- **Outil** : `python outils/completion_sv_carte.py <dossier> [--images]` (lancé sans `-I` : il importe les autres outils)
  écrit `paldea.cs.txt`, `septentria.cs.txt`, `terra-dome.cs.txt` (côte, puis `Area` / `SeaArea` avec leur nom posé), à
  recopier dans `CompletionMapPaldea.cs` (la partie générée entre les commentaires « Généré par… », le reste écrit à la
  main : villes, pastilles, `Inside`). Zones : chaque pixel à la zone de la **graine** la plus proche (`PALDEA_SEEDS`,
  `SEPT_SEEDS`, plusieurs par zone), mer comprise ; **les limites sont des chaînes communes** (bords de pixels entre deux
  zones, d'un nœud où trois zones se rencontrent à un autre), lissées une seule fois (simplifiées, recalées sur les
  rivières proches, Chaikin, Douglas-Peucker) : aucun trou ni chevauchement. Le nom d'une zone au point de sa terre le
  plus loin de ses bords.
- **Paldea** : cases de 24 pixels, montrée de -4 à 42 (de la mer à gauche pour le nom de la Mer de l'Ouest) et de 4 à
  42. Eau = turquoise (r < 120, g − r > 40, b − r > 50) : la neige bleu clair du Mont Nappé et le fond gris du Cratère
  sont de la terre ; le Lac Asrol, le bassin de Mesaledo et la rivière de Levalendura restent des trous. **Le Cratère est
  un disque** (centre 19,5 ; 25,6, rayon 5,3) et **la Zone Zéro**, son fond gris tracé à part (à une demi-case au moins du
  bord du disque), **posée dessus** (`SurfaceIslands` des tests). Les **quatre mers** (`SeaArea`) entre des rayons partis
  du milieu de l'île, qui passent entre les zones que chacune longe (Pokébip) ; le nom de chacune au plus près d'un
  repère au large de sa côte, tout entier en mer (sinon les noms allaient dans les coins). 12 villes (Mesaledo en 1,3),
  14 pastilles (Ligue, Route de Cuchalaga, trois grottes, cinq repaires, quatre sanctuaires). Dans un lieu : l'Académie
  (Mesaledo), l'Abîme Zéro (Zone Zéro), la Glisse (Mont Nappé). **Activités** : « Revanches d'Arène » et « Revanches de la
  Team Star » ; pour ces dernières, la précision de la table est devenue **le repaire du chef** (Pania : Mesaledo), dans
  le générateur `outils/completion_gen9.py` et dans `Gen9CompletionData.cs`. Hors carte (choix de l'utilisateur) :
  Machine à CT, raids, Pieux des Fléaux, Mordudor, Quête de Billy et O'Nare, diplômes du Pokédex.
- **Septentria** : cases de 30 pixels, montrée de 5 à 39 et de 4 à 40. La terre est un carré (pas de mer), ses grands
  lacs et rivières en trous (eau : b − r > 45, g − r > 30 ; petites mares comblées) ; **les zones couvrent toute la
  carte**, forêt du pourtour comprise (demande de l'utilisateur, 2026-12-17 : d'abord grise, hors de `PLAYABLE`) ; leur
  nom reste dans la partie jouable (`PLAYABLE`). 10 zones, les **Terres Vierges** comprises (choix de l'utilisateur,
  d'abord proposées hors carte) ; Jaderaude en carré ; Septemplion, Parc Adorami (la Chasse aux Monstres dedans) et les lieux du
  Mont Strueux en pastilles (Val Infernal, Lac Cristallin, Gueule du Monstre, Grotte Douche Froide, Antre Interdit).
- **Terra-Dôme** : un disque (rayon 19, 96 côtés) coupé en quatre quarts (Polaire au nord-ouest, Côtière au nord-est,
  Savane au sud-est, Canyon au sud-ouest, comme sur la capture), qui débordent du disque ; Poste Central au milieu (le
  lieu « Terra-Dôme », pouvoir Vol et objets du cœur, dedans), Postes Savane et Polaire, Caverne Électrolithe, Dédale des
  Torches en pastilles ; l'**Institut Myrtille** en carré dans la mer au sud-est (choix de l'utilisateur ; le Club de la
  Ligue dedans).
- **Noms plus grands** (demande de l'utilisateur : « trop petits », « certains cachés derrière des pastilles »,
  « sans que ça soit trop gros » ; 1,3 fois d'abord, puis « encore un peu ») : `CompletionMap.LargerNames` sur les trois
  cartes, **1,5 fois** (`LargerScale`) ; app.css, `svg.larger` : villes 0,6 case, zones, mers et pastilles 0,48. `Town` et `Spot` prennent `scale` (le nom plus
  loin du carré ou de la pastille) ; les tests mesurent les noms d'après `NameScale(map)`. **Le nom d'une zone ne couvre
  plus ni ville, ni nom de ville, ni pastille** : l'outil lit les `Town(...)` et `Spot(...)` de la carte dans
  `CompletionMapPaldea.cs` (boîtes avec une marge : 0,3 autour d'une pastille) et prend le point le plus loin des bords de
  la zone où tout le nom (0,265 case par lettre, 0,6 de haut) tient sans les toucher. Paldea montrée de -4 (le nom de la
  Mer de l'Ouest, plus long, tient en mer). Hisui garde `Regions` (0,55) ; les autres cartes, leurs petits noms.
- **Pièges** :
  - les tables écrivent **« nº »** (o en exposant, U+00BA), pas « n° » (degré) ; `CompletionMaps.Slug` normalise
    maintenant en **FormKD** (« Zone Sud nº 1 » → `zone-sud-no-1`) ;
  - en assemblant les boucles des zones, une chaîne mise bout à bout était **modifiée sur place** (la liste servait aussi
    à la zone voisine) : la copier ;
  - arguments d'un script PowerShell lancé par `powershell -File` : des **chaînes**, `"24" * "1.2"` répète la chaîne
    (aperçu décalé) ; l'appeler depuis PowerShell avec `&` ;
  - un premier découpage des mers par des rayons mal placés : le nom de la Mer de l'Ouest ne tenait pas en mer ;
  - Septentria montrée jusqu'à 41 avec une terre jusqu'à 40 : une **bande de mer** en bas (vu dans le navigateur).
- Tests : `ScarletViolet_PaldeaKitakamiAndTheTerarium_…` (les deux versions), les théories `Maps_…` (surfaces sans
  chevauchement, la Zone Zéro dans le Cratère, noms des mers en mer) ; page : `Map_Scarlet_…`
  (`SwitchSaves.Scarlet`, Mesaledo et l'Académie, l'Institut Myrtille). Vérifié dans le navigateur sur
  `exemple-ecarlate.sav` (sauvegarde vide : tout en rouge, les mers violettes), à 2 293 × 960 et 1 280 × 900.

## Pokédex de Légendes Arceus : une case, trois pastilles (2026-12-12)
- Demande de l'utilisateur : la grille montrait **trois cases identiques par Pokémon** (une par étape). Choix : une case
  par espèce, trois pastilles (capturé, recherche au niveau 10, Parfait ; pleine = faite) ; le **compte reste celui des
  étapes** (726) ; filtre « Manquantes » : la case reste **tant qu'une étape manque** (jusqu'à Parfait), « Faites » : au
  moins une étape faite ; la case garde toujours ses trois pastilles.
- Code : `CompletionDex.Slots` (`Completion.cs`) réunit les étapes d'un même Pokémon (espèce et forme), dans l'ordre ;
  les autres jeux ont une étape par Pokémon : une case, sans pastilles (rien ne change). `CompletionPage.DexSlot` : image
  noire tant que la **première** étape (la capture) manque ; bulle « #722 Brindibou — capturé : fait, recherche au
  niveau 10 : à faire, Parfait : à faire » (`DexTitle`). Étapes de Hisui : texte « #722 Brindibou », l'étape en
  `Detail`. CSS `.completion-dex-pips`.
- Pièges : dans Légendes Arceus, **`SetCaught` ne fait rien** (PKHeX) : un Pokémon capturé se fabrique par
  `PokedexSave.SetPokeObtainFlags(espèce, 0, 1)` ; une **recherche finie ne se fabrique pas** dans une sauvegarde de
  `SwitchSaves.Arceus` (`SetResearchTaskProgressByForce` refuse les tâches « formes » et « quête », et le rapport,
  `UpdateSpecificReportPoke`, plante sur les blocs sans type) : le cas « Parfait » du filtre est testé sur des étapes
  marquées à la main.
- Tests : `Pokedex_LegendsArceus_OneSlotPerSpecies_WithItsThreeSteps` (page), `LegendsArceus_DexSlots_…`
  (`CompletionGen8Tests`), et `Page_FromTheAddress` (Rouge : pas de pastilles).

## Reste à faire (toutes générations)
- **Oublis et écarts avec les check-lists** : `completion-ecarts.md` (CS et CT offertes absentes en 4e et 5e génération,
  Meneurs de la Zone de Combat de Platine, Conseil 4 et Ruines Tanoby de Rouge Feu / Vert Feuille, Pokémon fixes
  d'Ultra-Soleil / Ultra-Lune, étiquettes à corriger…).
- **PokéAthlon** (HG / SS) : unités des records du Cours'Obstacles et de la Course de Relais, à vérifier sur une partie
  qui a ces trophées (voir la 4e génération).

### 6e génération (au 2026-11-13)
1. **Partie de X / Y plus avancée** (`y.sav` s'arrête au premier badge) : y chercher les **enquêtes de Beladonis**
   (variables `WK_SCENE_*` sans nom qui changent quand on les fait), vérifier le Conseil 4 (0x177 à 0x17A) et les
   Marquis du Château (l'un ou les deux de chaque doublon).
2. **Saphir Alpha** : dresseurs déduits de Rubis Oméga (pas de ROM ni de sauvegarde) ; à vérifier si l'une arrive.
3. Fichiers du `<dossier>` du générateur : pas dans le dépôt, à retélécharger sur un autre PC (sources et noms exacts :
   docstring de `outils/completion_gen6.py` ; check-lists : « Check-lists de l'utilisateur »).
4. **Médailles du PGL** : codage du rang du Club de Combat (record 121), compteur des Mirages, Dresseurs Aériens,
   éventuel titre du Château dans une variable : paires de sauvegardes avant / après (voir plus bas).
   Liste des médailles pas suivies, avec la colonne « Objectif à atteindre » que l'utilisateur remplit :
   `docs/medailles-pgl.csv` (hors du dépôt, comme `docs/succes.csv`).

### 7e génération (au 2026-11-13)
1. **Dresseurs** : ceux des routes faits le 2026-11-19 ; restent les combats lancés par un script (à ne pas reprendre
   sans l'accord de l'utilisateur), Let's Go (RomFS à extraire par l'utilisateur) ; Ultra-Lune vérifiée sur sa ROM (mêmes dresseurs qu'Ultra-Soleil) :
   `completion-gen7-dresseurs.md`.
2. **Sauvegardes** de Soleil / Lune et de Let's Go à demander (à ranger dans `MonsutaPotaru.Tests/Sauvegardes/` :
   `soleil.sav`, `lune.sav`, `lets-go-pikachu.sav`… ; `RealSavesTests`, liste « Jeux testés » du README, chapitre « Jeux
   pris en charge » du guide ; un test `Real…` comme `RealUltraSun_ProgressReadInItsFlags`). Y vérifier : titres des
   Experts (`TF:n`, ordre supposé d'après PKHeX), ordre des échanges de Let's Go (`FE_FIELD_TRADE_FIRST_01` à `08`),
   Coachs, objets rares de Let's Go gardés après usage (Scope Sylphe, Poké Flûte), lieux des Cœurs de Zygarde d'Ultra.
   **Méthode la plus sûre** pour un drapeau sans nom : deux sauvegardes juste avant et juste après l'action (battre un
   Coach, finir une épreuve), et comparer les drapeaux et variables qui changent (marche à suivre : « Trouver de
   nouveaux drapeaux : paires de sauvegardes », plus bas).
   Aussi : l'ordre de `FE_SIREN_COMPLETE_01` à `08` (les épreuves restent comptées par leur cristal Z en attendant).

### 8e génération (au 2026-11-13)
1. **Sauvegardes** de DÉ/PS et de Légendes Arceus à demander (`diamant-etincelant.sav`, `legendes-arceus.sav`…) : y
   vérifier les badges (ordre des drapeaux 124 à 131), les concours, les statues (une statue posée dans la base
   quitte-t-elle la liste ? l'étape redeviendrait « à faire »), et pour Arceus les drapeaux de l'histoire, les montures,
   les missions (deux sauvegardes juste avant et juste après une mission, comparer les blocs) et les revanches des
   Monarques.
2. Épée / Bouclier : une sauvegarde **avec les DLC**, pour les blocs des objets cachés de l'Isolarmure et de Couronneige,
   le Pokédex à trois régions et l'ordre des échanges.
3. Dresseurs : seulement avec la RomFS (`.xci` chiffré de l'utilisateur : il faut les clés de sa console), comme en 6e.

### 9e génération (au 2026-11-14)
1. **Une vraie sauvegarde** d'Écarlate ou de Violet (Switch : JKSV, le fichier `main`, à ranger en `ecarlate.sav` /
   `violet.sav`) : vérifier les clés de dresseur des combats de scénario et des revanches (sont-elles écrites ?), les
   lieux des dresseurs, les recettes de CT (une CT au sol débloque-t-elle sa recette ?), et ajouter un test `Real…`.
2. **Légendes Z-A** : avec sa check-list (`flags_gen9lza_en.txt` de FlagsEditorEX n'a presque pas de lieux).
3. Classes des dresseurs : traductions à la main (`CLASSES`) à comparer avec le jeu en français.

## Trouver de nouveaux drapeaux : paires de sauvegardes (toutes générations, 2026-11-14)
Quand FlagsEditorEX ne nomme pas le drapeau d'une étape (ou le nomme mal), la méthode sûre est une **paire de
sauvegardes** : l'une juste avant l'action, l'autre juste après, puis comparer tout ce qui a changé.

### Ce que fait l'utilisateur, dans le jeu
1. Se placer juste avant l'action (devant le PNJ, à l'entrée de l'arène, avant de rendre la mission), **sauvegarder**, et
   copier le fichier : `<jeu>-avant-<action>.sav` (ex. `legendes-arceus-avant-mission-12.sav`).
2. Faire **une seule** action (rendre une mission, battre un Coach, monter d'un rang), sans rien d'autre : pas de
   détour, pas de nouveau lieu visité, pas d'objet ramassé, pas d'heure qui change (chaque à-côté lève d'autres drapeaux
   qui brouillent la comparaison).
3. **Sauvegarder** tout de suite après, et copier le fichier : `<jeu>-apres-<action>.sav`.
4. Pour une action qui se répète ou monte par paliers (rang du Groupe Galaxie, Tour de Combat), une troisième
   sauvegarde après le palier suivant aide à distinguer un compteur d'un drapeau.
5. Déposer les fichiers dans `MonsutaPotaru.Tests/Sauvegardes/` (ou ailleurs : seule la partie de référence y reste,
   sous un nom clair, les paires peuvent être supprimées une fois exploitées) et dire à Claude quelle action sépare
   chaque paire. Récupérer une sauvegarde : émulateur (fichier brut, souvent sans extension), console 3DS (Checkpoint),
   Switch (JKSV : le fichier `main`).

### Paires utiles (au 2026-11-14)
- **Légendes Arceus** : avant / après une **mission secondaire** rendue, puis une **mission principale** ; avant / après
  la **revanche d'un Monarque** (bloc `KNobleRematchRecords`) ; avant / après la monture **Gueriaigle** (`FSYS_RIDE_OPEN_09` ?).
- **Épée / Bouclier** : avant / après une **montée de rang à la Tour de Combat** (Poké Ball → Super Ball…) ; une partie
  **avec les DLC** (blocs des objets cachés `0xE479EE37` et `0xE579EFCA`, Pokédex à trois régions) ; avant / après un
  **échange du jeu** (ordre de `FSYS_NPC_TRADE_01` à `11`).
- **Diamant Étincelant / Perle Scintillante** : avant / après un **badge** (drapeaux système 124 à 131) ; avant / après
  avoir **posé une statue** dans la base secrète (reste-t-elle dans `UndergroundItemList8b` ?).
- **X / Y** : avant / après une **enquête de Beladonis**.
- **Soleil / Lune, Let's Go** : avant / après une **épreuve** (ordre de `FE_SIREN_COMPLETE_01` à `08`), un **Coach**, un
  **échange contre une forme d'Alola** (ordre de `FE_FIELD_TRADE_FIRST_01` à `08`), un **titre d'Expert** (`TF:n`).

### Ce que fait Claude : comparer
- Un petit projet console dans un dossier temporaire (scratchpad), avec le paquet `PKHeX.Core` de la version de
  `MonsutaPotaru.csproj` ; `SaveUtil.GetSaveFile(octets)` sur les deux fichiers, puis lister **tout ce qui diffère** :
  - 8e génération, Épée / Bouclier et Arceus : chaque bloc de `sav.Accessor.BlockInfo` (même clé) dont le type
    (`Bool1` → `Bool2`) ou les octets changent ; DÉ/PS : `FlagWork.GetFlag(n)` (0 à `CountFlag`), `GetSystemFlag(n)`,
    `GetWork(n)`, `BattleTrainer.GetIsWin(n)`, et `UndergroundItemList8b.ReadItems()` pour les statues ;
  - 5e à 7e génération : `EventWork.GetEventFlag(n)` et `EventWork.GetWork(n)` (Let's Go : `EventWork.GetFlag(n)`) ;
    1re à 4e génération : drapeaux d'événements et variables de script, comme dans les générateurs.
- Rapprocher chaque changement de la liste de FlagsEditorEX du jeu (même clé ou même numéro, colonne du nom interne) ;
  écarter le bruit : temps de jeu, coordonnées, date et heure, graines aléatoires, compteurs de pas, drapeaux d'arrivée
  dans un lieu (`FSYS_ARRIVE_*`), apparitions d'objets ou de PNJ (`z_…`, `FV_…`).
- Un drapeau qui ne change qu'avec l'action est le bon : l'ajouter au générateur (`c.f('NOM')`, ou `X:clé` / `E:n`
  sans nom, avec un commentaire qui dit d'où il vient), régénérer la table, ajouter un test sur la sauvegarde « après »
  (et « avant » : l'étape n'y est pas faite), noter le résultat ici et retirer la ligne de « Paires utiles ».

## Ordre des lieux (3e à 6e génération, 2026-11-12 ; 7e : liste complète écrite à la main, voir plus haut)
- Dresseurs et objets : groupés par lieu, rangés par `completion_gen3.anchored_rank` : première mention du lieu dans la
  liste d'ordre **en mot entier** (« Route 1 » ne prend plus la place de « Route 10 », « Route 3 » celle de « Route 30 ») ;
  s'il manque, son voisin désigné (`ANCHORS` de chaque générateur, suivi en chaîne) ; sinon, pour une route ou un chenal,
  le numéro le plus proche. Le nom du lieu départage deux lieux au même rang : chaque lieu reste d'**un seul bloc**
  (avant : en Rubis / Saphir, les dresseurs de 49 lieux éclatés en 83 blocs). Un lieu sans rang arrête le générateur.
  Vérifié par les tests des tables (`CompletionGen3Tests`, `CompletionGen4Tests`).
- 4e génération : `completion_gen4_ordre.json` ne reprend que les lieux des étapes **Histoire** des check-lists ; les
  lignes du Pokédex ou des CT citent des lieux de capture et rangeaient des routes en fin de liste (Route 201, Route 29).
  Les routes de Kanto d'HG / SS ont une ville voisine (sinon rangées par numéro près de la Route 30).
- 6e génération : `completion_gen6_ordre.json` (lignes « Histoire » des deux CSV, sans Bourg Croquis : sa
  seule étape vient après la Ligue et rangeait la ville de départ à la fin ; rangé avec Quarellis dans `ANCHORS`) ; les mirages de Rubis Oméga / Saphir Alpha avec « Hoenn » (après l'Épisode Delta).
- 3e génération : `completion_gen3_ordre.json` ne reprend que les lignes « Histoire » et « Arène / Ligue » des CSV de
  l'utilisateur (`Suivi_Pokemon_Rubis_Saphir.csv`, `_Emeraude.csv`, `_RougeFeu_VertFeuille.csv`, dans
  l'ordre des lignes). Routes de Kanto et lieux annexes : voisin dans `ANCHORS` (la Route 1 avec Jadielle, les Routes 14
  et 15 avec Parmanie, l'Île 7 avec l'Île 6…). La table régénérée a les mêmes lignes qu'avant, seul l'ordre change.

## Ajouter une génération
- Une nouvelle table et sa lecture (`Gen2Completion` sert de modèle ; sans désassemblage : `Gen6Completion`, `Gen7Completion`
  pour un Pokédex qui n'est pas « 1 à n », comme celui de Let's Go) ; `CompletionGames.For` et `Steps` choisissent
  selon la sauvegarde. Garder les sections au même poids ; `CompletionProgress.Of` ne montre que celles du jeu.
- PKHeX a des noms de drapeaux à partir de la 2e génération (`Resources/text/script/gen2/flags_*`), mais incomplets
  (152 pour Or / Argent) : les désassemblages restent la source.

## Complétion (100 %) : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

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
- **Lue dans la sauvegarde liée** à chaque affichage de sa page (drapeaux d'événements, objets ramassés, objets cachés, échanges,
  badges, Pokédex « capturé » du jeu, Panthéon, amitié de Pikachu) : à jour à chaque mise à jour de la sauvegarde. Rien
  à cocher à la main. Exception : un monde Minecraft, plus lourd, n'est lu qu'une fois par version (`WorldStepsCache`, en
  mémoire, 32 mondes) ; pour qui n'a pas All the Mons, il n'est pas lu du tout (`allTheMons` de `ListAsync` et
  `GetAsync`). La liste des
  complétions, les statistiques et les sauvegardes proposées à la création ne lisent aussi chaque fichier qu'une fois par
  version (`SaveSummaryCache` ; progression gardée par complétion : la même sauvegarde peut passer de Rouge à Bleu).
- **Sections** au même poids (pourcentage global = moyenne des sections, fractions exactes, arrondi vers le bas : 100 %
  seulement quand tout est fait) : Histoire (badges, étapes clés, Ligue ; Jaune : amitié de Pikachu au maximum ; 2e
  génération : les 16 badges, Red ; 7e génération : les épreuves par leur cristal Z, les Poké Montures), Pokédex (les
  151, les 251, ou le national de 386 en 3e génération, de 493 en 4e, de 649 en 5e, de 721 en 6e, de 802 en Soleil /
  Lune et de 807 en Ultra-Soleil / Ultra-Lune, Mew, Celebi, Jirachi, Deoxys, Arceus, Genesect et Marshadow compris ;
  Let's Go : les 151 de Kanto, Meltan et Melmetal ; Épée / Bouclier : les 584 des Pokédex de Galar, de l'Isolarmure et de
  Couronneige, les DLC comptent toujours ; Diamant Étincelant / Perle Scintillante : le national de 493 ; Légendes Arceus :
  les 242 de Hisui, chacun en trois étapes, capturé, recherche au niveau 10 et Parfait, réunies dans une case à trois
  pastilles ; Écarlate / Violet : les 692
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
  concours de rang Master, 28 Zarbi (vus au Pokédex en Diamant / Perle / Platine, **capturés** en HG / SS comme le
  demande le jeu ; capturés aussi en 2e génération), formes de Motisma, Giratina et Shaymin en Platine, puzzles et
  salles des Ruines d'Alpha en HeartGold / SoulSilver, et les **rubans** des Super Concours Normal à Ultra (Diamant, Perle, Platine), les
  six Aptitude de la Tour de Combat et Effort ; un ruban compte s'il est sur un Pokémon **de la sauvegarde** (équipe ou
  boîtes : parti à la banque, l'étape redevient à faire, choix de l'utilisateur), et le **PokéAthlon** d'HG / SS (77 étapes :
  5 parcours gagnés, trophées et objets exposés des quatre salles du musée, recalculés d'après le bloc PokéAthlon de la
  sauvegarde, 27 Cartes Mémo ; pas les parcours en connexion ni la Coupe des Cracks) ; en 5e génération : Chefs du Métro de Combat, les 100 parures du Music-Hall, et en
  Noire 2 / Blanche 2 chaque tournoi du PWT et chacune des 254 médailles, dont celles du Gratte-Ciel Noir / de l'Arbre
  Creux Blanc et des films de Pokéwood ; en 6e génération : Maison de Combat (Châtelaines en normal et en Super), les 30
  épreuves du Super Training, en X / Y chaque noble du Château de Combat (son drapeau de dresseur), et en Rubis Oméga / Saphir Alpha la progression des Concours Live, plus les médailles du PGL
  qui laissent une trace (compteurs du jeu, Pokédex, Panthéon, Maison, O-Aura, nobles : `Gen6Medals.cs`) ; en 7e génération :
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
  défaut »). **Mode compact** (interrupteur de la page, réglage du compte qui regarde, aussi dans « Préférences ») :
  cartes sans la sauvegarde ni le détail des sections. Création : jaquettes groupées par génération, repliées au départ, comme pour les living dex
  (`Shared/GamePicker.razor`).
- Page : `?section=pokedex|dresseurs|objets|rencontres|quetes` (Histoire sans rien), `?filtre=manquants|faits` ; étapes
  rangées par lieu dans l'ordre de l'aventure (lieux repliables, voir plus bas) ; Pokédex et Zarbi en sprites du jeu, comme le living dex.
  **Survol** (`app.css`, sous `.completion-step`) : l'étape sous la souris ressort, pour ne pas s'y perdre dans les
  longues listes ; ligne de liste et ligne de chapitre sur fond teinté avec une barre à gauche, case de grille et case du
  Pokédex avec un contour. Couleur du thème (`--bs-primary` / `--bs-primary-rgb`, redéfinies par Ardoise et Pokédex),
  jamais un bleu fixe ni `--bs-primary-bg-subtle` (que les thèmes ne redéfinissent pas).
- **All the Mons** (`LivingDexGame.AllTheMons`, `Services/Cobblemon/AllTheMonsCompletion.cs`, tables
  `AllTheMonsCompletionData.cs` générées par `outils/completion_allthemons.py` sur une instance du modpack) : sur un monde
  Minecraft stocké, une par compte. Trois sections, dans cet ordre : **Quêtes** (`?section=` vide ; tout le livre de
  quêtes de FTB Quests, optionnelles et chapitres « WIP » compris, 4 656 quêtes ; sans les 60 notes « Tous droits
  réservés » d'All the Mods, invisibles hors du mode édition), **Succès** (`?section=succes` ; les 1 735 succès affichés
  dans l'écran des progrès, cachés compris : Minecraft, mods, et ceux du script kubejs du modpack ; pas les recettes) et
  **Pokédex** (`?section=pokedex` ; les 1 025 espèces, Piglich et Creepyon, lues dans le Pokédex de Cobblemon : faite une
  fois capturée, quelle que soit la forme ; une espèce seulement vue le dit dans sa bulle). **Chaque section compte pour
  un tiers** (choix de l'utilisateur, comme les jeux ; le Pokédex d'All the Mons entre dans la ligne « Pokédex » des
  statistiques). Étapes rangées par chapitre (« Cobblemon — Evolution ») et
  par onglet ; quête ou succès caché pas encore fait : « Quête cachée » / « Succès caché ». **Titres seulement**, jamais
  les descriptions (licence du modpack), en français quand le modpack ou le mod les traduit, sinon en anglais. Tables
  relevées sur All the Mons 2.1.0 : une quête ou un succès ajouté par une mise à jour est ignoré jusqu'au prochain relevé.
- **Cartes** : Kanto pour Rouge, Bleu et Jaune ; **Johto et Kanto** pour Or, Argent et Cristal (deux boutons, une carte
  ouverte à la fois) ; **Hoenn** pour Rubis, Saphir et Émeraude (une carte, deux versions : les lieux d'Émeraude en plus
  pour Émeraude ; routes de mer nommées « Chenal » ; le dessin de la carte du PokéNav de Rubis Oméga, comme pour Rubis
  Oméga et Saphir Alpha) ; **Kanto et les Îles Sevii** pour Rouge Feu et Vert Feuille (deux
  boutons ; les îles des trois cartes du jeu réunies en une, chemins des îles sans numéro écrit) ; **Sinnoh** pour
  Diamant, Perle et Platine (une carte, deux versions, comme Hoenn ; lacs dans la terre ; le Mont Couronné, un chemin sans numéro) ;
  **Johto et Kanto** pour HeartGold et SoulSilver (deux boutons, d'après la carte du Pokématos) ; **Unys** pour Noire et
  Blanche, et pour Noire 2 et Blanche 2 (une carte par paire, deux versions chacune : Ville Noire ou Forêt Blanche au même
  carré ; « Carte d'Unys », `?carte=unys` ; ponts et Forêt d'Empoigne en chemins sans numéro ; en Noire 2 / Blanche 2, les
  médailles sur aucune carte) ; **Kalos** pour X et Y (une carte, mêmes lieux ; Illumis en grand carré de 2 cases ; la
  Route Victoire, un chemin sans numéro ; « Kalos », les Hôtels de Kalos et le Super Training sur aucune carte) ; **Hoenn**
  pour Rubis Oméga et Saphir Alpha (la carte du PokéNav du jeu, la même que pour Rubis, Saphir et Émeraude, deux versions ; la Ligue Pokémon à part d'Éternara ; les
  mirages en rangée dans la mer ; « Hoenn », l'Espace, le Grand Envol, le Super Training et les Salles Concours Live sur
  aucune carte) ; **Mele-Mele, Akala, Ula-Ula et Poni** pour Soleil et Lune (une carte par île, Ula-Ula et Poni en deux
  versions ; **routes en courbes** qui suivent les chemins du jeu, reliées d'après Pokébip, numéro à mi-chemin, couleur
  redessinée par-dessus les jonctions ; lieux de passage en chemins sans numéro ; les Cellules de Zygarde et le Scanner des
  Îles au lieu de leur précision ; « Alola », « Lieu inconnu » et « Ultra-Abysses » sur aucune carte) ; les mêmes îles pour
  Ultra-Soleil et Ultra-Lune (côtes d'Ultra, plages et lieux d'Ultra en plus, les Abords d'Ekaeka en gris) et une **5e
  carte, l'Ultra-Dimension** (fond violet nuit, noms des pastilles écrits) ; **Kanto** pour Let's Go Pikachu / Évoli (la
  carte de Rouge, Bleu et Jaune, ses lieux sous leur nom de Let's Go, la Grotte Taupiqueur en plus, sans Souterrain ni
  Parc Safari ; les Experts et l'après-Ligue au lieu de leur précision, Pokémon GO à Parmanie ; la Route 1 en gris) ;
  **Galar et l'Isolarmure** pour Épée et Bouclier (Galar, plus haute que l'écran, **défile**, le détail du lieu restant en
  vue ; routes en courbes ; **zones ouvertes en surfaces** coloriées, coupées à la côte : les Terres Sauvages, toute
  l'Isolarmure, ses mers à moitié transparentes sous la terre ; le Taupiqueur d'Alola à sa zone ; « Terres Sauvages » et
  « Couronneige » sur aucune carte) ; **Couronneige** aussi pour Épée et Bouclier (toute en surfaces, la Mer Banquise en
  mer) ; **Sinnoh** pour Diamant Étincelant et Perle Scintillante (la carte de Diamant et Perle, ses lieux sous leur nom du
  remake, le Parc Rosa Rugosa et la Tour Perdue en plus, sans Café ni Grand Lac ; Concours à Unionpolis, Zarbi aux Ruines
  de Bonville ; les Grands Souterrains sur aucune carte ; la Route 201 en gris) ; **Hisui** pour Légendes Arceus (la carte
  du jeu redessinée, les cinq régions en surfaces aux limites lissées le long des rivières, Rusti-Cité en carré ; arènes
  et temples dans leur région, Flammes Étranges et Zarbi à la région de leur précision) ; **Paldea, Septentria et le
  Terra-Dôme** pour Écarlate et Violet (trois boutons ; un monde ouvert sans routes : zones en surfaces aux limites
  lissées, villes en carrés, grottes, repaires, sanctuaires et postes en pastilles ; le Cratère en disque et la Zone Zéro
  posée dessus ; les quatre mers de Paldea ; les revanches d'Arène et de la Team Star au lieu de leur précision ;
  « Carte du Terra-Dôme » ; Septentria couverte de zones jusqu'aux bords ; tous les noms 1,5 fois plus grands, ceux des
  zones posés hors des villes et des pastilles) ; aussi chez les autres. Bouton « Carte de Kanto » (puis « Toute la partie » pour la refermer ;
  l'autre bouton reste, pour passer d'une carte à l'autre), `?carte=kanto` (`?carte=1` : la première, anciennes
  adresses) ; villes (nom collé au carré), routes, et une pastille par donjon d'une route, posée
  au milieu de la route (Mont Sélénite… ; la Centrale à côté en 1re génération), chacun vert si tout est fait,
  jaune à partir de la moitié, rouge en dessous, gris sans objectif, toutes sections sauf le Pokédex, une étape ratée
  comptant comme pas faite. Un clic (`?lieu=argenta`) montre à droite de la carte la page réduite au lieu : ses sections
  seulement, jamais le Pokédex, étapes rangées par sous-lieu (étages dans l'ordre de la visite), la nature (« caché »,
  « cadeau ») restant à côté de l'étape, puis, pour une ville, une catégorie par donjon ou bâtiment (Sylphe SARL dans
  Safrania), qui n'est pas sur la carte (ses étapes comptent dans la couleur de la ville) ; **toutes ces catégories
  dépliées** à l'ouverture du lieu et à chaque changement de section. Un bâtiment à étages écrit dans
  la précision (« Tour Radio, 2e étage ») : ses étages à la suite, en montant. En Hoenn, un lieu peut aussi être dans une
  route ou une pastille (fonds marins dans leur chenal, Planque Magma d'Émeraude dans le Sentier Sinuroc, Grotte Atelier
  dans la Zone de Combat) ; quelques pastilles sans route : la Route Victoire, à côté d'Éternara, et les îles. En Sinnoh,
  la rive d'un lac est dans son lac, le Vieux Château dans la Forêt Vestigion, les Colonnes Lances et le Monde
  Distorsion dans le Mont Couronné, les oiseaux errants de Platine (« Sinnoh ») dans Vestigion. En HeartGold / SoulSilver,
  Raikou et Entei (errants) dans la Tour Cendrée, les errants « Kanto » à Bourg Palette, la Grotte Argentée dans le Mont Argenté. En Unys, les
  errants « Unys » sur la Route 7, le Château Enfoui dans le Désert Délassant, l'Espace Guide dans la Grotte Parsemille,
  les Ruines des Abysses dans la Baie Vaguelone.
- **Lieux repliables** (toutes les complétions, sauf le Pokédex qui garde sa grille d'images) : chaque lieu (chapitre ou
  onglet pour All the Mons) est une ligne repliée au départ, avec son avancement et sa barre ; un clic la déplie
  (`?ouverts=0,5`, rangs des lieux de la section, vidé au changement de section) ; **Tout déplier / Tout replier** ; un
  lieu sans étape à montrer avec le filtre disparaît. Étapes en **liste** ou en **grille** de cases (vertes si faites,
  rouges si ratées ; image du Pokémon et précision dans la case), réglage du compte qui regarde (« Préférences »), chez
  soi comme chez les autres. **Tri des lieux** : par défaut (ordre de l'aventure) ou par complétion (part d'étapes faites
  de tout le lieu, égalités dans l'ordre de l'aventure), ↑ / ↓ ; dans l'adresse (`?tri=`, `?ordre=desc`), sinon le tri
  par défaut du compte qui regarde ; les lieux ouverts le restent.
