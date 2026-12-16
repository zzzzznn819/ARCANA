Shader "ARCANA/Garden Grass"
{
    Properties
    {
        _Shade ("Shaded Grass", Color) = (0.27, 0.40, 0.20, 1)
        _Sunlit ("Fresh Grass", Color) = (0.52, 0.62, 0.31, 1)
        _Blade ("Grass Tips", Color) = (0.62, 0.70, 0.36, 1)
        _Soil ("Cut Edge", Color) = (0.30, 0.23, 0.15, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        #pragma target 3.0

        fixed4 _Shade, _Sunlit, _Blade, _Soil;
        struct Input { float3 worldPos; float3 worldNormal; };

        float hash(float2 p)
        {
            float3 q = frac(float3(p.xyx) * .1031);
            q += dot(q, q.yzx + 33.33);
            return frac((q.x + q.y) * q.z);
        }

        float noise(float2 p)
        {
            float2 cell = floor(p), f = frac(p);
            float2 a = f * f * (3 - 2 * f);
            return lerp(lerp(hash(cell), hash(cell + float2(1,0)), a.x),
                        lerp(hash(cell + float2(0,1)), hash(cell + 1), a.x), a.y);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 p = IN.worldPos.xz;
            float patches = .65 * noise(p * .72) + .35 * noise(p * 2.65);
            float grain = noise(p * 23.0);
            fixed3 grass = lerp(_Shade.rgb, _Sunlit.rgb, saturate(patches * .92 + grain * .16));

            float2 cells = p * 9;
            float seed = hash(floor(cells));
            float2 mark = frac(cells) - float2(.28 + seed * .42, .24 + frac(seed * 9) * .46);
            mark.x += mark.y * (seed - .50);
            float taper = saturate(1 - abs(mark.y) * 5);
            float aa = max(fwidth(mark.x), .006);
            float tip = (1 - smoothstep(.035 * taper, .035 * taper + aa, abs(mark.x))) *
                        smoothstep(0, .42, taper) * step(.28, seed);
            tip *= 1 - smoothstep(.08, .30, aa);
            grass = lerp(grass, _Blade.rgb, tip * .27);
            float top = smoothstep(.20,.64,IN.worldNormal.y);
            fixed3 earth = _Soil.rgb * lerp(.85,1.13,noise(p * 10 + IN.worldPos.y * 9));
            o.Albedo = lerp(earth, grass, top);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
