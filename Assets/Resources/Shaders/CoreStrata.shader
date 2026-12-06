// CoreStrata — drill-core side of a stratum's own material. Built-in render pipeline.
// Keeps the layer's rock texture and tint (_MainTex, _Color) and adds what a real core shows
// inside one formation: bedding (lighter and darker beds, thin pale laminae) and a dark line
// where the core crosses into the next formation.
// The bedding is a function of depth below the surface, so it runs on from one 2 m core into
// the next. Depth and boundary data come from the mesh (CoreStrataAppearance.BuildSegmentMesh):
//   TEXCOORD1 = (depth below surface in m, m below the segment top, m above the segment bottom, turn 0..1)
//   TEXCOORD2 = (line at top 0/1, line at bottom 0/1, 1 = core data present)
// A mesh without these channels is drawn with the plain texture.
// Target 3.0 allows 10 interpolators and the surface shader's ForwardBase pass already uses most of them,
// so the rock UV and the three flags share one interpolator; flags are constant over a segment, so the
// packing (top + 2 * bottom + 4 * present) survives interpolation. Cores are spawned at runtime and never
// lightmapped, hence nolightmap.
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
        _LineWidth ("Boundary line width (m)", Float) = 0.02
        _LineDarkness ("Boundary line darkness", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert addshadow nolightmap
        #pragma target 3.0

        sampler2D _MainTex;
        float4 _MainTex_ST;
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
            float4 rockUvFlags; // xy = rock UV, z = packed flags (a name starting with "uv" would be taken for a texture UV)
            float4 core;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.core = v.texcoord1;
            float3 flags = saturate(round(v.texcoord2.xyz));
            o.rockUvFlags = float4(TRANSFORM_TEX(v.texcoord.xy, _MainTex), dot(flags, float3(1.0, 2.0, 4.0)), 0.0);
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
            fixed4 rock = tex2D(_MainTex, IN.rockUvFlags.xy) * _Color;
            float packed = round(IN.rockUvFlags.z);
            float present = step(3.5, packed);
            packed -= 4.0 * present;
            float lineBottom = step(1.5, packed);
            float lineTop = packed - 2.0 * lineBottom;

            // Beds dip slightly, so around the core each bed traces one sine wave.
            float depth = IN.core.x + _Wobble * sin(IN.core.w * 6.2831853 + _Seed);

            float beds = noise1(depth * _CoarseBands) * 0.65 + noise1(depth * _FineBands + 31.7) * 0.35;
            float bed = smoothstep(0.3, 0.7, beds);
            float3 col = rock.rgb * lerp(1.0 - _BandStrength, 1.0 + _BandStrength, bed);

            float tinted = smoothstep(0.55, 0.8, noise1(depth * _CoarseBands * 0.37 + 7.3));
            col = lerp(col, col * _BedTint.rgb * 1.15, tinted * _BedTint.a);

            // Pale laminae: soft-edged and only part-way to the pale colour, so they read as ash or sand
            // in the rock rather than as painted rings.
            float pale = smoothstep(0.84, 0.97, noise1(depth * _FineBands * 1.9 + 91.1));
            float3 paleCol = lerp(col * 1.3, _PaleTint.rgb, 0.5);
            col = lerp(col, paleCol, pale * _PaleTint.a);

            float width = max(_LineWidth, 0.0001);
            float edge = max(lineTop * (1.0 - smoothstep(width * 0.5, width, IN.core.y)),
                             lineBottom * (1.0 - smoothstep(width * 0.5, width, IN.core.z)));
            col = lerp(col, col * (1.0 - _LineDarkness), edge);

            o.Albedo = lerp(rock.rgb, col, present);
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
