#pragma warning disable CS0660, CS0661
using System;

namespace UnityEngine
{
    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => default;
        public static Vector2 one => default;
        public static Vector2 up => default;
        public static Vector2 right => default;
        public float magnitude => 0f;
        public float sqrMagnitude => 0f;
        public Vector2 normalized => default;
        public void Normalize() { }
        public static Vector2 ClampMagnitude(Vector2 vector, float maxLength) => default;
        public static float Dot(Vector2 lhs, Vector2 rhs) => 0f;
        public static float Distance(Vector2 a, Vector2 b) => 0f;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => default;
        public static Vector2 operator +(Vector2 a, Vector2 b) => default;
        public static Vector2 operator -(Vector2 a, Vector2 b) => default;
        public static Vector2 operator -(Vector2 a) => default;
        public static Vector2 operator *(Vector2 a, float d) => default;
        public static Vector2 operator *(float d, Vector2 a) => default;
        public static Vector2 operator /(Vector2 a, float d) => default;
        public static bool operator ==(Vector2 lhs, Vector2 rhs) => true;
        public static bool operator !=(Vector2 lhs, Vector2 rhs) => true;
        public static implicit operator Vector2(Vector3 v) => default;
        public static implicit operator Vector3(Vector2 v) => default;
        public bool Equals(Vector2 other) => true;
    }

    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0f; }
        public static Vector3 zero => default;
        public static Vector3 one => default;
        public static Vector3 up => default;
        public static Vector3 down => default;
        public static Vector3 left => default;
        public static Vector3 right => default;
        public static Vector3 forward => default;
        public static Vector3 back => default;
        public float magnitude => 0f;
        public float sqrMagnitude => 0f;
        public Vector3 normalized => default;
        public void Normalize() { }
        public static float Dot(Vector3 lhs, Vector3 rhs) => 0f;
        public static Vector3 Cross(Vector3 lhs, Vector3 rhs) => default;
        public static float Distance(Vector3 a, Vector3 b) => 0f;
        public static float Angle(Vector3 from, Vector3 to) => 0f;
        public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis) => 0f;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => default;
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => default;
        public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta) => default;
        public static Vector3 RotateTowards(Vector3 current, Vector3 target, float maxRadiansDelta, float maxMagnitudeDelta) => default;
        public static Vector3 Reflect(Vector3 inDirection, Vector3 inNormal) => default;
        public static Vector3 ProjectOnPlane(Vector3 vector, Vector3 planeNormal) => default;
        public static Vector3 ClampMagnitude(Vector3 vector, float maxLength) => default;
        public static Vector3 Scale(Vector3 a, Vector3 b) => default;
        public static Vector3 operator +(Vector3 a, Vector3 b) => default;
        public static Vector3 operator -(Vector3 a, Vector3 b) => default;
        public static Vector3 operator -(Vector3 a) => default;
        public static Vector3 operator *(Vector3 a, float d) => default;
        public static Vector3 operator *(float d, Vector3 a) => default;
        public static Vector3 operator /(Vector3 a, float d) => default;
        public static bool operator ==(Vector3 lhs, Vector3 rhs) => true;
        public static bool operator !=(Vector3 lhs, Vector3 rhs) => true;
        public bool Equals(Vector3 other) => true;
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    }

    public struct Quaternion : IEquatable<Quaternion>
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) : this() { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => default;
        public Vector3 eulerAngles { get; set; }
        public static Quaternion Euler(float x, float y, float z) => default;
        public static Quaternion Euler(Vector3 euler) => default;
        public static Quaternion LookRotation(Vector3 forward) => default;
        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards) => default;
        public static Quaternion RotateTowards(Quaternion from, Quaternion to, float maxDegreesDelta) => default;
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => default;
        public static Quaternion AngleAxis(float angle, Vector3 axis) => default;
        public static float Angle(Quaternion a, Quaternion b) => 0f;
        public static Quaternion operator *(Quaternion lhs, Quaternion rhs) => default;
        public static Vector3 operator *(Quaternion rotation, Vector3 point) => default;
        public static bool operator ==(Quaternion lhs, Quaternion rhs) => true;
        public static bool operator !=(Quaternion lhs, Quaternion rhs) => true;
        public bool Equals(Quaternion other) => true;
    }

    public struct Color : IEquatable<Color>
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1f; }
        public static Color white => default;
        public static Color black => default;
        public static Color red => default;
        public static Color green => default;
        public static Color blue => default;
        public static Color yellow => default;
        public static Color cyan => default;
        public static Color magenta => default;
        public static Color gray => default;
        public static Color grey => default;
        public static Color clear => default;
        public static Color Lerp(Color a, Color b, float t) => default;
        public static Color LerpUnclamped(Color a, Color b, float t) => default;
        public static Color operator +(Color a, Color b) => default;
        public static Color operator -(Color a, Color b) => default;
        public static Color operator *(Color a, Color b) => default;
        public static Color operator *(Color a, float b) => default;
        public static Color operator *(float b, Color a) => default;
        public static Color operator /(Color a, float b) => default;
        public static bool operator ==(Color lhs, Color rhs) => true;
        public static bool operator !=(Color lhs, Color rhs) => true;
        public static implicit operator Vector4(Color c) => default;
        public static implicit operator Color(Vector4 v) => default;
        public bool Equals(Color other) => true;
    }

    public struct Color32 : IEquatable<Color32>
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color32(Color c) => default;
        public static implicit operator Color(Color32 c) => default;
        public bool Equals(Color32 other) => true;
    }

    public struct Rect : IEquatable<Rect>
    {
        public Rect(float x, float y, float width, float height) : this() { }
        public Rect(Vector2 position, Vector2 size) : this() { }
        public float x { get; set; }
        public float y { get; set; }
        public float width { get; set; }
        public float height { get; set; }
        public float xMin { get; set; }
        public float yMin { get; set; }
        public float xMax { get; set; }
        public float yMax { get; set; }
        public Vector2 center { get; set; }
        public Vector2 position { get; set; }
        public Vector2 size { get; set; }
        public bool Contains(Vector2 point) => false;
        public bool Equals(Rect other) => true;
    }

    public struct Matrix4x4
    {
        public static Matrix4x4 identity => default;
        public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) => default;
        public static Matrix4x4 Scale(Vector3 vector) => default;
    }

    public struct Bounds
    {
        public Bounds(Vector3 center, Vector3 size) : this() { }
        public Vector3 center { get; set; }
        public Vector3 size { get; set; }
        public Vector3 extents { get; set; }
        public Vector3 min { get; set; }
        public Vector3 max { get; set; }
        public bool Contains(Vector3 point) => false;
        public Vector3 ClosestPoint(Vector3 point) => default;
    }

    public struct Ray
    {
        public Ray(Vector3 origin, Vector3 direction) : this() { }
        public Vector3 origin { get; set; }
        public Vector3 direction { get; set; }
        public Vector3 GetPoint(float distance) => default;
    }

    public struct Plane
    {
        public Plane(Vector3 inNormal, Vector3 inPoint) : this() { }
        public Plane(Vector3 inNormal, float d) : this() { }
        public Vector3 normal { get; set; }
        public float distance { get; set; }
        public bool Raycast(Ray ray, out float enter) { enter = 0f; return false; }
        public float GetDistanceToPoint(Vector3 point) => 0f;
    }

    public struct Mathf
    {
        public const float PI = 3.14159274F;
        public const float Infinity = float.PositiveInfinity;
        public const float Deg2Rad = 0.0174532924F;
        public const float Rad2Deg = 57.29578F;
        public static readonly float Epsilon;
        public static float Sin(float f) => 0f;
        public static float Cos(float f) => 0f;
        public static float Tan(float f) => 0f;
        public static float Atan2(float y, float x) => 0f;
        public static float Sqrt(float f) => 0f;
        public static float Abs(float f) => 0f;
        public static int Abs(int value) => 0;
        public static float Min(float a, float b) => 0f;
        public static float Min(params float[] values) => 0f;
        public static int Min(int a, int b) => 0;
        public static int Min(params int[] values) => 0;
        public static float Max(float a, float b) => 0f;
        public static float Max(params float[] values) => 0f;
        public static int Max(int a, int b) => 0;
        public static int Max(params int[] values) => 0;
        public static float Pow(float f, float p) => 0f;
        public static float Exp(float power) => 0f;
        public static float Log(float f) => 0f;
        public static float Ceil(float f) => 0f;
        public static float Floor(float f) => 0f;
        public static float Round(float f) => 0f;
        public static int CeilToInt(float f) => 0;
        public static int FloorToInt(float f) => 0;
        public static int RoundToInt(float f) => 0;
        public static float Sign(float f) => 0f;
        public static float Clamp(float value, float min, float max) => 0f;
        public static int Clamp(int value, int min, int max) => 0;
        public static float Clamp01(float value) => 0f;
        public static float Lerp(float a, float b, float t) => 0f;
        public static float LerpUnclamped(float a, float b, float t) => 0f;
        public static float InverseLerp(float a, float b, float value) => 0f;
        public static float MoveTowards(float current, float target, float maxDelta) => 0f;
        public static float SmoothStep(float from, float to, float t) => 0f;
        public static float Repeat(float t, float length) => 0f;
        public static float PingPong(float t, float length) => 0f;
        public static float DeltaAngle(float current, float target) => 0f;
        public static float PerlinNoise(float x, float y) => 0f;
        public static bool Approximately(float a, float b) => false;
    }
}
