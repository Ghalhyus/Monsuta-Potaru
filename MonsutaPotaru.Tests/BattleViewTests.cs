using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Traduction du protocole de Showdown par <see cref="BattleView"/>, sans le simulateur : chaque ligne donne la phrase de
/// Pokémon Platine que le joueur lit, et l'état du terrain (PV, statut, Pokémon restants, météo, issue) qu'il voit.
/// Les combats au hasard de <c>BattleTests</c> vérifient seulement qu'aucune ligne ne reste sans traduction.
/// </summary>
public sealed class BattleViewTests
{
    /// <summary>Sacha (p1, 3 Pokémon) envoie Pika contre Abo d'Ondine (p2, 2 Pokémon).</summary>
    private static readonly string[] Start =
    [
        "|player|p1|Sacha||", "|player|p2|Ondine||", "|teamsize|p1|3", "|teamsize|p2|2",
        "|switch|p1a: Pika|Pikachu, L50, M|110/110", "|switch|p2a: Abo|Ekans, L48, F|100/100",
    ];

    private static List<BattleLine> Parse(IEnumerable<string> protocol) => [.. protocol.Select(BattleLine.Parse)];

    /// <summary>Vue d'un joueur après le début du combat (<see cref="Start"/>).</summary>
    private static BattleView Watching(string viewer = "p1")
    {
        var view = new BattleView(viewer);
        view.Apply(Parse(Start));
        return view;
    }

    /// <summary>Textes affichés pour ces lignes, vues par Sacha après le début du combat (null : étape sans message).</summary>
    private static List<string?> Texts(params string[] protocol) => [.. Watching().Apply(Parse(protocol)).Select(s => s.Text)];

    // ---------- Phrases ----------

