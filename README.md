# Monsuta Potaru

Banque Pokémon en ligne, basée sur [PKHeX](https://github.com/kwsch/PKHeX). Le site est en bêta : on s'y inscrit sur invitation.

Chacun y range les Pokémon et les objets de ses sauvegardes, échange avec ses amis,
se lance des défis (living dex, rubans, complétion à 100 %) et joue à des mini-jeux.

## Documentation

| Pour | Document |
|---|---|
| Les joueurs : ce que fait chaque page du site | [Guide du joueur](https://docs.google.com/document/d/1cCz7BaDp5PWYgcoyKmB7m63tj9R6L9jGBg1o5HDLijM/edit) |
| Installer, mettre en ligne, mettre à jour, sauvegarder, dépanner | [Manuel d'installation](https://docs.google.com/document/d/1vrvXbFxRnPeTgk321qsX3Q9WquFrj9aPoHCldwHL4wI/edit) |
| Développer : règles du code, organisation, tests, CI/CD | [Manuel du développeur](https://docs.google.com/document/d/1n5xNza_Fi3ro0ZiME_kAl4SRnpCJ-AP8s6Qk4X8ToCI/edit) |

## Stack

- **Site** : ASP.NET Core 10 et Blazor Server, tout en C#
- **Base de données** : SQLite avec Entity Framework Core, comptes avec ASP.NET Identity
- **Sauvegardes** : PKHeX.Core
- **Combats** : Pokémon Showdown (Node.js)
- **Parc et échecs** : Phaser
- **Tests** : xUnit et bUnit

## Jeux testés

Avec de vraies sauvegardes (`MonsutaPotaru.Tests/Sauvegardes/`, passées par `RealSavesTests`) :

- **1re génération** : Rouge, Bleu
- **2e génération** : Argent
- **3e génération** : Rubis, Rouge Feu, Vert Feuille
- **4e génération** : Perle, HeartGold, SoulSilver (Platine par la sauvegarde d'exemple)
- **5e génération** : Noire, Noire 2
- **6e génération** : Y, Rubis Oméga
- **7e génération** : Ultra-Soleil
- **8e génération** : Épée
- **Minecraft** : modpack All the Mons (Cobblemon 1.8.4, NeoForge 1.21.1), monde solo `all-the-mons.zip`

Pas encore de vraie sauvegarde d'Écarlate / Violet, Let's Go, Diamant Étincelant ou Légendes Arceus.
PKHeX sait les lire : à valider au cas par cas.

## Démarrage rapide

Prérequis (SDK .NET 10, Node.js 22.12 ou plus, images) : voir le manuel d'installation.

```bash
npm ci --ignore-scripts --prefix showdown   # simulateur des combats, une fois après le clonage
dotnet run --project MonsutaPotaru           # http://localhost:5265, code d'invitation « pokeamis » en développement
dotnet test                                 # tous les tests
```

## Licence

Copyright (C) 2026 Ghalhyus.

Le code est sous licence [GPL-3.0](LICENSE), version 3 seule (GPL-3.0-only), comme PKHeX dont il dépend. Elle ne couvre que le code.
Les images, les sons et les données des jeux gardent la licence de leur auteur (voir « Crédits »), et ceux qu'on n'a pas le droit de redistribuer restent hors du dépôt.

## Crédits

Monsuta Potaru s'appuie sur le travail d'autres projets. Ceux que les joueurs voient sont aussi cités sur le site, page « Crédits » (`/credits`).

### Sauvegardes, combats et données

| Ressource | Utilisée pour | Licence |
|---|---|---|
| [PKHeX](https://github.com/kwsch/PKHeX) (Kaphotics) | Lecture et écriture des sauvegardes, noms français, légalité, images des objets et des rubans, mots interdits des jeux | GPL-3.0 |
| [Pokémon Showdown](https://github.com/smogon/pokemon-showdown), paquet [`@pkmn/sim`](https://github.com/pkmn/ps) | Simulateur des combats, données des capacités | MIT |
| [PokéAPI](https://github.com/PokeAPI/pokeapi) (données) | Formes des espèces, ordre des Pokédex régionaux, descriptions des talents et capacités | BSD-3-Clause |
| [Pokébip](https://www.pokebip.com/page/general/tous-les-rubans), « Tous les rubans » | Liste des rubans suivis, leurs noms et leurs familles | Consultée, rien de recopié |
| [Cobblemon](https://gitlab.com/cable-mc/cobblemon) | Format des fichiers Minecraft, formes des espèces, modèles rendus en images | MPL-2.0 ; modèles CC BY-NC 3.0 |
| [All the Mons](https://www.curseforge.com/minecraft/modpacks/all-the-mons) et ses mods ([Complete Cobblemon Collection](https://www.curseforge.com/minecraft/mc-mods/complete-cobblemon-collection), [Mega Showdown](https://www.curseforge.com/minecraft/mc-mods/cobblemon-mega-showdown), zamega) | Logo, espèces et formes propres au modpack | All Rights Reserved, Mega Showdown License v2.1 ; usage de fan |
| Quêtes FTB d'All the Mons, succès de Minecraft et des mods | Titres seulement (jamais les descriptions), pour la complétion All the Mons | All Rights Reserved ; usage de fan |

### Complétion à 100 %

| Ressource | Utilisée pour | Licence |
|---|---|---|
| Désassemblages [pret](https://github.com/pret) (pokered, pokeyellow, pokegold, pokecrystal, pokeruby, pokeemerald, pokefirered, pokediamond, pokeplatinum, pokeheartgold) | Drapeaux, objets, dresseurs et cadeaux de la 1re à la 4e génération (dépôts non copiés) | Aucune licence déclarée |
| [pokebw2](https://github.com/fuddlesworth/pokebw2) | Même chose pour Noire 2 / Blanche 2, et lecture des scripts de Noire / Blanche | GPL-3.0 |
| [FlagsEditorEXPlugin](https://github.com/fattard/FlagsEditorEXPlugin) (fattard) | Listes des drapeaux de la 5e à la 9e génération | GPL-3.0 |
| [pk3DS](https://github.com/kwsch/pk3DS) (Kaphotics) | Formats de la 3DS consultés, aucun code repris | GPL-3.0 |
| ROM des cartouches de l'utilisateur (Noire, Blanche 2, X, Rubis Oméga, Soleil, Lune, Ultra-Soleil, Ultra-Lune) | Dresseurs, scripts et lieux des jeux sans désassemblage (seules les tables générées sont dans le projet) | Données © Nintendo |
| Cartes données par l'utilisateur (Kanto, Johto, Rouge Feu / Vert Feuille, HeartGold / SoulSilver) | Cartes de Kanto et de Johto : côte retracée, place des lieux | Images non copiées, données © Nintendo |
| Graphismes de pokefirered, pokeplatinum et pokeheartgold | Cartes redessinées des Îles Sevii, de Sinnoh et du Pokématos | Images non copiées, données © Nintendo |
| ROM des cartouches de l'utilisateur (Noire, Noire 2, X, Rubis Oméga, Soleil, Ultra-Soleil) | Cartes d'Unys, de Kalos, de Hoenn et d'Alola : fond et zones des lieux | Images non copiées, données © Nintendo |
| Check-lists de l'utilisateur (d'après [Pokébip](https://www.pokebip.com), Eternia et Bulbapedia) | Étapes, rencontres et quêtes retenues de la 2e à la 9e génération | Consultées, textes réécrits |
| [Pokébip](https://www.pokebip.com/page/jeux-video/pokemon-heartgold-soulsilver/guide-pokeathlon/salles-musee), « Salles du musée » | Trophées du PokéAthlon d'HG / SS et leurs seuils | Consultée, textes réécrits |
| [Pokébip](https://www.pokebip.com/page/jeux-video/pokemon-x-y/medailles), « Médailles » (X / Y et Rubis Oméga / Saphir Alpha) | Noms et conditions des médailles du PGL | Consultée, textes réécrits |
| [Pokébip](https://www.pokebip.com/page/jeux-video/pokemon-soleil-lune/guide-des-lieux/index), « Guide des lieux » de Soleil / Lune et d'[Ultra-Soleil / Ultra-Lune](https://www.pokebip.com/page/jeux-video/pokemon-ultra-soleil-ultra-lune/guide-des-lieux/index) | Liaisons entre les lieux d'Alola, tracé des routes de la carte | Consultés, rien copié |
| [Pokébip](https://www.pokebip.com/page/jeux-video/legendes-pokemon-arceus/guide-des-lieux/accueil), « Guide des lieux » de Légendes Arceus | Carte de Hisui : côte retracée, limites des régions | Images non copiées, données © Nintendo |
| [Pokébip](https://www.pokebip.com/page/jeux-video/pokemon-epee-bouclier/guide-des-lieux/accueil), « Guide des lieux » d'Épée / Bouclier et du Pass d'extension | Cartes de Galar et de l'Isolarmure : côte retracée, liaisons entre les lieux | Images non copiées, données © Nintendo |
| Carte de Couronneige d'Épée / Bouclier (capture de la carte du jeu, donnée par l'utilisateur) | Forme de la carte de Couronneige de la complétion : côte retracée, zones découpées le long de ses chemins | Image non copiée, données © Nintendo |
| Captures de la carte du jeu d'Écarlate / Violet (Paldea, Septentria) et carte du Disque Indigo de [NGA](https://bbs.nga.cn), données par l'utilisateur | Cartes de Paldea, de Septentria et du Terra-Dôme : côte, lacs, place des zones | Images non copiées, données © Nintendo |
| [Pokébip](https://www.pokebip.com/page/jeux-video/pokemon-ecarlate-violet/guide-des-lieux/accueil), « Guide des lieux » d'Écarlate / Violet et du [Pass d'extension](https://www.pokebip.com/page/jeux-video/pokemon-ecarlate-violet/pass-d-extension/guide-des-lieux/accueil) ; [Poképédia](https://www.pokepedia.fr/Sanctuaire_(Paldea)), « Sanctuaire (Paldea) » | Voisins des lieux et zone des sanctuaires, pour placer les zones | Consultés, rien copié |
| [Poképédia](https://www.pokepedia.fr/Ekaeka), images « Localisation … » d'Ultra-Soleil / Ultra-Lune | Sens des images de la carte d'Alola et zone de chaque lieu | Consultées, non copiées |
| [Poképédia](https://www.pokepedia.fr/M%C3%A9daille), « Médaille » | Seuils des médailles du PGL que Pokébip ne chiffre pas | Consultée, textes réécrits |
| [PokéWiki](https://www.pokewiki.de/Medaille) et [Serebii](https://www.serebii.net/xy/medals.shtml) | Vérification des seuils des médailles du PGL | Consultés |
| [Bulbapedia](https://bulbapedia.bulbagarden.net) | Vérification de l'ordre des Noigrumes d'Or / Argent / Cristal | Consultée |

### Images et sons

| Ressource | Utilisée pour | Licence |
|---|---|---|
| [PokéAPI sprites](https://github.com/PokeAPI/sprites) | Images des Pokémon, des objets et des CT ; sprites des living dex et des combats | CC0 1.0 ; images © The Pokémon Company |
| [PokéAPI cries](https://github.com/PokeAPI/cries) | Cris des Pokémon (Parc, combats ; hors Git) | CC0 1.0 ; sons © The Pokémon Company |
| [PokéSprite](https://github.com/msikma/pokesprite) (msikma) | Images d'objets absentes de PokéAPI | MIT ; images © Nintendo |
| [SpriteCollab](https://github.com/PMDCollab/SpriteCollab) (PMD Collab) | Sprites animés et portraits du Parc et des Échecs (auteurs dans `wwwroot/images/donjon/credits.txt`) | CC BY-NC 4.0 |
| [Cute Fantasy RPG](https://kenmi-art.itch.io/cute-fantasy-rpg) (Kenmi) et ses extensions | Tuiles des cartes du Parc et du Cache-cache (hors Git, servies avec un jeton du jour) | Pack acheté : redistribution interdite |
| [Bulbagarden Archives](https://archives.bulbagarden.net) | Jaquettes des jeux pour les living dex | © Nintendo ; usage de fan |
| [Bootstrap Icons](https://icons.getbootstrap.com) | Icônes des menus et des boutons du Parc | MIT |

### Code et outils

| Ressource | Utilisée pour | Licence |
|---|---|---|
| [ASP.NET Core, Blazor, Identity, Entity Framework Core](https://dotnet.microsoft.com) | Site, comptes, accès à la base | MIT |
| [SQLite](https://sqlite.org) | Base de données | Domaine public |
| [MailKit](https://github.com/jstedfast/MailKit), [MimeKit](https://github.com/jstedfast/MimeKit) | Envoi des mails du site (mot de passe oublié, confirmation des adresses) par Gmail | MIT |
| [Unicode, UTS #39](https://www.unicode.org/reports/tr39/) (table « confusables », extrait) | Refus d'un pseudo qui imite celui d'un autre joueur | Unicode-3.0 |
| [Bootstrap](https://getbootstrap.com) | Mise en page de l'interface | MIT |
| [iTop](https://github.com/Combodo/iTop) (Combodo) | Inspiration de l'interface (thème Ardoise) | AGPL-3.0 ; aucun code repris |
| [Phaser](https://phaser.io) 3.90.0 | Moteur 2D du Parc et du plateau des Échecs | MIT |
| [Tiled](https://www.mapeditor.org) | Éditeur des cartes du Parc (outil seulement) | GPL-2.0 |
| [xUnit](https://xunit.net), [coverlet](https://github.com/coverlet-coverage/coverlet) | Tests et couverture | Apache-2.0, MIT |
| [bUnit](https://bunit.dev), [AngleSharp](https://anglesharp.github.io) | Tests des pages Blazor | MIT |
| [Microsoft.AspNetCore.Mvc.Testing](https://learn.microsoft.com/aspnet/core/test/integration-tests) | Site entier démarré dans les tests | MIT |
| [Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/), [ReportGenerator](https://github.com/danielpalme/ReportGenerator) | Test de mutation et score CRAP, lancés à la main | Apache-2.0 |
| [StrykerJS](https://stryker-mutator.io/docs/stryker-js/introduction/) et [tap-runner](https://stryker-mutator.io/docs/stryker-js/tap-runner/) | Test de mutation du JavaScript du Parc | Apache-2.0 |
| [SonarScanner for .NET](https://github.com/SonarSource/sonar-scanner-msbuild), [SonarCloud](https://sonarcloud.io) | Qualité du code dans la CI | LGPL-3.0 |
| [GitHub Actions](https://github.com/features/actions) (checkout, setup-dotnet) | Tests et déploiement | MIT |
| [Caddy](https://caddyserver.com), [Docker](https://www.docker.com) | Mise en ligne (HTTPS, conteneurs) | Apache-2.0 |

---

Pokémon et tous les noms et images associés sont des marques et créations de Nintendo, Creatures Inc., GAME FREAK Inc.
et The Pokémon Company. Monsuta Potaru est un projet de fan gratuit et non officiel, sans lien avec eux.
