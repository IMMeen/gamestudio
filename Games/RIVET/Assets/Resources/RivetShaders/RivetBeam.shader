// The stasis beam as a volume: an open cylinder whose brightness falls off toward its silhouette (view-facing
// normals bright, grazing ones fade), so it reads as a soft column from any angle instead of flat camera-facing
// sheets. Additive, both faces (the far wall adds depth), with bands of energy crawling up it and soft ends.
Shader "Rivet/Stasis Beam"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.72, 0.9, 1, 1)
        _Intensity("Intensity", Float) = 1
        _EdgePower("Edge softness", Float) = 1.6
        _Rim("Edge sheen", Float) = 0.35
        _BandTex("Bands", 2D) = "white" {}
        _BandScroll("Band scroll (uv/s)", Vector) = (0.05, -0.6, 0, 0)
        _BandAmount("Band amount", Range(0, 1)) = 0.5
        _EndFade("End fade", Range(0.01, 0.5)) = 0.08
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull (Front: only the far wall, so whatever is inside reads against it)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BandTex); SAMPLER(sampler_BandTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Intensity, _EdgePower, _Rim, _BandAmount, _EndFade; float4 _BandTex_ST, _BandScroll;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float facing = abs(dot(normalize(i.normalWS), viewDir));
                float body = pow(facing, _EdgePower);                       // dense through the middle, soft at the edges
                float sheen = _Rim * smoothstep(0.15, 0.45, facing) * (1 - smoothstep(0.45, 0.8, facing));   // a brighter skin just inside the edge
                float2 buv = i.uv * _BandTex_ST.xy + _BandTex_ST.zw + _BandScroll.xy * _Time.y;
                float bands = lerp(1, SAMPLE_TEXTURE2D(_BandTex, sampler_BandTex, buv).a * 1.6, _BandAmount);
                float ends = smoothstep(0, _EndFade, i.uv.y) * smoothstep(0, _EndFade, 1 - i.uv.y);
                float a = (body + sheen) * bands * ends * _Intensity;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
