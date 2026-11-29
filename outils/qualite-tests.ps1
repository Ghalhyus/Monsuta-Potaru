# Suivi de la qualité des tests dans docs/qualite-tests.md : score CRAP de chaque méthode (couverture des tests et
# ReportGenerator) et résultats du test de mutation (Stryker.NET). Mode d'emploi : docs/claude/ci-cd.md, « Qualité des
# tests ».
#   outils\qualite-tests.cmd crap
#       lance toute la suite avec la couverture (2 min environ, dans %TEMP%, hors de bin), réécrit la partie CRAP, ajoute
#       une ligne à son historique, range la file d'attente des mutants ; rapport complet dans coveragereport/index.html
#   outils\qualite-tests.cmd mutants <...\StrykerOutput\<date>\reports\mutation-report.json> [-Tests <filtre>]
#       ajoute une ligne par fichier muté aux résultats (filtre des tests lu dans le stryker-config.json de la passe s'il
#       n'est pas donné), met à jour la file d'attente, affiche les mutants survivants et non couverts
# Seul ce qui est entre les balises <!-- <nom>:debut --> et <!-- <nom>:fin --> est réécrit : le reste du fichier (notes
# écrites à la main, colonne « Notes » des résultats) est gardé tel quel.
param(
    [Parameter(Mandatory = $true, Position = 0)] [ValidateSet("crap", "mutants")] [string] $Commande,
    [Parameter(Position = 1)] [string] $Rapport,
    [string] $Tests
)
$ErrorActionPreference = "Stop"
$racine = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$suivi = Join-Path $racine "docs\qualite-tests.md"
$fr = [Globalization.CultureInfo]::GetCultureInfo("fr-FR")
$invariant = [Globalization.CultureInfo]::InvariantCulture

# Critères (rappelés en tête de docs/qualite-tests.md : les changer aux deux endroits)
$seuilCrap = 30           # au-dessus : méthode à surveiller
$seuilCible = 10          # le score visé
$ecartRisque = 1.2        # CRAP > 30 et au moins 20 % au-dessus de la complexité : c'est la couverture qui manque
$ecartPeuCouverte = 2     # ou CRAP > 10 et au moins le double de la complexité

# ---------------------------------------------------------------- Fichier de suivi

function Read-Suivi {
    if (-not (Test-Path $suivi)) { throw "Fichier de suivi absent : $suivi" }
    return [IO.File]::ReadAllText($suivi, [Text.Encoding]::UTF8).Replace("`r`n", "`n")
}

function Write-Suivi([string] $texte) {
    [IO.File]::WriteAllText($suivi, $texte, (New-Object Text.UTF8Encoding($false)))
}

function Get-Bornes([string] $texte, [string] $nom) {
    $debut = "<!-- ${nom}:debut -->"
    $fin = "<!-- ${nom}:fin -->"
    $i = $texte.IndexOf($debut)
    $j = $texte.IndexOf($fin)
    if ($i -lt 0 -or $j -lt $i) { throw "Balises $debut et $fin introuvables dans $suivi." }
    return @(($i + $debut.Length), $j)
}

function Get-Section([string] $texte, [string] $nom) {
    $b = Get-Bornes $texte $nom
    return $texte.Substring($b[0], $b[1] - $b[0])
}

function Set-Section([string] $texte, [string] $nom, [string] $contenu) {
    $b = Get-Bornes $texte $nom
    return $texte.Substring(0, $b[0]) + "`n" + $contenu.Trim("`n") + "`n" + $texte.Substring($b[1])
}

# Lignes d'un tableau Markdown (sans l'en-tête ni la ligne de tirets), chacune en tableau de cellules
function Get-LignesTableau([string] $contenu) {
    $lignes = @($contenu -split "`n" | Where-Object { $_.StartsWith("|") })
    $resultat = New-Object System.Collections.ArrayList
    for ($k = 2; $k -lt $lignes.Count; $k++) {
        # « \| » : barre écrite dans une cellule (filtre de tests « A|B »), pas un séparateur
        $cellules = $lignes[$k].Trim().Trim("|") -split "(?<!\\)\|" | ForEach-Object { $_.Trim() }
        [void] $resultat.Add(@($cellules))
    }
    return , $resultat
}

