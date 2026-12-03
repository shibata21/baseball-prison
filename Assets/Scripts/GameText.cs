using UnityEngine;

// IMGUI helpers. WebGL has no OS font fallback, so all Japanese text uses the bundled Noto Sans JP.
public static class GameText
{
    static Font font;

    public static Font Font
    {
        get
        {
            if (font == null) font = Resources.Load<Font>("NotoSansJP");
            return font;
        }
    }

    // Size as a fraction of screen height, so text scales with the canvas.
    public static int Px(float fraction) => Mathf.Max(10, Mathf.RoundToInt(Screen.height * fraction));

    public static GUIStyle Style(float sizeFraction, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false)
    {
        var s = new GUIStyle(GUI.skin.label)
        {
            font = Font,
            fontSize = Px(sizeFraction),
            alignment = anchor,
            wordWrap = true,
            richText = true,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
        };
        s.normal.textColor = color;
        return s;
    }

    public static void Shadowed(Rect r, string text, GUIStyle s)
    {
        var c = s.normal.textColor;
        s.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.85f);
        float o = Mathf.Max(1f, Screen.height / 400f);
        GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, s);
        s.normal.textColor = c;
        GUI.Label(r, text, s);
    }

    // Characters that must not start a line (Japanese kinsoku). They hang at the end of the previous line.
    const string NoLineStart = "、。，．・：；？！ー…‥」』）］｝〉》〕】!?,.)]";

    // Breaks text into lines that fit width, without putting closing punctuation at a line start.
    public static string Kinsoku(string text, GUIStyle s, float width)
    {
        var outText = new System.Text.StringBuilder();
        var line = new System.Text.StringBuilder();
        var probe = new GUIContent();
        foreach (char ch in text)
        {
            if (ch == '\n') { outText.Append(line).Append('\n'); line.Clear(); continue; }
            probe.text = line.ToString() + ch;
            if (line.Length > 0 && s.CalcSize(probe).x > width && NoLineStart.IndexOf(ch) < 0)
            {
                outText.Append(line).Append('\n');
                line.Clear();
            }
            line.Append(ch);
        }
        return outText.Append(line).ToString();
    }

    // Shadowed label with kinsoku line breaking instead of IMGUI's word wrap.
    public static void Wrapped(Rect r, string text, GUIStyle s)
    {
        s.wordWrap = false;
        Shadowed(r, Kinsoku(text, s, r.width), s);
    }

    public static void Fill(Rect r, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }
}
