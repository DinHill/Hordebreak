// SH_Fx_WeatherOverlay: the weather in the air. Author: Hordebreak team (DinHill), Version_0.0.7.
// Purpose: what blows between the camera and the ground while a weather event is on (GDD: "Weather system", Visual
// effects): fog banks, rain with splashes and lightning, gusts with dust and leaves, smoke with ash and embers, snow
// with blowing drifts. Drawn by Hordebreak.Gameplay.WeatherService as one full-screen triangle (positions already in
// clip space), after the world, with no texture: every pattern is worked out per art pixel (the screen height split
// into 360 rows, the 24 PPU grid at the stage camera), so it stays pixel-hard at any size.
// How it reads (after how other games show weather): nothing is stuck to the glass. Banks and drifts are anchored to the
// ground and move with the world as the camera follows the hero; falling things come in two or three layers, the near
// ones larger, faster and scrolling a little past the ground (parallax). Banks thin out round the hero
// (_WeatherClear), so the fight stays readable; the world itself takes the rest of the weather (wet, snow, ash, colour:
// SH_Env_Voxel and SH_Sprite_PixelSprite).
// Pipeline: URP 17 (Unity 6), Forward. Unlit, alpha blended, no depth. Target: desktop and web. Budget: one mode's
// layers per pixel, a few hashes and value-noise lookups each, no texture samples. Gusts swell and fade on one shared
// curve. The effect opacity option (_HordebreakEffectFade) dims it; Reduce flashing dims the lightning (WeatherService).
// Per draw (MaterialPropertyBlock): _WeatherMode (1 fog, 2 rain, 3 wind, 4 ash, 5 snow), _WeatherColor and _WeatherAccent
// (alpha = strength), _WeatherIntensity (0 to 1), _WeatherWind (xy = the wind on screen, zw = on the ground, x and z),
// _WeatherGround (xy = the ground under the screen's bottom-left corner, zw = one screen width along the ground),
// _WeatherGroundUp (xy = one screen height along the ground), _WeatherScroll (xy = the camera's place in art pixels,
// z = lightning flash 0 to 1), _WeatherClear (x = clear radius round the hero in units, y = its fade).
Shader "Hordebreak/WeatherOverlay"
{
    Properties
    {
        _WeatherMode ("Mode (1 fog, 2 rain, 3 wind, 4 ash, 5 snow)", Float) = 0
        _WeatherColor ("Main colour (alpha = strength)", Color) = (1, 1, 1, 0.4)
        _WeatherAccent ("Accent colour (alpha = strength)", Color) = (1, 1, 1, 0)
        _WeatherIntensity ("Intensity", Range(0, 1)) = 0
        _WeatherWind ("Wind (xy on screen, zw on the ground)", Vector) = (1, 0, 1, 0)
        _WeatherGround ("Ground at the bottom-left (xy), one screen width (zw)", Vector) = (0, 0, 1, 0)
        _WeatherGroundUp ("One screen height on the ground (xy)", Vector) = (0, 1, 0, 0)
        _WeatherScroll ("Camera in art pixels (xy), flash (z)", Vector) = (0, 0, 0, 0)
        _WeatherClear ("Clear radius round the hero (x), fade (y)", Vector) = (4, 7, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+500" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WeatherOverlay"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Art pixels down the screen: the overlay's grid, the same at any resolution.
            #define ART_ROWS 360.0
            // Near layers scroll this much faster than the ground: they hang closer to the camera.
            #define NEAR_PARALLAX 1.3
            #define MID_PARALLAX 1.12
            // Wind's ground lines: units per second along the wind, width across it (units), and length as a share of width.
            #define WIND_LINE_SPEED 11.0
            #define WIND_LINE_WIDTH 0.09
            #define WIND_LINE_STRETCH 30.0
            // Only the noise's highest peaks become lines: few and far between.
            #define WIND_LINE_PEAK 0.92h
            // Flat levels a bank of fog, smoke or snow is drawn in.
            #define BANDS 5.0h

            CBUFFER_START(UnityPerMaterial)
                float _WeatherMode;
                half4 _WeatherColor;
                half4 _WeatherAccent;
                float _WeatherIntensity;
                float4 _WeatherWind;
                float4 _WeatherGround;
                float4 _WeatherGroundUp;
                float4 _WeatherScroll;
                float4 _WeatherClear;
            CBUFFER_END

            half _HordebreakEffectFade;
            // Set every frame by Hordebreak.Gameplay.CameraFollow: xz = the hero on the ground.
            float4 _HordebreakFocus;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0; // 0..1 across the screen, y up
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // The mesh's positions are clip space already. _ProjectionParams.x is -1 when the target is drawn upside
                // down, so the pattern's up stays the screen's up.
                output.positionCS = float4(input.positionOS.x, input.positionOS.y * _ProjectionParams.x, UNITY_NEAR_CLIP_VALUE, 1.0);
                output.uv = input.positionOS.xy * 0.5 + 0.5;
                return output;
            }

            // ---------------- Helpers ----------------

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float2 Hash2(float2 p)
            {
                return float2(Hash(p), Hash(p + 17.31));
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return Noise(p) * 0.6 + Noise(p * 2.07 + 5.3) * 0.3 + Noise(p * 4.13 + 11.7) * 0.1;
            }


            // A soft amount (0..1) stepped into flat bands, the way pixel art shades fog and smoke: no gradient, and no
            // dither (a dither over the whole screen reads as a screen door).
            half Stepped(half amount, float2 a)
            {
                return floor(saturate(amount) * BANDS + 0.5h) / BANDS;
            }

            // Gusts: one shared swell, 0.6 to 1, never in step with itself.
            half Gust(float t)
            {
                return (half)(0.6 + 0.4 * (0.5 + 0.5 * sin(t * 0.83)) * (0.5 + 0.5 * sin(t * 0.37 + 2.1)));
            }

            // Lays a colour over what is there (premultiplied).
            void Over(inout half4 acc, half3 color, half alpha)
            {
                alpha = saturate(alpha);
                acc.rgb = color * alpha + acc.rgb * (1.0h - alpha);
                acc.a = alpha + acc.a * (1.0h - alpha);
            }

            // ---------------- Layers ----------------

            // A bank of fog, smoke or blowing snow on the ground at g (units), drifting at drift (units per second):
            // two noise layers at different sizes and speeds, so it rolls instead of sliding.
            half Bank(float2 g, float t, float2 drift, float size, float stretch)
            {
                float2 along = normalize(drift + float2(1e-4, 0.0));
                float2 across = float2(-along.y, along.x);
                // Stretched along the wind: drifts and streamers, not blobs.
                float2 p = float2(dot(g, along) / stretch, dot(g, across)) / size;
                float2 move = float2(length(drift) * t / (stretch * size), 0.0);
                float n = Fbm(p - move) * 0.7 + Noise(p * 2.3 - move * 1.7 + 3.1) * 0.3;
                return (half)smoothstep(0.38, 0.78, n);
            }

            // Thin streamers racing low over the ground at g (units) along wind (units per second): dust, blowing snow.
            // Only the noise's peaks show, so they come and go in wisps instead of covering the ground.
            half Streamers(float2 g, float t, float2 wind, float width, float stretch, float seed)
            {
                float2 along = normalize(wind + float2(1e-4, 0.0));
                float2 across = float2(-along.y, along.x);
                float u = (dot(g, along) - length(wind) * t) / (width * stretch);
                float v = dot(g, across) / width;
                float n = Noise(float2(u, v) + seed) * 0.75 + Noise(float2(u * 0.37, v * 0.5) + seed * 2.0) * 0.25;
                return (half)smoothstep(0.66, 0.84, n);
            }

            // Leaves: flakes that tumble, flipping between lying (2 by 1) and on edge (1 by 2) as they go.
            half Leaves(float2 a, float t, float cell, float2 drift, float sway, float share, float seed)
            {
                float2 heading = normalize(drift + float2(1e-4, 0.0));
                float2 side = float2(-heading.y, heading.x);
                float2 b = a - drift * t;
                b += side * sin(t * 1.7 + dot(b, heading) * 0.06 + seed) * sway;
                float2 id = floor(b / cell);
                float h = Hash(id + seed);
                if (h > share) return 0.0h;
                float2 size = frac(t * (2.0 + 3.0 * h) + h * 5.0) < 0.5 ? float2(2.0, 1.0) : float2(1.0, 2.0);
                float2 d = b - id * cell - (2.0 + Hash2(id + seed * 3.0) * (cell - 5.0));
                return (half)(all(d >= 0.0) && all(d < size) ? 1.0 : 0.0);
            }

            // Streaks falling along dir (screen, a unit vector), one per lane, a share of the lanes each; length and speed
            // in art pixels. Rain, and the gusts of wind.
            half Streaks(float2 a, float t, float2 dir, float share, float len, float speed, float spacing, float seed)
            {
                float2 across = float2(-dir.y, dir.x);
                float lane = floor(dot(a, across) / spacing);
                float h = Hash(float2(lane, seed));
                if (h > share) return 0.0h;
                float period = len * 5.0 + 60.0 * Hash(float2(lane, seed + 3.0));
                float along = frac((dot(a, dir) - t * speed * (0.8 + 0.4 * h)) / period + h * 9.0) * period;
                // Bright at the head (the leading end), fading up the tail.
                return (half)(along < len ? along / len : 0.0);
            }

            // Flakes (snow, ash, embers, leaves): at most one per cell, carried by drift (art pixels per second) and swaying
            // across it; size in art pixels. Returns 1 on the flake.
            half Flakes(float2 a, float t, float cell, float2 drift, float sway, float share, float size, float seed)
            {
                float2 heading = normalize(drift + float2(1e-4, 0.0));
                float2 side = float2(-heading.y, heading.x);
                float2 b = a - drift * t;
                // Sway across the drift, in waves along it, so neighbouring flakes swing out of step.
                b += side * sin(t * 0.9 + dot(b, heading) * 0.045 + seed) * sway;
                float2 id = floor(b / cell);
                if (Hash(id + seed) > share) return 0.0h;
                float2 inCell = b - id * cell;
                float2 spot = 1.0 + Hash2(id + seed * 3.0) * (cell - size - 2.0);
                float2 d = inCell - spot;
                return (half)(all(d >= 0.0) && all(d < size) ? 1.0 : 0.0);
            }

            // Rain splashes on the ground (anchored art pixels): rings that open and fade, one now and then per cell.
            half Splashes(float2 a, float t, float cell, float seed)
            {
                float2 id = floor(a / cell);
                float h = Hash(id + seed);
                float life = frac(t * (1.4 + h) + h * 7.0);
                if (life > 0.22) return 0.0h;
                float2 spot = 3.0 + Hash2(id + seed + 1.7 + floor(t * (1.4 + h) + h * 7.0)) * (cell - 6.0);
                float2 d = (a - id * cell - spot) * float2(1.0, 2.0); // seen from above at an angle: wider than tall
                float r = 1.0 + life / 0.22 * 3.0;
                float ring = abs(length(d) - r);
                return (half)(ring < 0.75 ? 1.0 - life / 0.22 : 0.0);
            }

            // ---------------- Fragment ----------------

            half4 Frag(Varyings input) : SV_Target
            {
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 grid = float2(aspect, 1.0) * ART_ROWS;
                float2 a = floor(input.uv * grid);                       // this art pixel on the screen
                float2 uvc = (a + 0.5) / grid;
                float2 ground = _WeatherGround.xy + uvc.x * _WeatherGround.zw + uvc.y * _WeatherGroundUp.xy; // under it, units
                float2 scroll = floor(_WeatherScroll.xy + 0.5);
                float2 far = a + scroll;                                 // anchored to the ground
                float2 mid = a + scroll * MID_PARALLAX;
                float2 near = a + scroll * NEAR_PARALLAX;                // hangs near the camera
                float t = _Time.y;
                half gust = Gust(t);
                half intensity = (half)saturate(_WeatherIntensity);
                // 0 round the hero, 1 past the clear radius and its fade: banks thin out where the fight is.
                half open = (half)smoothstep(_WeatherClear.x, _WeatherClear.x + _WeatherClear.y, distance(ground, _HordebreakFocus.xz));
                float2 screenWind = normalize(_WeatherWind.xy + float2(1e-4, 0.0));
                float2 groundWind = normalize(_WeatherWind.zw + float2(1e-4, 0.0));

                half3 main = _WeatherColor.rgb;
                half3 accent = _WeatherAccent.rgb;
                half mainA = _WeatherColor.a * intensity;
                half accentA = _WeatherAccent.a * intensity;
                half4 acc = 0.0h;
                int mode = (int)round(_WeatherMode);

                if (mode == 1)
                {
                    // Fog: slow banks rolling along the ground, thin round the hero; a lighter wisp layer on top.
                    half bank = Bank(ground, t, groundWind * 0.35, 5.0, 1.6);
                    half wisp = Bank(ground + 40.0, t, groundWind * 0.8, 2.2, 2.5);
                    Over(acc, main, Stepped((0.25h + 0.75h * bank) * open, a) * mainA);
                    Over(acc, accent, Stepped(wisp * open, a + 1.0) * accentA);
                }
                else if (mode == 2)
                {
                    // Rain: falling streaks in two layers, leaning with the wind; splashes on the ground; lightning.
                    float2 fall = normalize(float2(screenWind.x * 0.3, -1.0));
                    half farRain = Streaks(far, t, fall, 0.16, 5.0, 260.0, 1.0, 3.0);
                    half nearRain = Streaks(near, t, fall, 0.05, 11.0, 430.0, 1.0, 8.0);
                    half splash = Splashes(far, t, 28.0, 2.0);
                    Over(acc, main, farRain * mainA * 0.55h);
                    Over(acc, accent, splash * accentA);
                    Over(acc, main, nearRain * mainA);
                    Over(acc, accent, (half)_WeatherScroll.z * 0.6h);
                }
                else if (mode == 3)
                {
                    // Wind (Version_0.1 map polish): thin pale gust lines racing low over the ground (pixel-hard, no banded
                    // smears: the old dust bands read as brown stains), leaves tumbling past, and gust lines in the air.
                    half dust = Streamers(ground, t, groundWind * WIND_LINE_SPEED, WIND_LINE_WIDTH, WIND_LINE_STRETCH, 1.0);
                    Over(acc, main, step(WIND_LINE_PEAK, dust) * (0.35h + 0.65h * open) * gust * mainA);
                    float2 blow = screenWind * 190.0;
                    half leaf = max(Leaves(mid, t, 34.0, blow, 6.0, 0.3, 4.0),
                                    Leaves(near, t, 46.0, blow * 1.3, 9.0, 0.22, 6.0));
                    Over(acc, accent, leaf * accentA * (0.5h + 0.5h * gust));
                    half gustLine = Streaks(near, t, screenWind, 0.04, 30.0, 330.0, 3.0, 11.0);
                    Over(acc, half3(1, 1, 1), gustLine * mainA * 0.8h * (gust - 0.4h) * 1.6h);
                }
                else if (mode == 4)
                {
                    // Ash storm: dark smoke rolling over the ground, grey ash falling with the wind, glowing embers.
                    half smoke = Bank(ground, t, groundWind * 1.6, 3.0, 2.2);
                    Over(acc, main, Stepped((0.25h + 0.75h * smoke) * lerp(0.1h, 1.0h, open) * gust, a) * mainA);
                    float2 carry = screenWind * 34.0 + float2(0.0, -14.0);
                    half3 ashColor = lerp(main, half3(0.62h, 0.6h, 0.58h), 0.75h); // grey ash, warmed by the smoke
                    half ash = max(Flakes(far, t, 13.0, carry, 4.0, 0.5, 1.0, 1.0),
                                   Flakes(near, t, 21.0, carry * 1.5, 6.0, 0.35, 2.0, 5.0));
                    Over(acc, ashColor, ash * mainA * 1.2h);
                    float2 rise = screenWind * 70.0 + float2(0.0, 22.0);
                    half ember = max(Flakes(mid, t, 37.0, rise, 8.0, 0.3, 1.0, 7.0),
                                     Flakes(near, t, 53.0, rise * 1.4, 10.0, 0.25, 2.0, 9.0));
                    half flicker = (half)(0.55 + 0.45 * sin(t * 13.0 + a.x * 0.7));
                    Over(acc, accent, ember * flicker * accentA);
                }
                else if (mode == 5)
                {
                    // Blizzard: snow driven across the screen in three layers, drifts blowing over the ground, a white-out
                    // veil that swells with the gusts away from the hero.
                    half drift = Streamers(ground, t, groundWind * 7.0, 0.5, 7.0, 3.0);
                    half veil = Bank(ground + 70.0, t, groundWind * 2.5, 6.0, 1.5);
                    Over(acc, accent, Stepped(veil * open * gust, a) * accentA);
                    Over(acc, main, Stepped(drift * (0.4h + 0.6h * open) * gust, a + 2.0) * mainA * 0.6h);
                    float2 driven = screenWind * 120.0 + float2(0.0, -40.0);
                    half snow = max(max(Flakes(far, t, 10.0, driven * 0.6, 3.0, 0.45, 1.0, 2.0),
                                        Flakes(mid, t, 15.0, driven, 5.0, 0.4, 1.0, 12.0)),
                                    Flakes(near, t, 24.0, driven * 1.6, 8.0, 0.35, 2.0, 9.0));
                    Over(acc, main, snow * mainA * (0.8h + 0.5h * gust));
                }

                half alpha = acc.a * (1.0h - _HordebreakEffectFade);
                if (alpha <= 0.002h) discard;
                return half4(acc.rgb / max(acc.a, 1e-3h), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
