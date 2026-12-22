# Comptes, connexion, rôles, thèmes

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Comptes, tris par défaut, thèmes et administration.

## Pseudo et adresse
- Pseudo = `UserName` d'Identity ; connexion par l'adresse (`AccountService.FindForLoginAsync`).
- Ancien compte : son adresse est encore son `UserName`. « @ » est interdit dans un pseudo : c'est le repère (`HasPseudo`).
- Ne jamais afficher l'adresse d'un compte à la place du pseudo.

## Connexion protégée
- `FindForLoginAsync` compte les échecs : 5 bloquent le compte 5 minutes. `AccountLimiter` (singleton) limite les envois
  par adresse IP (connexion, inscription).
- Tout échec de connexion a le même message (`LoginFailedMessage`) : ne jamais dire qu'une adresse a un compte ni qu'il est bloqué.
- Toute vérification du mot de passe passe par `AccountService.CheckPasswordAsync`, jamais `UserManager.CheckPasswordAsync`
  (il ne compte pas les échecs).
- En test : débloquer un compte en passant `LockoutEnd` dans le passé dans la base de test ; `localhost` et `127.0.0.1`
  ont chacun leur compteur d'IP.

## Pages du compte (rendu statique)
- Depuis .NET 10 (`BlazorDisableThrowNavigationException` dans le `.csproj`), `IdentityRedirectManager.RedirectTo` ne lance
  plus d'exception : le code qui suit s'exécute. Toujours `return` juste après une redirection.
- `UserAccessor.GetRequiredUserAsync` renvoie null pour un compte supprimé (page redirigée) : le vérifier dans
  `OnInitializedAsync` **et** dans la méthode d'envoi du formulaire (elle s'exécute aussi).
- Identity modifie l'objet du compte avant de valider (`SetUserNameAsync`, `SetEmailAsync`) : un refus laisse la valeur
  refusée dessus. D'où les vérifications d'unicité faites avant, dans `AccountService`.

## Mails du compte (2026-12-15)
- Envoi par **Gmail** (compte créé pour le site, validation en deux étapes, **mot de passe d'application**) avec MailKit :
  `Services/Mail/`. Réglages `Mail:Address`, `Mail:Password` (espaces retirés : Google l'affiche en 4 groupes), et si
  besoin `Mail:Host`, `Mail:Port` (587 STARTTLS par défaut, 465 chiffré dès la connexion). En production : `GMAIL_ADDRESS`
  et `GMAIL_APP_PASSWORD` du `.env`, passés par `docker-compose.yml` ; le VPS joint bien `smtp.gmail.com` sur 587 et 465
  (vérifié le 2026-12-15). En local : secrets utilisateur du projet (`Mail:Address`, `Mail:Password`) ; vrai envoi par
  Gmail vérifié par l'utilisateur le 2026-12-15 (mail reçu).
- **Sans réglages**, `LogMailSender` : rien ne part ; en développement, le mail entier (lien compris) va dans le journal
  de l'appli (c'est comme ça qu'on teste dans le navigateur : `preview_logs`, chercher `ResetPassword?` ou
  `ConfirmEmail?`) ; ailleurs, seulement un avertissement sans le lien.
- **File** (`MailQueue`, 100 au plus, `BoundedChannelFullMode.Wait` : avec `DropWrite`, `TryWrite` dit « écrit » même
  quand le mail est jeté) vidée par `MailDispatcher` (tâche de fond, 30 s par envoi). La page répond sans attendre Gmail :
  la durée de « Mot de passe oublié » ne trahit pas les adresses inscrites. Un envoi raté : `LogError` (journal des
  erreurs de la Supervision) avec la sorte du mail, **jamais l'adresse**.
- **Jetons** (`AccountTokens.AddAccountTokens`, appelé par `Program.cs` et les tests) : fournisseur d'Identity par défaut
  (24 h) pour la confirmation et le changement d'adresse, `PasswordResetTokenProvider` à part (15 min). Ils dépendent du
  tampon de sécurité : un changement de mot de passe ou d'adresse annule les liens en attente, et un lien de mot de passe
  ne sert qu'une fois. Jeton en Base64 URL dans le lien (`WebEncoders`) ; un code abîmé est refusé comme un faux.
  `DataProtectorTokenProvider` lit l'heure du système (pas de `TimeProvider`) : l'expiration se teste avec un fournisseur
  réglé sur une durée négative qui relit le même jeton (`ResetPassword_TooOldALink_IsRefused`).
- **Confirmation** : `EmailConfirmed` d'Identity. Pas exigée pour se connecter (`RequireConfirmedAccount` faux) : rappel
  `Shared/EmailReminder.razor` dans `PseudoGuard` (pas sur « Profil » ni sur la page du lien ; il suit
  `LocationChanged`, le composant restant d'une page à l'autre), bouton « Envoyer le lien de confirmation » dans
  « Profil » (formulaire `send-confirmation` sans champ). Le lien est envoyé par la page d'inscription, pas par
  `AccountService.RegisterAsync`. Les comptes d'avant (2026-12-15) ne sont pas confirmés : même rappel.
- **Mot de passe oublié** : lien sous la connexion. Mail seulement à une adresse **confirmée** ; réponse toujours la
  même (`AccountMailService.ForgotPasswordMessage`). Le nouveau mot de passe lève le blocage (SQL, comme les échecs),
  délie les 3DS ; la page renvoie sur la connexion avec le message (cookie de statut).
- **Changement d'adresse** : mot de passe vérifié, puis lien envoyé à la **nouvelle** adresse ; l'ancienne reste celle du
  compte jusqu'au clic (`ConfirmEmail?userId&email&code`, `UserManager.ChangeEmailAsync` : adresse confirmée, tampon
  changé). Adresse déjà prise : même réponse que les autres (rien n'est envoyé, le demandeur ne
  l'apprend pas) ; prise entre-temps : refusée au clic. Le navigateur du compte garde sa connexion
  (`RefreshSignInAsync` si c'est le même compte), les autres s'arrêtent tout de suite (« Anciennes connexions »), 3DS déliées.
- **Adresse des liens** : toujours celle du site (`SiteInfo.MailLinkBase`, premier nom de `Bank:Domain`, donc `DOMAIN` du
  `.env`), jamais celle de la requête : elle vient de l'en-tête `Host`, que l'expéditeur choisit. Sans nom de domaine, le
  mail ne part pas (erreur au journal), sauf en développement.
- **Anciennes connexions** (`AccountRestrictions.SecurityStampChanged`) : mot de passe, adresse ou pseudo changés, compte
  supprimé → les autres navigateurs du compte sont déconnectés à la requête suivante (tampon de sécurité comparé à chaque
  requête, gardé en mémoire) et leurs pages ouvertes se rechargent (`PseudoGuard`, `ReloadPage`). Un changement qui doit arrêter
  tout de suite les autres connexions l'appelle après l'enregistrement (un rôle donné ou retiré : non, revu sous 30 minutes). L'ancien cookie est refusé **sans être effacé** : un autre onglet du
  navigateur qui a fait le changement peut encore l'envoyer. `PseudoGuard` n'écoute qu'une fois la page interactive (la page
  statique qui fait le changement décide elle-même de la suite). Tests : `SiteSessionTests`, `ModerationTests`.
- **Limites** (`AccountLimiter`) : 3 mails par heure et par compte (confirmation et mot de passe ensemble ; au-delà, le
  mot de passe oublié répond pareil sans rien envoyer), 10 demandes de mot de passe par heure et par IP, 5 demandes de
  changement d'adresse par heure et par compte.
- **Pièges des tests** : le rappel est une `.alert` placée avant le message de la page ; chercher `.alert-success` /
  `.alert-danger`, pas la première `.alert`. Un formulaire envoyé par `fetch` dans le navigateur : le chercher par son
  `_handler`, la première `form` d'une page connectée est celle de la déconnexion.

## Rôles et réglages
- Rôles exclusifs Standard / Administrateur (`SiteRoles`). `AdminService` revérifie le rôle en base à chaque action (le
  cookie peut le garder 30 minutes).
- Codes d'invitation à usage unique en base (`InviteCodes`, `InviteService`) : `Bank:InviteCode` ne sert qu'au premier
  démarrage d'un serveur neuf (premier code).
- Mode debug (`DebugService`, « Administration » en fin de fiche) : choix de l'utilisateur, **session seulement** (en mémoire,
  `DebugMode` singleton ; `Account/Logout` le coupe). Toute nouvelle action debug passe par `DebugService.IsActiveAsync`
  (revérifie le rôle) et prend des valeurs fixes côté serveur (`MoneyAmounts`), jamais un montant libre venu du navigateur.
  En test : `--Bank:AdminPseudo=<pseudo>` sur une base neuve, puis « Activer » dans « Administration ».
