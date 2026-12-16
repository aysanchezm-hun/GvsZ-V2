using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using LabSW.Core;

namespace LabSW.View
{
    public class BoardView : MonoBehaviour
    {
        [SerializeField] private float tileSize = 1.0f;
        [SerializeField] private Sprite whiteTileSprite;
        [SerializeField] private Sprite darkTileSprite;
        [SerializeField] private Sprite highlightSprite;
        [SerializeField] private Sprite foxTriangleSprite;
        [SerializeField] private Sprite chickenCircleSprite;
        [SerializeField] private Sprite starSprite;

        [Header("Sprites Opcionales para Tema Tierra (si están vacíos se generan por código)")]
        [SerializeField] private Sprite customTierraFoxSprite;
        [SerializeField] private Sprite customTierraChickenSprite;

        private readonly SpriteRenderer[,] tileRenderers = new SpriteRenderer[BoardState.BoardSize, BoardState.BoardSize];
        private readonly SpriteRenderer[,] highlights = new SpriteRenderer[BoardState.BoardSize, BoardState.BoardSize];
        private readonly Dictionary<Vector2Int, SpriteRenderer> pieceRenderers = new Dictionary<Vector2Int, SpriteRenderer>();

        private GameObject starObject;
        private SpriteRenderer starGlowRenderer;
        private SpriteRenderer selectionGlowRenderer;
        private Sprite proceduralGlowSprite;

        private Sprite tierraFoxSprite, tierraChickenSprite;
        private Sprite spaceFoxSprite, spaceChickenSprite;
        private Sprite waterFoxSprite, waterChickenSprite;
        private Sprite fireFoxSprite, fireChickenSprite;

        private BoardTheme currentTheme;
        private Coroutine moveAnimationCoroutine;

        private void Awake()
        {
            EnsureGlowSprite();
            EnsureThemeSprites();
        }

        private void Update()
        {
            if (starObject != null && starObject.activeSelf && starGlowRenderer != null)
            {
                float pulse = 1.15f + 0.15f * Mathf.Sin(Time.time * 4f);
                starGlowRenderer.transform.localScale = new Vector3(pulse, pulse, 1f);
            }

            if (selectionGlowRenderer != null && selectionGlowRenderer.enabled)
            {
                float pulse = 1.10f + 0.10f * Mathf.Sin(Time.time * 6f);
                selectionGlowRenderer.transform.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        public Vector3 GridToWorld(int x, int y) => new Vector3((x - 3.5f) * tileSize, (3.5f - y) * tileSize, 0f);
        public Vector3 GridToWorld(Vector2Int pos) => GridToWorld(pos.x, pos.y);

        public bool WorldToGrid(Vector3 worldPos, out Vector2Int gridPos)
        {
            int x = Mathf.RoundToInt(worldPos.x / tileSize + 3.5f);
            int y = Mathf.RoundToInt(3.5f - worldPos.y / tileSize);
            gridPos = new Vector2Int(x, y);
            return BoardState.IsValidBounds(gridPos.x, gridPos.y);
        }

        public void SetSprites(Sprite whiteTile, Sprite darkTile, Sprite highlight, Sprite foxTriangle, Sprite chickenCircle, Sprite star)
        {
            whiteTileSprite = whiteTile;
            darkTileSprite = darkTile;
            highlightSprite = highlight;
            foxTriangleSprite = foxTriangle;
            chickenCircleSprite = chickenCircle;
            starSprite = star;
        }

        public void RenderBoard()
        {
            StopMoveAnimation();
            EnsureThemeSprites();

            for (int i = transform.childCount - 1; i >= 0; i--)
                DestroyObject(transform.GetChild(i).gameObject);

            pieceRenderers.Clear();
            starObject = null;
            starGlowRenderer = null;
            selectionGlowRenderer = null;

            GameObject tilesGroup = new GameObject("TilesGroup");
            tilesGroup.transform.SetParent(transform);

            GameObject highlightsGroup = new GameObject("HighlightsGroup");
            highlightsGroup.transform.SetParent(transform);

            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 8; y++)
                {
                    Vector3 pos = GridToWorld(x, y);

                    GameObject t = new GameObject($"Tile_{x}_{y}");
                    t.transform.SetParent(tilesGroup.transform);
                    t.transform.position = pos;
                    SpriteRenderer sr = t.AddComponent<SpriteRenderer>();
                    sr.sprite = BoardState.IsWhiteCell(x, y) ? whiteTileSprite : darkTileSprite;
                    sr.sortingOrder = 0;
                    tileRenderers[x, y] = sr;

                    GameObject hl = new GameObject($"Highlight_{x}_{y}");
                    hl.transform.SetParent(highlightsGroup.transform);
                    hl.transform.position = pos;
                    SpriteRenderer hsr = hl.AddComponent<SpriteRenderer>();
                    hsr.sprite = highlightSprite;
                    hsr.sortingOrder = 1;
                    hsr.enabled = false;
                    highlights[x, y] = hsr;
                }
            }

            EnsureSelectionGlow();
        }