# ---------------------------------------------------------------- Petits outils

function Format-Nombre([double] $valeur, [string] $format = "0.#") {
    return $valeur.ToString($format, $fr)
}

function ConvertTo-Relatif([string] $chemin) {
    if ($chemin.StartsWith($racine, [StringComparison]::OrdinalIgnoreCase)) {
        $chemin = $chemin.Substring($racine.Length).TrimStart("\", "/")
    }
    return $chemin.Replace("\", "/")
}

# Lien depuis docs/ vers le fichier, affiché sans le « MonsutaPotaru/ » du début
function Format-Lien([string] $relatif) {
    $court = $relatif -replace "^MonsutaPotaru/", ""
    return "[$court](../$relatif)"
}

function Get-RelatifDuLien([string] $cellule) {
    $m = [regex]::Match($cellule, "\]\(\.\./([^)]+)\)")
    if ($m.Success) { return $m.Groups[1].Value }
    return $cellule.Trim("``")
}

# Empreinte du texte d'un fichier, fins de ligne ramenées à LF (le dépôt passe parfois de LF à CRLF sans rien changer)
function Get-Empreinte([string] $texte) {
    $octets = [Text.Encoding]::UTF8.GetBytes($texte.Replace("`r`n", "`n"))
    $sha = [Security.Cryptography.SHA256]::Create()
    $hex = -join ($sha.ComputeHash($octets) | ForEach-Object { $_.ToString("x2") })
    return $hex.Substring(0, 10)
}

function Get-EmpreinteFichier([string] $relatif) {
    $chemin = Join-Path $racine $relatif
    if (-not (Test-Path $chemin)) { return $null }
    return Get-Empreinte ([IO.File]::ReadAllText($chemin, [Text.Encoding]::UTF8))
}

function Get-NombreDebut([string] $cellule) {
    $m = [regex]::Match($cellule, "^\d+")
    if ($m.Success) { return [int] $m.Value }
    return -1
}

# ---------------------------------------------------------------- File d'attente des mutants

# Statut d'un fichier d'après sa dernière passe (dernière ligne des résultats qui le nomme)
function Get-Statut([string] $relatif, $resultats) {
    $derniere = $null
    foreach ($ligne in $resultats) {
        if ((Get-RelatifDuLien $ligne[1]) -eq $relatif) { $derniere = $ligne }
    }
    if ($null -eq $derniere) { return "à faire" }
    $quand = "$($derniere[0]), $($derniere[3])"
    $actuelle = Get-EmpreinteFichier $relatif
    if ($null -eq $actuelle) { return "fichier disparu" }
    $empreinte = $derniere[8].Trim("``")
    if ($empreinte -notmatch "^[0-9a-f]{10}$") { return "à refaire, sans empreinte ($quand)" }
    if ($empreinte -ne $actuelle) { return "à refaire, modifié depuis ($quand)" }
    return "fait ($quand)"
}

# $parFichier : objets { Relatif, Pire, Plus30, Risque } venus d'une passe CRAP ; $null pour garder ceux du tableau actuel
function Update-FileAttente([string] $texte, $parFichier) {
    $resultats = Get-LignesTableau (Get-Section $texte "resultats-mutants")
    $lignes = @{}
    if ($null -eq $parFichier) {
        foreach ($l in (Get-LignesTableau (Get-Section $texte "file-mutants"))) {
            $relatif = Get-RelatifDuLien $l[1]
            $lignes[$relatif] = [pscustomobject]@{ Relatif = $relatif; Pire = $l[2]; Plus30 = $l[3]; Risque = $l[4] }
        }
    } else {
        foreach ($f in $parFichier) { $lignes[$f.Relatif] = $f }
    }
    foreach ($l in $resultats) {
        $relatif = Get-RelatifDuLien $l[1]
        if (-not $lignes.ContainsKey($relatif)) {
            $lignes[$relatif] = [pscustomobject]@{ Relatif = $relatif; Pire = "—"; Plus30 = "0"; Risque = "0" }
        }
    }
    $tries = $lignes.Values | Sort-Object @{ Expression = { Get-NombreDebut $_.Pire }; Descending = $true }, Relatif
    $sortie = New-Object Text.StringBuilder
    [void] $sortie.AppendLine("| # | Fichier | Pire CRAP | CRAP > $seuilCrap | À risque | Statut |")
    [void] $sortie.AppendLine("|---:|---|---|---:|---:|---|")
    $rang = 0
    foreach ($f in $tries) {
        $rang++
        $statut = Get-Statut $f.Relatif $resultats
        [void] $sortie.AppendLine("| $rang | $(Format-Lien $f.Relatif) | $($f.Pire) | $($f.Plus30) | $($f.Risque) | $statut |")
    }
    return Set-Section $texte "file-mutants" $sortie.ToString()
}

# ---------------------------------------------------------------- Commande crap

function Get-Methodes([string] $dossier) {
    $methodes = New-Object System.Collections.ArrayList
    foreach ($f in Get-ChildItem $dossier -Filter *.xml) {
        [xml] $x = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8)
        $r = $x.CoverageReport
        if ($null -eq $r -or -not $r.Summary.Class) { continue }
        # Fichiers du site seulement (pas le code généré dans obj, comme celui des [GeneratedRegex])
        $fichiers = @($r.Summary.Files.File | Where-Object {
                $_ -and $_.StartsWith($racine, [StringComparison]::OrdinalIgnoreCase) -and $_ -notmatch "[\\/]obj[\\/]"
            })
        if ($fichiers.Count -eq 0) { continue }
        $classe = ($r.Summary.Class -split "\.")[-1]
        foreach ($e in $r.Metrics.Element) {
            if (-not $e.CrapScore) { continue }
            [void] $methodes.Add([pscustomobject]@{
                    Nom        = "$classe.$($e.name)"
                    Relatif    = ConvertTo-Relatif $fichiers[0]
                    Crap       = [double]::Parse($e.CrapScore, $invariant)
                    Complexite = [int]::Parse($e.Cyclomaticcomplexity, $invariant)
                    Lignes     = [double]::Parse($e.Linecoverage, $invariant)
                })
        }
    }
    return , $methodes
}

function Test-ARisque($m) {
    return ($m.Crap -gt $seuilCrap -and $m.Crap -ge $ecartRisque * $m.Complexite) -or
    ($m.Crap -gt $seuilCible -and $m.Crap -ge $ecartPeuCouverte * $m.Complexite)
}

function Format-TableauMethodes($liste) {
    $sortie = New-Object Text.StringBuilder
    [void] $sortie.AppendLine("| Méthode | Fichier | CRAP | Complexité | Lignes couvertes |")
    [void] $sortie.AppendLine("|---|---|---:|---:|---:|")
    foreach ($m in $liste) {
        [void] $sortie.AppendLine("| ``$($m.Nom)`` | $(Format-Lien $m.Relatif) | $(Format-Nombre $m.Crap "0") | $($m.Complexite) | $(Format-Nombre $m.Lignes) % |")
    }
    return $sortie.ToString()
}

# Bilan de la suite d'après le .trx : « 1176 / 1176 » ou « 1175 / 1176, échec : Classe.Test »
function Get-BilanTests([string] $dossier) {
    $trx = Get-ChildItem $dossier -Recurse -Filter *.trx | Select-Object -First 1
    if ($null -eq $trx) { return "inconnu" }
    [xml] $x = [IO.File]::ReadAllText($trx.FullName, [Text.Encoding]::UTF8)
    $compteurs = $x.TestRun.ResultSummary.Counters
    $bilan = "$($compteurs.passed) / $($compteurs.total)"
    $echecs = @($x.TestRun.Results.UnitTestResult | Where-Object { $_.outcome -eq "Failed" } | ForEach-Object {
            ($_.testName -split "\.")[-2..-1] -join "."
        })
    if ($echecs.Count -gt 0) { $bilan += ", échec : " + ($echecs -join ", ") }
    return $bilan
}

function Invoke-Crap {
    $temp = Join-Path $env:TEMP "monsuta-potaru-qualite"
    $resultats = Join-Path $temp "resultats"
    $rapport = Join-Path $racine "coveragereport"
    foreach ($d in @($resultats, $rapport)) {
        if (Test-Path $d) { Remove-Item $d -Recurse -Force }
    }
    Push-Location $racine
    try {
        dotnet tool restore | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore a échoué (outils de dotnet-tools.json)." }
        Write-Output "== Tests avec la couverture (2 min environ)"
        dotnet test "MonsutaPotaru.Tests\MonsutaPotaru.Tests.csproj" --artifacts-path (Join-Path $temp "build") `
            --collect:"XPlat Code Coverage" --results-directory $resultats --logger "trx;LogFileName=tests.trx"
        $couverture = @(Get-ChildItem $resultats -Recurse -Filter coverage.cobertura.xml -ErrorAction SilentlyContinue)
        if ($couverture.Count -eq 0) { throw "Pas de couverture : la compilation a-t-elle échoué ? (voir les messages ci-dessus)" }
        Write-Output "== Rapport de ReportGenerator"
        dotnet reportgenerator "-reports:$(($couverture.FullName) -join ';')" "-targetdir:$rapport" "-reporttypes:Html;Xml" `
            "-classfilters:-System.Text.RegularExpressions.Generated*;-MonsutaPotaru.Migrations.*" "-verbosity:Error"
        if ($LASTEXITCODE -ne 0) { throw "ReportGenerator a échoué (voir les messages ci-dessus)." }
        $commit = (git rev-parse --short HEAD).Trim()
        $modifie = git status --porcelain -- MonsutaPotaru MonsutaPotaru.Tests
    } finally {
        Pop-Location
    }

    $methodes = Get-Methodes $rapport
    $tries = @($methodes | Sort-Object @{ Expression = "Crap"; Descending = $true }, Nom)
    $risque = @($tries | Where-Object { Test-ARisque $_ })
    $couvertes = @($tries | Where-Object { $_.Crap -gt $seuilCrap -and -not (Test-ARisque $_) })
    $plus30 = @($tries | Where-Object { $_.Crap -gt $seuilCrap }).Count
    $plus10 = @($tries | Where-Object { $_.Crap -gt $seuilCible }).Count
    $pire = $tries[0]
    $date = (Get-Date).ToString("yyyy-MM-dd HH:mm")
    if ($modifie) { $commit += " + modifications" }
    $bilanTests = Get-BilanTests $resultats

    $texte = Read-Suivi
    $section = New-Object Text.StringBuilder
    [void] $section.AppendLine("Passe du $date, commit ``$commit``, tests : $bilanTests. Rapport complet : ``coveragereport/index.html``.")
    [void] $section.AppendLine("")
    [void] $section.AppendLine("**$(Format-Nombre $methodes.Count "#,0") méthodes**, $plus30 au-dessus de $seuilCrap, $plus10 au-dessus de $seuilCible ; **$($risque.Count) à risque**.")
    [void] $section.AppendLine("")
    [void] $section.AppendLine("#### Méthodes à risque ($($risque.Count))")
    [void] $section.AppendLine("")
    [void] $section.Append((Format-TableauMethodes $risque))
    [void] $section.AppendLine("")
    [void] $section.AppendLine("#### Grandes méthodes bien couvertes ($($couvertes.Count))")
    [void] $section.AppendLine("")
    [void] $section.AppendLine("CRAP au-dessus de $seuilCrap mais proche de la complexité : c'est la taille qui pèse, pas le manque de tests (grands ``switch`` de données, pages Razor).")
    [void] $section.AppendLine("")
    [void] $section.Append((Format-TableauMethodes $couvertes))
    $texte = Set-Section $texte "crap" $section.ToString()

    $historique = (Get-Section $texte "historique-crap").Trim("`n")
    $historique += "`n| $date | ``$commit`` | $bilanTests | $(Format-Nombre $methodes.Count "#,0") | $plus30 | $plus10 | $($risque.Count) | $(Format-Nombre $pire.Crap "0") (``$($pire.Nom)``) |"
    $texte = Set-Section $texte "historique-crap" $historique

    # File d'attente : les fichiers C# (Stryker ne mute pas les .razor) qui ont une méthode au-dessus de 30 ou à risque
    $parFichier = foreach ($groupe in ($tries | Where-Object { $_.Relatif.EndsWith(".cs") } | Group-Object Relatif)) {
        $leur30 = @($groupe.Group | Where-Object { $_.Crap -gt $seuilCrap }).Count
        $leurRisque = @($groupe.Group | Where-Object { Test-ARisque $_ }).Count
        if ($leur30 -eq 0 -and $leurRisque -eq 0) { continue }
        $leurPire = $groupe.Group[0]
        [pscustomobject]@{
            Relatif = $groupe.Name
            Pire    = "$(Format-Nombre $leurPire.Crap "0") (``$(($leurPire.Nom -split "\.", 2)[1])``)"
            Plus30  = "$leur30"
            Risque  = "$leurRisque"
        }
    }
    $texte = Update-FileAttente $texte @($parFichier)
    Write-Suivi $texte
    Write-Output ""
    Write-Output "Tests : $bilanTests"
    Write-Output "$($methodes.Count) méthodes, $plus30 au-dessus de $seuilCrap, $($risque.Count) à risque ; pire : $($pire.Nom) ($($pire.Crap))."
    Write-Output "Mis à jour : $suivi"
}

# ---------------------------------------------------------------- Commande mutants

function Get-RelatifStryker([string] $chemin) {
    # Passe lancée dans une copie du dépôt : garder ce qui suit le dernier dossier « MonsutaPotaru »
    $m = [regex]::Match($chemin, "(?i)(?:^|[\\/])(MonsutaPotaru[\\/](?:(?!MonsutaPotaru[\\/]).)+)$")
    if ($m.Success) { return $m.Groups[1].Value.Replace("\", "/") }
    return "MonsutaPotaru/" + $chemin.Replace("\", "/").TrimStart("/")
}

function Get-FiltreTests([string] $rapport) {
    if ($Tests) { return $Tests }
    # StrykerOutput\<date>\reports\mutation-report.json : la configuration est à côté de StrykerOutput
    $dossierTests = Split-Path (Split-Path (Split-Path (Split-Path $rapport)))
    $config = Join-Path $dossierTests "stryker-config.json"
    if (Test-Path $config) {
        $json = [IO.File]::ReadAllText($config, [Text.Encoding]::UTF8) | ConvertFrom-Json
        $filtre = $json."stryker-config"."test-case-filter"
        if ($filtre) { return $filtre }
    }
    return ""
}

function Get-DatePasse([string] $rapport) {
    $nomDossier = Split-Path (Split-Path (Split-Path $rapport)) -Leaf
    $date = [datetime]::MinValue
    if ([datetime]::TryParseExact($nomDossier, "yyyy-MM-dd.HH-mm-ss", $invariant, "None", [ref] $date)) {
        return $date.ToString("yyyy-MM-dd")
    }
    return (Get-Item $rapport).LastWriteTime.ToString("yyyy-MM-dd")
}

# Nombre de mutants de chaque statut de Stryker.
function Get-ComptesMutants($mutants) {
    $compte = @{}
    foreach ($s in @("Killed", "Survived", "NoCoverage", "Timeout", "RuntimeError")) {
        $compte[$s] = @($mutants | Where-Object { $_.status -eq $s }).Count
    }
    return $compte
}

# Une ligne par survivant ou non couvert, dans l'ordre du fichier : ligne, statut, mutateur, remplacement (raccourci).
function Format-Survivants($mutants) {
    foreach ($m in ($mutants | Where-Object { $_.status -eq "Survived" -or $_.status -eq "NoCoverage" } |
            Sort-Object { $_.location.start.line })) {
        $remplacement = "$($m.replacement)" -replace "\s+", " "
        if ($remplacement.Length -gt 70) { $remplacement = $remplacement.Substring(0, 70) + "…" }
        "  l. {0,-5} {1,-10} {2} : {3}" -f $m.location.start.line, $m.status, $m.mutatorName, $remplacement
    }
}

function Invoke-Mutants {
    if (-not $Rapport -or -not (Test-Path $Rapport)) {
        throw "Donner le rapport JSON d'une passe Stryker : ...\StrykerOutput\<date>\reports\mutation-report.json (passe lancée avec --reporter json)."
    }
    $Rapport = (Resolve-Path $Rapport).Path
    $json = [IO.File]::ReadAllText($Rapport, [Text.Encoding]::UTF8) | ConvertFrom-Json
    $date = Get-DatePasse $Rapport
    $filtre = Get-FiltreTests $Rapport
    $cellTests = "toute la suite"
    if ($filtre) { $cellTests = "``$($filtre.Replace("|", "\|"))``" }

    $texte = Read-Suivi
    $section = (Get-Section $texte "resultats-mutants").Trim("`n")
    $existantes = Get-LignesTableau $section
    $ajoutees = 0
    foreach ($propriete in $json.files.PSObject.Properties) {
        $mutants = @($propriete.Value.mutants)
        $compte = Get-ComptesMutants $mutants
        $tues = $compte["Killed"] + $compte["RuntimeError"]
        $testes = $tues + $compte["Timeout"] + $compte["Survived"] + $compte["NoCoverage"]
        if ($testes -eq 0) { continue }   # fichier écarté par le filtre « mutate »
        $relatif = Get-RelatifStryker $propriete.Name
        $score = 100.0 * ($tues + $compte["Timeout"]) / $testes
        $empreinte = Get-Empreinte $propriete.Value.source

        Write-Output ""
        Write-Output "$relatif : $(Format-Nombre $score "0.0") % ($testes mutants : $tues tués, $($compte["Timeout"]) en timeout, $($compte["Survived"]) survivants, $($compte["NoCoverage"]) non couverts)"
        Format-Survivants $mutants

        # Le même rapport donné deux fois : même jour, même fichier, même empreinte et mêmes comptes. Une seconde passe
        # après de nouveaux tests garde l'empreinte (le code muté n'a pas changé) mais pas les comptes.
        $cellules = @($date, $relatif, "$(Format-Nombre $score "0.0") %", "$tues", "$($compte["Survived"])", "$($compte["NoCoverage"])",
            "$($compte["Timeout"])", $empreinte)
        $doublon = $existantes | Where-Object {
            (@($_[0], (Get-RelatifDuLien $_[1]), $_[3], $_[4], $_[5], $_[6], $_[7], $_[8].Trim("``")) -join "|") -eq ($cellules -join "|")
        }
        if ($doublon) { Write-Output "  (déjà dans le suivi)"; continue }
        $section += "`n| $date | $(Format-Lien $relatif) | $cellTests | $($cellules[2]) | $($cellules[3]) | $($cellules[4]) | $($cellules[5]) | $($cellules[6]) | ``$empreinte`` | |"
        $ajoutees++
    }
    if ($ajoutees -eq 0 -and -not ($json.files.PSObject.Properties | Select-Object -First 1)) {
        throw "Aucun fichier dans ce rapport : est-ce bien un mutation-report.json de Stryker ?"
    }
    $texte = Set-Section $texte "resultats-mutants" $section
    $texte = Update-FileAttente $texte $null
    Write-Suivi $texte
    Write-Output ""
    Write-Output "$ajoutees ligne(s) ajoutée(s) aux résultats. Mis à jour : $suivi"
    Write-Output "Écrire ce qui reste à faire dans la colonne « Notes » (survivants laissés exprès, mutants équivalents)."
}

if ($Commande -eq "crap") { Invoke-Crap } else { Invoke-Mutants }
