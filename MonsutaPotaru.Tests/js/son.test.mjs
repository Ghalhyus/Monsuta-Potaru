// Tests du réglage du son (wwwroot/js/son.js), sans navigateur : lancés par Node (node --test), depuis ParcJsTests.cs
// (dotnet test). Le stockage du navigateur (localStorage) est simulé. Un seul chargement du module (la couverture ne
// compterait pas les suivants) : le réglage retenu avant lui vérifie la lecture au chargement d'une page.
import { test, describe, before } from "node:test";
import assert from "node:assert/strict";

/** Stockage simulé : une Map, ou un stockage qui refuse tout (navigation privée stricte). */
function storage(entries = {}, refused = false) {
    const map = new Map(Object.entries(entries));
    const deny = () => { throw new Error("refusé"); };
    globalThis.localStorage = refused
        ? { getItem: deny, setItem: deny, removeItem: deny }
        : {
            getItem: key => map.has(key) ? map.get(key) : null,
            setItem: (key, value) => map.set(key, String(value)),
            removeItem: key => map.delete(key),
        };
    return map;
}

let son;
before(async () => {
    storage({ son: JSON.stringify({ volume: 80, muted: true }) });
    son = await import("../../MonsutaPotaru/wwwroot/js/son.js");
});

describe("réglage du son", () => {
    test("au chargement, le réglage retenu par le navigateur : coupé, silence, volume gardé", () => {
        assert.equal(son.volume(), 0);
        assert.deepEqual(son.stored(), { volume: 80, muted: true });
    });

    test("sans réglage : 50 %, son en marche", () => {
        storage();
        assert.deepEqual(son.stored(), { volume: 50, muted: false });
    });

    test("un réglage illisible ou hors de 0 à 100 donne celui d'origine", () => {
        for (const value of ["pas du JSON", "null", JSON.stringify({ volume: 150 }), JSON.stringify({ volume: -1 }), JSON.stringify({ volume: 12.5 })]) {
            storage({ son: value });
            assert.deepEqual(son.stored(), { volume: 50, muted: false }, value);
        }
        storage({ son: JSON.stringify({ volume: 0, muted: "oui" }) });
        assert.deepEqual(son.stored(), { volume: 0, muted: false }); // « muted » trafiqué : son en marche
    });

    test("setSound : appliqué, retenu par le navigateur, annoncé aux sons en cours", () => {
        const map = storage();
        const heard = [];
        const stop = son.onSoundChange(() => heard.push(son.volume()));
        son.setSound(70, false);
        son.setSound(70, true);
        stop();
        son.setSound(20, false); // désabonné : plus rien
        assert.deepEqual(heard, [.7, 0]);
        assert.equal(son.volume(), .2);
        assert.deepEqual(JSON.parse(map.get("son")), { volume: 20, muted: false });
        assert.deepEqual(son.stored(), { volume: 20, muted: false }); // page suivante
    });

    test("stockage refusé : réglage d'origine, et le réglage donné vaut pour la visite", () => {
        storage({}, true);
        assert.deepEqual(son.stored(), { volume: 50, muted: false });
        son.setSound(30, false);
        assert.equal(son.volume(), .3);
        assert.equal(son.takeOldTradeMuted(), false);
    });

    test("l'ancien son coupé de l'échange : repris sans réglage du son, puis rendu une seule fois", () => {
        const map = storage({ "echange-son": "off" });
        assert.deepEqual(son.stored(), { volume: 50, muted: true });
        assert.equal(son.takeOldTradeMuted(), true);
        assert.equal(map.has("echange-son"), false);
        assert.equal(son.takeOldTradeMuted(), false);
        assert.deepEqual(son.stored(), { volume: 50, muted: false });
    });

    test("le réglage du son passe avant l'ancien son coupé de l'échange", () => {
        storage({ son: JSON.stringify({ volume: 40, muted: false }), "echange-son": "off" });
        assert.deepEqual(son.stored(), { volume: 40, muted: false });
    });
});
