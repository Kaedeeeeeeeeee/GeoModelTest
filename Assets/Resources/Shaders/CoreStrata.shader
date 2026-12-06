// CoreStrata — drill-core side of a stratum's own material. Built-in render pipeline.
// Keeps the layer's rock texture and tint (_MainTex, _Color) and adds what a real core shows
// inside one formation: bedding (lighter and darker beds, thin pale laminae) and a dark line
// where the core crosses into the next formation.
// The bedding is a function of depth below the surface, so it runs on from one 2 m core into
// the next. Depth and boundary data come from the mesh (CoreStrataAppearance.BuildSegmentMesh):
//   TEXCOORD1 = (depth below surface in m, m below the segment top, m above the segment bottom, turn 0..1)
//   TEXCOORD2 = (line at top 0/1, line at bottom 0/1, 1 = core data present)
// A mesh without these channels is drawn with the plain texture.
Shader "GeoModel/CoreStrata"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Rock texture", 2D) = "white" {}
        _Seed ("Seed", Float) = 0
        _CoarseBands ("Beds per metre", Float) = 8
        _FineBands ("Laminae per metre", Float) = 36
        _BandStrength ("Bed contrast", Range(0, 0.6)) = 0.22
        _Wobble ("Bed tilt (m)", Float) = 0.015
        _BedTint ("Tinted bed colour (a = amount)", Color) = (1, 0.93, 0.82, 0.5)
        _PaleTint ("Pale lamina colour (a = amount)", Color) = (0.86, 0.85, 0.8, 0.5)
        _LineWidth ("Boundary line width (m)", Float) = 0.012
        _LineDarkness ("Boundary line darkness", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        float _Seed;
        float _CoarseBands;
        float _FineBands;
        float _BandStrength;
        float _Wobble;
        fixed4 _BedTint;
        fixed4 _PaleTint;
        float _LineWidth;
        float _LineDarkness;

        struct Input
        {
            float2 uv_MainTex;
            float4 core;
            float3 coreFlags;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.core = v.texcoord1;
            o.coreFlags = v.texcoord2.xyz;
        }

        float hash1 (float n)
        {
            return frac(sin(n * 12.9898 + _Seed) * 43758.5453);
        }

        // Smooth 1D value noise: one random level per unit of x.
        float noise1 (float x)
        {
            float i = floor(x);
            float f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(hash1(i), hash1(i + 1.0), f);
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 rock = tex2D(_MainTex, IN.uv_MainTex) * _Color;

            // Beds dip slightly, so around the core each bed traces one sine wave.
            float depth = IN.core.x + _Wobble * sin(IN.core.w * 6.2831853 + _Seed);

            float beds = noise1(depth * _CoarseBands) * 0.65 + noise1(depth * _FineBands + 31.7) * 0.35;
            float bed = smoothstep(0.3, 0.7, beds);
            float3 col = rock.rgb * lerp(1.0 - _BandStrength, 1.0 + _BandStrength, bed);

            float tinted = smoothstep(0.55, 0.8, noise1(depth * _CoarseBands * 0.37 + 7.3));
            col = lerp(col, col * _BedTint.rgb * 1.15, tinted * _BedTint.a);

            float pale = smoothstep(0.86, 0.93, noise1(depth * _FineBands * 1.9 + 91.1));
            col = lerp(col, _PaleTint.rgb, pale * _PaleTint.a);

            float width = max(_LineWidth, 0.0001);
            float edge = max(IN.coreFlags.x * (1.0 - smoothstep(0.0, width, IN.core.y)),
                             IN.coreFlags.y * (1.0 - smoothstep(0.0, width, IN.core.z)));
            col = lerp(col, col * (1.0 - _LineDarkness), edge);

            o.Albedo = lerp(rock.rgb, col, saturate(IN.coreFlags.z));
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
