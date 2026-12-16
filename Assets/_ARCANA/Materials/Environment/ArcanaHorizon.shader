Shader "ARCANA/Skybox/Horizon"
{
    Properties
    {
        _SkyColor ("Upper Sky", Color) = (0.39, 0.63, 0.80, 1)
        _HazeColor ("Horizon Haze", Color) = (0.87, 0.87, 0.74, 1)
        _DistantHillColor ("Distant Hills", Color) = (0.47, 0.62, 0.59, 1)
        _HillColor ("Nearby Hills", Color) = (0.32, 0.48, 0.36, 1)
        _GroundColor ("Lower Landscape", Color) = (0.31, 0.40, 0.25, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            half4 _SkyColor, _HazeColor, _DistantHillColor, _HillColor, _GroundColor;

            struct Attributes
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.position);
                output.direction = input.position.xyz;
                return output;
            }

            float Cloud(float3 ray, float3 center, float2 radius)
            {
                center = normalize(center);
                if (dot(ray, center) < 0)
                    return 0;

                float3 right = normalize(cross(float3(0, 1, 0), center));
                float3 up = cross(center, right);
                float2 offset = float2(dot(ray, right), dot(ray, up)) / radius;
                return 1 - smoothstep(0.23, 1, dot(offset, offset));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 ray = normalize(input.direction);
                float azimuth = atan2(ray.x, ray.z + 0.00001);
                float elevation = ray.y;
                half3 color = lerp(_HazeColor.rgb, _SkyColor.rgb,
                    smoothstep(0, 0.72, elevation));

                float clouds =   Cloud(ray, float3(0.40, 0.42,  0.83), float2(0.22, 0.025))
                               + Cloud(ray, float3(0.55, 0.45,  0.73), float2(0.13, 0.030))
                               + Cloud(ray, float3(-0.89, 0.49, 0.32), float2(0.20, 0.026))
                               + Cloud(ray, float3(0.28, 0.52, -0.88), float2(0.23, 0.036));
                color = lerp(color, _HazeColor.rgb, saturate(clouds * 0.38));

                float farRidge = 0.100 + 0.035 * cos(azimuth * 3)
                                       + 0.025 * sin(azimuth * 7 + 1.3)
                                       + 0.012 * cos(azimuth * 13);
                float nearRidge = 0.043 + 0.027 * sin(azimuth * 4 - 1.4)
                                        + 0.013 * cos(azimuth * 11 + 0.4);
                float edge = max(0.001, fwidth(elevation));
                color = lerp(color, _DistantHillColor.rgb,
                    1 - smoothstep(farRidge - edge, farRidge + edge, elevation));
                color = lerp(color, _HillColor.rgb,
                    1 - smoothstep(nearRidge - edge, nearRidge + edge, elevation));

                // Continue the landscape all the way down when the player looks over an edge.
                float lowerView = saturate(-elevation);
                float fieldBands = 0.95 + 0.05 * cos(azimuth * 6 + lowerView * 9);
                color = lerp(color, _GroundColor.rgb * fieldBands, smoothstep(0, 0.62, lowerView));
                return half4(color, 1);
            }
            ENDCG
        }
    }
}