    /// <summary>Lignes du combat entier, des côtés du terrain, de la météo, des PV, du statut et des formes.</summary>
    [Theory]
    [InlineData("|-clearallboost", "Les changements de stats sont annulés !")]
    [InlineData("|-nothing", "Mais rien ne se passe !")]
    [InlineData("|-ohko|p2a: Abo", "C'est un K.O. en un coup !")]
    [InlineData("|-weather|RainDance", "Il commence à pleuvoir !")]
    [InlineData("|-weather|SunnyDay", "Le soleil brille !")]
    [InlineData("|-weather|Sandstorm", "Une tempête de sable se lève !")]
    [InlineData("|-weather|Hail", "Il commence à grêler !")]
    [InlineData("|-weather|DeltaStream", "Le temps change !")]
    [InlineData("|-weather|RainDance|[upkeep]", "La pluie continue de tomber.")]
    [InlineData("|-weather|SunnyDay|[upkeep]", "Le soleil brille fort.")]
    [InlineData("|-weather|Sandstorm|[upkeep]", "La tempête de sable fait rage.")]
    [InlineData("|-weather|Hail|[upkeep]", "La grêle continue de tomber.")]
    [InlineData("|-weather|Sandstorm|[from] ability: Sand Stream|[of] p2a: Abo", "Sable Volant d'Abo ennemi ! Une tempête de sable se lève !")]
    [InlineData("|-sidestart|p2: Ondine|move: Light Screen", "Mur Lumière renforce la Défense Spéciale de l'équipe ennemie !")]
    [InlineData("|-sidestart|p2: Ondine|Spikes", "Des Picots s'éparpillent autour de l'équipe ennemie !")]
    [InlineData("|-sidestart|p1: Sacha|Mist", "Ton équipe est enveloppée de Brume !")]
    [InlineData("|-sidestart|p2: Ondine|Safeguard", "L'équipe ennemie est protégée par Rune Protect !")]
    [InlineData("|-sidestart|p1: Sacha|move: Lucky Chant", "Air Veinard agit sur ton équipe !")]
    [InlineData("|-sideend|p2: Ondine|Spikes", "Les Picots autour de l'équipe ennemie disparaissent !")]
    [InlineData("|-sideend|p1: Sacha|Reflect", "L'effet de Protection sur ton équipe prend fin !")]
    [InlineData("|-fieldactivate|move: Pay Day", "Des pièces sont éparpillées partout !")]
    [InlineData("|-fieldactivate|move: Perish Song", "Tous les Pokémon qui entendent le Requiem seront K.O. dans trois tours !")]
    [InlineData("|move|p2a: Abo|Thunderbolt|p1a: Pika", "Abo ennemi utilise Tonnerre !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] brn", "Pika souffre de sa brûlure !")]
    [InlineData("|-damage|p1a: Pika|50/110 psn|[from] psn", "Pika souffre du poison !")]
    [InlineData("|-damage|p1a: Pika|50/110 tox|[from] tox", "Pika souffre du poison !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] Leech Seed|[of] p2a: Abo", "Vampigraine draine l'énergie de Pika !")]
    [InlineData("|-damage|p2a: Abo|50/100|[from] Sandstorm", "La tempête de sable frappe Abo ennemi !")]
    [InlineData("|-damage|p2a: Abo|50/100|[from] Hail", "La grêle frappe Abo ennemi !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] Recoil", "Pika est blessé par le contrecoup !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] confusion", "Il se blesse dans sa confusion !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] Spikes", "Pika est blessé par les Picots !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] Curse", "Pika est touché par la malédiction !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] Nightmare", "Pika est pris dans un cauchemar !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] ability: Liquid Ooze|[of] p2a: Abo", "Pika aspire le Suintement !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] ability: Rough Skin|[of] p2a: Abo", "Pika est blessé par Peau Dure d'Abo ennemi !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] ability: Rough Skin", "Pika est blessé par Peau Dure de Pika !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] item: Rocky Helmet", "Pika est blessé par Casque Brut !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] move: Struggle", "Pika est blessé par Lutte !")]
    [InlineData("|-damage|p1a: Pika|50/110|[from] Salt Cure", "Pika est blessé !")]
    [InlineData("|-heal|p1a: Pika|80/110", "Pika récupère des PV !")]
    [InlineData("|-heal|p1a: Pika|80/110|[from] drain|[of] p2a: Abo", "L'énergie d'Abo ennemi est drainée !")]
    [InlineData("|-heal|p1a: Pika|80/110|[from] drain", "L'énergie de Pika est drainée !")]
    [InlineData("|-heal|p1a: Pika|80/110|[from] Ingrain", "Pika absorbe des nutriments avec ses racines !")]
    [InlineData("|-heal|p1a: Pika|80/110|[from] move: Wish|[wisher] Raichu", "Le vœu de Raichu se réalise !")]
    [InlineData("|-heal|p2a: Abo|80/100|[from] move: Wish", "Le vœu d'Abo se réalise !")]
    [InlineData("|-heal|p1a: Pika|80/110|[from] item: Sitrus Berry", "Pika récupère des PV !")]
    [InlineData("|-heal|p1a: Pika|80/110|[from] item: Leftovers", "Pika récupère des PV grâce à Restes !")]
    [InlineData("|-heal|p1a: Pika|80/110|[from] ability: Volt Absorb|[of] p2a: Abo", "Absorbe-Volt de Pika lui rend des PV !")]
    [InlineData("|-heal|p1a: Pika|80/110|[from] move: Rest", "Pika récupère des PV !")]
    [InlineData("|-status|p2a: Abo|brn", "Abo ennemi est brûlé !")]
    [InlineData("|-status|p2a: Abo|par", "Abo ennemi est paralysé ! Il aura du mal à attaquer !")]
    [InlineData("|-status|p2a: Abo|slp", "Abo ennemi s'endort !")]
    [InlineData("|-status|p2a: Abo|frz", "Abo ennemi est gelé !")]
    [InlineData("|-status|p2a: Abo|psn", "Abo ennemi est empoisonné !")]
    [InlineData("|-status|p2a: Abo|tox", "Abo ennemi est gravement empoisonné !")]
    [InlineData("|-status|p2a: Abo|xyz", "Abo ennemi est xyz !")]
    [InlineData("|-status|p2a: Abo|slp|[from] move: Rest", "Abo ennemi s'endort et récupère des PV !")]
    [InlineData("|-status|p2a: Abo|slp|[from] move: Yawn", "Abo ennemi s'endort !")]
    [InlineData("|-status|p2a: Abo|brn|[from] ability: Flame Body|[of] p1a: Pika", "Abo ennemi est brûlé par Corps Ardent de Pika !")]
    [InlineData("|-status|p2a: Abo|slp|[from] ability: Effect Spore|[of] p1a: Pika", "Abo ennemi est endormi par Pose Spore de Pika !")]
    [InlineData("|-status|p2a: Abo|frz|[from] ability: Synchronize", "Abo ennemi est gelé par Synchro d'Abo ennemi !")]
    [InlineData("|-status|p2a: Abo|psn|[from] ability: Poison Point|[of] p1a: Pika", "Abo ennemi est empoisonné par Point Poison de Pika !")]
    [InlineData("|-status|p2a: Abo|tox|[from] ability: Synchronize|[of] p1a: Pika", "Abo ennemi est gravement empoisonné par Synchro de Pika !")]
    [InlineData("|-curestatus|p1a: Pika|slp|[msg]", "Pika se réveille !")]
    [InlineData("|-curestatus|p1a: Pika|frz|[msg]", "Pika dégèle !")]
    [InlineData("|-curestatus|p1a: Pika|par|[msg]", "Pika n'est plus paralysé !")]
    [InlineData("|-curestatus|p1a: Pika|brn|[msg]", "Pika n'est plus brûlé !")]
    [InlineData("|-curestatus|p1a: Pika|tox|[msg]", "Pika n'est plus empoisonné !")]
    [InlineData("|-curestatus|p1a: Pika|par|[from] ability: Natural Cure", "Médic Nature de Pika ! Pika n'est plus paralysé !")]
    [InlineData("|-cureteam|p1a: Pika|[from] move: Aromatherapy", "Une odeur apaisante se répand !")]
    [InlineData("|-cureteam|p1a: Pika|[from] move: Heal Bell", "Un carillon retentit !")]
    [InlineData("|-formechange|p2a: Abo|Castform-Rainy", "Abo ennemi change de forme !")]
    [InlineData("|-sethp|p1a: Pika|60/110|[from] move: Pain Split", "Les deux Pokémon partagent leurs PV !")]
    public void BattleLines_InFrench(string line, string expected) => Assert.Equal([expected], Texts(line));

