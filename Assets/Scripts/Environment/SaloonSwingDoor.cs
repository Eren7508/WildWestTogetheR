using UnityEngine;

namespace Market
{
    public sealed class SaloonSwingDoor : MonoBehaviour
    {
        [SerializeField] private Transform door;
        [SerializeField] private Transform pivot;
        [SerializeField] private Vector3 axisWorld = new(0f, 1f, 0f);
        [SerializeField] private float openAngleDegrees = 75f;
        [SerializeField] private float maxSwingAngleDegrees = 95f;
        [SerializeField] private float spring = 120f;
        [SerializeField] private float damper = 10f;
        [SerializeField] private float returnDelaySeconds = 0.15f;
        [SerializeField] private bool wobbleOnReturn = true;
        [SerializeField] private float wobbleAmplitudeDegrees = 6f;
        [SerializeField] private float wobbleFrequencyHz = 2.2f;
        [SerializeField] private float wobbleDecay = 4f;
        [SerializeField] private float wobbleDurationSeconds = 1.1f;
        [SerializeField] private bool invertSide;

        private Quaternion restRotation;
        private Vector3 pivotLocalPoint;
        private Vector3 worldPivotPoint;
        private Vector3 restForward;
        private Vector3 restRight;
        private float angle;
        private float angularVelocity;
        private int pusherCount;
        private float activeSide;
        private float returnAtTime;
        private float wobbleStartTime;
        private float wobbleEndTime;

        private void Awake()
        {
            if (door == null) door = transform;
            if (pivot == null) pivot = transform;

            Vector3 axis = axisWorld.sqrMagnitude < 0.0001f ? Vector3.up : axisWorld.normalized;
            axisWorld = axis;

            restRotation = door.rotation;
            pivotLocalPoint = door.InverseTransformPoint(pivot.position);
            worldPivotPoint = pivot.position;
            restForward = restRotation * Vector3.forward;
            restRight = restRotation * Vector3.right;
        }

        private void Update()
        {
            if (door == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0.000001f) return;

            float targetAngle = 0f;
            if (pusherCount > 0)
            {
                float side = activeSide == 0f ? 1f : activeSide;
                if (invertSide) side = -side;
                targetAngle = side * Mathf.Max(0f, openAngleDegrees);
            }
            else
            {
                if (Time.time < returnAtTime)
                {
                    targetAngle = angle;
                }
                else if (wobbleOnReturn && Time.time >= wobbleStartTime && Time.time < wobbleEndTime)
                {
                    float t = Mathf.Max(0f, Time.time - wobbleStartTime);
                    float amp = Mathf.Max(0f, wobbleAmplitudeDegrees);
                    float freq = Mathf.Max(0.01f, wobbleFrequencyHz);
                    float decay = Mathf.Max(0f, wobbleDecay);
                    float wobble = Mathf.Sin(t * freq * (2f * Mathf.PI)) * amp * Mathf.Exp(-t * decay);
                    targetAngle += wobble;
                }
            }

            float maxA = Mathf.Clamp(maxSwingAngleDegrees, 1f, 175f);
            targetAngle = Mathf.Clamp(targetAngle, -maxA, maxA);

            float k = Mathf.Max(0f, spring);
            float d = Mathf.Max(0f, damper);

            float acc = (k * (targetAngle - angle)) - (d * angularVelocity);
            angularVelocity += acc * dt;
            angle += angularVelocity * dt;
            angle = Mathf.Clamp(angle, -maxA, maxA);

            ApplyDoorTransform(angle);
        }

        private void ApplyDoorTransform(float angleDegrees)
        {
            Quaternion delta = Quaternion.AngleAxis(angleDegrees, axisWorld);
            Quaternion rot = delta * restRotation;
            Vector3 pos = worldPivotPoint - (rot * pivotLocalPoint);
            door.SetPositionAndRotation(pos, rot);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;
            if (!IsPusher(other.transform)) return;
            int prevCount = pusherCount;
            pusherCount++;
            UpdateActiveSide(other.transform);

            if (prevCount == 0 && door != null)
            {
                string key = $"door_open_{GetInstanceID()}";
                MarketSfxPlayer.PlayAtPoint(
                    door.position,
                    "01_Kapi_Door",
                    "open",
                    volume: 0.7f,
                    minDistance: 2f,
                    maxDistance: 18f,
                    cooldownKey: key,
                    cooldownSeconds: 0.35f);

                if (Random.value < 0.35f)
                {
                    MarketSfxPlayer.PlayAtPoint(
                        door.position,
                        "04_Tahta_Gicirti_Wood_Creak",
                        null,
                        volume: 0.45f,
                        minDistance: 1.5f,
                        maxDistance: 14f,
                        cooldownKey: $"door_creak_{GetInstanceID()}",
                        cooldownSeconds: 1.2f);
                }
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (other == null) return;
            if (pusherCount <= 0) return;
            if (!IsPusher(other.transform)) return;
            UpdateActiveSide(other.transform);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == null) return;
            if (!IsPusher(other.transform)) return;
            int prevCount = pusherCount;
            pusherCount = Mathf.Max(0, pusherCount - 1);
            if (prevCount > 0 && pusherCount == 0)
            {
                returnAtTime = Time.time + Mathf.Max(0f, returnDelaySeconds);
                float dur = Mathf.Max(0f, wobbleDurationSeconds);
                wobbleStartTime = returnAtTime;
                wobbleEndTime = returnAtTime + dur;

                if (door != null)
                {
                    MarketSfxPlayer.PlayAtPoint(
                        door.position,
                        "01_Kapi_Door",
                        "close",
                        volume: 0.65f,
                        minDistance: 2f,
                        maxDistance: 18f,
                        cooldownKey: $"door_close_{GetInstanceID()}",
                        cooldownSeconds: 0.35f);
                }
            }
        }

        private void UpdateActiveSide(Transform pusher)
        {
            if (pusher == null || pivot == null) return;
            Vector3 to = pusher.position - door.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return;

            Vector3 toN = to.normalized;

            Vector3 fwd = restForward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.0001f) fwd.Normalize();

            Vector3 right = restRight;
            right.y = 0f;
            if (right.sqrMagnitude > 0.0001f) right.Normalize();

            float df = Vector3.Dot(fwd, toN);
            float dr = Vector3.Dot(right, toN);
            float d = Mathf.Abs(df) >= Mathf.Abs(dr) ? df : dr;
            if (Mathf.Abs(d) < 0.001f) return;

            float s = Mathf.Sign(d);
            activeSide = -s;
        }

        private static bool IsPusher(Transform t)
        {
            if (t == null) return false;
            if (t.CompareTag("Player")) return true;
            if (t.GetComponentInParent<MarketCustomerAgent>() != null) return true;
            if (t.GetComponentInParent<Market.Networking.NetworkPlayerController>() != null) return true;
            return false;
        }
    }
}
