using UnityEngine;

namespace RealismOverhaul
{
    /// <summary>
    /// Cosmetic seat that an ejected kerbal sits in until the parachute opens.
    /// Uses the model of the stock external command seat. Has no colliders and does not affect the kerbal's mass or drag.
    /// </summary>
    public class EjectionSeatVisual : MonoBehaviour
    {
        private const string SeatPartName = "seatExternalCmd";
        private const string PhysicalObjectsLayerName = "PhysicalObjects";

        private const float DetachedMass = 0.05f;

        /// <summary>
        /// Drag multiplier of the detached seat. Gives a terminal velocity of about 30 m/s at sea level.
        /// </summary>
        private const float DetachedDrag = 0.15f;

        /// <summary>
        /// Velocity change of the seat on separation, in the local space of the kerbal (m/s).
        /// </summary>
        private static readonly Vector3 _separationVelocity = new Vector3(0, -3f, -3f);

        /// <summary>
        /// Tumbling speed added to the seat on separation, in the local space of the kerbal (rad/s).
        /// </summary>
        private static readonly Vector3 _separationSpin = new Vector3(-2f, 0.3f, 0.5f);

        private KerbalEVA _eva;

        /// <summary>
        /// Puts the kerbal into a seat. The FSM of the kerbal needs to be running at this point.
        /// </summary>
        /// <returns>Null if the seat model is not available</returns>
        public static EjectionSeatVisual Attach(KerbalEVA eva)
        {
            Part seatPrefab = PartLoader.getPartInfoByName(SeatPartName)?.partPrefab;
            KerbalSeat seatModule = seatPrefab != null ? seatPrefab.FindModuleImplementing<KerbalSeat>() : null;
            Transform modelPrefab = seatPrefab != null ? seatPrefab.partTransform.Find("model") : null;
            if (seatModule == null || modelPrefab == null)
            {
                Debug.Log($"[ROEjectionSeat] Part {SeatPartName} not found, ejecting without a visible seat");
                return null;
            }

            GameObject go = Instantiate(modelPrefab.gameObject, eva.transform, false);
            go.name = "ROEjectionSeatVisual";
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(c);

            Transform seat = go.transform;
            Transform pivot = Part.FindHeirarchyTransform(seat, seatModule.seatPivotName);
            if (pivot != null)
            {
                seat.rotation = eva.transform.rotation * Quaternion.Inverse(pivot.rotation) * seat.rotation;
                seat.position += eva.transform.position - pivot.position;
            }

            go.SetActive(true);

            eva.GetComponent<Animation>().Play(eva.Animations.seatIdle, PlayMode.StopSameLayer);

            var visual = go.AddComponent<EjectionSeatVisual>();
            visual._eva = eva;
            return visual;
        }

        internal void FixedUpdate()
        {
            // The kerbal leaves this state when the chute opens but also on hitting something or landing
            if (_eva.fsm.CurrentState != _eva.st_idle_fl)
                Detach();
        }

        private void Detach()
        {
            Transform evaTransform = _eva.transform;
            Rigidbody evaRb = _eva.part.rb;

            transform.SetParent(null, true);
            gameObject.SetLayerRecursive(LayerMask.NameToLayer(PhysicalObjectsLayerName));

            var rb = gameObject.AddComponent<Rigidbody>();
            rb.useGravity = false;    // KSP applies gravity to physicalObjects by itself
            rb.mass = DetachedMass;
            rb.velocity = evaRb.velocity + evaTransform.rotation * _separationVelocity;
            rb.angularVelocity = evaRb.angularVelocity + evaTransform.rotation * _separationSpin;

            // Handles floating origin, gravity, drag and despawning
            var physObj = gameObject.AddComponent<physicalObject>();
            physObj.rb = rb;
            physObj.origDrag = DetachedDrag;

            Destroy(this);
        }
    }
}