    /// <summary>Statistiques, effets qui commencent et qui finissent.</summary>
    [Theory]
    [InlineData("|-boost|p1a: Pika|atk|0", "L'Attaque de Pika ne peut plus augmenter !")]
    [InlineData("|-unboost|p1a: Pika|def|0", "La Défense de Pika ne peut plus baisser !")]
    [InlineData("|-boost|p1a: Pika|spe|1", "La Vitesse de Pika augmente !")]
    [InlineData("|-unboost|p1a: Pika|spa|1", "L'Attaque Spéciale de Pika baisse !")]
    [InlineData("|-boost|p1a: Pika|spd|2", "La Défense Spéciale de Pika augmente beaucoup !")]
    [InlineData("|-unboost|p1a: Pika|spd|2", "La Défense Spéciale de Pika baisse beaucoup !")]
    [InlineData("|-boost|p1a: Pika|accuracy|3", "La Précision de Pika augmente énormément !")]
    [InlineData("|-unboost|p2a: Abo|evasion|3", "L'Esquive d'Abo ennemi baisse énormément !")]
    [InlineData("|-boost|p1a: Pika|foo|x", "Le foo de Pika augmente !")]
    [InlineData("|-setboost|p1a: Pika|atk|6|[from] move: Belly Drum", "Pika sacrifie des PV et maximise son Attaque !")]
    [InlineData("|-clearnegativeboost|p2a: Abo", "Les baisses de stats d'Abo ennemi sont annulées !")]
    [InlineData("|-copyboost|p1a: Pika|p2a: Abo", "Pika copie les changements de stats d'Abo ennemi !")]
    [InlineData("|-start|p1a: Pika|perish3", "Le compte à rebours de Pika passe à 3 !")]
    [InlineData("|-start|p1a: Pika|stockpile2", "Pika a stocké 2 fois !")]
    [InlineData("|-start|p2a: Abo|confusion", "Abo ennemi devient confus !")]
    [InlineData("|-start|p2a: Abo|confusion|[fatigue]", "Abo ennemi est épuisé et devient confus !")]
    [InlineData("|-start|p1a: Pika|Substitute", "Pika crée un clone !")]
    [InlineData("|-start|p2a: Abo|move: Leech Seed", "Abo ennemi est infecté par Vampigraine !")]
    [InlineData("|-start|p1a: Pika|Disable|Thunderbolt", "Tonnerre de Pika est bloquée !")]
    [InlineData("|-start|p1a: Pika|Encore", "Pika subit l'effet d'Encore !")]
    [InlineData("|-start|p1a: Pika|move: Taunt", "Pika est provoqué !")]
    [InlineData("|-start|p1a: Pika|Torment", "Pika est tourmenté !")]
    [InlineData("|-start|p1a: Pika|move: Yawn", "Pika commence à somnoler…")]
    [InlineData("|-start|p1a: Pika|move: Focus Energy", "Pika se concentre !")]
    [InlineData("|-start|p1a: Pika|Attract|[from] ability: Cute Charm|[of] p2a: Abo", "Pika tombe amoureux d'Abo ennemi grâce à Joli Sourire !")]
    [InlineData("|-start|p1a: Pika|Attract|[from] ability: Cute Charm", "Pika tombe amoureux de Pika grâce à Joli Sourire !")]
    [InlineData("|-start|p1a: Pika|Attract|[from] item: Destiny Knot", "Pika tombe amoureux !")]
    [InlineData("|-start|p1a: Pika|Curse|[of] p2a: Abo", "Abo ennemi sacrifie des PV et maudit Pika !")]
    [InlineData("|-start|p1a: Pika|Curse", "Pika sacrifie des PV et maudit Pika !")]
    [InlineData("|-start|p1a: Pika|Nightmare", "Pika fait un cauchemar !")]
    [InlineData("|-start|p1a: Pika|Foresight", "Pika est identifié !")]
    [InlineData("|-start|p1a: Pika|Bide", "Pika accumule de l'énergie !")]
    [InlineData("|-start|p1a: Pika|Uproar", "Pika provoque un brouhaha !")]
    [InlineData("|-start|p1a: Pika|Uproar|[upkeep]", "Pika fait toujours un brouhaha !")]
    [InlineData("|-start|p1a: Pika|Charge", "Pika se charge d'électricité !")]
    [InlineData("|-start|p1a: Pika|move: Ingrain", "Pika plante ses racines !")]
    [InlineData("|-start|p1a: Pika|move: Imprison", "Pika scelle les capacités de son adversaire !")]
    [InlineData("|-start|p1a: Pika|Mud Sport", "L'électricité perd de sa puissance !")]
    [InlineData("|-start|p1a: Pika|Water Sport", "Le feu perd de sa puissance !")]
    [InlineData("|-start|p1a: Pika|Future Sight", "Pika prévoit une attaque !")]
    [InlineData("|-start|p1a: Pika|Doom Desire", "Pika choisit Vœu Destructeur comme destin !")]
    [InlineData("|-start|p1a: Pika|typechange|Water", "Pika devient de type Eau !")]
    [InlineData("|-start|p1a: Pika|ability: Flash Fire", "Torche de Pika renforce ses attaques Feu !")]
    [InlineData("|-end|p1a: Pika|confusion", "Pika n'est plus confus !")]
    [InlineData("|-end|p2a: Abo|Substitute", "Le clone d'Abo ennemi disparaît…")]
    [InlineData("|-end|p1a: Pika|Disable", "Pika n'est plus entravé !")]
    [InlineData("|-end|p1a: Pika|Encore", "L'effet d'Encore sur Pika prend fin !")]
    [InlineData("|-end|p1a: Pika|move: Taunt", "Pika n'est plus provoqué !")]
    [InlineData("|-end|p1a: Pika|Attract", "Pika n'est plus amoureux !")]
    [InlineData("|-end|p1a: Pika|move: Bind", "Pika est libéré de Étreinte !")]
    [InlineData("|-end|p1a: Pika|move: Wrap", "Pika est libéré de Ligotage !")]
    [InlineData("|-end|p1a: Pika|move: Clamp", "Pika est libéré de Claquoir !")]
    [InlineData("|-end|p1a: Pika|move: Fire Spin", "Pika est libéré de Danse Flammes !")]
    [InlineData("|-end|p1a: Pika|move: Whirlpool", "Pika est libéré de Siphon !")]
    [InlineData("|-end|p1a: Pika|move: Sand Tomb", "Pika est libéré de Tourbi-Sable !")]
    [InlineData("|-end|p1a: Pika|Nightmare", "Pika ne fait plus de cauchemar !")]
    [InlineData("|-end|p1a: Pika|Uproar", "Pika se calme !")]
    [InlineData("|-end|p1a: Pika|Bide", "Pika libère l'énergie accumulée !")]
    [InlineData("|-end|p1a: Pika|move: Future Sight", "Pika subit l'attaque Prescience !")]
    [InlineData("|-end|p1a: Pika|move: Doom Desire", "Pika subit Vœu Destructeur !")]
    public void BoostsAndEffects_InFrench(string line, string expected) => Assert.Equal([expected], Texts(line));

