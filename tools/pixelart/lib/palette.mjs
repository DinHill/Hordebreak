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

// ---- 0.0.4: the lobby and four new stages. Each adds one accent ramp (GDD, Stages).

/**
 * Ground tiles per stage (lib/stages.mjs stageGround): base cover and bare patches dark to light, blades and pebbles
 * light to dark. The Frostfell snow is the one light ground, so its monsters are drawn dark (STAGE_ENEMIES.frost).
 */
export const STAGE_GROUNDS = {
  drowned: {
    seed: 41, base: ["#081117", "#0b171e", "#0e1e26", "#12262e", "#172f37", "#1d3940"],
    patch: ["#0c1012", "#121a1c", "#182426", "#1e2e30", "#26383a"], patchLevel: 0.62,
    blade: ["#3a6a4a", "#2c5640", "#21402f"], pebble: ["#6e8481", "#51666a", "#3a4c52"],
  },
  ossuary: {
    seed: 42, base: ["#17130f", "#1f1a15", "#27211b", "#2f2821", "#383027", "#42392e"],
    patch: ["#2a2620", "#35302a", "#403a33", "#4b443c", "#575047"], patchLevel: 0.6,
    blade: ["#6a6240", "#544e32", "#3e3a26"], pebble: ["#c9bfa6", "#958a74", "#6e6556"], bladeDensity: 2,
  },
  ashen: {
    seed: 43, base: ["#0e0d10", "#141216", "#1a171c", "#201d22", "#272329", "#2f2a31"],
    patch: ["#08070a", "#0d0b0e", "#121014", "#18151a", "#1e1a20"], patchLevel: 0.64,
    blade: ["#4a4346", "#3a3437", "#2e2a2c"], pebble: ["#6c6874", "#4f4b57", "#37343e"], bladeDensity: 2,
    sparks: 90, sparkColours: ["#d8501e", "#ff8a30", "#982a16"],
  },
  frost: {
    seed: 44, base: ["#3a4658", "#424f62", "#4a586c", "#536276", "#5c6c80", "#66778b"],
    patch: ["#1a1e26", "#20252e", "#272c36", "#2e343f", "#363c48"], patchLevel: 0.7,
    blade: ["#9aacbe", "#8294a8", "#6e8094"], pebble: ["#b6bccb", "#8b92a7", "#676e84"], bladeDensity: 1,
  },
};

/** Grass blades per stage, for the standing tufts: light to dark. */
export const STAGE_BLADES = {
  drowned: ["#44704e", "#355a42", "#2a4a36"],
  ossuary: ["#8a8456", "#6a6440", "#4a462e"],
  ashen: ["#5a5256", "#463f42", "#332e31"],
  frost: ["#d8e2f4", "#a6b6cc", "#7a8aa2"],
};

/**
 * The monsters recoloured per stage, as pixelfx palette options (dark to light, like SLIME, BAT, IRIS, SPIRIT_FLAME):
 * bog green in the Drowned Chapel, bone and ochre in the Ossuary Hills, ember in the Ashen Abbey, and dark with icy
 * light in the Frostfell Barrows, so they read against the pale snow.
 */
export const STAGE_ENEMIES = {
  drowned: {
    slime: ["#060e0c", "#0c1f1a", "#14362b", "#22543c", "#3a7a4e", "#7ab874", "#d8f0b0"],
    bat: ["#070c10", "#10202a", "#1a3440", "#28505c", "#3c707a", "#6c9ea4", "#c0dcdc"],
    iris: ["#0a1a14", "#1a4a38", "#2e8a64", "#7ad0a0", "#d8fff0"],
    flame: ["#0c1406", "#1c2a0a", "#34440e", "#566618", "#7c8a26", "#a8b23a", "#d2d868", "#f0f4b0", "#ffffff"],
  },
  ossuary: {
    slime: ["#140e06", "#2a1e0c", "#4a3414", "#6e4e20", "#9a7234", "#c8a464", "#f0e0b0"],
    bat: ["#0e0a08", "#201812", "#38291e", "#54402e", "#735a42", "#9c8466", "#d4c2a4"],
    iris: ["#1a0e04", "#4a2a0a", "#8a5a14", "#d4a040", "#fff0c0"],
    flame: ["#100c14", "#241c2c", "#3c3048", "#5a4c66", "#7e7088", "#a89cae", "#d4cac8", "#f2eada", "#ffffff"],
  },
  ashen: {
    slime: ["#140404", "#300a06", "#561608", "#86280c", "#c04a14", "#f08a30", "#ffd890"],
    bat: ["#08070a", "#16131a", "#262028", "#3a2e34", "#5a3a34", "#8a4a32", "#e08048"],
    iris: ["#1a0604", "#5a1608", "#b0401a", "#ff9a40", "#fff0c0"],
    flame: ["#140404", "#360a04", "#601404", "#902404", "#c03c0c", "#e8641c", "#ffa040", "#ffe090", "#ffffff"],
  },
  frost: {
    slime: ["#04060e", "#0a1024", "#121c3e", "#1c2c5c", "#2e4884", "#5a86c0", "#b8e4ff"],
    bat: ["#05060c", "#0c0f1c", "#161a2e", "#222842", "#343c5c", "#56648a", "#9aaed0"],
    iris: ["#0a1020", "#1a3060", "#3a6aa8", "#8ac4f0", "#eaf8ff"],
    flame: ["#040a14", "#0a1a30", "#12305a", "#1e4c84", "#3270b0", "#56a0d8", "#94d0f4", "#d8f4ff", "#ffffff"],
  },
};

