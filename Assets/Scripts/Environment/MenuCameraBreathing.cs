using UnityEngine;
using UnityEngine.SceneManagement;

namespace Market
{
    public sealed class MenuCameraBreathing : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private bool playOnStart = true;
        [SerializeField] private bool useUnscaledTime = true;
        [SerializeField] private bool forceFieldOfView = false;
        [SerializeField] private float fieldOfView = 60f;
        [SerializeField] private bool autoFrameOnAwake = true;
        [SerializeField] private float autoFrameDistanceMultiplier = 2.4f;
        [SerializeField] private float autoFrameMinDistance = 2f;
        [SerializeField] private Vector3 autoFrameExtraOffset = new(0f, 0.5f, 0f);
        [SerializeField] private bool disableOtherCamerasInScene = true;
        [SerializeField] private int autoFrameDelayFrames = 2;
        [SerializeField] private bool preferAutoFrameRootByName = true;
        [SerializeField] private string autoFrameRootName = "scenemenu";

        [Header("Position")]
        [SerializeField] private bool affectPosition = true;
        [SerializeField] private float positionAmplitude = 0.025f;
        [SerializeField] private float positionFrequency = 0.18f;
        [SerializeField] private Vector3 positionAxis = new(0f, 1f, 0f);

        [Header("Rotation")]
        [SerializeField] private bool affectRotation = true;
        [SerializeField] private float rotationAmplitudeDegrees = 0.35f;
        [SerializeField] private float rotationFrequency = 0.14f;
        [SerializeField] private Vector3 rotationAxis = new(1f, 0f, 0f);

        [Header("Secondary")]
        [SerializeField] private float secondaryAmplitudeMultiplier = 0.35f;
        [SerializeField] private float secondaryFrequencyMultiplier = 2.2f;

        private bool playing;
        private Vector3 baseLocalPos;
        private Quaternion baseLocalRot;
        private float phaseA;
        private float phaseB;

        private float Now => useUnscaledTime ? Time.unscaledTime : Time.time;

        private void Awake()
        {
            if (target == null) target = transform;
            ApplyFieldOfView();
            if (disableOtherCamerasInScene) DisableOtherCameras();
            baseLocalPos = target.localPosition;
            baseLocalRot = target.localRotation;
            phaseA = Random.value * 10f;
            phaseB = Random.value * 10f;
            playing = playOnStart;
        }

        private void Start()
        {
            if (autoFrameOnAwake)
            {
                int frames = Mathf.Clamp(autoFrameDelayFrames, 0, 30);
                StartCoroutine(AutoFrameAfterFrames(frames));
            }
        }

        private void OnDisable()
        {
            ResetToBase();
        }

        private void LateUpdate()
        {
            if (!playing) return;
            if (target == null) return;

            ApplyFieldOfView();
            float t = Now;

            Vector3 pos = baseLocalPos;
            if (affectPosition && positionAmplitude > 0f && positionFrequency > 0f)
            {
                Vector3 axis = positionAxis.sqrMagnitude > 0.0001f ? positionAxis.normalized : Vector3.up;
                float w1 = Mathf.Sin((t + phaseA) * (Mathf.PI * 2f * positionFrequency));
                float w2 = Mathf.Sin((t + phaseB) * (Mathf.PI * 2f * positionFrequency * secondaryFrequencyMultiplier));
                float amp = positionAmplitude * (w1 + (w2 * secondaryAmplitudeMultiplier));
                pos += axis * amp;
            }

            Quaternion rot = baseLocalRot;
            if (affectRotation && rotationAmplitudeDegrees > 0f && rotationFrequency > 0f)
            {
                Vector3 axis = rotationAxis.sqrMagnitude > 0.0001f ? rotationAxis.normalized : Vector3.right;
                float w1 = Mathf.Sin((t + phaseA) * (Mathf.PI * 2f * rotationFrequency));
                float w2 = Mathf.Sin((t + phaseB) * (Mathf.PI * 2f * rotationFrequency * secondaryFrequencyMultiplier));
                float degrees = rotationAmplitudeDegrees * (w1 + (w2 * secondaryAmplitudeMultiplier));
                rot = Quaternion.AngleAxis(degrees, axis) * rot;
            }

            target.localPosition = pos;
            target.localRotation = rot;
        }

        private System.Collections.IEnumerator AutoFrameAfterFrames(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                yield return null;
            }

            if (disableOtherCamerasInScene) DisableOtherCameras();
            ApplyFieldOfView();
            TryAutoFrame();
        }

        private void ApplyFieldOfView()
        {
            if (!forceFieldOfView) return;
            Camera cam = GetComponent<Camera>();
            if (cam == null) return;
            if (fieldOfView <= 0f) return;
            cam.fieldOfView = fieldOfView;
        }

        private void DisableOtherCameras()
        {
            Camera self = GetComponent<Camera>();
            if (self == null) return;
            self.enabled = true;

            Scene scene = gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded) scene = SceneManager.GetActiveScene();

            Camera[] cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                Camera c = cams[i];
                if (c == null) continue;
                if (c == self) continue;
                if (c.gameObject.scene != scene) continue;
                c.enabled = false;
            }
        }

        private void TryAutoFrame()
        {
            Camera cam = GetComponent<Camera>();
            if (cam == null) return;

            Scene scene = gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded) scene = SceneManager.GetActiveScene();

            Bounds bounds = default;
            bool has = false;

            Transform root = null;
            if (preferAutoFrameRootByName && !string.IsNullOrWhiteSpace(autoFrameRootName))
            {
                Transform[] ts = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < ts.Length; i++)
                {
                    Transform t = ts[i];
                    if (t == null) continue;
                    if (t.gameObject.scene != scene) continue;
                    if (!string.Equals(t.name, autoFrameRootName, System.StringComparison.OrdinalIgnoreCase)) continue;
                    root = t;
                    break;
                }
            }

            Renderer[] rs = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;
                if (r.gameObject.scene != scene) continue;
                if (root != null && !r.transform.IsChildOf(root)) continue;
                if (!r.enabled) continue;

                if (!has)
                {
                    bounds = r.bounds;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            if (!has) return;

            Vector3 center = bounds.center + autoFrameExtraOffset;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.y);
            radius = Mathf.Max(radius, bounds.extents.z);

            float dist = Mathf.Max(autoFrameMinDistance, radius * Mathf.Max(0.1f, autoFrameDistanceMultiplier));
            Vector3 back = -transform.forward;
            if (back.sqrMagnitude < 0.0001f) back = Vector3.back;

            transform.position = center + back.normalized * dist;
            transform.rotation = Quaternion.LookRotation(center - transform.position, Vector3.up);
        }

        public void Play()
        {
            playing = true;
        }

        public void Stop()
        {
            playing = false;
            ResetToBase();
        }

        public void Rebase()
        {
            if (target == null) return;
            baseLocalPos = target.localPosition;
            baseLocalRot = target.localRotation;
        }

        private void ResetToBase()
        {
            if (target == null) return;
            target.localPosition = baseLocalPos;
            target.localRotation = baseLocalRot;
        }
    }
}
