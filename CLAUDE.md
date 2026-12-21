# Notes pour Claude

Monsuta Potaru (anciennement PokeBank) : banque Pokémon en ligne, en bêta sur invitation (ASP.NET Core 10, Blazor Server, EF Core + SQLite,
Identity, PKHeX.Core, xUnit). « Monsuta Potaru » affiché, `MonsutaPotaru` dans le code, `monsuta-potaru` sur le serveur
(dossiers, service, volumes Docker). Restent « PokeBank » exprès : le homebrew 3DS **PokeBank Sync** (autre dépôt, à
renommer plus tard) et `SetApplicationName("PokeBank")` (le changer déconnecte tout le monde).

Le `README.md` ne garde que l'essentiel (présentation, liens vers les trois manuels, stack, jeux testés, démarrage
rapide, licence, crédits). Les règles que le code doit respecter sont dans les **fiches par sujet** (`docs/claude/`,
tableau plus bas : chacune finit par ses « règles en bref »), l'organisation des fichiers dans
`docs/claude/organisation.md`. Ce fichier ne garde que ce que les fiches ne disent pas.

Le mode d'emploi pour les joueurs est le **guide du joueur**, un Google Doc
(`1cCz7BaDp5PWYgcoyKmB7m63tj9R6L9jGBg1o5HDLijM`, un chapitre par menu du site, tutoiement, aucun détail technique).
Les procédures d'installation sont dans le **manuel d'installation**, un autre Google Doc
(`1vrvXbFxRnPeTgk321qsX3Q9WquFrj9aPoHCldwHL4wI`) : poste de développement, première installation du VPS, mises à jour,
mise en place de GitHub Actions et SonarCloud, images du serveur, sauvegardes et restauration, migrations du serveur,
dépannage. Même mise en forme que le guide (titres H1 sombres, H2 orange, Lato, encadrés orange pour les mises en
garde), commandes dans des blocs gris en Roboto Mono.
Le fonctionnement du code, pour un humain, est dans le **manuel du développeur**, un troisième Google Doc
(`1n5xNza_Fi3ro0ZiME_kAl4SRnpCJ-AP8s6Qk4X8ToCI`, même mise en forme, tutoiement) : vue d'ensemble, règles communes,
tests, un chapitre par sujet (règles en bref et « Où est le code »), mise en ligne et CI/CD. Il reprend les règles des
fiches en phrases courtes ; ne pas le lire pour travailler (les fiches suffisent), seulement pour le mettre à jour.
Les trois s'écrivent avec le connecteur Google Docs (`update_doc`) : lire d'abord la skill `google-workspace`. Sans le
connecteur dans la session, demander à l'utilisateur de le brancher.

## Fiches par sujet : lire celle du sujet avant d'y toucher

