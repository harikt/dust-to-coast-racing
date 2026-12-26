// Trees, bushes and grass as flat cards that turn to face the camera. Position is the foot of the plant, uv2 the corner's offset
// in metres, colour a tint (a: how much it moves in the wind). _Shape holds the direction of the surface (rg) and its shade (b).
Shader "Game/Plants"
{
    Properties { _BaseMap("Plants", 2D) = "white" {} _Shape("Shape", 2D) = "bump" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_Shape); SAMPLER(sampler_Shape);
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; CBUFFER_END
        struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float2 off : TEXCOORD1; half4 color : COLOR; };
        float3 Corner(A i, float3 foot, float3 right)
        {
            float sway = sin(_Time.y * 1.6 + foot.x * .11 + foot.z * .07) * i.off.y * .012 * i.color.a;
            return foot + right * (i.off.x + sway) + float3(0, i.off.y, 0);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 tint : TEXCOORD1; half4 sunFog : TEXCOORD2; half through : TEXCOORD3; };
            V vert(A i)
            {
                V o; float3 foot = TransformObjectToWorld(i.pos.xyz); float2 d = _WorldSpaceCameraPos.xz - foot.xz; float3 to = float3(d.x, 0, d.y) / max(length(d), .01);
                float3 right = float3(-to.z, 0, to.x); // to the right as the camera sees it
                float3 w = Corner(i, foot, right); o.pos = TransformWorldToHClip(w); o.uv = i.uv; o.tint = i.color.rgb;
                float3 l = GetMainLight().direction; o.sunFog = half4(dot(l, right), l.y, dot(l, to), ComputeFogFactor(o.pos.z));
                o.through = .65 * pow(saturate(-dot(l, to)), 1.5); return o; // light through the leaves
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); clip(t.a - .3);
                half3 s = SAMPLE_TEXTURE2D(_Shape, sampler_Shape, i.uv).rgb; half3 n; n.xy = s.rg * 2 - 1; n.z = sqrt(saturate(1 - dot(n.xy, n.xy)));
                half sun = saturate((dot(n, i.sunFog.xyz) + .25) * .8) + i.through;
                half3 c = t.rgb * i.tint * s.b * (GetMainLight().color * sun + SampleSH(half3(0, n.y, 0)) * 1.4);
                return half4(MixFog(c, i.sunFog.w), saturate((t.a - .3) / max(fwidth(t.a), .05) + .5));
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float3 _LightDirection;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; float3 foot = TransformObjectToWorld(i.pos.xyz); float3 to = normalize(float3(_LightDirection.x, 0, _LightDirection.z) + float3(0, 0, 1e-5));
                o.pos = TransformWorldToHClip(Corner(i, foot, float3(-to.z, 0, to.x)));
                #if UNITY_REVERSED_Z
                o.pos.z = min(o.pos.z, UNITY_NEAR_CLIP_VALUE);
                #else
                o.pos.z = max(o.pos.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = i.uv; return o;
            }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - .3); return 0; }
            ENDHLSL
        }
    }
}
