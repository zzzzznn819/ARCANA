Shader "ARCANA/Boiling Particles"
{
    Properties { [Toggle] _Steam ("Steam", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float _Steam;
            struct Output
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output vert(appdata_full v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                UNITY_INITIALIZE_OUTPUT(Output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy * 2 - 1;
                o.color = v.color;
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                float2 p = i.uv;
                float r = length(p);
                float ring = smoothstep(0.55,0.9,r) * (1-smoothstep(0.9,1,r));
                float glint = 1-smoothstep(0.07,0.24,length(p-float2(-0.33,0.43)));
                float bubble = ring * 0.85 + glint + 0.13 * (1-smoothstep(0.86,1,r));
                float cloud = saturate(1-r*r);
                cloud *= cloud * (0.77 + 0.23*sin(p.x*8+sin(p.y*6))*cos(p.y*7));
                return fixed4(i.color.rgb, i.color.a * saturate(lerp(bubble,cloud,_Steam)));
            }
            ENDCG
        }
    }
}
