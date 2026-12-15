// Scripts du site, chargés dans le <head> d'App.razor : la politique de sécurité (CSP, SecurityHeaders.cs) interdit tout
// script écrit dans la page, attributs onerror ou onclick compris. Ce fichier est chargé avant le corps de la page, pour
// que l'écouteur des images soit en place avant qu'elles ne se chargent.

// Image absente (à la place de onerror) : data-remplacement="images/pokemon/inconnu.png" la remplace par cette image,
// une seule fois (pas de boucle si l'image de remplacement manque aussi) ; data-cacher-si-absente la cache. Les erreurs
// d'images ne remontent pas : écoutées à la capture, sur tout le document (pages interactives comprises).
document.addEventListener("error", e => {
    const img = e.target;
    if (!(img instanceof HTMLImageElement)) return;
    if ("cacherSiAbsente" in img.dataset) {
        img.style.visibility = "hidden";
        return;
    }
    const replacement = img.dataset.remplacement;
    if (replacement && img.src !== new URL(replacement, document.baseURI).href) img.src = replacement;
}, true);

// Menu (NavMenu.razor) : sur téléphone, un clic dans le menu le referme, sauf sur un menu parent (il déplie ses
// sous-menus). La case .navbar-toggler ouvre et ferme le menu.
document.addEventListener("click", e => {
    if (!(e.target instanceof Element) || !e.target.closest(".nav-scrollable") || e.target.closest("summary")) return;
    document.querySelector(".navbar-toggler")?.click();
});

// Cadre du thème Ardoise (ArdoiseLayout.razor) : tout passe par ici, pour marcher aussi sur les pages du compte (rendu
// statique, sans Blazor interactif).
// - « Replier le menu » : attribut data-menu="replie" de la page, gardé dans un cookie qu'App.razor relit (la page
//   suivante arrive déjà repliée) ;
// - une rubrique (Sauvegardes, Multijoueurs, le compte en bas du menu) s'ouvre et se ferme d'un clic (classe « ouvert ») ;
// - téléphone : le bouton de la barre du haut ouvre le menu par-dessus la page (data-menu-ouvert) ; un clic sur un lien
//   ou à côté le referme ;
// - le menu du compte (élément details) se referme après un clic dedans ou à côté, et avec Échap.
document.addEventListener("click", e => {
    if (!(e.target instanceof Element)) return;
    const root = document.documentElement;
    for (const account of document.querySelectorAll(".ardoise-account[open]")) {
        if (!account.contains(e.target) || e.target.closest(".ardoise-account-menu a, .ardoise-account-menu button"))
            account.open = false;
    }
    if (e.target.closest(".ardoise-collapse")) {
        const collapse = root.dataset.menu !== "replie";
        if (collapse) root.dataset.menu = "replie"; else delete root.dataset.menu;
        document.cookie = collapse ? "menu=replie; path=/; max-age=31536000; samesite=lax" : "menu=; path=/; max-age=0; samesite=lax";
        return;
    }
    const groupTitle = e.target.closest(".ardoise-group-title");
    if (groupTitle) {
        const open = groupTitle.parentElement.classList.toggle("ouvert");
        groupTitle.setAttribute("aria-expanded", open ? "true" : "false");
        return;
    }
    if (e.target.closest(".ardoise-burger")) {
        root.toggleAttribute("data-menu-ouvert");
        return;
    }
    if (e.target.closest(".ardoise-backdrop") || e.target.closest(".ardoise-menu a")) delete root.dataset.menuOuvert;
});
document.addEventListener("keydown", e => {
    if (e.key !== "Escape") return;
    delete document.documentElement.dataset.menuOuvert;
    for (const account of document.querySelectorAll(".ardoise-account[open]")) account.open = false;
});

// Infobulles d'aide (Shared/HelpTip.razor, des éléments details) : une seule ouverte à la fois ; un clic à côté la
// referme (un clic dans la bulle, sur un lien par exemple, la laisse ouverte), Échap aussi, et rend le focus à son « ? ».
document.addEventListener("click", e => {
    if (!(e.target instanceof Element)) return;
    for (const tip of document.querySelectorAll("details.help-tip[open]")) {
        if (!tip.contains(e.target)) tip.open = false;
    }
});
// Bulle ouverte : décalée vers la gauche (ou la droite) si elle dépasse de l'écran, au bord d'un téléphone par exemple.
// L'événement toggle ne remonte pas : écouté à la capture.
document.addEventListener("toggle", e => {
    const tip = e.target;
    if (!(tip instanceof HTMLDetailsElement) || !tip.classList.contains("help-tip") || !tip.open) return;
    const bubble = tip.querySelector(".help-tip-bubble");
    if (!bubble) return;
    // Décalage par left (pas par translate : la position d'avant compterait encore dans la largeur à défiler)
    bubble.style.left = "";
    const margin = 8, rect = bubble.getBoundingClientRect(), width = document.documentElement.clientWidth;
    const shift = Math.max(margin - rect.left, Math.min(0, width - margin - rect.right));
    if (shift !== 0) bubble.style.left = `${Math.round(shift)}px`;
}, true);
document.addEventListener("keydown", e => {
    if (e.key !== "Escape") return;
    for (const tip of document.querySelectorAll("details.help-tip[open]")) {
        tip.open = false;
        if (tip.contains(document.activeElement)) tip.querySelector("summary")?.focus();
    }
});

