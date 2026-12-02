using System.Collections.Generic;
using UnityEngine;
using Greffe.Core;
using Greffe.Hosts;
using Greffe.Organs;
using Greffe.Combat;

namespace Greffe.UI
{
    /// <summary>
    /// HUD de prototype en IMGUI (OnGUI) : zéro asset, zéro Canvas, fonctionne avec les deux systèmes d'entrée.
    /// Reprend les informations du HUD web :
    ///  - vague, victimes, greffes ;
    ///  - carte du châssis : intégrité, chaleur (surchauffe critique ≥ 85), synchronisation (organe mûr / doublon) ;
    ///  - Cœur à nu : fluide vital qui s'écoule ;
    ///  - bullet-time : temps restant, cible verrouillée, puissance de la bombe ;
    ///  - 3 emplacements d'organes ; bannières d'annonce ; textes flottants ; pause ; écran de fin.
    /// En production : remplacer par UI Toolkit ou uGUI en gardant les mêmes sources de données.
    /// </summary>
    [DisallowMultipleComponent]
    public class GreffeHUD : MonoBehaviour
    {
        [Tooltip("Barre des commandes en bas de l'écran (disparaît après un délai, revient en pause / à la mort).")]
        public bool showControlsHint = true;
        public float controlsHintDuration = 25f;
        [Tooltip("Hauteur de référence : l'interface est mise à l'échelle par rapport à 1080p.")]
        public float referenceHeight = 1080f;

        private class Popup
        {
            public string text;
            public Vector3 world;
            public Color color;
            public float age;
            public float life;
            public int stack;
        }

        private class Banner
        {
            public string title;
            public string subtitle;
            public Color color;
            public float age;
            public float life;
        }

        private static readonly Color Gold = new Color(0.96f, 0.76f, 0.35f);
        private static readonly Color Cyan = new Color(0.29f, 0.95f, 0.82f);
        private static readonly Color Danger = new Color(1f, 0.23f, 0.23f);
        private static readonly Color Heat = new Color(1f, 0.48f, 0.1f);
        private static readonly Color Volt = new Color(0.72f, 0.64f, 1f);
        private static readonly Color CoreRed = new Color(1f, 0.18f, 0.3f);
        private static readonly Color Panel = new Color(0.05f, 0.04f, 0.04f, 0.72f);
        private static readonly Color Dim = new Color(0.75f, 0.72f, 0.68f);
        private static readonly Color WeaponTint = new Color(1f, 0.83f, 0.54f);

        private readonly List<Popup> _popups = new List<Popup>();
        private Banner _banner;
        private float _elapsed;
        private ParasiteCore _player;
        private WaveDirector _waves;
        private GUIStyle _styleTitle, _styleLabel, _styleSmall, _styleCenter, _styleHuge, _stylePopup, _styleBar, _styleCallToAction;
        private float _scale = 1f;

        private void OnEnable()
        {
            GreffeFeedback.PopupRequested += HandlePopup;
        }

        private void OnDisable()
        {
            GreffeFeedback.PopupRequested -= HandlePopup;
            if (_waves != null)
            {
                _waves.OnWaveStarted -= HandleWaveStarted;
                _waves.OnWaveCleared -= HandleWaveCleared;
            }
            if (_player != null)
            {
                _player.OnOrganAssimilated -= HandleOrganAssimilated;
                _player.OnOrganRecycled -= HandleOrganRecycled;
            }
        }

        private void Start()
        {
            _waves = WaveDirector.Instance;
            if (_waves != null)
            {
                _waves.OnWaveStarted += HandleWaveStarted;
                _waves.OnWaveCleared += HandleWaveCleared;
            }
            _player = ParasiteCore.Instance;
            if (_player != null)
            {
                _player.OnOrganAssimilated += HandleOrganAssimilated;
                _player.OnOrganRecycled += HandleOrganRecycled;
            }
        }

        private void Update()
        {
            if (GreffeTime.Paused) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _elapsed += dt;
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                _popups[i].age += dt;
                if (_popups[i].age >= _popups[i].life) _popups.RemoveAt(i);
            }
            if (_banner != null)
            {
                _banner.age += dt;
                if (_banner.age >= _banner.life) _banner = null;
            }
        }

