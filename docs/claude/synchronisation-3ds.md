# Synchronisation 3DS

Homebrew **PokeBank Sync** (autre dépôt) : liaison de la console par un code à usage unique, puis envoi, liste,
comparaison et récupération des sauvegardes. Service `SyncService`, page `Pages/Sync3ds.razor`, API `Api/SyncEndpoints.cs`.
Les routes de l'API et le format des réponses sont dans le README (« Synchronisation 3DS »).

## Limites et journaux
- Emplacements notés (`SyncSaveLocations`) : `SyncService.MaxLocationsPerDevice` (300) par console, le plus ancien
  (`UpdatedAt`) oublié à l'arrivée d'une nouvelle clé.
- Rien de ce que la console envoie n'est écrit tel quel dans les journaux : la clé notée (ou « - »), le nom nettoyé
  (`CleanFileName`, aussi dans l'erreur de `SyncEndpoints.UploadAsync`). Un retour chariot ou une séquence ANSI y
  écrirait de fausses lignes dans le terminal de `docker compose logs`.
- `CleanFileName` borne aussi le nom à 150 octets UTF-8 (`MaxFileNameBytes`) : 100 « € » faisaient échouer la copie de
  sécurité (limite de 255 octets de Linux). `StoredSaveService.AddAsync` / `UpdateAsync` nettoient de même le nom donné
  par le navigateur.
- Changer de mot de passe ou d'adresse délie toutes les consoles du compte (`docs/claude/comptes.md`).
- Tests : `SyncServiceTests` (`RecordingLogger` de `TestDatabase.cs` pour lire les journaux).

## Tests

`SyncServiceTests` (service), `SiteTests.SyncApi_…` (API par `SiteFactory`), `AccountPagesTests.Sync3ds_…` (page).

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