    /// <summary>Effets qui agissent, coups, objets, talents, attaques empêchées.</summary>
    [Theory]
    [InlineData("|-activate|p1a: Pika|move: Protect", "Pika se protège !")]
    [InlineData("|-activate|p1a: Pika|Substitute|[damage]", "Le clone encaisse les dégâts à la place de Pika !")]
    [InlineData("|-activate|p2a: Abo|confusion", "Abo ennemi est confus !")]
    [InlineData("|-activate|p1a: Pika|trapped", "Pika ne peut plus s'enfuir !")]
    [InlineData("|-activate|p1a: Pika|move: Attract|[of] p2a: Abo", "Pika est amoureux d'Abo ennemi !")]
    [InlineData("|-activate|p2a: Abo|move: Beat Up|[of] Raichu", "Attaque de Raichu !")]
    [InlineData("|-activate|p1a: Pika|move: Bide", "Pika accumule de l'énergie !")]
    [InlineData("|-activate|p1a: Pika|move: Bind|[of] p2a: Abo", "Pika est ligoté par Abo ennemi !")]
    [InlineData("|-activate|p2a: Abo|move: Wrap|[of] p1a: Pika", "Abo ennemi est ligoté par Pika !")]
    [InlineData("|-activate|p1a: Pika|move: Clamp|[of] p2a: Abo", "Abo ennemi serre Pika dans sa coquille !")]
    [InlineData("|-activate|p1a: Pika|move: Fire Spin|[of] p2a: Abo", "Pika est piégé dans le tourbillon de flammes !")]
    [InlineData("|-activate|p1a: Pika|move: Whirlpool|[of] p2a: Abo", "Pika est piégé dans le tourbillon !")]
    [InlineData("|-activate|p1a: Pika|move: Sand Tomb|[of] p2a: Abo", "Pika est piégé par Tourbi-Sable !")]
    [InlineData("|-activate|p1a: Pika|move: Destiny Bond", "Pika emmène son adversaire avec lui !")]
    [InlineData("|-activate|p1a: Pika|move: Endure", "Pika tient bon !")]
    [InlineData("|-activate|p2a: Abo|move: Grudge|Thunderbolt", "Tonnerre d'Abo ennemi perd tous ses PP à cause de la rancune !")]
    [InlineData("|-activate|p1a: Pika|move: Heal Bell", "Un carillon retentit !")]
    [InlineData("|-activate|p1a: Pika|move: Ingrain", "Pika est retenu par ses racines !")]
    [InlineData("|-activate|p1a: Pika|move: Lock-On|[of] p2a: Abo", "Pika vise Abo ennemi !")]
    [InlineData("|-activate|p1a: Pika|move: Mind Reader|[of] p2a: Abo", "Pika vise Abo ennemi !")]
    [InlineData("|-activate|p1a: Pika|move: Magnitude|7", "Ampleur 7 !")]
    [InlineData("|-activate|p1a: Pika|move: Mimic|Surf", "Pika apprend Surf !")]
    [InlineData("|-activate|p1a: Pika|move: Mist", "Pika est protégé par la Brume !")]
    [InlineData("|-activate|p1a: Pika|move: Safeguard", "Pika est protégé par Rune Protect !")]
    [InlineData("|-activate|p1a: Pika|move: Snatch|[of] p2a: Abo", "Pika vole la capacité d'Abo ennemi !")]
    [InlineData("|-activate|p2a: Abo|move: Spite|Thunderbolt|4", "Dépit fait perdre 4 PP à Tonnerre d'Abo ennemi !")]
    [InlineData("|-activate|p1a: Pika|move: Trick|[of] p2a: Abo", "Pika échange son objet avec Abo ennemi !")]
    [InlineData("|-activate|p1a: Pika|move: Skill Swap|[of] p2a: Abo", "Pika échange son talent avec Abo ennemi !")]
    [InlineData("|-activate|p1a: Pika|move: Skill Swap", "Pika échange son talent avec son adversaire !")]
    [InlineData("|-activate|p1a: Pika|move: Pain Split", "Les deux Pokémon partagent leurs PV !")]
    [InlineData("|-activate|p2a: Abo|move: Pursuit", "Abo ennemi est rattrapé par Poursuite avant de revenir !")]
    [InlineData("|-activate|p1a: Pika|item: Leppa Berry|Thunderbolt", "Pika restaure les PP de Tonnerre avec Baie Mepo !")]
    [InlineData("|-activate|p1a: Pika|item: Quick Claw", "Vive Griffe de Pika agit !")]
    [InlineData("|-activate|p2a: Abo|ability: Suction Cups", "Abo ennemi s'accroche avec Ventouse !")]
    [InlineData("|-activate|p2a: Abo|ability: Synchronize", "Synchro d'Abo ennemi !")]
    [InlineData("|-singleturn|p1a: Pika|move: Protect", "Pika se protège !")]
    [InlineData("|-singleturn|p1a: Pika|move: Endure", "Pika se prépare à encaisser les coups !")]
    [InlineData("|-singleturn|p1a: Pika|move: Focus Punch", "Pika se concentre au maximum !")]
    [InlineData("|-singleturn|p1a: Pika|move: Magic Coat", "Pika s'entoure d'un reflet magique !")]
    [InlineData("|-singleturn|p1a: Pika|Snatch", "Pika attend que son adversaire agisse !")]
    [InlineData("|-singlemove|p1a: Pika|Destiny Bond", "Pika veut emmener son adversaire avec lui !")]
    [InlineData("|-singlemove|p1a: Pika|move: Grudge", "Pika veut que son adversaire lui garde rancune !")]
    [InlineData("|-prepare|p1a: Pika|Solar Beam", "Pika absorbe la lumière !")]
    [InlineData("|-prepare|p1a: Pika|Fly", "Pika s'envole !")]
    [InlineData("|-prepare|p1a: Pika|Dig", "Pika creuse un trou !")]
    [InlineData("|-prepare|p1a: Pika|Dive", "Pika plonge !")]
    [InlineData("|-prepare|p1a: Pika|Bounce", "Pika bondit !")]
    [InlineData("|-prepare|p1a: Pika|Razor Wind", "Pika crée un tourbillon !")]
    [InlineData("|-prepare|p1a: Pika|Skull Bash", "Pika baisse la tête !")]
    [InlineData("|-prepare|p1a: Pika|Sky Attack", "Pika est entouré d'une lumière intense !")]
    [InlineData("|-prepare|p1a: Pika|Meteor Beam", "Pika se prépare à attaquer !")]
    [InlineData("|-crit|p2a: Abo", "Coup critique !")]
    [InlineData("|-supereffective|p2a: Abo", "C'est super efficace !")]
    [InlineData("|-resisted|p2a: Abo", "Ce n'est pas très efficace…")]
    [InlineData("|-notarget|p1a: Pika", "Mais il n'y a pas de cible…")]
    [InlineData("|-hitcount|p2a: Abo|3", "Touché 3 fois !")]
    [InlineData("|-immune|p2a: Abo", "Ça n'affecte pas Abo ennemi…")]
    [InlineData("|-immune|p2a: Abo|[from] ability: Levitate", "Ça n'affecte pas Abo ennemi grâce à Lévitation !")]
    [InlineData("|-immune|p2a: Abo|confusion", "Abo ennemi ne peut pas être confus !")]
    [InlineData("|-miss|p1a: Pika|p2a: Abo", "Abo ennemi évite l'attaque !")]
    [InlineData("|-miss|p1a: Pika", "L'attaque de Pika échoue !")]
    [InlineData("|-fail|p2a: Abo|unboost|[from] ability: Clear Body|[of] p2a: Abo", "Corps Sain d'Abo ennemi empêche la baisse de ses stats !")]
    [InlineData("|-fail|p2a: Abo|slp|[from] ability: Insomnia|[of] p2a: Abo", "Insomnia d'Abo ennemi l'en empêche !")]
    [InlineData("|-fail|p2a: Abo|brn", "Abo ennemi est déjà brûlé !")]
    [InlineData("|-fail|p2a: Abo|par", "Abo ennemi est déjà paralysé !")]
    [InlineData("|-fail|p2a: Abo|slp", "Abo ennemi est déjà endormi !")]
    [InlineData("|-fail|p2a: Abo|frz", "Abo ennemi est déjà gelé !")]
    [InlineData("|-fail|p2a: Abo|psn", "Abo ennemi est déjà empoisonné !")]
    [InlineData("|-fail|p2a: Abo|tox", "Abo ennemi est déjà gravement empoisonné !")]
    [InlineData("|-fail|p2a: Abo|heal", "Les PV d'Abo ennemi sont déjà au maximum !")]
    [InlineData("|-fail|p2a: Abo|unboost", "Les stats d'Abo ennemi ne baissent pas !")]
    [InlineData("|-fail|p1a: Pika|move: Substitute|[weak]", "Pika n'a pas assez de PV pour créer un clone !")]
    [InlineData("|-fail|p1a: Pika|move: Substitute", "Pika a déjà un clone !")]
    [InlineData("|-fail|p1a: Pika", "Mais cela échoue !")]
    [InlineData("|-item|p1a: Pika|Leftovers|[from] move: Trick", "Pika obtient Restes !")]
    [InlineData("|-item|p1a: Pika|Leftovers|[from] move: Thief|[of] p2a: Abo", "Pika vole Restes d'Abo ennemi !")]
    [InlineData("|-item|p1a: Pika|Leftovers|[from] move: Covet|[of] p2a: Abo", "Pika vole Restes d'Abo ennemi !")]
    [InlineData("|-item|p1a: Pika|Leftovers|[from] move: Recycle", "Pika recycle Restes !")]
    [InlineData("|-enditem|p1a: Pika|Sitrus Berry|[eat]", "Pika mange Baie Sitrus !")]
    [InlineData("|-enditem|p1a: Pika|Leftovers|[from] move: Knock Off|[of] p2a: Abo", "Abo ennemi fait tomber Restes de Pika !")]
    [InlineData("|-enditem|p1a: Pika|White Herb", "Pika retrouve ses stats grâce à Herbe Blanche !")]
    [InlineData("|-enditem|p1a: Pika|Mental Herb", "Pika retrouve ses esprits grâce à Herbe Mental !")]
    [InlineData("|-enditem|p1a: Pika|Focus Band", "Pika utilise Bandeau !")]
    [InlineData("|-ability|p1a: Pika|Intimidate|[from] ability: Trace|[of] p2a: Abo", "Pika copie Intimidation d'Abo ennemi grâce à Calque !")]
    [InlineData("|-ability|p1a: Pika|Intimidate|[from] move: Role Play|[of] p2a: Abo", "Pika copie le talent Intimidation d'Abo ennemi !")]
    [InlineData("|-ability|p1a: Pika|Intimidate|[from] move: Skill Swap|[of] p2a: Abo", "Pika obtient le talent Intimidation !")]
    [InlineData("|-ability|p1a: Pika|Pressure", "Pika exerce une pression !")]
    [InlineData("|-ability|p2a: Abo|Intimidate|boost", "Intimidation d'Abo ennemi !")]
    [InlineData("|-transform|p1a: Pika|p2a: Abo", "Pika se transforme en Abo !")]
    [InlineData("|cant|p1a: Pika|slp", "Pika dort profondément.")]
    [InlineData("|cant|p1a: Pika|frz", "Pika est gelé !")]
    [InlineData("|cant|p1a: Pika|par", "Pika est paralysé ! Il ne peut pas attaquer !")]
    [InlineData("|cant|p1a: Pika|recharge", "Pika doit se reposer !")]
    [InlineData("|cant|p1a: Pika|flinch", "Pika a peur ! Il ne peut pas attaquer !")]
    [InlineData("|cant|p1a: Pika|Attract", "Pika est trop amoureux pour attaquer !")]
    [InlineData("|cant|p1a: Pika|ability: Truant", "Pika paresse !")]
    [InlineData("|cant|p1a: Pika|Disable|Thunderbolt", "Tonnerre de Pika est bloquée !")]
    [InlineData("|cant|p1a: Pika|move: Taunt|Thunderbolt", "Pika ne peut pas utiliser Tonnerre à cause de la provocation !")]
    [InlineData("|cant|p1a: Pika|move: Imprison|Thunderbolt", "Pika ne peut pas utiliser Tonnerre : elle est scellée !")]
    [InlineData("|cant|p1a: Pika|Focus Punch", "Pika perd sa concentration et ne peut pas attaquer !")]
    [InlineData("|cant|p1a: Pika|nopp", "Il n'y a plus de PP pour cette capacité !")]
    [InlineData("|cant|p1a: Pika|Sky Drop", "Pika ne peut pas attaquer !")]
    public void FighterMessages_InFrench(string line, string expected) => Assert.Equal([expected], Texts(line));

