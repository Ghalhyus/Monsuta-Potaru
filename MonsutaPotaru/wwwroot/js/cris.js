// Cris des Pokémon (images/cris, dépôt PokéAPI cries, hors Git : Services/PokemonCries.cs donne l'adresse, ou null sans
// fichier) : clic sur un Pokémon du parc (parc.js), Pokémon envoyé ou mis K.O. en combat (Battles.razor), cible trouvée
// au cache-cache (HideSeek.razor). Volume : le réglage du son du site (son.js, bouton du son des pages).

import { onSoundChange, volume } from "./son.js";

let current = null; // cri en cours : un nouveau cri le coupe (clics rapides au parc)

// Le curseur bouge pendant un cri : il suit.
onSoundChange(() => {
    if (current) current.volume = volume();
});

/** Joue un cri, à sa vitesse normale (K.O. compris : choix de l'utilisateur) ; rien quand le son est coupé ou à 0 %. */
export function playCry(url) {
    if (!url) return;
    current?.pause();
    current = null;
    if (volume() === 0) return;
    const audio = new Audio(url);
    audio.volume = volume();
    current = audio;
    // Refus du navigateur (aucun clic encore sur la page) ou format illisible (ancien Safari et .ogg) : le Pokémon reste
    // muet, sans rien d'autre à faire.
    audio.play().catch(() => undefined);
}
