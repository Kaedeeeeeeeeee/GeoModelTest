// FieldGroundCover — a cheap grass coat drawn over the field strata (built-in render pipeline).
//
// It is added as an extra material slot on each stratum MeshRenderer, so the stratum's own material
// (materials[0], which sampling code copies into samples) is never touched. The pass re-draws the same
// mesh with ZTest LEqual and blends grass on gentle slopes; steep faces stay transparent so the strata
// (the outcrops students sample) show through. Slope thresholds match OutcropSurface / OutcropConfig.
//
// Cost: one extra draw per stratum, no textures, a few ALU ops per pixel.
Shader "GeoModel/FieldGroundCover"
{
    Properties
    {
        _GrassColor ("Grass Color", Color) = (0.40, 0.56, 0.25, 1)
        _GrassColorDry ("Dry Grass Color", Color) = (0.62, 0.60, 0.33, 1)
        _SoilColor ("Soil Color", Color) = (0.47, 0.38, 0.27, 1)
        _CoveredAngle ("Covered Angle (full grass below)", Range(0, 89)) = 22
        _OutcropAngle ("Outcrop Angle (bare rock above)", Range(1, 90)) = 32
        _NoiseScale ("Patch Noise Scale (1/m)", Float) = 0.11
        _Coverage ("Overall Coverage", Range(0, 1)) = 1
        // Bare outcrops around the sampling sites: (centre x, centre z, bare radius, fade-out radius).
        _Bare0 ("Bare Spot 0", Vector) = (0, 0, 0, 0)
        _Bare1 ("Bare Spot 1", Vector) = (0, 0, 0, 0)
        _Bare2 ("Bare Spot 2", Vector) = (0, 0, 0, 0)
        _Bare3 ("Bare Spot 3", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Geometry+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "False" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            // Units only: a slope factor pulls the buried contact faces between strata in front of
            // the surface at grazing angles, which drew thin grass lines across the view.
            Offset 0, -1
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _GrassColor;
            fixed4 _GrassColorDry;
            fixed4 _SoilColor;
            float _CoveredAngle;
            float _OutcropAngle;
            float _NoiseScale;
            float _Coverage;
            float4 _Bare0, _Bare1, _Bare2, _Bare3;

            float bareFactor(float2 xz, float4 spot)
            {
                // 0 inside the bare radius, 1 beyond the fade-out radius; spots with no radius are ignored.
                if (spot.w <= 0.0) return 1.0;
                return smoothstep(spot.z, spot.w, distance(xz, spot.xy));
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                half3 ambient : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert (appdata v)
            {
                v2f o;
                // The strata are drawn by another shader, and WebGL does not promise that two shaders put
                // the same vertex at exactly the same depth: with one offset unit most of the grass lost
                // the depth test at flat viewing angles. Moving it 0.02 % towards the eye keeps every point
                // at the same place on the screen, and unlike a slope factor the gap stays small for
                // surfaces seen edge-on (4 mm at 20 m). Do not raise it: at 0.1 % buried contact faces
                // showed as thin grass lines and the footpath, lifted only 5 cm, was covered in far views.
                float3 viewPos = UnityObjectToViewPos(v.vertex.xyz);
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos * 0.9998, 1.0));
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.ambient = ShadeSH9(half4(o.worldNormal, 1));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                // Slope in degrees from the vertical normal, the same measure as OutcropSurface.SlopeAngle.
                float slope = degrees(acos(saturate(n.y)));

                float2 p = i.worldPos.xz * _NoiseScale;
                float broad = valueNoise(p);
                float fine = valueNoise(p * 6.3 + 17.0);

                // Ragged edge: the noise moves the grass line a few degrees either way.
                float jitter = (fine - 0.5) * 6.0;
                float cover = 1.0 - smoothstep(_CoveredAngle + jitter, _OutcropAngle + jitter, slope);
                cover *= _Coverage;
                // Sampling sites are outcrops (露頭): no grass there, whatever the slope.
                float2 xz = i.worldPos.xz + (fine - 0.5) * 0.8;
                cover *= bareFactor(xz, _Bare0) * bareFactor(xz, _Bare1) * bareFactor(xz, _Bare2) * bareFactor(xz, _Bare3);
                if (n.y <= 0.0) cover = 0.0;

                fixed3 albedo = lerp(_GrassColor.rgb, _GrassColorDry.rgb, smoothstep(0.35, 0.85, broad));
                albedo *= lerp(0.86, 1.08, fine);
                // Thin soil fringe where the grass gives way to rock.
                albedo = lerp(_SoilColor.rgb, albedo, smoothstep(0.0, 0.45, cover));

                // Soft (half-Lambert) light keeps the cartoon look of the field tools.
                half ndl = dot(n, _WorldSpaceLightPos0.xyz) * 0.5 + 0.5;
                fixed3 lit = albedo * (_LightColor0.rgb * ndl * ndl * 0.8 + i.ambient * 0.85);

                fixed4 col = fixed4(lit, saturate(cover * 1.15));
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
