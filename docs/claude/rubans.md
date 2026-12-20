# Rubans (« Défis » → « Rubans », 2026-11-11)

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Rubans comptés : `Services/Ribbons.cs` ; suivi : `Services/RibbonService.cs`, table `RibbonTrackers`.

## Choix de l'utilisateur
- Liste de référence : Pokébip, « Tous les rubans ». Comptent les rubans que **n'importe quel Pokémon** peut obtenir en
  jouant ; pas ceux des distributions (Classique, Premier, Évènement, Anniversaire, Souvenir, Souhait, Spécial, Champion
  du Monde, Vainqueur Championnat, Partenaire), ni des anciens tournois (Marine, Ciel, Record, Pays, Monde, Champion
  Régional / National / Combat). **Colosseum / XD comptent** (National, Terre). Les Marques ne comptent pas (Pokébip ne
  les liste pas). **Exceptionnel ne compte pas** (retiré à sa demande le 2026-11-11 : dû au hasard d'un Échange Miracle).
- **Souvenirs seuls** : les rubans de concours (20 de Hoenn, 20 de Sinnoh) et de la Tour de Combat (Gagnant, Victoire, six
  Aptitude) de 3e / 4e génération ne sont pas listés un par un : Souvenir Concours (sur 40) et Souvenir Combat (sur 8),
  un ruban chacun, obtenu dès que le compteur dépasse 0, image dorée (`…2.png`) au complet. 42 cases en tout.
- **Complétion sur 88** (demandée le 2026-11-11) : chaque ruban réuni dans un souvenir compte (40 rubans simples + 40 de
  concours + 8 de combat), d'après le compteur, connu même quand le détail ne l'est pas (`RibbonState.Earned`, `Worth`,
  `Ribbons.Total`). Les filtres comptent des cases : un souvenir entamé est dans « Manquants » (`Missing`) et
  « Possédés » (`Owned`).
- **Fenêtre du détail** : **au plus 4 cases par ligne** (demandé le 2026-11-11) ; largeur `min(100vw - 4rem, 88rem)`
  (`.collection-dialog.ribbon-dialog` : deux classes, sinon les 28rem de `.collection-dialog`, plus bas dans `app.css`,
  l'emportent). Cases d'au moins 17rem et d'au moins le quart de la ligne (`minmax(max(17rem, (100% - 3 gaps) / 4), 1fr)`) :
  4 colonnes sur l'écran de l'utilisateur, 3 à 1 000 px CSS, une sur téléphone.
- **Même liste pour tous**, sans mention « plus obtenable » : un ruban impossible pour ce Pokémon (né trop tard) reste
  simplement manquant. L'utilisateur envisage de renvoyer des Pokémon dans les anciens jeux (hackroms) : ne pas ajouter
  de calcul « encore possible » sans lui demander.
- **Pokémon parti** : le suivi reste (« Plus dans ta collection », derniers rubans connus) et se remet à jour s'il revient.
- **Détail d'un souvenir** : un clic sur Souvenir Concours ou Souvenir Combat ouvre une fenêtre avec chacun de ses rubans
  (40 : Hoenn Normal / Super / Hyper / Master, Sinnoh Normal / Méga / Ultra / Master, par catégorie ; 8 : Gagnant,
  Victoire, six Aptitude), obtenu ou manquant.
- Images : celles de PKHeX (`PKHeX.Drawing.Misc/Resources/img/ribbons`, 40 × 40), `outils/images.py rubans`. Depuis le
  2026-12-05, le script prend aussi tous les autres rubans et Marques de PKHeX (161 images) : l'onglet « Rubans » de la
  fiche d'un Pokémon montre **tous** les rubans portés, distributions comprises (`collection.md`, « Fiche d'un Pokémon »).
  Ce suivi-ci ne compte toujours que les 42.

## Lecture des rubans (`Ribbons`)
- Par les interfaces de PKHeX (`IRibbonSetCommon3` à `9`, `IRibbonSetEvent3`, `IRibbonSetMemory6`…), pas par
  `RibbonIndex` : PK3, CK3 / XK3, PK4 / PK5 n'implémentent pas `IRibbonIndex`. Un format qui ne connaît pas le ruban répond
  non (PK1, PK2 : aucun ruban).
- Souvenirs avant la 6e génération (`MemoryCounts`) : 3e génération et Colosseum / XD, un rang de 0 à 4 par catégorie
  (`RibbonCountG3Cool`…) ; 4e et 5e, chaque ruban de Hoenn et de Sinnoh à part (`IRibbonSetUnique4`) ; Gagnant / Victoire
  (`IRibbonSetUnique3`) et les six Aptitude ajoutés au combat. À partir de la 6e : `RibbonCountMemoryContest` / `Battle`.
- Un ruban ajouté à `Ribbons.All` : sa clé dans `Has` (sinon exception), son nom dans la liste `RIBBONS` de
  `outils/images.py` (test `RibbonsTests.ImagesScript_DownloadsEveryRibbon`), les totaux « 42 » (cases) et « 88 » (complétion) des tests et du guide.
- Détail des souvenirs (`ContestParts`, `BattleParts`, images dans `RIBBON_PARTS`) : en 3e génération et Colosseum / XD,
  le rang atteint par catégorie (`RibbonCountG3Cool` = 2 : Normal et Super) ; en 4e et 5e, un booléen par ruban, lu par
  son nom chez PKHeX (réflexion sur `Ribbon` + clé) ; à partir de la 6e (`IRibbonSetMemory6`), seulement le compteur :
  `Owned` null (« Inconnu ») sauf à 0 (tous manquants) ou au complet (tous obtenus), et la fenêtre le dit.
- Façons de les obtenir : réécrites d'après Pokébip (ne pas recopier son texte).
- `Ribbons.Holds(pk, clé)` : un ruban simple ou un de ceux des souvenirs, sur ce Pokémon. Sert à la **complétion** de 3e
  et 4e génération (étapes « Obtenir le Ruban … », condition `RB:clé` : voir `completion.md`, « Rubans »).

## Suivi (`RibbonService`)
- Retrouvé par `BankPokemon.Fingerprint` (index unique compte + empreinte) : les lignes d'une sauvegarde stockée sont
  effacées et recréées à chaque mise à jour (`StoredSaveService`, `ExecuteDeleteAsync`). Plusieurs exemplaires de même
  empreinte : le plus récent (`DepositedAt`). Pas d'œufs, pas d'empreinte vide.
- Chaque `ListAsync` / `GetAsync` recopie le Pokémon dans le suivi quand ses octets ont changé (`RefreshAsync`) : le
  dernier état connu sert quand il est parti. Pas de lien vers `BankPokemon` (il disparaît à chaque mise à jour).
- 1re / 2e génération : empreinte IV + dresseur + famille ; elle change au transfert par la Banque Pokémon (nouveau PID) :
  le suivi le perd (accepté).
- Un transfert entre la 3e génération et les suivantes qui change le PID (5G → 4G et retour, Zarbi vers la 3G) : le suivi prend la
  nouvelle empreinte (`RibbonService.FollowAsync`, dans la transaction du transfert, du retrait ou de la GTS ; choix de
  l'utilisateur, 2026-12-19). Rien si la nouvelle empreinte est déjà suivie.
- Pas de page publique chez les autres joueurs pour l'instant (pas de réglage de visibilité). Les **statistiques** (onglet
  « Défis », `statistiques.md`) montrent pourtant leurs totaux et moyennes à un visiteur (case « Statistiques »).
- Ajout (2026-11-15, demandé « comme le parc ») : `CollectionPicker`, le choix du dépôt GTS (recherche, origine, tri,
  colonnes, pastilles ; colonnes gardées le temps de la page, `@key` changé à chaque ouverture pour repartir de zéro).
  Grisés : `UnavailableAsync` (id → raison : œuf, sans empreinte, déjà suivi), relu après un refus de `AddAsync`.
  **Choix de l'utilisateur** : pastilles dans l'ajout seulement, pas sur la liste des suivis (ni liste « Origine »).
  La recherche de la vue générale est en mémoire, sans accents (`BankPokemon.SortKey`).
- Surnom : comparé à l'espèce sans majuscules ni accents (`IsNickname`) : « PIKACHU » de 3e génération n'est pas un surnom.
- Nom de la page de liste : `RibbonList` (une classe `Ribbons` dans `Components.Pages` cacherait `Services.Ribbons`).

## Tests
- `RibbonsTests` (lecture par format, souvenirs, liste de `images.py`), `RibbonServiceTests` (sauvegarde mise à jour,
  Pokémon parti puis revenu, refus), `RibbonPagesTests` (bUnit). Stryker sur `Ribbons.cs` (2026-11-28) : 91,4 % puis
  98,7 % ; ajoutés : noms des 48 rubans des souvenirs et rangs de leurs textes, « comment l'obtenir » qui commence par une
  majuscule (les textes en deux morceaux), Souvenir Combat obtenu, détail vide en 1re / 2e génération, chaque catégorie de
  3e génération, `Holds` (un PK9 n'a ni `IRibbonSetUnique3` / `4` ni `IRibbonSetOnly3` : c'est lui qui distingue un ruban
  simple d'un ruban de souvenir). Restent des équivalents (voir `docs/qualite-tests.md`). Pokémon avec rubans pour le navigateur :
  `rubis-omega.sav` (Pyrane, 4 rubans) ; les autres vraies sauvegardes n'en ont aucun.

## Rubans : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`/rubans`, `Pages/RibbonList.razor` et `Pages/RibbonPage.razor`, table `RibbonTrackers` (`Data/RibbonTracker.cs`,
migration `RibbonTrackers`), `Services/RibbonService.cs`, rubans comptés dans `Services/Ribbons.cs`. Détails :
`docs/claude/rubans.md`.

- **Suivi** d'un Pokémon de la collection (stockage interne ou sauvegarde stockée ; pas les œufs, pas un Pokémon sans
  empreinte), **retrouvé par son empreinte** (`BankPokemon.Fingerprint`) : les lignes d'une sauvegarde stockée sont
  recréées à chaque mise à jour. Un suivi par Pokémon et par compte (index unique compte + empreinte). L'identifiant
  envoyé par le navigateur est revérifié (Pokémon du compte).
- **Ajout** : choix dans toute la collection avec `Shared/CollectionPicker.razor` (comme le dépôt GTS : recherche, origine,
  tri, colonnes, pastilles de « Ma collection », rien dans l'adresse) ; œufs, Pokémon sans empreinte et déjà suivis grisés
  avec leur raison (`RibbonService.UnavailableAsync`, mêmes messages que `AddAsync`, qui revérifie). Double clic : la
  fiche du Pokémon, comme dans « Ma collection ».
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
