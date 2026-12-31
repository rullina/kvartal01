Shader "Hidden/Kvartal/SoilFilm"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4x4 _Local, _Other;
                float4 _Dose;
                float _Mode;
            CBUFFER_END
            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
            };
            Varyings Vert(Input v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }
            float Hash(float3 p)
            {
                p = frac(p*float3(.1031,.1199,.1378));
                p += dot(p,p.zxy+31.71);
                return frac((p.x+p.y)*p.z);
            }
            // Irregular clusters in a rigid local frame. No UV dependency on imported skins.
            float Specks(float3 p)
            {
                float3 cell = floor(p);
                float3 delta = frac(p)-.5;
                float seed = Hash(cell);
                delta += .32*(frac(seed*float3(19,53,29))-.5);
                return saturate((.07+.153*seed-dot(delta,delta))*8);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = mul(_Local,float4(i.world,1)).xyz;
                float strength = _Dose.x;
                if (_Mode>1.5)
                {
                    float3 other = mul(_Other,float4(i.world,1)).xyz;
                    if (dot(other,other)<dot(p,p)) { p=other; strength=_Dose.y; }
                    strength *= 1-smoothstep(.127,.222,length(p));
                }
                else if (_Mode>.5)
                {
                    // Vehicle local +Z faces forward. Dose order is FL, RL, FR, RR.
                    float2 side = lerp(_Dose.xy,_Dose.zw,smoothstep(-.55,.55,p.x));
                    strength = lerp(side.y,side.x,smoothstep(-.86,.86,p.z));
                    strength *= 1-smoothstep(.385,.77+.27*strength,p.y);
                    p.y *= 1.47;
                }
                else
                {
                    strength *= .12+.88*smoothstep(.15,.31,length(p));
                }
                clip(strength-.004);
                float large = Specks(p*14.0);
                float small = Specks(p*45.0);
                float grit = Hash(floor(p*167));
                half cover = saturate((strength*1.09+.49*large+.32*small+.11*grit-.74)*3);
                half opacity = saturate(strength*.38+cover*.71)*saturate(strength*8);
                half3 n = normalize(i.normal);
                Light sun = GetMainLight();
                half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                half shine = pow(saturate(dot(n,normalize(eye+sun.direction))),38.0);
                half diffuse = saturate(dot(n,sun.direction));
                half3 soil = lerp(half3(.047,.024,.011),half3(.134,.078,.037),
                    .39*grit+.33*large+.28*small);
                half3 rgb = soil*(max(SampleSH(n),.19)+.64*diffuse*sun.color)
                    + .16*sun.color*shine*diffuse;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    rgb = LinearToSRGB(rgb);
                #endif
                return half4(rgb,opacity);
            }
            ENDHLSL
        }
    }
}
