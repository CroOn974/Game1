using UnityEngine;

namespace Greffe.Combat
{
    /// <summary>Anime un effet procédural : interpolation d'échelle + fondu, puis destruction.</summary>
    public class GreffeFxAnimator : MonoBehaviour
    {
        private float _duration = 0.3f;
        private float _time;
        private Vector3 _fromScale;
        private Vector3 _toScale;
        private Color _color;
        private Renderer _renderer;
        private MaterialPropertyBlock _block;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public void Play(float duration, Vector3 fromScale, Vector3 toScale, Color color)
        {
            _duration = Mathf.Max(0.01f, duration);
            _fromScale = fromScale;
            _toScale = toScale;
            _color = color;
            _time = 0f;
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
            transform.localScale = fromScale;
            Apply(0f);
        }

        private void Update()
        {
            _time += Time.deltaTime; // temps « de jeu » : le bullet-time ralentit aussi les effets
            float t = Mathf.Clamp01(_time / _duration);
            Apply(t);
            if (t >= 1f) Destroy(gameObject);
        }

        private void Apply(float t)
        {
            float eased = 1f - (1f - t) * (1f - t);
            transform.localScale = Vector3.LerpUnclamped(_fromScale, _toScale, eased);
            if (_renderer == null) return;
            Color c = _color;
            c.a = _color.a * (1f - t);
            _renderer.GetPropertyBlock(_block);
            _block.SetColor(ColorId, c);
            _block.SetColor(BaseColorId, c);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
