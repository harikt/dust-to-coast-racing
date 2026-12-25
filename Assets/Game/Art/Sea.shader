// Water for the coast: opaque, no textures, made for a modest phone. uv.x is the water depth in metres.
Shader "Game/Sea"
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
            V vert(A i)
            {
                V o; o.world = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.world);
                o.depthFog = float2(i.uv.x, ComputeFogFactor(o.pos.z)); return o;
            }
            float2 Wave(float2 p, float2 dir, float size, float speed) { return dir * cos(dot(p, dir) * size + _Time.y * speed); }
            half4 frag(V i) : SV_Target
            {
                float3 toEye = _WorldSpaceCameraPos - i.world; float far = length(toEye); float3 eye = toEye / far;
                float2 p = i.world.xz, bend = p + 1.7 * sin(p.yx * .21);
                // Each wave fades out before it gets finer than a pixel, which would show as stripes.
                float4 seen = saturate(1.4 - far * float4(.0028, .0048, .010, .016));
                float2 slope = Wave(bend, float2(.80, .60), .55, 1.1) * seen.x + Wave(bend, float2(-.35, .94), .93, 1.5) * seen.y
                    + Wave(bend, float2(.98, -.20), 1.9, 2.2) * seen.z + Wave(bend, float2(.45, -.89), 3.1, 2.9) * seen.w;
                float3 n = normalize(float3(-slope.x * .055, 1, -slope.y * .055));
                float depth = i.depthFog.x; Light sun = GetMainLight();
                half3 water = lerp(half3(.08, .33, .34), half3(.02, .12, .20), saturate(depth / 4));
                // Rough water mirrors the sky well above the horizon: blue, and golden towards the sun.
                float toSun = saturate(dot(normalize(eye.xz), -normalize(sun.direction.xz)));
                half3 sky = lerp(half3(.20, .33, .44), half3(.62, .47, .30), pow(toSun, 12));
                half fresnel = .04 + .62 * pow(1 - saturate(dot(n, eye)), 4);
                half3 c = lerp(water, sky, fresnel);
                c *= 1 + (slope.x + slope.y) * .07;
                c += sun.color * pow(saturate(dot(n, normalize(sun.direction + eye))), 220) * .9;
                // Far out the sparkle is a soft streak below the sun.
                c += sun.color * pow(toSun, 500) * .45 * saturate(far / 300 - .3);
                // Foam that comes and goes at the edge of the water.
                float edge = .16 + .09 * sin(_Time.y * .8 + p.y * .11) + .05 * sin(p.y * .9 + p.x * .6);
                c = lerp(c, half3(.86, .82, .74), smoothstep(edge, edge * .35, depth) * .85);
                return half4(MixFog(c, i.depthFog.y), 1);
            }
            ENDHLSL
        }
    }
}
