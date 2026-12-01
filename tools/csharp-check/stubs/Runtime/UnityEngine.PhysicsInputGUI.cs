#pragma warning disable CS0660, CS0661
using System;

namespace UnityEngine
{
    // ---------------------------------------------------------------- Physique
    public enum QueryTriggerInteraction { UseGlobal = 0, Ignore = 1, Collide = 2 }
    [Flags]
    public enum CollisionFlags { None = 0, Sides = 1, CollidedSides = 1, Above = 2, CollidedAbove = 2, Below = 4, CollidedBelow = 4 }

    public class Collider : Component
    {
        public bool enabled { get; set; }
        public bool isTrigger { get; set; }
        public Bounds bounds => default;
        public Vector3 ClosestPoint(Vector3 position) => default;
    }
    public class BoxCollider : Collider { public Vector3 center { get; set; } public Vector3 size { get; set; } }
    public class SphereCollider : Collider { public Vector3 center { get; set; } public float radius { get; set; } }
    public class CapsuleCollider : Collider { public Vector3 center { get; set; } public float radius { get; set; } public float height { get; set; } }

    public class CharacterController : Collider
    {
        public Vector3 velocity => default;
        public bool isGrounded => false;
        public CollisionFlags collisionFlags => default;
        public float radius { get; set; }
        public float height { get; set; }
        public Vector3 center { get; set; }
        public float slopeLimit { get; set; }
        public float stepOffset { get; set; }
        public float skinWidth { get; set; }
        public float minMoveDistance { get; set; }
        public bool detectCollisions { get; set; }
        public bool enableOverlapRecovery { get; set; }
        public bool SimpleMove(Vector3 speed) => false;
        public CollisionFlags Move(Vector3 motion) => default;
    }

    public struct RaycastHit
    {
        public Collider collider => null;
        public Vector3 point { get; set; }
        public Vector3 normal { get; set; }
        public float distance { get; set; }
        public Transform transform => null;
    }

    public class Physics
    {
        public const int DefaultRaycastLayers = -5;
        public const int AllLayers = -1;
        public static bool autoSyncTransforms { get; set; }
        public static void SyncTransforms() { }
        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance) { hitInfo = default; return false; }
        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance, int layerMask, QueryTriggerInteraction queryTriggerInteraction) { hitInfo = default; return false; }
        public static RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction, float maxDistance, int layerMask, QueryTriggerInteraction queryTriggerInteraction) => null;
        public static RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction, float maxDistance) => null;
        public static RaycastHit[] SphereCastAll(Vector3 origin, float radius, Vector3 direction, float maxDistance, int layerMask, QueryTriggerInteraction queryTriggerInteraction) => null;
        public static RaycastHit[] SphereCastAll(Vector3 origin, float radius, Vector3 direction, float maxDistance) => null;
        public static Collider[] OverlapSphere(Vector3 position, float radius) => null;
        public static Collider[] OverlapSphere(Vector3 position, float radius, int layerMask, QueryTriggerInteraction queryTriggerInteraction) => null;
        public static bool CheckSphere(Vector3 position, float radius) => false;
    }

    // ---------------------------------------------------------------- Ancien Input Manager
    public enum KeyCode
    {
        None = 0, Backspace = 8, Tab = 9, Return = 13, Escape = 27, Space = 32,
        A = 97, B = 98, C = 99, D = 100, E = 101, F = 102, G = 103, H = 104, I = 105, J = 106, K = 107, L = 108, M = 109,
        N = 110, O = 111, P = 112, Q = 113, R = 114, S = 115, T = 116, U = 117, V = 118, W = 119, X = 120, Y = 121, Z = 122,
        KeypadEnter = 271, UpArrow = 273, DownArrow = 274, RightArrow = 275, LeftArrow = 276,
        LeftShift = 304, Mouse0 = 323, Mouse1 = 324, Mouse2 = 325,
        JoystickButton0 = 330, JoystickButton1 = 331, JoystickButton7 = 337
    }

    public class Input
    {
        public static Vector3 mousePosition => default;
        public static bool GetKey(KeyCode key) => false;
        public static bool GetKeyDown(KeyCode key) => false;
        public static bool GetKeyUp(KeyCode key) => false;
        public static bool GetMouseButton(int button) => false;
        public static bool GetMouseButtonDown(int button) => false;
        public static bool GetMouseButtonUp(int button) => false;
        public static float GetAxisRaw(string axisName) => 0f;
        public static float GetAxis(string axisName) => 0f;
        public static bool GetButtonDown(string buttonName) => false;
    }

    // ---------------------------------------------------------------- IMGUI
    public enum FontStyle { Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3 }
    public enum TextAnchor { UpperLeft = 0, UpperCenter = 1, UpperRight = 2, MiddleLeft = 3, MiddleCenter = 4, MiddleRight = 5, LowerLeft = 6, LowerCenter = 7, LowerRight = 8 }
    public enum EventType { MouseDown = 0, MouseUp = 1, MouseMove = 2, MouseDrag = 3, KeyDown = 4, KeyUp = 5, ScrollWheel = 6, Repaint = 7, Layout = 8 }

    public sealed class Event
    {
        public static Event current { get; set; }
        public EventType type { get; set; }
    }

    public class GUIStyleState
    {
        public Color textColor { get; set; }
        public Texture2D background { get; set; }
    }

    public sealed class GUIStyle
    {
        public GUIStyle() { }
        public GUIStyle(GUIStyle other) { }
        public int fontSize { get; set; }
        public FontStyle fontStyle { get; set; }
        public TextAnchor alignment { get; set; }
        public bool wordWrap { get; set; }
        public bool richText { get; set; }
        public GUIStyleState normal { get; set; }
        public Vector2 CalcSize(GUIContent content) => default;
    }

    public class GUIContent
    {
        public GUIContent() { }
        public GUIContent(string text) { }
        public string text { get; set; }
    }

    public sealed class GUISkin : ScriptableObject
    {
        public GUIStyle label { get; set; }
        public GUIStyle box { get; set; }
        public GUIStyle button { get; set; }
    }

    public class GUI
    {
        public static Color color { get; set; }
        public static Color backgroundColor { get; set; }
        public static Color contentColor { get; set; }
        public static Matrix4x4 matrix { get; set; }
        public static GUISkin skin { get; set; }
        public static int depth { get; set; }
        public static void Label(Rect position, string text) { }
        public static void Label(Rect position, string text, GUIStyle style) { }
        public static void Label(Rect position, GUIContent content, GUIStyle style) { }
        public static void Box(Rect position, string text) { }
        public static void DrawTexture(Rect position, Texture image) { }
        public static bool Button(Rect position, string text) => false;
    }
}
