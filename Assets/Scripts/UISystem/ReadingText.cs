using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>Draws Japanese readings in the label's existing font atlas and canvas mesh.</summary>
    public sealed class ReadingText : Text
    {
        private static readonly Regex Tokens = new Regex(@"<[^>]+>|\s+|([一-鿿々]+)（([ぁ-ゖァ-ヺー]+)）");
        private struct Reading
        {
            public int start, length;
            public string kana;
        }

        private string _source;
        private List<Reading> _readings;
        private TextGenerator _generator;
        private UIVertex[] _quad;
        private bool _drawing;

        public override string text
        {
            get => _drawing ? base.text : _source ?? base.text;
            set
            {
                if (_source == value) return;
                _source = value;
                _readings?.Clear();
                if (string.IsNullOrEmpty(value) || !value.Contains("（") ||
                    LocalizationManager.Instance.CurrentLanguage != LanguageSettings.Language.Japanese)
                {
                    base.text = value;
                    return;
                }

                int removed = 0;
                base.text = Tokens.Replace(value, match =>
                {
                    if (!match.Groups[1].Success)
                    {
                        // Legacy Text emits no quads for whitespace or formatting tags.
                        removed += match.Length;
                        return match.Value;
                    }
                    string word = match.Groups[1].Value;
                    (_readings ??= new List<Reading>()).Add(new Reading
                    {
                        start = match.Index - removed, length = word.Length, kana = match.Groups[2].Value
                    });
                    removed += match.Length - word.Length;
                    return word;
                });
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            _drawing = true;
            try { base.OnPopulateMesh(mesh); }
            finally { _drawing = false; }
            if (_readings == null || _readings.Count == 0 || font == null) return;
            _generator ??= new TextGenerator();
            _quad ??= new UIVertex[4];
            var settings = GetGenerationSettings(rectTransform.rect.size);
            settings.fontSize = Mathf.Max(1, Mathf.RoundToInt((resizeTextForBestFit
                ? cachedTextGenerator.fontSizeUsedForBestFit : fontSize) * 0.55f));
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            int baseVertices = mesh.currentVertCount;
            foreach (var reading in _readings)
            {
                int end = (reading.start + reading.length) * 4;
                if (end > baseVertices) continue;
                UIVertex first = default, last = default;
                mesh.PopulateUIVertex(ref first, reading.start * 4);
                mesh.PopulateUIVertex(ref last, end - 3);
                if (last.position.x <= first.position.x) continue;
                _generator.Populate(reading.kana, settings);
                var vertices = _generator.verts;
                if (vertices.Count < 4) continue;
                float left = vertices[0].position.x;
                float right = vertices[vertices.Count - 3].position.x;
                float bottom = vertices[2].position.y;
                float width = last.position.x - first.position.x;
                float scale = Mathf.Min(1f / pixelsPerUnit, width / Mathf.Max(1f, right - left));
                float x = first.position.x + (width - (right - left) * scale) / 2f;
                for (int i = 0; i < vertices.Count; i++)
                {
                    var vertex = vertices[i];
                    vertex.position = new Vector3(x + (vertex.position.x - left) * scale,
                        first.position.y + 1f + (vertex.position.y - bottom) / pixelsPerUnit);
                    _quad[i % 4] = vertex;
                    if (i % 4 == 3) mesh.AddUIVertexQuad(_quad);
                }
            }
        }

        protected override void OnDestroy()
        {
            (_generator as System.IDisposable)?.Dispose();
            base.OnDestroy();
        }
    }
}
