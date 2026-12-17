// SH_Actor_Silhouette: the hero and the bosses seen through what hides them. Author: Hordebreak team (DinHill), Version_0.1.
// Purpose: in the Ossuary Hills a cliff column can stand between the camera and the hero (or a boss) and hide it whole;
// the voxel shader's see-through hole only thins what stands in front. This draws the parts of a character that are
// behind something (ZTest Greater) as a flat pale shape on a pixel checker, so the player always knows where they are.
// Drawn by Hordebreak.Gameplay.RigBatch with the same matrices as the character, after the world (Transparent queue).
// The character materials write 1 to the stencil (SH_Env_Voxel), and this draws only where the stencil is not 1, so a
// character's own front, or a monster standing before the hero, is never covered by the silhouette.
// Pipeline: URP 17 (Unity 6), Forward. Unlit, alpha blended, no depth write. Target: desktop and web. Budget: one flat
// colour, no texture, no lighting. Keywords: instancing only.
Shader "Hordebreak/ActorSilhouette"
{
    Properties
    {
        _SilhouetteColor ("Colour (alpha = strength)", Color) = (0.78, 0.88, 1, 0.6)
        _CheckerShare ("Share of the pixels drawn (1 solid, 0.5 every other pixel)", Range(0.25, 1)) = 0.75
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Greater
            Cull Back
            Stencil
            {
                Ref 1
                Comp NotEqual
                Pass Keep
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SilhouetteColor;
                half _CheckerShare;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // A 2x2 ordered dither on the screen with a share of its pixels lit: reads as see-through without a soft
                // blend over pixel art. The four thresholds are the 2x2 Bayer matrix, 0 to 0.75.
                const half bayer[4] = { 0.0h, 0.5h, 0.75h, 0.25h };
                uint2 p = (uint2)input.positionCS.xy % 2u;
                clip(_CheckerShare - bayer[p.y * 2u + p.x] - 0.001h);
                return _SilhouetteColor;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
