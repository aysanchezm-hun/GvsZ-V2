using UnityEngine;

namespace LabSW.Core
{
    public enum ThemeVisualStyle
    {
        Tierra,
        Espacial,
        Agua,
        Fuego
    }

    [System.Serializable]
    public struct BoardTheme
    {
        public string Name { get; set; }
        public ThemeVisualStyle Style { get; set; }
        public Color LightTileColor { get; set; }
        public Color DarkTileColor { get; set; }
        public Color FoxColor { get; set; }
        public Color ChickenColor { get; set; }
        public Color HighlightColor { get; set; }
        public Color CameraBgColor { get; set; }
        public Color GlowColor { get; set; }

        public BoardTheme(
            string name,
            ThemeVisualStyle style,
            Color lightTile,
            Color darkTile,
            Color fox,
            Color chicken,
            Color highlight,
            Color cameraBg,
            Color glow)
        {
            Name = name;
            Style = style;
            LightTileColor = lightTile;
            DarkTileColor = darkTile;
            FoxColor = fox;
            ChickenColor = chicken;
            HighlightColor = highlight;
            CameraBgColor = cameraBg;
            GlowColor = glow;
        }

        public static BoardTheme[] GetDefaultThemes()
        {
            return new BoardTheme[]
            {
                // Color.white conserva los Temas propios del sprite ilustrado de Tierra
                new BoardTheme(
                    "🌿 Tierra (Clásico)",
                    ThemeVisualStyle.Tierra,
                    new Color(0.89f, 0.82f, 0.67f),
                    new Color(0.36f, 0.44f, 0.28f),
                    Color.white,
                    Color.white,
                    new Color(0.45f, 0.90f, 0.35f, 0.65f),
                    new Color(0.14f, 0.19f, 0.12f),
                    new Color(0.95f, 0.85f, 0.30f, 0.50f)
                ),
                new BoardTheme(
                    "🌌 Espacial",
                    ThemeVisualStyle.Espacial,
                    new Color(0.18f, 0.22f, 0.34f),
                    new Color(0.07f, 0.09f, 0.16f),
                    new Color(1.00f, 0.20f, 0.60f),
                    new Color(0.20f, 0.95f, 1.00f),
                    new Color(0.25f, 0.90f, 1.00f, 0.65f),
                    new Color(0.03f, 0.04f, 0.09f),
                    new Color(0.30f, 0.90f, 1.00f, 0.55f)
                ),
                new BoardTheme(
                    "🌊 Agua",
                    ThemeVisualStyle.Agua,
                    new Color(0.55f, 0.82f, 0.86f),
                    new Color(0.11f, 0.32f, 0.45f),
                    new Color(1.00f, 0.42f, 0.32f),
                    new Color(0.96f, 0.98f, 1.00f),
                    new Color(0.30f, 1.00f, 0.82f, 0.65f),
                    new Color(0.05f, 0.16f, 0.24f),
                    new Color(0.40f, 0.95f, 0.90f, 0.55f)
                ),
                new BoardTheme(
                    "🔥 Fuego",
                    ThemeVisualStyle.Fuego,
                    new Color(0.34f, 0.20f, 0.18f),
                    new Color(0.13f, 0.07f, 0.07f),
                    new Color(0.95f, 0.18f, 0.12f),
                    new Color(1.00f, 0.88f, 0.25f),
                    new Color(1.00f, 0.60f, 0.10f, 0.70f),
                    new Color(0.11f, 0.04f, 0.04f),
                    new Color(1.00f, 0.55f, 0.15f, 0.60f)
                )
            };
        }
    }
}