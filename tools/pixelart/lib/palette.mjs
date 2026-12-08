// The Moonlit palette: one set of ramps the whole game is drawn from (the map, the monsters, the weather, the HUD).
// Cold teal-blue shadows and mossy greens for the world, blue-grey stone, violet for the uncanny, ghost-teal for
// spirits; warm fire and gold are kept for what must pop: the hero, flames, treasure, the player's own magic.
// The HUD's USS colours (Assets/_Project/UI/Hud.uss) are picked from the same ramps: keep them in step.
// Every ramp runs light to dark unless it says otherwise.

/** The night itself: the ground, the deepest shadows, the camera's clear colour. Dark to light. */
export const NIGHT = ["#060a10", "#0a121b", "#0f1b26", "#152633", "#1c3241", "#244050"];

/** Grass and ground cover: dark teal-green, a little bluer than real grass. Dark to light. */
export const GRASS = ["#0b1418", "#0f1c1f", "#132525", "#182f2c", "#1e3a33", "#27493d"];
export const BLADE = ["#21402f", "#2a4f40", "#36634c"];
/** Bare earth: dark violet-brown. Dark to light. */
export const DIRT = ["#141116", "#1c171c", "#252025", "#2f292f", "#3a3239"];

/** Stone under moonlight: blue-grey. */
export const STONE = ["#b6bccb", "#8b92a7", "#676e84", "#4b5166", "#33374b", "#20222f"];
export const MOSS = ["#78a862", "#4d7e4a", "#325939"];
export const BARK = ["#6b5a5c", "#4d3f43", "#372c32", "#231c22"];
export const PINE = ["#3c7866", "#2a5b4f", "#1c423b", "#122d2a"];
export const LEAF = ["#477e50", "#325e3f", "#214430", "#142c21"];
export const BONE = ["#f2ead8", "#c9bfa6", "#958a74"];

/** The uncanny: bats, curses, the violet flowers. */
export const VIOLET = ["#d6b0f0", "#a774cf", "#7c48a6", "#59307e", "#3b1f5a", "#24133a", "#120a1e"];
/** Ghost light: wisps, spirit orbs, the boss's flames, fog. */
export const SPIRIT = ["#e8fffa", "#a6f2e2", "#56c9c0", "#2a9a9c", "#1a6f78", "#114a55", "#0b2a33", "#061418"];
/** Warm accents. Fire is pixelfx's own fire ramp; gold is for the hero's amulet, holy light and the HUD's titles. */
export const GOLD = ["#fff6c4", "#ffe066", "#f0b424", "#c48412", "#86520c"];

// ---- The monsters, as pixelfx palette options (pixelfx ramps run dark to light).

/** Slimes: spectral teal-green, brighter than any grass so they never hide in it. */
export const SLIME = ["#06141a", "#0b2f33", "#125a55", "#1f8f7a", "#3cc79a", "#9cf0c4", "#eafff4"];
/** Bats: violet wings, red eyes (pixelfx's own eyes). */
export const BAT = ["#0c0912", "#1d1530", "#33244d", "#4f3a6e", "#735a94", "#a088bc", "#d8c8ec"];
/** The eyeball's iris: violet instead of green, so it reads as uncanny, not alive. */
export const IRIS = ["#120a1e", "#3b1f5a", "#7c48a6", "#b98ae0", "#f0dcff"];
/** The boss skull's flames: ghost-teal, the colour of the dead. */
export const SPIRIT_FLAME = ["#061418", "#0b2a33", "#114a55", "#1a6f78", "#2a9a9c", "#56c9c0", "#a6f2e2", "#e8fffa", "#ffffff"];
/** Fog: cold blue-grey. */
export const FOG = ["#0d121c", "#151d2b", "#1e2a3a", "#2a384b", "#3a4a5e", "#506176", "#6e7f94", "#95a4b6"];
/** Falling leaves: dead autumn browns and a few ember reds, muted for night. */
export const LEAVES = ["#2a140c", "#4a2412", "#6e3a1a", "#8e5426", "#a8743a", "#c29a5e"];
export const LEAVES_RED = ["#24080e", "#461018", "#6a1c22", "#8e2e2c", "#b04c3e", "#c87a66"];
export const LEAVES_GOLD = ["#2a220a", "#4e3e10", "#7a6418", "#a08a2c", "#bea85a", "#d6c88a"];

/** The 1-pixel outline round every body: near-black with a little violet, darker than any ground. */
export const INK = "#08060c";