    /// <summary>« de » devant une consonne, « d' » devant une voyelle, accentuée ou en majuscule.</summary>
    [Theory]
    [InlineData("Pika", "de Pika")]
    [InlineData("Évoli", "d'Évoli")]
    [InlineData("élan", "d'élan")]
    [InlineData("Ursa", "d'Ursa")]
    [InlineData("Yoyo", "d'Yoyo")]
    public void Elision_BeforeAVowel(string name, string expected)
    {
        var view = new BattleView("p1");
        view.Apply(Parse([$"|switch|p1a: {name}|Eevee, L20|50/50"]));
        Assert.Equal([$"La Vitesse {expected} augmente !"], view.Apply(Parse([$"|-boost|p1a: {name}|spe|1"])).Select(s => s.Text));
    }

    // ---------- Lignes sans message ----------

    /// <summary>Lignes que le jeu passe sous silence : aucune étape, et rien n'est noté comme intraduisible.</summary>
    [Theory]
    [InlineData("|-anim|p1a: Pika|Thunderbolt|p2a: Abo")]
    [InlineData("|-mustrecharge|p1a: Pika")]
    [InlineData("|-hint|Some hint")]
    [InlineData("|-message|Ondine forfeited.")]
    [InlineData("|-center")]
    [InlineData("|-waiting|p1a: Pika|p2a: Abo")]
    [InlineData("|-weather|DeltaStream|[upkeep]")]
    [InlineData("|-weather|none")]
    [InlineData("|-fieldactivate|move: Gravity")]
    [InlineData("|-curestatus|p1a: Pika|slp")]
    [InlineData("|-curestatus|p1a: Pika|slp|[msg]|[silent]")]
    [InlineData("|-curestatus|p1a: Pika|par|[from] ability: Natural Cure|[silent]")]
    [InlineData("|-boost|p1a: Pika|atk|1|[silent]")]
    [InlineData("|-clearnegativeboost|p1a: Pika|[silent]")]
    [InlineData("|-start|p1a: Pika|Substitute|[silent]")]
    [InlineData("|-end|p1a: Pika|Substitute|[silent]")]
    [InlineData("|-end|p1a: Pika|Charge")]
    [InlineData("|-end|p1a: Pika|move: Yawn|[silent]")]
    [InlineData("|-end|p1a: Pika|Yawn")]
    [InlineData("|-end|p1a: Pika|Focus Energy")]
    [InlineData("|-end|p1a: Pika|Leech Seed")]
    [InlineData("|-end|p1a: Pika|Ingrain")]
    [InlineData("|-end|p1a: Pika|Foresight")]
    [InlineData("|-end|p1a: Pika|Torment")]
    [InlineData("|-end|p1a: Pika|Mud Sport")]
    [InlineData("|-end|p1a: Pika|Water Sport")]
    [InlineData("|-end|p1a: Pika|Imprison")]
    [InlineData("|-end|p1a: Pika|Curse")]
    [InlineData("|-end|p1a: Pika|typechange")]
    [InlineData("|-end|p1a: Pika|ability: Flash Fire")]
    [InlineData("|-end|p1a: Pika|stockpile")]
    [InlineData("|-end|p1a: Pika|perish0")]
    [InlineData("|-singleturn|p1a: Pika|move: Rage")]
    [InlineData("|-singlemove|p1a: Pika|move: Rage")]
    [InlineData("|-item|p1a: Pika|Leftovers")]
    [InlineData("|-item|p1a: Pika|Leftovers|[from] move: Trick|[silent]")]
    [InlineData("|-enditem|p1a: Pika|Leftovers|[from] move: Thief")]
    [InlineData("|-enditem|p1a: Pika|Leftovers|[from] move: Covet")]
    [InlineData("|-enditem|p1a: Pika|Leftovers|[from] move: Trick")]
    [InlineData("|-enditem|p1a: Pika|Sitrus Berry|[eat]|[silent]")]
    [InlineData("|-ability|p1a: Pika|Pressure|[silent]")]
    [InlineData("|-formechange|p2a: Abo|Castform-Rainy|[silent]")]
    public void QuietLines_ShowNothing(string line)
    {
        var view = Watching();
        Assert.Empty(view.Apply(Parse([line])));
        Assert.Empty(view.Unhandled);
    }

