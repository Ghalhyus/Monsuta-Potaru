# Sécurité : analyses du code, des dépendances et du site

État au 2026-11-26 (SDK 10.0.403).

## Analyse statique (règles CA de sécurité)

- `<AnalysisModeSecurity>All</AnalysisModeSecurity>` dans `MonsutaPotaru.csproj` : toutes les règles de la catégorie
  Security des analyseurs .NET (CA2xxx de désérialisation, CA3xxx d'injection, CA5xxx de crypto…), dont beaucoup sont
  désactivées par défaut. Une faille repérée sort en avertissement à `dotnet build` (pas en erreur : la CI n'échoue pas).
  Seulement le projet du site, pas celui des tests.
- Premier passage : 3 avertissements, tous CA5394 (`Random`) dans `HideSeekDraw` ; écartés par un `[SuppressMessage]`
  justifié sur la classe (tirage d'un jeu, `Random` passé en paramètre pour fixer la graine dans les tests). Un nouveau
  `Random` dans un autre jeu redonnera CA5394 : même exception, avec justification, si rien de secret n'en dépend.
- Vérifier sans rien modifier : `dotnet build ... --no-incremental` (les analyseurs ne tournent pas sur une compilation
  incrémentale à jour) ; filtrer `warning CA[235]`.

## Dépendances (SCA)

- NuGet Audit actif sans réglage : `dotnet msbuild MonsutaPotaru/MonsutaPotaru.csproj -getProperty:NuGetAuditMode`
  renvoie `all` (dépendances transitives comprises, défaut du SDK 10), `NuGetAuditLevel` = `low`. Avertissements
  `NU1901`–`NU1904` à la restauration.
- Liste à la demande : `dotnet package list --project MonsutaPotaru.sln --vulnerable --include-transitive` (et
  `--deprecated`). Le 2026-11-26 : aucun paquet vulnérable ; `xunit` 2.9.3 marqué « Legacy » (remplaçant : `xunit.v3`).
- Showdown : `npm audit --omit=dev` dans `showdown/` (0 vulnérabilité le 2026-11-26).
- StrykerJS (`outils/stryker-js`, outil local, jamais sur le serveur) : 0 vulnérabilité le 2026-12-21. Stryker 10.2.0
  demande encore des versions vulnérables de `minimatch`, `glob` et `qs` : `overrides` de `package.json` les force. À
  retirer quand Stryker les aura mises à jour ; essai après un changement : `outils\stryker-js.cmd --mutate <fichier>:1-60`.
- **Alertes Dependabot** (2026-12-21) : ne voient que les fichiers du dépôt, pas les dépendances transitives de NuGet.
  Garder aussi NuGet Audit : il a trouvé seul `Microsoft.Extensions.Validation` 10.0.13, amené par bunit 2.15.2 (version
  fixée dans le `.csproj` des tests, à retirer quand bunit en demandera une plus récente).
- **Failles d'ASP.NET Core** (CVE-2026-136568 et CVE-2026-136581, déni de service, corrigées en 10.0.16) : paquets NuGet
  **et** moteur de l'image Docker (`docker compose build --pull`, voir `ci-cd.md`).
- Images Docker (`sdk:10.0`, `aspnet:10.0`, `node:22-bookworm-slim`) : pas encore analysées (Trivy, par exemple).

## Scan dynamique (ZAP) et en-têtes

- Pas encore fait. Uniquement sur l'instance de test locale (`docs/claude/navigateur.md`), jamais sur la production sans
  l'accord de l'utilisateur ; ni Java ni Docker installés le 2026-11-26.
- L'utilisateur a refusé les scans publics de la production (securityheaders.com, Observatory, SSL Labs) : en-têtes à
  vérifier sur l'instance de test (`SecurityHeaders.cs`).

## Audit du code par Claude

- Plugin retenu : « Claude Security » (Anthropic, annuaire des plugins), installé par l'utilisateur.
- Lancé par `/claude-security` (menu : scanner le code, scanner des changements, trier, proposer des correctifs). Scan du
  2026-12-02 sur `MonsutaPotaru` (effort `medium`, 393 fichiers) : 34 failles vérifiées, 14 moyennes, 20 faibles. Rapport
  dans `CLAUDE-SECURITY-<date>/` à la racine (ignoré par Git grâce à son `.gitignore`). Coûteux (75 chercheurs, des heures
  avec les reprises) : un scan arrêté reprend par `/claude-security continue the scan`, dans la même session, sans
  changer de commit.
- **Corrigées** (14 moyennes, une par test qui les reproduit) : fichiers NBT piégés (`minecraft.md`), nombre de sauvegardes par
  compte et nombre de copies de sécurité limité par sauvegarde (`collection.md`, « Sauvegardes stockées »), appels par minute limités sur
  l'API 3DS, copies écrites hors des transactions et second clic ignoré (`Bank.razor`, `Saves.razor`), blocage de
  connexion en SQL (`AccountService.CheckPasswordAsync`), combats : annulation pendant le lancement du simulateur,
  100 combats au plus, égalité au tour 300 (`combats.md`), colonnes bornées par le serveur (`Collection.razor`,
  `CollectionPicker.razor`).
- **Corrigées aussi** (les 20 faibles, 2026-12-02, chacune par un test qui la reproduit) : Pokémon remplacé pendant un
  échange (empreinte complète), validation liée à l'offre vue, œufs sans image d'espèce (`multijoueurs.md`) ;
  redirection `ReturnUrl=//…`, adresse révélée (5 changements par heure, connexion ratée d'au moins 1 s), pseudos à
  alphabets mélangés, dernier administrateur et « Test » hors production, 3DS déliées au changement de mot de passe ou
  d'adresse (`comptes.md`) ; visibilité et amitié revérifiées (collection, parc, combats, échanges, échecs) ; pré-rendu
  qui faisait quitter une partie (`multijoueurs.md`) ; annulation des échecs sous les deux verrous (`echecs.md`) ;
  emplacements 3DS plafonnés, noms et clés nettoyés avant les journaux (`synchronisation-3ds.md`) ; partie accaparée
  par un autre compte : onglet « Sauvegardes » de l'administration (`comptes.md`, « Administration »).
- **Scan du 2026-12-21** (même périmètre, 42 failles : 22 moyennes, 20 faibles ; numéros du rapport
  `CLAUDE-SECURITY-20261221-223053`). Corrigées le 2026-12-22, chacune par un test qui la reproduit : F4 (nom qui n'est pas
  de l'Unicode valide : `noms-interdits.md`), F5 (Zarbi d'une lettre inexistante) et F20 (objet de la 2G hors de la liste :
  `collection.md`), F6 (menu fermé ouvert par une adresse codée) et F23 (`ReturnUrl=https://site///hôte` : `comptes.md`),
  F19 (boîte qui n'existe pas) et F25 (œuf trouvé par son espèce : `collection.md`), F27 (fiche d'un Pokémon caché, au
  parc : `parc.md`), F2 (monde Minecraft au second PC caché : `minecraft.md`) et F12, avec F50, F51 et F56 (action envoyée
  pendant la validation de « Transfert », Pokémon en double : `collection.md`), F1 (envois refusés gardés sans limite), F3
  avec F43 (copies de sécurité d'un compte) et F16 (analyse faite avant les refus rapides, envois sans limite :
  `collection.md`), F10 (limite de l'API 3DS contournée) et F15 (consoles reliées sans limite : `synchronisation-3ds.md`),
  F8, F11, F17 et F18 (fichiers d'un monde Minecraft qui épuisent la mémoire ou le processeur : `minecraft.md`, « Plafonds de
  lecture »), F9, F14, F21, F22 et F39 (pages qui relisaient toutes les sauvegardes du compte : « Fichiers des sauvegardes » dans
  les règles en bref), F7 (lien des mails d'après la requête), F24, F28, F31 et F37 (anciennes connexions et pages ouvertes
  gardées 30 minutes), F26 (adresse prise révélée), F30 (pseudo imitant celui d'un autre) et F38 (partie accaparée : signalée à
  l'administration) : `comptes.md` ; F34 et F40 (export : pseudos cachés, archives gardées sur le disque : `comptes.md`), F13, F29
  et F35 (souvenirs des transferts d'un autre joueur), F36 (Pokémon donné puis ramené par une vieille copie :
  `collection.md`), F32 (caractères de contrôle au journal : `InventoryService.TransferSide.Label`), F33 (blocage deviné par le
  message : `multijoueurs.md`), F41 (living dex d'un autre revérifié à chaque fiche : `multijoueurs.md`), F42 (simulateur
  bloqué : `combats.md`). Les 42 sont corrigées.
- Piège des tests : les échecs de connexion s'écrivent en SQL, l'utilisateur chargé par `UserManager` dans le même
  contexte reste ancien ; un test les relit avec un nouveau contexte (`AccountServiceTests`).

## Sécurité du site : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

- **Connexion et inscription** : voir « Comptes » (blocage après 5 échecs, limites par adresse IP).
- **En-têtes de toutes les réponses** (`SecurityHeaders.cs`, branché au début de `Program.cs`, fichiers statiques et API
  compris) : `X-Content-Type-Options: nosniff`, `Referrer-Policy: same-origin`, et une **politique de contenu (CSP)
  stricte** qui n'accepte que le site : scripts, images (plus les icônes `data:` du CSS), connexions (dont le WebSocket de
  Blazor), formulaires ; ni plugin, ni page du site dans le cadre d'un autre site. Les styles écrits dans la page restent
  permis (Blazor en écrit). La CSP que Blazor ajoute de lui-même est retirée (`ContentSecurityFrameAncestorsPolicy`) : la
  nôtre la contient. En `Development` seulement, les scripts de rechargement de Visual Studio (`localhost:*`) sont permis.
  Tant que le site est en bêta (`BETA` du `.env`), s'y ajoute `X-Robots-Tag: noindex, nofollow` (pas de référencement).
- **Aucun script écrit dans la page** : la CSP ne l'exécuterait pas. Les scripts du site sont dans `wwwroot/js` :
  `app.js` (chargé dans le `<head>` d'`App.razor` : images de remplacement, téléchargement, largeur d'écran, grille de
  l'inventaire, glisser-déposer, fermeture du menu sur téléphone), `parc.js` (qui importe `parc-modele.js`) et
  `transfert-objets.js` (modules chargés par leur page). Pas de `onerror` / `onclick` dans le
  HTML : une image absente prend `data-remplacement="images/…/inconnu.png"` (ou `data-cacher-si-absente`), un seul
  écouteur d'`app.js` s'en charge. Pas d'`<ImportMap />` (script écrit dans la page) : `parc.js` est chargé par son
  chemin, et charge Phaser par le sien (`wwwroot/lib/phaser`, servi par le site). Test
  `SecurityHeadersTests.Pages_HaveNoInlineScript`.
- **Limites par compte** (`AccountLimiter`, `StoredSaveService`, `BankService`, `SyncService`) : toute action d'un joueur qui
  écrit un fichier, garde une ligne ou fait calculer longtemps a un plafond, compté par compte reconnu et jamais d'après une
  valeur qu'il choisit (partie, jeton tel que reçu, nouvelle console).
- **Fichiers des sauvegardes** : une page qui montre **toutes** les sauvegardes d'un compte ne lit jamais leurs fichiers
  elle-même (50 fichiers, jusqu'à 8 Mo chacun). Elle passe par `SaveSummaryCache` (singleton) : `SummaryAsync` (empreinte,
  famille d'échange, console, jeux du living dex et de la complétion), `FamiliesAsync`, `BagAsync` (sac et PC), `ProgressAsync`
  (progression d'une complétion), `ArrivalsAsync` et `GiftsAsync` (GTS : `multijoueurs.md`). Un fichier est lu une fois par
  `StoredSave.Version` pour chacune de ces questions, un seul à la fois sur tout le site ; nombre de réponses gardées
  plafonné (`Max…` ; quelques dizaines de Mo au plus). Utilisé par les échanges, la GTS, les living dex à créer, les
  complétions (liste, création, statistiques), l'inventaire et la liste de la 3DS. Pas de colonnes en base, exprès : elles deviendraient fausses dès que le code lit
  les fichiers autrement (nouvelle catégorie d'objets, nouveau living dex, PKHeX mis à jour) ; la mémoire repart de zéro à
  chaque démarrage. Donc **toute écriture de `Data` ou de `FileName` augmente `Version`**, dans un test aussi (sinon
  l'ancien résumé reste). Piège : `ToDictionaryAsync(s => s.Id, s => s.Version)` charge les lignes entières, fichiers
  compris ; toujours `Select` d'abord. Tests : `SaveSummaryCacheTests` (compte les lectures de fichiers avec
  `TestDatabase.ReadRecorder`).
- **Fichiers envoyés** : 8 Mo au plus depuis le navigateur (« Mes sauvegardes » : `StoredSaveService.ReadUploadAsync`), 4 Mo depuis la 3DS (`SyncEndpoints.MaxSaveBytes`).
- **Ce que le navigateur envoie peut être trafiqué** (valeurs d'événements, arguments des méthodes appelées par
  JavaScript) : les services revérifient le compte, l'amitié (`TradeService.SavePairsAsync`) et la visibilité
  (`ParkService.GetMemberAsync`, `PlayerService.FindAsync`).

## Accès de secours au serveur (2026-12-21)

- SSH n'accepte que les clés (`securiser-serveur.sh`). Quatre lignes dans `authorized_keys` : clé habituelle de l'utilisateur,
  `cle-de-secours` (essayée le 2026-12-21, gardée hors du PC : **ne pas la retirer**), clé du déploiement, clé de la CI.
- Dernier recours : mode rescue d'OVH (coupe le site, pas encore essayé). Console KVM : QWERTY, sans copier-coller,
  jugée inutilisable par l'utilisateur ; ne pas la reproposer. Procédures : manuel d'installation.

## Fuite de données (2026-12-21)

- Procédure et registre des incidents : Google Doc privé, à part du registre des traitements (choix de l'utilisateur ; ne
  pas en écrire le lien ici, le dépôt est public). Repérer, couper, fermer la porte, évaluer, prévenir (CNIL sous 72 h,
  joueurs si le risque est élevé, par Gmail à la main), rouvrir, noter l'incident.
- `deploy/couper-site.sh`, sur le VPS : arrête Caddy et le site, puis range dans `~/incidents/<date>` les journaux (dont celui
  des visites, 6 mois au plus : `journal-visites.tgz`, copie du volume `caddy-journal` ; `ci-cd.md`, « Journal des visites »), une
  copie du volume, les clés SSH, les tâches cron, les copies de nuit (liens, pour échapper à la purge) et leurs
  empreintes. Une trace qui manque est signalée sans arrêter le reste. `--adresses` : adresses des joueurs, lues dans la
  dernière copie. `--rouvrir` : même version qu'avant.
- **Tant que `.site-coupe` existe** (racine du dossier du site), `sauvegarder.sh`, `cd.yml` et `publier.ps1` ne font rien :
  ils relanceraient le site, et une mise en ligne remplace le conteneur, donc efface son journal. Tout nouveau script qui
  démarre le site doit le vérifier aussi. Le journal des visites n'est purgé que par Caddy : arrêté, il n'efface rien ; ne pas
  ajouter de purge par cron sans vérifier `.site-coupe`. Une correction part après `rm ~/monsuta-potaru/.site-coupe`.
- Le message du déploiement refusé ne dit pas pourquoi le site est coupé : les journaux des Actions sont publics.
- Essayé le 2026-12-21, et le 2026-12-22 pour le journal des visites, avec un faux `docker` seulement (pas de Docker sur le poste) : à essayer une fois sur le VPS.
- Un changement du script, du volume ou des clés de connexion (`Data/keys`) se reporte dans la procédure.
