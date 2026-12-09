Shader "MazeScape/Solid Surface"
{
    Properties { _Color ("Tint", Color) = (0.1, 0.55, 0.7, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
            };

            struct Varying
            {
                float4 position : SV_POSITION;
                half3 worldNormal : TEXCOORD0;
            };

            half4 _Color;

            Varying Vert(Vertex vertex)
            {
                Varying output;
                output.position = UnityObjectToClipPos(vertex.position);
                output.worldNormal = UnityObjectToWorldNormal(vertex.normal);
                return output;
            }

            half4 Frag(Varying input) : SV_Target
            {
                half shade = 0.64h + 0.36h * saturate(dot(normalize(input.worldNormal), half3(0.25h, 0.90h, 0.35h)));
                return half4(_Color.rgb * shade, 1.0h);
            }
            ENDHLSL
        }
    }
}
