# Noms interdits (pseudos, Pokémon, dresseurs insultants)

Demandé le 2026-12-19. `Services/NameFilter.cs` (notre liste et la comparaison), `Services/mots-interdits-jeux.txt` (liste
des jeux, toutes langues ; lue par `Services/GameWordList.cs`), `Services/NameModerationService.cs` (règles de
l'administration, application aux comptes), `Shared/AdminNames.razor` (onglet), `Data/NameRule.cs`.

## Choix de l'utilisateur

- D'abord notre seule liste (français et anglais), puis toutes les langues « pour être sûr » : celles des jeux (PKHeX,
  `Resources/text/badwords`), triées. Telles quelles (`WordFilter`), elles bloquaient « Pijouk », « Kutter », « Pito »,
  « Computer », et laissaient passer « c0nnard » et « ntm ».
- Un dresseur d'origine insultant bloque ses Pokémon, pas seulement son nom (il ne se change pas dans une partie : seul
  un administrateur peut permettre ce nom).
- Un pseudo existant insultant : nouveau pseudo imposé d'office, au démarrage et quand un mot est ajouté.
- Les statistiques du profil comptent encore les Pokémon bloqués (aucun nom affiché).

## Comparaison (`NameFilter.Match`)

- Sans accents ni majuscules, pleine chasse ramenée à la nôtre, lettres cyrilliques et grecques qui imitent les latines,
  chiffres et signes lus comme des lettres (« 1 » : i ou l), lettres triplées ramenées à une ou deux.
- `BuiltInWords` : le mot seul (et son pluriel). `BuiltInAnywhere` : aussi au milieu d'un autre. Un mot court ou contenu
  dans un mot courant va dans la première : « nique » (Dominique), « lopette » et « salope » (salopette). « con » et
  « negro » (mots espagnols) : nom entier seulement, dans la liste des jeux.
- Réparti sur des séparateurs (« f.d.p », « conn-ard ») : seulement du début d'un morceau à la fin d'un autre, sinon
  « Chien Culotte » serait bloqué ; trois lettres au moins (« P. D. »).
- Un nom saisi ou lu dans un fichier peut contenir U+FFFE, U+FFFF ou une moitié de caractère : `string.Normalize` lève
  alors une exception (l'onglet de l'administration ne s'ouvrait plus). Passer par `BankPokemon.SortKey` ou
  `BankPokemon.ValidUnicode` (remplacés par « \uFFFD », qui sépare : « mer\uFFFEde » reste bloqué).
- Noms d'espèces, dans toutes les langues : jamais bloqués, même interdits par un administrateur.
- Ajouter un mot à la liste : sous sa forme comparée (minuscules, sans accents), un test le vérifie.

## Liste des jeux (`mots-interdits-jeux.txt`)

- Environ 4 900 entrées, embarquées dans l'appli (`EmbeddedResource`). « mot » : le nom entier ; « mot* » : au début ;
  « *mot » : à la fin ; « *mot* » : partout. Modifiable à la main ; ce n'est plus une copie des fichiers de PKHeX.
- Tri du 2026-12-19, à refaire de même si on reprend une nouvelle version : retirés, les prénoms et mots courants, les
  adresses mail et les termes politiques chinois (dirigeants, partis, événements : pas des insultes) ; ramené au nom
  entier, un mot contenu dans un mot innocent (dictionnaires français, anglais et espagnol, textes des jeux) et, partout
  en alphabet latin, un mot de moins de six lettres.
- Cherchée après notre liste. Un mot avec un chiffre ou un signe (« ウ○コ ») est cherché dans le nom tel quel.
- Kana : tout en grands katakana, des deux côtés (les listes Switch ne connaissent qu'eux). Les dakuten comptent : ne pas
  retirer les signes combinants du japonais comme des accents.
- Une entrée trop large : la retirer ou enlever ses « * », et ajouter le nom innocent à `NameFilterTests`.
  `GameTexts_AreNotBlocked_InAnyLanguage` passe toutes les attaques, objets et talents des jeux dans le filtre.

## Pokémon cachés (`BankPokemon.NameHidden`)

- Colonne, car la collection se lit par tranches en SQL. Remplie par `BankService.CreateEntry` (`PokemonView.NameProblem`),
  recalculée par `NameModerationService.ApplyAsync` au démarrage et à chaque changement de règle.
- Pour une sauvegarde lue directement (échanges, combats) : `PokemonInfo.NameProblem(pk)`.
- **Toute nouvelle page qui montre les Pokémon, sauvegardes ou groupes d'un autre joueur** doit les filtrer : paramètre
  `forVisitor` (`ParkService`, `LivingDexService`, `CompletionService`, `InventoryService`), `CollectionFilter.ForVisitor`,
  `StoredSaveInfo.NameHidden` (dresseur), `NameFilter.IsBlocked` (nom d'un groupe).
- `PokemonInfo`, `LivingDexService` et `CompletionService` créés sans filtre (tests) prennent la seule liste du code ; sur
  le site, l'injection leur donne le singleton.

## Règles en bref

- Pseudo (inscription, choix) et pseudo d'un invité des mini-jeux (`ChessHub.GuestPseudo`) : refusés, sans dire quel mot.
- Compte au pseudo insultant : `ModerationService.ImposePseudoAsync`, auteur « Le site » au journal ; ses échanges et
  parties en cours sont annulés. La page où il en choisit un autre dit que c'est le site, pas un administrateur
  (`ImposedPseudo.BySite`), et à qui écrire pour qu'une personne revoie la décision ; le règlement le dit aussi.
- Pokémon au nom ou au dresseur insultant : absent de ce que voient les autres (collection, parc, living dex), des échanges
  entre joueurs, des combats et du cache-cache ; refusé à la GTS (grisé). Permis : transfert, échange interne.
- Sauvegarde au dresseur insultant : absente des échanges, des combats, et des living dex, complétions et inventaire vus
  par les autres. Groupe au nom insultant : son living dex et son filtre sont cachés aux autres.
- Le propriétaire voit 🚫 sur la case, la raison sur la fiche, et un message dans « Mes sauvegardes ».
- Offre de la GTS en ligne devenue interdite : retirée (`Cancelled`), Pokémon dans la boîte de réception avec la raison.
- Onglet « Noms interdits » (`?onglet=noms-interdits`) : interdire un mot (seul, ou même au milieu d'un nom, 4 lettres au
  moins) après confirmation, car un pseudo imposé ne revient pas ; permettre un nom exact ; retirer une règle ; noms bloqués
  présents sur le site, avec « Permettre ». Effet immédiat, noté au journal. Une seule règle par texte (`NameRule.Key`).

## Tests

`NameFilterTests` (contournements, langues, noms innocents, espèces, textes des jeux, vraies sauvegardes : seuls « HITLER » de `rouge-feu.sav` et
« Tagueule » d'`argent.sav` sont bloqués), `NameModerationTests` (visiteurs, multijoueurs, règles, démarrage, onglet).
