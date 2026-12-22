# CI/CD

`.github/workflows/ci.yml` et `cd.yml` (règles en bref en fin de fiche ; procédures : manuel d'installation), séparés :
- CI : tests sur Ubuntu à chaque push, avec l'analyse SonarCloud (organisation `ghalhyus`, clé `ghalhyus_monsuta-potaru`,
  secret `SONAR_TOKEN` ; pour information, jamais bloquante : `continue-on-error`). Réglages passés à
  `dotnet sonarscanner begin` (pas de `sonar-project.properties`) ; règles écartées pour `outils/**` par
  `sonar.issue.ignore.multicriteria` : `python:S2245` (aléatoire à graine fixe voulu) et `pythonsecurity:*` (chemins de
  la ligne de commande : scripts lancés à la main). Le reste (complexité...) se corrige dans le code.
- **Lire SonarCloud** (règle de `CLAUDE.md`) : projet public, API sans jeton, lue par Claude lui-même (`curl`) :
  - Problèmes ouverts d'un fichier ou d'un dossier : la clé du projet, deux-points, le chemin depuis la racine du dépôt
    dans `componentKeys` :
    `https://sonarcloud.io/api/issues/search?componentKeys=ghalhyus_monsuta-potaru:MonsutaPotaru/Components/Pages/HideSeek.razor&resolved=false&ps=500`
    (dans la réponse, `issues[]` : `rule`, `line`, `message`). Tout le projet : `componentKeys=ghalhyus_monsuta-potaru`.
  - Pièges vérifiés le 2026-11-26 : `files=`, `components=` et `inNewCodePeriod=true` sont ignorés sans erreur (les 95
    problèmes du projet reviennent) ; `directories=<chemin>` marche aussi, avec `componentKeys=<clé du projet>`.
  - Quel commit est analysé : `https://sonarcloud.io/api/project_analyses/search?project=ghalhyus_monsuta-potaru&ps=3`
    (`date`, `revision`). Si ce n'est pas le dernier commit poussé, l'analyse n'a pas encore tourné (ou l'étape a échoué
    sans faire échouer la CI : `continue-on-error`) : les problèmes lus datent d'avant.
  - Une refonte de `outils/generer-parc.py`, `generer-plage.py`, `generer-volcan.py` ou `parc_carte.py` se vérifie en
    comparant ses sorties avant/après (`cmp` : cartes et aperçus identiques octet pour octet, graine fixe).
- **Couverture** : objectif 70 % (environ 88 % fin 2026-11, 51 % avant les tests de pages), pour information (rien ne
  bloque). Chiffre de SonarCloud = (lignes couvertes + conditions couvertes) / (lignes + conditions), hors `Data/Migrations`,
  `outils`, `deploy` et les scripts de `wwwroot/js` sans tests (`SCRIPTS_SANS_TESTS` dans `ci.yml` : sinon comptés à
  0 %) ; `showdown/combat.js` y compte (51 lignes à 0 %, aucun test ne le mesure).
- **Couverture du JavaScript** (depuis le 2026-11-26) : `ParcJsTests` lance `node --test --experimental-test-coverage`
  sur `MonsutaPotaru.Tests/js/*.test.mjs`, couverture limitée à `wwwroot/js/parc-modele.js` (`--test-coverage-include`),
  écrite en LCOV dans `MonsutaPotaru.Tests/TestResults/parc-js.lcov` (chemins relatifs à la racine du dépôt), lue par
  `sonar.javascript.lcov.reportPaths`. Node.js 24 installé par `actions/setup-node` (22.12 au moins : modules ES
  détectés sans `package.json`, option `--test-coverage-include`). Un script de `wwwroot/js` qui reçoit des tests :
  l'ajouter à `--test-coverage-include` (`ParcJsTests`) et le retirer de `SCRIPTS_SANS_TESTS` ; un nouveau script sans
  tests : l'ajouter à `SCRIPTS_SANS_TESTS`. Les tests eux-mêmes (`MonsutaPotaru.Tests/js/**`) en sont exclus.
  Mesure par fichier : API `api/measures/component_tree?component=ghalhyus_monsuta-potaru&metricKeys=coverage,uncovered_lines,uncovered_conditions&qualifiers=FIL`
  (projet public, sans jeton). En local : `dotnet test ... --collect:"XPlat Code Coverage" -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=opencover`,
  puis compter `SequencePoint` (lignes) et `BranchPoint` (conditions) du `coverage.opencover.xml` avec la même formule.
  Pages Blazor : tests bUnit (`PageTestContext`) ; `Program.cs`, `SyncEndpoints`, pages du compte : `SiteFactory`.
