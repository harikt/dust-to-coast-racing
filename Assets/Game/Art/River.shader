// A slow river. uv.x is the water depth in metres.
Shader "Game/River"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float2 depthFog : TEXCOORD1; };
            V vert(A i) { V o; o.world = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.depthFog = float2(i.uv.x, ComputeFogFactor(o.pos.z)); return o; }
            float2 Wave(float2 p, float2 dir, float size, float speed) { return dir * cos(dot(p, dir) * size + _Time.y * speed); }
            half4 frag(V i) : SV_Target
            {
                float3 toEye = _WorldSpaceCameraPos - i.world; float far = length(toEye); float3 eye = toEye / far; float2 p = i.world.xz + 1.1 * sin(i.world.zx * .37);
                float3 seen = saturate(1.4 - far * float3(.006, .011, .02)); // waves fade out before they get finer than a pixel
                float2 slope = Wave(p, float2(.92, .39), 1.3, 1.6) * seen.x + Wave(p, float2(-.30, .95), 2.3, 1.9) * seen.y + Wave(p, float2(.70, -.71), 4.1, 2.8) * seen.z;
                float3 n = normalize(float3(-slope.x * .04, 1, -slope.y * .04)); float depth = i.depthFog.x; Light sun = GetMainLight();
                half3 water = lerp(half3(.16, .17, .08), half3(.03, .09, .07), saturate(depth / 1.2));
                float toSun = saturate(dot(normalize(eye.xz), -normalize(sun.direction.xz))); half3 sky = lerp(half3(.26, .38, .46), half3(.70, .55, .36), pow(toSun, 10));
                half3 c = lerp(water, sky, .05 + .8 * pow(1 - saturate(dot(n, eye)), 3.5)); c *= 1 + (slope.x + slope.y) * .06;
                c += sun.color * pow(saturate(dot(n, normalize(sun.direction + eye))), 260) * .7;
                c = lerp(c, half3(.55, .54, .46), smoothstep(.09, .02, depth) * .5);
                return half4(MixFog(c, i.depthFog.y), 1);
            }
            ENDHLSL
        }
    }
}
