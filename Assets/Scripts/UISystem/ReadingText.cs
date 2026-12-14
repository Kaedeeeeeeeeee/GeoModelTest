using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// Draws readings with the same font atlas and mesh as the base Japanese label. On keyboard devices it
    /// also draws key names written as ［E］ or [Tab] as keycaps, in the same mesh (no extra objects).
    /// </summary>
    public sealed class ReadingText : Text
    {
        private static readonly Regex Ruby = new Regex(@"([一-鿿々]+)（([ぁ-ゖァ-ヺー]+)）");
        // A key name in half- or full-width brackets: ［E］ [ESC] ［Tab］ ［1］ ［←］.
        private static readonly Regex Key = new Regex(@"[［\[](Tab|TAB|Esc|ESC|Space|Enter|Shift|[A-Z0-9]|[←→↑↓])[］\]]");
        public static readonly Color KeyFace = new Color(0.93f, 0.95f, 0.92f);
        public static readonly Color KeyEdge = new Color(0.52f, 0.62f, 0.63f);
        public static readonly Color KeyInk = new Color(0.07f, 0.14f, 0.18f);
        public static string WithoutReadings(string value) =>
            value != null && value.Contains("（") ? Ruby.Replace(value, "$1") : value;

        /// <summary>The text with key markers drawn as plain key names, for places that cannot draw keycaps.</summary>
        public static string WithoutKeyMarkers(string value) =>
            value != null && Key.IsMatch(value) ? Key.Replace(value, "$1") : value;

        /// <summary>Set false before assigning text to keep ［E］ markers as typed (touch layouts do this automatically).</summary>
        public bool DrawKeycaps { get; set; } = true;
        private int _keys;
        private TextGenerator _solid;

        private readonly List<string> _readings = new List<string>();
        private string _source;
        private string _marked;
        private TextGenerator _layout;
        private TextGenerator _kana;
        private readonly UIVertex[] _quad = new UIVertex[4];
        private bool _drawing;

        public override string text
        {
            get => _drawing ? base.text : _source ?? base.text;
            set
            {
                if (_source == value) return;
                _source = value;
                _readings.Clear();
                _marked = null;
                _keys = 0;
                string shown = value, marked = value;
                if (!string.IsNullOrEmpty(value) && DrawKeycaps && supportRichText && Key.IsMatch(value) &&
                    !FirstControlGuide.UsesTouch())
                {
                    // Two spaces each side give the cap room on both sides; the marker colour finds its glyphs later.
                    shown = Key.Replace(value, m => $"  <b>{m.Groups[1].Value}</b>  ");
                    marked = Key.Replace(value, m => $"  <b><color=#fe{++_keys:x2}00>{m.Groups[1].Value}</color></b>  ");
                }
                bool readings = !string.IsNullOrEmpty(value) && value.Contains("（") &&
                    LocalizationManager.Instance.CurrentLanguage == LanguageSettings.Language.Japanese;
                if (!readings && _keys == 0)
                {
                    base.text = value;
                    return;
                }

                // A color-only layout pass identifies the exact emitted quads, including wrapped
                // lines, full-width spaces and rich text. It never goes to the canvas.
                _marked = !readings ? marked : Ruby.Replace(marked, match =>
                {
                    _readings.Add(match.Groups[2].Value);
                    return $"<color=#ff00{_readings.Count:x2}>{match.Groups[1].Value}</color>";
                });
                base.text = readings ? Ruby.Replace(shown, "$1") : shown;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            _drawing = true;
            try { base.OnPopulateMesh(mesh); }
            finally { _drawing = false; }
            if ((_readings.Count == 0 && _keys == 0) || font == null || mesh.currentVertCount == 0) return;

            _layout ??= new TextGenerator();
            _kana ??= new TextGenerator();
            var settings = GetGenerationSettings(rectTransform.rect.size);
            settings.color = Color.white;
            settings.richText = true;
            // Dynamic font atlases get rebuilt; a cached generator would keep stale glyph UVs (garbled readings).
            _layout.Invalidate();
            _kana.Invalidate();
            _layout.Populate(_marked, settings);
            var marked = _layout.verts;
            int count = Mathf.Min(mesh.currentVertCount, marked.Count);
            List<UIVertex> caps = _keys > 0 ? Keycaps(mesh, marked, count, settings) : null;
            settings.fontSize = Mathf.Max(1, Mathf.RoundToInt((resizeTextForBestFit
                ? cachedTextGenerator.fontSizeUsedForBestFit : fontSize) * 0.55f));
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;

            for (int i = 0; i + 3 < count; i += 4)
            {
                Color32 marker = marked[i].color;
                if (marker.r != 255 || marker.g != 0 || marker.b == 0 || marker.b > _readings.Count) continue;
                int end = i + 4;
                while (end + 3 < count && marked[end].color.Equals(marker)) end += 4;
                var bounds = new Bounds();
                UIVertex glyph = default;
                mesh.PopulateUIVertex(ref glyph, i);
                bounds.center = glyph.position;
                for (int n = i + 1; n < end; n++)
                {
                    mesh.PopulateUIVertex(ref glyph, n);
                    bounds.Encapsulate(glyph.position);
                }
                AddReading(mesh, _readings[marker.b - 1], settings, bounds, glyph.color);
                i = end - 4;
            }
            if (caps == null || caps.Count == 0) return;
            // Caps go under the glyphs: rebuild the mesh with them first.
            var stream = new List<UIVertex>(mesh.currentIndexCount + caps.Count);
            mesh.GetUIVertexStream(stream);
            caps.AddRange(stream);
            mesh.Clear();
            mesh.AddUIVertexTriangleStream(caps);
        }

        /// <summary>Recolours each key's glyphs and returns its cap as triangles, drawn from the solid middle of the ■ glyph.</summary>
        private List<UIVertex> Keycaps(VertexHelper mesh, IList<UIVertex> marked, int count, TextGenerationSettings settings)
        {
            _solid ??= new TextGenerator();
            _solid.Invalidate();
            var solidSettings = settings;
            solidSettings.richText = false;
            _solid.Populate("■", solidSettings);
            if (_solid.vertexCount < 4) return null;
            var solidVerts = _solid.verts;
            Vector2 uv = (solidVerts[0].uv0 + solidVerts[1].uv0 + solidVerts[2].uv0 + solidVerts[3].uv0) / 4f;

            var caps = new List<UIVertex>();
            UIVertex glyph = default;
            for (int i = 0; i + 3 < count; i += 4)
            {
                Color32 marker = marked[i].color;
                if (marker.r != 254 || marker.b != 0 || marker.g == 0 || marker.g > _keys) continue;
                int end = i + 4;
                while (end + 3 < count && marked[end].color.Equals(marker)) end += 4;
                mesh.PopulateUIVertex(ref glyph, i);
                Color32 tint = glyph.color;
                var first = new Bounds(glyph.position, Vector3.zero);
                for (int n = i + 1; n < i + 4; n++) { mesh.PopulateUIVertex(ref glyph, n); first.Encapsulate(glyph.position); }
                var all = first;
                for (int n = i; n < end; n++)
                {
                    mesh.PopulateUIVertex(ref glyph, n);
                    all.Encapsulate(glyph.position);
                    var ink = (Color)KeyInk;
                    ink.a = tint.a / 255f;
                    glyph.color = ink;
                    mesh.SetUIVertex(glyph, n);
                }
                // Height follows the font size so every cap on a line matches, whatever its letters.
                float size = (resizeTextForBestFit ? cachedTextGenerator.fontSizeUsedForBestFit : fontSize) / pixelsPerUnit;
                bool upright = char.IsUpper(KeyName(marker.g)[0]) || char.IsDigit(KeyName(marker.g)[0]);
                float middle = upright ? first.center.y : all.center.y;
                float half = size * 0.56f, padX = size * 0.28f, round = Mathf.Max(1f / pixelsPerUnit, size * 0.12f);
                float left = all.min.x - padX, right = all.max.x + padX;
                if (right - left < size * 1.12f) { float grow = (size * 1.12f - (right - left)) / 2f; left -= grow; right += grow; }
                float bottom = middle - half, top = middle + half, depth = size * 0.09f;
                byte alpha = tint.a;
                AddRounded(caps, left, bottom - depth, right, top - depth, round, WithAlpha(KeyEdge, alpha), uv);
                AddRounded(caps, left, bottom, right, top, round, WithAlpha(KeyFace, alpha), uv);
                i = end - 4;
            }
            return caps;
        }

        private string KeyName(int index)
        {
            int n = 0;
            foreach (Match match in Key.Matches(_source))
                if (++n == index) return match.Groups[1].Value;
            return "?";
        }

        private static Color32 WithAlpha(Color color, byte alpha)
        {
            Color32 c = color;
            c.a = (byte)(c.a * alpha / 255);
            return c;
        }

        // A plus-shaped pair of rectangles: square-looking cap with clipped corners.
        private static void AddRounded(List<UIVertex> stream, float x0, float y0, float x1, float y1, float r, Color32 color, Vector2 uv)
        {
            AddRect(stream, x0, y0 + r, x1, y1 - r, color, uv);
            AddRect(stream, x0 + r, y0, x1 - r, y0 + r, color, uv);
            AddRect(stream, x0 + r, y1 - r, x1 - r, y1, color, uv);
        }

        private static void AddRect(List<UIVertex> stream, float x0, float y0, float x1, float y1, Color32 color, Vector2 uv)
        {
            UIVertex V(float x, float y) { var v = UIVertex.simpleVert; v.position = new Vector3(x, y); v.color = color; v.uv0 = uv; return v; }
            var a = V(x0, y0); var b = V(x0, y1); var c = V(x1, y1); var d = V(x1, y0);
            stream.Add(a); stream.Add(b); stream.Add(c);
            stream.Add(c); stream.Add(d); stream.Add(a);
        }

        private void AddReading(VertexHelper mesh, string reading, TextGenerationSettings settings, Bounds word, Color32 tint)
        {
            _kana.Invalidate();
            _kana.Populate(reading, settings);
            var vertices = _kana.verts;
            if (vertices.Count < 4 || word.size.x <= 0) return;
            var bounds = new Bounds(vertices[0].position, Vector3.zero);
            for (int i = 1; i < vertices.Count; i++) bounds.Encapsulate(vertices[i].position);
            float unit = 1f / pixelsPerUnit;
            float scale = Mathf.Min(unit, word.size.x / Mathf.Max(1f, bounds.size.x));
            for (int i = 0; i < vertices.Count; i++)
            {
                var vertex = vertices[i];
                vertex.position = new Vector3(word.center.x + (vertex.position.x - bounds.center.x) * scale,
                    word.max.y + unit + (vertex.position.y - bounds.min.y) * unit);
                vertex.color = tint;
                _quad[i % 4] = vertex;
                if (i % 4 == 3) mesh.AddUIVertexQuad(_quad);
            }
        }

        protected override void OnDestroy()
        {
            (_layout as System.IDisposable)?.Dispose();
            (_kana as System.IDisposable)?.Dispose();
            (_solid as System.IDisposable)?.Dispose();
            base.OnDestroy();
        }
    }
}
