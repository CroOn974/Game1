using UnityEngine;
using Greffe.Combat;

namespace Greffe.Hosts
{
    /// <summary>
    /// Fabrique de châssis « greybox » : construit un hôte complet et jouable à partir d'un simple HostArchetypeSO
    /// (capsule de collision, HostVessel, IA, silhouette en primitives, télégraphe d'attaque, anneau de statut).
    /// Aucun prefab ni modèle 3D requis : idéal pour itérer sur le game feel. En production, remplacez simplement
    /// les primitives par un modèle (ou créez des prefabs à la main) : la logique ne dépend que de HostVessel.
    /// </summary>
    public static class HostFactory
    {
        public static HostVessel Create(HostArchetypeSO archetype, Vector3 position, Quaternion rotation, bool elite = false)
        {
            if (archetype == null)
            {
                Debug.LogWarning("[GREFFE] HostFactory.Create : archétype manquant.");
                return null;
            }

            GameObject root = new GameObject(archetype.chassisName + (elite ? " (élite)" : ""));
            root.SetActive(false); // Awake/OnEnable seront appelés à l'activation, une fois tout configuré
            root.transform.SetPositionAndRotation(new Vector3(position.x, 0f, position.z), rotation);

            float r = Mathf.Max(0.2f, archetype.collisionRadius);
            float h = HeightFor(archetype.greyboxShape, r);

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.radius = r;
            cc.height = Mathf.Max(h, r * 2f + 0.01f);
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = Mathf.Min(0.3f, cc.height * 0.3f);
            cc.skinWidth = Mathf.Max(0.02f, r * 0.1f);
            cc.minMoveDistance = 0f;

            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            HostVisuals visuals = root.AddComponent<HostVisuals>();
            BuildSilhouette(archetype, visual, r, h, visuals);

            Transform socket = new GameObject("CoreSocket").transform;
            socket.SetParent(root.transform, false);
            socket.localPosition = new Vector3(0f, h * 0.85f, -r * 0.15f);

            Transform muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0f, Mathf.Min(0.75f, h * 0.65f), r + 0.3f);

            HostVessel vessel = root.AddComponent<HostVessel>();
            vessel.archetype = archetype;
            vessel.coreSocket = socket;
            vessel.weaponMuzzle = muzzle;
            vessel.visualRoot = visual;
            if (!archetype.isFixture) root.AddComponent<AIHostDriver>();

            root.SetActive(true);
            if (elite) vessel.MakeElite();
            return vessel;
        }

        private static float HeightFor(HostGreyboxShape shape, float r)
        {
            switch (shape)
            {
                case HostGreyboxShape.Crossbow: return 1.4f;
                case HostGreyboxShape.Anvil: return 1.6f;
                case HostGreyboxShape.Flayer: return 1.2f;
                case HostGreyboxShape.RailTurret: return 1.2f;
                case HostGreyboxShape.Press: return 2.2f;
                default: return 1.1f;
            }
        }

