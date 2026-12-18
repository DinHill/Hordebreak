// SH_Env_Voxel: Hordebreak's 3D prop shader. Author: Hordebreak team (DinHill), Version_0.0.3.
// Purpose: lights the voxel props (trees, graves, ruins) and characters made by tools/voxelart/build.py with the moon.
// Pipeline: URP 17 (Unity 6), Forward. Target: desktop. Budget: no texture samples; albedo and ambient occlusion come
// from the vertex colour (rgb, a), so every prop shares one material and one SRP Batcher / instancing batch.
// Lighting: wrapped Lambert from the main light with its realtime shadow, plus a flat ambient. Fog. Casts shadows.
// Readability (Version_0.1): threats (_IsThreat: enemy shots) take the colour-blind and high-contrast options' globals.
// Glow (Version_0.0.4): faces whose uv0.x is 1 (glowing voxels: lanterns, embers, flames, spells) skip the light and
// shine at _GlowIntensity, above 1 so the camera's bloom picks them up. _Flash draws the whole model white: the hit
// flash material (M_Voxel_Flash) is this shader with _Flash = 1.
// See-through: a dithered hole is cut in anything standing between the camera and the player, so a tree in front never
// hides the hero. CameraFollow sets _HordebreakFocus (xyz = point to keep visible, w = hole radius; 0 turns it off).
// Motion (Version_0.0.4, Phase C): three vertex motions, all off (0) by default, so one shader serves still props too.
// Each copy gets its own phase from where it stands, so a field of grass never moves in step. Sway bends a model by its
// height (grass, flowers, reeds); flicker moves only glowing voxels, each by its weight in uv0.y (the flame's tip moves,
// its base stays on the logs); drift floats the whole model on a slow loop (fireflies, wisps, embers). The shadow and
// depth passes move the same way, so shadows follow.
// Weather (Version_0.0.7): WeatherService sets globals for the hero-centred sight fog, a colour shift, and wet,
// snow or ash on the tops of things (faces that look up, patches in object space so they hold still on a moving model).
// Glow pulse (Version_0.1 map polish): glowing voxels can breathe or twinkle instead of shining steadily: the Ashen
// Abbey's molten cracks swell and fade in a slow wave that travels over the crust, and the glints on water and ice
// flash one art pixel at a time. Off (0) by default; the "pulse" and "twinkle" materials turn it on.
// Characters (Version_0.1): the character materials write 1 to the stencil, so the silhouette drawn where the hero or a
// boss is hidden (SH_Actor_Silhouette) never covers a character standing in front.
// Under the HUD (Version_0.1 polish): a character material (_HudFade above 0) dithers away that share of its pixels
// inside the HUD's top plates (screen rectangles set by Hordebreak.UI.HudView), so the timer, the boss bar and the
// banners read over a passing monster. Uniform early-outs keep props and the lobby (no rectangles) on the plain path.
// Keywords: URP's main-light shadow and fog variants, plus instancing. Motion adds none.
Shader "Hordebreak/Voxel"
{
    Properties
    {
        [Header(Light)]
        _Ambient ("Ambient (night sky fill)", Color) = (0.30, 0.34, 0.46, 1)
        _Wrap ("Light wrap", Range(0, 1)) = 0.3
        _ShadowTint ("Shadow tint", Color) = (0.55, 0.62, 0.85, 1)
        [Header(Look)]
        _OcclusionStrength ("Corner occlusion", Range(0, 1)) = 1
        _SeeThrough ("See-through strength", Range(0, 1)) = 0.85
        [Toggle] _SrgbColors ("Vertex colours are sRGB (the palette's hex)", Float) = 1
        [Header(Glow and flash)]
        _GlowIntensity ("Glow intensity (HDR)", Range(1, 8)) = 1.6
        _Flash ("Hit flash", Range(0, 1)) = 0
        _FlashColor ("Hit flash colour (HDR)", Color) = (1.4, 1.4, 1.4, 1)
        [HideInInspector] _IsEffect ("Effect (faded by the effect opacity option)", Float) = 0
        [HideInInspector] _IsThreat ("Threat (recoloured and boosted by the readability options)", Float) = 0
        [Header(Motion)]
        _SwayAmount ("Sway (units of lean per unit of height)", Range(0, 1)) = 0
        _SwaySpeed ("Sway speed (radians per second)", Range(0, 10)) = 0
        _FlickerAmount ("Flicker (units a flame tip wanders)", Range(0, 0.5)) = 0
        _FlickerStretch ("Flicker stretch (units a flame tip rises)", Range(0, 0.5)) = 0
        _FlickerSpeed ("Flicker speed (radians per second)", Range(0, 40)) = 0
        _DriftRadius ("Drift radius (units)", Range(0, 2)) = 0
        _DriftBob ("Drift bob (units up and down)", Range(0, 1)) = 0
        _DriftSpeed ("Drift speed (radians per second)", Range(0, 5)) = 0
        [Header(Glow pulse)]
        _GlowPulse ("Glow pulse (share of the glow lost at the trough)", Range(0, 1)) = 0
        _GlowPulseSpeed ("Glow pulse speed (radians per second)", Range(0, 10)) = 0
        _GlowPulseScatter ("Glow pulse scatter (0 in step, 1 every art pixel on its own)", Range(0, 1)) = 0
        _GlowPulseTravel ("Glow pulse travel (waves per world unit across the ground)", Range(0, 4)) = 0
        _GlowPulseSharp ("Glow pulse sharpness (1 smooth, higher: brief flashes)", Range(1, 16)) = 1
        [Header(Stencil)]
        _StencilRef ("Stencil value written (1 on characters)", Range(0, 255)) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil write (Replace on characters, Keep elsewhere)", Float) = 0
        [Header(HUD)]
        _HudFade ("Share dithered away under the HUD plates (characters)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Ambient;
            half _Wrap;
            half4 _ShadowTint;
            half _OcclusionStrength;
            half _SeeThrough;
            half _SrgbColors;
            half _GlowIntensity;
            half _Flash;
            half4 _FlashColor;
            float _SwayAmount;
            float _SwaySpeed;
            float _FlickerAmount;
            float _FlickerStretch;
            float _FlickerSpeed;
            float _DriftRadius;
            float _DriftBob;
            float _DriftSpeed;
            half _GlowPulse;
            float _GlowPulseSpeed;
            half _GlowPulseScatter;
            float _GlowPulseTravel;
            half _GlowPulseSharp;
            half _IsEffect;
            half _IsThreat;
            half _HudFade;
        CBUFFER_END

        // Options (Hordebreak.Gameplay.DisplayOptions sets them; unset globals read 0, the full look):
        // _HordebreakFlashDim 0..1 takes the hit flash down, _HordebreakEffectFade 0..1 dithers away that share of every
        // material drawn as an effect (_IsEffect, set per batch for the player's weapons and one-shot effects).
        half _HordebreakFlashDim;
        half _HordebreakEffectFade;

        // The see-through hole: it starts this far (world units) in front of the focus, so the player's own ground stays
        // solid, and it fades out from this share of its radius to the edge.
        #define SEE_THROUGH_MARGIN 0.6
        #define SEE_THROUGH_SOFT_EDGE 0.55

        // Set every frame by Hordebreak.Gameplay.CameraFollow: the player's chest and the see-through radius.
        float4 _HordebreakFocus;

        // The weather's short sight (GDD: "Weather system"), set every frame by Hordebreak.Gameplay.WeatherService:
        // x = clear radius round the hero (world units on the ground), y = width of the fade past it, z = strength (0 off).
        // _HordebreakWeatherFog is the colour the world fades to. Unset globals read 0: no weather.
        float4 _HordebreakWeatherSight;
        half4 _HordebreakWeatherFog;

        // The weather on the world (GDD: "Weather system", Visual effects), set every frame by WeatherService. Unset globals
        // read 0: no weather. _HordebreakWeatherGrade: rgb = the world's colour multiplier minus 1, a = share of its colour
        // drained. _HordebreakWeatherCover: rgb = what settles (snow, ash), a = how much of what faces up it covers.
        // _HordebreakWeatherWet: how wet what faces up is, 0 to 1.
        half4 _HordebreakWeatherGrade;
        half4 _HordebreakWeatherCover;
        half _HordebreakWeatherWet;

        // Odd ratios between the two axes of each motion, so a loop never visibly repeats.
        #define MOTION_SECOND_AXIS 0.73
        #define MOTION_VERTICAL 1.37
        // Waves per world unit of height up a flame: neighbouring voxels lick out of step.
        #define FLICKER_WAVES_PER_UNIT 40.0

        // 0..2pi from where the copy stands: its own phase in every motion.
        float MotionPhase()
        {
            float4x4 m = GetObjectToWorldMatrix();
            float2 origin = float2(m._m03, m._m23);
            return frac(sin(dot(origin, float2(12.9898, 78.233))) * 43758.5453) * TWO_PI;
        }

        // Moves an object-space vertex by the material's motions. weight (uv0.y) is how far a glowing voxel flickers.
        float3 Animate(float3 positionOS, float glow, float weight)
        {
            float t = _Time.y;
            float phase = MotionPhase();
            // Sway: a lean that grows with height, so the root stays planted.
            float lean = _SwayAmount * max(positionOS.y, 0.0);
            positionOS.xz += float2(sin(t * _SwaySpeed + phase), sin(t * _SwaySpeed * MOTION_SECOND_AXIS + phase * 1.7)) * lean;
            // Flicker: each glowing vertex wanders by its weight; its height in the wave makes a flame lick, not slide.
            float lick = glow * weight;
            float wave = t * _FlickerSpeed + phase + positionOS.y * FLICKER_WAVES_PER_UNIT;
            positionOS.xz += float2(sin(wave), cos(wave * MOTION_SECOND_AXIS)) * _FlickerAmount * lick;
            positionOS.y += (0.5 + 0.5 * sin(t * _FlickerSpeed * MOTION_VERTICAL + phase)) * _FlickerStretch * lick;
            // Drift: the whole model circles and bobs.
            float drift = t * _DriftSpeed + phase;
            positionOS += float3(cos(drift) * _DriftRadius, sin(drift * MOTION_VERTICAL) * _DriftBob,
                                 sin(drift * MOTION_SECOND_AXIS) * _DriftRadius);
            return positionOS;
        }

        // 4x4 ordered dither, 0..1: a stable screen-space pattern for the see-through hole.
        half BayerDither(float2 pixel)
        {
            const half bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint2 p = (uint2)pixel % 4u;
            return (bayer[p.y * 4 + p.x] + 0.5h) / 16.0h;
        }

        // Discards a dithered share of the fragments that sit in a cone from the camera to the focus point.
        void SeeThroughClip(float3 positionWS, float2 pixel)
        {
            if (_HordebreakFocus.w <= 0.0) return; // uniform: the whole draw takes the same path
            float3 camera = GetCameraPositionWS();
            float3 toFocus = _HordebreakFocus.xyz - camera;
            float focusDistance = length(toFocus);
            float3 direction = toFocus / max(focusDistance, 1e-3);
            float3 toFragment = positionWS - camera;
            float along = dot(toFragment, direction);
            float across = length(toFragment - direction * along);
            // A cone: narrow near the camera, the full radius at the focus. Nothing past the focus is cut (step).
            float radius = _HordebreakFocus.w * saturate(along / focusDistance);
            half inFront = (half)step(along, focusDistance - SEE_THROUGH_MARGIN);
            half hole = (1.0h - smoothstep(radius * SEE_THROUGH_SOFT_EDGE, radius, across)) * _SeeThrough * inFront;
            clip(BayerDither(pixel) - hole);
        }

        // Readability options (OptionsService; unset globals read 0, the art as drawn), for threats only (_IsThreat, set
        // per batch for telegraphs and enemy shots, Version_0.1): _HordebreakThreatColor.a 1 recolours them to its rgb,
        // shaded by their own brightness (the colour-blind option), and _HordebreakThreatContrast 1 draws them brighter and
        // more solid (high contrast). Both are uniform per draw.
        half4 _HordebreakThreatColor;
        half _HordebreakThreatContrast;
        // The darkest a recoloured threat pixel goes, as a share of the safe colour, and how much brighter and more solid
        // high contrast draws a threat.
        #define THREAT_SHADE_FLOOR 0.55h
        #define THREAT_CONTRAST_GAIN 1.5h

        half3 ThreatColor(half3 rgb)
        {
            half luma = dot(rgb, half3(0.299h, 0.587h, 0.114h));
            half3 safe = _HordebreakThreatColor.rgb * lerp(THREAT_SHADE_FLOOR, 1.0h, saturate(luma * 2.0h));
            return lerp(rgb, safe, _IsThreat * _HordebreakThreatColor.a);
        }

        half ThreatBoost() { return lerp(1.0h, THREAT_CONTRAST_GAIN, _IsThreat * _HordebreakThreatContrast); }

        // The effect opacity option: a screen-door fade, so pixel art keeps hard edges at any opacity.
        void EffectFadeClip(float2 pixel)
        {
            if (_IsEffect < 0.5h || _HordebreakEffectFade <= 0.0h) return; // uniform per draw
            clip(BayerDither(pixel) - _HordebreakEffectFade);
        }

        // The HUD's top plates, set every frame by Hordebreak.UI.HudView: up to HUD_PLATE_MAX screen rectangles in viewport
        // units (xMin, yMin, xMax, yMax; 0,0 is the bottom left), the first _HordebreakHudPlateCount of them in use. Unset
        // globals read 0: no plates (the lobby, the title).
        #define HUD_PLATE_MAX 4
        float4 _HordebreakHudPlates[HUD_PLATE_MAX];
        float _HordebreakHudPlateCount;

        // Dithers away _HudFade of a character's pixels inside the HUD plates: a screen door, so pixel art keeps hard edges.
        void HudPlateClip(float3 positionWS, float2 pixel)
        {
            if (_HudFade <= 0.0h || _HordebreakHudPlateCount < 0.5) return; // uniform per draw
            // The viewport point the camera puts this fragment at; _ProjectionParams.x undoes a flipped projection.
            float4 clipPosition = TransformWorldToHClip(positionWS);
            float2 ndc = clipPosition.xy / clipPosition.w;
            float2 viewport = float2(ndc.x, ndc.y * _ProjectionParams.x) * 0.5 + 0.5;
            half inside = 0.0h;
            [unroll] for (int i = 0; i < HUD_PLATE_MAX; i++)
            {
                float4 plate = _HordebreakHudPlates[i];
                float2 above = step(plate.xy, viewport);
                float2 below = step(viewport, plate.zw);
                half used = (half)step((float)i + 0.5, _HordebreakHudPlateCount);
                inside = max(inside, (half)(above.x * above.y * below.x * below.y) * used);
            }
            clip(BayerDither(pixel) - inside * _HudFade);
        }

        // Share of the weather fog on a pixel at positionWS: 0 inside the sight radius round the hero, 1 past the fade, in
        // between dithered on the screen so the edge stays pixel-hard.
        half WeatherSightFog(float3 positionWS, float2 pixel)
        {
            if (_HordebreakWeatherSight.z <= 0.0) return 0.0h; // uniform: the whole draw takes the same path
            float d = distance(positionWS.xz, _HordebreakFocus.xz);
            half share = (half)(smoothstep(_HordebreakWeatherSight.x, _HordebreakWeatherSight.x + _HordebreakWeatherSight.y, d)
                * _HordebreakWeatherSight.z);
            return step(BayerDither(pixel), share);
        }

        // How much darker a soaked surface gets; settled snow and ash patches on the 24 PPU art grid.
        #define WEATHER_WET_DARKEN 0.4h
        #define WEATHER_ART_PPU 24.0
        #define WEATHER_PATCH_SCALE 0.7
        #define WEATHER_COVER_RIM 0.07h

        float WeatherHash(float2 p)
        {
            return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
        }

        float WeatherNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(WeatherHash(i), WeatherHash(i + float2(1, 0)), f.x),
                        lerp(WeatherHash(i + float2(0, 1)), WeatherHash(i + float2(1, 1)), f.x), f.y);
        }

        // A colour after the weather lands on it: wet darkens, snow or ash settles in patches. up (0..1) is how much the
        // surface faces the sky; patch (units) says where on it, so the patches hold still on the surface.
        half3 WeatherSurface(half3 albedo, float2 patch, half up)
        {
            albedo *= 1.0h - WEATHER_WET_DARKEN * _HordebreakWeatherWet * up;
            if (_HordebreakWeatherCover.a <= 0.0h) return albedo; // uniform: the whole draw takes the same path
            // Clumps from two noise sizes, a little grain per art pixel; a half-covered rim round each clump.
            float2 cell = floor(patch * WEATHER_ART_PPU);
            half n = (half)(WeatherNoise(patch * WEATHER_PATCH_SCALE) * 0.6 + WeatherNoise(patch * WEATHER_PATCH_SCALE * 3.1 + 7.0) * 0.28
                + WeatherHash(cell) * 0.12);
            half edge = 1.0h - _HordebreakWeatherCover.a * up;
            half covered = (step(edge, n) + step(edge + WEATHER_COVER_RIM, n)) * 0.5h;
            return lerp(albedo, _HordebreakWeatherCover.rgb, covered);
        }

        // How much of the glow a glowing voxel shows now, 0..1 (1 with no pulse): a wave in time, offset by where the voxel
        // lies (travel) and by a hash of its art pixel on the ground (scatter); sharpened into brief flashes for glints.
        half GlowPulse(float3 positionWS)
        {
            if (_GlowPulse <= 0.0h) return 1.0h; // uniform: the whole draw takes the same path
            float pixelHash = WeatherHash(floor(positionWS.xz * WEATHER_ART_PPU) + 0.5);
            float wave = _Time.y * _GlowPulseSpeed + pixelHash * TWO_PI * _GlowPulseScatter
                + (positionWS.x + positionWS.z) * _GlowPulseTravel * TWO_PI;
            half rise = (half)pow(0.5 + 0.5 * sin(wave), _GlowPulseSharp);
            return 1.0h - _GlowPulse * (1.0h - rise);
        }

        // The weather's colour shift on a lit colour: drains a share of its colour, then multiplies it.
        half3 WeatherGrade(half3 color)
        {
            half luma = dot(color, half3(0.299h, 0.587h, 0.114h));
            return lerp(color, luma.xxx, _HordebreakWeatherGrade.a) * (1.0h + _HordebreakWeatherGrade.rgb);
        }
        ENDHLSL

        Pass
        {
            Name "VoxelLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back
            Stencil
            {
                Ref [_StencilRef]
                Comp Always
                Pass [_StencilPass]
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv0 : TEXCOORD0; // x: 1 on glowing faces; y: how far a glowing face flickers (0..1)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float fogDepth : TEXCOORD3; // view depth; the fog factor is worked out per pixel
                half glow : TEXCOORD4;
                float2 patch : TEXCOORD5; // object-space xz: where settled snow or ash lies, still on a moving model
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(Animate(input.positionOS.xyz, input.uv0.x, input.uv0.y));
                output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                // The palette's colours are sRGB; in a Linear project they must be converted, or every voxel comes out
                // lighter and greyer than its hex. Ambient occlusion (alpha) is already a linear factor.
                #if !defined(UNITY_COLORSPACE_GAMMA)
                if (_SrgbColors > 0.5h) output.color.rgb = SRGBToLinear(input.color.rgb);
                #endif
                output.glow = (half)input.uv0.x;
                output.patch = input.positionOS.xz;
                // Fog from the view depth: URP's ComputeFogFactor(positionCS.z) reads distance out of a perspective
                // depth and gives no fog at all under the orthographic camera. The depth is passed on, not the factor:
                // the factor is clamped, and clamped values interpolate wrongly across a large triangle.
                output.fogDepth = -TransformWorldToView(output.positionWS).z;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                SeeThroughClip(input.positionWS, input.positionCS.xy);
                EffectFadeClip(input.positionCS.xy);
                HudPlateClip(input.positionWS, input.positionCS.xy);
                Light moon = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 n = normalize(input.normalWS);
                half wrapped = saturate((dot(n, moon.direction) + _Wrap) / (1.0h + _Wrap));
                half shadow = moon.shadowAttenuation;
                half3 direct = moon.color * wrapped * shadow;
                half3 ambient = _Ambient.rgb * lerp(_ShadowTint.rgb, half3(1, 1, 1), shadow);
                half occlusion = lerp(1.0h, input.color.a, _OcclusionStrength);
                // The weather lands on the world's tops (not on glowing voxels or effects): wet, snow, ash.
                half up = saturate(n.y * 2.0h - 1.0h) * (1.0h - input.glow) * (1.0h - _IsEffect);
                half3 albedo = WeatherSurface(input.color.rgb, input.patch, up);
                half3 color = albedo * (ambient + direct) * occlusion;
                color = lerp(color, input.color.rgb * _GlowIntensity, input.glow * GlowPulse(input.positionWS));
                color = lerp(color, _FlashColor.rgb, _Flash * (1.0h - _HordebreakFlashDim));
                color = ThreatColor(color) * ThreatBoost();
                color = MixFog(color, ComputeFogFactorZ0ToFar(input.fogDepth));
                // Effects (the hero's spells) stay in sight; the world, the horde and its bodies fade into the weather.
                if (_IsEffect < 0.5h)
                {
                    color = WeatherGrade(color);
                    color = lerp(color, _HordebreakWeatherFog.rgb, WeatherSightFog(input.positionWS, input.positionCS.xy));
                }
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // Set by URP while it renders a directional light's shadow map.
            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(Animate(input.positionOS.xyz, input.uv0.x, input.uv0.y));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(Animate(input.positionOS.xyz, input.uv0.x, input.uv0.y));
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                SeeThroughClip(input.positionWS, input.positionCS.xy);
                EffectFadeClip(input.positionCS.xy);
                HudPlateClip(input.positionWS, input.positionCS.xy);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