- CD : bouton « Run workflow » de « CD » ; ne relance pas les tests, lit le résultat de la CI du commit (case « Forcer »
  pour passer outre) ; vérifie que `blazor.web.js` répond. Le commit se cherche dans les 100 dernières exécutions de
  `ci.yml` (liste sans filtre), **pas** avec `?head_sha=` ni `?branch=` : ces filtres passent par un index de GitHub
  qui peut avoir des heures de retard (2 décembre 2026 : « Aucune CI » alors que la CI avait réussi dix minutes avant).
  Un commit plus vieux que 100 exécutions donne « Aucune CI » : « Forcer », ou relancer la CI dessus.
  Dépôt renommé `Ghalhyus/Monsuta-Potaru` : l'ancienne adresse de l'API répond 301 (`curl -L`).
- **Images de base retéléchargées** à chaque déploiement (`docker compose build --pull`, `cd.yml` et `publier.ps1`, 2026-12-21) :
  les failles d'ASP.NET Core se corrigent dans le moteur de l'image `aspnet:10.0`, pas seulement dans les paquets NuGet.
  `caddy:2.11` n'est pas concernée (`docker compose pull caddy` à la main).
- Image construite **sur le VPS** à chaque déploiement : `cd.yml` et `publier.ps1` vident ensuite les images inutiles
  et le cache de construction de plus de 3 jours (`docker builder prune -f --filter until=72h`). Sans ce nettoyage, le
  cache montait à 20 Go (`docker system df`, ligne « Build Cache »).
- Le CLI `gh` n'est pas installé : l'utilisateur copie le message d'un échec.
- Les tests y tournent sous **Linux** (rappelé dans `CLAUDE.md`) : noms de fichiers sensibles à la casse, séparateur `/`,
  culture `fr-FR` par ICU.
- **Tests instables** (verts sur le PC, rouges de temps en temps en CI) : la CI est plus lente (machine partagée,
  couverture du code qui instrumente tout) et l'ordre des classes y change (xUnit les lance en parallèle). Règles :
  - Attentes bUnit : `DefaultWaitTimeout` vaut 15 s dans `PageTestContext` (1 s chez bUnit). Ne pas redescendre ;
    une attente plus longue se donne en argument (`BattlesPageTests.Long`).
  - Pages qui se redessinent seules (minuterie de Combats, Échecs, Cache-cache ; fil du simulateur) : tout clic ou
    changement de valeur passe par `Click`, `ClickOn`, `ChangeOn`, `InputOn` (`PageTestExtensions`), qui trouvent
    l'élément et agissent d'un seul tenant. Jamais `Find(...).ClickAsync(...)` : la page peut se redessiner entre les
    deux (« There is no event handler with ID … »).
  - État statique (`PokemonSprites`, `ParkHabitats`) : chargé une fois pour tous au démarrage (`TestAssemblySetup`), pour
    qu'un test ne dépende pas de l'ordre des classes. Un nouvel état statique chargé au démarrage du site s'y ajoute.
  - Base de test : une seule connexion SQLite (`TestDatabase`), que deux fils ne doivent pas utiliser en même temps.
    Un service qui écrit en arrière-plan se guette par un signal (`BattleHubTests.SignalingFactory`), jamais en lisant
    la base pendant qu'il écrit.
  - Hasard : graine fixe (`new Random(1)`, `BattleHub(..., seed:)`), ou un scénario qui marche quel que soit le tirage
    (voir `combats.md`, « Tests »). Heure : l'horloge manuelle des tests des hubs (`ManualTime : TimeProvider`) plutôt
    que l'horloge réelle.
  - Pour reproduire en local : lancer la suite sur un ou deux cœurs, avec la couverture, plusieurs fois de suite
    (`start "" /affinity 1 /wait /b dotnet test ... --collect:"XPlat Code Coverage"` dans `cmd`).
