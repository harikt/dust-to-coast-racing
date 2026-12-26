// Grass that turns to earth on steep slopes and beside the road. Colour r: earth beside the road, g: shade under trees, b: wet river bank.
Shader "Game/Meadow"
{
    Properties { _BaseMap("Grass", 2D) = "white" {} _Earth("Earth", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_Earth);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; CBUFFER_END
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 sun : TEXCOORD1; half3 sky : TEXCOORD2; float3 steepFog : TEXCOORD3; float4 shadow : TEXCOORD4; half3 color : TEXCOORD5; };
            V vert(A i)
            {
                V o; float3 world = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(world); o.uv = i.uv; o.color = i.color.rgb;
                float3 n = TransformObjectToWorldNormal(i.normal); o.steepFog = float3(1 - n.y, ComputeFogFactor(o.pos.z), GetMainLightShadowFade(world)); o.shadow = TransformWorldToShadowCoord(world);
                Light sun = GetMainLight(); o.sun = sun.color * saturate(dot(n, sun.direction)); o.sky = SampleSH(n); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half3 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; half3 e = SAMPLE_TEXTURE2D(_Earth, sampler_BaseMap, i.uv).rgb;
                // The same picture much larger breaks up the repeats and gives light and dark meadows.
                half big = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.yx * .047).g; half l = dot(t, half3(.3, .55, .15));
                half3 grass = lerp(half3(.19, .44, .07), half3(.39, .57, .14), saturate(big * 3.2 - .25)) * (l * 1.15 + .02);
                half bare = saturate(max(i.color.r * 1.5, smoothstep(.3, .5, i.steepFog.x)) + (l - .22) * 1.2 * step(.05, i.color.r + i.steepFog.x)); bare = max(bare, i.color.b * .85);
                half3 c = lerp(grass, e * half3(.46, .50, .42) * (1 - .45 * i.color.b), bare) * (1 - .5 * i.color.g);
                c *= i.sun * lerp(MainLightRealtimeShadow(i.shadow), 1, i.steepFog.z) + i.sky;
                return half4(MixFog(c, i.steepFog.y), 1);
            }
            ENDHLSL
        }
    }
}