        public void RenderPieces(BoardState state)
        {
            StopMoveAnimation();
            EnsureThemeSprites();

            foreach (var kvp in pieceRenderers)
                if (kvp.Value != null) DestroyObject(kvp.Value.gameObject);
            pieceRenderers.Clear();

            GameObject piecesGroup = transform.Find("PiecesGroup")?.gameObject;
            if (piecesGroup == null)
            {
                piecesGroup = new GameObject("PiecesGroup");
                piecesGroup.transform.SetParent(transform);
            }

            Sprite foxSprite = GetFoxSprite(currentTheme.Style);
            Sprite chickenSprite = GetChickenSprite(currentTheme.Style);

            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 8; y++)
                {
                    CellState cs = state.GetCell(x, y);
                    if (cs == CellState.Empty) continue;

                    Vector2Int gpos = new Vector2Int(x, y);
                    GameObject p = new GameObject($"{cs}_{x}_{y}");
                    p.transform.SetParent(piecesGroup.transform);
                    p.transform.position = GridToWorld(x, y);

                    SpriteRenderer psr = p.AddComponent<SpriteRenderer>();
                    psr.sprite = (cs == CellState.Fox) ? foxSprite : chickenSprite;
                    psr.sortingOrder = 5;
                    psr.color = (cs == CellState.Fox) ? currentTheme.FoxColor : currentTheme.ChickenColor;

                    pieceRenderers[gpos] = psr;
                }
            }

