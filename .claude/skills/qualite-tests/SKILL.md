---
name: qualite-tests
description: Séance de qualité des tests de Monsuta Potaru sur un fichier (score CRAP, test de mutation Stryker.NET ou StrykerJS, tests ajoutés pour boucher les trous, suivi dans docs/qualite-tests.md). À utiliser avec /qualite-tests [fichier], ou quand l'utilisateur parle de qualité des tests, de mutants, de Stryker, de score de mutation ou de score CRAP.
---

# Séance de qualité des tests

Une séance = un fichier (ou quelques fichiers liés), deux passes Stryker (**avant**, **après**), des tests qui bouchent
les vrais trous, et le suivi à jour. Outils, pièges et commandes détaillées : `docs/claude/ci-cd.md`, « Qualité des
tests » (le lire en entier avant de commencer). Suivi : `docs/qualite-tests.md`.

Règles de `CLAUDE.md` qui comptent ici : ne jamais commiter ; tout en français ; un bug trouvé = d'abord un test qui
échoue pour la bonne raison, puis la correction (et prévenir l'utilisateur : c'est alors du code du site, pas seulement
des tests) ; un test qui passerait encore si tout renvoyait la valeur par défaut ne vérifie rien.

## 1. Choisir le fichier

- Argument donné (`/qualite-tests GtsService`) : le fichier correspondant sous `MonsutaPotaru/` (`Glob`). Sinon : le
  premier « à faire » ou « à refaire » de la file d'attente de `docs/qualite-tests.md`.
- Si la dernière passe CRAP du suivi date de plus d'une semaine ou si le code a beaucoup changé, proposer
  `outils\qualite-tests.cmd crap` d'abord (1 min 30, pas de question de processeur : ce n'est pas Stryker).
- Un `.razor` ne se mute pas (Stryker.NET ne lit que les `.cs`) : le dire, et proposer le service qu'il appelle.
  JavaScript : seul `parc-modele.js` a des tests Node (StrykerJS, `outils\stryker-js.cmd`).
- Lire la fiche du sujet (tableau de `CLAUDE.md`), sa section sur les tests, et les problèmes SonarCloud ouverts du
  fichier et de ses fichiers de tests (API publique, `ci-cd.md`, « Lire SonarCloud »).

## 2. Préparer la passe

- Tests à lancer : chercher (`Grep`) les classes de tests qui utilisent les types du fichier ; filtre
  `FullyQualifiedName~MonsutaPotaru.Tests.<Préfixe>|…` (plus rapide, et la passe ne dépend pas des sujets voisins).
- Copie du dépôt (Stryker compile dans `bin`, verrouillé par Visual Studio), dans le dossier temporaire de la session,
  **sans les données des joueurs** :
  `robocopy <dossier> <copie>\<dossier> /E /XD bin obj TestResults StrykerOutput backups node_modules /XF app.db*`
  pour `MonsutaPotaru`, `MonsutaPotaru.Tests`, `showdown`, puis `showdown\node_modules` à part, `MonsutaPotaru.sln`,
  `dotnet-tools.json`. Vérifier ensuite que `MonsutaPotaru\Data\backups` et `app.db` n'y sont pas.
- `MonsutaPotaru.Tests\stryker-config.json` dans la copie :
  `{ "stryker-config": { "project": "MonsutaPotaru.csproj", "mutate": ["**/Services/<Fichier>.cs"], "test-case-filter": "<filtre>", "reporters": ["json", "html", "progress"], "concurrency": <cœurs> } }`
  (le filtre est relu là par `qualite-tests.ps1`).
- Estimation : environ 0,5 mutant par ligne de C# (`GtsService`, 1 000 lignes : 538) ; 2 à 3 min de compilation, puis
  quelques minutes de tests (GTS : 5 min sur 10 cœurs). Reprendre les chiffres d'une passe précédente du suivi s'il y en a.

## 3. Avant **chaque** lancement de Stryker : demander

Une seule question (`AskUserQuestion`), jamais la réponse d'une passe précédente réutilisée. Dans le texte de la
question : passe (avant / après), fichier(s) mutés, filtre de tests, mutants estimés, durée estimée. Options : 12, 10,
8 ou 6 cœurs sur 12 (Stryker.NET en prend 6 par défaut). Mettre le nombre choisi dans `"concurrency"` (StrykerJS :
`concurrency` de `outils/stryker-js/stryker.config.mjs`). Si l'utilisateur répond autre chose (changer de fichier,
de filtre), s'y conformer avant de lancer.

