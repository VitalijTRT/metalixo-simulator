// Baltic sky: gradient, sun and drifting clouds driven by the game's day cycle.
Shader "Metalixo/Sky"
{
    Properties { _Top ("Top", Color) = (0.36, 0.5, 0.7, 1) _Horizon ("Horizon", Color) = (0.8, 0.85, 0.9, 1) _Cloud ("Clouds", Range(0, 1)) = 0.4 _Light ("Light", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Top, _Horizon; half _Cloud, _Light; CBUFFER_END
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.p = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y); }
            float Fbm(float2 p) { float s = 0, a = 0.5; for (int i = 0; i < 5; i++) { s += a * Noise(p); p = float2(p.x * 1.6 - p.y * 1.2, p.x * 1.2 + p.y * 1.6) + 7.3; a *= 0.5; } return s; }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.d); half h = saturate(d.y); half3 c = lerp(_Horizon.rgb, _Top.rgb, pow(h, 0.55));
                float3 s = _MainLightPosition.xyz; float m = saturate(dot(d, s)); half3 sun = _MainLightColor.rgb;
                c += sun * (pow(m, 900) * 6 + pow(m, 24) * 0.12) * (1 - _Cloud * 0.9);
                if (d.y > 0.01)
                {
                    float2 p = d.xz / (d.y + 0.12) * 1.3 + _Time.y * float2(0.006, 0.003); float n = Fbm(p), n2 = Fbm(p + s.xz * 0.35);
                    float cover = lerp(0.62, 0.12, _Cloud); float a = smoothstep(cover, cover + 0.3, n); half lit = saturate(0.75 + (n - n2) * 2.2);
                    half3 cl = lerp(_Horizon.rgb * 0.62, lerp(half3(1, 1, 1), _Horizon.rgb, 0.35) * (0.25 + 0.75 * _Light) + sun * 0.12 * (1 - _Cloud), lit); c = lerp(c, cl, a * smoothstep(0.01, 0.16, d.y) * 0.92);
                }
                else c = lerp(c, _Horizon.rgb * 0.55, saturate(-d.y * 6));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
