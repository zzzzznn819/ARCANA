Shader "ARCANA/Processing Guide Outline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (1, 0.76, 0.28, 1)
        _OutlineWidth ("Outline Width", Float) = 0.0025
        _HighlightIntensity ("Highlight Intensity", Range(0, 1)) = 0.75
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZTest LEqual
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth;
            half _HighlightIntensity;

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 clipPosition : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world = mul(unity_ObjectToWorld, input.vertex).xyz;
                world += UnityObjectToWorldNormal(input.normal) * _OutlineWidth;
                output.clipPosition = UnityWorldToClipPos(world);
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 color = _OutlineColor;
                color.a *= _HighlightIntensity;
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
