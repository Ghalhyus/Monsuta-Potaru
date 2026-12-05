---
name: carte-completion
description: Ajouter la carte d'une région à la complétion (100 %) d'autres jeux Pokémon, comme la carte de Kanto de Rouge, Bleu et Jaune (villes, routes, pastilles des donjons des routes, couleur par avancement, page réduite au lieu cliqué). À utiliser avec /carte-completion [jeux], ou quand l'utilisateur demande la carte de complétion d'un autre jeu ou d'une autre région (Johto, Hoenn, Sinnoh…).
---

# Carte de complétion d'une nouvelle région

Modèle : la carte de Kanto (Rouge, Bleu, Jaune). **Lire d'abord** `docs/claude/completion.md`, section « Carte de Kanto »
(toutes les règles et leur pourquoi), puis le code : `MonsutaPotaru/Services/Completion/CompletionMap.cs` (données et
logique), `MonsutaPotaru/Components/Shared/CompletionMapView.razor` (dessin), la page `CompletionPage.razor` (bouton,
`?carte=1&lieu=…`), le CSS `.completion-map*` de `app.css`, les tests `CompletionMapTests` et `CompletionPagesTests`
(`Map_…`). Le dessin, la page, les couleurs et les adresses servent tels quels : une nouvelle région, c'est surtout des
**données** (une `CompletionMap` de plus et sa ligne dans `CompletionMaps.For`).

Règles de `CLAUDE.md` qui comptent : c'est une nouvelle fonctionnalité → questions d'abord (en formulaire si
l'utilisateur le demande), puis attendre son « go » ; ne jamais commiter ; tout en français ; vérifier dans un vrai
navigateur (`docs/claude/navigateur.md`) ; SonarCloud sans nouveau problème ; fiche, guide du joueur et manuel du
développeur à jour en dernière étape (sous-agent, `replaceAllText`).

## Ce que l'utilisateur a déjà décidé (à reprendre sans redemander)

- Couleur d'un lieu : vert tout fait, jaune ≥ 50 %, rouge < 50 %, gris sans objectif ; toutes sections **sauf le
  Pokédex** ; une étape ratée compte comme pas faite. Le Pokédex n'apparaît jamais avec la carte.
- Carte SVG maison, **style des cartes de la 4e génération** pour les formes et les couleurs, mais **unie** : mer bleue,
  plage de sable le long de la côte, herbe verte, **ni vagues ni quadrillage**. Couleurs fixes (pas du thème).
- **Forme de la terre retracée d'une image modèle donnée par l'utilisateur** (« juste pour la forme ») : demander
  l'image de la région (carte de la 4e génération ou d'un remake : HGSS pour Kanto et Johto…) si elle n'est pas fournie.
  L'image n'entre pas dans le dépôt (asset Nintendo) ; ligne de crédit dans le README.
- **Routes** : rectangles droits (bandes de 0,62 case, `H` / `V`), **jamais l'une sur l'autre, même leurs bords
  sombres** (écart `Gap`) ; numéro **au centre** de la plus longue bande (décalé avec `with { LabelY = … }` si une pastille
  est dessus).
- **Villes** : carrés (1, ou 1,3 pour les grandes) ; **nom collé au carré** (`Side`, en coin si des routes prennent les
  quatre côtés), sur aucune route, ville, pastille ni autre nom.
- **Donjons et bâtiments d'une route** : pastille ronde **au milieu de la route**, là où le lieu est dans le jeu (sauf
  s'il n'y a pas la place : la Centrale est à côté de la Route 10, la Grotte étant dessus) ; lieu à part (couleur et
  page) ; nom au survol ; dessinées en dernier.
- **Donjons et bâtiments d'une ville** : pas sur la carte ; `Inside` (lieu → ville) : une catégorie après celles de la
  ville dans la liste, leurs étapes comptent dans la couleur de la ville.
- Page d'un lieu : étapes rangées par sous-lieu (`SplitDetail`, `Kinds`, `VisitRank` : étages en montant, sous-sols en
  descendant).
- Bouton « Carte de <région> » (plein, à gauche de « Supprimer cette complétion »), aussi sur les pages publiques ; la
  carte à gauche (**40 % de la largeur de l'écran**), le détail du lieu à droite.
- Carte recadrée sur les lieux (pas de bandes vides au bord).

À demander quand même : quels jeux partagent la carte, le lieu de rattachement de chaque donjon ou bâtiment (proposer un
tableau), ce qui ne tient pas sur la carte (îles lointaines, zones d'après-jeu, deux régions dans un même jeu : Or,
Argent et Cristal ont Johto **et** Kanto → deux cartes ?).

## Étapes

1. **Lieux des tables** : lister les `Zone` distinctes des tables du jeu (`Gen<N>CompletionData`), et pour chacun : ville,
   route, donjon d'une route, bâtiment d'une ville. Les noms de la carte sont **exactement** ceux des tables. Les
   précisions (`Detail`) donnent les sous-lieux ; un nouveau mot de nature (« caché », « cadeau »…) va dans `Kinds`.
2. **Contour de la terre** : adapter `outils/completion_gen1_carte.py` (ou en faire une version par région) : taille des
   cases de l'image (`CELL`), couleurs des ponts (mer) et des icônes (terre) relevées sur l'image, `TOLERANCE`,
   `MIN_AREA`. Le chemin sorti (en cases, `evenodd`) va dans le `Land` de la carte. Regarder l'image agrandie avec une
   grille (`Read` d'un PNG agrandi) pour placer chaque lieu sur sa case.
3. **Placer** routes (`Route`, `H`, `V`, `Band`, `E`, `Gap`), villes (`Town`, `Side`) et pastilles (`Spot`, `Side`) ;
   `Left`, `Top`, `Width`, `Height` : la partie montrée. Une case de croisement est à une seule route.
4. **Tests** (copier ceux de Kanto pour la région) : tous les lieux des tables sur la carte ou dans `Inside`, formes dans
   la carte, routes sans chevauchement, pastilles au milieu de leur route sans rien toucher, noms des villes collés et
   libres, statuts, `ZoneSteps`, adresses. Les messages d'échec nomment la collision (« Le nom de Safrania couvre
   Route 8 ») : changer le côté du nom, la place de la pastille ou l'écart, et relancer. Largeur d'un nom estimée à
   0,22 case par lettre (villes) et 0,18 (pastilles), mesurée avec `getComputedTextLength` dans le navigateur.
5. **Navigateur** : instance de test, une sauvegarde du jeu (`MonsutaPotaru.Tests/Sauvegardes/`), la carte à 1280 × 900
   et à la taille de l'écran de l'utilisateur (3440 px à 150 % : 2293 × 960 en CSS) ; zoomer sur la carte pour juger.
   Arrêter l'instance avant de lancer les tests (elle verrouille la DLL du dossier de compilation).
6. **Docs** : fiche `completion.md` (nouvelle section de la région, règles en bref), `organisation.md` si un fichier est
   créé, README (crédit de l'image modèle), guide du joueur et manuel du développeur (sous-agent).