## 4. Passe « avant »

- Depuis `MonsutaPotaru.Tests` de la copie : `dotnet stryker`, **en arrière-plan** ; filtrer la sortie
  (`will be tested|score|Killed|Survived|Timeout`). Dans les premières minutes, le journal doit annoncer quelques
  centaines de mutants « will be tested », pas des milliers (sinon le filtre `mutate` n'est pas lu : arrêter).
- Garder le rapport : copie de `StrykerOutput\<date>\reports` dans `StrykerOutput\<nom>-1` du dépôt (ignoré par Git).
- Suivi : `outils\qualite-tests.cmd mutants <rapport de la copie>` (le filtre est lu dans la configuration ; un filtre
  avec « | » ne passe pas en argument du `.cmd`). Notes de la ligne : « avant ».

## 5. Trier les survivants et non couverts

Lire tout le fichier, puis ranger chaque mutant :
- **vrai trou** : un comportement que le joueur verrait changer sans qu'un test échoue. Les plus graves : filtres par
  compte (`&&` → `||` : le Pokémon, la sauvegarde, l'argent d'un autre joueur), conditions de refus, transactions,
  compteurs, ordre des listes, notifications, copies de sécurité ;
- **sans intérêt** : textes de journalisation, valeurs par défaut toujours remplacées, sprites ;
- **équivalent** : ne change rien (bornes de boucles qui lisent une case vide, `??` dont les deux côtés valent pareil,
  bornes d'heure à la milliseconde). Le noter, ne pas l'écrire en test.
- **survivant d'un champ statique** (liste `static readonly`, `GameInfo.GetStrings`) : Stryker ne le voit pas, même testé.
  Après la passe « après », remplacer la valeur à la main dans la copie, lancer le test, remettre le fichier (`cmp`).
  Un `Lazy` statique est pire : tué ou non selon l'ordre des tests, le score peut **baisser** après des tests ajoutés.
  Comparer les deux rapports mutant par mutant, et tester le code appelé à chaque fois par appel direct (`ci-cd.md`).

## 6. Écrire les tests

- Dans les classes de tests existantes du sujet (`TestDatabase`, `PageTestContext`, aides de la classe) ; un test par
  comportement, nommé d'après ce que le joueur voit.
- Règles tirées des séances précédentes (détail : `multijoueurs.md` « GTS », `inventaire.md` et `parc.md` « Tester ») :
  - filtre par compte : toujours **un autre joueur avec des lignes du même genre** ;
  - refus : `Assert.Equal(new XxxResult(false, "message exact"), …)`, `Ok` compris ;
  - ordre : des données que l'autre ordre distinguerait ; bornes : la valeur exacte de la borne ;
  - notifications : vider la liste avant l'opération, puis comparer la liste entière ;
  - copie de sécurité : la relire et vérifier son contenu.
- **Avant la passe « après », relire dans le code chaque mutant visé** et s'assurer que le test échouerait vraiment
  avec lui : un autre contrôle plus loin peut refuser quand même (GTS : l'offre revérifiée au moment de la prendre
  cachait `OnlineOfferAsync`). Pas de passe intermédiaire « pour voir ».
- Compiler et lancer les tests du sujet dans un dossier à part (`--artifacts-path`, voir `CLAUDE.md`), puis recopier
  les fichiers de tests modifiés dans la copie.

## 7. Passe « après »

Poser la question du point 3 de nouveau, puis comme au point 4 (`StrykerOutput\<nom>-2`). Une ligne est un doublon
seulement si la date, l'empreinte **et** les comptes sont les mêmes : la passe « après » s'ajoute bien. Notes de la
ligne : « après ; restent : … » (survivants laissés exprès, équivalents, non couverts et pourquoi).

## 8. Finir

- Fiche du sujet : quelques lignes (scores avant / après, règles nouvelles, ce qui reste) ; `ci-cd.md` si un piège
  d'outil est apparu ; ce skill s'il s'est trompé.
- Suite complète (`dotnet test … --artifacts-path …`), bilan et échecs seulement.
- Supprimer la copie : `robocopy <dossier vide> <copie> /MIR` puis `Remove-Item` (chemins trop longs pour
  `Remove-Item` seul).
- Compte rendu à l'utilisateur : score avant → après, trous bouchés (en termes de ce que le joueur risquait), ce qui
  reste et pourquoi, fichiers modifiés et nouveaux. Ne pas commiter.