/** Sheet-name suffix per stage key: Slime_Drowned, GroundTile_Frost and so on. */
export const STAGE_SUFFIX = { drowned: "Drowned", ossuary: "Ossuary", ashen: "Ashen", frost: "Frost" };

// ---- Elites, bosses, chests and the enemies' own shots (lib/cues.mjs, the Hostile sheets).

/** Crimson: the elite's rim, the hostile fire, the HUD's health. Light to dark. */
export const CRIMSON = ["#ff8a78", "#e8504a", "#cc2a34", "#a01824", "#6a101c", "#3a0a14"];
/** The elite's ground ring: gold light to dark, its rim crimson out to in. */
export const CUE_ELITE = { gold: ["#fff6c4", "#ffe066", "#f0b424", "#c48412"], rim: ["#a01824", "#d0402c"] };
/** A boss's attack warning: rim bright to dark, fill (by the rim, in the middle). Red-orange, never the hero's gold. */
export const CUE_WARN = { rim: ["#ff6a2a", "#ffa040", "#c0301c"], fill: ["#e8401c", "#b82a18"] };
/** An ash storm's ember mark (0.0.7): pale amber rim, ash-brown fill, glowing specks. Not the boss's red-orange dashes. */
export const CUE_EMBER = { rim: ["#ffe6b0", "#ffbe5a", "#8a4420"], fill: ["#ff9a3a", "#5a2a18"], speck: ["#fff4d0", "#ffc860"] };
/** A keeper's trial ring (0.0.8): violet from the uncanny ramp, a pale rim that drains, a dim spent rim, a faint wash. */
export const CUE_KEEPER = { rim: ["#f4e8ff", "#d6b0f0", "#a774cf"], spent: ["#59307e", "#3b1f5a"], fill: ["#7c48a6", "#3b1f5a"] };
/** The chest's pillar of light, core to sheath. */
export const BEAM = ["#fff6c4", "#ffe066", "#f0b424", "#c48412"];

// The enemies' projectiles, as pixelfx palette options (dark to light). None may read as the player's own:
// the spirit orb is teal, the fireball orange-gold, the ice shard blue.
/** A sickly violet-magenta orb. */
export const HOSTILE_ORB = ["#0c0614", "#1e0a2c", "#36104a", "#561a6c", "#782a8a", "#9a44a4", "#bc78c4", "#e2c4ea"];
/** Deep red, crimson fire. */
export const HOSTILE_FIRE = ["#160208", "#32060e", "#560a16", "#7e1020", "#a8182a", "#cc2a34", "#e8504a", "#ff8a78", "#ffd0c4"];
/** Pale, icy white-blue. */
export const HOSTILE_ICE = ["#1a2436", "#2c405a", "#46668a", "#6e94b8", "#9cc0dc", "#c8e2f2", "#eaf6ff", "#ffffff"];
/** A bell's toll: bronze body, verdigris rim and teeth. */
export const HOSTILE_TOLL = ["#120c08", "#2e2010", "#58401c", "#8a6228", "#b88c40", "#5aa88a", "#a8dcc0"];

/** One-shots: gold dark to light (pixelfx order), and a violet accent for an evolution. */
export const GOLD_UP = ["#2a1a06", "#86520c", "#c48412", "#f0b424", "#ffe066", "#fff6c4", "#ffffff"];
export const VIOLET_UP = ["#24133a", "#59307e", "#a774cf", "#d6b0f0", "#f4e8ff"];
/** An elite's death: crimson sparks round a gold core, smoke tinged bone-gold. */
export const ELITE_SPARKS = ["#3a0a14", "#6a101c", "#a01824", "#d42a30", "#ff7a5a", "#ffc0a8", "#ffffff"];
export const ELITE_SMOKE = ["#3a2830", "#7a6458", "#b89c78", "#e0c890", "#f8ecc8", "#ffffff"];
