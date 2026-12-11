using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public sealed class MarketCheckoutQueue : MonoBehaviour
    {
        [SerializeField] private List<Transform> slotPoints = new();
        [SerializeField] private Transform exitPoint;
        [SerializeField] private bool showInScene = true;
        [SerializeField] private float sceneRadius = 0.14f;
        [SerializeField] private Color sceneColor = new(0.2f, 1f, 0.35f, 0.9f);

        private MarketCustomerAgent[] occupants;

        public int SlotCount => slotPoints != null ? slotPoints.Count : 0;
        public Transform ExitPoint => exitPoint;

        private void Awake()
        {
            EnsureOccupants();
        }

        private void Update()
        {
            if (occupants == null) return;
            if (occupants.Length != SlotCount) EnsureOccupants();
            if (occupants == null) return;

            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] != null) continue;
                for (int j = i + 1; j < occupants.Length; j++)
                {
                    MarketCustomerAgent candidate = occupants[j];
                    if (candidate == null) continue;

                    occupants[i] = candidate;
                    occupants[j] = null;
                    candidate.SetCheckoutSlot(this, i);
                    break;
                }
            }
        }

        public bool HasFreeSlot()
        {
            EnsureOccupants();
            if (occupants == null) return false;
            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] == null && GetSlotTransform(i) != null) return true;
            }
            return false;
        }

        public int GetOccupiedCount()
        {
            EnsureOccupants();
            if (occupants == null) return 0;
            int count = 0;
            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] != null) count++;
            }
            return count;
        }

        public MarketCustomerAgent GetCustomerAtSlot(int slotIndex)
        {
            EnsureOccupants();
            if (occupants == null) return null;
            if (slotIndex < 0 || slotIndex >= occupants.Length) return null;
            return occupants[slotIndex];
        }

        public MarketCustomerAgent GetFirstCustomerInQueue()
        {
            EnsureOccupants();
            if (occupants == null) return null;
            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] != null) return occupants[i];
            }
            return null;
        }

        public bool TryReserveSlot(MarketCustomerAgent customer, out int slotIndex)
        {
            slotIndex = -1;
            if (customer == null) return false;
            EnsureOccupants();
            if (occupants == null) return false;

            ReleaseCustomer(customer);

            int lastOccupied = -1;
            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] != null) lastOccupied = i;
            }

            int desired = lastOccupied + 1;
            if (desired < 0) desired = 0;
            if (desired >= occupants.Length) return false;
            if (GetSlotTransform(desired) == null) return false;
            if (occupants[desired] != null) return false;

            occupants[desired] = customer;
            slotIndex = desired;
            return true;
        }

        public void ReleaseCustomer(MarketCustomerAgent customer)
        {
            if (customer == null) return;
            if (occupants == null) return;
            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] != customer) continue;
                occupants[i] = null;
            }
        }

        public Vector3 GetSlotPosition(int slotIndex)
        {
            Transform t = GetSlotTransform(slotIndex);
            return t != null ? t.position : transform.position;
        }

        public Transform GetSlotTransform(int slotIndex)
        {
            if (slotPoints == null) return null;
            if (slotIndex < 0 || slotIndex >= slotPoints.Count) return null;
            return slotPoints[slotIndex];
        }

        private void EnsureOccupants()
        {
            int count = SlotCount;
            if (count <= 0)
            {
                occupants = null;
                return;
            }

            if (occupants == null || occupants.Length != count)
            {
                occupants = new MarketCustomerAgent[count];
            }
        }

        private void OnDrawGizmos()
        {
            if (!showInScene) return;
            if (slotPoints == null) return;

            Gizmos.color = sceneColor;
            for (int i = 0; i < slotPoints.Count; i++)
            {
                Transform t = slotPoints[i];
                if (t == null) continue;
                Gizmos.DrawSphere(t.position, sceneRadius);
            }
        }
    }
}
