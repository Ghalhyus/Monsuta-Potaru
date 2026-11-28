// Test de mutation du JavaScript testé par Node (StrykerJS) : lancé depuis la racine du dépôt par outils\stryker-js.cmd.
// Seul parc-modele.js a des tests sans navigateur (MonsutaPotaru.Tests/js/parc-modele.test.mjs, node:test) ; les autres
// scripts de wwwroot/js n'en ont pas, leurs mutants seraient tous « non couverts ».
// Voir docs/claude/ci-cd.md, « Qualité des tests » ; résultats à reporter dans docs/qualite-tests.md
// (outils\qualite-tests.cmd mutants StrykerOutput\js\mutation-report.json).
export default {
    testRunner: "tap",
    // node:test écrit du TAP quand sa sortie n'est pas un terminal : le lanceur « tap » le lit
    tap: { testFiles: ["MonsutaPotaru.Tests/js/*.test.mjs"] },
    coverageAnalysis: "perTest",
    mutate: ["MonsutaPotaru/wwwroot/js/parc-modele.js"],
    // Copie de travail réduite à ce que les tests lisent : le module, les cartes du parc, les tests (pas les images ni
    // les sauvegardes). Syntaxe de .gitignore : un dossier exclu ne peut pas être réinclus, d'où l'exclusion par niveau.
    ignorePatterns: [
        "/*", "!/MonsutaPotaru", "!/MonsutaPotaru.Tests",
        "/MonsutaPotaru/*", "!/MonsutaPotaru/wwwroot",
        "/MonsutaPotaru/wwwroot/*", "!/MonsutaPotaru/wwwroot/js", "!/MonsutaPotaru/wwwroot/parc",
        "/MonsutaPotaru.Tests/*", "!/MonsutaPotaru.Tests/js",
    ],
    tempDirName: "outils/stryker-js/.stryker-tmp",
    reporters: ["html", "json", "progress", "clear-text"],
    htmlReporter: { fileName: "StrykerOutput/js/mutation-report.html" },
    jsonReporter: { fileName: "StrykerOutput/js/mutation-report.json" },
    clearTextReporter: { reportTests: false, reportMutants: false },
    concurrency: 4,
};
