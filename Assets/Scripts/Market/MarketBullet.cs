using UnityEngine;

namespace Market
{
    public sealed class MarketBullet : MonoBehaviour
    {
        [SerializeField] private float speed = 25f;
        [SerializeField] private float lifeSeconds = 3f;

        private Vector3 moveDirection;
        private float despawnTime;

        public void Initialize(Vector3 direction)
        {
            moveDirection = direction.normalized;
            despawnTime = Time.time + lifeSeconds;
        }

        private void Update()
        {
            if (Time.time >= despawnTime)
            {
                Destroy(gameObject);
                return;
            }

            transform.position += moveDirection * (speed * Time.deltaTime);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.isTrigger) return;

            // Check if we hit the player
            if (other.CompareTag("Player") || other.GetComponentInParent<Market.Networking.NetworkPlayerController>() != null)
            {
                // Hasar vermeyi sonra ekleyeceğiz
                Destroy(gameObject);
                return;
            }

            // Hit environment, wall, shelves, etc.
            Destroy(gameObject);
        }
    }
}
