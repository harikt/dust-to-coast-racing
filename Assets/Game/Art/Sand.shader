// Beach sand laid over the desert ground. uv is the ground texture; uv2.x is how much sand there is, uv2.y the height above the water in metres.
Shader "Game/Sand"
{
    Properties { _BaseMap("Ground", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Geometry+5" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; CBUFFER_END
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 sand : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 sun : TEXCOORD1; half3 sky : TEXCOORD2; float3 sandFog : TEXCOORD3; float4 shadow : TEXCOORD4; };
            V vert(A i)
            {
                V o; float3 world = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(world); o.uv = i.uv;
                o.sandFog = float3(i.sand, ComputeFogFactor(o.pos.z)); o.shadow = TransformWorldToShadowCoord(world);
                float3 n = TransformObjectToWorldNormal(i.normal); Light sun = GetMainLight();
                o.sun = sun.color * saturate(dot(n, sun.direction)); o.sky = SampleSH(n); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half3 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; half grain = dot(t, half3(.3, .5, .2));
                half wet = 1 - smoothstep(.2, .9, i.sandFog.y);
                half3 c = lerp(half3(.70, .57, .41), half3(.30, .23, .16), wet) * (.72 + grain * .8) * (i.sun * MainLightRealtimeShadow(i.shadow) + i.sky);
                return half4(MixFog(c, i.sandFog.z), i.sandFog.x);
            }
            ENDHLSL
        }
    }
}
