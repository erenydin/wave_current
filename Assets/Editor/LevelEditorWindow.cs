using System.IO;
using UnityEditor;
using UnityEngine;

public class LevelEditorWindow : EditorWindow
{
    int number = 1, size = 6, scramble = 3, brush;
    int[] cells = new int[36];
    bool[] rock = new bool[36], tied = new bool[6];
    Color[] palette = { new Color(1f,.55f,.45f), new Color(1f,.86f,.2f), new Color(.1f,.55f,.85f), new Color(.96f,.8f,.52f) };
    string report = "Renk seç, kareye tıkla, kaydet.";

    [MenuItem("Tools/Level Editor")]
    static void Open() => GetWindow<LevelEditorWindow>("Level Editor");

    string FilePath => $"Assets/Resources/Levels/level_{number:000}.json";

    void OnGUI()
    {
        number = EditorGUILayout.IntSlider("Bölüm no", number, 1, 10);
        if (GUILayout.Button("Bu bölümü yükle")) Load();

        int newSize = EditorGUILayout.IntSlider("Grid boyutu", size, 4, 8);
        if (newSize != size) Resize(newSize);
        scramble = EditorGUILayout.IntSlider("Zorluk (karıştırma)", scramble, 1, 20);

        EditorGUILayout.LabelField("Renkler");
        EditorGUILayout.BeginHorizontal();
        for (int i = 0; i < palette.Length; i++) palette[i] = EditorGUILayout.ColorField(palette[i]);
        EditorGUILayout.EndHorizontal();
        brush = GUILayout.Toolbar(brush, new[] { "Renk 1", "Renk 2", "Renk 3", "Renk 4", "Kaya" });

        EditorGUILayout.LabelField("Resim (sağdaki kutu = halatlı satır)");
        for (int y = size - 1; y >= 0; y--)
        {
            EditorGUILayout.BeginHorizontal();
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                var r = GUILayoutUtility.GetRect(34, 34, GUILayout.Width(34));
                EditorGUI.DrawRect(r, rock[i] ? Color.gray : palette[cells[i]]);
                if (rock[i]) GUI.Label(r, " ▲");
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    rock[i] = brush == 4;
                    if (brush < 4) cells[i] = brush;
                }
            }
            tied[y] = EditorGUILayout.Toggle(tied[y], GUILayout.Width(20));
            EditorGUILayout.EndHorizontal();
        }

        if (GUILayout.Button("Kaydet", GUILayout.Height(30))) Save();
        EditorGUILayout.HelpBox(report, MessageType.Info);
    }

    void Resize(int n)
    {
        size = n;
        cells = new int[n * n];
        rock = new bool[n * n];
        tied = new bool[n];
    }

    void Save()
    {
        var level = new LevelData { size = size, scramble = scramble, cells = cells, rock = rock, tied = tied, palette = palette };
        Directory.CreateDirectory("Assets/Resources/Levels");
        File.WriteAllText(FilePath, JsonUtility.ToJson(level));
        AssetDatabase.Refresh();
        report = $"Bölüm {number} kaydedildi.";
    }

    void Load()
    {
        if (!File.Exists(FilePath)) { report = "Bu numarada kayıtlı bölüm yok."; return; }
        var l = JsonUtility.FromJson<LevelData>(File.ReadAllText(FilePath));
        Resize(l.size);
        scramble = l.scramble;
        cells = l.cells;
        if (l.rock != null && l.rock.Length == rock.Length) rock = l.rock;
        if (l.tied != null && l.tied.Length == tied.Length) tied = l.tied;
        for (int i = 0; i < l.palette.Length && i < 4; i++) palette[i] = l.palette[i];
        for (int i = 0; i < cells.Length; i++) cells[i] = Mathf.Min(cells[i], 3);
        report = "Yüklendi.";
    }
}
