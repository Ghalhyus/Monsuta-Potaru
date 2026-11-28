@echo off
rem Lance qualite-tests.ps1 sans modifier la strategie d'execution des scripts de Windows (autorisation pour cette commande seulement).
rem Usage : outils\qualite-tests.cmd crap
rem         outils\qualite-tests.cmd mutants <chemin du mutation-report.json> [-Tests <filtre>]
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0qualite-tests.ps1" %*
