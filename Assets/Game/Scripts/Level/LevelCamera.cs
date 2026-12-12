using Unity.Cinemachine;
using UnityEngine;

namespace Kitchen
{
    /// <summary>One camera for biomes and the tavern: follows Tim with look-ahead and the ground he stands on, stays inside the room
    /// he is in (a small room stands still), holds a locked arena whole, leans in at a campfire. Shake comes only from Impulse.</summary>
    [DefaultExecutionOrder(50)]
    public class LevelCamera : MonoBehaviour
    {
        public static LevelCamera I { get; private set; }
        public CinemachineCamera cam;
        public Player tim;
        public float lookAhead = 3.4f, lookAheadDamping = 4f, heightOffset = 2.2f;
        public const float Size = 7.3f;

        public Rect frame = new(-1000f, -1000f, 2000f, 2000f);   // what may be shown
        public bool still;                                       // a locked arena: the whole frame, no following
        public float wantSize = Size;
        public Transform closeUp;                                // a campfire's meal: lean in to this
        float _ahead, _groundY, _size = Size, _look, _lookT;
        Vector2 _pos, _from; float _glide = 1f;
        /// <summary>Another room: the picture slides over smoothly instead of jumping.</summary>
        public void Glide() { _from = _pos; _glide = 0f; }

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        public void Cut()
        {
            if (!tim) return;
            _ahead = tim.facing * lookAhead; _groundY = tim.body.pos.y; _size = wantSize;
            _pos = Target(); _glide = 1f;
            Apply();
            cam.PreviousStateIsValid = false;
            var brain = Camera.main ? Camera.main.GetComponent<CinemachineBrain>() : null;
            if (brain) { brain.ResetState(); brain.transform.position = new Vector3(_pos.x, _pos.y, brain.transform.position.z); }
        }

        float Aspect => Camera.main ? Camera.main.aspect : 16f / 9f;

        Vector2 Target()
        {
            float hy = _size, hx = _size * Aspect;
            if (closeUp) return (Vector2)closeUp.position + new Vector2(0f, 1.6f);
            if (still) return frame.center;
            return Clamp(new Vector2(tim.body.pos.x + _ahead, _groundY + heightOffset + _look));
        }

        Vector2 Clamp(Vector2 p)
        {
            float hy = _size, hx = _size * Aspect;
            // a frame smaller than the screen is centred, a larger one scrolls to its edges
            // running at an open doorway, the frame looks through it into the next room instead of stopping at this one's wall
            float peekL = Level.I ? Level.I.Peek(-1, hx) : 0f, peekR = Level.I ? Level.I.Peek(1, hx) : 0f;
            p.x = frame.width <= hx * 2f ? frame.center.x : Mathf.Clamp(p.x, frame.xMin + hx - peekL, frame.xMax - hx + peekR);
            float peekD = Level.I ? Level.I.PeekY(-1, hy) : 0f, peekU = Level.I ? Level.I.PeekY(1, hy) : 0f;
            p.y = frame.height <= hy * 2f ? frame.center.y : Mathf.Clamp(p.y, frame.yMin + hy - peekD, frame.yMax - hy + peekU);
            return p;
        }

        void LateUpdate()
        {
            if (!tim) return;
            float dt = GameTime.RealDelta;
            // the lead is for running: standing, he only looks a little where he faces (feel round 2: the frame drifted 2.5 units off a Tim who stood)
            // in a fight the lead is short: turning about in close combat must not swing the frame 100 px each time (feel round 5)
            _ahead = Mathf.Lerp(_ahead, tim.facing * lookAhead * (Mathf.Abs(tim.body.vel.x) > 1f ? 1f : 0.15f) * (Combat.Threat ? 0.4f : 1f), 1f - Mathf.Exp(-lookAheadDamping * dt));
            // the stick held down (or up) by a Tim who stands still: what is below?
            float stick = tim.input != null && tim.state == Player.State.Move && tim.Grounded && Mathf.Abs(tim.input.Move.x) < 0.3f ? tim.input.Move.y : 0f;
            _lookT = Mathf.Abs(stick) > 0.7f ? _lookT + dt : 0f;
            // on a ladder the frame leads the way he climbs; in a long fall it looks down at where he will land
            float climb = tim.Climbing && tim.input != null && Mathf.Abs(tim.input.Move.y) > 0.5f ? Mathf.Sign(tim.input.Move.y) * 2.6f : 0f;
            float lead = climb != 0f ? climb : !tim.Grounded && tim.body.vel.y < -9f ? -2f : 0f;
            // a beast winding up above the frame lifts it until it is seen (feel round 7: a slime hung 2.5 s above the screen, then fell on him)
            bool lifted = false;
            foreach (var e in Combat.Enemies) if (e.InWindup && e.body.pos.y > tim.body.pos.y + 3f && Mathf.Abs(e.body.pos.x - tim.body.pos.x) < 7f) { lead = Mathf.Max(lead, Mathf.Min(2.5f, e.body.pos.y - tim.body.pos.y - 3f)); lifted = true; }
            _look = Mathf.Lerp(_look, _lookT > 0.3f ? Mathf.Sign(stick) * 3.6f : lead, 1f - Mathf.Exp(-(lifted ? 2.5f : 6f) * dt));      // the lift toward a beast above is slow (feel round 8: a jump of the frame)
            float y = tim.body.pos.y;
            if (tim.Grounded || tim.Climbing || y < _groundY) _groundY = Mathf.Lerp(_groundY, y, 1f - Mathf.Exp((y < _groundY ? -9f : -6f) * dt));
            float want = closeUp ? wantSize * 0.72f : still ? Mathf.Max(frame.height * 0.5f, frame.width * 0.5f / Aspect) : wantSize;
            _size = Mathf.Lerp(_size, want, 1f - Mathf.Exp(-4f * dt));
            if (_glide < 1f)
            {
                _glide = Mathf.Min(1f, _glide + dt / 0.7f); float k = _glide * _glide * (3f - 2f * _glide);
                _pos = Vector2.Lerp(_from, Target(), k);
            }
            else
            {
                var was = _pos;
                var goal = Vector2.Lerp(_pos, Target(), 1f - Mathf.Exp(-(closeUp ? 5f : 8f) * dt));      // the faster run left the frame lagging at 6.5
                if (!closeUp && !still)
                {
                    // the frame keeps Tim in the middle of the screen whatever the room's edge (a ladder down, a long fall)...
                    float bx = 0.55f * _size * Aspect, ty = tim.body.pos.y + 0.8f;
                    goal = Clamp(new Vector2(Mathf.Clamp(goal.x, tim.body.pos.x - bx, tim.body.pos.x + bx), Mathf.Clamp(goal.y, ty - 0.4f * _size, ty + 0.45f * _size)));
                    // ...but never lurches: at most twice the run, or Tim's own speed and a little (feel round 1: a catch-up four times the run)
                    float cap = Mathf.Max(2f * (FeelSettings.I ? FeelSettings.I.runSpeed : 6.3f), Mathf.Max(tim.body.vel.magnitude + 4f, (goal - was).magnitude * 3f));
                    _pos = Vector2.MoveTowards(was, goal, cap * dt);
                }
                else _pos = goal;
            }
            Apply();
        }

        void Apply()
        {
            var lens = cam.Lens; lens.OrthographicSize = _size; cam.Lens = lens;
            cam.transform.position = new Vector3(_pos.x, _pos.y, -10f);
        }
    }
}
