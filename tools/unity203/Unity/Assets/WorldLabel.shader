Shader "Kvartal/WorldLabel" {
    Properties {
        _MainTex ("Font atlas", 2D) = "white" {}
    }

    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Back
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct Varyings {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings vert(appdata_full vertex) {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex.vertex);
                output.uv = vertex.texcoord.xy;
                output.color = vertex.color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target {
                return fixed4(input.color.rgb, input.color.a * tex2D(_MainTex,input.uv).a);
            }
            ENDCG
        }
    }
}
