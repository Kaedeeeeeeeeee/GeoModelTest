// FieldVertexColorLit — untextured, vertex-coloured, softly lit shader for the field scenery
// (trees, bushes, grass tufts, rocks, footpath, camp props). Built-in render pipeline.
// Everything is merged into a few meshes per chunk, so one material serves all of it.
Shader "GeoModel/FieldVertexColorLit"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _OffsetFactor ("Depth Offset Factor", Float) = 0
        _OffsetUnits ("Depth Offset Units", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull [_Cull]
            Offset [_OffsetFactor], [_OffsetUnits]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _Tint;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(0)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = UnityObjectToWorldNormal(v.normal);
                // Lighting per vertex: the meshes are low-poly and flat-coloured, so this is enough
                // and keeps the fragment shader to a single multiply.
                half ndl = dot(n, _WorldSpaceLightPos0.xyz) * 0.5 + 0.5;
                // Toned down so bright vertex colours (tent, table) do not burn out in direct sun.
                half3 light = _LightColor0.rgb * ndl * ndl * 0.75 + ShadeSH9(half4(n, 1)) * 0.85;
                o.color = fixed4(v.color.rgb * _Tint.rgb * light, 1);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 col = i.color;
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