- `Bank:AdminPseudo` vaut « Test » dans `appsettings.Development.json` seulement (plus dans `appsettings.json` : un
  serveur lancé sans `ADMIN_PSEUDO` donnait le rôle au premier inscrit sous ce pseudo). Le dernier administrateur ne peut
  pas supprimer son compte (`AccountService.DeleteAccountAsync`) : le site resterait sans administrateur, et le premier
  qui prendrait son pseudo le deviendrait.
- **Suppression du compte** (`DeleteAccountAsync`, page « Supprimer mon compte ») : la base efface tout en cascade, et le
  dossier des copies de sécurité `Data/backups/<id du compte>/` est effacé juste après (`BankService.DeleteBackupDirectory`,
  droit à l'effacement du RGPD, corrigé le 2026-12-15 : il restait sur le disque). Un échec du disque n'annule rien (le
  compte n'existe déjà plus) : erreur au journal des erreurs, dossier à effacer à la main. Restent les archives nocturnes
  du serveur (`deploy/sauvegarder.sh`), jusqu'à leur purge (14 jours). La suppression par l'administrateur
  (`ModerationService.DeleteAsync`) passe par la même méthode. Test : `AccountServiceTests.DeletingAnAccount_ErasesItsBackupCopies`.
- Changer de mot de passe ou d'adresse **délie les 3DS** et efface le code de liaison en attente
  (`AccountService.UnlinkConsolesAsync`) : le jeton d'une console ne dépend pas du mot de passe, un voleur qui en a relié
  une la garderait. Le message de la page le dit (« relie-la à nouveau »).
- Contre les sondages d'adresses : 5 changements d'adresse par heure et par compte (`AccountLimiter.TryEmailChange`), une
  adresse prise répond comme une autre, et toute connexion ratée répond au bout de `Bank:FailedLoginMinimumMs`
  (1 000 par défaut ; 0 dans `AccountServiceTests`) : un mauvais mot de passe écrit le compteur d'échecs, une adresse
  inconnue rien, l'écart de durée trahissait les adresses inscrites.
- Pseudo : lettres d'un seul alphabet (`AccountService.AlphabetOf` : latin, grec, cyrillique, CJK ensemble ; les autres
  écritures par bloc de 128 caractères). Un nouveau pseudo qui se lit comme celui d'un autre compte (« Sacha1 » et
  « Sachal ») est refusé (`LookalikeNames`, table « confusables » d'Unicode réduite dans `caracteres-ressemblants.txt`, choix de
  l'utilisateur, 2026-12-22). Les pseudos déjà pris ne sont pas revérifiés.
- Redirection après la connexion (`IdentityRedirectManager.LocalPath`) : un `ReturnUrl` « //hôte » ou « /\hôte » est
  une adresse relative bien formée que le navigateur lit comme un autre site ; seule une adresse du site est suivie. Le
  chemin tiré d'une adresse complète du site est revérifié (`StaysOnSite`) : « https://site///hôte » donne « //hôte ».
  Cas à ajouter dans `IdentityRedirectManagerTests`, pas dans `SiteTests` (ses connexions partagent la limite par minute).
- EF ne traduit pas `Guid.NewGuid()` dans un `ExecuteUpdate` : calculer la valeur avant.

## Thèmes
- Tout le style d'un thème sous `[data-theme="<clé>"]` (posé par `App.razor`) ; le Classique n'a rien.
- **Réservés aux administrateurs** (2026-12-19, choix de l'utilisateur) : fonctionnalité `SiteFeatures.Themes` de
  « Gestion des droits », fermée par défaut, sans case pour les visiteurs (`ForVisitors: false`, refusée aussi à
  l'enregistrement). Fermée : `AccountService.ThemeAsync` rend Ardoise, `SetThemeAsync` refuse, l'onglet « Thèmes »
  (`ManageNavMenu`) disparaît et sa page renvoie à « Profil » (droit relu en base, pas dans le cookie). Les choix des
  joueurs sont **effacés** pour de bon (`MenuRightsService.ResetClosedThemesAsync`, au démarrage et à chaque
  enregistrement des droits), ceux des administrateurs restent.
- Défaut : `SiteThemes.Default` (Ardoise), jamais `SiteThemes.Classic` en dur. Le défaut est enregistré à null : changer
  `Default` change le thème de tous les comptes qui ne l'ont pas choisi (et de ceux qui avaient choisi l'ancien défaut).
- `app.css` fixe des couleurs en dur (`.btn-primary`, `.btn-link`, focus) : les écraser explicitement. Le CSS isolé des
  composants (menu) se charge après : sélecteurs en `html[data-theme=...]`.
- Halo de focus des thèmes (`[data-theme] main .btn:focus`, `:active:focus`) plus précis qu'une règle de `app.css` à deux
  classes : une exception valable dans tous les thèmes doit passer devant (`:root .livingdex-choice .btn:focus…`).
  Boutons de choix (`.livingdex-choice` : filtres, modes, Liste / Grille) : pas de halo après un clic à la souris
  (`:focus:not(:focus-visible)`), halo gardé au clavier (corrigé le 2026-12-04 : Ardoise et Pokédex le remettaient).
- Le thème Pokédex couvre tout le site (contenu sous `main`) : un nouvel élément coloré en dur dans `app.css` (bleu,
  orange) doit y recevoir sa version.
- L'utilisateur veut du **sobre** : thème trop chargé refusé (fond rayé, pastilles et bordures épaisses partout) ; rouge
  du Pokédex `#c2323d` (`#dc0a2d` trop vif).
- **Ardoise** : inspiré de l'interface d'[iTop](https://github.com/Combodo/iTop) (Combodo, AGPL-3.0), **sans rien en reprendre** (ni code,
  ni style, ni image : sa licence s'étendrait au site). Cité dans les crédits (page et README) depuis le 2026-12-20, à la
  demande de l'utilisateur (avant : aucune mention) ; pas ailleurs (code, textes du site). Comparé ce jour-là au dépôt
  d'iTop (styles, gabarits, scripts de l'interface, icônes) : aucun bloc, aucune couleur propre ni icône en commun. Ne
  jamais donner le code d'iTop à une IA pour en faire une version du site. Seul thème à cadre propre (`ArdoiseLayout`, choisi par `MainLayout` via la valeur en
  cascade `SiteTheme` de `Routes.razor`) : un lien ou une rubrique ajoutés au menu vont dans `NavMenu` **et**
  `ArdoiseLayout`, une nouvelle page dans `Breadcrumbs.For` (sinon fil d'Ariane vide), un compteur dans `SiteMenuBase`.
- **Rubriques du menu** (2026-11-09) : Mes Pokémon, Inventaire, Défis, Multijoueurs, Mini-jeux, Sauvegardes, dans cet
  ordre, entre Accueil et Administration (rubrique : Général, Gestion des droits, Supervision : `docs/claude/supervision.md`). Depuis le 2026-12-04, les deux menus
  se dessinent d'après `SiteMenus` (« Gestion des droits » ci-dessous) : une page ajoutée va dans le catalogue, dans
  `Breadcrumbs.For` (« Rubrique › Page », la rubrique sans lien) et dans `SiteMenusTests`. « Informations »
  (2026-12-19, entre Sauvegardes et Administration) : voir « Crédits et menu « Informations » ». Rubrique ouverte d'elle-même :
  `IsSectionOn` compare le premier segment de l'adresse aux adresses de ses pages, donc `joueurs/x/inventaire` ouvre
  Multijoueurs, pas Inventaire. Une rubrique sans page à elle n'a pas de lien.
- **Tests du fil d'Ariane** (`BreadcrumbsTests`) : une ligne par page dans `For_FollowsTheMenu` (libellés) et, pour une
  page à plusieurs étapes, ses liens dans `For_LinksBackToTheParentPages`. Une rubrique seule (`mini-jeux`) donne un fil
  vide sans planter. Test de mutation du 2026-11-29 : 83,7 % → 100 %. `Split('?', '#')` (signalé S3220 par SonarCloud)
  coupe bien l'ancre : `'#'` n'est pas pris pour un `count`.
- Noms des pages = libellé du menu = titre (`PageTitle`, `PageHeader`) = dernière étape du fil d'Ariane : « Dépôt /
  Retrait » (`/transfert`), « Banque d'objets » (`/inventaire` ; « Inventaire » sur la page d'un autre joueur, onglet de
  `PlayerHeader`), « Échange » (`/echanges`), « Combat » (`/combats`), « Living dex » (typo française, comme « Ma
  collection »). Les adresses n'ont pas suivi les noms (choix de l'utilisateur) ; un texte qui cite une page reprend son nom.
