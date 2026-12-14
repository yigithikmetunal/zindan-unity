using UnityEngine;

namespace Zindan.Stage
{
    /// <summary>
    /// Controls subtle camera zoom-in, smooth framing toward the speaking NPC or combat enemy,
    /// backdrop focus dimming (so the foreground character stands out clearly), and combat hit shake.
    /// </summary>
    public sealed class StageCameraRig : MonoBehaviour
    {
        [Header("Camera References")]
        [SerializeField] private Camera targetCamera;
        [Tooltip("Full-stage dark sprite placed behind the Character layer and in front of BG/MG/FG layers.")]
        [SerializeField] private SpriteRenderer backdropFocusDimmer;

        [Header("Exploration Framing")]
        [SerializeField] private Vector3 explorationPosition = new Vector3(0f, 0f, -10f);
        [SerializeField] private float explorationOrthoSize = 5.4f;

        [Header("Face-to-Face Focus Framing")]
        [SerializeField] private float dialogueFocusOrthoSize = 4.65f;
        [SerializeField] private float combatFocusOrthoSize = 4.85f;
        [SerializeField, Range(0f, 0.85f)] private float dialogueDimAlpha = 0.42f;
        [SerializeField, Range(0f, 0.85f)] private float combatDimAlpha = 0.34f;
        [SerializeField, Min(0.05f)] private float transitionSmoothTime = 0.32f;

        private Vector3 _targetPos;
        private Vector3 _posVelocity;
        private float _targetOrthoSize;
        private float _orthoVelocity;
        private float _targetDimAlpha;
        private float _currentDimAlpha;
        private float _dimVelocity;

        private float _shakeTimeRemaining;
        private float _shakeDuration;
        private float _shakeMagnitude;

        public bool IsFocused { get; private set; }

        private void Awake()
        {
            if (targetCamera == null) targetCamera = GetComponent<Camera>();
            if (targetCamera == null) targetCamera = Camera.main;

            _targetPos = explorationPosition;
            _targetOrthoSize = explorationOrthoSize;
            _targetDimAlpha = 0f;

            if (targetCamera != null)
            {
                targetCamera.transform.position = explorationPosition;
                targetCamera.orthographicSize = explorationOrthoSize;
            }
            ApplyDimAlpha(0f);
        }

        public void EnterDialogueFocus(Vector2 focusOffset)
        {
            IsFocused = true;
            _targetPos = new Vector3(
                explorationPosition.x + focusOffset.x,
                explorationPosition.y + focusOffset.y,
                explorationPosition.z);
            _targetOrthoSize = dialogueFocusOrthoSize;
            _targetDimAlpha = dialogueDimAlpha;
        }

        public void EnterCombatFocus(Vector2 focusOffset)
        {
            IsFocused = true;
            _targetPos = new Vector3(
                explorationPosition.x + focusOffset.x,
                explorationPosition.y + focusOffset.y,
                explorationPosition.z);
            _targetOrthoSize = combatFocusOrthoSize;
            _targetDimAlpha = combatDimAlpha;
        }

        public void ExitFocus()
        {
            IsFocused = false;
            _targetPos = explorationPosition;
            _targetOrthoSize = explorationOrthoSize;
            _targetDimAlpha = 0f;
        }

        public void TriggerShake(float magnitude = 0.16f, float duration = 0.22f)
        {
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, magnitude);
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimeRemaining = _shakeDuration;
        }

        private void LateUpdate()
        {
            if (targetCamera == null) return;

            Vector3 smoothedPos = Vector3.SmoothDamp(
                targetCamera.transform.position,
                _targetPos,
                ref _posVelocity,
                transitionSmoothTime);

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimeRemaining > 0f)
            {
                _shakeTimeRemaining -= Time.deltaTime;
                float damper = Mathf.Clamp01(_shakeTimeRemaining / _shakeDuration);
                float sx = (Random.value * 2f - 1f) * _shakeMagnitude * damper;
                float sy = (Random.value * 2f - 1f) * _shakeMagnitude * damper;
                shakeOffset = new Vector3(sx, sy, 0f);
                if (_shakeTimeRemaining <= 0f) _shakeMagnitude = 0f;
            }

            targetCamera.transform.position = smoothedPos + shakeOffset;

            if (targetCamera.orthographic)
            {
                targetCamera.orthographicSize = Mathf.SmoothDamp(
                    targetCamera.orthographicSize,
                    _targetOrthoSize,
                    ref _orthoVelocity,
                    transitionSmoothTime);
            }

            _currentDimAlpha = Mathf.SmoothDamp(
                _currentDimAlpha,
                _targetDimAlpha,
                ref _dimVelocity,
                transitionSmoothTime);
            ApplyDimAlpha(_currentDimAlpha);
        }

        private void ApplyDimAlpha(float alpha)
        {
            if (backdropFocusDimmer == null) return;
            var c = backdropFocusDimmer.color;
            c.a = Mathf.Clamp01(alpha);
            backdropFocusDimmer.color = c;
        }
    }
}
