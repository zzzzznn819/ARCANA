Shader "ARCANA/Potion Liquid"
{
    Properties
    {
        _Color ("Potion colour", Color) = (1, 1, 1, 1)
        [Toggle] _Pool ("Ripple surface", Float) = 0
        _Flow ("Ripple amplitude", Float) = 0
        _Dissolve ("Purge", Range(0,1)) = 0
        _Phase ("Flow phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            float4 _Color;
            float _Pool, _Flow, _Phase, _Dissolve;
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Output vert(appdata_full v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                UNITY_INITIALIZE_OUTPUT(Output, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float2 p = v.texcoord.xy * 2 - 1;
                float wave = sin(9 * p.x + _Phase * 2) * cos(7 * p.y - _Phase);
                v.vertex.y += _Pool * _Flow * 0.022 * wave * saturate(1 - dot(p,p));
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = p;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }

            fixed4 frag(Output i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = normalize(i.view);
                float rim = pow(1 - saturate(abs(dot(n,v))), 3);
                float light = 0.89 + 0.37 * n.y + 0.09 * n.x;
                float shine = 0.58 * pow(saturate(dot(n,normalize(v + float3(-0.4,0.8,0.3)))), 30);
                if (_Pool > 0.5)
                {
                    float2 p = i.uv;
                    float r = length(p);
                    float a = r * 5 + 0.39 * _Phase;
                    float2 q = float2(dot(p,float2(cos(a),-sin(a))), dot(p,float2(sin(a),cos(a))));
                    float f = 0.5 + 0.5 * sin(13*q.x + sin(8*q.y + _Phase) + 3*sin(q.y*5));
                    f = lerp(f, 0.5 + 0.5 * sin(12*p.y + 4*cos(6*p.x+_Phase)), 0.32);
                    if (_Dissolve > 0)
                    {
                        float edge = .22 + .44*f + .20*r + .07*sin(q.x*31 + q.y*17) - _Dissolve;
                        clip(edge);
                        shine += .55 * (1 - smoothstep(0,.08,edge));
                    }
                    light = 1.05 - 0.35 * r*r + (0.14 + _Flow*0.20) * (f-0.5);
                    shine += pow(f,12) * (0.016 + 0.077*_Flow);
                    rim = smoothstep(0.965,1,r) * 0.75;
                }
                return float4(_Color.rgb * light + rim * 0.23 + shine, 1);
            }
            ENDCG
        }
    }
}