| Sujet | Fiche |
|---|---|
| Comptes, connexion, rôles, thèmes, pages du compte, mails du compte (Gmail : confirmation de l'adresse, mot de passe oublié, changement d'adresse), règlement à accepter et bêta, aides du site (toutes derrière un « ? »), tris par défaut (« Préférences »), menus (catalogue `SiteMenus`) et « Gestion des droits » (menus ouverts aux joueurs et aux visiteurs, pages fermées, fonctionnalités fermées par défaut comme All the Mons) | `docs/claude/comptes.md` |
| Multijoueurs : pages des joueurs, visibilité, amis, joueurs bloqués (à vérifier partout où deux joueurs se croisent), échanges (entre amis, publics et « Échange interne », Time Capsule), GTS, valeurs trafiquées | `docs/claude/multijoueurs.md` |
| Noms interdits (pseudos, Pokémon et dresseurs insultants) : liste de mots, Pokémon cachés aux autres et exclus du multijoueurs, pseudo imposé, onglet d'administration ; à lire avant d'ajouter une page qui montre les Pokémon d'un autre joueur | `docs/claude/noms-interdits.md` |
| Combats (Showdown) | `docs/claude/combats.md` |
| Échecs Pokémon (Mini-jeux) : règles des types, tour bonus, pion au bout, partie en direct, plateau Phaser en pixel art, équilibrage des équipes (onglet « Échecs » de l'administration), brouillons d'équipes (onglet « Brouillons d'échecs ») | `docs/claude/echecs.md` |
| Cache-cache (Mini-jeux) : salle d'attente à 8, tirage des Pokémon (uniques, paysage), tours, clics, parc sans noms | `docs/claude/cache-cache.md` |
| Images des Pokémon et des objets, cris des Pokémon (`PokemonCries`, `cris.js`), `outils/images.py`, `PokemonSprites` | `docs/claude/images.md` |
| Parc | `docs/claude/parc.md` |
| Living dex (par jeu, global, chromatique, All the Mons) | `docs/claude/living-dex.md` |
| Rubans : liste des rubans comptés, suivi d'un Pokémon par empreinte, souvenirs | `docs/claude/rubans.md` |
| Complétion (100 %) : tables de la 1re à la 9e génération générées d'après pret (pokered, pokecrystal, pokeemerald, binaires de pokediamond…), pokebw2, la ROM de Noire et FlagsEditorEX, conditions, ratés ; All the Mons (quêtes FTB et succès du modpack) | `docs/claude/completion.md` ; écarts avec les check-lists : `docs/claude/completion-ecarts.md` ; dresseurs de la 7e génération (ROM 3DS, code du jeu, reprise) : `docs/claude/completion-gen7-dresseurs.md` |
| Statistiques : argent, moyennes des living dex, rubans et complétions, échanges et combats, mini-jeux (échecs), sur le profil | `docs/claude/statistiques.md` |
| Supervision (Administration) : chiffres du site, relevé quotidien et courbes, fréquentation (connectés, dernière visite), journal des erreurs | `docs/claude/supervision.md` |
| Inventaire : sacs, numéros d'objets, CT, nouvelle catégorie | `docs/claude/inventaire.md` |
| Synchronisation 3DS (homebrew PokeBank Sync) : liaison, envoi, récupération, tests | `docs/claude/synchronisation-3ds.md` |
| Pièges de PKHeX (octets, sauvegardes vides) | `docs/claude/pkhex.md` |
| Ma collection : colonnes remplies au démarrage, doublons, PID des Pokémon de test ; fiche d'un Pokémon (onglets Générale, Statistiques, Rubans) ; « Transfert » (ex-« Dépôt / Retrait ») : sauvegardes stockées seulement (liste où l'on écrit, écriture sur le serveur), Pokémon incompatibles grisés, transfert entre générations (2G → 3G à 9G par le site seul ; 3G à 8G vers les plus récentes, comme le Parc des Amis, Pokémon Bank ou HOME ; 2G → 1G par le Time Capsule, souvenir de la 2G `Gen2Memories` ; 3G → 2G et 3G → 1G par le site, souvenir de la 3G `Gen3Memories` ; 4G → 3G, 2G et 1G, 5G → 4G, 3G, 2G et 1G, 6G → 5G, 4G, 3G, 2G et 1G, 7G (Let's Go compris) → 6G à 1G, Let's Go → Soleil à Ultra-Lune, 8G → 7G à 1G par le site, 9G → 8G comme par HOME et 9G → 7G à 1G par le site, souvenirs `TransferMemories`) ; groupes du stockage interne (« Mes groupes ») ; envois refusés (hackroms, Pokémon modifiés : contrôle à l'envoi, onglet « Envois refusés » de l'administration) | `docs/claude/collection.md` |
| Tester dans le navigateur : instance de test, compte, envoi d'un `.sav`, deux comptes, anti-copie | `docs/claude/navigateur.md` |
| Minecraft (All the Mons, Cobblemon) : format NBT, zip ou dossier du monde (envoi filtré), mondes stockés, mondes séparés, fermé par défaut (« Gestion des droits ») | `docs/claude/minecraft.md` |
| CI/CD : workflows, SonarCloud, déploiement | `docs/claude/ci-cd.md` |
| Qualité des tests : score CRAP, test de mutation (Stryker), file d'attente des fichiers à passer | `docs/qualite-tests.md` (le suivi) ; outils et pièges : `docs/claude/ci-cd.md`, « Qualité des tests » ; déroulé d'une séance : skill `qualite-tests` (`.claude/skills/`) |
| Sécurité : règles CA de sécurité, NuGet Audit, `npm audit`, ZAP, audit du code par un plugin ; en-têtes et CSP du site ; fuite de données (coupure du site, traces) | `docs/claude/securite.md` |
| Tests : trois sortes (services, pages, site entier), tests Node du parc, sauvegardes d'exemple et leurs variables, vraies sauvegardes | `docs/claude/tests.md` |
| Organisation du code : rôle de chaque fichier (un par ligne) | `docs/claude/organisation.md` |

Une fiche fausse ou incomplète : la corriger dans la même tâche. Un nouveau sujet : nouvelle fiche, et une ligne ici.

## Façon de travailler

- **Ne jamais commiter ni pousser** : l'utilisateur s'en charge. Lui signaler seulement les fichiers nouveaux à ajouter.
- **Nouvelle fonctionnalité** : poser d'abord les questions (pièges, choix, avec une recommandation), puis **attendre son
  « go »** explicite avant d'écrire du code. Petites corrections demandées : directement.
- **Dès les questions, vérifier l'environnement** et signaler ce qui manque : SDK .NET 10 (`dotnet --list-sdks`), images
  (`MonsutaPotaru/wwwroot/images` ; `outils\recuperer-images.cmd`, par SSH : c'est l'utilisateur qui le lance), Node.js
  22.12+ (tests JavaScript du parc, combats) et `showdown/node_modules` (combats).
- Tout en français : code commenté en français, interface qui tutoie (« Retire de l'argent… »), messages prêts à afficher.
- Son écran : 3440×1440 à 150 % de mise à l'échelle Windows. Il raisonne en **pixels physiques**
  (`innerWidth * devicePixelRatio`), pas en pixels CSS.
- Vérifier dans un vrai navigateur (instance de test : `docs/claude/navigateur.md`) avant d'annoncer qu'une
  fonctionnalité marche.
- **Bug** : d'abord un test qui le reproduit et échoue pour la bonne raison, puis la correction. Corriger la cause : un
  garde-fou qui ne fait que cacher le plantage (`?.`, `try`/`catch` vide, valeur par défaut) n'est pas une correction.
- **Test inutile** : un test qui passerait encore si toutes les fonctions ne renvoyaient rien (ou leur valeur par
  défaut) ne vérifie rien ; le réécrire pour qu'il contrôle ce que le joueur voit, ou le supprimer.
- **SonarCloud : ne pas ajouter de problème.** Avant de toucher un fichier, lire ses problèmes ouverts (API publique,
  sans jeton : `docs/claude/ci-cd.md`, « Lire SonarCloud ») ; corriger ceux du code que la consigne modifie, signaler
  les autres sans y toucher (un commit par consigne). Règles le plus souvent enfreintes : complexité cognitive ≤ 15 par
  méthode (dans un `.razor`, chaque `RenderFragment` compte à part et ajoute un niveau : découper en petits fragments),
  pas de ternaire imbriqué, ni variable, paramètre ou test de `null` inutile. Après un push de l'utilisateur, vérifier
  sur l'analyse de ce commit qu'aucun nouveau problème ne vient du code écrit.
- **Guide du joueur et manuels, économes en jetons** : `read_doc` renvoie tout le document en JSON (lourd, pas de lecture par chapitre)
  et ce JSON resterait relu à chaque tour suivant. Donc : mise à jour en **dernière étape** de la tâche, une fois le code
  vérifié, confiée à un **sous-agent** (lui donner le chapitre et ce que le joueur voit de nouveau ; il lit la skill
  `google-workspace`, écrit et ne renvoie qu'un bilan d'une ligne). Pour corriger une phrase existante, `replaceAllText`
  suffit, sans lire le document.
- À chaque fonctionnalité, tenir à jour **le guide du joueur** (ce que le joueur voit et peut faire, dans le chapitre de
  son menu), **la fiche du sujet** (ses « règles en bref » et le détail technique ; un nouveau fichier dans
  `docs/claude/organisation.md`) et **le manuel du développeur** (règles en bref et « Où est le code » du chapitre du
  sujet, en phrases courtes ; même méthode économe que le guide). Un changement de l'installation, du déploiement ou des
  scripts de `deploy/` met à jour **le manuel d'installation** (même méthode).
- **Donnée personnelle, durée ou prestataire changé** : mettre à jour la page « Confidentialité » et le registre des
  traitements (Google Doc privé, lien jamais écrit dans le dépôt) : `docs/claude/comptes.md`.
- **Toute ressource venant d'un autre projet** (bibliothèque, paquet, images, données, table reprise d'un site) : citée
  dans la section « Crédits » du README, avec son usage et sa licence, dès qu'elle entre dans le projet. Une ligne
  courte par ressource, dans le tableau de son groupe (pas de noms de fichiers ni de liste détaillée).

## Conventions du code

- **CSP stricte** (`SecurityHeaders.cs`) : aucun script écrit dans la page. Pas de `<script>` sans `src`, pas d'attribut
  `onerror` / `onclick` / `onload` (les `@onclick` de Blazor marchent) : le JavaScript va dans `wwwroot/js/app.js` ou un
  module (`parc.js`) ; une image absente prend `data-remplacement` ou `data-cacher-si-absente`. Vérifié par
  `SecurityHeadersTests.Pages_HaveNoInlineScript`. Une ressource d'un autre site serait bloquée : la servir depuis le site
  (ou l'ajouter à la CSP). Un refus apparaît dans la console du navigateur (« Content Security Policy »).
- Services *scoped* à constructeur primaire, accès base par `IDbContextFactory<ApplicationDbContext>`.
- Résultats en `record` portant un message français prêt à afficher (`ItemTransferResult(bool Ok, string Message)`).
- Écritures en transaction ; jeton de concurrence `Version` sur `StoredSave` ; débits et crédits atomiques avec
  `ExecuteUpdateAsync` conditionnel. Copie de sécurité avant/après dans `Data/backups/<id utilisateur>/`.
- Toute modification d'une sauvegarde stockée passe par `InventoryService.SaveServerChangeAsync` (trace
  `SaveModification` : règle anti-copie, voir `docs/claude/collection.md`, « Sauvegardes stockées »).
- Une valeur venue du navigateur (`<select>`, champ, `[JSInvokable]`) peut être trafiquée : le service revérifie
  (compte, amitié, visibilité). Détails et méthode de test : `docs/claude/multijoueurs.md`.
- Tests : xUnit, base SQLite temporaire via `TestDatabase` ; sauvegardes fabriquées en mémoire
  (`SaveSessionTests.CreateBw2Save`, `CreatePlatinumSave`, `GiveItems`). Pages et composants : bUnit avec
  `PageTestContext` (vrais services, JavaScript simulé, `RenderAs` pour un deuxième joueur) ; site entier (formulaires du
  compte, API 3DS, `Program.cs`) : `SiteFactory`. Une page ajoutée ou modifiée a ses tests : couverture SonarCloud ≥ 70 %
  (`docs/claude/ci-cd.md`).
- Vraies sauvegardes de l'utilisateur dans `MonsutaPotaru.Tests/Sauvegardes/` (versionnées, exception à `*.sav` dans
  `.gitignore`) : `RealSavesTests` les passe toutes. Quand il en ajoute (fichiers bruts d'un émulateur, souvent sans
  extension) : les ranger sous un nom clair en `.sav` (`rubis-omega.sav`), les inspecter, lancer les tests, s'en servir
  pour les essais dans le navigateur, mettre à jour la liste « Jeux testés » du README, la liste de
  `docs/claude/tests.md` et du chapitre « Les tests » du manuel du développeur, et le chapitre « Jeux pris en charge » du
  guide du joueur.
  **`git status` ne montre pas les `.sav`** (ignorés) : chercher les fichiers déposés avec `ls`.

## Compiler et tester

L'appli lancée par l'utilisateur verrouille `MonsutaPotaru/bin` : compiler et tester dans un dossier à part.

```bash
dotnet build MonsutaPotaru/MonsutaPotaru.csproj --artifacts-path <dossier temporaire>/build
dotnet test MonsutaPotaru.Tests/MonsutaPotaru.Tests.csproj --artifacts-path <dossier temporaire>/build
```

- Pendant le développement, seulement les tests concernés (`--filter`), la suite complète à la fin ; filtrer la sortie
  (bilan et échecs).
- Sans images ou sans Node, les tests qui en dépendent échouent avec un message clair : les compter à part.
- La CI les passe sous **Linux** : noms de fichiers sensibles à la casse, séparateur `/`, culture `fr-FR` par ICU.
- Un nouveau fichier nécessaire au déploiement s'ajoute à l'archive des deux côtés (`publier.ps1` et le workflow).
- `RequiresAspNetWebAssets` dans le `.csproj` : en .NET 10, les scripts de Blazor (`_framework/blazor.web.js`) viennent
  d'un paquet que le SDK n'ajoute que s'il voit des `.razor` à la restauration ; le `Dockerfile` restaure avec le seul
  `.csproj` (sans ce réglage : pages affichées mais jamais interactives). Pour un changement de version de .NET ou de la
  publication : refaire les étapes du `Dockerfile` en local (restauration du `.csproj` seul dans un dossier vide, copie
  des sources, `dotnet publish -c Release --no-restore`) et lancer le résultat en `--environment Production` (CSP sans
  les exceptions de développement).
- **Migration EF** : la générer dans une **copie** du projet (`MonsutaPotaru` copié dans un dossier temporaire,
  `dotnet ef migrations add <Nom>` dessus), puis recopier `Data/Migrations` (migration, designer, snapshot) et remettre
  l'espace de noms `MonsutaPotaru.Migrations` (la copie génère `MonsutaPotaru.Data.Migrations`). Le code doit compiler
  avant. La base se met à jour au démarrage (`Database.MigrateAsync()`). Une migration qui modifie des données (SQL seul :
  `GameNames`, `JournalFileNames`, `GameGroupNames`) se teste dans `MigrationsTests` (base migrée jusqu'à la précédente,
  lignes ajoutées, migration complète et retour) ; les autres tests créent la base avec `EnsureCreated`.
