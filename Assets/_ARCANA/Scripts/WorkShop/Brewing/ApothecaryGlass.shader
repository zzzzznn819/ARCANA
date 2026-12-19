Shader "ARCANA/Apothecary Glass"
{
    Properties
    {
        _Color ("Tint", Color) = (.72,.95,1,.1)
        _Edge ("Edge", Color) = (.26,.42,.46,1)
        _Gloss ("Reflection", Range(0,1)) = .82
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float4 _Color, _Edge;
            float _Gloss;
            struct Out
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Out vert(appdata_full v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Out o;
                UNITY_INITIALIZE_OUTPUT(Out,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }
            fixed4 frag(Out i) : SV_Target
            {
                float3 n = normalize(i.normal), v = normalize(i.view);
                float3 r = reflect(-v,n);
                float edge = pow(1-saturate(dot(v,n)),2.6);
                // Two tall reflected windows and warm light along the rounded rim.
                float stripe = (1-smoothstep(.018,.13,abs(r.z-.74))) *
                    smoothstep(.15,.55,-r.x) * smoothstep(-.55,.18,r.y);
                stripe += (1-smoothstep(.008,.075,abs(r.z+.83))) *
                    smoothstep(-.55,.08,r.y) * smoothstep(.12,.4,-r.x);
                float shine = saturate(stripe + .8*pow(saturate(r.y),19) +
                    .37*pow(saturate(-r.y),13) + .42*pow(saturate(r.x),24));
                float3 tint = lerp(_Color.rgb,_Edge.rgb,edge);
                float a = saturate(_Color.a + edge*.78 + shine*_Gloss);
                return fixed4(lerp(tint,float3(1,.99,.93),shine),a);
            }
            ENDCG
        }
    }
}