    /// <summary>Lignes qui animent le terrain (barre de PV, changement de forme) sans message.</summary>
    [Theory]
    [InlineData("|-damage|p2a: Abo|60/100", BattleCue.Damage)]
    [InlineData("|-heal|p2a: Abo|60/100|[silent]", BattleCue.Heal)]
    [InlineData("|-sethp|p2a: Abo|60/100", BattleCue.Heal)]
    public void AnimatedLines_WithoutMessage(string line, BattleCue cue)
    {
        var view = Watching();
        var steps = view.Apply(Parse([line]));
        Assert.Equal([(null, cue, false)], steps.Select(s => (s.Text, s.Cue, s.Mine)));
        Assert.Empty(view.Unhandled);
    }

    /// <summary>Ce que la vue ne sait pas traduire est noté (les tests de combats au hasard le relisent).</summary>
    [Fact]
    public void UnknownLines_AreNoted_WithoutMessage()
    {
        var view = Watching();
        string[] unknown =
        [
            "|-swapboost|p1a: Pika|p2a: Abo", "|-start|p1a: Pika|Flash Fire", "|-start|p1a: Pika|move: Octolock",
            "|-end|p1a: Pika|move: Octolock", "|-activate|p1a: Pika|move: Octolock",
        ];
        Assert.DoesNotContain(view.Apply(Parse(unknown)), s => s.Text is not null);
        Assert.Equal(
            ["-swapboost|p1a: Pika|p2a: Abo", "-start|p1a: Pika|Flash Fire", "-start|p1a: Pika|move: Octolock",
             "-end|p1a: Pika|move: Octolock", "-activate|p1a: Pika|move: Octolock"],
            view.Unhandled);
    }

