// STUBS de compilation (signatures Unity 6, corps vides) — servent UNIQUEMENT à vérifier les scripts avec Roslyn.
#pragma warning disable CS0626, CS0660, CS0661, CS0114, CS0108
using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public enum HideFlags { None = 0, DontSave = 52, HideAndDontSave = 61 }
    public enum PrimitiveType { Sphere = 0, Capsule = 1, Cylinder = 2, Cube = 3, Plane = 4, Quad = 5 }
    public enum Space { World = 0, Self = 1 }

    public class Object
    {
        public string name { get; set; }
        public HideFlags hideFlags { get; set; }
        public static void Destroy(Object obj) { }
        public static void Destroy(Object obj, float t) { }
        public static void DestroyImmediate(Object obj) { }
        public static void DestroyImmediate(Object obj, bool allowDestroyingAssets) { }
        public static void DontDestroyOnLoad(Object target) { }
        [Obsolete("FindFirstObjectByType est obsolète dans les Unity 6 récents : utiliser FindAnyObjectByType.", true)]
        public static T FindFirstObjectByType<T>() where T : Object => null;
        public static T FindAnyObjectByType<T>() where T : Object => null;
        public static T Instantiate<T>(T original) where T : Object => null;
        public static implicit operator bool(Object exists) => true;
        public static bool operator ==(Object x, Object y) => true;
        public static bool operator !=(Object x, Object y) => true;
        public override string ToString() => "";
    }

    public class Component : Object
    {
        public Transform transform => null;
        public GameObject gameObject => null;
        public string tag { get; set; }
        public T GetComponent<T>() => default;
        public Component GetComponent(Type type) => null;
        public bool TryGetComponent<T>(out T component) { component = default; return false; }
        public T GetComponentInParent<T>() => default;
        public T GetComponentInChildren<T>() => default;
        public T[] GetComponentsInChildren<T>() => null;
        public bool CompareTag(string tag) => false;
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; }
        public bool isActiveAndEnabled => false;
    }

    public class Coroutine { }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) => null;
        public void StopAllCoroutines() { }
        public void Invoke(string methodName, float time) { }
        public static void print(object message) { }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject => null;
        public static ScriptableObject CreateInstance(Type type) => null;
    }

    public sealed class GameObject : Object
    {
        public GameObject() { }
        public GameObject(string name) { }
        public GameObject(string name, params Type[] components) { }
        public Transform transform => null;
        public int layer { get; set; }
        public bool activeSelf => false;
        public bool activeInHierarchy => false;
        public bool isStatic { get; set; }
        public string tag { get; set; }
        public void SetActive(bool value) { }
        public T AddComponent<T>() where T : Component => null;
        public Component AddComponent(Type componentType) => null;
        public T GetComponent<T>() => default;
        public bool TryGetComponent<T>(out T component) { component = default; return false; }
        public T GetComponentInChildren<T>() => default;
        public static GameObject CreatePrimitive(PrimitiveType type) => null;
        public static GameObject Find(string name) => null;
        public bool CompareTag(string tag) => false;
    }

    public class Transform : Component, IEnumerable
    {
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Vector3 eulerAngles { get; set; }
        public Vector3 localEulerAngles { get; set; }
        public Quaternion rotation { get; set; }
        public Quaternion localRotation { get; set; }
        public Vector3 localScale { get; set; }
        public Vector3 lossyScale => default;
        public Vector3 right { get; set; }
        public Vector3 up { get; set; }
        public Vector3 forward { get; set; }
        public Transform parent { get; set; }
        public Transform root => null;
        public int childCount => 0;
        public void SetParent(Transform p) { }
        public void SetParent(Transform parent, bool worldPositionStays) { }
        public void SetPositionAndRotation(Vector3 position, Quaternion rotation) { }
        public void Rotate(Vector3 eulers) { }
        public void Rotate(float xAngle, float yAngle, float zAngle) { }
        public void Rotate(float xAngle, float yAngle, float zAngle, Space relativeTo) { }
        public void LookAt(Vector3 worldPosition) { }
        public void LookAt(Transform target) { }
        public Vector3 TransformPoint(Vector3 position) => default;
        public Vector3 InverseTransformPoint(Vector3 position) => default;
        public Vector3 TransformDirection(Vector3 direction) => default;
        public Transform GetChild(int index) => null;
        public IEnumerator GetEnumerator() => null;
    }

    // ---------------------------------------------------------------- Attributs
    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public abstract class PropertyAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = true)]
    public class HeaderAttribute : PropertyAttribute { public HeaderAttribute(string header) { } }
    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public class TooltipAttribute : PropertyAttribute { public TooltipAttribute(string tooltip) { } }
    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public sealed class RangeAttribute : PropertyAttribute { public RangeAttribute(float min, float max) { } }
    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public sealed class TextAreaAttribute : PropertyAttribute { public TextAreaAttribute() { } public TextAreaAttribute(int minLines, int maxLines) { } }
    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public sealed class MinAttribute : PropertyAttribute { public MinAttribute(float min) { } }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CreateAssetMenuAttribute : Attribute
    {
        public string menuName { get; set; }
        public string fileName { get; set; }
        public int order { get; set; }
    }
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
    public sealed class RequireComponent : Attribute { public RequireComponent(Type requiredComponent) { } }
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class DisallowMultipleComponent : Attribute { }
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int order) { } public int order => 0; }
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class AddComponentMenu : Attribute { public AddComponentMenu(string menuName) { } }
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class ContextMenu : Attribute { public ContextMenu(string itemName) { } }
    public enum RuntimeInitializeLoadType { AfterSceneLoad = 0, BeforeSceneLoad = 1, AfterAssembliesLoaded = 2, BeforeSplashScreen = 3, SubsystemRegistration = 4 }
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute() { }
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType) { }
    }

    // ---------------------------------------------------------------- Services
    public static class Debug
    {
        public static void Log(object message) { }
        public static void Log(object message, Object context) { }
        public static void LogWarning(object message) { }
        public static void LogWarning(object message, Object context) { }
        public static void LogError(object message) { }
        public static void DrawLine(Vector3 start, Vector3 end, Color color) { }
    }

    public static class Application
    {
        public static bool isPlaying => false;
        public static bool isEditor => false;
        public static int targetFrameRate { get; set; }
    }

    public static class Time
    {
        public static float time => 0f;
        public static float unscaledTime => 0f;
        public static float deltaTime => 0f;
        public static float unscaledDeltaTime => 0f;
        public static float fixedDeltaTime { get; set; }
        public static float timeScale { get; set; }
        public static int frameCount => 0;
    }

    public static class Screen
    {
        public static int width => 0;
        public static int height => 0;
    }

    public static class PlayerPrefs
    {
        public static int GetInt(string key, int defaultValue) => 0;
        public static int GetInt(string key) => 0;
        public static void SetInt(string key, int value) { }
        public static float GetFloat(string key, float defaultValue) => 0f;
        public static void SetFloat(string key, float value) { }
        public static void Save() { }
        public static bool HasKey(string key) => false;
    }

    public static class Random
    {
        public static float value => 0f;
        public static float Range(float minInclusive, float maxInclusive) => 0f;
        public static int Range(int minInclusive, int maxExclusive) => 0;
        public static Vector2 insideUnitCircle => default;
        public static Vector3 insideUnitSphere => default;
    }

    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string htmlString, out Color color) { color = default; return false; }
        public static string ToHtmlStringRGB(Color color) => "";
    }

    public static class Gizmos
    {
        public static Color color { get; set; }
        public static void DrawWireSphere(Vector3 center, float radius) { }
        public static void DrawSphere(Vector3 center, float radius) { }
        public static void DrawLine(Vector3 from, Vector3 to) { }
        public static void DrawWireCube(Vector3 center, Vector3 size) { }
    }
}