- Deux pages sous une même adresse de base (`inventaire`, `inventaire/transfert`) : `NavLinkMatch.All` sur la première,
  sinon les deux s'allument (en .NET 10, `All` ignore la chaîne de requête).
- Pokédollars (total de toutes les sauvegardes stockées, depuis la refonte du 2026-12-03 ; avant : le porte-monnaie du
  site) : `WalletLink.razor` dans la barre du haut, dans tous les thèmes (Ardoise : `ardoise-wallet` ; Classique et
  Pokédex : `top-wallet`, seul dans la `top-row` de `MainLayout`, à droite même sur téléphone). Le menu ne l'affiche
  plus. Pokédex : la règle des liens de `main` doit l'exclure (`:not(.top-wallet)`), sinon il passe en bleu sur le rouge.
- Icônes des rubriques : `bi-pokeball-nav-menu` (dessin du site, traits blancs), `bi-bag-nav-menu`, `bi-trophy-nav-menu`.
- Le cadre Ardoise sert aussi aux pages du compte (rendu statique) : aucun `@onclick` dedans, tout par `app.js`. La
  classe `ouvert` d'une rubrique est posée par Blazor (page de la rubrique) puis changée par `app.js` : Blazor ne la
  réécrit que si sa propre valeur change.
- Icônes des menus : dans `app.css` (globales), plus dans `NavMenu.razor.css` ; blanches, `filter: invert(...)` sur fond clair.
- Toute page commence par `<PageHeader>` (jamais un `<h1>` écrit à la main) et ses parties titrées sont des `<Block>` :
  c'est ce qui leur donne le bandeau et les panneaux d'Ardoise. Classique et Pokédex doivent rester comme avant : un
  style de `PageHeader` / `Block` pour Ardoise va sous `[data-theme="ardoise"]`, la base (`app.css`) reste sans cadre.
- Une page d'un autre joueur : `PlayerHeader` (bandeau, onglets), puis le `PageHeader` de la page avec `Small`, sans
  `Icon` (simple titre, pas de second bandeau).
- Razor colle `@Title` et la pastille qui suit (blancs supprimés) : espacer par une classe (`ms-1`), pas par un blanc.
- Le compte est à deux places dans Ardoise : pastille de la barre du haut (`details` `.ardoise-account`) et rubrique en
  bas du menu latéral (`.ardoise-side-account`, au-dessus de « Replier le menu » ; ouverte d'elle-même par `accountOpen`
  de `SiteMenuBase`). Une entrée ajoutée au compte va dans les deux, et dans `NavMenu`. Menu replié, ses pages s'ouvrent
  vers le haut (`bottom: 0`), pas sous le bord de la fenêtre. Tests : `ArdoiseLayoutTests`.
- Test du menu replié : cookie `menu=replie` ; le survol d'une rubrique ne se vérifie qu'avec `computer` `hover` + capture.