            RenderStar(state);
        }

        public void AnimateMove(Vector2Int from, Vector2Int to, BoardState stateAfterMove, float duration = 0.16f)
        {
            if (!Application.isPlaying || !pieceRenderers.TryGetValue(from, out SpriteRenderer movingRenderer) || movingRenderer == null)
            {
                RenderPieces(stateAfterMove);
                return;
            }

            StopMoveAnimation();
            pieceRenderers.Remove(from);
            pieceRenderers[to] = movingRenderer;
            movingRenderer.name = $"{stateAfterMove.GetCell(to)}_{to.x}_{to.y}";

            RenderStar(stateAfterMove);
            moveAnimationCoroutine = StartCoroutine(AnimatePieceRoutine(movingRenderer.transform, GridToWorld(from), GridToWorld(to), duration));
        }

        private IEnumerator AnimatePieceRoutine(Transform target, Vector3 startPos, Vector3 endPos, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (target == null) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                target.position = Vector3.Lerp(startPos, endPos, Mathf.SmoothStep(0f, 1f, t));
                float hopScale = 1f + 0.12f * Mathf.Sin(t * Mathf.PI);
                target.localScale = new Vector3(hopScale, hopScale, 1f);
                yield return null;
            }

            if (target != null)
            {
                target.position = endPos;
                target.localScale = Vector3.one;
            }
            moveAnimationCoroutine = null;
        }

        private void StopMoveAnimation()
        {
            if (moveAnimationCoroutine != null)
            {
                StopCoroutine(moveAnimationCoroutine);
                moveAnimationCoroutine = null;
            }
        }

        public void RenderStar(BoardState state)
        {
            if (starObject == null)
            {
                EnsureGlowSprite();
                starObject = new GameObject("StarReward");
                starObject.transform.SetParent(transform);
                SpriteRenderer sr = starObject.AddComponent<SpriteRenderer>();
                sr.sprite = starSprite;
                sr.sortingOrder = 3;

                GameObject glowObj = new GameObject("StarGlow");
                glowObj.transform.SetParent(starObject.transform);
                glowObj.transform.localPosition = Vector3.zero;
                starGlowRenderer = glowObj.AddComponent<SpriteRenderer>();
                starGlowRenderer.sprite = proceduralGlowSprite;
                starGlowRenderer.color = currentTheme.GlowColor;
                starGlowRenderer.sortingOrder = 2;
            }

            starObject.SetActive(state.IsStarVisible);
            if (state.IsStarVisible)
                starObject.transform.position = GridToWorld(state.StarTargetCell);
        }

        public void ApplyTheme(BoardTheme theme)
        {
            currentTheme = theme;
            EnsureThemeSprites();

            if (Camera.main != null)
                Camera.main.backgroundColor = theme.CameraBgColor;

            for (int x = 0; x < 8; x++)
                for (int y = 0; y < 8; y++)
                    if (tileRenderers[x, y] != null)
                        tileRenderers[x, y].color = BoardState.IsWhiteCell(x, y) ? theme.LightTileColor : theme.DarkTileColor;

            Sprite foxSprite = GetFoxSprite(theme.Style);
            Sprite chickenSprite = GetChickenSprite(theme.Style);

            foreach (var kvp in pieceRenderers)
            {
                if (kvp.Value != null)
                {
                    bool isFox = kvp.Value.name.StartsWith("Fox");
                    kvp.Value.sprite = isFox ? foxSprite : chickenSprite;
                    kvp.Value.color = isFox ? theme.FoxColor : theme.ChickenColor;
                }
            }

            if (starGlowRenderer != null)
                starGlowRenderer.color = theme.GlowColor;
        }

        public void ShowSelectionGlow(Vector2Int selectedTile)
        {
            EnsureSelectionGlow();
            if (selectionGlowRenderer == null || !BoardState.IsValidBounds(selectedTile.x, selectedTile.y)) return;

            selectionGlowRenderer.transform.position = GridToWorld(selectedTile);
            selectionGlowRenderer.color = new Color(currentTheme.GlowColor.r, currentTheme.GlowColor.g, currentTheme.GlowColor.b, 0.55f);
            selectionGlowRenderer.enabled = true;
        }

        public void HighlightCells(List<Vector2Int> validMoves)
        {
            ClearMoveHighlightsOnly();
            foreach (var m in validMoves)
            {
                if (BoardState.IsValidBounds(m.x, m.y) && highlights[m.x, m.y] != null)
                {
                    highlights[m.x, m.y].enabled = true;
                    highlights[m.x, m.y].color = currentTheme.HighlightColor;
                }
            }
        }

        public void ClearHighlights()
        {
            ClearMoveHighlightsOnly();
            if (selectionGlowRenderer != null) selectionGlowRenderer.enabled = false;
        }

        private void ClearMoveHighlightsOnly()
        {
            for (int x = 0; x < 8; x++)
                for (int y = 0; y < 8; y++)
                    if (highlights[x, y] != null) highlights[x, y].enabled = false;
        }

        private Sprite GetFoxSprite(ThemeVisualStyle style) => style switch
        {
            ThemeVisualStyle.Tierra => customTierraFoxSprite != null ? customTierraFoxSprite : tierraFoxSprite,
            ThemeVisualStyle.Espacial => spaceFoxSprite,
            ThemeVisualStyle.Agua => waterFoxSprite,
            ThemeVisualStyle.Fuego => fireFoxSprite,
            _ => foxTriangleSprite
        };

        private Sprite GetChickenSprite(ThemeVisualStyle style) => style switch
        {
            ThemeVisualStyle.Tierra => customTierraChickenSprite != null ? customTierraChickenSprite : tierraChickenSprite,
            ThemeVisualStyle.Espacial => spaceChickenSprite,
            ThemeVisualStyle.Agua => waterChickenSprite,
            ThemeVisualStyle.Fuego => fireChickenSprite,
            _ => chickenCircleSprite
        };

        private void EnsureThemeSprites()
        {
            if (tierraFoxSprite == null) tierraFoxSprite = BuildTierraFoxSprite();
            if (tierraChickenSprite == null) tierraChickenSprite = BuildTierraChickenSprite();

            if (spaceFoxSprite == null) spaceFoxSprite = BuildSprite((u, v) =>
                (InTriangle(u, v, 0.50f, 0.90f, 0.14f, 0.16f, 0.86f, 0.16f) &&
                !InTriangle(u, v, 0.50f, 0.34f, 0.34f, 0.14f, 0.66f, 0.14f)) ? Color.white : Color.clear);

            if (spaceChickenSprite == null) spaceChickenSprite = BuildSprite((u, v) =>
                (InEllipse(u, v, 0.5f, 0.5f, 0.24f, 0.24f) ||
                (InEllipse(u, v, 0.5f, 0.5f, 0.42f, 0.16f) && !InEllipse(u, v, 0.5f, 0.5f, 0.32f, 0.10f))) ? Color.white : Color.clear);

            if (waterFoxSprite == null) waterFoxSprite = BuildSprite((u, v) =>
                (InTriangle(u, v, 0.50f, 0.86f, 0.10f, 0.44f, 0.90f, 0.44f) ||
                 InTriangle(u, v, 0.50f, 0.14f, 0.10f, 0.44f, 0.90f, 0.44f)) ? Color.white : Color.clear);

            if (waterChickenSprite == null) waterChickenSprite = BuildSprite((u, v) =>
                InEllipse(u, v, 0.5f, 0.5f, 0.35f, 0.35f) ? Color.white : Color.clear);

            if (fireFoxSprite == null) fireFoxSprite = BuildSprite((u, v) =>
                (InTriangle(u, v, 0.50f, 0.92f, 0.24f, 0.20f, 0.76f, 0.20f) ||
                 InTriangle(u, v, 0.26f, 0.64f, 0.14f, 0.22f, 0.38f, 0.22f) ||
                 InTriangle(u, v, 0.74f, 0.64f, 0.62f, 0.22f, 0.86f, 0.22f)) ? Color.white : Color.clear);

            if (fireChickenSprite == null) fireChickenSprite = BuildSprite((u, v) =>
                (InEllipse(u, v, 0.5f, 0.5f, 0.28f, 0.28f) ||
                 InTriangle(u, v, 0.50f, 0.90f, 0.36f, 0.50f, 0.64f, 0.50f) ||
                 InTriangle(u, v, 0.50f, 0.10f, 0.36f, 0.50f, 0.64f, 0.50f)) ? Color.white : Color.clear);
        }

        private static Sprite BuildTierraFoxSprite()
        {
            Color orange = new Color(0.92f, 0.38f, 0.08f, 1f);
            Color darkOrange = new Color(0.66f, 0.20f, 0.04f, 1f);
            Color white = new Color(0.98f, 0.96f, 0.90f, 1f);
            Color dark = new Color(0.12f, 0.10f, 0.10f, 1f);

            return BuildSprite((u, v) =>
            {
                bool leftEar = InTriangle(u, v, 0.18f, 0.54f, 0.30f, 0.90f, 0.44f, 0.64f);
                bool rightEar = InTriangle(u, v, 0.82f, 0.54f, 0.70f, 0.90f, 0.56f, 0.64f);
                bool head = InEllipse(u, v, 0.50f, 0.50f, 0.31f, 0.22f);
                bool snout = InTriangle(u, v, 0.21f, 0.46f, 0.79f, 0.46f, 0.50f, 0.14f);

                if (!(leftEar || rightEar || head || snout)) return Color.clear;

                Color px = orange;
                if (InTriangle(u, v, 0.24f, 0.58f, 0.31f, 0.82f, 0.39f, 0.65f) ||
                    InTriangle(u, v, 0.76f, 0.58f, 0.69f, 0.82f, 0.61f, 0.65f))
                    px = darkOrange;

                if (InTriangle(u, v, 0.21f, 0.46f, 0.44f, 0.38f, 0.50f, 0.14f) ||
                    InTriangle(u, v, 0.79f, 0.46f, 0.56f, 0.38f, 0.50f, 0.14f))
                    px = white;

                if (InEllipse(u, v, 0.38f, 0.50f, 0.042f, 0.05f) ||
                    InEllipse(u, v, 0.62f, 0.50f, 0.042f, 0.05f) ||
                    InEllipse(u, v, 0.50f, 0.20f, 0.06f, 0.045f))
                    px = dark;

                return px;
            });
        }

        private static Sprite BuildTierraChickenSprite()
        {
            Color body = new Color(0.99f, 0.97f, 0.90f, 1f);
            Color wing = new Color(0.88f, 0.83f, 0.70f, 1f);
            Color comb = new Color(0.88f, 0.18f, 0.18f, 1f);
            Color beak = new Color(0.96f, 0.55f, 0.10f, 1f);
            Color dark = new Color(0.12f, 0.12f, 0.12f, 1f);

            return BuildSprite((u, v) =>
            {
                Color px = Color.clear;
                if ((v >= 0.10f && v <= 0.24f && ((u >= 0.40f && u <= 0.44f) || (u >= 0.53f && u <= 0.57f))) ||
                    InTriangle(u, v, 0.70f, 0.67f, 0.70f, 0.58f, 0.87f, 0.62f))
                    px = beak;

                if (InEllipse(u, v, 0.54f, 0.80f, 0.055f, 0.07f) ||
                    InEllipse(u, v, 0.61f, 0.81f, 0.055f, 0.07f) ||
                    InEllipse(u, v, 0.67f, 0.77f, 0.045f, 0.06f))
                    px = comb;

                if (InTriangle(u, v, 0.12f, 0.62f, 0.28f, 0.50f, 0.22f, 0.38f))
                    px = wing;

                if (InEllipse(u, v, 0.46f, 0.39f, 0.26f, 0.19f) ||
                    InEllipse(u, v, 0.61f, 0.63f, 0.14f, 0.14f))
                    px = body;

                if (InEllipse(u, v, 0.43f, 0.39f, 0.13f, 0.09f))
                    px = wing;

                if (InEllipse(u, v, 0.65f, 0.66f, 0.032f, 0.032f))
                    px = dark;

                return px;
            });
        }

        private static Sprite BuildSprite(Func<float, float, Color> shader)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, shader(x / (float)size, v));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private void EnsureSelectionGlow()
        {
            if (selectionGlowRenderer != null) return;
            EnsureGlowSprite();

            GameObject selObj = new GameObject("SelectionGlow");
            selObj.transform.SetParent(transform);
            selectionGlowRenderer = selObj.AddComponent<SpriteRenderer>();
            selectionGlowRenderer.sprite = proceduralGlowSprite;
            selectionGlowRenderer.sortingOrder = 4;
            selectionGlowRenderer.enabled = false;
        }

        private void EnsureGlowSprite()
        {
            if (proceduralGlowSprite != null) return;
            proceduralGlowSprite = BuildSprite((u, v) =>
            {
                float dist = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                float alpha = Mathf.Clamp01(1f - dist);
                return new Color(1f, 1f, 1f, alpha * alpha);
            });
        }

        private static bool InEllipse(float u, float v, float cx, float cy, float rx, float ry)
        {
            float dx = (u - cx) / rx;
            float dy = (v - cy) / ry;
            return (dx * dx + dy * dy) <= 1f;
        }

        private static bool InTriangle(float px, float py, float x1, float y1, float x2, float y2, float x3, float y3)
        {
            float d1 = (px - x3) * (y1 - y3) - (x1 - x3) * (py - y3);
            float d2 = (px - x1) * (y2 - y1) - (x2 - x1) * (py - y1);
            float d3 = (px - x2) * (y3 - y2) - (x3 - x2) * (py - y2);
            return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
        }

        private static void DestroyObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}