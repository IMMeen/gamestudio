// URP Lit with a layer of settled dust and light wear, for Rivet coming out of storage (the intro and Level 1's
// roll-out). It takes URP Lit's properties, so a Lit material is switched over by changing its shader.
// Dust lies where the surface faced up while he hung in the beam (_DustUp, object space, so it rolls with him):
// dot(n, up) > 0.3, about 70% coverage, colour #8A8478, smoothness 0.05, with finger-width clean streaks where
// he was handled. _DustClear (xyz dir, w cos of radius) wipes a patch where a clump slid off. Scratches and scuffs
// are always on (_Wear). _Dissolve assembles him out of noise (the teleporter's arrival): 1 is gone, 0 solid, with a
// glowing edge (_DissolveEdge) where he's still forming.
Shader "Rivet/Dusty Lit"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}
        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}
        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailNormalMap("Normal Map", 2D) = "bump" {}
        _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0.0
        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        _QueueOffset("Queue offset", Float) = 0.0

        _DustUp("Dust up (object space)", Vector) = (0,1,0,0)
        _DustAmount("Dust amount", Range(0, 1)) = 1
        _DustMax("Dust max cover", Range(0, 1)) = 0.85
        _DustColor("Dust colour", Color) = (0.541, 0.518, 0.471, 1)
        _DustClear("Cleared patch (dir, cos radius)", Vector) = (0,1,0,2)
        _Wear("Scratches and scuffs", Range(0, 1)) = 1
        _Dissolve("Dissolve (1 = gone)", Range(0, 1)) = 0
        [HDR] _DissolveEdge("Dissolve edge", Color) = (0.4, 1, 0.55, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex LitPassVertex
            #pragma fragment DustyPassFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing

            #ifndef REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            float4 _DustUp, _DustClear;
            half4 _DustColor;
            half _DustAmount, _DustMax, _Wear, _Dissolve;
            half4 _DissolveEdge;

            float Hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1,0,0)), f.x), lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x), lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float Fbm(float3 p) { return 0.55 * Noise3(p) + 0.3 * Noise3(p * 2.03 + 7.1) + 0.15 * Noise3(p * 4.1 + 3.3); }

            // a finger-width (about 1.5 cm) clean wipe through the dust, along the plane through c with normal nrm
            float Wipe(float3 p, float3 c, float3 nrm, float3 along, float len)
            {
                float across = abs(dot(p - c, nrm)), alongD = abs(dot(p - c, along));
                return (1.0 - smoothstep(0.005, 0.0085, across)) * (1.0 - smoothstep(len * 0.7, len, alongD));
            }

            void DustyPassFragment(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData;
                InitializeStandardLitSurfaceData(input.uv, surfaceData);

                float3 p = TransformWorldToObject(input.positionWS);
                float3 n = normalize(TransformWorldToObjectNormal(normalize(input.normalWS)));

                // the teleporter's dissolve: noise below the threshold is gone, a glowing seam where he's still forming
                float formEdge = 0;
                if (_Dissolve > 0.001)
                {
                    float nd = Noise3(p * 55) * 0.7 + Noise3(p * 140) * 0.3;
                    clip(nd - _Dissolve * 1.05);
                    formEdge = 1 - smoothstep(0, 0.08, nd - _Dissolve * 1.05);
                }

                // wear: fine scratches (stretched noise in two directions) catch light as bare metal; soft scuffs darken
                float s1 = Noise3(p * float3(900, 40, 40)), s2 = Noise3(float3(p.y * 900, p.x * 40, p.z * 40) + 11);
                float scratch = saturate((max(s1, s2) - 0.86) * 9.0) * step(0.45, Noise3(p * 30 + 5));
                float scuff = smoothstep(0.55, 0.8, Fbm(p * 22 + 2));
                surfaceData.albedo = lerp(surfaceData.albedo, surfaceData.albedo * 0.72, scuff * 0.6 * _Wear);
                surfaceData.albedo = lerp(surfaceData.albedo, max(surfaceData.albedo, 0.55), scratch * 0.55 * _Wear);
                surfaceData.smoothness = lerp(surfaceData.smoothness, surfaceData.smoothness * 0.6, scuff * _Wear);

                // dust: on up-facing surfaces, patchy (about 70% cover), with clean finger streaks
                float up = dot(n, normalize(_DustUp.xyz));
                float face = smoothstep(0.3, 0.62, up);
                float cover = smoothstep(0.32, 0.42, Fbm(p * 34) + 0.12 * (up - 0.5));
                float grain = 0.75 + 0.25 * Noise3(p * 260);
                float wiped = saturate(Wipe(p, float3(0.02, 0.17, 0), float3(0.94, 0, 0.34), float3(-0.34, 0, 0.94), 0.11)
                                     + Wipe(p, float3(-0.05, 0.16, 0.03), float3(0.87, 0, 0.5), float3(-0.5, 0, 0.87), 0.09)
                                     + Wipe(p, float3(0.07, 0.15, -0.02), float3(0.98, 0, -0.2), float3(0.2, 0, 0.98), 0.08));
                float cleared = smoothstep(_DustClear.w, _DustClear.w + 0.04, dot(normalize(p), normalize(_DustClear.xyz)));
                float dust = saturate(face * cover * grain * (1 - wiped) * (1 - cleared)) * _DustAmount * _DustMax;
                surfaceData.albedo = lerp(surfaceData.albedo, _DustColor.rgb, dust);
                surfaceData.metallic = lerp(surfaceData.metallic, 0, dust);
                surfaceData.smoothness = lerp(surfaceData.smoothness, 0.05, dust);
                surfaceData.specular = lerp(surfaceData.specular, 0, dust);
                surfaceData.emission *= (1 - dust * 0.8);
                surfaceData.emission += _DissolveEdge.rgb * formEdge * 4;

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);
                InitializeBakedGIData(input, inputData);
                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent());
                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
    FallBack "Universal Render Pipeline/Lit"
}