## Gestion des droits (2026-12-04)
- Page `/administration/droits` (`Pages/AccessRights.razor`), dans la rubrique « Administration » du menu (devenue
  rubrique : « Général » = l'ancienne page `/administration`, titre « Général », fil « Administration › Général »).
- **Catalogue** : `Services/SiteMenus.cs` (`SiteMenus.Sections`, clés uniques, ordre du menu). Les deux menus se dessinent
  d'après lui (boucles et petits `RenderFragment` dans `NavMenu` et `ArdoiseLayout`) : une page ajoutée au menu va dans le
  catalogue (clé, nom, adresse, icône, `PlayerTab`, `BadgeTitle`), sa pastille dans `SiteMenuBase.BadgeOf`, son fil dans
  `Breadcrumbs.For` (`MenuRightsTests.Catalogue_…` vérifie les noms). Accueil, « Informations » (Crédits),
  Administration et le menu du compte (paramètres, Statistiques) n'y sont pas : toujours ouverts.
- **Droits** (`MenuRights`, `MenuRightsService`, singleton) : choix de l'utilisateur, **un réglage pour tous** les comptes
  Standard (colonne « Joueurs ») et un pour les visiteurs sans compte ; administrateurs : tout (`MenuAudience` lu dans le
  cookie, `MenuRights.AudienceOf`). Gardés dans `SiteSettings` (clé `MenuRights`, JSON `{"joueurs":[…],"visiteurs":[…]}`,
  **seuls les refus** : rien écrit = tout ouvert, un menu ajouté au site est ouvert ; pas de migration), lus une fois puis
  en mémoire. Enregistrement : `SaveAsync` revérifie le rôle en base, ignore les clés inconnues, puis `Changed` : menus,
  `MenuGate`, onglets et Pokédollars se mettent à jour tout de suite.
- Un menu principal décoché ferme ses pages **sans changer leur case** (`IsChecked` : la case ; `Allows` : la case et
  celle du menu principal). Une rubrique sans page ouverte disparaît (`Shows`).
- **Page fermée** : `Layout/MenuGate.razor`, autour de `PseudoGuard` dans les deux branches de `MainLayout`. La page n'est
  pas créée (ses actions ne peuvent pas être lancées) ; joueur : « Page fermée » ; visiteur : `RedirectToLogin`. Adresse →
  pages du menu : `SiteMenus.PagesFor` (plus long début d'adresse ; `joueurs/x/onglet` : « Rechercher un joueur » **et**
  la page de l'onglet). Chaque morceau y est décodé, comme par le routeur de Blazor : « /%67ts » ouvre la GTS. `allowed` reste null tant que les droits ne sont pas relus : sinon la nouvelle page serait créée
  un instant avant d'être fermée.
- Ce qui suit les menus : onglets de `PlayerHeader`, bouton « Déposer ou retirer » de l'accueil, liens « Rejoindre une
  partie » de la connexion (un jeu caché aux visiteurs renverrait à la connexion, en boucle), lien des Pokédollars
  (`WalletLink`, sans lien si « Banque d'objets » est fermée), API 3DS (`docs/claude/synchronisation-3ds.md`). Les liens
  écrits dans le texte des pages (Statistiques → Échecs) mènent à « Page fermée ».
- Visiteurs : leur colonne ne règle que ce que montre le menu ; une page qui demande un compte envoie toujours à la
  connexion (choix de l'utilisateur).
- Page : une section (`Block`) par menu principal, un tableau `table.droits` (ligne du menu principal en gras, puis ses
  pages), cases `#droit-joueurs-<clé>` / `#droit-visiteurs-<clé>` ; **rien d'appliqué avant « Enregistrer »** (choix de
  l'utilisateur), « Annuler » revient aux droits enregistrés, « Modifications non enregistrées. » tant qu'ils diffèrent.
  Noms des menus en `<td>` (pas `<th>`) : Ardoise n'ôte la bordure que sous les `td` de la dernière ligne.
  Tableau directement dans un `Block Flush` : la règle d'Ardoise retire le cadre par `border-width: 0`, pas `border: 0`
  (qui remettait la couleur du cadre à celle du texte, héritée par les cellules : lignes noires entre les rangées).
- **Fonctionnalités** (2026-12-16) : bloc « Fonctionnalités » après les menus (`table.droits[data-section=fonctionnalites]`,
  cases `#fonction-joueurs-<clé>` / `#fonction-visiteurs-<clé>`), catalogue `SiteFeatures.All` (clé, nom, ce qu'elle
  couvre). `MenuRights.FeaturesForPlayers` / `FeaturesForVisitors` : les fonctionnalités **ouvertes** (JSON
  `fonctionsJoueurs`, `fonctionsVisiteurs` ; absentes, inconnues ou JSON illisible : fermées) ; `HasFeature` (toujours
  vrai pour les administrateurs). Pages : `MenuRightsService.AllowsAllTheMonsAsync(user)` (audience lue dans le cookie,
  comme les menus). Services : `MenuRightsService.AllowsFeatureAsync(db, userId, clé)`, relu en base (rôle
  d'administrateur non suspendu, puis la case des joueurs ; `userId` null : celle des visiteurs). Tests :
  `TestDatabase.OpenAllTheMons()` ouvre All the Mons aux joueurs et aux visiteurs (à appeler avant la première lecture
  des droits par une page).
- Tests : `MenuRightsTests`, `SiteMenusTests` (menus), `SiteTests.ClosedMenus_CloseTheirPages_AndThe3dsApi` (remet tout
  ouvert et retire ses administrateurs : la classe partage le site). Dans `PageTestContext.SignIn`, `SetRoles` passe avant
  `SetClaims` (sinon l'identifiant du compte disparaissait) ; se connecter **avant** de lire un service (bUnit refuse
  ensuite d'en enregistrer).

## Préférences : la page, regroupée par page du site (2026-12-04)
- Page `Manage/Preferences.razor` (« Préférences », après Thèmes) : un bloc « Préférences » (aide, message), puis **un
  bloc par page du site**, **un par ligne** dans l'ordre du menu : Ma collection, Inventaire, Living dex, Rubans,
  Complétion, Échanges (affichage condensé des Pokémon à choisir, voir `multijoueurs.md`), Combat, Échecs. Pas de colonnes (choix de l'utilisateur : deux colonnes empilées « en briques » coupaient
  le texte des listes). Dans chaque bloc, une partie par sorte de réglages (`fieldset.preferences-part`, `legend.h6` :
  « Tri par défaut », « Tris par défaut », « Affichage », « Écrans »). Une ligne de réglage (`.preferences-row`,
  `app.css`) : libellé de largeur fixe (13rem), listes à la largeur de leur texte (`width: auto`, jamais coupé) ; sur un
  écran étroit, les listes passent sous le libellé.
  Choix de l'utilisateur : les pages d'abord, leurs sortes de réglages dessous (avant, un bloc par sorte : tris, combat,
  étapes, mode compact, échecs).
- **Un seul formulaire statique** (`@formname="preferences"`), deux boutons d'envoi (`Action` = `save` / `reset`) :
  « Enregistrer » écrit tous les réglages d'un coup (`FromForm`, parti de `saved with { … }` pour qu'un réglage futur
  absent de la page reste tel quel ; message « Préférences enregistrées. ») ; « Revenir aux réglages d'origine » écrit
  `SortPreferences.Default` (tout, cases comprises ; « Réglages d'origine rétablis. »). Une case décochée n'envoie rien :
  elle vaut « décochée » (dans un test `SiteFactory`, `Submit` renvoie les cases déjà cochées comme un navigateur :
  passer `""` pour décocher).
- Un nouveau réglage : une propriété de `SortPreferences`, sa ligne dans la partie de sa page (`SortRow`, `ChoiceRow`,
  `Check`), sa lecture dans `FromForm`.

## Préférences : tris par défaut (2026-11-08)
- Des `<select>` HTML simples (`tri-<clé>`, `ordre-<clé>`, clés `objets`… `ct`, `collection`, `livingdex`,
  `completion`, `completion-lieux`, `rubans`) relus dans `HttpContext.Request.Form`. Le sens s'y écrit toujours en clair
  (`asc` / `desc`).
- Tout passe par `SiteSorts` (`Services/SortPreferences.cs`) : noms dans l'adresse, lecture d'une adresse ou du formulaire
  (`ItemFromQuery`, `CollectionFromQuery`, `LivingDexFromQuery`, `CompletionFromQuery`, `CompletionPlaceFromQuery`, `RibbonFromQuery` ; null = l'adresse n'en dit rien), écriture (`AddressFor` :
  rien quand c'est le tri du compte, sinon critère et sens en entier). Un nouveau tri par défaut : ses noms et sa lecture
  là, une propriété de `SortPreferences` (JSON, pas de migration), une ligne du formulaire.
- Attention au sens de « ordre » : **réel** pour la collection (`asc` / `desc`, l'arrivée est décroissante d'elle-même,
  `CollectionSort.Reversed` est relatif au critère), « desc » seul pour l'inventaire, les living dex, les complétions et les rubans.
- Les pages lisent les tris **du compte connecté** (`PreferencesService.SortsAsync`, même en visite chez un autre joueur),
  dans `OnInitializedAsync` (`OnParametersSetAsync` pour `LivingDexes`, `CompletionList`, `CompletionPage` et `RibbonList`, une seule fois).
- Lieux de la page d'une complétion (2026-12-04) : `SortPreferences.CompletionPlaces` (`CompletionPlaceOrder`, JSON
  `"completionLieux"`), ligne « Lieux d'une section » du bloc « Complétion » ; détail dans `completion.md`.
- Choix de l'utilisateur : une colonne JSON ; l'adresse puis le compte (l'inventaire a abandonné `localStorage` pour son
  tri) ; un tri par onglet ; ceux du visiteur ; pas de lien depuis les pages vers ce réglage.
- Dans un test de `SiteFactory`, les accents de la page sont encodés (`&#xE9;`) : lire le texte par AngleSharp
  (`QuerySelector(".alert").TextContent`), pas dans le HTML brut.

## Préférences : écrans d'un combat (2026-11-14)
- Même page, même colonne JSON (`"combat":"cote"`, `"combatAgrandi":true` ; `SortPreferences.Battle`, `BattleLayout`,
  `SortPreferences.BattleEnlarged`), bloc « Combat », partie « Écrans » (liste `combat` : `empile` / `cote` /
  `hybride`, case `agrandi` de valeur `oui`).
- **Défaut : hybride** (`SiteSorts.DefaultBattleLayout`, jamais écrit ; une valeur inconnue donne l'hybride). Avant le
  2026-11-14, le défaut (non écrit) était « Empilés » : la migration `HybridBattleDefault` (SQL avec `json_set`) a écrit
  `"combat":"empile"` dans les comptes qui n'avaient pas de disposition, pour qu'ils ne changent pas (choix de
  l'utilisateur : seuls les nouveaux comptes passent en hybride). Un défaut qui change encore : même méthode.
- Écriture depuis la page « Combat » : `SetBattleLayoutAsync` et `SetBattleEnlargedAsync` ; chacune relit les
  préférences et ne change que ce qu'elle reçoit.
  Interface du combat : `docs/claude/combats.md`.

## Préférences : affichage des étapes d'une complétion (2026-11-17)
- Même colonne JSON (`"completionVue":"grille"` ; absent ou inconnu : liste), `SortPreferences.CompletionView`
  (`CompletionStepsView`), noms `SiteSorts.CompletionViewChoices` / `CompletionViewFrom`. Bloc « Complétion », partie
  « Affichage » (liste `completionVue`).
- Écriture depuis la page : `PreferencesService.SetCompletionViewAsync`, par le bouton « Liste / Grille » de la page d'une
  complétion (réglage du joueur connecté, même chez un autre joueur ; rien pour un compte absent). Toutes les complétions
  s'en servent depuis le 2026-12-04 (essai sur All the Mons d'abord), dans toutes les sections sauf le Pokédex.

## Préférences : Pokémon des échecs au repos (2026-11-22)
- Même colonne JSON (`"echecsRepos":false` ; absent ou autre : animés), `SortPreferences.ChessIdle` (vrai par défaut :
  seul le refus est écrit). Bloc « Échecs », partie « Affichage » (case « Désactiver les animations » `figes` de valeur
  `oui` = figés ; décochée, rien n'est envoyé = animés ; d'abord une case `repos` « Animer les Pokémon au repos » de sens
  inverse).
- Écriture depuis une partie : `PreferencesService.SetChessIdleAsync`, par la case de la page d'une partie (rien pour un
  invité sans compte). Interface : `docs/claude/echecs.md`.
- **Contraste élevé** (2026-11-23) : `"echecsContraste":true` (absent ou autre : teintes et boucliers),
  `SortPreferences.ChessContrast` (faux par défaut : seul le choix est écrit). Case `contraste` (valeur `oui`) dans la
  même partie ; la case de la page d'une partie appelle `SetChessContrastAsync`.

## Préférences : mode compact des living dex et des complétions (2026-12-03)
- Même colonne JSON (`"livingdexCompact":true`, `"completionCompact":true` ; absents ou autre : cartes complètes),
  `SortPreferences.LivingDexCompact` / `CompletionCompact` (faux par défaut : seul le choix est écrit). Un réglage par page
  (choix de l'utilisateur). Case `compact-livingdex` dans la partie « Affichage » du bloc « Living dex »,
  `compact-completion` dans celle du bloc « Complétion » (valeur `oui`).
- Interrupteur « Mode compact » (`#livingdex-compact`, `#completion-compact`) sur les **vues générales** seulement
  (`LivingDexes.razor`, `CompletionList.razor`, pas la page d'un living dex ou d'une complétion) : appliqué tout de
  suite, enregistré dans le compte **qui regarde** (`SetLivingDexCompactAsync`, `SetCompletionCompactAsync`), même chez
  un autre joueur. Pas dans l'adresse (contrairement à celui de « Ma collection »).

## Préférences : son du site (2026-12-15)
- Même colonne JSON (`"sonVolume":20`, `"sonCoupe":true` ; absents : 50 %, son en marche), bloc « Son » (le dernier),
  partie « Volume » : curseur `volume` (0 à 100, pas de 5 ; trafiqué : 50) et case `son-coupe`. Aussi réglé par le
  bouton du son des pages qui en jouent (`SoundControl`) ; détail dans `images.md`, « Réglage du son ».

## Crédits et menu « Informations » (2026-12-15)
- **Menu « Informations »** (2026-12-19, demandé par l'utilisateur : les crédits n'étaient pas assez visibles) : rubrique
  après « Sauvegardes », dans les deux menus, visiteurs compris ; une page, « Crédits ». C'est là que vont les
  informations utiles à tous : une page ajoutée va dans `SiteMenus.Information` (à part de `SiteMenus.Sections`, donc absente de
  « Gestion des droits » et jamais fermée : des auteurs demandent d'être cités), dans `Breadcrumbs.For` et dans
  `SiteMenusTests`. « Règlement », « Confidentialité » et « Mentions légales » y sont depuis le 2026-12-20 (un texte à la
  fois, relu par l'utilisateur).
- **Pas de bas de page** : le lien « Crédits » du bas de chaque page (`SiteFooter`, 2026-12-15) a été enlevé le 2026-12-19
  (choix de l'utilisateur : le menu suffit).
- **Page `/credits`** (`Pages/Credits.razor`) : ouverte à tous, visiteurs compris, **hors de `SiteMenus.Sections`** (jamais fermée
  par « Gestion des droits »), fil d'Ariane « Informations › Crédits ». Avertissement de site de fans (bloc `.credits-fan`), puis deux
  tableaux, « Images et sons » et « Outils » (`Credits.Groups`, une ligne par ressource : nom en lien vers son projet,
  auteur, usage, licence). Seulement ce que le joueur voit ou utilise ; la liste complète reste dans le README (section
  « Crédits ») : une ressource ajoutée au README qui se voit sur le site va aussi dans `Credits.Groups`. Les auteurs
  de SpriteCollab : lien vers `images/donjon/credits.txt` (écrit par `outils/images.py`). Tests : `CreditsPageTests`,
  `SiteTests` (ouverte sans compte, lien du menu, jamais fermée), `BreadcrumbsTests`.

## Règlement et bêta (2026-12-20)
- **Choix de l'utilisateur** : « privé » remplacé partout par « en bêta, sur invitation » ; **18 ans minimum** pendant la bêta
  (case à part, aucune date de naissance ; à revoir à l'ouverture à tous : seuil de 15 ans de la loi Informatique et
  Libertés) ; page bloquante quand le règlement change ; textes écrits un par un ; éditeur nommé par son pseudo seul (`SiteInfo.Publisher`), hébergeur OVH (serveur en
  Allemagne), contact = le Gmail du site.
- **Texte** : `Pages/Rules.razor` (`/reglement`, menu « Informations », jamais fermé), **un seul bloc** centré dans la page, une section par sujet au titre sobre (« Sanctions », « Données collectées » : pas de question ni de phrase),
  une phrase courte par ligne, et la mention « Le site est codé avec une IA » (choix de l'utilisateur ; même présentation pour
  les pages légales à venir). Version, date et âge : `SiteRules`.
  Changement qui compte pour les joueurs : texte, `SiteRules.Version` + 1 et `SiteRules.Date` ensemble ; faute corrigée :
  le texte seul. Une nouvelle version ne prend effet qu'au redémarrage (donc à la mise en ligne).
- **Confidentialité** : `Pages/Privacy.razor` (`/confidentialite`, même présentation, classe `.legal-text`, date `UpdatedOn` dans la
  page). Une information, pas un accord : ni version ni case ; lien à l'inscription (`.register-privacy`), à la connexion,
  dans « Données personnelles » et dans le règlement. Elle décrit ce que le site fait vraiment (relevé dans le code le
  2026-12-20) : **toute donnée ajoutée au compte, nouveau cookie, durée ou prestataire changé la met à jour dans la même
  tâche** (comme l'export). À venir : la copie des sauvegardes chez un autre fournisseur. Changement important : augmenter
  aussi `SiteRules.Version`, seul moyen de prévenir tout le monde (la page promet de prévenir).
- **Registre des traitements** (RGPD, article 30 ; créé le 2026-12-21) : Google Doc privé, hors du dépôt public (ne pas en
  écrire le lien ici ; le demander à l'utilisateur). Sept traitements (comptes, sauvegardes, multijoueurs, modération,
  mails, journaux, supervision) avec raison légale, données, destinataires et durées, puis sécurité, droits et points à
  améliorer. **Tout changement de « Confidentialité » le met à jour dans la même tâche**, comme une nouvelle mesure de
  sécurité (date « Mis à jour le » comprise).
- **Mentions légales** : `Pages/LegalNotice.razor` (`/mentions-legales`, même présentation, cinq sections). Éditeur nommé
  par `SiteInfo.Publisher` (« Ghalhyus », choix de l'utilisateur), particulier non professionnel : la loi (LCEN, art. 1-1 II)
  lui permet de ne pas donner son identité si l'hébergeur la connaît, à condition d'afficher le nom et l'adresse de
  l'hébergeur (OVH SAS, 2 rue Kellermann, 59100 Roubaix ; serveur en Allemagne ; pas de téléphone, non exigé dans ce cas).
  Un changement d'hébergeur se reporte ici et dans « Confidentialité ».
- Combats et 3DS : cités seulement si « Gestion des droits » les ouvre aux joueurs (fermés en production pour l'instant, dit
  par l'utilisateur le 2026-12-20) ; les ouvrir les fait paraître sans toucher au texte, mais `UpdatedOn` reste à changer.
- Durées écrites : `sauvegarder.sh` garde 14 jours révolus, donc environ 15 ; journal des visites de Caddy, 6 mois au plus
  (`ci-cd.md`, « Journal des visites ») ; Gmail garde une copie des mails envoyés (dossier « Messages envoyés »), à vider à la main.
- **DSA et données de connexion** (analyse du 2026-12-22, une déduction et pas un avis juridique) :
  - Le DSA vise les services « normalement fournis contre rémunération » (considérant 5 ; CJUE, McFadden, C-484/14, points 37
    à 43). Site gratuit, sans pub, don ni vente : très probablement hors du champ.
  - La LCEN (art. 6) définit l'hébergeur en renvoyant au DSA (lu dans un extrait de recherche seulement, Légifrance bloque la
    lecture automatique) : l'obligation de garder les données de connexion ne s'applique très probablement pas non plus.
  - Donc ni adresses IP ni comptes supprimés gardés plus longtemps « au cas où » (RGPD).
  - Bonnes pratiques du DSA suivies quand même : contact des autorités, contenu d'un signalement, réponse avec
    la décision et la façon de la contester (mentions légales), filtre automatique annoncé (règlement), contestation sur les pages de sanction
    (`.sanction-contest`). Pas de bouton « Signaler » : à revoir à l'ouverture à tous.
  - Signalement volontairement court (choix de l'utilisateur) : les joueurs ne publient que des textes courts (pseudo, surnoms,
    noms de dresseur et de groupe, message d'un échange public). Pas de phrase de bonne foi, d'accusé de réception ni de
    mention des contenus pédocriminels ; à revoir si les joueurs peuvent un jour envoyer des images.
  - **Ne jamais écrire sur le site** qu'il est « conforme au DSA » ou « non concerné ».
  - **À revoir** dès qu'il y a de la pub, des dons, une vente, ou une inscription ouverte à tous.
- **Consignes pour l'éditeur** : une menace grave pour la vie ou la sécurité d'une personne se signale **tout de suite à la
  police** (17 ou 112). Un signalement reçu par mail : réponse avec la décision et la façon de la
  contester (les mentions légales le promettent). Une contestation est relue par une personne, jamais par le filtre seul.
- **Accord** : colonnes `RulesVersion` et `RulesAcceptedAt` d'`AspNetUsers` (migration `RulesAcceptance` ; null : compte
  d'avant). Cases `RulesConsent` (règlement, âge), classe de base du formulaire d'inscription et modèle de
  `/Account/Reglement` (`AcceptRules.razor`) : revérifiées par le serveur à l'envoi (rendu statique).
  `AccountService.RegisterAsync` note la version ; `AcceptRulesAsync` aussi, sans changer la date d'un accord déjà donné.
- **Blocage** : `AccountRestrictions.MustAcceptRules` (en mémoire, lu au démarrage : comptes dont la version n'est pas celle en
  vigueur), appliqué par `PseudoGuard` après la suspension et avant le pseudo. Restent ouverts : le menu « Informations »,
  « Données personnelles », la suppression du compte, la déconnexion. Pas de rappel d'adresse à confirmer pendant ce temps
  (il mène à « Profil », fermé). La **3DS continue de marcher**. Invités sans compte (Échecs, Cache-cache) : une phrase avec
  le lien (`.guest-rules`), pas de case.
- **Bêta** (`SiteInfo.IsBeta`, `Bank:Beta`, `BETA` du `.env`, oui par défaut) : mention sur l'accueil et en-tête
  `X-Robots-Tag: noindex, nofollow` sur toutes les réponses. Le jour de l'ouverture : `BETA=false`, et à part les textes du
  règlement (bêta, invitation, âge) et le code d'invitation, toujours obligatoire.
- **Contact** : `SiteInfo.Contact` = `Mail:Address` (jamais dans le code, dépôt public), affiché par `Shared/SiteContact.razor`
  (« écris à … ») ; vide : « l'administrateur du site ».
- Tests : `SanctionPagesTests` (pages « Compte suspendu » et « Choisis ton pseudo »), `SiteRulesTests`, `RulesSiteTests` (formulaire d'accord, son propre site : les 10 connexions par minute et par IP
  de `SiteTests` étaient dépassées), `SiteTests.Register_Refused_WithoutBothBoxes`, `ProductionSiteTests.OpenedSite_CanBeIndexed`.

## Tests
- `AccountServiceTests` monte Identity comme `Program.cs` (`AccountService.ConfigureIdentity`) sur la base de test.
- Les comptes de `TestDatabase` sont créés sans Identity (pas d'adresse) : n'y appeler aucune méthode qui les revalide.
- Tests de migration : comptes ajoutés en SQL (`MigrationsTests.AddUserAsync`), pas par `db.Users` : le modèle actuel a
  des colonnes (`Theme`) qu'une base migrée à une étape plus ancienne n'a pas.

## Comptes : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`Services/AccountService.cs`, pages dans `Components/Account` (ASP.NET Identity, messages en français :
`FrenchIdentityErrorDescriber`). Détails : `docs/claude/comptes.md`.

- **Inscription** : pseudo, adresse, mot de passe, **code d'invitation** à usage unique (voir « Administration » ;
  majuscules, tirets et espaces ignorés ; `?code=` dans l'adresse remplit le champ), et deux cases obligatoires : règlement
  accepté, 18 ans ou plus. Le code est réservé par une mise à
  jour conditionnelle (deux inscriptions avec le même code : une seule passe), rendu si Identity refuse le compte, relié
  au compte sinon. Un seul message pour un code faux, révoqué, expiré ou déjà pris (`InviteService.InvalidCodeMessage`) ;
  les essais sont limités par `AccountLimiter` (10 inscriptions par heure et par adresse IP). Rôle Standard. Mot de passe de 12 caractères au moins (`AccountService.PasswordMinLength`),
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
- **Mon compte** : Profil (une seule page, `Manage/Index.razor`, depuis le 2026-12-04 : pseudo en lecture seule,
  adresse mail et mot de passe ; avant, trois entrées du menu ; les adresses `/Account/Manage/Email` et
  `/Account/Manage/ChangePassword` n'existent plus), Thèmes, Préférences (tris par défaut, voir ci-dessous),
  Visibilité, Données personnelles (export en zip, ci-dessous ; suppression du compte et de tout ce qu'il contient, refusée au dernier
  administrateur). Un changement de mot de passe ou d'adresse **délie les 3DS** du compte (`AccountService.UnlinkConsolesAsync`).
- **Export des données personnelles** (2026-12-15, droit d'accès et de portabilité du RGPD ; `Services/PersonalDataService.cs`,
  point d'accès `Account/Manage/DownloadPersonalData`) : un zip `donnees-<pseudo>-<date>.zip`, écrit dans un fichier
  temporaire effacé après l'envoi (un monde pèse plusieurs Mo), 5 par heure et par compte (`AccountLimiter.TryExport`), un seul
  à la fois (`ExportTurn`, tenu jusqu'à la fin du téléchargement).
  Fichier temporaire au nom tiré au hasard (`Path.GetRandomFileName`) et créé neuf (`FileMode.CreateNew`), jamais
  `Path.GetTempFileName` (règle de sécurité S5445 de SonarCloud : un nom prévisible se prépare à l'avance).
  Permis au compte suspendu (`PseudoGuard.SuspendedPages`). Contenu :
  - `compte.json` : tout ce que garde le compte, clés en français, dates à l'heure de Paris (compte et préférences,
    rôles, règlement accepté, suspension en cours, actions des administrateurs sur ce compte **sans leur auteur** (donnée d'un autre),
    stockage interne et groupes, sauvegardes, porte-monnaie, parcs, living dex, complétions, rubans suivis, GTS, amis
    et demandes, échanges, combats, échecs, cache-cache, consoles 3DS et emplacements, souvenirs des transferts, Pokémon
    donnés, parties refusées car stockées par un autre compte). Autres joueurs : leur pseudo, ou « compte sans pseudo »,
    « compte supprimé », « un dresseur » s'il a choisi « Personne ». Pokémon donnés et parties refusées : jamais à qui.
  - `pokemon/<groupe>/0001 Pikachu (Pika).pk7` : Pokémon du stockage interne (pas ceux lus dans une sauvegarde : ils
    sont dans le `.sav`), `pokemon/GTS/`, `rubans-suivis/`, `souvenirs/` ; noms passés par `PersonalDataService.SafeName`.
  - `sauvegardes/<id> - <nom>` : chaque sauvegarde comme « Télécharger » la donne (`StoredSaveService.ForPlayer` : pour
    un monde, le dossier pokemon), lues une à une. **Ne compte pas** comme un téléchargement pour la règle anti-copie.
  - Copies de sécurité : pas jointes, leur nombre par sauvegarde (fichiers `s<id>_…` du dossier du compte).
  - **Jamais** : mot de passe haché, tampon de sécurité, jeton d'une console, code de liaison. Une nouvelle table liée
    au compte doit entrer dans l'export (et dans `PersonalDataTests`).
- **Profil** : adresse **confirmée ou non** (bouton « Envoyer le lien de confirmation »), changement d'adresse par un lien
  envoyé à la nouvelle (elle ne remplace l'ancienne qu'au clic ; 5 demandes par heure et par compte, car chacune envoie un mail
  à une adresse quelconque ; une adresse prise répond comme une autre). Trois formulaires statiques dans la page (`send-confirmation`, `change-email`,
  `change-password`), un seul message en tête (cookie après réussite ou erreur du formulaire envoyé : deux `StatusMessage` liraient deux fois le
  cookie). **Piège** : les champs d'un `EditForm` portent le nom de la propriété liée (`EmailInput.NewEmail`) ; c'est ce
  nom que lit `[SupplyParameterFromForm]`. Lui donner un autre `Name` (« Input ») vide tout ce qu'envoie un navigateur,
  et un test qui poste lui-même `Input.…` passe quand même : `SiteTests` vérifie donc les noms écrits dans la page.
- Cadre commun des pages du compte (`Account/Shared/ManageLayout.razor`, styles `.manage-layout` dans `app.css`) : le
  menu (`ManageNavMenu.razor`) à la largeur de ses libellés, la page collée à sa droite et prenant tout le reste (choix
  de l'utilisateur, 2026-12-04 : une colonne d'un quart de la largeur laissait trop de vide). Sous 992 px, le menu passe
  en ligne au-dessus de la page (`flex-lg-column`).
- **Retirés** : téléphone, double authentification, connexions externes (migration `RemovePhoneAndTwoFactor`).
- **Règlement** (2026-12-20) : page `/reglement` ouverte à tous ; chaque compte garde la version acceptée et sa date. Une
  nouvelle version (`SiteRules.Version`) ferme le site au compte jusqu'à son accord (`/Account/Reglement`), sauf le menu
  « Informations », l'export et la suppression de ses données. Détail : « Règlement et bêta ».
- **Confidentialité** (2026-12-20) : page `/confidentialite` ouverte à tous ; à tenir à jour avec ce que le site garde.
- **Registre des traitements** (2026-12-21) : Google Doc privé, à tenir à jour en même temps que « Confidentialité ».
- **Mentions légales** (2026-12-20) : page `/mentions-legales` ouverte à tous ; éditeur (pseudo), hébergeur, signalement.
- **Crédits** (2026-12-15) : page `/credits` ouverte à tous, dans le menu « Informations » (`SiteMenus.Information`, jamais
  fermé par « Gestion des droits ») ; avertissement de site de fans, puis les ressources que le joueur voit, chacune avec
  son lien, son auteur et sa licence (Kenmi et les auteurs de SpriteCollab doivent être cités). Détail : « Crédits
  et menu « Informations » ».
- **Mails** (2026-12-15, `Services/Mail/`, détails : « Mails du compte » plus haut) : envoyés par Gmail (`GMAIL_ADDRESS`,
  `GMAIL_APP_PASSWORD`), en tâche de fond ; sans réglages, écrits dans le journal. **Confirmation de l'adresse** : lien
  de 24 h à l'inscription et depuis « Profil » ; pas exigée pour jouer, rappelée en haut des pages. **Mot de passe
  oublié** : lien de 15 min, une seule fois, envoyé seulement à une adresse confirmée, réponse toujours la même ; blocage
  levé et 3DS déliées. **Changement d'adresse** : au clic sur le lien reçu par la nouvelle. 3 mails par heure et par
  compte. Adresse jamais confirmée : l'administrateur donne un lien (« Lien de mot de passe », voir « Faire respecter le
  règlement »).

## Tris par défaut (« Mon compte » → « Préférences ») : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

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
- **La page est regroupée par page du site** (Ma collection, Inventaire, Living dex, Rubans, Complétion, Échanges, Combat,
  Échecs, puis Son), chacune avec ses sortes de réglages dessous (« Tri par défaut », « Affichage »…). **Un seul formulaire** :
  « Enregistrer » écrit tout, « Revenir aux réglages d'origine » remet tout (cases comprises).
- La même page et la même colonne gardent la **disposition des écrans d'un combat** (`"combat":"empile"` ou `"cote"` ;
  absente : hybride) et leur **mode agrandi** (`"combatAgrandi":true`), voir « Combats ». De même pour l'**affichage des étapes d'une
  complétion** (`"completionVue":"grille"` ; absent : liste), aussi choisi par le bouton « Liste / Grille » de la page,
  qui l'enregistre dans le compte qui regarde (voir « Complétion (100 %) »). Et des **Pokémon des échecs au repos**
  (`"echecsRepos":false` ; absent : animés) et de leur **contraste élevé** (`"echecsContraste":true` ; absent : teintes et
  boucliers), aussi choisis par les cases de la page d'une partie (voir « Échecs »). Et du **mode compact** des vues
  générales des living dex (`"livingdexCompact":true`) et des complétions (`"completionCompact":true`), aussi choisi par
  l'interrupteur de chacune de ces pages, enregistré dans le compte qui regarde (voir « Living dex » et « Complétion »).
  Et de l'**affichage condensé des Pokémon à choisir d'un échange** (`"echangesCondenses":true`, la vue de « Ma
  collection » ; absent : grandes cases ; son tri de départ est celui de « Ma collection »), aussi choisi par l'interrupteur « Condenser » des échanges et de la GTS (voir « Multijoueurs », « Grille des Pokémon
  à choisir »). Et du **son du site** (`"sonVolume":20`, `"sonCoupe":true` ; absents : 50 %, en marche), aussi réglé par le bouton du
  son à côté du titre des pages qui en jouent (voir « Images des Pokémon », réglage du son).

## Thèmes : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

`Account/Pages/Manage/Themes.razor`, liste et défaut dans `Services/SiteThemes.cs` ; détails : `docs/claude/comptes.md`.

- Choix réservé aux administrateurs tant que « Thèmes » est fermé aux joueurs dans « Gestion des droits » (défaut) : les
  autres ont Ardoise, et leur choix est effacé.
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
  Parc, Transfert, Mes groupes, Échange interne) ; Inventaire (Banque d'objets, Transfert d'inventaire) ; Défis (Living dex) ;
  Multijoueurs (Rechercher un joueur, Amis, Échange, GTS, Combat) ; Mini-jeux (Échecs, Cache-cache) ; Sauvegardes (Mes
  sauvegardes, Synchronisation 3DS) ; Informations (Règlement, Confidentialité, Mentions légales, Crédits ; toujours ouverte) ; Administration (Général, Gestion des droits, Supervision ; administrateurs seulement). Menus et
  pages viennent de `Services/SiteMenus.cs` ; ne s'affichent que ceux ouverts au compte (voir « Administration »). Chaque rubrique est fermée et s'ouvre d'elle-même sur l'une de ses pages
  (`SiteMenuBase`, `pokemonOpen`…), puis d'un clic. Le nom d'une page est le même dans le menu, son titre et le fil
  d'Ariane ; les adresses n'ont pas changé (`/transfert`, `/inventaire`, `/livingdex`, `/echanges`, `/combats`).
- Compteurs du menu (demandes reçues) : `Components/Layout/SiteMenuBase.cs`, communs aux deux menus. Le total des
  Pokédollars est dans la barre du haut, dans tous les thèmes (`Components/Layout/WalletLink.razor`).
- **Une nouvelle page** : un `Shared/PageHeader.razor` en tête (titre h1, nombre, aide, actions, icône), des
  `Shared/Block.razor` pour ses parties (titre h2 ; `Flush` : liste collée aux bords).
- **Aide : toujours derrière un « ? »** (demandé le 2026-12-04 : trop de textes d'aide affichés). Aucune explication en
  clair : ni sous un titre, ni sous un champ (`form-text`), ni en astuce grisée. Elle va dans un `Shared/HelpTip.razor`
  **à côté de ce qu'elle explique** :
  - une page ou un bloc : paramètre `Help` de `PageHeader` / `Block` (« ? » à côté du titre ; un `Block` avec `Help`
    met son contenu dans `<ChildContent>`) ;
  - un champ, une case, un chiffre : le `HelpTip` juste après son libellé (Préférences : dernier paramètre de `SortRow`,
    `ChoiceRow`, `Check`, `Part` ; Statistiques : `help` de `Tile`, libellé dans `.stat-label`) ;
  - un champ à libellé flottant (pages du compte) : `<HelpTip Class="help-tip-field">` dans le `form-floating`, « ? »
    dans le champ, à droite.
  Jamais dans un `<p>` (le navigateur fermerait le paragraphe avant le `details`) : un `div`. Une aide sans titre à
  côté prend un petit libellé (« Ton équipe ? », « Mon code ami ? »).
- **Texte d'une bulle** : une phrase courte par `<p>` ou par `<li>` (110 caractères au plus, jamais deux phrases sur la
  même ligne : `HelpTipTests.AssertReadable`, passé sur toutes les bulles des pages du menu), des listes pour les
  énumérations, `<ol>` pour des étapes.
- **Restent affichés** : « Chargement… », les listes vides et leur lien (« Aucune partie : essaie les Échecs »), les
  erreurs et résultats, les états (« En attente de… ») et les **mises en garde** avant une action (validation de
  « Transfert » `.bank-commit-warning`, paiement par une sauvegarde, suppression du compte), en phrases courtes.
- **Le « ? »** : 1rem, contour fin, gris un peu transparent, orange au survol (`app.css`, « Infobulle d'aide »). La
  bulle s'ouvre d'un clic, se referme d'un clic à côté ou avec Échap (une seule ouverte) ; `wwwroot/js/app.js` la décale
  par `left` si elle dépasse de l'écran (pas par `translate` : la position d'avant compterait dans la largeur à
  défiler) ; fermée, elle est en `display: none` (sinon Chrome la compte aussi).

## Administration : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Rôles Identity **exclusifs** (`Data/SiteSetting.cs`, `SiteRoles`, créés avec la base, identifiants fixes) : **Standard**
pour tous, **Administrateur** en plus pour ceux qui gèrent le site. Rubrique « Administration » du menu (administrateurs
seulement ; les autres lisent « Accès refusé ») : « Gestion des droits » (dernier point) et « Général », page
`/administration` (`Components/Pages/Admin.razor`) en sept onglets : « Général » (tout
ce qui suit, sauf les quatre derniers points et le journal), « Échecs » (`?onglet=echecs`), « Brouillons d'échecs »
(`?onglet=brouillons-echecs`), « Sauvegardes » (`?onglet=sauvegardes`), « Envois refusés » (`?onglet=envois-refuses`), « Noms interdits » (`?onglet=noms-interdits` : `noms-interdits.md`)
et « Journal » (`?onglet=journal`) :

- **Codes d'invitation** (`Shared/AdminInviteCodes.razor`, `InviteService`, table `InviteCodes`) : **un code par
  personne**, `ABCD-EFGH` sans caractères ambigus, créé d'un clic (« Créer un code », rien à remplir) pour être donné à
  quelqu'un, **un seul usage**, valable **7 jours** (`InviteService.ValidDays`). Liste, plus récents d'abord : libre (jusqu'au…),
  inscription en cours, utilisé par <pseudo> le…, révoqué, expiré. Pour un code libre : « Copier le lien »
  (`/Account/Register?code=…`, le lien reste affiché si le presse-papiers est refusé) et « Révoquer ». Le code d'un compte
  supprimé est effacé avec lui (clé étrangère en cascade). Plus de code commun (la
  migration `InviteCodes` a retiré celui de `SiteSettings`). **Serveur neuf** (aucun compte, aucun code) :
  `Bank:InviteCode` (`INVITE_CODE` du `.env`) devient le premier code, pour le premier administrateur, sans expiration ;
  jamais recréé ensuite.
- **Comptes** (`Shared/AdminAccounts.razor`) : pseudo et rôle (jamais l'adresse), rôle administrateur donné ou retiré. Pas
  sur soi-même, et il en reste toujours un (vérifié dans la requête même du retrait). Un changement de rôle renouvelle le
  tampon de sécurité (déconnexion sous 30 minutes) ; chaque action revérifie le rôle en base (`AdminService`).
- **Faire respecter le règlement** (2026-12-15, `Services/ModerationService.cs`, mêmes boutons du bloc « Comptes ») : sur
  tout compte sauf le sien (autres administrateurs compris), **motif obligatoire** (500 caractères), chaque action au
  journal. Fenêtre de confirmation (`.admin-account-dialog`, erreurs affichées dedans).
  - **Suspendre** jusqu'à un jour choisi **inclus** (fin à minuit, heure de Paris, le lendemain) ou **définitivement**
    (= bannir, `SuspendedUntil = DateTime.MaxValue`) ; « Modifier la suspension », « Lever la suspension ». Colonnes
    `SuspendedUntil` et `SuspensionReason` d'`AspNetUsers`. Un administrateur suspendu n'a plus ses droits
    (`AdminService.IsAdminAsync`). Effets immédiats : tampon de sécurité renouvelé ; toute page (même ouverte, par
    l'évènement `AccountRestrictions.Changed`) mène à `/Account/Suspendu` (date, motif, « Télécharger mes données »,
    « Supprimer mon compte » : seules pages permises, `PseudoGuard.SuspendedPages`) ; 3DS refusées (403,
    `SyncEndpoints.SuspendedMessage` ; code de liaison effacé) ; échanges et parties en cours annulés ou quittés
    (`LiveActivity.EndSessions` : une partie quittée compte comme abandonnée) ; offres GTS retirées, Pokémon rendus dans la boîte
    d'arrivée (note « Ton compte a été suspendu… ») ; introuvable pour les autres (`PlayerService.NotSuspended` :
    recherche, pages, demandes d'amis) ; chez ses amis : nom sans lien et badge « suspendu », absent des listes
    d'échanges, de combats et de mini-jeux. Tout revient à la fin (rien à relancer : les requêtes comparent à l'heure).
  - **Imposer un pseudo** : `UserName` remplacé par « @<id> » (compte sans pseudo : caché partout, comme à
    l'inscription), le joueur doit en choisir un autre (`/Account/Pseudo`, avec l'auteur, le motif et comment contester) dès sa page suivante ; l'ancien
    est refusé. L'administration montre « Pseudo à changer (ancien : X) » (ancien pseudo lu au journal).
  - **Supprimer** : pseudo retapé (sans casse ; « SUPPRIMER » pour un compte sans pseudo) + motif ; même effacement que
    par le joueur (`AccountService.DeleteAccountAsync(byAdmin: true)`), puis cookie refusé à la requête suivante
    (`AccountRestrictions.ValidatePrincipalAsync`, branché sur `OnValidatePrincipal`).
  - **Lien de mot de passe** (2026-12-15, `ModerationService.PasswordLinkAsync`, bouton « Lien de mot de passe ») : sans
    motif. Pour un joueur qui a oublié son mot de passe sans pouvoir le recevoir par mail (adresse pas confirmée). Le
    même lien que le mail (`AccountMailService.ResetPasswordLink` : 15 min, une fois, blocage levé, 3DS déliées),
    affiché dans la fenêtre avec « Copier le lien » (presse-papiers refusé : message pour copier à la main) ; jamais
    envoyé ni écrit ailleurs (ni journal, ni base). L'administrateur le transmet lui-même, en privé. Ligne
    `PasswordLinkCreated` au journal. Tests : `ModerationTests.PasswordLink_…` et `AdminPage_PasswordLink_…` (comptes de
    test sans tampon ni adresse : Identity exige l'un pour ses jetons, l'autre pour enregistrer le mot de passe).
  - **Journal** (onglet « Journal », `Shared/AdminJournal.razor`, table `AdminActions`, 200 dernières lignes) : date,
    administrateur, action (suspension, levée, pseudo imposé, suppression, rôle donné ou retiré, lien de mot de passe
    créé), compte, motif. Pseudos
    recopiés (liens mis à null à la suppression d'un compte). Un compte supprimé (par lui ou par un administrateur) :
    pseudo et motif gardés **un an** (`ForgetAt`), puis effacés par `ModerationCleanup` (tâche quotidienne) ; la ligne
    reste (« compte supprimé »).
  - En mémoire : `AccountRestrictions` (singleton, rechargé au démarrage) garde suspensions, pseudos à changer et comptes
    supprimés, pour ne pas lire la base à chaque page. Tests : `ModerationTests`, `SiteTests.Moderation_…` (administrateur créé dans la base puis retiré :
    les inscriptions de la classe sont limitées à 10 par heure, et « Sacha » doit rester le premier administrateur).
- **Premier administrateur** : le pseudo `Bank:AdminPseudo` (`ADMIN_PSEUDO` du `.env` ; « Test » seulement dans
  `appsettings.Development.json`), **tant que le site n'en a aucun** (au démarrage, à l'inscription ou au choix du
  pseudo) ; ignoré ensuite. Le dernier administrateur ne peut pas supprimer son compte (`AccountService.LastAdminMessage`).
- **Suppression d'un compte** : la base et le dossier `Data/backups/<id>/` des copies de sécurité, toujours ensemble
  (`AccountService.DeleteAccountAsync`, aussi pour la suppression par l'administrateur).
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
  (`StoredSaveService.ReleaseForAdminAsync`). **Parties refusées à un joueur** (choix de l'utilisateur, 2026-12-22 ;
  `SaveConflicts`, table `SaveConflicts`, une ligne par sauvegarde et par demandeur) : un refus « déjà enregistrée par un
  autre compte » se note tout seul (site, 3DS, monde Minecraft), avec les deux comptes, les deux fichiers, leurs temps de jeu
  et la date. « Libérer » (confirmé) ou « Classer » ; la ligne part aussi avec la sauvegarde ou le compte.
  Tests : `SaveConflictsTests`.
- **Noms interdits** (onglet, `Shared/AdminNames.razor`, `NameModerationService`) : mots interdits dans les pseudos et les noms
  de Pokémon ou de dresseurs, noms permis. Détails : `docs/claude/noms-interdits.md`.
- **Envois refusés** (onglet, `Shared/AdminRefusedUploads.razor`, `RefusedUploadService`) : sauvegardes refusées à l'envoi
  par le contrôle des hackroms et des Pokémon modifiés, à accepter ou rejeter ; sauvegardes dispensées du contrôle. Détails :
  `docs/claude/collection.md`, « Envois refusés : hackroms et Pokémon modifiés ».
- **Gestion des droits** (`/administration/droits`, `Components/Pages/AccessRights.razor`, `Services/MenuRightsService.cs`,
  `Services/SiteMenus.cs`) : une section par menu principal, une case par menu (principal et pages) pour les **joueurs**
  (tous les comptes Standard) et pour les **visiteurs** sans compte ; les administrateurs voient tout. Appliqué par
  « Enregistrer » (« Annuler » revient aux droits enregistrés), tout de suite pour les joueurs connectés. Un menu
  principal décoché ferme ses pages (qui gardent leur case) ; une rubrique sans page ouverte disparaît. Joueurs : une page
  fermée quitte le menu et se ferme même par son adresse (`Layout/MenuGate.razor` : « Page fermée »), l'onglet du même nom
  chez les autres joueurs aussi, « Rechercher un joueur » ferme toutes leurs pages, « Synchronisation 3DS » refuse aussi
  la console (403) ; les pastilles d'une page fermée ne comptent plus. Visiteurs : seulement ce que montre le menu (une
  page qui demande un compte envoie toujours à la connexion) ; Échecs et Cache-cache cachés se ferment aussi pour eux, et
  la connexion ne propose plus de les rejoindre. Accueil, Administration et le menu du compte restent ouverts. Gardé en
  base (`SiteSettings`, clé `MenuRights`, en JSON : seuls les refus ; rien = tout ouvert) ; chaque enregistrement
  revérifie le rôle. En dernier, le bloc **Fonctionnalités** (`Services/SiteFeatures.cs`) : à l'inverse des menus,
  **fermées tant qu'elles ne sont pas cochées** (seuls les accords sont gardés), toujours ouvertes aux administrateurs.
  Une seule pour l'instant, **All the Mons** (2026-12-16) : fermée, rien n'en paraît (`docs/claude/minecraft.md`,
  « Fermé par défaut »).