        // =============================================================================
        // Événements
        // =============================================================================
        private void HandlePopup(string text, Vector3 world, Color color)
        {
            // Dédoublonnage : le même texte au même endroit est rafraîchi au lieu d'être empilé.
            int stack = 0;
            for (int i = 0; i < _popups.Count; i++)
            {
                Popup p = _popups[i];
                if (GreffeBalance.FlatDistance(p.world, world) > 2.5f) continue;
                if (p.text == text && p.age < 0.5f)
                {
                    p.age = 0f;
                    p.world = world;
                    return;
                }
                stack = Mathf.Max(stack, p.stack + 1);
            }
            _popups.Add(new Popup { text = text, world = world, color = color, life = text.Length > 24 ? 1.8f : 1.1f, stack = Mathf.Min(stack, 4) });
            if (_popups.Count > 24) _popups.RemoveAt(0);
        }

        private void HandleWaveStarted(int wave, string line)
        {
            ShowBanner("STRATE 1 — VAGUE " + wave, line, Gold, 2.6f);
        }

        private void HandleWaveCleared(int wave)
        {
            ShowBanner("VAGUE " + wave + " PURGÉE", "Les machines du décor se réarment…", Cyan, 2.6f);
        }

        private void HandleOrganAssimilated(OrganModuleSO organ, OrganModuleSO replaced)
        {
            string sub = organ.organName + " — " + organ.effectDescription;
            if (replaced != null) sub += "  (remplace " + replaced.organName + ")";
            ShowBanner("ORGANE ASSIMILÉ", sub, Volt, 3.4f);
        }

        private void HandleOrganRecycled(OrganModuleSO organ)
        {
            ShowBanner("ORGANE RECYCLÉ", "Doublon de " + organ.organName + " : la prochaine greffe régénère le châssis à 100 %.", Volt, 2.8f);
        }

        public void ShowBanner(string title, string subtitle, Color color, float duration)
        {
            _banner = new Banner { title = title, subtitle = subtitle, color = color, life = duration };
        }

