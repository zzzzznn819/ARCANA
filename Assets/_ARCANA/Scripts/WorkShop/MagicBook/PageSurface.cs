using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Arcana.Books
{
    // Measurements in binder_notebook_4k's local axes. The central gap exposes the rings.
    internal sealed partial class PageSurface
    {
        internal const float Width = .132f;
        internal const float Height = .183f;
        internal const float Center = .071f;
        private const int Columns = 48, Rows = 12;
        private const float PrintWidth = 960f, PrintHeight = 1331f;

        private readonly Mesh mesh;
        private readonly Material material;
        private readonly Font font;
        private readonly MeshRenderer renderer;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> indices = new List<int>();
        private readonly TextGenerator generator = new TextGenerator();
        private readonly int paperVertices, paperIndices;
        private MagicBookPages.Page page;
        private string unlockFeedback;

        internal void ShowUnlockError(string message)
        {
            unlockFeedback = message;
            RefreshText();
        }
        private int number;
        private Rect textArea;
        private MagicBookPages book;
        internal static float StirSeconds = 3;
        internal void Focus(int action) => material.SetFloat("_Focus", action);
        internal void Spark() => material.SetFloat("_Burst", Time.timeSinceLevelLoad + book.sparkleSeconds);

        internal PageSurface(Transform binder, string name, Shader shader, Font font, bool back)
        {
            this.font = font;
            var obj = new GameObject(name);
            obj.transform.SetParent(binder, false);
            mesh = new Mesh { name = name };
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = obj.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            material = new Material(shader) { name = name };
            renderer.sharedMaterial = material;
            material.SetFloat("_Back", back ? 1 : 0);
            material.SetVector("_Size", new Vector4(Width, Height, Center - Width * .5f, 0));
            Bend(back ? 1 : 0);

            // Unit coordinates; the vertex shader bends paper and ink together.
            for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Columns; x++)
            {
                int i = vertices.Count;
                vertices.Add(new Vector3((float)x / Columns, (float)y / Rows, 0));
                uv.Add(Vector2.zero);
                if (x < Columns && y < Rows) Quad(i, i + Columns + 1, i + Columns + 2, i + 1);
            }
            paperVertices = vertices.Count;
            paperIndices = indices.Count;
            Hide();
        }

        private void Quad(int a, int b, int c, int d)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }

        internal void Highlight(bool value) => material.SetFloat("_Hover", value ? 1 : 0);
        internal void Bend(float value) => material.SetFloat("_Turn", value);
        internal void Hide() => renderer.enabled = false;

        internal void Print(MagicBookPages collection, int index, bool canTurn)
        {
            book = collection;
            unlockFeedback = null;
            material.SetFloat("_Burst", -1);
            material.SetFloat("_Duration", book.sparkleSeconds);
            material.SetColor("_Button", book.buttonColor);
            material.SetColor("_Gold", book.gold);
            Focus(-1);
            number = index <= collection.pages.Count ? index : 0;
            page = number > 0 ? collection.pages[number - 1] : null;
            renderer.enabled = true;
            material.SetFloat("_CanTurn", canTurn ? 1 : 0);
            material.SetFloat("_Numbered", number > 0 ? 1 : 0);
            for (int i = 0; i < 5; i++) material.SetVector("_Box" + i, Vector4.zero);
            material.SetFloat("_Layout", (int)(page?.layout ?? MagicBookPages.Layout.Notes));
            material.SetFloat("_Masked",0);
            if (page != null && page.layout != MagicBookPages.Layout.Notes)
            {
                RefreshText();
                return;
            }
            Texture2D art = page?.image;
            float top = string.IsNullOrWhiteSpace(page?.title) ? 1165 : 1030;
            if (art != null)
            {
                bool hasText = !string.IsNullOrWhiteSpace(page.body);
                float available = hasText ? 470 : top - 158;
                float fit = Mathf.Min(754f / art.width, available / art.height);
                float width = art.width * fit, height = art.height * fit;
                float bottom = hasText ? top - height : (top + 158 - height) * .5f;
                Picture(0, art, 480, bottom+height/2, width,height);
                top = bottom - 32;
            }
            textArea = new Rect(105, 158, 750, top - 158);
            RefreshText();
        }

        internal void RefreshText()
        {
            if (!renderer.enabled) return;
            vertices.RemoveRange(paperVertices, vertices.Count - paperVertices);
            indices.RemoveRange(paperIndices, indices.Count - paperIndices);
            uv.RemoveRange(paperVertices, uv.Count - paperVertices);
            if (number > 0)
            {
                LayoutPage();
                AddText(number.ToString(), new Rect(380, 49, 200, 75), 46, TextAnchor.MiddleCenter);
            }
            material.SetTexture("_FontTex", font.material.mainTexture);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0, false);
            mesh.bounds = new Bounds(Vector3.up * .08f, new Vector3(.30f, .20f, .21f));
        }

        private void AddText(string text, Rect area, int size, TextAnchor anchor)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var settings = new TextGenerationSettings
            {
                font = font, color = Color.white, scaleFactor = 1, lineSpacing = 1.1f,
                generationExtents = area.size, textAnchor = anchor, pivot = Vector2.zero,
                horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow
            };
            // Fit long entries within their own panel without clipping the last line.
            settings.fontSize = size;
            while (settings.fontSize > 12 && generator.GetPreferredHeight(text, settings) > area.height)
                settings.fontSize -= 2;
            settings.verticalOverflow = VerticalWrapMode.Truncate;
            generator.Invalidate();
            if (!generator.Populate(text, settings)) return;
            var glyphs = generator.verts;
            for (int i = 0; i + 3 < glyphs.Count && vertices.Count < 65000; i += 4)
            {
                int first = vertices.Count;
                for (int j = 0; j < 4; j++)
                {
                    var v = glyphs[i + j];
                    vertices.Add(new Vector3((area.x + v.position.x) / PrintWidth,
                        (area.y + v.position.y) / PrintHeight, 1));
                    uv.Add(v.uv0);
                }
                Quad(first, first + 1, first + 2, first + 3);
            }
        }

        internal void Dispose()
        {
            Object.Destroy(renderer.gameObject);
            Object.Destroy(material);
            Object.Destroy(mesh);
        }
    }
}
