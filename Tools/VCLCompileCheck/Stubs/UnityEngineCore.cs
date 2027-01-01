using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace UnityEngine
{
    public enum HideFlags
    {
        None = 0,
        HideInHierarchy = 1,
        HideInInspector = 2,
        DontSaveInEditor = 4,
        NotEditable = 8,
        DontSaveInBuild = 16,
        DontUnloadUnusedAsset = 32,
        DontSave = 52,
        HideAndDontSave = 61
    }

    public enum PrimitiveType
    {
        Sphere,
        Capsule,
        Cylinder,
        Cube,
        Plane,
        Quad
    }

    public enum FullScreenMode
    {
        ExclusiveFullScreen,
        FullScreenWindow,
        MaximizedWindow,
        Windowed
    }

    public enum CursorLockMode
    {
        None,
        Locked,
        Confined
    }

    public enum ShadowQuality
    {
        Disable,
        HardOnly,
        All
    }

    public enum FogMode
    {
        Linear = 1,
        Exponential = 2,
        ExponentialSquared = 3
    }

    public enum TextureFormat
    {
        Alpha8 = 1,
        RGB24 = 3,
        RGBA32 = 4,
        ARGB32 = 5
    }

    public enum RenderTextureFormat
    {
        ARGB32 = 0,
        Depth = 1,
        ARGBHalf = 2,
        Shadowmap = 3,
        Default = 7,
        DefaultHDR = 9,
        ARGBFloat = 11
    }

    public enum FilterMode
    {
        Point,
        Bilinear,
        Trilinear
    }

    public enum TextureWrapMode
    {
        Repeat,
        Clamp,
        Mirror,
        MirrorOnce
    }

    public enum ScaleMode
    {
        StretchToFill,
        ScaleAndCrop,
        ScaleToFit
    }

    public enum CameraType
    {
        Game = 1,
        SceneView = 2,
        Preview = 4,
        VR = 8,
        Reflection = 16
    }

    public enum CameraClearFlags
    {
        Skybox = 1,
        Color = 2,
        SolidColor = 2,
        Depth = 3,
        Nothing = 4
    }

    public enum LightType
    {
        Spot,
        Directional,
        Point,
        Area,
        Rectangle = 3,
        Disc = 4
    }

    public enum LightShadows
    {
        None,
        Hard,
        Soft
    }

    public enum CollisionFlags
    {
        None = 0,
        Sides = 1,
        Above = 2,
        Below = 4
    }

    public enum QueryTriggerInteraction
    {
        UseGlobal,
        Ignore,
        Collide
    }

    public enum WrapMode
    {
        Default = 0,
        Once = 1,
        Loop = 2,
        PingPong = 4,
        ClampForever = 8
    }

    public enum FontStyle
    {
        Normal,
        Bold,
        Italic,
        BoldAndItalic
    }

    public enum TextAnchor
    {
        UpperLeft,
        UpperCenter,
        UpperRight,
        MiddleLeft,
        MiddleCenter,
        MiddleRight,
        LowerLeft,
        LowerCenter,
        LowerRight
    }

    public enum TextAlignment
    {
        Left,
        Center,
        Right
    }

    public enum EventType
    {
        MouseDown = 0,
        MouseUp = 1,
        MouseMove = 2,
        MouseDrag = 3,
        KeyDown = 4,
        KeyUp = 5,
        ScrollWheel = 6,
        Repaint = 7,
        Layout = 8,
        Ignore = 11,
        Used = 12
    }

    public enum ParticleSystemSimulationSpace
    {
        Local,
        World,
        Custom
    }

    public enum ParticleSystemShapeType
    {
        Sphere,
        Hemisphere,
        Cone,
        Box,
        Mesh,
        Circle
    }

    public enum ParticleSystemRenderMode
    {
        Billboard,
        Stretch,
        HorizontalBillboard,
        VerticalBillboard,
        Mesh,
        None
    }

    public enum RuntimeInitializeLoadType
    {
        AfterSceneLoad = 0,
        BeforeSceneLoad = 1,
        AfterAssembliesLoaded = 2,
        BeforeSplashScreen = 3,
        SubsystemRegistration = 4
    }

    public enum Space
    {
        World,
        Self
    }

    public enum FindObjectsSortMode
    {
        None,
        InstanceID
    }

    public enum FindObjectsInactive
    {
        Exclude,
        Include
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DisallowMultipleComponent : Attribute { }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class RequireComponent : Attribute
    {
        public RequireComponent(Type requiredComponent) { }
        public RequireComponent(Type requiredComponent, Type requiredComponent2) { }
        public RequireComponent(Type requiredComponent, Type requiredComponent2, Type requiredComponent3) { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DefaultExecutionOrder : Attribute
    {
        public DefaultExecutionOrder(int order) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RangeAttribute : Attribute
    {
        public RangeAttribute(float min, float max) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class MinAttribute : Attribute
    {
        public MinAttribute(float min) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string header) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute { }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TextAreaAttribute : Attribute
    {
        public TextAreaAttribute() { }
        public TextAreaAttribute(int minLines, int maxLines) { }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute() { }
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType) { }
    }

    public class Object
    {
        public string name { get; set; }
        public HideFlags hideFlags { get; set; }

        public int GetInstanceID() => 0;

        public static implicit operator bool(Object exists) => !ReferenceEquals(exists, null);
        public static bool operator ==(Object x, Object y) => ReferenceEquals(x, y);
        public static bool operator !=(Object x, Object y) => !ReferenceEquals(x, y);
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => base.GetHashCode();

        public static T Instantiate<T>(T original) where T : Object => original;
        public static T Instantiate<T>(T original, Transform parent) where T : Object => original;
        public static T Instantiate<T>(T original, Transform parent, bool instantiateInWorldSpace) where T : Object => original;
        public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation) where T : Object => original;
        public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation, Transform parent) where T : Object => original;

        public static void Destroy(Object obj) { }
        public static void Destroy(Object obj, float t) { }
        public static void DestroyImmediate(Object obj) { }
        public static void DestroyImmediate(Object obj, bool allowDestroyingAssets) { }
        public static void DontDestroyOnLoad(Object target) { }

        public static T FindAnyObjectByType<T>() where T : Object => default;
        public static T FindAnyObjectByType<T>(FindObjectsInactive findObjectsInactive) where T : Object => default;
        public static T FindFirstObjectByType<T>() where T : Object => default;
        public static T FindFirstObjectByType<T>(FindObjectsInactive findObjectsInactive) where T : Object => default;
        public static T[] FindObjectsByType<T>(FindObjectsSortMode sortMode) where T : Object => Array.Empty<T>();
        public static T[] FindObjectsByType<T>(FindObjectsInactive findObjectsInactive, FindObjectsSortMode sortMode) where T : Object => Array.Empty<T>();
        public static T FindObjectOfType<T>() where T : Object => default;
        public static T[] FindObjectsOfType<T>() where T : Object => Array.Empty<T>();
        public static T[] FindObjectsOfType<T>(bool includeInactive) where T : Object => Array.Empty<T>();
    }

    public class Component : Object
    {
        public Transform transform { get; }
        public GameObject gameObject { get; }
        public string tag { get; set; }

        public T GetComponent<T>() => default;
        public Component GetComponent(Type type) => default;
        public T GetComponentInChildren<T>() => default;
        public T GetComponentInChildren<T>(bool includeInactive) => default;
        public T[] GetComponentsInChildren<T>() => Array.Empty<T>();
        public T[] GetComponentsInChildren<T>(bool includeInactive) => Array.Empty<T>();
        public T GetComponentInParent<T>() => default;
        public T GetComponentInParent<T>(bool includeInactive) => default;
        public T[] GetComponents<T>() => Array.Empty<T>();
        public bool TryGetComponent<T>(out T component) { component = default; return false; }
        public bool CompareTag(string tag) => false;
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
        public bool isActiveAndEnabled => enabled;
    }

    public class Coroutine { }
    public class YieldInstruction { }
    public sealed class WaitForSeconds : YieldInstruction
    {
        public WaitForSeconds(float seconds) { }
    }
    public sealed class WaitForEndOfFrame : YieldInstruction { }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) => null;
        public Coroutine StartCoroutine(string methodName) => null;
        public void StopCoroutine(Coroutine routine) { }
        public void StopCoroutine(IEnumerator routine) { }
        public void StopAllCoroutines() { }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new T();
    }

    public sealed class GameObject : Object
    {
        public int layer { get; set; }
        public string tag { get; set; }
        public Scene scene { get; }
        public Transform transform { get; }
        public bool activeSelf { get; }
        public bool activeInHierarchy { get; }

        public GameObject() { }
        public GameObject(string name) { this.name = name; }
        public GameObject(string name, params Type[] components) { this.name = name; }

        public void SetActive(bool value) { }
        public T AddComponent<T>() where T : Component => default;
        public Component AddComponent(Type componentType) => default;
        public T GetComponent<T>() => default;
        public Component GetComponent(Type type) => default;
        public T GetComponentInChildren<T>() => default;
        public T GetComponentInChildren<T>(bool includeInactive) => default;
        public T[] GetComponentsInChildren<T>() => Array.Empty<T>();
        public T[] GetComponentsInChildren<T>(bool includeInactive) => Array.Empty<T>();
        public T GetComponentInParent<T>() => default;
        public T[] GetComponents<T>() => Array.Empty<T>();
        public bool TryGetComponent<T>(out T component) { component = default; return false; }
        public bool CompareTag(string tag) => false;

        public static GameObject CreatePrimitive(PrimitiveType type) => new GameObject(type.ToString());
        public static GameObject Find(string name) => null;
    }

    public class Transform : Component, IEnumerable
    {
        public Transform parent { get; set; }
        public int childCount { get; }
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Quaternion rotation { get; set; }
        public Quaternion localRotation { get; set; }
        public Vector3 eulerAngles { get; set; }
        public Vector3 localEulerAngles { get; set; }
        public Vector3 localScale { get; set; } = Vector3.one;
        public Vector3 lossyScale { get; } = Vector3.one;
        public Vector3 forward { get; set; } = Vector3.forward;
        public Vector3 up { get; set; } = Vector3.up;
        public Vector3 right { get; set; } = Vector3.right;
        public Matrix4x4 localToWorldMatrix { get; } = Matrix4x4.identity;
        public Matrix4x4 worldToLocalMatrix { get; } = Matrix4x4.identity;

        public void SetParent(Transform p) { parent = p; }
        public void SetParent(Transform p, bool worldPositionStays) { parent = p; }
        public void SetPositionAndRotation(Vector3 pos, Quaternion rot) { position = pos; rotation = rot; }
        public void SetLocalPositionAndRotation(Vector3 pos, Quaternion rot) { localPosition = pos; localRotation = rot; }
        public void LookAt(Vector3 worldPosition) { }
        public void LookAt(Transform target) { }
        public void LookAt(Vector3 worldPosition, Vector3 worldUp) { }
        public void Rotate(Vector3 eulers) { }
        public void Rotate(float xAngle, float yAngle, float zAngle) { }
        public void Rotate(Vector3 axis, float angle) { }
        public void Rotate(Vector3 axis, float angle, Space relativeTo) { }
        public void RotateAround(Vector3 point, Vector3 axis, float angle) { }
        public Vector3 TransformPoint(Vector3 pos) => pos;
        public Vector3 InverseTransformPoint(Vector3 pos) => pos;
        public Vector3 TransformDirection(Vector3 dir) => dir;
        public Vector3 InverseTransformDirection(Vector3 dir) => dir;
        public Transform GetChild(int index) => null;
        public Transform Find(string n) => null;
        public bool IsChildOf(Transform parent) => false;
        public void SetAsLastSibling() { }
        public void SetAsFirstSibling() { }
        public IEnumerator GetEnumerator() { yield break; }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 anchoredPosition { get; set; }
        public Vector2 sizeDelta { get; set; }
        public Vector2 pivot { get; set; }
        public Vector2 offsetMin { get; set; }
        public Vector2 offsetMax { get; set; }
        public Rect rect { get; }
    }

    public struct Vector2
    {
        public float x;
        public float y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0f, 0f);
        public static Vector2 one => new Vector2(1f, 1f);
        public static Vector2 up => new Vector2(0f, 1f);
        public static Vector2 down => new Vector2(0f, -1f);
        public static Vector2 left => new Vector2(-1f, 0f);
        public static Vector2 right => new Vector2(1f, 0f);
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector2 normalized => magnitude > 1e-5f ? this / magnitude : zero;
        public static Vector2 ClampMagnitude(Vector2 v, float maxLength) => v.magnitude > maxLength ? v.normalized * maxLength : v;
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(float d, Vector2 a) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator /(Vector2 a, float d) => new Vector2(a.x / d, a.y / d);
        public static bool operator ==(Vector2 lhs, Vector2 rhs) => (lhs - rhs).sqrMagnitude < 9.99999944E-11f;
        public static bool operator !=(Vector2 lhs, Vector2 rhs) => !(lhs == rhs);
        public override bool Equals(object other) => other is Vector2 v && x == v.x && y == v.y;
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2);
    }

    public struct Vector2Int : IEquatable<Vector2Int>
    {
        public int x;
        public int y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
        public static Vector2Int zero => new Vector2Int(0, 0);
        public bool Equals(Vector2Int other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is Vector2Int other && Equals(other);
        public override int GetHashCode() => (x * 397) ^ y;
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.Equals(b);
        public static bool operator !=(Vector2Int a, Vector2Int b) => !a.Equals(b);
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) : this(x, y, 0f) { }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public static Vector3 left => new Vector3(-1f, 0f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 back => new Vector3(0f, 0f, -1f);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector3 normalized => magnitude > 1e-5f ? this / magnitude : zero;
        public static Vector3 ClampMagnitude(Vector3 v, float maxLength) => v.magnitude > maxLength ? v.normalized * maxLength : v;
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
        public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta) => target;
        public static Vector3 ProjectOnPlane(Vector3 vector, Vector3 planeNormal) => vector;
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public static bool operator ==(Vector3 lhs, Vector3 rhs) => (lhs - rhs).sqrMagnitude < 9.99999944E-11f;
        public static bool operator !=(Vector3 lhs, Vector3 rhs) => !(lhs == rhs);
        public override bool Equals(object other) => other is Vector3 v && x == v.x && y == v.y && z == v.z;
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2);
    }

    public struct Vector4
    {
        public float x;
        public float y;
        public float z;
        public float w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 zero => new Vector4(0f, 0f, 0f, 0f);
    }

    public struct Quaternion
    {
        public float x;
        public float y;
        public float z;
        public float w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);
        public Vector3 eulerAngles => Vector3.zero;
        public static Quaternion Euler(float x, float y, float z) => identity;
        public static Quaternion Euler(Vector3 euler) => identity;
        public static Quaternion FromToRotation(Vector3 fromDirection, Vector3 toDirection) => identity;
        public static Quaternion Inverse(Quaternion rotation) => identity;
        public static Quaternion LookRotation(Vector3 forward) => identity;
        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards) => identity;
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => b;
        public static Quaternion AngleAxis(float angle, Vector3 axis) => identity;
        public static Quaternion operator *(Quaternion lhs, Quaternion rhs) => identity;
        public static Vector3 operator *(Quaternion rotation, Vector3 point) => point;
    }

    public struct Matrix4x4
    {
        public float m00, m01, m02, m03;
        public float m10, m11, m12, m13;
        public float m20, m21, m22, m23;
        public float m30, m31, m32, m33;
        public static Matrix4x4 identity => new Matrix4x4 { m00 = 1f, m11 = 1f, m22 = 1f, m33 = 1f };
        public static Matrix4x4 Scale(Vector3 v) => identity;
        public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) => identity;
        public Matrix4x4 inverse => identity;
        public Vector3 MultiplyPoint(Vector3 point) => point;
        public Vector3 MultiplyPoint3x4(Vector3 point) => point;
        public Vector3 MultiplyVector(Vector3 vector) => vector;
        public static Matrix4x4 operator *(Matrix4x4 lhs, Matrix4x4 rhs) => identity;
    }

    public struct Color
    {
        public float r;
        public float g;
        public float b;
        public float a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color(float r, float g, float b) : this(r, g, b, 1f) { }
        public static Color white => new Color(1f, 1f, 1f, 1f);
        public static Color black => new Color(0f, 0f, 0f, 1f);
        public static Color red => new Color(1f, 0f, 0f, 1f);
        public static Color green => new Color(0f, 1f, 0f, 1f);
        public static Color blue => new Color(0f, 0f, 1f, 1f);
        public static Color clear => new Color(0f, 0f, 0f, 0f);
        public static Color Lerp(Color a, Color b, float t) => b;
    }

    public struct Rect : IEquatable<Rect>
    {
        public float x;
        public float y;
        public float width;
        public float height;
        public float xMin => x;
        public float yMin => y;
        public float xMax => x + width;
        public float yMax => y + height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public bool Contains(Vector2 point) => point.x >= x && point.x <= x + width && point.y >= y && point.y <= y + height;
        public bool Equals(Rect other) => x == other.x && y == other.y && width == other.width && height == other.height;
        public override bool Equals(object obj) => obj is Rect other && Equals(other);
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() ^ width.GetHashCode() ^ height.GetHashCode();
        public static bool operator ==(Rect lhs, Rect rhs) => lhs.Equals(rhs);
        public static bool operator !=(Rect lhs, Rect rhs) => !lhs.Equals(rhs);
    }

    public static class RectTransformUtility
    {
        public static bool ScreenPointToLocalPointInRectangle(RectTransform rect, Vector2 screenPoint, Camera cam, out Vector2 localPoint)
        {
            localPoint = Vector2.zero;
            return true;
        }
    }

    public struct Bounds
    {
        public Vector3 center { get; set; }
        public Vector3 size { get; set; }
        public Vector3 extents => size * 0.5f;
        public Vector3 min => center - extents;
        public Vector3 max => center + extents;
        public Bounds(Vector3 center, Vector3 size) { this.center = center; this.size = size; }
        public void Encapsulate(Bounds bounds) { }
        public void Encapsulate(Vector3 point) { }
    }

    public struct Ray
    {
        public Vector3 origin { get; set; }
        public Vector3 direction { get; set; }
        public Ray(Vector3 origin, Vector3 direction) { this.origin = origin; this.direction = direction; }
    }

    public struct RaycastHit
    {
        public Collider collider { get; set; }
        public Vector3 point { get; set; }
        public Vector3 normal { get; set; }
        public float distance { get; set; }
        public Transform transform { get; set; }
    }

    public struct LayerMask
    {
        public int value { get; set; }
        public static implicit operator int(LayerMask mask) => mask.value;
        public static implicit operator LayerMask(int intVal) => new LayerMask { value = intVal };
        public static int NameToLayer(string layerName) => 0;
        public static int GetMask(params string[] layerNames) => 0;
    }

    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;
        public static float Abs(float f) => Math.Abs(f);
        public static int Abs(int v) => Math.Abs(v);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        public static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
        public static float Clamp01(float value) => Clamp(value, 0f, 1f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float DeltaAngle(float current, float target) => target - current;
        public static float Exp(float power) => (float)Math.Exp(power);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static float InverseLerp(float a, float b, float value) => Math.Abs(b - a) < 1e-6f ? 0f : Clamp01((value - a) / (b - a));
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpAngle(float a, float b, float t) => Lerp(a, b, t);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float MoveTowards(float current, float target, float maxDelta) => target;
        public static float Repeat(float t, float length) => t;
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static float Sin(float f) => (float)Math.Sin(f);
        public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime) => target;
        public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime, float maxSpeed, float deltaTime) => target;
        public static float SmoothStep(float from, float to, float t) => Lerp(from, to, t);
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Tan(float f) => (float)Math.Tan(f);
    }

    public static class Random
    {
        public static float value => 0.5f;
        public static float Range(float minInclusive, float maxInclusive) => minInclusive;
        public static int Range(int minInclusive, int maxExclusive) => minInclusive;
    }

    public static class Time
    {
        public static float deltaTime { get; set; } = 0.016f;
        public static float fixedDeltaTime { get; set; } = 0.02f;
        public static float fixedTime { get; set; }
        public static int frameCount { get; set; }
        public static float realtimeSinceStartup { get; set; }
        public static float time { get; set; }
        public static float timeScale { get; set; } = 1f;
        public static float unscaledDeltaTime { get; set; } = 0.016f;
        public static float unscaledTime { get; set; }
    }

    public static class SleepTimeout
    {
        public const int NeverSleep = -1;
        public const int SystemSetting = -2;
    }

    public static class Application
    {
        public static string dataPath => string.Empty;
        public static string persistentDataPath => string.Empty;
        public static bool isPlaying => true;
        public static bool isMobilePlatform => false;
        public static bool runInBackground { get; set; }
        public static int targetFrameRate { get; set; }
        public static void Quit() { }
        public static void Quit(int exitCode) { }
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
        public static void LogException(Exception exception) { }
    }

    public static class SystemInfo
    {
        public static GraphicsDeviceType graphicsDeviceType => GraphicsDeviceType.Null;
    }

    public struct Resolution
    {
        public int width { get; set; }
        public int height { get; set; }
    }

    public static class Screen
    {
        public static int width { get; set; } = 1920;
        public static int height { get; set; } = 1080;
        public static Rect safeArea => new Rect(0f, 0f, width, height);
        public static int sleepTimeout { get; set; } = SleepTimeout.SystemSetting;
        public static bool fullScreen { get; set; }
        public static FullScreenMode fullScreenMode { get; set; } = FullScreenMode.FullScreenWindow;
        public static Resolution[] resolutions => Array.Empty<Resolution>();
        public static void SetResolution(int width, int height, bool fullscreen) { }
        public static void SetResolution(int width, int height, FullScreenMode fullscreenMode) { }
    }

    public static class Cursor
    {
        public static CursorLockMode lockState { get; set; }
        public static bool visible { get; set; }
    }

    public static class PlayerPrefs
    {
        public static bool HasKey(string key) => false;
        public static string GetString(string key) => string.Empty;
        public static string GetString(string key, string defaultValue) => defaultValue;
        public static void SetString(string key, string value) { }
        public static void DeleteKey(string key) { }
        public static void Save() { }
    }

    public static class QualitySettings
    {
        public static int vSyncCount { get; set; }
        public static int globalTextureMipmapLimit { get; set; }
        public static float lodBias { get; set; } = 1f;
        public static ShadowQuality shadows { get; set; } = ShadowQuality.All;
        public static float shadowDistance { get; set; } = 40f;
        public static RenderPipelineAsset renderPipeline { get; set; }
        public static int GetQualityLevel() => 2;
        public static void SetQualityLevel(int index, bool applyExpensiveChanges = true) { }
    }

    public static class RenderSettings
    {
        public static Color ambientLight { get; set; }
        public static AmbientMode ambientMode { get; set; }
        public static bool fog { get; set; }
        public static Color fogColor { get; set; }
        public static float fogDensity { get; set; }
        public static FogMode fogMode { get; set; }
        public static Material skybox { get; set; }
    }

    public static class GL
    {
        public static bool invertCulling { get; set; }
        public static Matrix4x4 GetGPUProjectionMatrix(Matrix4x4 proj, bool renderIntoTexture) => proj;
    }

    public static class JsonUtility
    {
        public static string ToJson(object obj) => "{}";
        public static string ToJson(object obj, bool prettyPrint) => "{}";
        public static T FromJson<T>(string json) => default;
        public static void FromJsonOverwrite(string json, object objectToOverwrite) { }
    }

    public static class Resources
    {
        public static T Load<T>(string path) where T : Object => default;
        public static T[] LoadAll<T>(string path) where T : Object => Array.Empty<T>();
    }

    public static class ScreenCapture
    {
        public static void CaptureScreenshot(string filename) { }
    }

    public sealed class Shader : Object
    {
        public static Shader Find(string name) => null;
        public static int PropertyToID(string name) => 0;
        public static void SetGlobalFloat(string name, float value) { }
        public static void SetGlobalFloat(int nameID, float value) { }
        public static void SetGlobalColor(string name, Color value) { }
        public static void SetGlobalColor(int nameID, Color value) { }
        public static void SetGlobalMatrix(string name, Matrix4x4 value) { }
        public static void SetGlobalMatrix(int nameID, Matrix4x4 value) { }
        public static void SetGlobalTexture(string name, Texture value) { }
        public static void SetGlobalTexture(int nameID, Texture value) { }
    }

    public class Texture : Object
    {
        public virtual int width { get; set; }
        public virtual int height { get; set; }
        public FilterMode filterMode { get; set; }
        public TextureWrapMode wrapMode { get; set; }
        public int anisoLevel { get; set; }
    }

    public sealed class Texture2D : Texture
    {
        public static Texture2D whiteTexture => null;
        public Texture2D(int width, int height) { this.width = width; this.height = height; }
        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain) { this.width = width; this.height = height; }
        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain, bool linear) { this.width = width; this.height = height; }
        public void SetPixel(int x, int y, Color color) { }
        public void Apply() { }
        public void ReadPixels(Rect source, int destX, int destY) { }
        public byte[] EncodeToPNG() => Array.Empty<byte>();
    }

    public sealed class RenderTexture : Texture
    {
        public static RenderTexture active { get; set; }
        public bool useMipMap { get; set; }
        public bool autoGenerateMips { get; set; }
        public RenderTexture(int width, int height, int depth) { this.width = width; this.height = height; }
        public RenderTexture(int width, int height, int depth, RenderTextureFormat format) { this.width = width; this.height = height; }
        public bool Create() => true;
        public void Release() { }
        public bool IsCreated() => true;
        public static RenderTexture GetTemporary(int width, int height, int depthBuffer) => new RenderTexture(width, height, depthBuffer);
        public static RenderTexture GetTemporary(int width, int height, int depthBuffer, RenderTextureFormat format) => new RenderTexture(width, height, depthBuffer, format);
        public static void ReleaseTemporary(RenderTexture temp) { }
    }

    public sealed class Sprite : Object
    {
        public Texture2D texture { get; }
        public Rect rect { get; }
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot) => new Sprite();
    }

    public class Material : Object
    {
        public Shader shader { get; set; }
        public Color color { get; set; }
        public int renderQueue { get; set; }
        public Material(Shader shader) { this.shader = shader; }
        public Material(Material source) { if (source != null) shader = source.shader; }
        public bool HasProperty(string name) => false;
        public bool HasProperty(int nameID) => false;
        public void SetTexture(string name, Texture value) { }
        public void SetTexture(int nameID, Texture value) { }
        public Texture GetTexture(string name) => null;
        public Texture GetTexture(int nameID) => null;
        public void SetTextureScale(string name, Vector2 value) { }
        public void SetTextureOffset(string name, Vector2 value) { }
        public void SetFloat(string name, float value) { }
        public void SetFloat(int nameID, float value) { }
        public float GetFloat(string name) => 0f;
        public float GetFloat(int nameID) => 0f;
        public void SetInt(string name, int value) { }
        public void SetInt(int nameID, int value) { }
        public void SetColor(string name, Color value) { }
        public void SetColor(int nameID, Color value) { }
        public Color GetColor(string name) => Color.white;
        public Color GetColor(int nameID) => Color.white;
        public void SetVector(string name, Vector4 value) { }
        public void SetVector(int nameID, Vector4 value) { }
        public void EnableKeyword(string keyword) { }
        public void DisableKeyword(string keyword) { }
    }

    public struct CombineInstance
    {
        public Mesh mesh { get; set; }
        public int subMeshIndex { get; set; }
        public Matrix4x4 transform { get; set; }
    }

    public sealed class Mesh : Object
    {
        public Bounds bounds { get; set; }
        public int vertexCount { get; }
        public int subMeshCount { get; set; }
        public IndexFormat indexFormat { get; set; }
        public Vector3[] vertices { get; set; }
        public Vector3[] normals { get; set; }
        public Vector2[] uv { get; set; }
        public int[] triangles { get; set; }
        public void CombineMeshes(CombineInstance[] combine, bool mergeSubMeshes = true, bool useMatrices = true) { }
        public void RecalculateBounds() { }
        public void RecalculateNormals() { }
    }

    public sealed class MeshFilter : Component
    {
        public Mesh sharedMesh { get; set; }
        public Mesh mesh { get; set; }
    }

    public class Renderer : Component
    {
        public bool enabled { get; set; } = true;
        public Material sharedMaterial { get; set; }
        public Material[] sharedMaterials { get; set; }
        public Material material { get; set; }
        public Bounds bounds { get; }
        public ShadowCastingMode shadowCastingMode { get; set; }
        public bool receiveShadows { get; set; }
    }

    public class MeshRenderer : Renderer { }
    public class SkinnedMeshRenderer : Renderer { }

    public class Camera : Behaviour
    {
        public static Camera main => null;
        public CameraType cameraType { get; set; } = CameraType.Game;
        public float fieldOfView { get; set; } = 60f;
        public float nearClipPlane { get; set; } = 0.05f;
        public float farClipPlane { get; set; } = 1000f;
        public float aspect { get; set; } = 16f / 9f;
        public bool allowMSAA { get; set; }
        public int pixelWidth => Screen.width;
        public int pixelHeight => Screen.height;
        public int cullingMask { get; set; } = -1;
        public RenderTexture targetTexture { get; set; }
        public Matrix4x4 worldToCameraMatrix { get; set; } = Matrix4x4.identity;
        public Matrix4x4 projectionMatrix { get; set; } = Matrix4x4.identity;
        public CameraClearFlags clearFlags { get; set; }
        public Color backgroundColor { get; set; }
        public void CopyFrom(Camera other) { }
        public Matrix4x4 CalculateObliqueMatrix(Vector4 clipPlane) => Matrix4x4.identity;
        public void Render() { }
        public Ray ScreenPointToRay(Vector3 pos) => new Ray(Vector3.zero, Vector3.forward);
        public Vector3 WorldToScreenPoint(Vector3 position) => Vector3.zero;
    }

    public sealed class Light : Behaviour
    {
        public LightType type { get; set; }
        public float intensity { get; set; }
        public float range { get; set; }
        public float spotAngle { get; set; }
        public float innerSpotAngle { get; set; }
        public Color color { get; set; }
        public LightShadows shadows { get; set; }
        public float shadowNearPlane { get; set; }
    }

    public sealed class ReflectionProbe : Behaviour
    {
        public Vector3 size { get; set; }
        public Vector3 center { get; set; }
        public float blendDistance { get; set; }
        public int resolution { get; set; }
        public float intensity { get; set; }
        public int importance { get; set; }
        public bool boxProjection { get; set; }
        public ReflectionProbeMode mode { get; set; }
        public ReflectionProbeRefreshMode refreshMode { get; set; }
    }

    public sealed class ParticleSystem : Component
    {
        public struct MinMaxCurve
        {
            public float constant { get; set; }
            public MinMaxCurve(float constant) { this.constant = constant; }
            public MinMaxCurve(float min, float max) { this.constant = max; }
            public static implicit operator MinMaxCurve(float constant) => new MinMaxCurve(constant);
        }

        public struct MainModule
        {
            public MinMaxCurve startLifetime { get; set; }
            public MinMaxCurve startSpeed { get; set; }
            public MinMaxCurve startSize { get; set; }
            public Color startColor { get; set; }
            public int maxParticles { get; set; }
            public bool loop { get; set; }
            public bool playOnAwake { get; set; }
            public float gravityModifier { get; set; }
            public ParticleSystemSimulationSpace simulationSpace { get; set; }
        }

        public struct EmissionModule
        {
            public bool enabled { get; set; }
            public MinMaxCurve rateOverTime { get; set; }
        }

        public struct ShapeModule
        {
            public bool enabled { get; set; }
            public ParticleSystemShapeType shapeType { get; set; }
            public Vector3 scale { get; set; }
            public Vector3 position { get; set; }
        }

        public struct VelocityOverLifetimeModule
        {
            public bool enabled { get; set; }
            public MinMaxCurve x { get; set; }
            public MinMaxCurve y { get; set; }
            public MinMaxCurve z { get; set; }
            public ParticleSystemSimulationSpace space { get; set; }
        }

        public MainModule main { get; }
        public EmissionModule emission { get; }
        public ShapeModule shape { get; }
        public VelocityOverLifetimeModule velocityOverLifetime { get; }

        public void Play() { }
        public void Play(bool withChildren) { }
        public void Stop() { }
        public void Stop(bool withChildren) { }
        public void Stop(bool withChildren, ParticleSystemStopBehavior stopBehavior) { }
        public void Clear() { }
        public void Emit(int count) { }
    }

    public enum ParticleSystemStopBehavior
    {
        StopEmittingAndClear = 0,
        StopEmitting = 1
    }

    public sealed class ParticleSystemRenderer : Renderer
    {
        public ParticleSystemRenderMode renderMode { get; set; }
        public float lengthScale { get; set; }
        public float velocityScale { get; set; }
    }

    public class Collider : Component
    {
        public bool enabled { get; set; } = true;
        public bool isTrigger { get; set; }
        public Bounds bounds { get; }
    }

    public class BoxCollider : Collider
    {
        public Vector3 center { get; set; }
        public Vector3 size { get; set; }
    }

    public class SphereCollider : Collider
    {
        public Vector3 center { get; set; }
        public float radius { get; set; }
    }

    public class CapsuleCollider : Collider
    {
        public Vector3 center { get; set; }
        public float radius { get; set; }
        public float height { get; set; }
    }

    public class MeshCollider : Collider
    {
        public Mesh sharedMesh { get; set; }
        public bool convex { get; set; }
    }

    public class Rigidbody : Component
    {
        public Vector3 linearVelocity { get; set; }
        public bool isKinematic { get; set; }
        public bool useGravity { get; set; } = true;
        public void AddForce(Vector3 force) { }
    }

    public sealed class CharacterController : Collider
    {
        public float radius { get; set; }
        public float height { get; set; }
        public Vector3 center { get; set; }
        public float stepOffset { get; set; }
        public float skinWidth { get; set; }
        public float slopeLimit { get; set; }
        public float minMoveDistance { get; set; }
        public bool isGrounded { get; }
        public Vector3 velocity { get; }
        public CollisionFlags Move(Vector3 motion) => CollisionFlags.Below;
    }

    public static class Physics
    {
        public static bool Raycast(Vector3 origin, Vector3 direction, float maxDistance = float.PositiveInfinity, int layerMask = -5, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal) => false;
        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance = float.PositiveInfinity, int layerMask = -5, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
        { hitInfo = default; return false; }
        public static bool Raycast(Ray ray, out RaycastHit hitInfo, float maxDistance = float.PositiveInfinity, int layerMask = -5, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
        { hitInfo = default; return false; }
        public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, out RaycastHit hitInfo, float maxDistance = float.PositiveInfinity, int layerMask = -5, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
        { hitInfo = default; return false; }
        public static bool CheckCapsule(Vector3 start, Vector3 end, float radius, int layerMask = -5, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal) => false;
        public static bool CheckSphere(Vector3 position, float radius, int layerMask = -5, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal) => false;
        public static Collider[] OverlapSphere(Vector3 position, float radius, int layerMask = -5, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal) => Array.Empty<Collider>();
        public static bool ComputePenetration(Collider colliderA, Vector3 positionA, Quaternion rotationA, Collider colliderB, Vector3 positionB, Quaternion rotationB, out Vector3 direction, out float distance)
        { direction = Vector3.zero; distance = 0f; return false; }
        public static void SyncTransforms() { }
    }

    public sealed class AnimationClip : Object
    {
        public float length { get; }
        public WrapMode wrapMode { get; set; }
    }

    public sealed class AnimationState
    {
        public string name { get; set; }
        public bool enabled { get; set; }
        public float weight { get; set; }
        public float time { get; set; }
        public float speed { get; set; } = 1f;
        public float length { get; }
        public WrapMode wrapMode { get; set; }
        public int layer { get; set; }
    }

    public sealed class Animation : Behaviour, IEnumerable
    {
        public AnimationState this[string name] => null;
        public AnimationClip GetClip(string name) => null;
        public void AddClip(AnimationClip clip, string newName) { }
        public void CrossFade(string animation) { }
        public void CrossFade(string animation, float fadeLength) { }
        public bool Play() => true;
        public bool Play(string animation) => true;
        public void Stop() { }
        public void Sample() { }
        public IEnumerator GetEnumerator() { yield break; }
    }

    public sealed class AudioClip : Object
    {
        public float length { get; }
        public int frequency { get; }
        public int channels { get; }
    }

    public sealed class AudioListener : Behaviour
    {
        public static float volume { get; set; } = 1f;
        public static bool pause { get; set; }
    }

    public enum AudioRolloffMode
    {
        Logarithmic = 0,
        Linear = 1,
        Custom = 2
    }

    public sealed class AudioSource : Behaviour
    {
        public bool playOnAwake { get; set; }
        public float spatialBlend { get; set; }
        public float minDistance { get; set; } = 1f;
        public float maxDistance { get; set; } = 500f;
        public AudioRolloffMode rolloffMode { get; set; } = AudioRolloffMode.Logarithmic;
        public float dopplerLevel { get; set; } = 1f;
        public AudioClip clip { get; set; }
        public bool loop { get; set; }
        public float volume { get; set; } = 1f;
        public float pitch { get; set; } = 1f;
        public bool mute { get; set; }
        public bool isPlaying { get; }
        public void Play() { }
        public void PlayOneShot(AudioClip clip) { }
        public void PlayOneShot(AudioClip clip, float volumeScale) { }
        public void Stop() { }
        public void Pause() { }
        public void UnPause() { }
        public static void PlayClipAtPoint(AudioClip clip, Vector3 position) { }
        public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume) { }
    }

    public sealed class Font : Object
    {
        public static Font CreateDynamicFontFromOSFont(string fontname, int size) => new Font();
        public static Font CreateDynamicFontFromOSFont(string[] fontnames, int size) => new Font();
    }

    public sealed class TextMesh : Component
    {
        public string text { get; set; }
        public int fontSize { get; set; }
        public float characterSize { get; set; }
        public TextAnchor anchor { get; set; }
        public TextAlignment alignment { get; set; }
        public Color color { get; set; }
        public Font font { get; set; }
    }

    public sealed class GUIStyleState
    {
        public Color textColor { get; set; }
        public Texture2D background { get; set; }
    }

    public sealed class GUIStyle
    {
        public Font font { get; set; }
        public int fontSize { get; set; }
        public FontStyle fontStyle { get; set; }
        public bool wordWrap { get; set; }
        public TextAnchor alignment { get; set; }
        public GUIStyleState normal { get; set; } = new GUIStyleState();
        public GUIStyleState hover { get; set; } = new GUIStyleState();
        public GUIStyleState active { get; set; } = new GUIStyleState();
        public GUIStyle() { }
        public GUIStyle(GUIStyle other) { }
    }

    public sealed class GUISkin : ScriptableObject
    {
        public GUIStyle label { get; set; } = new GUIStyle();
        public GUIStyle box { get; set; } = new GUIStyle();
        public GUIStyle button { get; set; } = new GUIStyle();
    }

    public sealed class GUILayoutOption { }

    public static class GUI
    {
        public static Matrix4x4 matrix { get; set; } = Matrix4x4.identity;
        public static Color color { get; set; } = Color.white;
        public static int depth { get; set; }
        public static bool enabled { get; set; } = true;
        public static GUISkin skin { get; set; } = new GUISkin();

        public static void Label(Rect position, string text) { }
        public static void Label(Rect position, string text, GUIStyle style) { }
        public static void Box(Rect position, string text) { }
        public static void Box(Rect position, string text, GUIStyle style) { }
        public static bool Button(Rect position, string text) => false;
        public static bool Button(Rect position, string text, GUIStyle style) => false;
        public static void DrawTexture(Rect position, Texture image) { }
        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode) { }
        public static float HorizontalSlider(Rect position, float value, float leftValue, float rightValue) => value;
        public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, Rect viewRect) => scrollPosition;
        public static void EndScrollView() { }
    }

    public static class GUILayout
    {
        public static void BeginArea(Rect screenRect) { }
        public static void BeginArea(Rect screenRect, GUIStyle style) { }
        public static void EndArea() { }
        public static void Label(string text, params GUILayoutOption[] options) { }
        public static void Label(string text, GUIStyle style, params GUILayoutOption[] options) { }
        public static bool Button(string text, params GUILayoutOption[] options) => false;
        public static bool Button(string text, GUIStyle style, params GUILayoutOption[] options) => false;
        public static string TextField(string text, params GUILayoutOption[] options) => text;
        public static string TextField(string text, int maxLength, params GUILayoutOption[] options) => text;
        public static GUILayoutOption Height(float height) => new GUILayoutOption();
        public static GUILayoutOption Width(float width) => new GUILayoutOption();
    }

    public sealed class Event
    {
        public static Event current { get; set; } = new Event();
        public Vector2 mousePosition { get; set; }
        public EventType type { get; set; }
    }

    public class Canvas : Behaviour
    {
        public int sortingOrder { get; set; }
        public float scaleFactor { get; set; } = 1f;
        public RenderMode renderMode { get; set; }
        public Camera worldCamera { get; set; }
    }

    public enum RenderMode
    {
        ScreenSpaceOverlay,
        ScreenSpaceCamera,
        WorldSpace
    }

    public sealed class CanvasGroup : Behaviour
    {
        public float alpha { get; set; } = 1f;
        public bool interactable { get; set; } = true;
        public bool blocksRaycasts { get; set; } = true;
    }
}