        private static void BuildSilhouette(HostArchetypeSO a, Transform parent, float r, float h, HostVisuals visuals)
        {
            Color body = a.bodyColor;
            Color trim = a.trimColor;
            switch (a.greyboxShape)
            {
                case HostGreyboxShape.Drill:
                {
                    visuals.AddBody(Part(parent, PrimitiveType.Capsule, body, new Vector3(0f, h * 0.5f, 0f), new Vector3(r * 2f, h * 0.5f, r * 2f)));
                    Renderer bit = Part(parent, PrimitiveType.Cylinder, trim, new Vector3(0f, h * 0.45f, r * 1.25f), new Vector3(r * 0.8f, r * 0.55f, r * 0.8f), new Vector3(90f, 0f, 0f));
                    visuals.AddTrim(bit);
                    visuals.SetWeaponPart(bit.transform); // la mèche vibre pendant les coups
                    break;
                }

                case HostGreyboxShape.Crossbow:
                    visuals.AddBody(Part(parent, PrimitiveType.Cylinder, body, new Vector3(0f, h * 0.5f, 0f), new Vector3(r * 1.6f, h * 0.5f, r * 1.6f)));
                    visuals.AddTrim(Part(parent, PrimitiveType.Cube, trim, new Vector3(0f, h * 0.72f, r * 0.9f), new Vector3(r * 3.4f, 0.12f, 0.16f)));
                    visuals.AddTrim(Part(parent, PrimitiveType.Cube, trim, new Vector3(0f, h * 0.72f, r * 0.8f), new Vector3(0.12f, 0.12f, r * 1.8f)));
                    break;

                case HostGreyboxShape.Anvil:
                    visuals.AddBody(Part(parent, PrimitiveType.Cube, body, new Vector3(0f, h * 0.4f, -r * 0.05f), new Vector3(r * 2.1f, h * 0.8f, r * 1.9f)));
                    // Bouclier frontal : bien visible, il indique de quel côté NE PAS frapper.
                    visuals.AddTrim(Part(parent, PrimitiveType.Cube, trim, new Vector3(0f, h * 0.45f, r * 1.02f), new Vector3(r * 2.5f, h * 0.85f, 0.2f)));
                    break;

                case HostGreyboxShape.Flayer:
                    visuals.AddBody(Part(parent, PrimitiveType.Capsule, body, new Vector3(0f, h * 0.5f, 0f), new Vector3(r * 1.7f, h * 0.5f, r * 2.1f)));
                    visuals.AddTrim(Part(parent, PrimitiveType.Cube, trim, new Vector3(r * 1.1f, h * 0.5f, r * 0.4f), new Vector3(0.08f, 0.1f, r * 2.4f), new Vector3(0f, 18f, 0f)));
                    visuals.AddTrim(Part(parent, PrimitiveType.Cube, trim, new Vector3(-r * 1.1f, h * 0.5f, r * 0.4f), new Vector3(0.08f, 0.1f, r * 2.4f), new Vector3(0f, -18f, 0f)));
                    break;

                case HostGreyboxShape.RailTurret:
                    visuals.AddBody(Part(parent, PrimitiveType.Cube, body, new Vector3(0f, h * 0.25f, 0f), new Vector3(r * 2.8f, h * 0.5f, r * 2.4f)));
                    visuals.AddBody(Part(parent, PrimitiveType.Cylinder, body, new Vector3(0f, h * 0.62f, 0f), new Vector3(r * 2f, h * 0.18f, r * 2f)));
                    visuals.AddTrim(Part(parent, PrimitiveType.Cube, trim, new Vector3(0f, h * 0.66f, r * 1.3f), new Vector3(0.2f, 0.2f, r * 2.6f)));
                    break;

                case HostGreyboxShape.Press:
                    visuals.AddBody(Part(parent, PrimitiveType.Cube, body, new Vector3(0f, h * 0.2f, 0f), new Vector3(r * 2.9f, h * 0.4f, r * 2.1f)));
                    visuals.AddBody(Part(parent, PrimitiveType.Cylinder, body, new Vector3(0f, h * 0.62f, 0f), new Vector3(r * 0.6f, h * 0.22f, r * 0.6f)));
                    visuals.AddTrim(Part(parent, PrimitiveType.Cube, trim, new Vector3(0f, h * 0.92f, r * 0.55f), new Vector3(r * 3.2f, 0.25f, r * 1.9f)));
                    break;
            }

            // Thorax : là où se loge le Parasite. Il s'illumine quand le châssis devient greffable.
            Renderer thorax = Part(parent, PrimitiveType.Sphere, new Color(0.15f, 0.1f, 0.1f), new Vector3(0f, h * 0.85f, -r * 0.15f), Vector3.one * (r * 0.75f), Vector3.zero, false);
            visuals.SetThorax(thorax);

            // Anneau de statut au sol : rouge = possédé par le joueur, cyan = cible verrouillée.
            Renderer ring = Part(parent, PrimitiveType.Cylinder, Color.white, new Vector3(0f, 0.03f, 0f), new Vector3(r * 2.7f, 0.01f, r * 2.7f), Vector3.zero, false);
            visuals.SetStatusRing(ring);

            // Télégraphe d'attaque de l'IA (zone rouge au sol pendant la préparation).
            visuals.SetTelegraph(BuildTelegraph(a, parent, r));
        }

        private static Renderer BuildTelegraph(HostArchetypeSO a, Transform parent, float r)
        {
            Color c = new Color(1f, 0.2f, 0.15f, 0.35f);
            switch (a.attackStyle)
            {
                case HostAttackStyle.Slam:
                {
                    float radius = a.slamRadius;
                    return Part(parent, PrimitiveType.Cylinder, c, new Vector3(0f, 0.02f, r + a.slamForwardOffset), new Vector3(radius * 2f, 0.005f, radius * 2f), Vector3.zero, false);
                }
                case HostAttackStyle.Dash:
                {
                    float length = a.aiDashSpeed * a.aiDashDuration + r;
                    return Part(parent, PrimitiveType.Cube, c, new Vector3(0f, 0.02f, length * 0.5f), new Vector3(r * 1.6f, 0.005f, length), Vector3.zero, false);
                }
                case HostAttackStyle.Projectile:
                    return Part(parent, PrimitiveType.Cube, c, new Vector3(0f, 0.02f, r + 4f), new Vector3(0.15f, 0.005f, 8f), Vector3.zero, false);
                default:
                {
                    float reach = a.aiAttackReach + 0.25f;
                    return Part(parent, PrimitiveType.Cylinder, c, new Vector3(0f, 0.02f, r + reach * 0.5f), new Vector3(reach * 2f, 0.005f, reach * 2f), Vector3.zero, false);
                }
            }
        }

        private static Renderer Part(Transform parent, PrimitiveType type, Color color, Vector3 localPosition, Vector3 localScale)
        {
            return Part(parent, type, color, localPosition, localScale, Vector3.zero, true);
        }

        private static Renderer Part(Transform parent, PrimitiveType type, Color color, Vector3 localPosition, Vector3 localScale, Vector3 localEuler)
        {
            return Part(parent, type, color, localPosition, localScale, localEuler, true);
        }

        private static Renderer Part(Transform parent, PrimitiveType type, Color color, Vector3 localPosition, Vector3 localScale, Vector3 localEuler, bool lit)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = type.ToString();
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            Renderer rend = go.GetComponent<Renderer>();
            rend.sharedMaterial = lit ? GreffeFx.GetLitMaterial(color) : GreffeFx.GetMaterial(color);
            if (!lit)
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            return rend;
        }
    }
}
