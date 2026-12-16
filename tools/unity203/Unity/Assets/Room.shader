Shader "Kvartal/Room" {
    Properties {
        _MainTex ("Image", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Tile ("Second tile", Color) = (1,1,1,1)
        [HDR] _Glow ("Emission", Color) = (0,0,0,0)
        _Mode ("Surface", Float) = 0
        _Rough ("Roughness", Float) = 0.8
        _Metal ("Metallic", Float) = 0
        _Phase ("Phase", Float) = 0
        _Pleat ("Pleats, depth, sheer", Vector) = (0,0,0,0)
        _Cull ("Culling", Float) = 2
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf Standard vertex:vert fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        half4 _Color, _Tile, _Glow, _Pleat;
        float _Mode, _Rough, _Metal, _Phase;
        struct Input {
            float2 uv_MainTex;
            float3 worldPos;
            float4 color : COLOR;
        };
        float hash21(float2 p) {return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
        float grain(float2 p) {
            float2 i=floor(p), f=frac(p);
            f=f*f*(3-2*f);
            return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),
                lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);
        }
        void vert(inout appdata_full v) {
            if(_Mode==5) {
                float s=sin(v.texcoord.x*_Pleat.x+_Phase);
                v.vertex.z-=s*_Pleat.y*(.6+.4*v.texcoord.y);
                v.color.rgb=.75+.25*s;
            }
        }
        void surf(Input IN, inout SurfaceOutputStandard o) {
            float2 p=float2(IN.worldPos.x,-IN.worldPos.z);
            float y=IN.worldPos.y-4.35;
            float3 col=_Color.rgb*tex2D(_MainTex,IN.uv_MainTex).rgb;
            float rough=_Rough;
            if (_Mode==1) {
                float g=.6*grain(IN.uv_MainTex*float2(3,24))+.4*grain(p*11+y*7);
                col=IN.color.rgb*(.88+.24*g);
                rough=IN.color.a;
            } else if (_Mode==2) {
                float3 paint=float3(.33,.52,.50);
                col=y<1.45?paint:float3(.86,.85,.8);
                if(abs(y-1.45)<.018) col=paint*.55;
                if(y<.1) col=float3(.24,.17,.12);
                col*=.93+.1*grain(float2(p.x+p.y,y)*11);
                rough=y<1.45?.45:.95;
            } else if (_Mode==3) {
                float2 t=p/.4;
                col=lerp(_Color.rgb,_Tile.rgb,frac((floor(t.x)+floor(t.y))*.5)*2);
                if(min(frac(t.x),frac(t.y))<.03) col*=.7;
                rough=.45;
            } else if (_Mode==4) {
                col*=(.85+.2*grain(p*2))*(1-.15*grain(p*.7));
                if(frac(p.x/2)<.004) col*=.75;
                rough=.5;
            } else if (_Mode==5) {
                col*=IN.color.rgb;
                rough=.95;
            }
            o.Albedo=col;
            o.Metallic=_Metal;
            o.Smoothness=1-rough;
            o.Emission=_Glow.rgb;
            o.Alpha=1;
        }
        ENDCG
    }
}
