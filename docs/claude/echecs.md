# Échecs Pokémon (Mini-jeux)

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Page `Components/Pages/Chess.razor` (`/mini-jeux/echecs`), règles
`Services/Chess/ChessGame.cs`, types `ChessTypes.cs`, équipes `ChessTeams.cs`, parties en direct `ChessHub.cs`, résultats
`ChessRecorder.cs` (+ `ChessService`, statistiques), plateau `wwwroot/js/echecs.js` (Phaser). Tests : `ChessGameTests`
(règles), `ChessHubTests` (hub, enregistrement, pièces prises), statistiques dans l'onglet Mini-jeux
(`docs/claude/statistiques.md`), `ChessBalanceTests` (équilibrage, onglet « Échecs » de l'administration),
`ChessPageTests` (page, deux joueurs, fenêtres « Pièces » et « Table de type des
pièces », bouton « Types », place d'« Abandonner », cases « Désactiver les animations » et « Contraste élevé », marques de la pièce choisie, même équipe),
`ChessDraftTests` (brouillons d'équipes et catalogue `ChessDex`, onglet « Brouillons d'échecs » de l'administration).

## Choix de l'utilisateur (2026-11-22)
- Demande d'origine : un seul type par Pokémon ; super efficace = la pièce rejoue ; neutre = elle mange ; pas très
  efficace ou sans effet = elle ne mange pas ; les pièces des échecs ; le Pokémon **marche** jusqu'à sa case, attaque s'il
  mange, l'autre joue sa blessure ; invitation acceptée comme les échanges et les combats ; chaque joueur choisit une
  équipe (d'abord **pas la même** ; depuis, à l'aveugle et la même permise : voir « Choix à l'aveugle ») et peut
  **revenir sur son choix** tant que l'autre n'a pas choisi la sienne (`ChessHub.ClearTeam`, bouton « Changer
  d'équipe », demandé le 2026-11-22) ; l'invité joue les noirs ; équipes par défaut seulement (Psy, Feu,
  Électrik : `ChessTeams.All`, types choisis par lui ; quatre autres ajoutées ensuite, voir plus bas, Motisma Lavage = forme 2, Raichu d'Alola = forme 1). Espèces
  vérifiées d'après les noms français de PKHeX (`GameInfo.GetStrings("fr").specieslist`) : Kaorine = 344, Rhinolove =
  528, Boumata = 776 (la première version avait pris Tiboudet, Chovsourir et Draïeul).
- Réponses à mes questions :
  - tour bonus : **le même Pokémon**, il peut passer ; d'abord **en chaîne** (chaque prise super efficace redonnait
    un tour), puis, à sa demande (2026-11-22), **un seul** : une prise super efficace pendant le tour bonus ne fait pas
    rejouer encore (« … C'est super efficace, mais Démolosse a déjà rejoué. »), et ses cases n'ont pas les coins dorés ;
  - un tour bonus **peut manger le roi = victoire** ; hors de là, **échec et mat gardé** (on ne laisse pas son roi
    mangeable ; mat = victoire, pat = nulle) ;
  - **en direct**, comme les combats (en mémoire, perdu au redémarrage) ; **l'hôte choisit le temps par coup** en créant
    la partie (30 s, 1, 2, 5, 10 min ; 2 min par défaut, proposition de ma part) ;
  - **pion au bout** : il ne remplace qu'un Pokémon **K.O.** ; les deux échangent leurs places **en marchant** ; les K.O.
    sont **visibles sur le côté** ; sans K.O., il attend et l'échange se fait plus tard, à la place d'un coup ;
  - roque et prise en passant gardés (avec la règle des types) ;
  - bouton d'aide : fenêtre **« Pièces »** avec les deux équipes côte à côte (puis, le même jour, une fenêtre « Aide » à
    part : voir plus bas) ;
  - plateau **pixélisé comme les sprites**, **dessiné par le code** (pas de tuiles d'un pack).
- Proposés par moi, sans objection : un Pokémon revenu pendant un tour bonus prend ce tour bonus ; un pion K.O. ne revient
  pas ; deux rois seuls = nulle ; pas de nulle par répétition ni par 50 coups ; une partie à la fois par joueur ; résultats
  en base et bloc « Échecs » des statistiques ; mes Pokémon tournés vers l'adversaire (on voit leur dos, comme les siens
  en combat) ; pas de musique.

## Choix à l'aveugle, même équipe, noms des équipes (demandés le 2026-11-22)
- **Noms** : d'après le roi (`ChessTeam.Name` calculé : « Équipe Nidoking ») ; `ShortName` = le roi (« Équipe favorite »
  des statistiques). Les identifiants (`psy`, `feu`…) ne changent pas (`ChessRecords.WhiteTeam`) : les parties déjà
  enregistrées prennent le nouveau nom. Choix de l'utilisateur : le type du thème n'est plus rappelé nulle part.
- **À l'aveugle** : la page ne lit plus l'équipe de l'autre pendant le choix (`TakenBy` supprimé) mais
  `ChessSession.TeamChoice` (`ChessTeamChoice` : la sienne, `OtherChose` sans dire laquelle, `Same`, `IKeep`,
  `OtherKeeps`, `OtherChanging`). Choix de l'utilisateur : « X a choisi son équipe » affiché.
- **La même** : `ChooseTeam` ne la refuse plus ; deux équipes différentes, la partie commence (`Start`) ; la même, la
  partie attend. Chacun « Garder l'équipe … » (`KeepTeam`) ou « Changer d'équipe » (`ClearTeam`).
- **Décisions secrètes** (demandé le 2026-11-25 : avant, l'autre lisait « X la garde » et pouvait prendre une équipe
  contre elle ; choix de l'utilisateur, plutôt que de supprimer l'étape) : `HostDecision` / `GuestDecision`
  (`ChessSameDecision`), on ne voit que la sienne (« Tu la gardes. En attente de la décision de X… »), une seule fois
  (« Tu as déjà décidé »). Les deux décidées (`Reveal`) : deux « garder », `Start` ; sinon l'équipe de celui qui change
  est vidée, celui qui garde est noté (`HostKept` / `GuestKept`) : le premier lit « X a gardé l'équipe … ; si tu la
  reprends, la partie commence avec la même équipe » (`ChessTeamChoice.OtherKept`, il la connaissait de toute façon),
  le second « X a choisi de changer d'équipe : tu peux garder la tienne, ou en changer aussi » (`OtherChanging`) ;
  reprendre l'équipe gardée lance la partie sans redemander (`ChooseTeam`, `otherKept`). `ClearTeam` devient une méthode
  d'instance (`Decide` → `Start` lit l'horloge) ; il appelle `Decide` hors du verrou (`Notify` jamais sous le verrou).
- **Partie à même équipe** (choix de l'utilisateur) : les noirs en **chromatique** (`ChessGame.SameTeams`,
  `ChessUnit.Shiny`, posé par `NewUnit` ; `ChessUnit.SpriteUrl` / `DonjonFolder` ; `ChessMon.SpriteUrlOf` /
  `DonjonFolderOf`) sur le plateau, chez les K.O., dans « Pièces » (`ChessTeamList Shiny`) et la table de type
  (`HelpImages`). Seulement dans ces parties : les autres ne changent pas. Tous les Pokémon des équipes ont un dossier
  Donjon chromatique (`…/0000/0001/` ou `…/<forme>/0001/`) **sauf Roserade** (407) : `DonjonFolder` retombe sur
  l'ordinaire ; son image fixe chromatique existe. Piège signalé aux joueurs : des Pokémon du même type ne se mangent
  souvent pas (pions face à face, les deux rois).

## Pièce choisie : cadres, croix, aperçu (demandés le 2026-11-22)
- `ChessOptions.Matchups` (`ChessGame.Matchups`) : toutes les pièces adverses du plateau, même hors de portée, d'efficacité
  ≠ 1. Choix de l'utilisateur : **vert** = super efficace (> 1), **rouge** = elle ne peut pas la manger (< 1), neutres sans
  cadre ; vert même pendant le tour bonus (c'est le type qui compte, pas le tour bonus). Cadre de 2 px (`frame` dans
  `drawMarks`), sous les coins des prises.
- **Croix rouge** : sur les pièces de `Blocked` (atteintes mais pas mangeables), à la place de la petite croix grise ; dès
  la sélection ; **en contraste élevé seulement** depuis le 2026-11-23 (demande de l'utilisateur : par défaut, la pièce
  est déjà bleue avec son bouclier ; la légende n'en parle pas non plus, `MatchupLegend`) ; dessinée dans un second `Graphics` (`crosses`, profondeur 50) **par-dessus** les sprites (profondeur 10 +
  y), bord sombre de 4 px et cœur rouge de 2 px en diagonale.
- **Aperçu pendant le tour adverse** (choix de l'utilisateur) : `CanPreview` (page) ; `ChessSession.Options` rend les
  options d'une pièce du joueur même hors de son tour : cadres (`Matchups`) et croix (`Blocked`, qui ne dépend pas du
  tour), mais **ni cases ni échange de pion** (le 2026-11-23, l'utilisateur ne voulait pas de points là où on ne peut
  pas jouer ; la première version montrait les cases qu'elle atteindrait, `PreviewFrom`, supprimée). Le texte ne dit
  donc pas « ne peut pas bouger » en aperçu (`Select`). Rien ne s'y joue : `Preview` sélectionne, explique
  une prise impossible, ou efface ; `Play` revérifie le tour. `PlayAsync` efface la sélection quand l'autre joue ; la fin
  de la partie aussi (`OnSessionChanged`). Texte : « Aperçu (au tour de X) : … », puis la légende des marques présentes
  (`MatchupLegend`).
- **Pièce adverse choisie** (demandé le 2026-11-25, « voir lesquelles de ses pièces sont en danger ») : `SelectOpponent`
  (page) et `ChessSession.Threats` (`game.Matchups` de cette pièce : mes pièces ; rien si ce n'est pas une pièce de
  l'autre). Choix de l'utilisateur (mes recommandations) : **les mêmes marques** que pour une de mes pièces, vues depuis
  elle (rouge, bouclier cassé : en danger ; bleu : elle ne peut pas les manger), légende « (tes pièces en danger) »
  (`WatchingOther`) ; **le type seulement**, ni cases ni portée ; à mon tour comme pendant le sien (préfixe « Aperçu
  (au tour de X) ») ; **pas pendant mon tour bonus** (la pièce qui rejoue reste choisie, la pièce adverse est seulement
  décrite). `echecs.js` n'a pas changé : ses marques ne dépendent que des cases. Une pièce de l'autre choisie n'a ni
  `Targets` ni `Blocked` : `TryTarget` la laisse passer.
- Boutons « Pièces » et « Table de type des pièces » (ancien « Aide ») en `btn-primary` : la couleur principale du thème
  (bleu, orange avec Ardoise), choix de l'utilisateur ; « Abandonner » reste en contour.

## Bouton « Types » et place d'« Abandonner » (demandés le 2026-11-25)
- Demande : un bouton pour voir les types des pièces, pas dans les préférences ; d'abord un pour les siennes et un pour
  celles de l'adversaire, puis (en répondant à mes questions) **un seul bouton pour toutes les pièces**. Choix de
  l'utilisateur (mes recommandations) : **étiquette pixel art** dans le canvas, **plateau seul** (pas les K.O.).
- Bouton bascule `.chess-types-button` après la table de type : `btn-outline-primary` éteint, `btn-primary` allumé,
  `aria-pressed`. Champ `showTypes` de la page : passé à `create` (`types`, donc gardé pour « Recommencer » sur la même
  page) puis `setTypes` ; **jamais enregistré** (ni compte ni invité). `units[].type` = `PokeTypes.Key`.
- `echecs.js` : `TYPE_PLATES` (couleurs de `.chess-type` dans `app.css`, trois lettres sans accent : NOR, FEU, EAU, ELE,
  PLA, GLA, COM, POI, SOL, VOL, PSY, INS, ROC, SPE, DRA, TEN, ACI, FEE ; lettres I L M N O P R S T U V Y ajoutées à
  `GLYPHS`) ; texture 15 × 9 par type (`plateTexture` : bord à moitié plus sombre, coins coupés, lettres blanches,
  ombre d'un pixel). Une image par pièce (`a.plate`), placée par `placePlate` à chaque `tick` d'après les pieds : en bas
  à gauche de la case, à 2 px des bords (sous les cadres des marques, à l'écart du bouclier en bas à droite) ; elle suit
  la marche. Profondeur 45 : au-dessus de tous les sprites (la tête d'un grand Pokémon de la rangée du dessous la
  couvrirait), sous boucliers et croix (50). Cachée pour un K.O. (`sleep`) et dès que le Pokémon sort des huit colonnes
  (en route vers les K.O.).
- « Abandonner » : `.chess-forfeit-zone`, **dernier élément de `.chess-side`** pendant la partie (après le tour, le
  dernier coup, les messages et l'échange du pion), trait au-dessus et 2,5rem d'espace (1,5rem sous 1100 px) : un clic
  par erreur à côté de « Pièces » stressait les joueurs. La confirmation reste.
- Vérifié dans le navigateur le 2026-11-25 (étiquettes des deux camps, qui suivent un coup, aucune sur le Caninos K.O.,
  bouton éteint : plus rien). Tests : `TypesButton_ShowsTheTypesOfAllPieces_ForThePageOnly`,
  `ForfeitButton_AloneAtTheBottomOfTheColumn`.

## Pièces faibles ou qui résistent : teintes, boucliers, animations (demandés le 2026-11-23)
- Mode par défaut depuis le 2026-11-23 ; les cadres vert et rouge (ci-dessus) sont devenus le mode **« Contraste
  élevé »** : case `#chess-contrast` sous « Désactiver les animations », gardée dans le compte
  (`SortPreferences.ChessContrast`, `"echecsContraste":true`, voir `docs/claude/comptes.md`) ; invité sans compte : pour
  la partie. Passée à `create` (`contrast`) puis changée par `setContrast` (redessine les marques). La légende
  (`MatchupLegend`) suit le mode ; changer de mode remplace seulement la légende dans le texte (`ContrastChanged` : une
  nouvelle sélection aurait annulé un échange de pion en cours).
- Choix de l'utilisateur (captures fournies, couleurs relevées dessus) : pièce **qui résiste** (`marks.resist`, elle ne
  peut pas la manger) = **teinte bleue**, petit bouclier bleu ; pièce **faible** (`marks.weak`, super efficace) =
  **teinte rouge**, bouclier gris **cassé**, et pas de croix rouge. Contraste élevé : cadres et croix (ni teinte, ni
  bouclier). Test : `ChessPageTests.RedCross_OnlyInHighContrast` (position posée par réflexion).
- **Ni animation ni demi-tour** (2026-11-23) : la première version faisait jouer l'attaque (qui résiste) ou la blessure
  (faible) en boucle, le Pokémon tourné vers la pièce choisie ; trop rapide pour l'utilisateur, puis une fois toutes les
  3 s, puis retirée à sa demande, et le demi-tour aussi. Le Pokémon reste dans son état de repos, face à l'adversaire.
- Teinte : copie de chaque planche recolorée une fois (`tinted`, texture `<clé>~weak` / `~resist`) d'après la
  luminosité de chaque pixel, en trois paliers (`FILTERS`) : pas de `setTint` de Phaser (une multiplication noircit un
  Pokémon de la couleur opposée, un Pokémon Feu sous du bleu). Boucliers : 9 × 10 pixels (`SHIELDS`, dessinés comme les
  lettres), en bas à droite de la case, dans le `Graphics` des croix (par-dessus les sprites).
- `tick` : `matchupKinds` (vide en contraste élevé et pendant un coup) donne la teinte de chaque pièce (`a.filter`),
  rien d'autre. `current` est déclarée avant `new Phaser.Game` : `tick` la lit.

## Équipes Poison, Eau, Plante, Sol (ajoutées le 2026-11-22)
- Composition et types donnés par l'utilisateur (`ChessTeams.All`) ; noms corrigés d'après PKHeX : **Roserade** (sans
  accent), **Libégon** (avec). Noms vérifiés en cherchant la chaîne UTF-8 dans `PKHeX.Core.dll` (Windows PowerShell 5.1
  ne charge pas une DLL .NET 10).
- **Deux espèces de pion d'un même type** (Nidoran♂ et Nidoran♀, Poison) : une ligne, deux images (choix de
  l'utilisateur ; `ChessLine.Names` « Nidoran♂ / Nidoran♀ », `NamesInSentence` « … ou … » dans les phrases de l'aide).
  `.chess-team-list` est une grille dont les lignes sont des sous-grilles : la colonne des images prend 8rem pour cette
  équipe, les noms restent alignés. Les tableaux de l'aide passent alors à ≈ 800 px CSS de large.
- `FromPosition` place un pion selon la colonne de sa case ; un pion K.O. donné par `ko` est le premier.

## Deux types de pion par équipe (demandé le 2026-11-24)
- Pions ajoutés par l'utilisateur, un sur deux : Lippouti (Glace, Psy), Hélionceau (Normal, Feu), Emolga (Vol,
  Électrique), Nosferapti (Poison), Tentacool (Poison, Eau), Nénupiot (Eau, Plante ; remplacé le même jour par Granivol, Vol), Chamallot (Feu, Sol ;
  écrit « Chamalot » jusqu'au 2026-11-24, trouvé par `ChessDraftTests.Dex_KnowsEveryGameTeamMember`). Il avait écrit
  Nosferapti « Glace » : corrigé en **Vol** (Poison / Vol ; chaque pièce garde un de ses vrais types), accord de
  l'utilisateur. « hélionceau » → Hélionceau.
- Le même jour, remplacés à sa demande : Hélionceau par **Caninos d'Hisui** (58, forme 1, gardé **Roche** : Feu est
  déjà le type de Salamèche) et Nosferapti par **Farfuret d'Hisui** (215, forme 1, gardé **Combat** : Poison est déjà
  celui des Nidoran). Types choisis par moi selon cette règle, puis confirmés par l'utilisateur. Toujours le même jour,
  Farfuret d'Hisui remplacé par **Toxizap** (848), **Électrik** (choix de l'utilisateur ; Poison est celui des Nidoran).
- Le même jour, équipe Torterra : la tour Blindépique (Combat) remplacée par Noadkoko (Psy, forme de Kanto).
- Placement (choix de l'utilisateur) : le pion d'origine en a, c, e, g, le nouveau en b, d, f, h. Équipe Nidoking : les
  deux Nidoran gardés, à tour de rôle dans le type Poison (Nidoran♂ en a et e, Nidoran♀ en c et g), Toxizap en b, d, f,
  h. `ChessTeam.PawnAt` : type `file % 2`, puis espèce `file / 2 % n` dans ce type (pour les deux camps).
- **`ChessLine`** (une pièce d'un type, avec ses Pokémon) remplace « une ligne par pièce » : `LinesOf(pièce)` groupe par
  type, `Lines(ordre)` pour les listes. Choix de l'utilisateur : **deux lignes « Pion »** partout (liste des équipes et
  fenêtre « Pièces », « 4 sur le plateau » chacune ; table de type d'une partie : 7 × 7 ; administration : 7 lignes
  contre 49 colonnes). `Of(pièce)` rend toujours le premier Pokémon : seulement pour les pièces à un Pokémon (roi…).
- Équilibrage : `ChessBalance.Count(équipe, ligne)` compte les colonnes que `PawnAt` donne à la ligne (4) ; `Mark`
  prend deux `ChessLine`.
- La partie elle-même n'a rien changé : chaque `ChessUnit` garde son `ChessMon` (type par pièce sur le plateau). Les
  parties enregistrées (`ChessRecord`) ne gardent que le résultat : rien à migrer.
- Tests réécrits (ils supposaient Tarsal sur tout le rang 2) : `ChessGameTests` (positions sur les colonnes a, c, e, g
  pour Tarsal), `ChessPageTests.BlockedCapture_…` (1. e4 Cf6 2. g3 Cxe4 Cxg3, puis 4. c3 Ce4 5. h3 Cxc3 et d1),
  `SelectedPiece_…` (Gallame Combat ×2 contre les Caninos d'Hisui Roche), `ChessHubTests.Options_Preview…` (Salamèche ×2
  contre les Lippouti).

## Partie à code (demandée le 2026-11-22 sous le nom « partie publique »)
- « Créer une partie » dans « Nouvelle partie » (même sans ami ; le temps par coup est en premier dans la rangée, puis
  « Partie privée / Partie publique », voir plus bas). `ChessHub.CreateWithCode` : code de 8 caractères (`CodeAlphabet`,
  sans 0, O, 1, I, L), unique parmi les parties, `Guest` vide (`ChessParty("", "")` ; `Involves("")` toujours faux)
  jusqu'à `JoinWithCode` ou `JoinPublic`, qui le remplacent (`Seat`, verrou du hub puis de la session). `HasCode` (ancien
  `IsPublic`) : partie à code, privée ou publique. Vaut `RequestLifetime` (expiration par `Tick`, message « le code a
  expiré ») ; une fois.
- Choix de l'utilisateur : **lien à partager** (`?code=`, `[SupplyParameterFromQuery]`, code déjà rempli ; « Copier le
  code » / « Copier le lien » par `navigator.clipboard.writeText`, message de repli si la copie est refusée) et **lien
  sur la connexion** (sans compte ; d'abord aussi un bouton sur l'accueil, retiré le 2026-11-23 à sa demande) ; l'invité **tape un pseudo** (`ChessHub.GuestPseudo` : 2 à 20 caractères,
  lettres, chiffres, espaces, tirets, apostrophes, points ; « Léo (invité) ») ; parties **comptées pour l'hôte**
  (`ChessRecords.BlackId` = identifiant d'invité, pas de clé étrangère) ; un joueur **connecté** peut aussi saisir un
  code (sous son pseudo, comptée pour lui).
- Page sans `[Authorize]` : sans compte, `userId` = `ChessHub.NewGuestId()` (« invite-… », tiré par le serveur, perdu au
  rechargement = page quittée = défaite) ; seulement le bloc « Rejoindre une partie » (`JoinBlock`) et un lien de
  connexion qui revient avec le code. Connecté : ce bloc en premier s'il vient d'un lien, sinon sous « Nouvelle partie ».
- Bouton et non `<form>` : un formulaire envoyé avant l'interactivité partirait en POST au serveur sans `FormName`.
- **Essais limités par IP** : `AccountLimiter.TryChessCode` (10 par minute). Un composant interactif n'a pas de
  `HttpContext` : App.razor passe `RemoteIpAddress` à `Routes` (`ClientIp`), qui le cascade (`Name = "ClientIp"`) ; les
  paramètres d'un composant racine interactif sont protégés dans la page (non modifiables par le navigateur).
- Tests : `ChessHubTests` (code, saisie libre, une fois, expiration, joueur occupé, pseudos d'invités, résultat compté),
  `ChessPageTests` (invité sans compte de bout en bout, lien pour un joueur connecté, limite d'essais : `RenderAnonymous`),
  `SiteTests` (page ouverte sans compte, code du lien rempli, lien de la connexion, plus de bouton sur l'accueil).
- Piège de test : la page de l'hôte a un `NavigationLock` (quitter annule la partie) ; un `NavigateTo` vers le lien avec
  sa page ouverte est refusé (`confirm` faux dans bUnit). Créer alors la partie par le hub.

## Partie privée ou publique (demandée le 2026-12-05 ; mêmes choix au cache-cache, `cache-cache.md`)
- Demande : à la création, partie **privée** (visible de l'hôte seul tant qu'il n'invite personne) ou **publique**
  (rejointe par n'importe qui) ; une liste des parties publiques dans chaque mini-jeu ; les invitations ne changent pas.
- Choix de l'utilisateur : liste déroulante « Partie privée / Partie publique » à côté de « Créer une partie »
  (**privée par défaut**) ; l'ancienne « partie publique » est devenue la partie privée (code seulement) ; **le code
  reste** pour les deux (donner le code = inviter ; invités sans compte compris) ; « Inviter » un ami inchangé (jamais
  publique) ; la liste n'est montrée **qu'aux joueurs connectés** (un visiteur garde le code).
- Joueurs bloqués (`PlayerBlocks`, voir `multijoueurs.md`) : partie absente de la liste, refusée par code, invitation et
  « Recommencer » compris, avec le message d'une partie qui n'existe pas.
- `ChessSession.IsPublic` (paramètre `isPublic`, toujours faux sans code). `ChessHub.PublicGames(userId)` : `Requested`,
  publiques, pas celles de ce joueur, les plus anciennes d'abord. `JoinPublic(Guid, ChessParty)` revérifie tout (compte :
  `MiniGamePlay.AccountOrNull`, partie toujours en attente et publique, pas la sienne, joueur libre) ; pas de limite
  d'essais (rien à deviner). Le joueur venu de la liste joue les noirs, comme avec le code.
- Événement `PublicGamesChanged` (sans argument : la page relit `PublicGames`) : création publique, partie publique
  rejointe (code ou liste, `Joined`), annulée avant d'être rejointe (`Leave`, `!Accepted`), expirée (`Tick`). La page s'y
  abonne avec un compte seulement, se désabonne dans `DisposeAsync`.
- Page : bloc « Parties publiques » **en dernier**, après « Rejoindre une partie » (demandé le 2026-12-06 ; d'abord
  entre « Invitations reçues » et « Nouvelle partie »), toujours affiché (phrase vide
  « Aucune partie publique pour l'instant… ») ; une ligne par partie : pseudo de l'hôte, temps par coup, heure
  d'expiration, bouton « Rejoindre ». En attente, l'hôte voit « Partie privée » ou « Partie publique » en titre (et pour
  la publique : « Ta partie est dans la liste des parties publiques… Tu peux aussi donner ce code. »).
- Tests : `ChessHubTests` (`PublicGame_IsListed_ThenJoinedOnceFromTheList`, `PublicGame_StillJoinsByItsCode_EvenWithoutAccount`,
  `PublicGame_LeavesTheList_WhenCancelledOrExpired`, privée absente de la liste), `ChessPageTests`
  (`PublicGame_ListedLive_AndJoinedFromTheList`, `PublicGame_CancelledByItsHost_LeavesTheListLive`, pas de liste sans compte).

## Règles (`ChessGame`)
- Cases 0 à 63 = 8 × rangée + colonne, a1 = 0. Une pièce = `ChessUnit` (numéro fixe toute la partie : echecs.js anime
  par numéro), son `ChessMon` (espèce, forme, type, pièce).
- « Atteint » (`Reaches`) = la marche de la pièce, chemin libre ; « attaque » (`Attacked`) = atteint **et** peut manger
  le type de la victime. L'échec, les cases menacées du roque, le mat se calculent avec le **type du roi** : une case
  n'est pas « menacée » en soi. Ainsi Kaorine (Sol) n'empêche pas le roque de Dracaufeu (Vol).
- Coups permis : candidats (marche + types), puis `Legal` (son roi pas mangeable après le coup, `Simulate`), sauf un coup
  qui mange le roi (toujours permis : la partie est gagnée).
- **Prise super efficace qui met son roi en échec** (bug signalé par l'utilisateur le 2026-11-22 : le roi Gallame ne
  pouvait pas manger Démolosse sur une case tenue par une tour, alors qu'il rejouait aussitôt) : hors tour bonus, `Legal`
  la permet si le tour bonus a au moins un coup permis (roi à l'abri, ou roi adverse mangé). `BonusCanSave` pose le
  plateau d'après le coup dans `board` (avec `BonusSquare`, sans prise en passant) le temps d'appeler `MovesFrom`, puis
  le remet : la partie est toujours lue sous le verrou de la session. Pendant ce tour bonus, **pas de passe**
  (`CanPass`, aussi dans `ChessSnapshot` : la page cache « Passer » et dit « ton roi est en échec, choisis une case qui
  le met à l'abri ») ; le récit ajoute « Il doit mettre son roi à l'abri. ». Vaut pour toute pièce (une prise qui
  découvre son roi et peut le recouvrir en rejouant), pas seulement le roi. Une prise neutre reste interdite. Le mat en
  tient compte (une telle prise peut être la seule parade).
- Pion au bout : à l'arrivée, un coup **par Pokémon K.O. revivable** (`Revive`) ; sans K.O., le coup simple (il attend).
  Plus tard : `ChessMove(case, case, id)` (`IsSwap`). Le pion part chez les K.O. de son camp.
- Tour bonus : `BonusSquare` (case de la pièce qui rejoue, ou du Pokémon revenu à sa place) ; abandonné tout de suite si
  elle ne peut plus bouger. `LegalMoves` y ajoute `ChessMove.Pass`. Un coup joué avec `BonusSquare` posé
  (`onBonusTurn` dans `Play`) n'en redonne jamais un autre. La page ne dore pas les prises super efficaces pendant le
  tour bonus (`Highlight` : `super` faux).
- Fin du coup (`Record`) : au tour de l'autre (sauf bonus), puis rois seuls, mat ou pat. Le récit (`ChessStep.Text`) est
  écrit ici (« Démolosse mange Tarsal en f2. C'est super efficace ! Démolosse rejoue. »).
- Position de test : `ChessGame.FromPosition` (pièces, K.O. ; roques seulement si roi et tour sur leurs cases).

## En direct (`ChessHub`)
- `Leave` prend les deux verrous (hub puis `Gate`) et relit l'étape dessous : `ChooseTeam` et `Decide` ne tiennent que
  `Gate` jusqu'à `Start`, une annulation glissée entre les deux laissait une partie commencée hors de `sessions` (ni
  délai par coup, ni sortie sans défaite). Test : `ChessHubTests.Leave_WhileTheTeamsAreBeingChosen_WaitsForTheChoice`.
- Calqué sur `BattleHub` : verrou du hub puis celui de la session (`Gate`), jamais l'inverse ; pages abonnées à
  `ChessSession.Changed`, lecture par `Snapshot`, `Steps`, `Options`, `At`, `Units` (copies sous verrou).
- Délai : `Deadline` = maintenant + durée des animations du coup (`ChessTiming.Playback` : 350 ms par case, 1,6 s pour
  l'attaque et la blessure, la marche du K.O. jusqu'à sa place, 1 s de marge) + temps par coup. echecs.js reçoit les
  mêmes durées (`timing`).

## Recommencer (demandé le 2026-11-22 ; règles communes : `docs/claude/multijoueurs.md`)
- **Couleurs inversées** : `Rematch` crée `ChessSession(ancien Guest, ancien Host)` ; l'hôte reste **les blancs**
  (`ColorOf`, `Player`, `ChessRecord.WhiteId` inchangés), mais celui qui invite peut être l'adversaire
  (`InvitedByGuest`, `Inviter` / `Invitee`). Tout ce qui parle de la demande (`Active`, `Busy`, `Incoming`, `Accept`,
  refus dans `Leave`, expiration de `Tick`, `RequestsChanged`) passe par `Inviter` / `Invitee`, jamais par `Host` /
  `Guest`. Un invité sans compte peut donc jouer les blancs (sans clé étrangère : rien à changer aux statistiques).
- Partie publique : la revanche est une invitation directe (pas de code) ; une partie publique que personne n'a
  rejointe n'est pas `Accepted`.
- Invité sans compte : il n'a pas de liste d'invitations ; quand il quitte l'écran de fin (« Nouvelle partie », page
  fermée : `DeclineGuestOffers`), les propositions qui lui sont adressées sont refusées (« Léo (invité) a quitté la page. »).
- **Piège trouvé dans le navigateur** : une partie finie pendant le chargement de son plateau (abandon tout de suite),
  puis « Recommencer » : `create` (echecs.js) revenait après coup et `StartBoard` gardait ce plateau de l'ancienne partie
  (rattaché à un élément disparu) et son `Snapshot` (« À toi de jouer » chez les noirs) ; plus de plateau pour la
  nouvelle. `StartBoard` compare la session avant et après chaque `await` : l'ancien plateau est fermé (`dispose`) et
  `OnAfterRenderAsync` redemande un rendu. bUnit ne sait pas retarder un appel qui rend un `IJSObjectReference` : pas de
  test automatique, vérifié dans le navigateur (abandon 0,3 s après le choix des équipes).

## Marche des K.O. (demandée le 2026-11-22)
- Avant : le Pokémon mangé s'effaçait et réapparaissait endormi chez les K.O. Maintenant il **marche** jusqu'à sa place
  (`koRoute`, `toKo` dans echecs.js), puis s'endort. Choix de l'utilisateur : **entre les cases** (demi-case vers la
  ligne entre deux rangées, du côté de sa place ; cette ligne jusqu'à l'espace de 8 px entre le plateau et le panneau ;
  cet espace jusqu'à la ligne voisine de sa place ; sa place : il ne passe sur aucun Pokémon), le mangeur **avance en
  même temps** (une demi-case de marche après le départ du K.O.), **vitesse d'une pièce** (350 ms par case).
- Proposés par moi : le roi mangé s'efface toujours (pas de place chez les K.O., la partie est finie) ; le pion au bout
  et le Pokémon qui revient prennent le même chemin (le revenu à l'envers, depuis sa place dans la position d'avant).
- **Temps du coup** : `ChessTiming.KoRoutePixels` refait le calcul de `koRoute` (mêmes constantes de géométrie : à
  changer des deux côtés). Les K.O. blancs sont à droite pour les blancs, à gauche pour les noirs, et le plateau est
  retourné : la longueur horizontale est la même vue des deux côtés, pas la verticale ; `KoWalkSquares` prend la plus
  longue. Pour le Pokémon qui revient, sa place d'avant le coup n'est pas dans `ChessStep` : la plus longue des places
  possibles. `ChessStep.Squares` ne compte plus l'échange (avant : 4 cases forfaitaires). Test :
  `ChessGameTests.Playback_CountsTheWalkToTheKnockedOut` (306 px pour d4 → première place, 498 px pour b8 vu des noirs).
- Jusqu'à ~17 cases de marche (≈ 6 s) dans le pire cas : `MAX_PLAY` passé de 10 à 15 s.
- Essai dans le navigateur : copier le canvas dans un `requestAnimationFrame` (après le rendu de Phaser ; avec un
  `setTimeout`, la copie du WebGL est vide) ; panneau du navigateur **affiché** (`show_pane` « preview ») : masqué, ~1
  image/s et la marche ne tient pas dans `MAX_PLAY`.
- Quitter la page (ou la recharger) pendant la partie = défaite (`Dispose` → `Leave`), comme les combats.

## Fenêtre « Table de type des pièces » (demandée le 2026-11-22, d'abord « Aide »)
- Bouton « Table de type des pièces » à côté de « Pièces » ; fenêtre du même genre (fond grisé). Choix de l'utilisateur : **deux tableaux
  croisés** (« Tes Pokémon contre les siens », « Ceux de <pseudo> contre les tiens » : les menaces), marques **×2** (mange
  et rejoue), **✓** (mange), **✗** (ne mange pas, sans distinguer « pas très efficace » de « sans effet ») ; en têtes
  l'image à 4rem, le nom, le type, la pièce. Une ligne (colonne) par pièce et par type (`ChessLine`) : sept, deux pour
  les pions.
- Marques par `ChessBalance.Mark` (`ChessGame.CanEat` puis `PokeTypes.Effectiveness`) : la même règle que les parties.
- Taille : un tableau ≈ 744 × 570 px CSS ; côte à côte (≈ 1550 × 760 px pour la fenêtre) sur l'écran de l'utilisateur
  (2293 px CSS de large), l'un sous l'autre sinon (la fenêtre défile) ; trop étroit pour un tableau (téléphone) : il
  défile de côté (`.chess-help-scroll`). Dans les lignes, nom et type sur une ligne (`.chess-help-title`), sinon un
  tableau ne tenait pas en hauteur.

## Équilibrage : onglet « Échecs » de l'administration (demandé le 2026-11-24)
- D'abord une page HTML générée par un script Python (lecture des `.cs`) et publiée en artéfact ; puis, à la demande de
  l'utilisateur, dans le site : `/administration?onglet=echecs` (onglets « Général » / « Échecs » de `Admin.razor`,
  comme `Friends.razor` : `[SupplyParameterFromQuery] onglet`, `NavigateTo(…, replace: true)`).
- Choix de l'utilisateur : onglets (pas une sous-page) ; **tout** le contenu de la page générée (trois synthèses puis les
  14 grandes tables, pas une équipe choisie dans une liste) ; parts **pondérées par le nombre de pièces** (16 × 16, 4
  pions de chaque type).
- Calculs `ChessBalance` (statique, rien en base : suit `ChessTeams.All` tout seul). `ChessBalance.Mark` remplace
  l'ancien `HelpMark` de `Chess.razor` : une seule règle pour la fenêtre des parties et l'administration. Tests
  `ChessBalanceTests` sur des équipes fabriquées (les vraies changeront avec l'équilibrage) ; page :
  `AccountPagesTests.Admin_ChessTab_*`.
- Moyenne de la synthèse : contre **toutes** les équipes, elle comprise (deux joueurs peuvent prendre la même équipe) ;
  la case « Ne pas compter l'équipe contre elle-même dans la moyenne » (`withoutSelf`, non retenue d'une visite à
  l'autre) la calcule sur les six autres et grise la case du miroir (`.chess-balance-excluded`). Demandé le 2026-11-24.
- `ChessMarkCell.Cell(…)` est un **fragment statique**, pas un composant : ~4 800 cases (14 × 7 × 49), un composant
  chacune resterait en mémoire dans le circuit Blazor Server. Les tables ne sont rendues qu'à l'ouverture de l'onglet.
- Grandes tables : images à 2rem (moitié de 96 px chez l'utilisateur), colonne des pièces collée à gauche
  (`.chess-balance-sticky`, fond blanc du bloc en Ardoise). **Noms au survol seulement dans les en-têtes de colonne** :
  dans 3,6rem, « Nidoking » se coupait en « Nidoki / ng » ; écrits en entier, la table passait de ~2 200 à ~2 700 px CSS
  (≈ 1 940 disponibles chez l'utilisateur : elle défile de côté de toute façon).
- Liens vers les équipes : l'adresse entière (`administration?onglet=echecs#equipe-psy`) ; « #equipe-psy » seul partirait
  vers l'accueil (base « / »). Blazor appelle bien `scrollIntoView` ; dans le navigateur intégré masqué, le défilement
  doux (`scroll-behavior: smooth` du site) n'avance pas : vérifier en interceptant `Element.prototype.scrollIntoView`.

## Somme des types et sections repliables (demandé le 2026-11-25)
- Section « Types » après « Solde » (choix de l'utilisateur, mes recommandations) : les 18 types en lignes, triés du plus
  fréquent au moins fréquent (ceux à 0 restent, à la fin), colonnes Total puis Pion, Tour, Cavalier, Fou, Reine, Roi
  (ordre de l'enum `ChessPiece`, pas `ChessTeamList.Order`). Compte des **lignes** (`ChessBalance.LinesOfType`) : « les
  types de pion, pas les pions » (ses mots) ; deux espèces de pion du même type (Nidoran) comptent une fois. Survol : une
  équipe par ligne (« Dracaufeu : Salamèche (pion) »). Avec les brouillons : écart sans couleur (`Delta(…, null)`).
  Vérifié le 2026-11-25 : 15 équipes, 105 lignes, 30 types de pion (18 équipes le soir même).
- Repli : `Block` a `Collapsible` / `Collapsed` / `CollapsedChanged` (le titre devient un bouton, chevron en CSS : pas
  d'icônes Bootstrap dans le site) ; replié, ni contenu ni actions ne sont rendus. Toutes les sections de l'onglet, état
  **retenu** dans le navigateur (`localStorage`, clé `monsuta-potaru.administration.echecs.replie`, ancres séparées par
  des espaces). Le contenu de l'onglet attend la lecture (« Chargement… » le temps d'un aller-retour) : sinon les ~22 000
  cases des grandes tables seraient calculées puis retirées. Un lien du menu (`@onclick` en plus du `href`) déplie la
  section ; « Tout replier » / « Tout déplier ». Tests : `Admin_ChessTab_TypeSums`, `Admin_ChessTab_FoldedSections_*`.

## Équipes Acier, Dragon, Fée, Ténèbres et retouches (2026-11-24, d'après les brouillons de l'utilisateur)
- Lues dans sa base locale (`MonsutaPotaru/Data/app.db`, celle de Visual Studio, ouverte en lecture seule avec
  `sqlite3` de Python, `?mode=ro`) : brouillons 3 à 6 (nouvelles équipes) et 7, 9, 10 (modifications). Celle du serveur
  ne m'est pas accessible : pour un brouillon fait en ligne, « Copier pour Claude ».
- Nouvelles (identifiants proposés par moi, sans objection) : `acier` (roi Galeking Roche), `dragon` (Dracolosse Vol),
  `fee` (Diancie Fée ; pions Flabébé Rouge et Flabébé Jaune, deux formes d'une espèce, à tour de rôle), `tenebres`
  (Scalpereur Ténèbres). Ajoutées à la fin de `ChessTeams.All`.
- Retouches : équipe Nidoking (pion Toxizap → Nosferapti Vol ; Malamandre retiré, Ectoplasma passe cavalier, Floréclat
  Roche en fou), équipe Rhinastoc (roi Roche → Sol, comme ses pions Rhinocorne), équipe Tokorico (pion Emolga → Motisma
  Spectre, cavalier Mygavolt → Motisma Chaleur Feu ; trois Motisma voulus par l'utilisateur).
- Sans sprites Donjon chromatiques, comme Roserade : **Minidraco** et **Dedenne** (ordinaires chez les noirs d'une
  partie à même équipe). Test : `ChessDraftTests.GameTeams_HaveTheirImages` (image fixe, sprites animés de la forme,
  chromatiques sauf ces trois).
- Les brouillons restent dans sa base : ceux des nouvelles équipes, s'ils restent comptés, s'ajoutent en double dans
  l'équilibrage « Avec les brouillons » (à supprimer par lui).
- Vérifié dans le navigateur : les 11 cartes du choix des équipes (images chargées), une partie Scalpereur contre Diancie
  (plateau et sprites).

## Équipes Normal, Combat, Vol, Roche (2026-11-25, d'après les brouillons 1 à 4 de l'utilisateur)
- Lues dans sa base locale comme le 2026-11-24 (la table avait été vidée : numéros repartis de 1). Les noms des Pokémon sont
  ceux du catalogue (`ChessDex`, exigés par `Dex_KnowsEveryGameTeamMember`) : « Meloetta Chant », « Tauros de Paldea
  Flamboyante », « Météno N-Vert », « Démétéros Totémique », « Shifours Mille Poings ». Pour les lire tous d'un coup sans
  passer par la page : désérialiser `Members` (enums en texte) en `ChessDraftMember` dans un test jetable et écrire
  `ChessDraft.ExportText()` ; les remarques d'images y sont fausses (`PokemonSprites.Load` pas appelé) : se fier à
  `GameTeams_HaveTheirImages`.
- Identifiants proposés par moi : `normal` (roi Ursaking Sol), `combat` (Shifours Mille Poings Eau), `vol` (Gueriaigle Vol),
  `roche` (Terrakium Roche).
- **Météno N-Vert** : le pack Donjon n'a de dossier chromatique que pour la forme Météore (`0774/0000/0001`), aucun pour les
  noyaux : ajouté aux exceptions (avec Roserade, Minidraco, Dedenne).
- **Mégapagos** (565, tour Eau du brouillon 4) : **aucun sprite Donjon** (ni 0564 ni 0565 dans le pack) ; remplacé à la
  demande de l'utilisateur par **Volcaropod** (219), **Feu**.

## Équipes Glace, Insecte, Spectre et retouches (2026-11-25 au soir, brouillons 11 à 22 de l'utilisateur)
- Dix brouillons comptés, lus dans sa base locale (WAL plus récent que `app.db` : la lecture `?mode=ro` le voit bien).
  Nouvelles : `glace` (roi Kaimorse Eau), `insecte` (Sarmuraï Insecte), `spectre` (Lugulabre Feu) ; identifiants proposés
  par moi d'après le thème (les trois types qui manquaient). Retouches : Gallame (tour Archéodong Acier, fou Hoopa
  Enchaîné Spectre), Dracaufeu (fou Scolocendre Insecte), Torterra (fou Banshitrouye Moyenne Spectre, roi passé Plante),
  Galeking (Galekid Roche, Minotaupe Acier), Dracolosse (pion Solochi, tour Draïeul, cavalier Pomdrapi, fou Rexillius,
  reine Ékaïser), Shifours (pions Méditikka et Farfuret d'Hisui, fou Marshadow), Gueriaigle (pion Brindibou).
- **Sans sprites Donjon** : M. Glaquette (866), Crabaraque (558), Viskuse (592, et Moyade 593) ; remplacés à la demande de
  l'utilisateur par **Lippoutou** (124, Psy), **Caratroc** (213, Roche) et **Zorua d'Hisui** (570 forme 1, **Normal**, son
  choix à lui). Paragruel ♀ (902/1) n'en a pas non plus. **Stalgamin** : pas de chromatiques, gardé (exceptions de
  `GameTeams_HaveTheirImages`).
- Pour voir toutes les images manquantes d'un coup (le test s'arrête à la première) : test jetable qui appelle
  `PokemonSprites.Load(RealSavesTests.WebRootWithImages())` puis `HasImage` / `HasDonjonForm` sur chaque Pokémon.
- Tests du jeu qui reposaient sur les pièces changées (Kaorine, Roigada, Malvalame) : refaits avec les nouvelles (Caninos
  d'Hisui contre Archéodong pour la prise refusée, Salamèche contre Lippouti puis Gallame pour le tour bonus, Chelours
  de l'équipe Ursaking pour le roque permis).

## Brouillons d'équipes : onglet « Brouillons d'échecs » de l'administration (demandé le 2026-11-24)
- But de l'utilisateur : créer et modifier des équipes, vérifier l'équilibrage, **puis** me demander de les entrer dans
  le jeu. Les parties ne lisent que `ChessTeams.All` : un brouillon n'est jamais joué.
- Choix de l'utilisateur (mes recommandations, toutes retenues) : **en base** (table `ChessTeamDrafts`, migration
  `ChessTeamDrafts` écrite à la main, `dotnet ef` absent), communs à tous les administrateurs ; dans l'équilibrage, **case
  « Avec les brouillons » et écarts** avec le jeu, une case par brouillon ; **un des vrais types** du Pokémon ; **mise en
  jeu par moi** : bouton « Copier pour Claude ».
- Proposés par moi, sans objection : troisième onglet (`?onglet=brouillons-echecs`, brouillon ouvert `&brouillon=3`) ;
  « Nouvelle équipe » ou « Modifier cette équipe » (copie d'une équipe du jeu, `BaseTeam`) ; Dupliquer, Supprimer (avec
  confirmation) ; note libre (100 caractères) ; enregistré à chaque changement ; remarques sans blocage. Guide du
  joueur : chapitre « Administration » (case « Avec les brouillons » sous l'onglet « Échecs », puis l'onglet « Brouillons
  d'échecs »), ajouté le 2026-11-24 avec les nouvelles équipes.
- **Cases** (`ChessDraftSlot`) : `PawnA1`/`PawnA2` (a, c, e, g), `PawnB1`/`PawnB2` (b, d, f, h), puis une par pièce. La 2e
  espèce d'un pion a **le type de la première** (la recherche ne propose que ceux qui l'ont) ; changer la première pour un
  autre type retire la seconde ; vider la première y remonte la seconde. `ChessDraft.ToTeam()` (identifiant `brouillon-3`,
  `ChessTeam.Draft` = « brouillon 3 », ajouté au nom) : pions A puis B, donc `LinesOf` et `PawnAt` comme les équipes du jeu ;
  null tant qu'une case obligatoire est vide. `MembersOf(équipe)` fait l'inverse (vérifié : mêmes pions aux mêmes colonnes
  pour l'équipe Nidoking).
- JSON des Pokémon (`Members`) : relu en ignorant une case en double, un Pokémon inconnu ou un JSON illisible.
- **Équilibrage** : `ChessDraftService.Teams(brouillons)` → `ChessBalanceTeams` (les équipes, et pour chacune l'équipe du
  jeu qu'elle remplace : elle-même, ou null pour une nouvelle). Un brouillon compté remplace son équipe **à sa place** ; les
  nouveaux à la fin. `ChessBalance.Average(équipe, équipes, sansElle)`. Écarts (`ChessBalanceTables.Before`) : la même
  valeur entre les équipes du jeu d'origine, seulement si une des deux est un brouillon ; la moyenne d'une équipe du jeu
  inchangée bouge aussi (une nouvelle équipe compte dans sa moyenne). Vert/rouge du point de vue de l'équipe de la ligne
  (rois menacés : plus = rouge). Case gardée dans l'adresse par `Admin.razor` (`&brouillons=oui`, d'un onglet à l'autre).
- **Catalogue** (`ChessDex`) : espèces 1 à 1 025, formes = max du nombre de formes d'Écarlate/Violet et de Légendes Z-A
  (Méga-Raichu X / Y n'existent que dans Z-A). Types : table SV (elle donne les types de **toutes** les espèces, même
  absentes du jeu), sinon ZA. Noms des formes en français par `FormConverter` (contexte `Gen9a`) mis en forme comme dans
  les équipes : « Raichu d'Alola », « Miaouss de Galar », « Méga-Dracaufeu X », « Primo-Kyogre », « Motisma Lavage ».
  ≈ 1 540 entrées (Zarbi, Prismillon : une par forme). Recherche sans accents (« libegon »), ou par numéro.
- **Remarques** (`ChessDraft.Warnings`) : `PokemonSprites.HasImage` (image fixe de la forme, sans retomber sur l'espèce) et
  `HasDonjonForm` (sprites Donjon de la forme, chromatiques ou non, sans retomber sur l'espèce : `DonjonFolder` le ferait
  et le plateau montrerait la forme de base). Roserade : pas de sprites chromatiques (déjà connu).
- **Piège trouvé dans le navigateur** : `<select value="@member.Type">` gardait la **position** de l'option choisie quand
  le Pokémon changeait (Gallame Psy/Combat → Lucario Combat/Acier : « Acier » affiché, Combat enregistré) : `@key` sur le
  `<select>` (espèce, forme). bUnit ne le voit pas.
- La copie (`navigator.clipboard.writeText`) est refusée dans le navigateur intégré : le texte s'affiche aussi
  (`#chess-draft-export`) pour être copié à la main. Le champ de recherche prend le curseur après le rendu (`FocusAsync`) :
  dans un essai automatique, attendre une seconde avant de taper.
- Tests : `ChessDraftTests` (catalogue, droits, valeurs trafiquées, pions à deux espèces, un compté par équipe,
  `Teams`, remarques, texte, JSON abîmé), `AccountPagesTests.Admin_ChessDrafts_*` (éditeur puis équilibrage, nouvelle
  équipe à huit, non administrateur).

## Pokémon au repos (demandé le 2026-11-22)
- Case « Désactiver les animations » (`#chess-idle` ; d'abord « Animer les Pokémon au repos », sens inverse : renommée
  à la demande de l'utilisateur, elle n'arrête toujours que le repos) dans `.chess-side`, sous les boutons. Cochée : les
  pièces du plateau en état `idle` et les K.O. en état `sleep` restent sur la première image (`tick` remet `frame` à 0), **sauf
  la pièce sélectionnée** (son numéro retrouvé par `marks.selected` dans `position.board` : la sélection repart du début
  de l'animation). Marche, attaque, blessure toujours animées. Les K.O. dormaient d'abord toujours (premier choix de
  l'utilisateur) ; figés aussi depuis, à sa demande, le même jour.
- Choix de l'utilisateur : la case sur la page **et** dans « Préférences » (`SortPreferences.ChessIdle`, JSON
  `"echecsRepos":false`, détails dans `docs/claude/comptes.md`) ; un **invité sans compte** a la case, pour la partie
  en cours seulement. Défaut : animés (comme avant).
- Passée à `create` (`idle`) puis changée par `setIdle` ; la page enregistre aussitôt (`SetChessIdleAsync`).
- Essai dans le navigateur masqué : les Pokémon à animation Idle lente (Tarsal : deux images de 40 et 25 ticks, Gallame)
  ne changent même pas en mode animé à ~1,5 image/s (Phaser plafonne le temps par image) : mesurer avec un cavalier
  (Rhinolove, ~200 pixels changés), ou observer **30 s** (Sleep d'un K.O. : 500 et 583 ms par image ; le script dans
  une fonction lancée sans attendre, résultat dans `window`, relu ensuite : `javascript_tool` coupe à 45 s). Comparer deux copies du canvas (`drawImage` réduit à 420 × 276) case par case. Choisir
  **10 min par coup** : à 2 min, le temps s'écoule pendant les mesures et les clics ne sélectionnent plus rien.

## Cartes des équipes et fenêtre « Pièces »
- Images des Pokémon (96 × 96) à **4rem** : un pixel d'image par pixel d'écran chez l'utilisateur (150 %) ; plus petites,
  elles étaient réduites sans lissage (dentelées). Nom en entier et type sur une ligne, pièce dessous (jamais coupé).
- « Pièces » : 43rem de large, pour deux colonnes de 19rem (la largeur par défaut des fenêtres, 35 % de l'écran, n'en
  laisse qu'une).

## Plateau (`echecs.js`)
- Géométrie en pixels du plateau : cases de 32, cadre de 10, panneaux des K.O. (2 × 8 places) de chaque côté : 420 × 276.
  Un nombre entier `k` de pixels d'écran par pixel, le plus grand qui tient (`fit`) : en largeur, la rangée
  `.chess-play` moins la colonne d'à côté ; en hauteur, la fenêtre sous le haut du plateau, moins les marges, bordures et
  rembourrages des blocs qui l'entourent (mesurés : marche avec chaque thème). Recalculé quand la rangée ou la page
  change de taille ; plus étroit qu'à `k = 1` : le CSS réduit le canvas.
- **Place au-dessus du plateau** (2026-11-25, « trop collé au bord supérieur », les grands Pokémon adverses coupés) : le
  canvas est plus haut que le plateau (`size.view`, en pixels du plateau), le cadre décalé de `size.top`
  (`camera.centerOn(WIDTH / 2, view / 2 - top)` ; clic : `y × view − top`). Mesuré sur les 128 Pokémon des équipes
  (canvas 2D, premier pixel opaque de chaque image d'Idle, Walk, Attack, Hurt ; centre d'un sprite de la rangée du haut à
  28 px du haut du cadre) : jusqu'à 18 px de plateau au-dessus du cadre au repos (Tokorico, animations coupées), 28 en
  attaquant (Golemastoc), 25 en ayant mal (Dragmara). **`k` ne compte que le plateau** (une première version comptait
  aussi les 28 px : le plateau pouvait passer de ×3 à ×2) ; la hauteur restante va d'abord au-dessus (`HEADROOM` = 28),
  puis centre le plateau, au plus `MAX_ROOM` = 64 de chaque côté. Fenêtre trop juste : moins de place, des têtes
  peuvent encore être coupées. La colonne `.chess-side` reste en haut.
- **Page d'une partie sans défilement** (demande de l'utilisateur, 2026-11-22) : pendant la partie (et à la fin), pas de
  bandeau de titre (`PageHeader` remplacé par un `h1` masqué) ni d'en-tête de bloc ; adversaire, boutons « Pièces » /
  « Types », tour, temps, dernier coup, messages, échange du pion et « Abandonner » (en bas) dans la colonne `.chess-side`, collée à droite
  du plateau (au-dessus sur un écran de moins de 1100 px). Avant (2026-11-22, première version) : le plateau était sous
  le bandeau, l'en-tête du bloc et l'état de la partie (334 px CSS), estimés à 170 : la page défilait.
- Tout est dessiné dans une texture `createCanvas` (ImageData, grain tiré d'une graine fixe) ; lettres 3 × 5 pixels
  (`GLYPHS`). Les marques sont un `Graphics` redessiné (`highlight`).
- Sprites : `loadSheets` **exporté par parc.js** (planches partagées) ; textures recréées par jeu de Phaser.
- **Pièges rencontrés** :
  - Phaser appelle `build()` / `tick()` avant la suite de `create()` (après `await started`) : ce qu'elles utilisent
    doit être déclaré avant `new Phaser.Game` ou être une **déclaration de fonction** (hissée), sinon « Cannot access …
    before initialization ».
  - La case cliquée se calcule depuis `p.event.clientX` et le `getBoundingClientRect()` **du moment** : `p.worldX` de
    Phaser garde la place du canvas mesurée au démarrage (la page a bougé depuis : clic décalé).
  - `play` est plafonné à 10 s (`MAX_PLAY`) ; une animation dépassée est annulée (`current`, `CANCELLED`) : sans quoi
    elle continuait et remettait les pièces dans une ancienne position après le coup suivant.
  - La page attendait le plateau pendant le chargement des sprites et en créait plusieurs : `boardStarting`.
- **Essai dans le navigateur intégré masqué** : `requestAnimationFrame` à ~2 images/s, les animations dépassent les 10 s ;
  l'onglet du second joueur ne tourne pas en arrière-plan (`tabs_select` avant de le faire jouer). Une capture d'écran ne
  montre pas le canvas WebGL : le copier (`drawImage` sur un canvas 2D, `toDataURL`) dans une `<img>` posée sur la page.
  Clics : `MouseEvent` `mousemove`/`mousedown`/`mouseup` sur le canvas aux coordonnées de la case. Le navigateur garde
  l'ancien `echecs.js` en cache : `fetch('/js/echecs.js', { cache: 'reload' })` puis recharger la page.

## Échecs (Mini-jeux) : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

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
  invitation valable 10 minutes ; l'ami accepte. Ou **« Créer une partie »**, **privée** (par défaut) ou **publique**
  (`ChessHub.CreateWithCode`) : un code de 8
  caractères (sans 0, O, 1, I ni L ; `RandomNumberGenerator`), valable 10 minutes et une seule fois, donné à l'adversaire
  (code ou lien `?code=`), qui le saisit dans la page (`JoinWithCode`), **avec ou sans compte** ; publique, elle est
  aussi dans le bloc **« Parties publiques »** des joueurs connectés (`ChessHub.PublicGames`, en direct par
  `PublicGamesChanged`), qui la rejoignent d'un clic (`JoinPublic`, identifiant revérifié : publique, en attente, compte
  obligatoire). L'invitation d'un ami n'est jamais publique. La page n'exige pas de
  connexion, mais sans compte elle ne montre que « Rejoindre une partie » (code et pseudo de 2 à 20 caractères, affiché
  « Léo (invité) », identifiant d'invité tiré par le serveur pour la durée de la page ; pas de liste publique). Essais de codes : 10 par minute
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
