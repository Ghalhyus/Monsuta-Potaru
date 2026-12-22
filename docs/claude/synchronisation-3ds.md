# Synchronisation 3DS

Homebrew **PokeBank Sync** (autre dépôt) : liaison de la console par un code à usage unique, puis envoi, liste,
comparaison et récupération des sauvegardes. Service `SyncService`, page `Pages/Sync3ds.razor`, API `Api/SyncEndpoints.cs`.
Les routes de l'API et le format des réponses sont en fin de fiche (« Synchronisation depuis une 3DS : règles en bref »).

## Limites et journaux
- Emplacements notés (`SyncSaveLocations`) : `SyncService.MaxLocationsPerDevice` (300) par console, le plus ancien
  (`UpdatedAt`) oublié à l'arrivée d'une nouvelle clé.
- Rien de ce que la console envoie n'est écrit tel quel dans les journaux : la clé notée (ou « - »), le nom nettoyé
  (`CleanFileName`, aussi dans l'erreur de `SyncEndpoints.UploadAsync`). Un retour chariot ou une séquence ANSI y
  écrirait de fausses lignes dans le terminal de `docker compose logs`.
- `CleanFileName` borne aussi le nom à 150 octets UTF-8 (`MaxFileNameBytes`) : 100 « € » faisaient échouer la copie de
  sécurité (limite de 255 octets de Linux). `StoredSaveService.AddAsync` / `UpdateAsync` nettoient de même le nom donné
  par le navigateur.
- **3 consoles par compte** (`SyncService.MaxDevicesPerAccount`, 2026-12-22), comptées dans la transaction de la liaison ; le
  code refusé pour cela reste valable. Bouton « Relier une 3DS » caché au maximum. Un compte qui en avait plus les garde.
- **Appels** (`AccountLimiter`, `SyncEndpoints.LimitCallsAsync`) : 60 par minute et par **compte** reconnu, 2 traités à la
  fois ; jeton absent ou inconnu : 20 par minute et par adresse IP. Jamais d'après le texte de l'en-tête : « Bearer  jeton »
  (deux espaces) est le même jeton. Le filtre reconnaît la console une fois ; les appels la lisent par `CallerOf`. Un nouvel
  appel ajouté au groupe est limité d'office. Dernière connexion écrite une fois par minute au plus.
- `ListForDeviceAsync` lit les fichiers un par un (50 sauvegardes de plusieurs Mo ne tiennent pas en mémoire).
- Changer de mot de passe ou d'adresse délie toutes les consoles du compte (`docs/claude/comptes.md`).
- Tests : `SyncServiceTests` (`RecordingLogger` de `TestDatabase.cs` pour lire les journaux).

## Tests

`SyncServiceTests` (service), `SiteTests.SyncApi_…` (API par `SiteFactory`), `AccountPagesTests.Sync3ds_…` et
`Sync3dsPageTests` (page).

- **Pièges de l'aide `Save`** : les Pokémon des boîtes ont un PID tiré du nom du dresseur (`CreatePk5(espèce, niveau,
  ot, index)`). Avec le même PID dans deux parties du même compte, la seconde est refusée par l'anti-copie (« déjà
  ailleurs dans ton compte »). Deux parties différentes d'un compte : deux noms de dresseur.
- **`DescribeForConsole`** : chaque variante est vérifiée, avec de vraies sauvegardes (`Sauvegardes/`) ou des sauvegardes
  fabriquées (`SAV1(LanguageID.Japanese, GameVersion.YW)`, `SAV2(LanguageID.Korean, GameVersion.GS)`,
  `SAV5BW { Version = GameVersion.W }`…). Hors DS et Game Boy, la famille est le numéro PKHeX de la version, que le
  homebrew connaît : Y 25, Rubis Oméga 27, Ultra-Soleil 32, Rouge Feu 4, Épée 44 (« autre »).
- Messages comparés en entier (`Assert.Equal(new SyncCompareResult(…), …)`), avec et sans modification par le site
  (`ModifiedOnServer` compris). Emplacements : deux consoles avec la même clé, deux parties du même compte, clés vides,
  de 300 et 301 caractères, avec un caractère de contrôle.
- Test de mutation du 2026-11-29 : 63,5 % → 86,5 %. Restent, équivalents ou impossibles à provoquer :
  - bornes `<` / `<=` des expirations, à la milliseconde ;
  - nouvel essai quand le code tiré est déjà pris (31⁸ codes) : il faudrait pouvoir injecter le tirage ;
  - `Version - 1` au renommage : le jeton de concurrence n'a qu'à changer ;
  - `||` du filtre de l'emplacement (l. 251) : SQLite renvoie d'abord la ligne de l'empreinte, et le propriétaire est
    déjà vérifié plus haut ;
  - sauvegarde stockée illisible dans `ListForDeviceAsync` (toutes le sont), journalisation.

## Synchronisation depuis une 3DS : règles en bref

Repris du README le 2026-12-03 (la version à lire pour un humain est le manuel du développeur, Google Doc). Un renvoi « voir « X » » désigne la section de ce nom dans la fiche de son sujet (tableau de `CLAUDE.md`).

Le homebrew **PokeBank Sync** (dépôt à part, `3DS_Saves_Synchronization`) envoie les sauvegardes d'une 3DS vers les
sauvegardes stockées et les récupère. Page `/sauvegardes/3ds` (`Pages/Sync3ds.razor`), service `SyncService`.

- **Liaison** : code de 8 caractères (`ABCD-EFGH`, sans 0/O ni 1/I/L), 10 minutes, une seule fois, échangé contre un
  **jeton longue durée** gardé sur la carte SD ; le site n'en garde que l'empreinte SHA-256. La page relit toutes les 3
  secondes tant que le code est affiché. **Retirer** une console rend son jeton inutilisable.
- **Envoi** : ajoute une partie, ou met à jour celle **de ce compte**, avec toutes les règles des sauvegardes stockées.
  Fichier identique ignoré (`inchangee` ; en Game Boy, même mémoire du jeu) ; sous un autre nom, seul le nom change. Rien
  n'est jamais forcé. Nom de fichier nettoyé (sans dossier ni caractère de contrôle, 100 caractères et 150 octets au
  plus : `SyncService.CleanFileName`, aussi pour les fichiers envoyés depuis le site). Emplacement sur la console (`cle`)
  noté à chaque envoi réussi (table `SyncSaveLocations`, 300 par console au plus, le plus ancien oublié).
- **Récupération** : la console fait **comparer** sa sauvegarde par le site avant de la remplacer : refusé si autre
  partie ou plus de temps de jeu sur la console ; identique : « à jour » ; sinon récupérable. Le téléchargement par la
  console vaut « Télécharger » (lève le blocage de « Mettre à jour »). Cas sans issue : la console a joué après une
  modification du site sans la récupérer.

API (JSON, messages en français prêts à afficher ; `MonsutaPotaru/Api/SyncEndpoints.cs`) :

| Requête | Réponse |
|---|---|
| `POST /api/sync/liaison` `{"code", "nom"}` | `{"jeton", "compte", "message"}` ; 400 si le code est faux ou expiré, ou si le compte a déjà 3 consoles, 429 au-delà de 10 essais par minute depuis la même adresse IP (celle transmise par Caddy) |
| `GET /api/sync/compte` | 429 sur toutes les requêtes ci-dessous au-delà de 60 par minute pour un même compte, ou de 20 par adresse IP avec un jeton inconnu (`AccountLimiter`). `{"compte", "console"}` : vérifie le jeton (`compte` : le pseudo, ou l'adresse d'un compte qui ne l'a pas encore choisi) |
| `POST /api/sync/sauvegardes?fichier=nom.sav&cle=...`, corps = fichier brut (4 Mo au plus) | `{"statut", "raison", "message"}` ; `statut` : `ajoutee`, `mise-a-jour`, `inchangee` ou `refusee` (`raison` : `StoreStatus` ; `Suspicious` : hackrom ou Pokémon modifiés, envoi gardé pour l'administration, voir `collection.md` ; `TooManyUploads` : trop d'envois du compte) |
| `GET /api/sync/sauvegardes` | `{"sauvegardes": [{"id", "jeu", "dresseur", "idDresseur", "fichier", "empreinte", "tempsDeJeu", "modifieeSurSite", "console", "famille", "cles"}]}` ; `console` : `3ds`, `ds`, `gba`, `gb` ou `autre` ; `famille` en DS : `DP`, `Pt`, `HGSS`, `B`, `W`, `BW`, `B2`, `W2`, `B2W2` ; en Game Boy : `RB` (Rouge, Bleu, Vert), `YW` (Jaune), `GS` (Or, Argent), `C` (Cristal), suivis de `-JP` ou `-KO` (versions japonaise et coréenne, de disposition différente) (`SyncService.DescribeForConsole`) |
| `POST /api/sync/sauvegardes/{id}/comparer`, corps = sauvegarde de la console | `{"verdict", "raison", "modifieeSurSite", "message"}` ; `verdict` : `recuperable`, `a-jour` ou `refusee` ; `raison` d'un refus : `autre-partie` (la console cherche alors une autre place), `plus-avancee`, `illisible`, `absente` |
| `GET /api/sync/sauvegardes/{id}?cle=...` | Fichier brut de la version du site (404 si elle n'existe plus) |

Toutes sauf la liaison demandent `Authorization: Bearer <jeton>` (401 sinon, jeton inconnu ou console retirée).
« Synchronisation 3DS » fermée aux joueurs (« Gestion des droits », `docs/claude/comptes.md`) : filtre du groupe
(`SyncEndpoints.RefuseWhenClosedAsync`), 403 et `SyncEndpoints.ClosedMessage` pour la console d'un joueur, celle d'un
administrateur passe ; la liaison passe toujours (son code ne s'obtient que sur la page, fermée elle aussi). 403, pas 401 :
la console ne doit pas croire son jeton perdu. Compte **suspendu** (« Faire respecter le règlement », `docs/claude/comptes.md`) :
même filtre, 403 et `SyncEndpoints.SuspendedMessage` (avant celui des droits, administrateurs compris) ; son code de
liaison en attente est effacé à la suspension.