// Curseur d'une page sans Blazor interactif (« Préférences », volume du son) : le pourcentage à côté (data-pourcent : id de
// l'élément output) suit le curseur.
document.addEventListener("input", e => {
    const range = e.target;
    if (!(range instanceof HTMLInputElement) || !range.dataset.pourcent) return;
    const output = document.getElementById(range.dataset.pourcent);
    if (output) output.textContent = `${range.value} %`;
});

// Cri d'un Pokémon en combat (Battles.razor) : envoyé, ou mis K.O. Le module est chargé au premier cri.
window.playCry = url => import("./cris.js").then(cries => cries.playCry(url));

// Téléchargement d'un fichier envoyé par le serveur (sauvegarde modifiée, .pk5...).
window.downloadFileFromStream = async (fileName, streamRef) => {
    const blob = new Blob([await streamRef.arrayBuffer()]);
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName ?? "";
    a.click();
    URL.revokeObjectURL(url);
};

// Dossier d'un monde Minecraft choisi dans le navigateur (« Transfert », « Mes sauvegardes » : composant
// WorldFolderPicker). Le navigateur donne à la page tous les fichiers du dossier choisi ; seuls ceux dont le site a
// besoin sont ouverts et envoyés : level.dat, l'équipe et le PC (pokemon/...), les statistiques, les succès et le
// Pokédex (pokedex/...) du joueur, sa progression dans le livre de quêtes (ftbquests/...) et les groupes FTB (ftbteams/party/...). Les autres
// ne sont jamais lus et leurs noms ne partent pas. Un dossier sans level.dat à sa racine (pas un monde : « saves »,
// « .minecraft », un dossier personnel choisi par erreur) est refusé sans rien lire. Le serveur revérifie tout
// (CobblemonSave.ZipFromFolder) : chemins, nombre, tailles.
window.watchWorldFolder = (input, component) => {
    const uuid = "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}";
    const wanted = new RegExp(String.raw`^(level\.dat|pokemon/(pcstore|playerpartystore)/[0-9a-f]{2}/${uuid}\.dat(\.old)?|stats/${uuid}\.json|advancements/${uuid}\.json|pokedex/[0-9a-f]{2}/${uuid}\.nbt|ftbquests/${uuid}\.snbt|ftbteams/party/${uuid}\.snbt)$`, "i");
    const maxFiles = 32, maxFileBytes = 4 * 1024 * 1024, maxTotalBytes = 8 * 1024 * 1024 - 65536;
    let pending = null;

    const onChange = async () => {
        const files = Array.from(input.files ?? []);
        input.value = ""; // la page oublie la sélection ; le même dossier peut être choisi de nouveau
        pending = null;
        if (files.length === 0) return;
        const root = files[0].webkitRelativePath.split("/")[0];
        const inside = f => f.webkitRelativePath.startsWith(root + "/") ? f.webkitRelativePath.slice(root.length + 1) : null;
        if (!root || !files.some(f => inside(f) === "level.dat")) {
            component.invokeMethodAsync("OnWorldRefused", "pas-un-monde");
            return;
        }
        const chosen = files.filter(f => { const path = inside(f); return path !== null && wanted.test(path); });
        const total = chosen.reduce((sum, f) => sum + f.size, 0);
        if (chosen.length > maxFiles || chosen.some(f => f.size > maxFileBytes) || total > maxTotalBytes) {
            component.invokeMethodAsync("OnWorldRefused", "trop-gros");
            return;
        }
        const contents = await Promise.all(chosen.map(f => f.arrayBuffer()));
        // « MPW1 », longueur de l'en-tête, en-tête JSON (chemins et tailles), puis les contenus à la suite.
        const header = new TextEncoder().encode(JSON.stringify(chosen.map((f, i) => ({ n: inside(f), s: contents[i].byteLength }))));
        const payload = new Uint8Array(8 + header.length + contents.reduce((sum, c) => sum + c.byteLength, 0));
        payload.set(new TextEncoder().encode("MPW1"), 0);
        new DataView(payload.buffer).setUint32(4, header.length, true);
        payload.set(header, 8);
        let offset = 8 + header.length;
        for (const c of contents) {
            payload.set(new Uint8Array(c), offset);
            offset += c.byteLength;
        }
        pending = payload;
        component.invokeMethodAsync("OnWorldChosen", root);
    };
    input.addEventListener("change", onChange);
    return {
        // Les fichiers préparés, une seule fois (ensuite oubliés).
        take: () => {
            const payload = pending ?? new Uint8Array(0);
            pending = null;
            return payload;
        },
        dispose: () => input.removeEventListener("change", onChange),
    };
};

