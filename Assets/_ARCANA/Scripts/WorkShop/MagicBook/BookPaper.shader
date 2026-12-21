Shader "ARCANA/Book Paper"
{
    Properties
    {
        _Art0 ("Art 0", 2D) = "white" {}
        _Art1 ("Art 1", 2D) = "white" {}
        _Art2 ("Art 2", 2D) = "white" {}
        _Art3 ("Art 3", 2D) = "white" {}
        _Art4 ("Art 4", 2D) = "white" {}
        _Mask ("Liquid", 2D) = "black" {}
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

            sampler2D _Art0,_Art1,_Art2,_Art3,_Art4,_Mask,_FontTex;
            float4 _Box0,_Box1,_Box2,_Box3,_Box4,_Size,_Liquid,_Gold,_Button;
            float _Silk,_Focus,_Layout,_Masked,_Burst,_Duration;
            float _Turn, _Back, _Hover, _CanTurn, _Numbered;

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

            float stroke(float d,float w) {return 1-smoothstep(w,w+max(fwidth(d),.9),abs(d));}
            float gem(float2 p){return abs(p.x)+abs(p.y);}
            float star4(float2 p){return min(abs(p.x)+.18*abs(p.y),abs(p.y)+.18*abs(p.x));}
            float rule(float2 v,float gap)
            {
                float2 a=abs(v);
                return saturate(stroke(a.y,1)*step(gap,a.x)*step(a.x,358)+stroke(gem(float2(a.x-365,a.y)),6));
            }
            float3 art(float3 bg,sampler2D tex,float4 box,float2 uv,float mainArt)
            {
                float2 t=(uv-box.xy)/max(box.zw,.00001);
                if(box.z>0 && all(t>=0) && all(t<=1))
                {
                    float4 pic=tex2D(tex,t);
                    if(_Layout==6) pic.rgb=float3(.061,.03,.042);
                    else if(mainArt>.5 && _Masked>.5) pic.rgb+=tex2D(_Mask,t).rgb*_Liquid.rgb;
                    return lerp(bg,pic.rgb,pic.a);
                }
                return bg;
            }

            float3 decorate(float3 baseCol,float2 pos,float3 gold)
            {
                float2 v=pos-float2(480,0);
                float y=pos.y;
                float x=abs(v.x);
                float d=0;
                if (_Layout==1)
                {
                    float row=clamp(round((864-y)/126),0,5);
                    float dy=y-864+126*row;
                    float box=max(max(x-371,abs(dy)-53),x+abs(dy)-406);
                    if(box<0)baseCol=lerp(baseCol,_Button.rgb,_Focus==row+1?.36:.085);
                    d=stroke(box,1.7)+stroke(box+7,.65)+stroke(gem(float2(v.x+345,dy)),8);
                    d+=stroke(dy,1)*step(202,v.x)*step(v.x,248);
                }
                if(_Layout==2 || _Layout==3)
                {
                    float dy=y-939+175*clamp(round((939-y)/175),0,4);
                    d=rule(float2(v.x,abs(dy)-87),0)*.6;
                    d+=stroke(length(float2(pos.x-341,dy))-37,2);
                }
                if(_Layout==4)
                {
                    float dy=y-897+302*clamp(round((897-y)/302),0,2);
                    d=rule(float2(v.x,abs(dy)-151),0)*.72;
                    float2 g=float2(pos.x-424,dy-24);
                    float drop=length(float2(g.x,g.y+max(0,g.y*.26)))+max(0,g.y)*.26;
                    if(drop<15)baseCol=float3(.04,.18,.25);
                    if(g.y>0 && abs(g.x)+.58*g.y<14)baseCol=float3(.04,.18,.25);
                    g.y+=65;
                    if(length(g+float2(0,11))<9 || (abs(g.x)<4 && abs(g.y)<17))baseCol=float3(.44,.067,.035);
                    d+=stroke(max(abs(g.x)-7,abs(g.y-3)-17),1.5);
                    g.y+=65;
                    d+=stroke(length(g)-17,2.6)+stroke(max(abs(g.x),abs(g.y-6)-6),1.6)
                        +stroke(max(abs(g.y),abs(g.x-5)-5),1.6);
                }
                if (_Layout==5 || _Layout==6)
                {
                    float2 h=float2(v.x,y-(_Layout==5?870:826));
                    float radius=_Layout==5?126:167;
                    float r=length(h);
                    float angle=atan2(h.y,h.x+.0001);
                    d=.67*stroke(r-radius,1)+.5*stroke(r-radius+9,1);
                    d+=stroke(r-radius+4,5)*step(.96,cos(angle*24));
                    d+=stroke(star4(float2(x-radius-58,h.y)),4.5)+stroke(gem(float2(x-radius-100,h.y)),6);
                    d+=stroke(h.y,.95)*step(radius+110,x)*step(x,332);
                    // Diametric runes flank the seal, above and below the gilt stars.
                    float2 rune=float2(x-radius-56,abs(h.y)-57);
                    d+=stroke(gem(rune)-13,1.6)+stroke(rune.x,1.5)*step(abs(rune.y),20);
                    if (_Silk>.5 && _Layout==5)
                    {
                        float ring=length(pos-float2(747,592));
                        baseCol=lerp(baseCol,float3(.089,.041,.065),1-smoothstep(66,68,ring));
                        d+=stroke(ring-71,2);
                    }
                    if (_Layout==5) d+=rule(float2(v.x,y-701),139)+rule(float2(v.x,y-376),109);
                    else
                    {
                        float2 p=float2(v.x,y-477);
                        float tag=max(max(abs(p.y)-70,x-304),abs(p.y)+x-344);
                        if(tag<0)baseCol=lerp(_Button.rgb,float3(.025,.23,.167),_Focus==7?1:0);
                        if(abs(tag+8)<3 || abs(tag)<2)baseCol=_Gold.rgb;
                        p.x+=230;
                        float shackle=length(float2(p.x,max(0,p.y-13)));
                        if((abs(shackle-17)<4 && p.y>1) || max(abs(p.x)-26,abs(p.y+10)-20)<0)
                            baseCol=_Gold.rgb;
                        if(length(p+float2(0,6))<6 || max(abs(p.x)-2,abs(p.y+14)-8)<0)baseCol=_Button.rgb;
                        d+=rule(float2(v.x,y-595),0);
                    }
                }
                return lerp(baseCol,gold,saturate(d));
            }

            // A finite burst of paper-space sparks. No emitter or extra camera stays active.
            float3 sparks(float3 col,float2 pos)
            {
                float t=1-(_Burst-_Time.y)/max(.1,_Duration);
                if(t>=0 && t<1)
                {
                    for(int n=0;n<20;n++)
                    {
                        float a=n*2.4;
                        float2 delta=float2(cos(a),sin(a))*(70+330*frac(n*.417))*sqrt(t);
                        float2 p=pos-float2(480,477)-delta-float2(0,145*t);
                        col+=_Gold.rgb*float3(1,.72,.21)*(1-t)*(2*stroke(star4(p),2.7)+.55*saturate(1-length(p)/31));
                    }
                }
                return col;
            }

            fixed4 frag(Output i) : SV_Target
            {
                float2 uv = i.page.xy;
                float3 ink = float3(.067,.034,.026);
                float3 paper = float3(.57,.494,.31);
                float opacity=0;
                if (i.page.z > .5)
                {
                    // Average subpixel coverage to keep the finer strokes legible in VR.
                    float2 a = ddx(i.atlas) * .25;
                    float2 b = ddy(i.atlas) * .25;
                    float coverage = .25 * (tex2D(_FontTex,i.atlas+a+b).a + tex2D(_FontTex,i.atlas+a-b).a
                                          + tex2D(_FontTex,i.atlas-a+b).a + tex2D(_FontTex,i.atlas-a-b).a);
                    clip(coverage - .015);
                    opacity=saturate(coverage * 1.35);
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

                float2 pos=uv*float2(960,1331);
                if(_Focus==8 && pos.y>1150)color=lerp(color,_Gold.rgb, .38*saturate(1-length(pos-float2(480,1204))/150));
                color=decorate(color,pos,gold);
                color=art(color,_Art0,_Box0,uv,1);
                color=art(color,_Art1,_Box1,uv,0);
                color=art(color,_Art2,_Box2,uv,0);
                color=art(color,_Art3,_Box3,uv,0);
                color=art(color,_Art4,_Box4,uv,0);
                if(_Layout==6 && abs(pos.y-477)<62)ink=_Gold.rgb;
                color=lerp(color,ink,opacity);
                color=sparks(color,pos);

                // Gilt corner tab, pointing away from the binding.
                if (_CanTurn > .5)
                {
                    float2 a = float2(p.x * (1-2*_Back) - 51, p.y + 83) * 1.38;
                    float tag = max(abs(a.x) - 9, a.y + .47*abs(a.x) - 12);
                    if (tag < 0)
                    {
                        color = lerp(float3(.067,.026,.056),float3(.064,.21,.18),_Focus==0?1:0);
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
