// Beach sand laid over the desert ground. uv is the ground texture, uv2.x how much sand there is.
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; CBUFFER_END
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 sand : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; float2 sandFog : TEXCOORD2; };
            V vert(A i)
            {
                V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; o.sandFog = float2(i.sand.x, ComputeFogFactor(o.pos.z));
                float3 n = TransformObjectToWorldNormal(i.normal); Light sun = GetMainLight();
                o.light = half4(sun.color * saturate(dot(n, sun.direction)) + SampleSH(n), 1); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half3 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; half grain = dot(t, half3(.3, .5, .2));
                half3 c = half3(.66, .53, .37) * (.72 + grain * .8) * i.light.rgb;
                return half4(MixFog(c, i.sandFog.y), i.sandFog.x);
            }
            ENDHLSL
        }
    }
}
