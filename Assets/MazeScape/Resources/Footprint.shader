Shader "MazeScape/Footprint" {
    SubShader {
        Tags { "Queue"="Geometry+1" }
        Pass {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 position : POSITION; fixed4 color : COLOR; };
            struct Varying { float4 position : SV_POSITION; fixed4 color : COLOR; };
            Varying vert(Vertex v) {
                Varying o;
                o.position = UnityObjectToClipPos(v.position);
                o.color = v.color;
                return o;
            }
            fixed4 frag(Varying i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
