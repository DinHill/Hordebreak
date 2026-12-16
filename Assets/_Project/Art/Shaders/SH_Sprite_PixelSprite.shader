// SH_Sprite_PixelSprite: Hordebreak's one sprite shader. Author: Hordebreak team (DinHill), Version_0.0.3.
// Purpose: plays a frame of a pixel art sheet on a quad, either standing up facing the camera (bodies, props, effects)
// or lying flat on the ground (the ground itself, decals, shadows, light pools, auras).
// Pipeline: URP 17 (Unity 6), Forward. Unlit (the art carries its own light), fogged. Target: desktop. Budget: 1 texture
// sample per pixel (+1 shadow-map sample with _RECEIVE_SHADOWS); the frame and billboard math run per vertex.
// Readability (Version_0.1): threats (_IsThreat) take the colour-blind and high-contrast options' globals.
// Weather (Version_0.0.7): solid sprites take the sight fog and colour shift; the ground (_RECEIVE_SHADOWS) also
// gets wet, or patched with settled snow or ash, from WeatherService's globals.
// Keywords: _ALPHATEST_ON (cutout vs blend) and _RECEIVE_SHADOWS (ground and ground cover take the props' moon shadows),
// both shader_feature_local; URP's main-light shadow variants (only matter with _RECEIVE_SHADOWS); fog; instancing.
//
// The mesh is a quad authored flat on the XZ ground (SpriteSheetLibrary.FillQuad): x is the sprite's right, z its up.
// Flat (_Billboard 0) draws it as authored. Upright (_Billboard 1) maps the same offsets onto the camera's right and up
// axes, so a sprite looks exactly as it did from straight above, from any camera angle; a rotation in the matrix
// (projectile heading, aligned effects) becomes a roll on screen. An upright quad sits at one depth, its pivot's, pulled
// _DepthPull units toward the camera so the ground never cuts the part below the pivot and its feet never z-fight.
//
// The frame comes from the object matrix: the quad is flat, so its local Y axis is free, and the length of the matrix's
// Y column carries 1 + frame + (hit flash ? 1024 : 0) (Hordebreak.Core.SpriteFrames.Pack). That lets one instanced draw
// show a whole horde, each on its own frame. Props that play by themselves (_AnimateByTime) take the frame from the
// clock instead, offset by where they stand so a row of torches doesn't flicker in step.
//
// Cutout materials: hard alpha, depth write, AlphaTest queue (bodies, props). Blend materials: soft alpha over the
// solid layer, no depth write, Transparent queue (glow, smoke, shadows, light pools). The builder sets both up.
//
// _Glow (0.0.4 hybrid look) lifts only the hottest pixels above white, so URP bloom (threshold 1.2) haloes an effect's
// core the way it haloes the glowing voxels, while its dark rims keep their colour: pixelfx's hot core under dark rims.
Shader "Hordebreak/PixelSprite"
{
    Properties
    {
        [Header(Sheet)]
        [NoScaleOffset] _MainTex ("Sheet", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Sheet ("Columns, Rows, Frames, Fps", Vector) = (1, 1, 1, 0)
        [Toggle] _AnimateByTime ("Animate by time", Float) = 0
        [Header(Facing)]
        [Toggle] _Billboard ("Stand up facing the camera", Float) = 0
        _DepthPull ("Depth pull toward camera (world units)", Range(0, 4)) = 0.35
        [Header(Look)]
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
        _FlashColor ("Hit flash color (alpha = strength)", Color) = (1, 1, 1, 0.85)
        _Glow ("Glow: how far the brightest pixels rise above white", Range(0, 4)) = 0
        [Toggle(_RECEIVE_SHADOWS)] _ReceiveShadows ("Receive moon shadows", Float) = 0
        _ShadowColor ("Shadow color (multiplies)", Color) = (0.45, 0.5, 0.68, 1)
        [HideInInspector] _IsEffect ("Effect (faded by the effect opacity option)", Float) = 0
        [HideInInspector] _IsThreat ("Threat (recoloured and boosted by the readability options)", Float) = 0
        [Header(Blending)]
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha clip", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth write", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Must match Hordebreak.Core.SpriteFrames.MaxFrames: the flash flag's place value in the packed matrix column.
        #define SPRITE_MAX_FRAMES 1024.0
        // A cheap per-position hash (the classic sin-dot one): only used to stagger looping props, so quality is moot.
        #define PHASE_HASH_DIR float2(12.9898, 78.233)
        #define PHASE_HASH_SCALE 43758.5453
        // Brightness where _Glow starts to lift a pixel: mid tones and dark rims stay as drawn.
        #define GLOW_KNEE 0.55

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _Sheet;
            float _AnimateByTime;
            float _Billboard;
            float _DepthPull;
            half _Cutoff;
            half4 _FlashColor;
            half4 _ShadowColor;
            half _Glow;
            half _IsEffect;
            half _IsThreat;
        CBUFFER_END

        // Options (Hordebreak.Gameplay.DisplayOptions sets them; unset globals read 0, the full look):
        // _HordebreakFlashDim 0..1 takes the hit flash down, _HordebreakEffectFade 0..1 dithers away that share of every
        // material drawn as an effect (_IsEffect, set per batch for the player's weapons and one-shot effects).
        half _HordebreakFlashDim;
        half _HordebreakEffectFade;
        // Set every frame by Hordebreak.Gameplay.CameraFollow: xz = the hero on the ground.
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

        // 4x4 ordered dither, 0..1: a stable screen-space pattern (the same as SH_Env_Voxel's).
        half BayerDither(float2 pixel)
        {
            const half bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint2 p = (uint2)pixel % 4u;
            return (bayer[p.y * 4 + p.x] + 0.5h) / 16.0h;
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

        // The weather's colour shift on a lit colour: drains a share of its colour, then multiplies it.
        half3 WeatherGrade(half3 color)
        {
            half luma = dot(color, half3(0.299h, 0.587h, 0.114h));
            return lerp(color, luma.xxx, _HordebreakWeatherGrade.a) * (1.0h + _HordebreakWeatherGrade.rgb);
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half flash : TEXCOORD1;
            float fogDepth : TEXCOORD2; // view depth; the fog factor is worked out per pixel
            float3 positionWS : TEXCOORD3;
        };

        Varyings SpriteVert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);

            float4x4 m = GetObjectToWorldMatrix();
            float packed = length(float3(m._m01, m._m11, m._m21));
            float value = max(0.0, round(packed) - 1.0);
            float flash = step(SPRITE_MAX_FRAMES - 0.5, value);
            float frame = value - flash * SPRITE_MAX_FRAMES;
            float3 origin = float3(m._m03, m._m13, m._m23);

            float frames = max(1.0, _Sheet.z);
            if (_AnimateByTime > 0.5)
            {
                float phase = frac(sin(dot(origin.xz, PHASE_HASH_DIR)) * PHASE_HASH_SCALE);
                frame = floor(_Time.y * _Sheet.w + phase * frames);
            }
            frame = fmod(max(frame, 0.0), frames);

            // Frames run left to right, top row first; texture v runs bottom up. A one-frame sheet passes uv through,
            // so a tiled ground (uv past 1, repeat wrap) works too.
            float columns = max(1.0, _Sheet.x);
            float rows = max(1.0, _Sheet.y);
            float column = fmod(frame, columns);
            float row = floor(frame / columns);
            output.uv = float2((column + input.uv.x) / columns, (rows - 1.0 - row + input.uv.y) / rows);

            // The quad's offset from its pivot as the matrix places it on the ground (scale, mirror, heading). Its local
            // y is 0, so the packed Y column adds nothing.
            float3 offset = mul((float3x3)m, input.positionOS.xyz);
            float3 cameraRight = UNITY_MATRIX_V[0].xyz;
            float3 cameraUp = UNITY_MATRIX_V[1].xyz;
            float3 upright = origin + cameraRight * offset.x + cameraUp * offset.z;
            float3 positionWS = lerp(origin + offset, upright, _Billboard);
            output.positionCS = TransformWorldToHClip(positionWS);

            // Upright: every vertex takes the depth of the pivot pulled toward the camera (same view depth, so same w).
            float3 toCamera = normalize(GetCameraPositionWS() - origin);
            float4 pivotCS = TransformWorldToHClip(origin + toCamera * _DepthPull);
            float pulledZ = pivotCS.z / pivotCS.w * output.positionCS.w;
            output.positionCS.z = lerp(output.positionCS.z, pulledZ, _Billboard);

            output.positionWS = positionWS;
            output.flash = (half)flash;
            // Fog from the view depth (orthographic-safe, per pixel: see SH_Env_Voxel). An upright sprite takes its
            // pivot's depth, so it fades as one piece; flat ground takes each pixel's, however large its triangles.
            output.fogDepth = -TransformWorldToView(lerp(positionWS, origin, _Billboard)).z;
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "PixelSprite"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _RECEIVE_SHADOWS
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Tint;
                #if defined(_ALPHATEST_ON)
                clip(color.a - _Cutoff);
                color.a = 1.0;
                #endif
                #if defined(_ALPHATEST_ON) && defined(_RECEIVE_SHADOWS)
                // The ground and its cover get wet, or white with snow, or grey with ash.
                color.rgb = WeatherSurface(color.rgb, input.positionWS.xz, 1.0h);
                #endif
                EffectFadeClip(input.positionCS.xy);
                color.rgb = lerp(color.rgb, _FlashColor.rgb, input.flash * _FlashColor.a * (1.0h - _HordebreakFlashDim));
                // Only the near-white core rises: the brightest channel past GLOW_KNEE scales up to 1 + _Glow.
                half peak = max(color.r, max(color.g, color.b));
                color.rgb *= 1.0 + _Glow * smoothstep(GLOW_KNEE, 1.0, peak);
                color.rgb = ThreatColor(color.rgb);
                half boost = ThreatBoost();
                color.rgb *= boost;
                color.a = saturate(color.a * boost);
                #if defined(_RECEIVE_SHADOWS)
                half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(input.positionWS));
                color.rgb *= lerp(_ShadowColor.rgb, half3(1, 1, 1), shadow);
                #endif
                color.rgb = MixFog(color.rgb, ComputeFogFactorZ0ToFar(input.fogDepth));
                #if defined(_ALPHATEST_ON)
                // Solid sprites (the ground, decor, the horde) fade into the weather past the sight radius. Soft sprites
                // (telegraphs, elite auras, enemy shots, spells) stay seen, so nothing that can hurt the hero is hidden.
                color.rgb = WeatherGrade(color.rgb);
                color.rgb = lerp(color.rgb, _HordebreakWeatherFog.rgb, WeatherSightFog(input.positionWS, input.positionCS.xy));
                #endif
                return color;
            }
            ENDHLSL
        }

        // Depth for cutout sprites, in case a renderer feature asks for a depth prepass.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON

            half DepthFrag(Varyings input) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * _Tint.a - _Cutoff);
                #endif
                EffectFadeClip(input.positionCS.xy);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
