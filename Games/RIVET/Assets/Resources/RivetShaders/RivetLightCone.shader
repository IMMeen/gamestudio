// A light volume under a fixture (Deep Storage lighting plan, Level 1 first): a flat trapezoid in its object's XY
// plane, the fixture's edge (width _W0) at y 0 and the floor's (width _W1) at y -_H. Position across and along it come
// from the object-space position (a trapezoid's interpolated uvs shear). Soft at its sides and its ends, densest near the fixture, with two layers of
// slow drifting dust noise so it reads as lit air rather than a flat sheet. Additive; the game drives _Intensity from
// the strip's stutter so the cone dies with the tube.
Shader "Rivet/Light Cone"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.78, 0.88, 1, 1)
        _Intensity("Intensity", Float) = 1
        _EdgeSoft("Edge softness", Range(0.05, 1)) = 0.55
        _W0("Top width", Float) = 1
        _W1("Bottom width", Float) = 4
        _H("Height", Float) = 4
        _Falloff("Falloff toward the floor", Float) = 1.4
        _NoiseTex("Dust noise", 2D) = "white" {}
        _NoiseAmount("Noise amount", Range(0, 1)) = 0.55
        _Scroll("Noise scroll (layer 1 xy, layer 2 zw; uv/s)", Vector) = (0.03, -0.05, -0.02, -0.11)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Cone"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Intensity, _EdgeSoft, _Falloff, _NoiseAmount; float _W0, _W1, _H; float4 _NoiseTex_ST, _Scroll;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 os : TEXCOORD0; float2 wuv : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.os = v.positionOS.xy;
                o.wuv = ws.xy * 0.35;   // world-space dust, so neighbouring cones don't share a pattern
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float along01 = saturate(1 + i.os.y / _H);                     // 0 at the floor, 1 at the fixture
                float hw = lerp(_W1, _W0, along01) * 0.5;
                float across = saturate(1 - abs(i.os.x) / hw);
                float2 uv = float2(0, along01);
                float sides = smoothstep(0, _EdgeSoft, across);
                float along = pow(uv.y, _Falloff) * smoothstep(0, 0.12, uv.y) * smoothstep(1, 0.92, uv.y);
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.wuv * _NoiseTex_ST.xy + _Scroll.xy * _Time.y).a;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.wuv * _NoiseTex_ST.xy * 2.3 + _Scroll.zw * _Time.y).a;
                float dust = lerp(1, n1 * n2 * 2.6, _NoiseAmount);
                float a = sides * sides * along * dust * _Intensity;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
