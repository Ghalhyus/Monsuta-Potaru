# Tests : sortes de tests, sauvegardes d'exemple, vraies sauvegardes

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

```bash
dotnet test
```

Trois sortes de tests (xUnit) : les **services** sur une base SQLite en mémoire (`TestDatabase`) ; les **pages et composants**
Blazor rendus par [bUnit](https://bunit.dev) avec les vrais services (`PageTestContext` : compte connecté, JavaScript du navigateur
simulé, deux joueurs sur la même page pour les échanges et les combats) ; le **site entier** démarré par `Program.cs`
(`SiteFactory`, WebApplicationFactory : base, copies et clés dans un dossier temporaire, jamais `Data/app.db`) pour
l'inscription, la connexion, les pages du compte (formulaires envoyés au serveur), le rendu serveur de chaque page et
l'API de la 3DS. Couverture mesurée par SonarCloud (lignes et conditions) : environ 88 %, objectif 70 % (voir « Mise en ligne et CI/CD »).
**Contrôle des hackroms coupé par défaut** (2026-12-18) : `TestDatabase.Config` et `SiteFactory` mettent
`Bank:ScreenUploads` à « false », la plupart des tests fabriquant des Pokémon que PKHeX juge illégaux (Charge sur un
Pikachu, rencontre au lieu 0…). Un test du contrôle le rallume (`TestDatabase.ScreenUploads()`, une seule instance de
configuration : un service déjà créé voit le changement ; `SiteFactory { ScreenUploads = true }`) et fabrique des Pokémon
légaux (`SwitchSaves.Legal`, puis une retouche par indice : `SaveScreeningTests`).
**Une seule connexion SQLite** (`TestDatabase`, base en mémoire) : deux fils ne doivent jamais s'en servir en même temps. Un
service qui écrit en arrière-plan (`BattleRecorder`, `SiteErrorRecorder`) se teste avec `SignalingFactory` : attendre
`Saved`, arrêter le service (son arrêt attend la fin de son travail), puis seulement lire la base. Lire la base en boucle
pendant qu'il écrit échouait de temps en temps, surtout suite lancée en parties parallèles (« SQLite Error 5 », dans
`CreateFunction` ou « database is locked » : `SupervisionServiceTests.ErrorRecorder_WritesWhatTheLogQueues`, corrigé le
2026-12-20, reproduit d'abord par 300 répétitions).
Le modèle du parc en JavaScript (`wwwroot/js/parc-modele.js` : carte, chemins, hasard, caractère, humeur) et le réglage
du son (`wwwroot/js/son.js`) ont leurs tests
Node (`MonsutaPotaru.Tests/js/*.test.mjs`, `node --test`), lancés par `ParcJsTests` : `dotnet test` les passe aussi
(Node.js 22.12 ou plus).

`exemple-blanc2.sav` est une sauvegarde de test (Pikachu + Évoli) pour essayer le site sans vraie partie.
Pour la régénérer : `MONSUTA_POTARU_SAMPLE_OUT=chemin/fichier.sav dotnet test`.