- **Qualité des tests**, outils locaux de `dotnet-tools.json` (racine ; `dotnet tool restore` sur un autre poste), lancés à
  la main, hors CI (rapports ignorés par Git). **Suivi dans `docs/qualite-tests.md`**, tenu par `outils\qualite-tests.cmd` :
  - `crap` fait tout ce qui suit pour ReportGenerator (suite dans `%TEMP%\monsuta-potaru-qualite`, `.trx` gardé pour
    nommer un test en échec), réécrit les tableaux CRAP, ajoute une ligne à l'historique et range la file d'attente. Les
    critères (« à risque », « grandes méthodes bien couvertes ») sont en tête du script et du suivi : les changer aux deux
    endroits.
  - `mutants <...\StrykerOutput\<date>\reports\mutation-report.json>` après une passe de Stryker lancée avec le
    reporter `json` (`"reporters": ["json", "html", "progress"]` dans `stryker-config.json`) : une ligne par fichier muté,
    filtre des tests lu dans le `stryker-config.json` de la passe (ou `-Tests <filtre>`), survivants et non couverts
    affichés dans la console (ligne, mutateur, remplacement). Il ne remplit pas la colonne « Notes » : y écrire à la main
    les survivants laissés exprès et les mutants équivalents (le détail va dans la fiche du sujet).
  - Un filtre avec « | » (`A|B`) ne passe pas par le `.cmd` (cmd le prend pour un tube) : laisser le script le lire
    dans le `stryker-config.json` de la passe (rapport laissé dans le `StrykerOutput` de la copie), ou appeler
    `powershell -ExecutionPolicy Bypass -File outils\qualite-tests.ps1 mutants <rapport> -Tests "A|B"`. Une ligne n'est
    un doublon que si la date, le fichier, l'empreinte **et** les comptes sont les mêmes (une passe après de nouveaux
    tests garde l'empreinte du code muté).
  - **Deux passes par fichier** : une avant, une après les tests ajoutés. Entre les deux, vérifier dans le code que
    chaque test échouerait vraiment avec le mutant visé (un autre contrôle plus loin peut refuser quand même : GTS,
    offre revérifiée au moment de la prendre).
  - Le statut de la file d'attente compare l'empreinte du fichier (SHA-256, LF) à celle de la dernière passe : un fichier
    modifié depuis repasse « à refaire ». Prendre le suivant dans la file pour une séance de mutation.
  - Seul le contenu entre balises `<!-- <nom>:debut -->` / `<!-- <nom>:fin -->` est réécrit. Une ligne des résultats
    s'ajoute à la fin du tableau (la dernière ligne d'un fichier donne son statut) ; ne pas les trier.
  - **ReportGenerator** : score CRAP de chaque méthode (complexité² × (1 − couverture)³ + complexité ; à garder sous
    30, viser 10). Il ne le calcule que d'après le format **Cobertura** (celui de coverlet par défaut : la couverture
    ci-dessus sans `Format=opencover` ; l'OpenCover de coverlet n'a pas le score) :
    `dotnet test ... --collect:"XPlat Code Coverage" --results-directory <dossier>`, puis
    `dotnet reportgenerator "-reports:<dossier>/**/coverage.cobertura.xml" -targetdir:coveragereport -reporttypes:Html "-classfilters:-System.Text.RegularExpressions.Generated*"`
    (le filtre écarte le code généré des `[GeneratedRegex]`), puis `coveragereport/index.html`, bloc « Risk Hotspots »
    (les 20 pires). Une méthode toute couverte a un score égal à sa complexité : un grand `switch` de données
    (`Ribbons.Has`, `LivingDexGames.Name`) y figure sans être un risque ; regarder celles dont le score dépasse nettement la
    complexité (peu couvertes : `BattleView.EndText` 480 pour 90 fin 2026-11).
  - **Stryker.NET** (test de mutation : il modifie le code, un mutant « survivant » est un changement qu'aucun test ne
    voit) : une passe sur tout le site prendrait des heures, viser un fichier ou un dossier. Le lancer dans une **copie**
    du dépôt (il compile dans `bin`, verrouillé par l'appli lancée), depuis `MonsutaPotaru.Tests` :
    `dotnet stryker --project MonsutaPotaru.csproj --mutate "**/Services/CollectionCapacity.cs" --reporter html --reporter progress`,
    rapport dans `StrykerOutput/<date>/reports/mutation-report.html`. Compter 7 à 8 min pour un petit fichier : il
    compile tout le site avec ses mutants (environ 16 400) et lance une fois toute la suite pour savoir quel test couvre
    quoi, avant de n'essayer que les mutants du fichier visé. Les avertissements « Safe Mode! … compile error » sont
    normaux (mutants qui ne compilent pas, écartés). Essai du 2026-11-25 sur `CollectionCapacity.cs` : 37 mutants,
    score de 67,5 % (10 survivants, 3 non couverts : `IsFull`, `Exceeds` quand le total ne change pas, message de
    `SaveFullMessage` pour une nouvelle version d'une sauvegarde déjà stockée).
    Sans `showdown/node_modules`, la passe initiale de toute la suite échoue (combats) : limiter les tests à ceux du sujet
    par un `stryker-config.json` dans `MonsutaPotaru.Tests` de la copie (`"mutate": [...]`, `"test-case-filter":
    "FullyQualifiedName~MonsutaPotaru.Tests.Park"`), plus rapide aussi. Essai du 2026-11-26 sur les trois services du parc :
    voir `parc.md`, « Tester » ; sur l'inventaire : `inventaire.md`, « Tester ».
  - Copie : `robocopy <dossier> <copie>\<dossier> /E /XD bin obj TestResults StrykerOutput backups /XF app.db*` pour
    `MonsutaPotaru`, `MonsutaPotaru.Tests` et `showdown`, plus `MonsutaPotaru.sln` et `dotnet-tools.json`. Sans
    `backups` et `app.db*` : ce sont les données des joueurs, et leurs chemins dépassent 260 caractères (`Remove-Item`
    ne les efface plus ; `robocopy <dossier vide> <copie> /MIR` le peut). Avec un `test-case-filter` étroit, une passe
    sur un petit fichier prend 2 min (`CollectionCapacity`, 2026-11-28).
  - **Vérifier le filtre dans les premières minutes** : le journal dit « N mutants got status Ignored. Reason: Removed by
    mutate filter » puis « N total mutants will be tested » (environ 600 pour deux fichiers). Sans `stryker-config.json`
    (vu le 2026-11-26 : fichier pas écrit), Stryker part sans erreur sur tout le site (près de 12 000 mutants, des heures) :
    l'arrêter. La barre de progression ne s'écrit pas dans un journal redirigé.
  - **Champs statiques** (`static readonly` initialisé par une liste, `GameInfo.GetStrings`) : Stryker.NET les compte
    « survivants » même quand un test les verrait, le champ étant initialisé avant que le mutant soit activé (vu le
    2026-11-28 : 48 chaînes de `LivingDexGames.All`). Les vérifier à la main dans la copie (une valeur remplacée, le test
    lancé), puis le noter dans le suivi. Même piège, en pire, pour un **`Lazy` statique** (`GlobalLivingDex`, 2026-11-29) :
    calculé une fois par processus de tests, il n'est tué que si le calcul tombe pendant le mutant, ce qui change avec
    l'ordre des tests. Le score peut alors **baisser** après des tests ajoutés : comparer les deux rapports mutant par
    mutant (ligne, colonne, mutateur) et vérifier ces mutants-là à la main. Un script qui remplace un texte, lance les tests
    du sujet et remet le fichier (`filecmp`) en passe une quinzaine en 2 min ; ne compter un mutant comme tué que si le
    bilan des tests est affiché (« échec : N »), pas sur une erreur de compilation.
  - Des `Timeout` sur des lignes sans effet (journalisation, textes) viennent de la machine (seuil calculé sur la première
    passe de tests) : Stryker les compte comme tués. Comparer avec une passe précédente, mutant par mutant (fichier, ligne,
    colonne, mutation), avant de croire à un progrès.
  - **StrykerJS** (`outils\stryker-js.cmd`, paquets dans `outils/stryker-js`, installés par
    `npm ci --ignore-scripts --prefix outils\stryker-js`) : seul `parc-modele.js` a des tests sans navigateur, c'est donc
    le seul fichier muté. Pas de `package.json` à la racine : il changerait la lecture de `parc-modele.js` par Node
    (module détecté sans réglage) et le contexte Docker. Lanceur `tap` : `node:test` écrit du TAP quand sa sortie n'est
    pas un terminal. Copie de travail réduite par `ignorePatterns` (module, cartes, tests) ; elle travaille sur une copie,
    pas en place, et n'a pas besoin d'une copie du dépôt. Rapport dans `StrykerOutput/js/`, à reporter avec
    `outils\qualite-tests.cmd mutants StrykerOutput\js\mutation-report.json -Tests "parc-modele.test.mjs (node:test)"`.
    Passe du 2026-11-28 : 781 mutants en 19 min (un lancement de Node par mutant), 75,9 %, 184 survivants (surtout
    conditions, calculs et comparaisons des cases et des liquides), 72 timeouts (boucles devenues infinies, comptés
    tués). Le lanceur `tap` voit le fichier de test comme **un seul test** : le rapport ne dit pas quel test tue quel
    mutant.
  - Les doublons sont mesurés par SonarCloud (onglet « Duplications »).
  - Les outils de ub-mode (crapper, dryer, mutator, de Robert C. Martin) ne lisent pas le C# : ceux-ci les remplacent.
- Un nouveau fichier nécessaire au déploiement s'ajoute à l'archive des deux côtés (`publier.ps1` et le workflow ; rappelé
  dans `CLAUDE.md`).
- **Accès SSH de GitHub** : la clé `github-actions-*` du VPS est bridée par `restrict` (`deploy/securiser-serveur.sh`) :
  pas de terminal, ni de redirection de ports ou d'agent. `scp`, `ssh ... 'commande'` et `ssh ... "bash -s" <<'SCRIPT'`
  marchent ; une étape qui aurait besoin d'un terminal (`ssh -t`) ou d'un tunnel (`ssh -L`) échouerait. fail2ban
  ne bannit que les échecs : les machines de GitHub (adresses Azure et AWS, liste dans `https://api.github.com/meta`,
  clé `actions`) ne sont pas touchées. Piège de Debian 13 : messages signés `sshd-session`, que le filtre livré
  ignore (`_daemon` élargi dans `filter.d/sshd.local`) ; le script vérifie avec `fail2ban-regex` sur la dernière
  demi-heure du journal. Contrôle des connexions par Claude : clé de l'utilisateur à phrase de passe,
  donc lancé dans son terminal (`run_in_terminal`, avec `powershell -ExecutionPolicy Bypass -File` pour un `.ps1`).

## Mise en ligne et CI/CD : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Les procédures (première installation du VPS, mises à jour, mise en place de GitHub Actions et de SonarCloud, images
du serveur, sauvegardes et restauration, changement de nom du serveur, dépannage) sont dans le
[manuel d'installation](https://docs.google.com/document/d/1vrvXbFxRnPeTgk321qsX3Q9WquFrj9aPoHCldwHL4wI/edit). Ici, seulement ce que le code doit respecter.

Sur un VPS Ubuntu / Debian, avec Docker : l'application tourne derrière **Caddy** (HTTPS par Let's Encrypt). Les
données (base, copies de sécurité, clés de connexion `Data/keys`) sont dans le volume `monsuta-potaru_monsuta-potaru-data` ;
les images, hors du dépôt et de la publication, dans `~/monsuta-potaru-images` sur le VPS, monté en lecture seule sur
`wwwroot/images` et servi depuis le disque (`Program.cs` : `MapStaticAssets` ne connaît que les fichiers présents à la
compilation). Les migrations de la base s'appliquent au démarrage.

| Fichier | Rôle |
|---|---|
| `Dockerfile` | Image de l'application |
| `docker-compose.yml` | Application + Caddy, volume de données `monsuta-potaru_monsuta-potaru-data`, journal des visites `monsuta-potaru_caddy-journal` |
| `Caddyfile` | Réglages de Caddy (le domaine vient de `.env`) : compression des réponses, journal des visites (volume `caddy-journal`, 6 mois au plus ; voir « Journal des visites » ci-dessous) ; Caddy redémarre au déploiement s'il a changé |
| `.env.example` | Modèle des réglages : `DOMAIN`, `INVITE_CODE` (code de départ) et `ADMIN_PSEUDO` (premier administrateur) ; le vrai `.env` est créé sur le serveur |
| `deploy/publier.cmd` (`publier.ps1`) | Depuis Windows : envoie le code sur le VPS et le met à jour |
| `deploy/installer-serveur.sh` | Sur le VPS, une seule fois : pare-feu, sécurisation de SSH, Docker, `.env`, sauvegarde nocturne, démarrage |
| `deploy/securiser-serveur.sh` | Sur le VPS (lancé par `installer-serveur.sh`, relançable) : fail2ban pour SSH (5 échecs en 10 min : banni 1 h, plus à chaque récidive, une semaine au plus), SSH réservé à l'utilisateur courant (3 essais, 1 min pour s'identifier, sans X11), clé de GitHub bridée (`restrict`) ; adresse bannie par erreur : manuel d'installation, « En cas de problème » |
| `deploy/cle-ci.cmd` (`cle-ci.ps1`) | Depuis Windows : crée la clé SSH de la CI, bridée à la lecture des images, et la donne par le presse-papiers |
| `deploy/sauvegarder.sh` | Sauvegarde du volume de données (lancée chaque nuit par cron, gardée 14 jours) |
| `deploy/couper-site.sh` | Sur le VPS, en cas de fuite de données : coupe le site et range les traces dans `~/incidents` (`--adresses`, `--rouvrir` ; voir `securite.md`) |
| `deploy/changer-domaine.sh` | Sur le VPS : change l'adresse du site (`DOMAIN` du `.env`), et redémarre Caddy et le site, avec retour à l'ancienne si le HTTPS échoue (voir « Nom de domaine ») |
| `deploy/renommer-serveur.cmd` (`.ps1`, `.sh`) | Une seule fois : passage du serveur de « PokeBank » à « Monsuta Potaru » (voir « Migrations » du manuel d'installation) |
| `.github/workflows/ci.yml` | GitHub Actions, CI : tests à chaque push, et analyse SonarCloud (voir plus bas) |
| `.github/workflows/cd.yml` | GitHub Actions, CD : déploiement par un bouton, après lecture du résultat de la CI (voir plus bas) |

- **Journal des visites** (2026-12-22, `Caddyfile`) : `/var/log/caddy/acces.log` dans le volume `caddy-journal`, donc gardé
  quand le conteneur est recréé, et hors de la sauvegarde nocturne. **6 mois au plus**, durée écrite dans
  « Confidentialité » : la changer là aussi (et dans le registre des traitements).
  - `roll_keep_for` n'efface que les fichiers déjà fermés : `roll_at 00:00` (heure UTC) en ferme un par jour, même sans
    visite. Il demande **Caddy 2.11** : une version d'avant refuserait de démarrer, d'où l'image `caddy:2.11`.
  - 175 jours, pas 180 : un fichier est daté de sa fermeture, et la purge passe une fois par jour (et au démarrage).
  - Taille de sécurité : 300 fichiers de 20 Mo, compressés une fois fermés. Au-delà, les plus anciens partent avant 6 mois.
  - `include http` y met aussi les erreurs (502...), qui portent l'adresse IP : `docker compose logs caddy` ne garde que les
    certificats et le démarrage. Les journaux Docker n'ont pas de durée (3 × 10 Mo) : n'y envoyer aucune adresse IP de
    visiteur. Celui du site n'en contient pas (vérifié dans le code le 2026-12-22), mais des identifiants de comptes.
  - Lire : `docker compose exec caddy tail -n 50 /var/log/caddy/acces.log` ; jours passés : `zcat` sur les `.gz` du dossier.
  - Changer ces réglages demande un redémarrage de Caddy (un rechargement ne suffit pas) : le déploiement le fait.
  - Vérifier sans Docker : `caddy validate` et `caddy run` avec le `caddy.exe` de la même version ; `validate` crée le
    dossier du journal (`C:\var\log\caddy` sous Windows).
- **Un nouveau fichier nécessaire au déploiement** s'ajoute à l'archive des deux côtés : `publier.ps1` et `cd.yml`.
- **Dossiers de code vidés avant l'extraction** sur le VPS (`MonsutaPotaru`, `deploy`, `outils`, `showdown`), des deux
  côtés : `tar -x` écrit par-dessus sans retirer les fichiers supprimés du dépôt, et Docker les compilait encore
  (3 décembre 2026 : `ItemTransferDialog.razor`, retiré par la refonte de l'inventaire, cassait le déploiement). Rien
  d'autre n'y vit : données dans le volume Docker, images dans `~/monsuta-potaru-images`, `.env` à la racine. Un dossier
  ajouté à l'archive s'ajoute aussi à cette liste.
- **CI** (`ci.yml`) : tests à chaque push sur une machine Ubuntu propre (un fichier oublié dans un commit s'y voit), images
  copiées du VPS. Linux distingue majuscules et minuscules dans les noms de fichiers, Windows non.
- **SonarCloud** (organisation `ghalhyus`, clé `ghalhyus_monsuta-potaru`), dans le même job : analyse pendant la
  compilation des tests (`dotnet-sonarscanner`), couverture coverlet (OpenCover) et celle de `parc-modele.js` en LCOV
  (écrite par `ParcJsTests`). Exclus : `Data/Migrations`, `wwwroot/lib`, `wwwroot/images` ; pas de couverture comptée pour
  `outils`, `deploy` et les scripts de `wwwroot/js` sans tests (liste `SCRIPTS_SANS_TESTS` de `ci.yml`). Pour information
  seulement : un échec de l'analyse laisse la CI verte et ne bloque pas le déploiement. Détails : `docs/claude/ci-cd.md`.
- **CD** (`cd.yml`) : ne relance pas les tests, lit le résultat de la CI du commit ; vérifie à la fin que
  `_framework/blazor.web.js` répond. Le dépôt et ses journaux d'Actions sont publics : jamais de secret ni de journal du
  site dans ce qu'ils affichent.
- **Réglages de GitHub** (faits le 2026-12-21, hors du dépôt : rien ne les refait) : ruleset « Protection de main » (ni
  suppression ni push forcé ; push direct permis, pas de pull request exigée) ; environnement `production` : `main`
  seulement et approbation du propriétaire (« Run workflow », puis « Review deployments » ; « Prevent self-review »
  décoché, il est seul) ; alertes Dependabot sans pull requests automatiques ; détection des secrets et push protection.
  Lecture sans jeton : API `/rules/branches/main` et `/environments`.
- **Deux clés SSH** (2026-12-21) : `ci.yml` tourne sur toutes les branches sans approbation, il ne doit pas avoir la clé du
  déploiement.
  - CI : secret du dépôt `VPS_IMAGES_SSH_KEY`, clé `github-ci-images` créée par `deploy/cle-ci.cmd` (`restrict` et
    `command=` : le serveur renvoie toujours l'archive des images, quoi qu'on demande). Relancer le script la remplace.
  - CD : `VPS_SSH_KEY`, secret de l'**environnement `production`** seulement, jamais du dépôt.
  - `VPS_HOST`, `VPS_USER`, `VPS_KNOWN_HOSTS` restent dans le dépôt (les deux s'en servent).
  - Une étape de la CI qui voudrait autre chose du serveur que les images échouera : c'est voulu.
- Réglages : variables d'environnement (`Bank__InviteCode`, `Bank__AdminPseudo`, `ConnectionStrings__DefaultConnection`,
  `Bank__BackupPath`, `Bank__KeysPath`), jamais de secret dans `appsettings.json`.

## Nom de domaine

- L'adresse n'est écrite nulle part dans le code : `DOMAIN` du `.env` (Caddy, certificats, et `Bank__Domain` du site :
  liens des mails, premier nom). **`DOMAIN` vide : aucun mail avec un lien ne part**. Ne jamais l'écrire en dur. Plusieurs noms : séparés par « , ».
- **Adresse du site : `monsuta-potaru.fr`** (et `www`), depuis la bascule du 2026-12-22 ; avant, `ghalhyus.fr`. DNS chez OVH
  (A de `@` et `www` vers le VPS). Pour en changer, sur le VPS : `bash ~/monsuta-potaru/deploy/changer-domaine.sh <noms>`.
- **Un autre site utilise les certificats de ce Caddy** : le jeu « Le Lutin et le Paresseux » (autre dépôt, port 9000 du même
  VPS) partage le volume `monsuta-potaru_caddy-data`. Le 2026-12-22, il est encore sur `ghalhyus.fr:9000`, dont le certificat
  expire le 2027-03-12 : son renouvellement n'est plus garanti depuis la bascule. Ne pas supprimer ce volume.
- `changer-domaine.sh` refuse un nom qui ne pointe pas vers le serveur (un certificat demandé trop tôt échoue, et Let's
  Encrypt limite les échecs) ou un site coupé ; il attend 3 minutes le HTTPS de chaque nom, sinon remet l'ancienne adresse.
- **Pas de redirection** depuis l'ancienne adresse (choix de l'utilisateur) : favoris et liens des mails déjà envoyés
  cassés ; chacun se reconnecte (cookies liés au nom). GitHub et SSH passent par l'IP : rien à changer.
- 3DS : PokeBank Sync ne suit pas les redirections et garde l'adresse dans `sdmc:/3ds/PokeBankSync/config.ini` (`site=`) ;
  la changer suffit, le jeton reste valable.
