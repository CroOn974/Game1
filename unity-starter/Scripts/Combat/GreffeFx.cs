using System.Collections.Generic;
using UnityEngine;

namespace Greffe.Combat
{
    /// <summary>
    /// Effets visuels procéduraux de la greybox (aucun asset requis) : explosions, ondes de choc, arcs électriques,
    /// étincelles.
    /// À remplacer par des VFX Graph / Particle Systems en production : il suffit de garder les mêmes appels.
    /// Le shader « Sprites/Default » est toujours inclus dans les builds et fonctionne en URP comme en Built-in.
    /// </summary>
    public static class GreffeFx
    {
        private static readonly Dictionary<int, Material> s_materials = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> s_litMaterials = new Dictionary<int, Material>();

        /// <summary>Matériau non éclairé et transparent, mis en cache par couleur.</summary>
        public static Material GetMaterial(Color color)
        {
            Color32 c = color;
            int key = (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
            if (s_materials.TryGetValue(key, out Material m) && m != null) return m;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(shader) { color = color, name = "GreffeFx_" + key.ToString("X8") };
            s_materials[key] = m;
            return m;
        }

        /// <summary>
        /// Matériau ÉCLAIRÉ opaque (corps des châssis), mis en cache par couleur.
        /// URP Lit si le projet est en URP, sinon Standard (Built-in), sinon non éclairé.
        /// </summary>
        public static Material GetLitMaterial(Color color)
        {
            Color32 c = color;
            int key = (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
            if (s_litMaterials.TryGetValue(key, out Material m) && m != null) return m;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return GetMaterial(color);
            m = new Material(shader) { name = "GreffeLit_" + key.ToString("X8") };
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
            s_litMaterials[key] = m;
            return m;
        }

        /// <summary>Primitive sans collider (les effets ne doivent jamais bloquer la physique).</summary>
        public static GameObject CreateVisual(PrimitiveType type, string name, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false; // Destroy n'agit qu'en fin d'image : sans ça, l'effet bloquerait les déplacements de cette image
                Object.Destroy(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = GetMaterial(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>Boule de feu qui gonfle puis s'efface.</summary>
        public static void Explosion(Vector3 position, float radius, Color color)
        {
            GameObject go = CreateVisual(PrimitiveType.Sphere, "FX_Explosion", color);
            go.transform.position = position + Vector3.up * 0.5f;
            GreffeFxAnimator anim = go.AddComponent<GreffeFxAnimator>();
            anim.Play(0.35f, Vector3.one * radius * 0.4f, Vector3.one * radius * 2f, color);
        }

        /// <summary>Anneau plat qui s'étend au sol (onde de givre, onde de greffe...).</summary>
        public static void Shockwave(Vector3 position, float radius, Color color)
        {
            GameObject go = CreateVisual(PrimitiveType.Cylinder, "FX_Shockwave", color);
            go.transform.position = new Vector3(position.x, 0.05f, position.z);
            GreffeFxAnimator anim = go.AddComponent<GreffeFxAnimator>();
            anim.Play(0.4f, new Vector3(0.5f, 0.02f, 0.5f), new Vector3(radius * 2f, 0.02f, radius * 2f), color);
        }

        /// <summary>
        /// Gerbe d'étincelles : petits éclats qui filent dans <paramref name="direction"/> (± <paramref name="spreadDeg"/>),
        /// retombent, ricochent et s'éteignent. Sert à rendre visibles les coups de foreuse et les impacts.
        /// </summary>
        public static void Sparks(Vector3 position, Vector3 direction, int count, Color color, float spreadDeg = 45f, float speed = 6f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
            direction.Normalize();
            for (int i = 0; i < count; i++)
            {
                GameObject go = CreateVisual(PrimitiveType.Cube, "FX_Spark", color);
                go.transform.position = position;
                go.transform.rotation = Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), 0f);
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-spreadDeg, spreadDeg), 0f) * direction;
                dir.y = Random.Range(0.15f, 0.7f);
                float size = Random.Range(0.06f, 0.11f);
                GreffeFxAnimator anim = go.AddComponent<GreffeFxAnimator>();
                anim.Play(Random.Range(0.18f, 0.32f), Vector3.one * size, Vector3.one * (size * 0.35f), color);
                anim.SetVelocity(dir.normalized * (speed * Random.Range(0.6f, 1.15f)), 16f);
            }
        }

        /// <summary>Arc électrique en zigzag entre deux points.</summary>
        public static void Lightning(Vector3 from, Vector3 to, Color color)
        {
            GameObject go = new GameObject("FX_Lightning");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = GetMaterial(Color.white);
            lr.startColor = color;
            lr.endColor = color;
            lr.widthMultiplier = 0.09f;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            const int segments = 7;
            lr.positionCount = segments + 1;
            Vector3 side = Vector3.Cross((to - from).normalized, Vector3.up);
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Vector3.Lerp(from, to, t);
                if (i > 0 && i < segments) p += side * Random.Range(-0.35f, 0.35f) + Vector3.up * Random.Range(-0.15f, 0.15f);
                lr.SetPosition(i, p);
            }
            Object.Destroy(go, 0.14f);
        }

        // Le cache doit être vidé si le « Domain Reload » est désactivé (matériaux détruits entre deux sessions).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_materials.Clear();
            s_litMaterials.Clear();
        }
    }
}