    // ---------- Terrain ----------

    [Fact]
    public void Steps_SayWhichSide_AndWhatToAnimate()
    {
        var steps = Watching().Apply(Parse(
        [
            "|move|p1a: Pika|Thunderbolt|p2a: Abo", "|-damage|p2a: Abo|40/100", "|move|p2a: Abo|Wrap|p1a: Pika|[still]",
            "|-heal|p1a: Pika|110/110|[from] item: Leftovers", "|-crit|p1a: Pika", "|faint|p2a: Abo",
            "|switch|p2a: Arbok|Arbok, L50, F|100/100",
        ]));
        Assert.Equal(
        [
            (BattleCue.Attack, true), (BattleCue.Damage, false), (BattleCue.None, false), (BattleCue.Heal, true),
            (BattleCue.None, true), (BattleCue.Faint, false), (BattleCue.SwitchIn, false),
        ], steps.Select(s => (s.Cue, s.Mine)));
        // Chaque étape garde le terrain d'après elle : Abo à 40 PV après le coup, puis K.O.
        Assert.Equal([100, 40, 40, 40, 40, 0], steps.Take(6).Select(s => s.Scene.Foe!.Hp));
        Assert.Equal("Arbok", steps[^1].Scene.Foe!.Name);
    }

    [Fact]
    public void Hp_AndStatus_FollowTheLines()
    {
        var view = Watching();
        view.Apply(Parse(["|-damage|p2a: Abo|55/100 par", "|-damage|p1a: Pika|30/110"]));
        Assert.Equal((55, 100, "par"), (view.Scene.Foe!.Hp, view.Scene.Foe.MaxHp, view.Scene.Foe.Status));
        Assert.Equal((30, 110, (string?)null), (view.Scene.Me!.Hp, view.Scene.Me.MaxHp, view.Scene.Me.Status));

        // K.O. : 0 PV, les PV maximaux et le statut restent ceux d'avant (« 0 fnt » ne les donne pas)
        view.Apply(Parse(["|-damage|p2a: Abo|0 fnt"]));
        Assert.Equal((0, 100, "par"), (view.Scene.Foe!.Hp, view.Scene.Foe.MaxHp, view.Scene.Foe.Status));

        view.Apply(Parse(["|-status|p1a: Pika|brn"]));
        Assert.Equal((30, "brn"), (view.Scene.Me!.Hp, view.Scene.Me.Status));
        view.Apply(Parse(["|-heal|p1a: Pika|50/110 brn", "|-sethp|p1a: Pika|70/120|[from] move: Pain Split"]));
        Assert.Equal((70, 120, (string?)null), (view.Scene.Me!.Hp, view.Scene.Me.MaxHp, view.Scene.Me.Status));
        view.Apply(Parse(["|-heal|p1a: Pika|90/120 par"]));
        Assert.Equal((90, "par"), (view.Scene.Me!.Hp, view.Scene.Me.Status));
        view.Apply(Parse(["|-curestatus|p1a: Pika|par"]));
        Assert.Null(view.Scene.Me!.Status);

        // Ligne pour un Pokémon qui n'est plus sur le terrain : rien ne change
        view.Apply(Parse(["|-damage|p1a: Raichu|1/110", "|-status|p1a: Raichu|slp"]));
        Assert.Equal((90, (string?)null), (view.Scene.Me!.Hp, view.Scene.Me.Status));
    }

    [Fact]
    public void HealBell_CuresOnlyItsOwnSide()
    {
        var view = Watching();
        view.Apply(Parse(["|-status|p1a: Pika|par", "|-status|p2a: Abo|psn", "|-cureteam|p1a: Pika|[from] move: Heal Bell"]));
        Assert.Equal(((string?)null, "psn"), (view.Scene.Me!.Status, view.Scene.Foe!.Status));
    }