**Sauvegardes Switch fabriquées** (`MonsutaPotaru.Tests/SwitchSaves.cs`, 2026-12-06) : pas de vraie sauvegarde
Écarlate / Violet, Épée / Bouclier ni Légendes Arceus (une Switch non modifiée ne les donne pas). Les sauvegardes vides de
PKHeX ne sont pas reconnues une fois écrites : tous leurs blocs sont sans type (`SCTypeCode.None`, illisibles par
`SwishCrypto.Decrypt`), et `SaveUtil` ne reconnaît que les **tailles exactes** des vraies versions (`SIZE_G9_…`,
`SIZE_G8SWSH_3`, `SIZE_G8LA_1`). `SwitchSaves` type chaque bloc d'après sa taille (0 → booléen, 1/2/4/8 → entier,
sinon objet ; la langue d'Écarlate est un `Int32`), ajoute un bloc de bourrage (clé « MONS ») jusqu'à une taille reconnue,
vide les équipes de combat (sinon la 1re case de la boîte 1 est protégée), et règle le dresseur. Constructeurs internes
de `SCBlock` par réflexion (`// NOSONAR`). Diamant Étincelant / Perle Scintillante : `new SAV8BS()` est reconnu tel quel.
`SwitchSaves.Legal` donne un Pokémon légal d'une vraie rencontre du jeu ; `Illegalities` ce que PKHeX lui reproche. Les
boîtes d'une sauvegarde vide s'appellent « Box 1 »... Sauvegardes d'exemple (Épée, Diamant Étincelant, Légendes Arceus
avec 6 Pokémon, le 1er tenant une Super Repousse, le 2e des Restes ; Écarlate avec 8 Pokémon légaux, un par cas de la 9G → 8G :
`Gen9ToGen8TransferTests.ScarletSample`) :
`MONSUTA_POTARU_SWITCH_OUT=dossier dotnet test --filter WriteSwitchSamples` écrit `exemple-epee.sav`,
`exemple-diamant-etincelant.sav`, `exemple-legendes-arceus.sav`, `exemple-ecarlate.sav` (ignorés par Git), et pour la
7e génération `exemple-ultra-soleil.sav` (la vraie Ultra-Soleil, dresseur Cayt, 6 Pokémon légaux en tête de la boîte 1,
le 1er tenant une Flûte Noire, absente de la 8e et de la 9e génération, le 2e des Restes ; Froussardine, absent
d'Écarlate), `exemple-lets-go.sav` (6 Pokémon, sans
objet tenu : le jeu n'en a pas) et `exemple-soleil.sav` (2026-12-10 : Soleil fabriquée, `SwitchSaves.Sun`, dresseur Ghal,
console d'Europe et pays France, sinon ses Pokémon sont `GeoHardwareInvalid` ; 6 Pokémon légaux d'Alola, les deux premiers
tenant une Super Repousse et des Restes ; Mele-Mele commencée par `MeleMeleStarted` : drapeaux de Lili'i, de la Route 1
et des Abords, 12 Cellules Zygarde, Normazélite, tampon de Mele-Mele ; 6,1 % de complétion, Lili'i et la Route 1 en
jaune sur la carte). Une copie est à la racine du dépôt (ignorée par Git), pour essayer les cartes d'Alola.

