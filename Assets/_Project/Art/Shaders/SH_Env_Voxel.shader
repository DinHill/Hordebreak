// SH_Env_Voxel: Hordebreak's 3D prop shader. Author: Hordebreak team (DinHill), Version_0.0.3.
// Purpose: lights the voxel props (trees, graves, ruins) and characters made by tools/voxelart/build.py with the moon.
// Pipeline: URP 17 (Unity 6), Forward. Target: desktop. Budget: no texture samples; albedo and ambient occlusion come
// from the vertex colour (rgb, a), so every prop shares one material and one SRP Batcher / instancing batch.
// Lighting: wrapped Lambert from the main light with its realtime shadow, plus a flat ambient. Fog. Casts shadows.
// Glow (Version_0.0.4): faces whose uv0.x is 1 (glowing voxels: lanterns, embers, flames, spells) skip the light and
// shine at _GlowIntensity, above 1 so the camera's bloom picks them up. _Flash draws the whole model white: the hit
// flash material (M_Voxel_Flash) is this shader with _Flash = 1.
// See-through: a dithered hole is cut in anything standing between the camera and the player, so a tree in front never
// hides the hero. CameraFollow sets _HordebreakFocus (xyz = point to keep visible, w = hole radius; 0 turns it off).
// Keywords: URP's main-light shadow and fog variants, plus instancing.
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
        CBUFFER_END

        // The see-through hole: it starts this far (world units) in front of the focus, so the player's own ground stays
        // solid, and it fades out from this share of its radius to the edge.
        #define SEE_THROUGH_MARGIN 0.6
        #define SEE_THROUGH_SOFT_EDGE 0.55

        // Set every frame by Hordebreak.Gameplay.CameraFollow: the player's chest and the see-through radius.
        float4 _HordebreakFocus;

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
        ENDHLSL

        Pass
        {
            Name "VoxelLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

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
                float2 uv0 : TEXCOORD0; // x: 1 on glowing faces
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fog : TEXCOORD3;
                half glow : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                // The palette's colours are sRGB; in a Linear project they must be converted, or every voxel comes out
                // lighter and greyer than its hex. Ambient occlusion (alpha) is already a linear factor.
                #if !defined(UNITY_COLORSPACE_GAMMA)
                if (_SrgbColors > 0.5h) output.color.rgb = SRGBToLinear(input.color.rgb);
                #endif
                output.glow = (half)input.uv0.x;
                output.fog = (half)ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                SeeThroughClip(input.positionWS, input.positionCS.xy);
                Light moon = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 n = normalize(input.normalWS);
                half wrapped = saturate((dot(n, moon.direction) + _Wrap) / (1.0h + _Wrap));
                half shadow = moon.shadowAttenuation;
                half3 direct = moon.color * wrapped * shadow;
                half3 ambient = _Ambient.rgb * lerp(_ShadowTint.rgb, half3(1, 1, 1), shadow);
                half occlusion = lerp(1.0h, input.color.a, _OcclusionStrength);
                half3 color = input.color.rgb * (ambient + direct) * occlusion;
                color = lerp(color, input.color.rgb * _GlowIntensity, input.glow);
                color = lerp(color, _FlashColor.rgb, _Flash);
                color = MixFog(color, input.fog);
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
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
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                SeeThroughClip(input.positionWS, input.positionCS.xy);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