    [Fact]
    public void FormeChange_KeepsTheOtherFacts()
    {
        var view = Watching();
        view.Apply(Parse(["|-damage|p2a: Abo|60/100", "|-formechange|p2a: Abo|Castform-Rainy"]));
        Assert.Equal(("Rainy", "Abo", 60), (view.Scene.Foe!.Forme, view.Scene.Foe.Name, view.Scene.Foe.Hp));
    }

    [Fact]
    public void Fainted_CountedForTheirSideOnly()
    {
        var view = Watching();
        Assert.Equal((3, 3, 2, 2), (view.Scene.MyLeft, view.Scene.MyTeam, view.Scene.FoeLeft, view.Scene.FoeTeam));
        view.Apply(Parse(["|faint|p1a: Pika", "|switch|p1a: Raichu|Raichu, L50, M|120/120", "|faint|p1a: Raichu"]));
        Assert.Equal((1, 3, 2, 2), (view.Scene.MyLeft, view.Scene.MyTeam, view.Scene.FoeLeft, view.Scene.FoeTeam));
        Assert.Equal(0, view.Scene.Me!.Hp);
    }

    [Fact]
    public void Switches_RecallThePreviousOne_UnlessKnockedOut()
    {
        var sacha = Watching();
        Assert.Equal(
        [
            "Pika, reviens ! Go ! Raichu !", "Ondine rappelle Abo ! Ondine envoie Arbok !",
            "Arbok ennemi est K.O. !", "Ondine envoie Abo !", "Go ! Raichu !", "Abo ennemi est traîné de force au combat !",
        ],
            sacha.Apply(Parse(
            [
                "|switch|p1a: Raichu|Raichu, L50, M|120/120", "|switch|p2a: Arbok|Arbok, L50, F|100/100",
                "|faint|p2a: Arbok", "|switch|p2a: Abo|Ekans, L48, F|100/100",
                "|switch|p1a: Raichu|Raichu, L50, M|120/120", "|drag|p2a: Abo|Ekans, L48, F|100/100",
            ])).Select(s => s.Text));
        Assert.Equal(("Raichu", 26, 120), (sacha.Scene.Me!.Name, (int)sacha.Scene.Me.Species, sacha.Scene.Me.MaxHp));

        // Vu d'en face : le rappel de Sacha est annoncé avec son nom
        var ondine = Watching("p2");
        Assert.Equal(["Sacha rappelle Pika ! Sacha envoie Raichu !"],
            ondine.Apply(Parse(["|switch|p1a: Raichu|Raichu, L50, M|120/120"])).Select(s => s.Text));
    }

    [Fact]
    public void PainSplit_OneMessageForBothPokemon_InEachUpdate()
    {
        var view = Watching();
        string[] painSplit = ["|-sethp|p1a: Pika|60/110|[from] move: Pain Split", "|-sethp|p2a: Abo|60/100|[from] move: Pain Split"];
        var steps = view.Apply(Parse(painSplit));
        Assert.Equal([("Les deux Pokémon partagent leurs PV !", true), (null, false)], steps.Select(s => (s.Text, s.Mine)));
        Assert.Equal((60, 60), (view.Scene.Me!.Hp, view.Scene.Foe!.Hp));
        // Le morceau suivant a de nouveau son message
        Assert.Equal("Les deux Pokémon partagent leurs PV !", view.Apply(Parse(painSplit))[0].Text);
    }

    [Fact]
    public void Weather_StartsLastsAndEnds()
    {
        var view = Watching();
        Assert.Equal(
        [
            "Il commence à pleuvoir !", "La pluie s'arrête.", "Le soleil brille !", "Le soleil redevient normal.",
            "Une tempête de sable se lève !", "La tempête de sable se calme.", "Il commence à grêler !", "La grêle s'arrête.",
        ],
            view.Apply(Parse(
            [
                "|-weather|RainDance", "|-weather|none", "|-weather|SunnyDay", "|-weather|none",
                "|-weather|Sandstorm", "|-weather|none", "|-weather|Hail", "|-weather|none",
            ])).Select(s => s.Text));
        Assert.Null(view.Scene.Weather);
        view.Apply(Parse(["|-weather|Hail|[upkeep]"]));
        Assert.Equal("Hail", view.Scene.Weather);
    }

    [Fact]
    public void Turns_Trainers_AndOutcome()
    {
        var view = new BattleView("p2");
        Assert.Equal(("Toi", "L'adversaire"), (view.TrainerName(true), view.TrainerName(false)));
        view.Apply(Parse(["|player|p1|Sacha||", "|player|p2|Ondine||", "|player|p1|||", "|turn|3", "|turn|x", "|teamsize|p1|x"]));
        Assert.Equal(("Ondine", "Sacha", 3, 0), (view.TrainerName(true), view.TrainerName(false), view.Turn, view.Scene.FoeTeam));
        Assert.Equal(BattleOutcome.None, view.Outcome);

        Assert.Equal(["Tu as battu Sacha !"], view.Apply(Parse(["|win|Ondine"])).Select(s => s.Text));
        Assert.Equal(BattleOutcome.Won, view.Outcome);
        Assert.Equal(["Match nul !"], view.Apply(Parse(["|tie"])).Select(s => s.Text));
        Assert.Equal(BattleOutcome.Draw, view.Outcome);
    }

    [Theory]
    [InlineData(110, 110, 100)]
    [InlineData(55, 110, 50)]
    [InlineData(1, 300, 1)] // au moins 1 % tant qu'il tient debout
    [InlineData(2, 300, 1)]
    [InlineData(299, 300, 100)]
    [InlineData(0, 110, 0)]
    [InlineData(5, 0, 0)] // PV maximaux inconnus
    public void HpBar_Percent(int hp, int maxHp, int percent) =>
        Assert.Equal(percent, new BattleFighter("Pika", 25, "", "Pikachu", 50, "M", false, hp, maxHp, null).Percent);
}