namespace UnityEngine.Serialization
{
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = true, Inherited = false)]
    public class FormerlySerializedAsAttribute : Attribute
    {
        public FormerlySerializedAsAttribute(string oldName) { }
        public string oldName => "";
    }
}

namespace UnityEngine.SceneManagement
{
    public enum LoadSceneMode { Single = 0, Additive = 1 }
    public enum LocalPhysicsMode { None = 0, Physics2D = 1, Physics3D = 2 }
    public struct LoadSceneParameters
    {
        public LoadSceneMode loadSceneMode { get; set; }
        public LocalPhysicsMode localPhysicsMode { get; set; }
        public LoadSceneParameters(LoadSceneMode mode) { loadSceneMode = mode; localPhysicsMode = LocalPhysicsMode.None; }
        public LoadSceneParameters(LoadSceneMode mode, LocalPhysicsMode physicsMode) { loadSceneMode = mode; localPhysicsMode = physicsMode; }
    }
    public struct Scene
    {
        public string path => "";
        public string name { get; set; }
        public int buildIndex => 0;
        public bool isLoaded => false;
        public bool IsValid() => false;
    }
    public class SceneManager
    {
        public static Scene GetActiveScene() => default;
        public static void LoadScene(int sceneBuildIndex) { }
        public static void LoadScene(string sceneName) { }
        public static void LoadScene(string sceneName, LoadSceneMode mode) { }
        public static Scene LoadScene(string sceneName, LoadSceneParameters parameters) => default;
    }
}
