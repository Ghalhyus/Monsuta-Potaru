// Son du site : un seul réglage (volume de 0 à 100 %, coupé ou non) pour tout ce qui joue (cris de cris.js, musiques de
// l'animation d'échange d'echange.js). Le bouton du son (Shared/SoundControl.razor) le donne ici : celui du compte pour un
// joueur connecté, celui du navigateur pour un visiteur. Il est aussi recopié dans le navigateur (localStorage), pour
// qu'un cri joué avant que la page n'ait donné le réglage ait déjà le bon volume.

const KEY = "son";
const OLD_TRADE_KEY = "echange-son"; // ancien « son coupé » de l'animation d'échange (« off »)
const DEFAULT_VOLUME = 50;

const listeners = new Set();
let sound = read();

/** Réglage retenu par le navigateur ; à défaut, celui d'origine (50 %, son coupé si l'animation d'échange l'était). */
function read() {
    try {
        const stored = JSON.parse(localStorage.getItem(KEY));
        if (stored && Number.isInteger(stored.volume) && stored.volume >= 0 && stored.volume <= 100)
            return { volume: stored.volume, muted: stored.muted === true };
        return { volume: DEFAULT_VOLUME, muted: localStorage.getItem(OLD_TRADE_KEY) === "off" };
    } catch {
        return { volume: DEFAULT_VOLUME, muted: false }; // stockage refusé ou valeur illisible
    }
}

/** Réglage retenu par le navigateur, relu (un autre onglet a pu le changer) : { volume (0 à 100), muted }. */
export function stored() {
    return read();
}

/**
 * L'ancien « son coupé » de l'animation d'échange, repris une seule fois : vrai s'il était coupé (la clé est retirée,
 * le réglage du son la remplace).
 */
export function takeOldTradeMuted() {
    try {
        const muted = localStorage.getItem(OLD_TRADE_KEY) === "off";
        localStorage.removeItem(OLD_TRADE_KEY);
        return muted;
    } catch {
        return false;
    }
}

/** Applique un réglage (sons en cours compris) et le retient dans le navigateur. */
export function setSound(volume, muted) {
    sound = { volume, muted };
    try {
        localStorage.setItem(KEY, JSON.stringify(sound));
    } catch {
        // stockage refusé : le réglage vaut jusqu'à la fin de la visite
    }
    listeners.forEach(listener => listener());
}

/** Volume à donner à un élément audio (0 à 1) ; 0 quand le son est coupé. */
export function volume() {
    return sound.muted ? 0 : sound.volume / 100;
}

/** Appelé à chaque changement du réglage (un son en cours suit le curseur) ; renvoie de quoi se désabonner. */
export function onSoundChange(listener) {
    listeners.add(listener);
    return () => listeners.delete(listener);
}