        // =============================================================================
        // Dessin
        // =============================================================================
        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            EnsureStyles();
            _scale = Mathf.Max(0.5f, Screen.height / Mathf.Max(1f, referenceHeight));
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(_scale, _scale, 1f));
            float w = Screen.width / _scale;
            float h = Screen.height / _scale;

            if (_player == null) _player = ParasiteCore.Instance;
            GreffeGameManager gm = GreffeGameManager.Instance;

            DrawPopups();
            DrawTopBar(gm, w);
            if (_player != null && !_player.IsDead)
            {
                DrawStatusPanel(h);
                DrawAimPanel(w, h);
            }
            DrawOrgans(w, h);
            DrawBanner(w);
            if (showControlsHint) DrawControls(w, h, gm);

            if (gm != null && gm.IsPaused && !gm.IsGameOver) DrawPause(w, h);
            if (gm != null && gm.GameOverPanelVisible) DrawGameOver(gm, w, h);

            GUI.matrix = previous;
        }

        private void DrawTopBar(GreffeGameManager gm, float w)
        {
            int wave = gm != null ? gm.CurrentWave : (_waves != null ? _waves.CurrentWave : 0);
            Box(new Rect(16f, 14f, 420f, 62f), Panel);
            Text(new Rect(30f, 18f, 400f, 30f), wave > 0 ? "STRATE 1 — VAGUE " + wave : "STRATE 1 — FOSSE AUX REBUTS", _styleTitle, Gold);
            if (gm != null)
                Text(new Rect(30f, 48f, 400f, 24f), "Victimes : " + gm.Kills + "     Greffes : " + gm.Grafts + "     Organes : " + gm.OrgansAssimilated, _styleSmall, Dim);
        }

        private void DrawStatusPanel(float h)
        {
            Rect panel = new Rect(16f, h - 198f, 460f, 182f);
            Box(panel, Panel);
            float x = panel.x + 16f;
            float y = panel.y + 10f;

            if (_player.IsInsideHost)
            {
                HostVessel host = _player.CurrentHost;
                Text(new Rect(x, y, 430f, 30f), host.DisplayName.ToUpperInvariant() + (host.IsElite ? "  ★ ÉLITE" : ""), _styleTitle, CoreRed);
                y += 32f;
                // Chaque corps a SON arme : sans cette ligne, on croit qu'un corps de mêlée « ne tire pas ».
                Text(new Rect(x, y, 430f, 20f), WeaponLabel(host), _styleSmall, WeaponTint);
                y += 24f;
                Bar(new Rect(x, y, 428f, 18f), host.NormalizedIntegrity, host.NormalizedIntegrity < 0.3f ? Danger : new Color(0.85f, 0.25f, 0.25f),
                    "INTÉGRITÉ " + Mathf.CeilToInt(host.CurrentIntegrity) + " / " + Mathf.CeilToInt(host.MaxIntegrity));
                y += 26f;
                bool critical = host.CurrentHeat >= GreffeBalance.CriticalHeat;
                string heatLabel = critical ? "SURCHAUFFE CRITIQUE — ARRACHE-TOI !" : "CHALEUR " + Mathf.RoundToInt(host.CurrentHeat) + " %";
                Bar(new Rect(x, y, 428f, 18f), host.NormalizedHeat, critical ? (Mathf.Sin(Time.unscaledTime * 14f) > 0f ? Danger : Heat) : Heat, heatLabel);
                y += 26f;
                if (host.archetype != null && host.archetype.nativeOrganReward != null)
                {
                    OrganModuleSO organ = host.archetype.nativeOrganReward;
                    string syncLabel;
                    if (host.SyncProgress >= 1f)
                        syncLabel = _player.HasOrgan(organ) ? "DOUBLON — RECYCLABLE (arrache-toi)" : "ORGANE MÛR : " + organ.organName.ToUpperInvariant() + " (arrache-toi)";
                    else
                        syncLabel = "SYNCHRO : " + organ.organName + " " + Mathf.FloorToInt(host.SyncProgress * 100f) + " %";
                    Bar(new Rect(x, y, 428f, 18f), host.SyncProgress, Volt, syncLabel);
                }
                else
                {
                    Text(new Rect(x, y, 428f, 20f), host.IsFixture ? "Machine du décor : aucun organe à extraire." : "Aucun organe natif.", _styleSmall, Dim);
                }
                y += 26f;
                float bomb = 1f + host.NormalizedHeat * 1.2f;
                Text(new Rect(x, y, 428f, 20f), "Bombe à l'éjection : ×" + bomb.ToString("0.0") + (_player.RecycleCharged ? "     PROCHAINE GREFFE : 100 %" : ""), _styleSmall, _player.RecycleCharged ? Volt : Dim);
            }
            else
            {
                bool airborne = _player.IsAirborne;
                Text(new Rect(x, y, 430f, 30f), airborne ? "EN VOL" : "CŒUR À NU", _styleTitle, airborne ? Cyan : Danger);
                y += 34f;
                float v = _player.VitalNormalized;
                Bar(new Rect(x, y, 428f, 22f), v, v < 0.35f && Mathf.Sin(Time.unscaledTime * 16f) > 0f ? Color.white : CoreRed,
                    "FLUIDE VITAL " + (v * _player.maxExposedSurvivalTime).ToString("0.0") + " s");
                y += 32f;
                Text(new Rect(x, y, 430f, 44f), airborne ? "Le Cœur traverse les châssis : il se greffe au premier thorax ouvert touché."
                                                         : "Un seul coup te tue. Saute dans un thorax ouvert (lueur cyan) ou une machine du décor (lueur ambre).", _styleSmall, Dim);
            }
        }

        /// <summary>Arme du corps piloté, déduite du style d'attaque (marche aussi pour les fiches créées à la main).</summary>
        private static string WeaponLabel(HostVessel host)
        {
            HostArchetypeSO a = host.archetype;
            if (a == null) return "";
            switch (a.attackStyle)
            {
                case HostAttackStyle.MeleeDrill: return "Arme : foreuse — corps à corps (colle-toi à l'ennemi)";
                case HostAttackStyle.Projectile: return a.isFixture ? "Arme : canon — tir à distance" : "Arme : arbalète — tir à distance";
                case HostAttackStyle.Slam: return a.isFixture ? "Arme : presse — écrase la zone devant elle" : "Arme : enclume — coup de zone devant toi";
                case HostAttackStyle.Dash: return "Arme : lames — charge en avant";
                default: return "";
            }
        }

        private void DrawAimPanel(float w, float h)
        {
            if (!_player.IsAiming) return;
            Rect r = new Rect(w * 0.5f - 230f, h - 132f, 460f, 64f);
            Box(r, Panel);
            Bar(new Rect(r.x + 14f, r.y + 10f, r.width - 28f, 14f), _player.AimTimeNormalized, Cyan, "BULLET-TIME");
            HostVessel target = _player.AimTarget;
            string line = target != null ? "VERROUILLÉ : " + target.DisplayName.ToUpperInvariant() : "SAUT LIBRE : aucun thorax à portée";
            if (target != null && target.archetype != null && target.archetype.nativeOrganReward != null)
            {
                OrganModuleSO organ = target.archetype.nativeOrganReward;
                line += _player.HasOrgan(organ) ? "  (organe déjà acquis)" : "  (organe : " + organ.organName + ")";
            }
            Text(new Rect(r.x + 14f, r.y + 32f, r.width - 28f, 24f), line + "  — relâche pour sauter", _styleSmall, target != null ? Cyan : Dim);
        }

        private void DrawOrgans(float w, float h)
        {
            if (_player == null) return;
            Rect panel = new Rect(w - 376f, h - 176f, 360f, 160f);
            Box(panel, Panel);
            Text(new Rect(panel.x + 14f, panel.y + 8f, 330f, 24f), "GREFFONS", _styleLabel, Volt);
            string[] names = { "VENTRICULE", "GANGLION", "GLANDE THERMIQUE" };
            OrganSlotType[] slots = { OrganSlotType.Ventricle, OrganSlotType.Ganglion, OrganSlotType.ThermalGland };
            for (int i = 0; i < 3; i++)
            {
                OrganModuleSO o = _player.GetOrgan(slots[i]);
                float y = panel.y + 36f + i * 40f;
                Box(new Rect(panel.x + 12f, y, 336f, 34f), new Color(1f, 1f, 1f, 0.05f));
                Text(new Rect(panel.x + 20f, y + 1f, 320f, 18f), names[i], _styleSmall, Dim);
                Text(new Rect(panel.x + 20f, y + 15f, 320f, 20f), o != null ? o.organName : "— vide —", _styleLabel, o != null ? o.uiColor : new Color(0.5f, 0.5f, 0.5f));
            }
        }

        private void DrawBanner(float w)
        {
            if (_banner == null) return;
            float a = Mathf.Clamp01(Mathf.Min(_banner.age / 0.25f, (_banner.life - _banner.age) / 0.5f));
            Color c = _banner.color;
            c.a = a;
            Text(new Rect(0f, 92f, w, 52f), _banner.title, _styleHuge, c);
            if (!string.IsNullOrEmpty(_banner.subtitle))
                Text(new Rect(w * 0.15f, 146f, w * 0.7f, 30f), _banner.subtitle, _styleCenter, new Color(1f, 1f, 1f, a * 0.9f));
        }

        private void DrawPopups()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            for (int i = 0; i < _popups.Count; i++)
            {
                Popup p = _popups[i];
                Vector3 sp = cam.WorldToScreenPoint(p.world + Vector3.up * 2.2f);
                if (sp.z <= 0f) continue;
                float k = p.age / p.life;
                float x = sp.x / _scale;
                float y = (Screen.height - sp.y) / _scale - 26f * p.stack - 30f * k;
                Color c = p.color;
                c.a = 1f - k * k;
                Text(new Rect(x - 260f, y - 14f, 520f, 28f), p.text, _stylePopup, c);
            }
        }

        private void DrawControls(float w, float h, GreffeGameManager gm)
        {
            bool force = gm != null && (gm.IsPaused || gm.IsGameOver);
            float alpha = force ? 1f : Mathf.Clamp01((controlsHintDuration - _elapsed) / 1.2f);
            if (alpha <= 0f) return;
            string tip = "Chaque corps a son arme : la Foreuse frappe au contact, l'Arbalète tire de loin, l'Enclume écrase, l'Écorcheur charge.";
            string line = "ZQSD/WASD bouger · Souris viser · Clic gauche attaquer · Espace/Clic droit maintenu : bullet-time, relâché : greffe · P/Échap pause · R relancer (en pause)";
            string pad = "Manette : sticks · RT/RB attaquer · LT/A/LB éjection · Start pause";
            // Au-dessus des panneaux du bas (hauts de 182 px) pour ne jamais les chevaucher.
            float top = h - 272f;
            Text(new Rect(0f, top, w, 20f), tip, _styleCenter, new Color(WeaponTint.r, WeaponTint.g, WeaponTint.b, 0.9f * alpha));
            Text(new Rect(0f, top + 22f, w, 20f), line, _styleCenter, new Color(1f, 1f, 1f, 0.75f * alpha));
            Text(new Rect(0f, top + 42f, w, 20f), pad, _styleCenter, new Color(1f, 1f, 1f, 0.55f * alpha));
        }

        private void DrawPause(float w, float h)
        {
            Box(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.55f));
            Text(new Rect(0f, h * 0.38f, w, 60f), "PAUSE", _styleHuge, Gold);
            Text(new Rect(0f, h * 0.38f + 64f, w, 30f), "P / Échap / Start : reprendre     R : relancer la run", _styleCenter, Color.white);
        }

        private void DrawGameOver(GreffeGameManager gm, float w, float h)
        {
            Box(new Rect(0f, 0f, w, h), new Color(0.08f, 0f, 0.01f, 0.78f));
            float y = h * 0.24f;
            Text(new Rect(0f, y, w, 60f), "LE CŒUR S'EST ARRÊTÉ", _styleHuge, CoreRed);
            y += 66f;
            string cause = _player != null ? _player.DeathCause : "";
            Text(new Rect(w * 0.15f, y, w * 0.7f, 30f), cause, _styleCenter, Color.white);
            y += 52f;
            Text(new Rect(0f, y, w, 28f), "Vague atteinte : " + gm.CurrentWave + "     Victimes : " + gm.Kills + "     Greffes : " + gm.Grafts + "     Organes assimilés : " + gm.OrgansAssimilated, _styleCenter, Gold);
            y += 40f;
            string best;
            if (gm.NewRecord) best = "NOUVEAU RECORD !";
            else if (gm.BestKills > 0) best = "Record : vague " + gm.BestWave + ", " + gm.BestKills + " victimes";
            else best = "Pas encore de record : détruis au moins un automate.";
            Text(new Rect(0f, y, w, 28f), best, _styleCenter, gm.NewRecord ? Cyan : Dim);
            y += 56f;
            Text(new Rect(0f, y, w, 30f), "Entrée / A / R : recommencer", _styleCallToAction, Color.white);
        }

        // =============================================================================
        // Primitives de dessin
        // =============================================================================
        private void EnsureStyles()
        {
            if (_styleLabel != null) return;
            _styleLabel = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            _styleTitle = new GUIStyle(_styleLabel) { fontSize = 22 };
            _styleSmall = new GUIStyle(_styleLabel) { fontSize = 15, fontStyle = FontStyle.Normal, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _styleCenter = new GUIStyle(_styleLabel) { fontSize = 17, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _styleHuge = new GUIStyle(_styleLabel) { fontSize = 42, alignment = TextAnchor.MiddleCenter };
            _stylePopup = new GUIStyle(_styleLabel) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            _styleBar = new GUIStyle(_styleLabel) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            _styleCallToAction = new GUIStyle(_styleLabel) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
        }

        private static void Box(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Text(Rect r, string text, GUIStyle style, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, color.a * 0.8f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            GUI.color = color;
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        private void Bar(Rect r, float value, Color fill, string label)
        {
            Box(r, new Color(1f, 1f, 1f, 0.08f));
            Box(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value), r.height), fill);
            Text(new Rect(r.x + 6f, r.y - 1f, r.width - 12f, r.height + 2f), label, _styleBar, Color.white);
        }
    }
}
