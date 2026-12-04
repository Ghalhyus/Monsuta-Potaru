# Images des Pokémon et des objets

Règles en bref : en fin de fiche (reprises du README le 2026-12-03). Mise en ligne : `ci-cd.md` ; envoi, récupération et mise à jour des images : manuel d'installation (chapitre « Images, planches du parc et musiques »).

## Où elles sont
- **Hors du dépôt Git et de la publication** : sur le VPS (`~/monsuta-potaru-images`, monté sur `wwwroot/images`, rempli
  à chaque déploiement de la CD et par `deploy\images-serveur.cmd`), copiées en local par `outils\recuperer-images.cmd`
  (SSH : c'est l'utilisateur qui le lance). Ne jamais les remettre dans Git.
- Servies depuis le disque par `UseStaticFiles` (`Program.cs`) : `MapStaticAssets` ne connaît que les fichiers de la
  compilation, d'où aussi `Content Remove` dans le `.csproj` (en développement, `MapStaticAssets` les sert pourtant :
  ETag en base64). Les `.xml` et `.json` de `/images` ont `Cache-Control: no-cache` (middleware de `Program.cs`) : sans
  lui, le navigateur gardait un ancien `AnimData.xml` (voir `parc.md`, « Cache du navigateur »).
- Rien n'est chargé depuis GitHub par le navigateur.
- Exceptions, qui ne viennent pas de `images.py` : `parc/tuiles/` (planches de la carte du parc, pack Cute Fantasy
  acheté), de `outils/carte-parc.py`, envoyé par `deploy\fond-parc.cmd` (voir `parc.md`) ; `sons/` (musiques de
  l'animation d'échange et des combats, bande originale de HeartGold / SoulSilver déposée par l'utilisateur), envoyé par
  `deploy\sons-serveur.cmd` (tous les `.mp3` du dossier ; voir `multijoueurs.md` et `combats.md`).

## Noms des fichiers
- `pokemon/<numéro d'espèce>.png`, `<numéro>-<forme>.png` (nom de forme de PokéAPI), `femelle/`, et les mêmes sous
  `pokemon/chromatique/`.
- `pokemon/oeuf.png` (`egg.png` de PokéAPI, ajouté le 2026-12-04) : l'image de **tous** les œufs
  (`PokemonSprites.EggUrl`, rendue par `PokemonSprites.Url(..., egg: true)`), Manaphy compris, jamais chromatique :
  l'image de l'espèce, d'une forme ou chromatique trahirait le contenu (voir `collection.md`, « Œufs »).
- `objets/<numéro d'objet>.png` (numéros de PKHeX, ceux de `SaveBag`), `ct-<type>.png`.
- Un `inconnu.png` par dossier, affiché en remplacement (attribut `data-remplacement`, géré par `wwwroot/js/app.js` ;
  jamais de `onerror`) ; composant `ItemSprite` pour les objets.

## `outils/images.py`
- Python seul, garde les fichiers présents. Le relancer après une mise à jour de PKHeX.Core (nouvelles espèces), en
  changeant la version en tête du script.
- Nouveau type d'image : l'ajouter au script ; le prochain déploiement (« Run workflow » de « CD ») les télécharge sur le VPS.
- Pas d'API GitHub (limitée sans jeton) : seulement des fichiers bruts, sources essayées dans l'ordre (404 → la suivante),
  sans lister les dossiers des dépôts.
- Sprites animés Donjon Mystère (SpriteCollab, CC BY-NC 4.0) : `wwwroot/images/donjon/`, dossiers de SpriteCollab
  (`<espèce sur 4 chiffres>/<forme>/<chromatique 0001>/<femelle 0002>`), `python outils/images.py donjon` (~16 000
  fichiers, 164 Mo). Seules Idle, Walk, Sleep, Charge, Attack et Hurt (`DONJON_ANIMATIONS`), avec les animations
  qu'elles copient (`<CopyOf>`) ; `AnimData.xml` réduit à ces animations, avec `animations="Idle,Walk,Sleep,Charge,Attack,Hurt"` sur sa racine : une
  liste qui ne correspond plus à `DONJON_ANIMATIONS` (animation ajoutée) fait reprendre le fichier de SpriteCollab (sinon
  l'animation ajoutée n'y serait jamais). Portraits (`DONJON_PORTRAITS` : Normal, Happy, Sad, d'après `portrait_files` du
  `tracker.json`) dans `donjon/portraits/<dossier>/`, ajoutés le 2026-10-31 (8 578 fichiers de 40 × 40 px). Charge ajoutée le 2026-10-31 (3 234 planches, +37 Mo), Attack et Hurt le même jour (attaques des malheureux au parc) ; le serveur les prend au
  prochain déploiement (la CD lance `images.py`) ou par `deploy\images-serveur.cmd`. `credits.txt` : auteurs.

## Choix de l'image (`PokemonSprites`)
- Parmi les fichiers présents (liste lue au démarrage, `PokemonSprites.Load`) : nom de forme de PKHeX (selon le jeu du
  Pokémon : `EntityContext`) mis en forme, puis les noms de PokéAPI (`Aliases`, `Suffixes`) ; sinon l'image de l'espèce.
- Méga-Évolution : `ItemStorage9ZA.GetExpectedMegaStoneOrPrimalOrb` ; PKHeX ne marque comme méga qu'une forme jumelle
  (« M-Mega », pas « F-Mega »).
- `BankPokemon.Gender` et `HeldItem` (pour l'image) remplis au démarrage pour les Pokémon plus anciens
  (`BankService.FillSpriteDetailsAsync`).

## Tests
- `PokemonSpritesTests` (formes, femelles, Méga, liste des formes de PKHeX sans image), `RealSavesTests` (chaque espèce,
  chaque objet des vraies sauvegardes) : exigent les images (`WebRootWithImages`, échec clair sinon).
- Une nouvelle image : tester son chemin, pas sa présence (la CI copie les images depuis le VPS, qui ne les reçoit qu'au
  déploiement, lancé après la CI du commit).

## Images des Pokémon : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Partout, l'image suit la **forme**, la **femelle** quand elle diffère, le chromatique ; un Pokémon qui tient sa
**Méga-Gemme** (ou Kyogre / Groudon leur orbe) est montré méga-évolué (jamais Méga-Rayquaza, sans gemme). Une forme sans
image à elle prend celle de l'espèce (liste dans `PokemonSpritesTests`). Images Gigamax rassemblées mais pas encore
utilisées. Un **œuf** a toujours l'image de l'œuf (`pokemon/oeuf.png`), quelle que soit son espèce, Manaphy compris, et
jamais chromatique. Détails : `docs/claude/images.md`.

## Images des objets : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

- Les images des Pokémon et des objets sont servies par le site (`wwwroot/images`, stockées sur le serveur, voir « Mise en ligne et CI/CD ») : le navigateur ne charge plus rien depuis GitHub. Les formes, femelles et Méga-Évolutions sont décrites plus haut (« Images des Pokémon »). Pour
  les objets, PokéAPI les nomme d'après le nom anglais, qui ne correspond pas toujours (pokesprite et PKHeX complètent, par numéro).
  Depuis le 17/10/2026, PokéAPI a aussi les objets d'Épée/Bouclier et suivants (bonbons de Let's Go, ingrédients...) : il
  ne reste sans image (~330) que des objets rares, Cristaux Z en double, objets de Légendes Arceus et accessoires de
  pique-nique, qui affichent l'objet inconnu en attendant qu'on dépose leur image sous leur numéro d'objet.
