using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class LevelData
{
    public int size, scramble;
    public Color[] palette;
    public int[] cells;   // hedef resim, y = 0 en alt sıra
    public string art;
    public bool[] rock;   // sabit kayalar
    public bool[] tied;   // halatla bağlı satırlar
}

public class GameManager : MonoBehaviour
{
    struct Move { public bool row; public int line, dir;
        public Move(bool r, int l, int d) { row = r; line = l; dir = d; }
        public Move Inverse() => new Move(row, line, -dir); }

    const float Duration = .45f;
    static readonly Rect Area = new Rect(36, 380, 468, 468);

    LevelData level;
    int number = 1, movesLeft, dragCell = -1;
    int[] board;
    Vector2 dragStart;
    Move anim;
    float animStart = -10;
    bool hint;
    int extra = 3, master = 3;
    readonly List<Move> solution = new List<Move>();
    Texture2D art, grain, dot;
    GUIStyle big, small, button;

    [RuntimeInitializeOnLoadMethod]
    static void Boot() => new GameObject("Game").AddComponent<GameManager>();

    void Start()
    {
        Application.targetFrameRate = 60;
        grain = MakeTile(false);
        dot = MakeTile(true);
        Load(1);
    }

    // Yuvarlak köşeli kum dokusu ya da yumuşak daire
    static Texture2D MakeTile(bool circle)
    {
        const int S = 96;
        var t = new Texture2D(S, S) { wrapMode = TextureWrapMode.Clamp };
        var rnd = new System.Random(7);
        float radius = circle ? S / 2f : 18;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = Mathf.Max(radius - x - .5f, 0, x + .5f - (S - radius));
                float dy = Mathf.Max(radius - y - .5f, 0, y + .5f - (S - radius));
                float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy));
                float v = 1;
                if (!circle)
                {
                    v = .86f + (float)rnd.NextDouble() * .14f;
                    v *= Mathf.Lerp(.82f, 1f, y / (S * .35f));            // alt gölge
                    if (y > S - 10) v = Mathf.Min(1, v * 1.15f);           // üst ışık
                }
                t.SetPixel(x, y, new Color(v, v, v, a));
            }
        t.Apply();
        return t;
    }

    void Load(int n)
    {
        number = n;
        var json = Resources.Load<TextAsset>($"Levels/level_{n:000}");
        level = json ? JsonUtility.FromJson<LevelData>(json.text) : Demo(n);
        art = string.IsNullOrEmpty(level.art) ? null : Resources.Load<Texture2D>("Art/" + level.art);
        if (level.rock == null || level.rock.Length != level.size * level.size) level.rock = new bool[level.size * level.size];
        if (level.tied == null || level.tied.Length != level.size) level.tied = new bool[level.size];
        board = (int[])level.cells.Clone();
        solution.Clear();
        var rnd = new System.Random(n * 97);
        for (int i = 0; i < 500 && (solution.Count < level.scramble || Solved()); i++)
        {
            var m = Norm(new Move(rnd.Next(2) == 0, rnd.Next(level.size), rnd.Next(2) == 0 ? 1 : -1));
            var before = (int[])board.Clone();
            Shift(m);
            // Görüntüyü değiştirmeyen hamleyi sayma
            if (!Same(before, board)) solution.Add(m.Inverse());
        }
        movesLeft = solution.Count + 5;
        hint = n <= 2;
        animStart = -10;
        dragCell = -1;
    }

    static LevelData Demo(int n)
    {
        // S gökyüzü, G güneş, D deniz, K kum
        string[] rows = { "SSSSSS", "SSSSGG", "SGSSGG", "SGGSSS", "DDDDDD", "KKKKKK" };
        var l = new LevelData {
            size = 6, scramble = n, cells = new int[36],
            palette = new[] { new Color(1f,.55f,.45f), new Color(1f,.86f,.2f),
                              new Color(.1f,.55f,.85f), new Color(.96f,.8f,.52f) }
        };
        for (int y = 0; y < 6; y++)
            for (int x = 0; x < 6; x++)
                l.cells[y * 6 + x] = "SGDK".IndexOf(rows[5 - y][x]);
        l.rock = new bool[36];
        l.tied = new bool[6];
        if (n >= 3) l.rock[19] = l.rock[16] = true;
        if (n >= 5) l.tied[2] = l.tied[3] = true;
        return l;
    }

    // Bağlı satırlardan hangisi kaydırılırsa kaydırılsın aynı hamledir
    Move Norm(Move m)
    {
        if (m.row && level.tied[m.line]) m.line = Array.IndexOf(level.tied, true);
        return m;
    }

    bool Moves(Move m, int x, int y) => m.row
        ? y == m.line || (level.tied[m.line] && level.tied[y])
        : x == m.line;

    void Shift(Move m)
    {
        int n = level.size;
        var old = (int[])board.Clone();
        for (int line = 0; line < n; line++)
        {
            if (!Moves(m, line, line)) continue;
            // Kayalar yerinde kalır, kum etraflarından akar
            var free = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int at = m.row ? line * n + i : i * n + line;
                if (!level.rock[at]) free.Add(at);
            }
            for (int i = 0; i < free.Count; i++)
                board[free[(i + m.dir + free.Count) % free.Count]] = old[free[i]];
        }
    }

    static bool Same(int[] a, int[] b)
    {
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    bool Solved() => Same(board, level.cells);

    void Play(Move m)
    {
        m = Norm(m);
        Shift(m);
        anim = m;
        animStart = Time.time;
        movesLeft--;
        // İpucu listesi: doğru hamle listeden düşer, yanlışın tersi eklenir
        int last = solution.Count - 1;
        if (last >= 0 && solution[last].Equals(m)) solution.RemoveAt(last);
        else solution.Add(m.Inverse());
    }

    static void Draw(Rect r, Texture t, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, t);
        GUI.color = Color.white;
    }

    static void Text(Rect r, string s, GUIStyle style)
    {
        style.normal.textColor = new Color(0, 0, 0, .35f);
        GUI.Label(new Rect(r.x + 2, r.y + 3, r.width, r.height), s, style);
        style.normal.textColor = Color.white;
        GUI.Label(r, s, style);
    }

    void Background()
    {
        float w = Screen.width, h = Screen.height;
        var white = Texture2D.whiteTexture;
        for (int i = 0; i < 40; i++)
            Draw(new Rect(0, h * i / 40f, w, h / 40f + 1), white,
                 Color.Lerp(new Color(.25f, .65f, .9f), new Color(.02f, .3f, .5f), i / 39f));
        // Yavaş akan köpükler
        for (int i = 0; i < 40; i++)
        {
            float x = Mathf.Repeat(i * 137f + Time.time * (15 + i % 4 * 8), w + 80) - 40;
            float y = (i * 89 % 100) / 100f * h + Mathf.Sin(Time.time * 2 + i) * 8;
            Draw(new Rect(x, y, 30 + i % 3 * 14, 6), dot, new Color(1, 1, 1, .18f));
        }
    }

    void OnGUI()
    {
        if (!grain) grain = MakeTile(false);
        if (!dot) dot = MakeTile(true);
        if (level == null) Load(number);
        if (big == null)
        {
            big = new GUIStyle(GUI.skin.label) { fontSize = 38, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            small = new GUIStyle(big) { fontSize = 24 };
            button = new GUIStyle(GUI.skin.button) { fontSize = 28, fontStyle = FontStyle.Bold };
        }
        Background();

        float s = Mathf.Min(Screen.width / 540f, Screen.height / 960f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 540 * s) / 2, 0), Quaternion.identity, new Vector3(s, s, 1));

        int n = level.size;
        float c = Area.width / n;
        float t = Mathf.Clamp01((Time.time - animStart) / Duration);
        bool moving = t < 1, won = Solved() && !moving;

        Text(new Rect(0, 10, 540, 50), $"BÖLÜM {number}", big);
        Text(new Rect(0, 62, 540, 30), "Bu resmi yap:", small);

        // Hedef resim
        var goal = new Rect(180, 100, 180, 180);
        Draw(new Rect(goal.x - 8, goal.y - 8, 196, 196), grain, Color.white);
        float gc = goal.width / n;
        for (int i = 0; i < n * n; i++)
            Draw(new Rect(goal.x + i % n * gc, goal.y + (n - 1 - i / n) * gc, gc + 1, gc + 1),
                 Texture2D.whiteTexture, level.rock[i] ? Color.gray : level.palette[level.cells[i]]);

        Text(new Rect(0, 295, 540, 30), $"Kalan dalga: {movesLeft}", small);
        Text(new Rect(0, 330, 540, 30), "Sırayı parmağınla kaydır", small);

        Draw(new Rect(Area.x - 14, Area.y - 14, Area.width + 28, Area.height + 28), grain, new Color(.55f, .38f, .22f));

        GUI.BeginGroup(Area);   // taşan kum kenardan görünmez
        float ease = 1 - Mathf.Pow(1 - t, 3);
        for (int i = 0; i < n * n; i++)
        {
            int x = i % n, y = i / n;
            var r = new Rect(x * c + 2, (n - 1 - y) * c + 2, c - 4, c - 4);
            bool inLine = moving && !level.rock[i] && Moves(anim, x, y);
            Vector2 dir = anim.row ? new Vector2(anim.dir, 0) : new Vector2(0, -anim.dir);
            if (inLine) r.position -= dir * c * (1 - ease);
            Draw(r, grain, level.palette[board[i]]);
            if (inLine) { r.position += dir * Area.width; Draw(r, grain, level.palette[board[i]]); }
            // Yerine oturan kum parlar
            else if (board[i] == level.cells[i])
            {
                float a = .35f + .25f * Mathf.Sin(Time.time * 3 + x + y);
                Draw(new Rect(r.x + 8, r.y + 8, 12, 12), dot, new Color(1, 1, 1, a));
            }
        }
        for (int i = 0; i < n * n; i++)
        {
            var cell = new Rect(i % n * c + 2, (n - 1 - i / n) * c + 2, c - 4, c - 4);
            if (level.rock[i])
            {
                Draw(cell, grain, new Color(.35f, .36f, .4f));
                Draw(new Rect(cell.x + 10, cell.y + 8, cell.width * .5f, cell.height * .3f), dot, new Color(1, 1, 1, .25f));
            }
        }
        for (int y = 0; y < n; y++)
            if (level.tied[y])
                for (int k = 0; k < 5; k++)
                {
                    float py = (n - 1 - y) * c + 10 + k * (c - 30) / 4;
                    Draw(new Rect(0, py, 12, 12), dot, new Color(.45f, .25f, .1f));
                    Draw(new Rect(Area.width - 12, py, 12, 12), dot, new Color(.45f, .25f, .1f));
                }
        if (moving) Wave(c, n, t);
        else if (hint && !won && solution.Count > 0) Hint(solution[solution.Count - 1], c, n);
        GUI.EndGroup();

        if (won)
        {
            for (int i = 0; i < 70; i++)   // konfeti
            {
                float y = Mathf.Repeat(i * 53 + (Time.time - animStart) * (120 + i % 5 * 40), 960);
                Draw(new Rect(i * 97 % 540, y, 14, 14), dot, Color.HSVToRGB(i * .13f % 1, .7f, 1));
            }
            if (art) GUI.DrawTexture(Area, art);
            if (GUI.Button(new Rect(90, 865, 360, 75), "HARİKA! Devam", button)) Load(number % 10 + 1);
            return;
        }

        // Booster'lar
        if (GUI.Button(new Rect(36, 866, 230, 44), $"+5 Dalga ({extra})", button) && extra > 0 && !moving)
        { extra--; movesLeft += 5; }
        if (GUI.Button(new Rect(274, 866, 230, 44), $"Usta Dalga ({master})", button) && master > 0 && !moving && solution.Count > 0)
        { master--; Play(solution[solution.Count - 1]); movesLeft++; return; }
        if (GUI.Button(new Rect(36, 914, 230, 44), movesLeft > 0 ? "İpucu" : "Dalga bitti!", button)) hint = true;
        if (GUI.Button(new Rect(274, 914, 230, 44), "Baştan", button)) Load(number);
        if (movesLeft <= 0) return;
        if (!moving) Swipe(c, n);
    }

    // Kayan sıranın üstünden geçen dalga
    void Wave(float c, int n, float t)
    {
        float head = Mathf.Lerp(-c, Area.width + c, t);
        if (anim.dir < 0) head = Area.width - head;
        for (int k = 0; k < 7; k++)
            for (int j = 0; j < 6; j++)
            {
                float along = head - anim.dir * k * 18;
                float across = (n - 1 - anim.line) * c + j * c / 6 + Mathf.Sin(t * 20 + j + k) * 5;
                if (!anim.row) { along = Area.height - along; across = anim.line * c + j * c / 6; }
                var p = anim.row ? new Vector2(along, across) : new Vector2(across, along);
                float size = k == 0 ? 20 : 38 - k * 3;
                var col = k == 0 ? new Color(1, 1, 1, .95f) : new Color(.3f, .8f, 1f, .55f - k * .07f);
                Draw(new Rect(p.x - size / 2 + 6, p.y - size / 2 + c / 12, size, size), dot, col);
            }
    }

    // Kaydırılacak sırada hareket eden beyaz nokta (el yerine)
    void Hint(Move m, float c, int n)
    {
        float p = Mathf.Repeat(Time.time * .8f, 1);
        float pos = (m.dir > 0 ? Mathf.Lerp(.2f, .8f, p) : Mathf.Lerp(.8f, .2f, p)) * Area.width;
        var line = m.row ? new Rect(0, (n - 1 - m.line) * c, Area.width, c) : new Rect(m.line * c, 0, c, Area.height);
        Draw(line, Texture2D.whiteTexture, new Color(1, 1, 1, .22f));
        var at = m.row ? new Vector2(pos, line.center.y) : new Vector2(line.center.x, Area.height - pos);
        for (int k = 4; k >= 0; k--)
        {
            var back = m.row ? new Vector2(-m.dir * k * 16, 0) : new Vector2(0, m.dir * k * 16);
            var q = at + back;
            Draw(new Rect(q.x - 22 + k * 3, q.y - 22 + k * 3, 44 - k * 6, 44 - k * 6), dot, new Color(1, 1, 1, 1 - k * .18f));
        }
    }

    void Swipe(float c, int n)
    {
        var e = Event.current;
        if (e.type == EventType.MouseDown && Area.Contains(e.mousePosition))
        {
            int x = Mathf.Min(n - 1, (int)((e.mousePosition.x - Area.x) / c));
            int y = Mathf.Min(n - 1, (int)((Area.yMax - e.mousePosition.y) / c));
            dragCell = y * n + x;
            dragStart = e.mousePosition;
        }
        if (e.type != EventType.MouseUp || dragCell < 0) return;
        Vector2 d = e.mousePosition - dragStart;
        if (d.magnitude > 25)
        {
            bool row = Mathf.Abs(d.x) > Mathf.Abs(d.y);
            Play(new Move(row, row ? dragCell / n : dragCell % n,
                          row ? (d.x > 0 ? 1 : -1) : (d.y < 0 ? 1 : -1)));
        }
        dragCell = -1;
    }
}
