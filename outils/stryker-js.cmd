@echo off
rem Test de mutation du JavaScript (StrykerJS) sur parc-modele.js, depuis la racine du depot.
rem Premiere fois sur un poste : npm ci --ignore-scripts --prefix outils\stryker-js
rem Rapport : StrykerOutput\js\mutation-report.html ; suivi : outils\qualite-tests.cmd mutants StrykerOutput\js\mutation-report.json
cd /d "%~dp0.."
if not exist "%~dp0stryker-js\node_modules\@stryker-mutator\core" (
    echo StrykerJS n'est pas installe : npm ci --ignore-scripts --prefix outils\stryker-js
    exit /b 1
)
node "%~dp0stryker-js\node_modules\@stryker-mutator\core\bin\stryker.js" run "%~dp0stryker-js\stryker.config.mjs" %*
