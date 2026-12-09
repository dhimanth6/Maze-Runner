Shader "MazeScape/Solid Surface"
{
    Properties
    {
        _Color ("Tint", Color) = (0.1, 0.55, 0.7, 1)
        _WallBands ("Wall bands", Range(0, 1)) = 0
    }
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
                half height : TEXCOORD1;
            };

            half4 _Color;
            half _WallBands;

            Varying Vert(Vertex vertex)
            {
                Varying output;
                output.position = UnityObjectToClipPos(vertex.position);
                output.worldNormal = UnityObjectToWorldNormal(vertex.normal);
                output.height = vertex.position.y + 0.5h;
                return output;
            }

            half4 Frag(Varying input) : SV_Target
            {
                half shade = 0.64h + 0.36h * saturate(dot(normalize(input.worldNormal), half3(0.25h, 0.90h, 0.35h)));
                half3 face = _Color.rgb * shade;
                half baseBand = (1.0h - smoothstep(0.065h, 0.085h, input.height)) * _WallBands;
                half capBand = smoothstep(0.915h, 0.935h, input.height) * _WallBands;
                face = lerp(face, half3(0.04h, 0.10h, 0.16h), baseBand);
                face = lerp(face, half3(0.58h, 0.96h, 1.0h) * shade, capBand);
                return half4(face, 1.0h);
            }
            ENDHLSL
        }
    }
}
