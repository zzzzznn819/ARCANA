Shader "ARCANA/Workshop Decor Surface"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 150
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard vertex:vert noforwardadd

        struct Input
        {
            float4 tint;
            float2 materialResponse;
        };

        void vert(inout appdata_full vertex, out Input output)
        {
            UNITY_INITIALIZE_OUTPUT(Input, output);
            output.tint = vertex.color;
            output.materialResponse = vertex.texcoord.xy;
        }

        void surf(Input input, inout SurfaceOutputStandard output)
        {
            output.Albedo = input.tint.rgb;
            output.Smoothness = input.materialResponse.x;
            output.Metallic = input.materialResponse.y;
            output.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
