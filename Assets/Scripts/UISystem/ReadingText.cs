using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>Draws readings with the same font atlas and mesh as the base Japanese label.</summary>
    public sealed class ReadingText : Text
    {
        private static readonly Regex Ruby = new Regex(@"([一-鿿々]+)（([ぁ-ゖァ-ヺー]+)）");
        public static string WithoutReadings(string value) =>
            value != null && value.Contains("（") ? Ruby.Replace(value, "$1") : value;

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
                if (string.IsNullOrEmpty(value) || !value.Contains("（") ||
                    LocalizationManager.Instance.CurrentLanguage != LanguageSettings.Language.Japanese)
                {
                    base.text = value;
                    return;
                }

                // A color-only layout pass identifies the exact emitted quads, including wrapped
                // lines, full-width spaces and rich text. It never goes to the canvas.
                _marked = Ruby.Replace(value, match =>
                {
                    _readings.Add(match.Groups[2].Value);
                    return $"<color=#ff00{_readings.Count:x2}>{match.Groups[1].Value}</color>";
                });
                base.text = Ruby.Replace(value, "$1");
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            _drawing = true;
            try { base.OnPopulateMesh(mesh); }
            finally { _drawing = false; }
            if (_readings.Count == 0 || font == null || mesh.currentVertCount == 0) return;

            _layout ??= new TextGenerator();
            _kana ??= new TextGenerator();
            var settings = GetGenerationSettings(rectTransform.rect.size);
            settings.color = Color.white;
            settings.richText = true;
            _layout.Populate(_marked, settings);
            var marked = _layout.verts;
            int count = Mathf.Min(mesh.currentVertCount, marked.Count);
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
        }

        private void AddReading(VertexHelper mesh, string reading, TextGenerationSettings settings, Bounds word, Color32 tint)
        {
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
            base.OnDestroy();
        }
    }
}
