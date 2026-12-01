"""Vérifie les membres IMGUI / UnityEditor utilisés par les scripts contre le code source C# officiel d'Unity
(dépôt Unity-Technologies/UnityCsReference, fichiers téléchargés par setup.sh)."""
import re, glob, os
CACHE = os.environ.get("GREFFE_CHECK_CACHE", "/tmp/greffe-csharp-check")
src = "\n".join(open(f, encoding="utf-8", errors="replace").read() for f in glob.glob(os.path.join(CACHE, "ucsr", "*.cs")))
flat = re.sub(r"\s+", " ", src)
# « public extern static » == « public static extern » == « public static »
flat = re.sub(r"public (extern )?static (extern )?", "public static ", flat)
flat = re.sub(r"public extern ", "public ", flat)

checks = [
    # (description, regex sur le source aplati)
    ("GUI.color (static get/set)", r"public static Color color \{ get"),
    ("GUI.matrix (static)", r"public static Matrix4x4 matrix"),
    ("GUI.skin (static)", r"public static GUISkin skin"),
    ("GUI.Label(Rect, string, GUIStyle)", r"public static void Label\(Rect position, string text, GUIStyle style\)"),
    ("GUI.DrawTexture(Rect, Texture)", r"public static void DrawTexture\(Rect position, Texture image\)"),
    ("GUISkin.label", r"public GUIStyle label \{ get"),
    ("GUIStyle()", r"public GUIStyle\(\)"),
    ("GUIStyle(GUIStyle other)", r"public GUIStyle\(GUIStyle other\)"),
    ("GUIStyle.fontSize", r"public (extern )?int fontSize"),
    ("GUIStyle.fontStyle", r"public (extern )?FontStyle fontStyle"),
    ("GUIStyle.alignment", r"public (extern )?TextAnchor alignment"),
    ("GUIStyle.wordWrap", r"public (extern )?bool wordWrap"),
    ("GUIStyle.normal", r"public GUIStyleState normal"),
    ("Event.current (static)", r"public static Event current"),
    ("Event.type", r"public (extern )?EventType type"),
    ("EventType.Repaint", r"Repaint = 7"),
    ("FontStyle.Bold / Normal", r"enum FontStyle \{.*?Normal = 0.*?Bold = 1"),
    ("TextAnchor.UpperLeft/MiddleLeft/MiddleCenter", r"enum TextAnchor \{.*?UpperLeft = 0.*?MiddleLeft = 3.*?MiddleCenter = 4"),
    ("MenuItem(string, bool, int)", r"public MenuItem\(string itemName, bool isValidateFunction, int priority\)"),
    ("AssetDatabase.LoadAssetAtPath<T>(string)", r"public static T LoadAssetAtPath<T>\(string assetPath\) where T : (UnityEngine\.)?Object"),
    ("AssetDatabase.CreateAsset(Object, string)", r"public static (extern )?void CreateAsset\(\[?[^\]]*\]? ?(UnityEngine\.)?Object asset, string path\)"),
    ("AssetDatabase.SaveAssets()", r"public static (extern )?void SaveAssets\(\)"),
    ("AssetDatabase.IsValidFolder(string)", r"public static (extern )?bool IsValidFolder\(string path\)"),
    ("AssetDatabase.CreateFolder(string, string)", r"public static (extern )?string CreateFolder\(string parentFolder, string newFolderName\)"),
    ("EditorUtility.SetDirty(Object)", r"public static (extern )?void SetDirty\(\[?[^\]]*\]? ?(UnityEngine\.)?Object target\)"),
    ("EditorUtility.DisplayDialog(string, string, string)", r"public static bool DisplayDialog\(string title, string message, string ok\)"),
    ("EditorUtility.DisplayDialog(string, string, string, string)", r"public static bool DisplayDialog\(string title, string message, string ok, \[?[^\]]*\]? ?string cancel\)"),
    ("EditorUtility.DisplayProgressBar(string, string, float)", r"public static (extern )?void DisplayProgressBar\(string title, string info, float progress\)"),
    ("EditorUtility.ClearProgressBar()", r"public static (extern )?void ClearProgressBar\(\)"),
    ("EditorApplication.isPlayingOrWillChangePlaymode", r"public static (extern )?bool isPlayingOrWillChangePlaymode"),
    ("Selection.activeGameObject", r"public static GameObject activeGameObject"),
    ("EditorBuildSettingsScene(string, bool)", r"public EditorBuildSettingsScene\(string path, bool enabled\)"),
    ("EditorBuildSettingsScene.path", r"public string path"),
    ("EditorBuildSettings.scenes (static)", r"public static EditorBuildSettingsScene\[\] scenes"),
    ("EditorSceneManager.NewScene(NewSceneSetup, NewSceneMode)", r"public static (extern )?Scene NewScene\(NewSceneSetup setup, \[?[^\]]*\]? ?NewSceneMode mode"),
    ("EditorSceneManager.SaveScene(Scene, string)", r"public static bool SaveScene\(Scene scene, \[?[^\]]*\]? ?string dstScenePath"),
    ("EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()", r"public static (extern )?bool SaveCurrentModifiedScenesIfUserWantsTo\(\)"),
    ("EditorSceneManager.LoadSceneInPlayMode(string, LoadSceneParameters)", r"public static Scene LoadSceneInPlayMode\(string path, LoadSceneParameters parameters\)"),
    ("NewSceneSetup.EmptyScene", r"enum NewSceneSetup \{ EmptyScene"),
    ("NewSceneMode.Single", r"enum NewSceneMode \{ Single"),
]
ok = 0
for desc, rx in checks:
    if re.search(rx, flat):
        ok += 1
        print("  ✓", desc)
    else:
        print("  ✗ INTROUVABLE :", desc)
print(f"\n{ok}/{len(checks)} signatures confirmées dans le code source Unity")