// Largeur de la fenêtre (« Ma collection ») : 0 pour une fenêtre étroite (téléphone), sinon 1 + le nombre de largeurs
// dépassées, en pixels physiques (une fenêtre plein écran sur un 3440 × 1440 compte pour 3440, quelle que soit la
// mise à l'échelle de Windows ou le zoom : les deux sont compensés par devicePixelRatio). Le composant est prévenu
// à chaque changement de tranche (fenêtre redimensionnée ou déplacée sur un autre écran, téléphone tourné).
window.watchScreenSize = (narrowWidth, windowWidths, component) => {
    const size = () => {
        if (innerWidth < narrowWidth) return 0;
        const physicalWidth = Math.round(innerWidth * devicePixelRatio);
        return 1 + windowWidths.filter(w => physicalWidth > w).length;
    };
    let last = size();
    const onResize = () => {
        const current = size();
        if (current === last) return;
        last = current;
        component.invokeMethodAsync("OnScreenSizeChanged", current);
    };
    addEventListener("resize", onResize);
    return {
        size,
        dispose: () => removeEventListener("resize", onResize),
    };
};

// Nombre de colonnes de la grille automatique d'objets (« Inventaire ») : mesuré sur une grille vide de même largeur
// (.item-grid-probe), dont le navigateur calcule les colonnes avec les règles de .item-grid. Le composant est prévenu
// à chaque changement (fenêtre redimensionnée, journal ouvert ou fermé).
window.watchGridColumns = (probe, component) => {
    const count = () => getComputedStyle(probe).gridTemplateColumns.split(" ").filter(Boolean).length;
    let last = count();
    const observer = new ResizeObserver(() => {
        const current = count();
        if (current === last) return;
        last = current;
        component.invokeMethodAsync("OnGridColumnsChanged", current);
    });
    observer.observe(probe);
    return {
        count,
        dispose: () => observer.disconnect(),
    };
};

// Glisser-déposer des Pokémon : la logique est côté serveur (Bank.razor), qui marque les zones
// acceptant le Pokémon en cours de glissement (.drop-active / .drop-target). Ici, uniquement ce
// que le navigateur exige de façon synchrone (un aller-retour serveur à chaque "dragover" serait trop lent).
const dropZone = e => e.target instanceof Element ? e.target.closest(".drop-active, .drop-target") : null;
document.addEventListener("dragstart", e => {
    if (e.target instanceof Element && e.target.matches(".slot[draggable=true]")) {
        e.dataTransfer.effectAllowed = "move";
        e.dataTransfer.setData("text/plain", ""); // Firefox ne démarre pas le glissement sans données

        // Sélection multiple : image de glissement en forme de pile, avec le nombre de Pokémon emportés.
        const count = e.target.dataset.dragCount;
        if (count) {
            const ghost = e.target.cloneNode(true);
            ghost.className = "slot drag-ghost";
            ghost.style.width = e.target.offsetWidth + "px";
            ghost.style.height = e.target.offsetHeight + "px";
            const badge = document.createElement("span");
            badge.className = "drag-count";
            badge.textContent = count;
            ghost.appendChild(badge);
            document.body.appendChild(ghost);
            e.dataTransfer.setDragImage(ghost, e.offsetX, e.offsetY);
            setTimeout(() => ghost.remove());
        }
    }
});
document.addEventListener("dragover", e => {
    if (dropZone(e)) {
        e.preventDefault(); // autorise le lâcher
        e.dataTransfer.dropEffect = "move";
    }
});
document.addEventListener("drop", e => {
    if (dropZone(e)) e.preventDefault(); // pas de comportement par défaut (texte inséré dans un champ...)
});

// Carte d'une complétion (CompletionMapView.razor) : toute la carte visible dès l'ouverture de la page, sans défiler
// (demande de l'utilisateur : les îles hautes d'Alola débordaient en bas). La distance du haut de la page au haut de la
// carte (--completion-map-top, en pixels) borne sa hauteur dans app.css. Mesurée sur la grille qui la contient (la carte
// elle-même est « sticky » : une fois la page défilée, sa place ne dit plus où elle commence), quand une carte apparaît
// (Blazor la rend après le chargement : un MutationObserver) et quand la fenêtre change de taille.
const fitCompletionMap = () => {
    const anchor = document.querySelector(".completion-map-layout") ?? document.querySelector(".completion-map");
    if (!anchor)
        return;
    const top = Math.round(anchor.getBoundingClientRect().top + window.scrollY);
    document.documentElement.style.setProperty("--completion-map-top", `${top}px`);
};
let completionMapFrame = 0;
const scheduleCompletionMap = () => {
    cancelAnimationFrame(completionMapFrame);
    completionMapFrame = requestAnimationFrame(fitCompletionMap);
};
new MutationObserver(scheduleCompletionMap).observe(document.documentElement, { childList: true, subtree: true });
window.addEventListener("resize", scheduleCompletionMap);
