Shader "Kvartal/DemoCompare/ActorView/C2Surface"
{
    Properties { _BaseColor ("Shell", Color) = (.65,.76,.77,1) }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _BaseColor;
            struct Vertex { float4 pos : POSITION; float3 normal : NORMAL; };
            struct Interpolated { float4 clipPos : SV_POSITION; float3 normal : TEXCOORD0; };
            Interpolated vert(Vertex v)
            {
                Interpolated o;
                o.clipPos = UnityObjectToClipPos(v.pos);
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            fixed4 frag(Interpolated i) : SV_Target
            {
                half k = .60h + .40h * saturate(dot(normalize(i.normal), half3(-.48h,.8h,.36h)));
                return fixed4(_BaseColor.rgb * k, 1);
            }
            ENDCG
        }
    }
}
