// SH_Sprite_PixelSprite: Hordebreak's one sprite shader. Author: Hordebreak team (DinHill), Version_0.0.2.
// Purpose: plays a frame of a pixel art sheet on a flat quad lying on the XZ ground.
// Pipeline: URP 17 (Unity 6), Forward. Unlit. Target: desktop. Budget: 1 texture sample per pixel, no branching in the
// fragment beyond the alpha clip; the frame math runs per vertex.
// Keywords: _ALPHATEST_ON (shader_feature_local) only: cutout vs blend. Plus Unity's instancing variants. 4 variants.
//
// The frame comes from the object matrix: the quad is flat, so its local Y axis is free, and the length of the matrix's
// Y column carries 1 + frame + (hit flash ? 1024 : 0) (Hordebreak.Core.SpriteFrames.Pack). That lets one instanced draw
// show a whole horde, each on its own frame. Props that play by themselves (_AnimateByTime) take the frame from the
// clock instead, offset by where they stand so a row of torches doesn't flicker in step.
//
// Cutout materials: hard alpha, depth write, AlphaTest queue (bodies, props). Blend materials: soft alpha over the
// solid layer, no depth write, Transparent queue (glow, smoke, shadows, light pools). The builder sets both up.
Shader "Hordebreak/PixelSprite"
{
    Properties
    {
        [Header(Sheet)]
        [NoScaleOffset] _MainTex ("Sheet", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Sheet ("Columns, Rows, Frames, Fps", Vector) = (1, 1, 1, 0)
        [Toggle] _AnimateByTime ("Animate by time", Float) = 0
        [Header(Look)]
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
        _FlashColor ("Hit flash color (alpha = strength)", Color) = (1, 1, 1, 0.85)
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

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _Sheet;
            float _AnimateByTime;
            half _Cutoff;
            half4 _FlashColor;
        CBUFFER_END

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

            float frames = max(1.0, _Sheet.z);
            if (_AnimateByTime > 0.5)
            {
                float2 origin = float2(m._m03, m._m23);
                float phase = frac(sin(dot(origin, PHASE_HASH_DIR)) * PHASE_HASH_SCALE);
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
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.flash = (half)flash;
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
            #pragma shader_feature_local _ALPHATEST_ON

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Tint;
                #if defined(_ALPHATEST_ON)
                clip(color.a - _Cutoff);
                color.a = 1.0;
                #endif
                color.rgb = lerp(color.rgb, _FlashColor.rgb, input.flash * _FlashColor.a);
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
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
