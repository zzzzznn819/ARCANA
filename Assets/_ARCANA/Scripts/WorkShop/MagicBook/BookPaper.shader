Shader "ARCANA/Book Paper"
{
    Properties
    {
        _Picture ("Illustration", 2D) = "white" {}
        _FontTex ("Glyphs", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Back
            ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _Picture, _FontTex;
            float4 _ImageRect, _Size;
            float _Turn, _Back, _Hover, _CanTurn, _Illustrated, _Numbered;

            struct Input
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Output
            {
                float4 position : SV_POSITION;
                float3 page : TEXCOORD0;
                float2 atlas : TEXCOORD1;
                float shade : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                UNITY_INITIALIZE_OUTPUT(Output, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float2 uv = v.position.xy;
                float u = lerp(uv.x, 1-uv.x, _Back);
                float travel = sin(UNITY_PI * _Turn);
                // Integrate a circular arc of fixed length. The bottom corner leads the top.
                float bend = travel * (1.35 - .36 * uv.y);
                float angle = _Turn * UNITY_PI - .53 * bend + travel * (.5 - uv.y) * .27;
                float halfArc = .5 * bend * u;
                float mid = angle + halfArc;
                float chord = _Size.x * u * (halfArc > .0001 ? sin(halfArc)/halfArc : 1);
                float tangent = mid + halfArc;
                float ink = v.position.z;
                float lift = (.00008 + ink * .00039) * (1 - 2 * _Back);
                float x = _Size.z * cos(angle) + chord * cos(mid) - lift * sin(tangent);
                float y = .01455 + .0025 * _Turn + _Size.z * sin(angle)
                        + chord * sin(mid) + lift * cos(tangent);
                o.position = UnityObjectToClipPos(float3(-x, y, (.5-uv.y) * _Size.y));
                o.page = v.position.xyz;
                o.atlas = v.uv;
                o.shade = (.79 + .21 * abs(cos(tangent))) * (1-.17*exp(-u*16));
                return o;
            }

            float edge(float d, float width)
            {
                return 1 - smoothstep(width, width + max(fwidth(d), .3), abs(d));
            }

            fixed4 frag(Output i) : SV_Target
            {
                float2 uv = i.page.xy;
                float3 ink = float3(.067,.034,.026);
                float3 paper = float3(.57,.494,.31);
                if (i.page.z > .5)
                {
                    // Average subpixel coverage to keep the finer strokes legible in VR.
                    float2 a = ddx(i.atlas) * .25;
                    float2 b = ddy(i.atlas) * .25;
                    float coverage = .25 * (tex2D(_FontTex,i.atlas+a+b).a + tex2D(_FontTex,i.atlas+a-b).a
                                          + tex2D(_FontTex,i.atlas-a+b).a + tex2D(_FontTex,i.atlas-a-b).a);
                    clip(coverage - .015);
                    return float4(lerp(paper,ink,saturate(coverage * 1.35)) * i.shade, 1);
                }
                float2 p = (uv - .5) * float2(132,183);
                float2 q = abs(p);
                float grain = frac(52.982 * frac(dot(floor(p * 4), float2(.06711,.00584))));
                paper += (grain-.5)*.026;
                float3 gold = float3(.29,.136,.038);
                float frame = max(q.x - 60, q.y - 85.5);
                float trimMask = edge(frame, .32) + .63*edge(frame + 1.6, .13);
                float corner = abs(q.x - 56) + abs(q.y - 81.5);
                trimMask += edge(corner-4,.46) + edge(corner,.94);
                float2 crest = float2(q.x,abs(p.y-74));
                float star = min(crest.x + crest.y*.27, crest.y + crest.x*.32);
                trimMask += edge(star,1.44) + edge(crest.x + crest.y - 4.4,.25);
                trimMask += edge(crest.y,.18)*step(9,q.x)*step(q.x,33);
                trimMask += edge(abs(q.x-35)+crest.y,.85);
                trimMask += edge(p.y+79.5,.25)*step(7,q.x)*step(q.x,19)*_Numbered;
                float3 color = lerp(paper,gold,saturate(trimMask));

                if (_Illustrated > .5)
                {
                    float2 imageUV = (uv-_ImageRect.xy)/max(_ImageRect.zw, .00001);
                    fixed4 picture = tex2D(_Picture,imageUV);
                    if (all(imageUV >= 0) && all(imageUV <= 1))
                        color = lerp(color,picture.rgb,picture.a);
                }

                // Gilt corner tab, pointing away from the binding.
                if (_CanTurn > .5)
                {
                    float2 a = float2(p.x * (1-2*_Back) - 49, p.y + 72);
                    float tag = max(abs(a.x) - 9, a.y + .47*abs(a.x) - 12);
                    if (tag < 0)
                    {
                        color = lerp(float3(.067,.026,.056),float3(.064,.21,.18),_Hover);
                        float arrow = max(abs(a.x + abs(a.y)*.84 - 2.8) - 1.45, abs(a.y) - 5.3);
                        color = lerp(color,float3(.92,.63,.21),saturate(edge(tag+1.55,.38)+1-smoothstep(0,.65,arrow)));
                    }
                }
                return float4(color * i.shade,1);
            }
            ENDCG
        }
    }
}
