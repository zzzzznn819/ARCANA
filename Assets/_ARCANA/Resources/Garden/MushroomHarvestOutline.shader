Shader "ARCANA/Mushroom Harvest Outline"
{
    Properties
    {
        [HDR] _Color ("Gold", Color) = (2.5,1.4,0.2,1)
        _Width ("Outline Width (m)", Float) = 0.004
        _Center ("Mesh center", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 position : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _Color;
            float _Width;
            float4 _Center;

            Output vert(Input input)
            {
                Output output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Output, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
                float3 delta = worldPosition - mul(unity_ObjectToWorld, float4(_Center.xyz, 1)).xyz;
                float3 direction = delta * rsqrt(max(dot(delta, delta), 1e-8));
                output.position = UnityWorldToClipPos(worldPosition + direction * _Width);
                return output;
            }

            half4 frag(Output input) : SV_Target
            {
                return _Color;
            }
            ENDCG
        }
    }
}
