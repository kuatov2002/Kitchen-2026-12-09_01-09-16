using UnityEngine;

namespace Kitchen
{
    /// <summary>Per-character visual state: impact flash, danger outline, blink alpha, facing and code squash-stretch.
    /// Everything goes through one MaterialPropertyBlock on the Kitchen/Sprite shader.</summary>
    public class SpriteFx
    {
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int OutlineId = Shader.PropertyToID("_Outline");
        static readonly int OutlineRectId = Shader.PropertyToID("_OutlineRect");
        static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int TintId = Shader.PropertyToID("_Tint");

        public readonly SpriteRenderer renderer;
        public readonly Transform visual;
        readonly MaterialPropertyBlock _mpb = new();

        float _flashUntil = -1f, _glintUntil = -1f;
        public float outline;
        public Vector4 outlineRect = new(-100, -100, 100, 100);
        public float outlineWidth = 16f;
        public float alpha = 1f;
        public Color tint = Color.white;
        public int facing = 1;
        public Vector2 squash = Vector2.one;   // current
        public Vector2 hold = Vector2.one;     // held target (e.g. stretched dive)
        public Vector2 offset;                 // visual offset (sag, shake)
        Vector2 _squashVel;
        public float baseScale = 1f;

        public bool Flashing => GameTime.RealNow < _flashUntil;

        public SpriteFx(SpriteRenderer r)
        {
            renderer = r;
            visual = r.transform;
        }

        /// <summary>Flat white fill for N rendered frames (counts hit-stop frames too).</summary>
        public float flashPower = 1f;      // a boss flashes at half: the white must not swallow the outlined part that strikes
        public void Flash(int frames) { _flashUntil = Mathf.Max(_flashUntil, GameTime.RealNow + frames / 60f - 0.0005f); }

        /// <summary>A light 35% white glint (e.g. "roll ready"), clearly weaker than the impact fill.</summary>
        public void Glint(float seconds) { _glintUntil = Mathf.Max(_glintUntil, GameTime.RealNow + seconds); }

        static readonly int DangerId = Shader.PropertyToID("_DangerColor");
        bool _cream;
        /// <summary>The outline of something to use: cream, never the danger colour.</summary>
        public void Cream() { _cream = true; }

        public void Squash(float sx, float sy) { squash = new Vector2(sx, sy); }

        public void Tick()
        {
            float dt = GameTime.Delta;
            var k = FeelSettings.I ? FeelSettings.I.squashReturn : 14f;
            // critically damped spring back to the held scale
            Vector2 diff = hold - squash;
            _squashVel += diff * (k * k * dt) - _squashVel * (2f * k * dt);
            squash += _squashVel * dt;
            visual.localScale = new Vector3(baseScale * squash.x * facing, baseScale * squash.y, 1f);
            visual.localPosition = offset;

            float flash = 0f;
            if (GameTime.RealNow < _flashUntil) flash = GameSettings.ShakeAndFlash ? flashPower : 0f;
            else if (GameTime.RealNow < _glintUntil) flash = 0.35f;
            renderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FlashId, flash);
            _mpb.SetFloat(OutlineId, outline);
            _mpb.SetVector(OutlineRectId, outlineRect);
            _mpb.SetFloat(OutlineWidthId, outlineWidth);
            _mpb.SetFloat(AlphaId, alpha);
            _mpb.SetColor(TintId, tint);
            if (_cream) _mpb.SetColor(DangerId, new Color(1f, 0.93f, 0.72f));
            renderer.SetPropertyBlock(_mpb);
        }
    }
}