**7e génération pour les transferts** (2026-12-06, même fichier) : `SwitchSaves.LetsGo()` (Let's Go vide : pied « BEEF »,
numéro de bloc 0x13, et les 7 pointeurs d'équipe de `PokeListHeader` mis à 1001, « case vide », sinon la 1re case de la
boîte 1 est protégée) ; `SwitchSaves.UltraSun()` relit la vraie `Sauvegardes/ultra-soleil.sav` (une sauvegarde 3DS vide
de PKHeX n'est pas reconnue une fois écrite). Ses Pokémon sont tous jugés illégaux par PKHeX (`GeoHardwareInvalid` :
console des Amériques, pays France, réglage de l'émulateur) ; `SwitchSaves.Legal` règle la région de la console des PK6
et PK7 fabriqués sur l'Europe.

**6e génération pour les transferts** (2026-12-07, même fichier) : `SwitchSaves.Y()` et `SwitchSaves.OmegaRuby()`
relisent les vraies `y.sav` (dresseur Rapture, Pokémon légaux) et `rubis-omega.sav` (dresseur Ghalhyus, Pokémon jugés
illégaux : même région de console que l'Ultra-Soleil ; Pikachu Cosplay, forme 1, case 21 de la boîte 1). Tests :
`Gen6TransferTests`.

**5e génération pour les transferts** (2026-12-07, même fichier) : `SwitchSaves.Black()` et `SwitchSaves.Black2()`
relisent les vraies `noir.sav` (jeu « Noire », dresseur Ghal) et `noire-2.sav` (dresseur David), aux Pokémon tous légaux
(81 et 66, équipe comprise). Tests : `Gen5TransferTests`.

**4e génération pour les transferts** (2026-12-09) : `SwitchSaves.Old("perle.sav")`, `heartgold.sav`, `soulsilver.sav`
(Pokémon tous légaux, un œuf dans l'équipe de Perle, des CS dans les trois) et la Platine fabriquée
(`SaveSessionTests.CreatePlatinumSave`) vers Noire, Noire 2, Y, Rubis Oméga, Ultra-Soleil, Let's Go, Épée, Diamant Étincelant, Légendes Arceus et Écarlate (fabriquées).
Tests : `Gen4TransferTests`.

**3e génération pour les transferts** (2026-12-09) : `SwitchSaves.Old("rouge-feu.sav")` et `vert-feuille.sav`
(Pokémon des boîtes tous légaux ; dans l'équipe de Vert Feuille, un Sablaireau qui connaît Coupe), `rubis.sav` (boîtes
vides : `Gen3TransferTests` y range des Pokémon légaux de Rubis et d'Émeraude ; équipe de Deoxys illégaux) vers Perle,
HeartGold, SoulSilver, la Platine fabriquée, Noire, Noire 2, Y, Rubis Oméga, Ultra-Soleil, et Let's Go, Épée, Diamant Étincelant, Légendes Arceus, Écarlate (fabriquées). PKHeX ne sait ni écrire une Émeraude vide (`SAV3E.Write` plante) ni créer
une sauvegarde de Colosseum vide ; la version de groupe « RS » de `rubis.sav` fait planter la génération d'un œuf
(`EncounterEgg3`), et le générateur de rencontres peut rendre un Pokémon de Colosseum (CK3) : `Gen3TransferTests.Legal`
écarte les œufs et ne garde que les PK3. Tests : `Gen3TransferTests`.

**2e génération pour les transferts** (2026-12-10) : `SwitchSaves.Old("argent.sav")` (Argent en français ; 9 Pokémon
dans les boîtes, dont un tient un objet ; « Nezuko V× », surnom avec un caractère absent de la 3G ; les 6 de l'équipe,
avec trois objets, ne passent pas par « Transfert ») vers `rouge-feu.sav`, `vert-feuille.sav`, `rubis.sav`,
`perle.sav`, `heartgold.sav`, `soulsilver.sav`, `noir.sav`, `noire-2.sav`, `y.sav`, `rubis-omega.sav`,
`ultra-soleil.sav`, `epee.sav` (Pokémon tous anglais : un Pokémon de la 2G y arrive anglais) et Let's Go, Diamant
Étincelant, Légendes Arceus et Écarlate fabriqués (`SwitchSaves.LetsGo`, `BrilliantDiamond`, `Arceus`, `Scarlet`). Une
sauvegarde de Cristal vide fabriquée par PKHeX n'est pas relue par `SaveUtil` : les tests rangent des Pokémon fabriqués
dans les boîtes d'Argent. Un PK2 coréen : premier octet du nom du dresseur de 1 à 11. Ni une sauvegarde de 3G lue depuis
ses octets ni un PK2 ne disent leur langue (0). Tests : `Gen2TransferTests`.

`exemple-platine.sav` est une sauvegarde Platine (dresseur Lucas, 50 000 ₽) avec 50 Pokémon légaux d'espèces différentes,
tirés des vraies rencontres du jeu, et dans le sac 62 Pokéballs (Poké, Super, Hyper, Master, Luxe et Honor Ball),
26 médicaments (Potion, Super Potion, Total Soin, Rappel, Huile, Super Bonbon), 23 baies (Ceriz, Oran, Prine,
Sitrus, Enigma), 11 objets (Pierre Lune, Pierre Feu, Pépite, Restes, Attaque + dans la poche Objets de combat),
7 CT (2 CT01 Mitra-Poing, 3 CT06 Toxik, CT24 Tonnerre, CT26 Séisme), et ce que le site ne doit ni montrer ni toucher :
deux CS (Coupe, Surf), le Vélo (objet rare) et une Lettre Herbe.

Pour simuler « j'ai rejoué un peu » et passer la règle anti-copie de « Mes sauvegardes » (voir « Sauvegardes stockées » plus bas),
`MONSUTA_POTARU_ADD_PLAYTIME=chemin/fichier.sav dotnet test` ajoute une heure de jeu au fichier, modifié sur place (n'importe quel jeu). Pour la régénérer : `MONSUTA_POTARU_SAMPLE_PT_OUT=chemin/fichier.sav dotnet test`.

**Vraies sauvegardes de test** : les fichiers déposés dans `MonsutaPotaru.Tests/Sauvegardes/` (versionnés, malgré la règle `*.sav`) passent tout le parcours du site dans `RealSavesTests` : lecture et réécriture à l'identique,
dépôt d'un Pokémon de la sauvegarde stockée puis retour au même emplacement, stockage (tous ses Pokémon dans la collection), argent et PCo lus
puis paiement d'un achat, retrait de tous les objets du sac et du PC puis dépôt de retour (objets rares, CS et Cristaux Z intacts). Il suffit d'y ajouter un
fichier pour qu'il soit testé ; sans le dossier, ces tests ne vérifient rien. Actuellement : Rouge, Bleu, Argent (partie
randomisée : ses Pokémon sont signalés illégaux), Rouge Feu, Vert Feuille (2 parties de 3e génération, pour les combats ; PKHeX les reconnaît toutes deux comme Rouge Feu, `SaveVersion` reconnaît Vert Feuille d'après ses Pokémon), Rubis (`rubis.sav`, début de partie sans badge, 50 minutes, 5 Deoxys fabriqués dans l'équipe : la seule refusée par le contrôle des hackroms, `RealSavesTests.Screening_PassesEveryRealSave_ExceptTheForgedDeoxysOfRuby` ; équipe seule, boîtes vides : le test de dépôt et retrait copie d'abord le premier Pokémon de l'équipe dans la première case, `WithABoxedPokemon`), Perle (`perle.sav`, partie à 3 badges ; PKHeX la lit comme
« Diamant / Perle »), HeartGold (`heartgold.sav`, 16 badges, Ligue et Red battus, les 5 parcours du PokéAthlon gagnés), SoulSilver, Noire (`noir.sav`), Noire 2, Y (`y.sav`, partie à 1 badge), Rubis Oméga, Ultra-Soleil, Épée. 4e génération : les blocs
annexes jamais écrits par le jeu (Tour de Combat, vidéos, Panthéon de Perle...) restent à zéro, sans somme de contrôle
valide ; PKHeX leur en donne une à l'écriture (et marque toutes les boîtes de SoulSilver comme modifiées) : le fichier
change une fois, puis plus. En 1re et 2e génération, le fichier réécrit n'est pas identique octet pour octet (le contenu l'est) :
le jeu ne prépare ses boîtes qu'au premier changement de boîte et PKHeX les écrit vides en règle ; et une boîte y est une
liste sans trou, tassée à l'écriture comme le fait le jeu (un Pokémon déposé dans la banque laisse sa place au suivant).

**Seulement les sauvegardes de l'utilisateur** : le dépôt est public (code sous GPL-3.0, `LICENSE`). Une sauvegarde
envoyée par un autre joueur (bêta-testeur qui signale un bug) ne va dans `MonsutaPotaru.Tests/Sauvegardes/` qu'avec son
accord : elle porte son nom de dresseur, son ID et ceux de ses Pokémon. Sans cet accord, s'en servir en local (hors du
dépôt) et écrire le test sur une sauvegarde fabriquée en mémoire qui reproduit le bug. Même règle pour les copies du
serveur (`Data/backups/`, `/Backups/`, déjà ignorées).
