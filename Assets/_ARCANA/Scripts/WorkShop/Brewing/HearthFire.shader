Shader "Arcana/Hearth Fire"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Input
            {
                float4 position : POSITION;
                float3 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 position = v.position;
                float3 uv = v.uv;
                float t = _Time.y * 8 + uv.z;
                position.y *= .81 + .16 * sin(t) + .09 * sin(1.71 * t);
                o.pos = UnityObjectToClipPos(position);
                o.uv = uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float h = i.uv.y;
                float t = _Time.y * 9 + i.uv.z;
                float curl = (.27 * sin(t - 7 * h) + .10 * sin(t * 1.7 - h * 12)) * h;
                float x = abs(i.uv.x * 2 - 1 - curl);
                float heat = 1 - h - x * (1.05 + .13 * sin(t - h * 10));
                half3 col = lerp(half3(1,.15,.024), half3(1,.62,.055), smoothstep(.05,.43,heat));
                col = lerp(col, half3(1,.96,.57), smoothstep(.37,.77,heat));
                #ifndef UNITY_COLORSPACE_GAMMA
                    col = GammaToLinearSpace(col);
                #endif
                return half4(col, smoothstep(-.03,.14,heat) * (1 - .32 * h));
            }
            ENDCG
        }
    }
}
