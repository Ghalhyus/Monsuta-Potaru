// Cris des Pokémon (images/cris, dépôt PokéAPI cries, hors Git : Services/PokemonCries.cs donne l'adresse, ou null sans
// fichier) : clic sur un Pokémon du parc (parc.js), Pokémon envoyé ou mis K.O. en combat (Battles.razor). Pas de bouton du
// son (choix de l'utilisateur) : on baisse celui de l'ordinateur.

const VOLUME = .5;

let current = null; // cri en cours : un nouveau cri le coupe (clics rapides au parc)

/** Joue un cri, à sa vitesse normale (K.O. compris : choix de l'utilisateur). */
export function playCry(url) {
    if (!url) return;
    current?.pause();
    const audio = new Audio(url);
    audio.volume = VOLUME;
    current = audio;
    // Refus du navigateur (aucun clic encore sur la page) ou format illisible (ancien Safari et .ogg) : le Pokémon reste
    // muet, sans rien d'autre à faire.
    audio.play().catch(() => undefined);
}
