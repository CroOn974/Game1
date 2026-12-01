using UnityEngine;
using Greffe.Core;

namespace Greffe.Combat
{
    /// <summary>
    /// Zone de dégâts au sol (flaque de métal en fusion du Porteur d'Enclume).
    /// Inflige des dégâts 4 fois par seconde au camp adverse, puis s'éteint en fondu.
    /// </summary>
    public class HazardZone : MonoBehaviour
    {
        public Team team = Team.Player;
        public float radius = 3.25f;
        public float damagePerSecond = 30f;
        public float duration = 3.5f;

        private const float TickInterval = 0.25f;
        private float _time;
        private float _tickTimer;
        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private Color _color;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static HazardZone Spawn(Vector3 position, float radius, float dps, float duration, Team team, Color color)
        {
            GameObject go = GreffeFx.CreateVisual(PrimitiveType.Cylinder, "HazardZone", color);
            go.transform.position = new Vector3(position.x, 0.03f, position.z);
            go.transform.localScale = new Vector3(radius * 2f, 0.015f, radius * 2f);
            HazardZone z = go.AddComponent<HazardZone>();
            z.radius = radius;
            z.damagePerSecond = dps;
            z.duration = duration;
            z.team = team;
            z._color = color;
            return z;
        }

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
            _color = new Color(1f, 0.45f, 0.1f, 0.55f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;
            _tickTimer -= dt;
            if (_tickTimer <= 0f)
            {
                _tickTimer += TickInterval;
                CombatUtils.DamageRadius(transform.position, radius, damagePerSecond * TickInterval, team, null, true,
                                         "Englouti par le métal en fusion.");
            }
            if (_renderer != null)
            {
                Color c = _color;
                float remaining = Mathf.Clamp01((duration - _time) / 0.6f);
                c.a = _color.a * remaining * (0.8f + 0.2f * Mathf.Sin(_time * 12f));
                _renderer.GetPropertyBlock(_block);
                _block.SetColor(ColorId, c);
                _block.SetColor(BaseColorId, c);
                _renderer.SetPropertyBlock(_block);
            }
            if (_time >= duration) Destroy(gameObject);
        }
    }
}
