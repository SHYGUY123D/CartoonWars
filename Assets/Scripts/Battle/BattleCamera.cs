using UnityEngine;
using UnityEngine.InputSystem;

namespace InklineSiege.Battle
{
    /// Pans the camera along the lane: arrow keys or A/D, mouse at the screen edge, or right-mouse drag.
    [RequireComponent(typeof(Camera))]
    public class BattleCamera : MonoBehaviour
    {
        public float keySpeed = 16f;
        public float edgeSpeed = 14f;
        public float edgePixels = 12f;

        Camera cam;
        Vector2 lastMouse;
        float baseY;
        static float shakeAmount, shakeUntil;

        /// Small screen shake for heavy hits.
        public static void Shake(float amount, float seconds)
        {
            shakeAmount = Mathf.Max(amount, Time.unscaledTime < shakeUntil ? shakeAmount : 0f);
            shakeUntil = Mathf.Max(shakeUntil, Time.unscaledTime + seconds);
        }

        void Start()
        {
            cam = GetComponent<Camera>();
            var bm = BattleManager.Instance;
            if (bm != null)
                transform.position = new Vector3(HalfWidth, bm.groundY + cam.orthographicSize - 1.6f, -10);
            baseY = transform.position.y;
        }

        float HalfWidth => cam.orthographicSize * cam.aspect;

        void LateUpdate()
        {
            var bm = BattleManager.Instance;
            if (bm == null) return;
            float dx = 0, dt = Time.unscaledDeltaTime;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) dx -= keySpeed * dt;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) dx += keySpeed * dt;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 p = mouse.position.ReadValue();
                bool inWindow = p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height;
                if (inWindow && !mouse.leftButton.isPressed)
                {
                    if (p.x < edgePixels) dx -= edgeSpeed * dt;
                    else if (p.x > Screen.width - edgePixels) dx += edgeSpeed * dt;
                }
                if (mouse.rightButton.isPressed)
                    dx -= (p.x - lastMouse.x) * 2f * cam.orthographicSize / Screen.height;
                lastMouse = p;
            }

            float x = Mathf.Clamp(transform.position.x + dx, HalfWidth - 1f, bm.laneLength - HalfWidth + 1f);
            float y = baseY;
            if (Time.unscaledTime < shakeUntil) y += Random.Range(-shakeAmount, shakeAmount);
            transform.position = new Vector3(x, y, transform.position.z);
        }
    }
}
