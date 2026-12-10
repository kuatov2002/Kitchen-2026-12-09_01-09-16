using Unity.Cinemachine;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Two Cinemachine 3 cameras: a follow camera with look-ahead in Tim's facing direction (corridor) and a
    /// fixed camera that frames the whole locked arena. Shake comes only from Impulse.</summary>
    public class CameraRig : MonoBehaviour
    {
        public CinemachineCamera followCam, roomCam;
        public Transform lookTarget;
        public Player tim;
        public float lookAhead = 2.2f;
        public float lookAheadDamping = 4f;
        public float heightOffset = 1.8f;
        public float minArenaWidth = 23.4f;
        public float minLookX = -13.5f, maxLookX = 0f;
        public float maxGroundY = 0.9f;   // from the shelves by the entrance it must not look above the painted wall
        float _ahead, _groundY;

        public void Follow(bool follow, bool instant = false)
        {
            followCam.Priority = follow ? 20 : 5;
            roomCam.Priority = follow ? 5 : 20;
            if (instant)
            {
                var brain = Camera.main ? Camera.main.GetComponent<CinemachineBrain>() : null;
                if (brain) brain.ResetState();
                if (!follow) roomCam.PreviousStateIsValid = false;
                if (follow && tim && brain)
                {
                    // place the look target and evaluate the cameras now, so the very first frame already frames Tim
                    _ahead = tim.facing * lookAhead;
                    _groundY = tim.body.pos.y;
                    lookTarget.position = new Vector3(Mathf.Clamp(tim.body.pos.x + _ahead, minLookX, maxLookX), _groundY + heightOffset, 0f);
                    var at = new Vector3(lookTarget.position.x, lookTarget.position.y, brain.transform.position.z);
                    followCam.ForceCameraPosition(at, Quaternion.identity);
                    brain.transform.position = at;
                }
            }
        }

        void LateUpdate()
        {
            if (!tim) return;
            _ahead = Mathf.Lerp(_ahead, tim.facing * lookAhead, 1f - Mathf.Exp(-lookAheadDamping * GameTime.RealDelta));
            // the camera follows the ground Tim stands on, not each jump (playtest: it bobbed with every hop);
            // it still follows a fall below that ground at once
            float y = tim.body.pos.y;
            float targetY = tim.Grounded || y < _groundY ? y : _groundY;
            _groundY = Mathf.Lerp(_groundY, targetY, 1f - Mathf.Exp(-6f * GameTime.RealDelta));
            if (y < _groundY) _groundY = y;
            _groundY = Mathf.Min(_groundY, maxGroundY);
            // the corridor camera never looks past the corridor's far end
            lookTarget.position = new Vector3(Mathf.Clamp(tim.body.pos.x + _ahead, minLookX, maxLookX), _groundY + heightOffset, 0f);
            // the fixed room camera always keeps the whole arena in frame (Steam Deck 16:10 included)
            float aspect = Camera.main ? Camera.main.aspect : 16f / 9f;
            var lens = roomCam.Lens;
            lens.OrthographicSize = Mathf.Max(RoomLayout.RoomCamSize, minArenaWidth / aspect * 0.5f);
            roomCam.Lens = lens;
        }
    }
}
