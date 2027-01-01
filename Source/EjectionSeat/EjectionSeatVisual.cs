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

        private const string FlamePrefabName = "Effects/fx_exhaustFlame_yellow";
        private const string SmokePrefabName = "Effects/fx_smokeTrail_light";
        private const string LaunchSoundName = "Squad/Sounds/fireworks_launch_boom";

        /// <summary>
        /// The stock flame is sized for large boosters.
        /// </summary>
        private const float FlameScale = 0.2f;

        /// <summary>
        /// Camera distance up to which the launch sound plays at full volume (m).
        /// </summary>
        private const float SoundMinDistance = 5f;

        /// <summary>
        /// Position of the rocket nozzle under the seat, in the local space of the kerbal.
        /// </summary>
        private static readonly Vector3 _nozzleOffset = new Vector3(0, -0.35f, -0.1f);

        private KerbalEVA _eva;
        private ParticleSystem _flame;
        private ParticleSystem _smoke;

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

        /// <param name="thrustDirection">Direction in which the seat is pushed, in world space. The exhaust goes the opposite way.</param>
        public void StartExhaust(Vector3 thrustDirection)
        {
            _flame = CreateParticles(FlamePrefabName, thrustDirection);
            _smoke = CreateParticles(SmokePrefabName, thrustDirection);

            if (_flame != null)
                _flame.transform.localScale = Vector3.one * FlameScale;

            if (_smoke != null)
            {
                // The stock smoke trail is meant for large boosters
                ParticleSystem.MainModule main = _smoke.main;
                main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 12f);
                ParticleSystem.EmissionModule emission = _smoke.emission;
                emission.rateOverTime = 250;
                ParticleSystem.ShapeModule shape = _smoke.shape;
                shape.radius = 0.1f;
            }

            if (_flame != null) _flame.Play();
            if (_smoke != null) _smoke.Play();
            PlayLaunchSound();
        }

        /// <summary>
        /// Stops the exhaust. Particles that are already in the air fade out by themselves.
        /// </summary>
        public void StopExhaust()
        {
            if (_smoke != null)
                _smoke.transform.SetParent(null, true);    // Keeps the smoke alive if the seat gets destroyed or disabled

            StopAndDestroy(_flame);
            StopAndDestroy(_smoke);
            _flame = null;
            _smoke = null;
        }

        private void PlayLaunchSound()
        {
            AudioClip clip = GameDatabase.Instance.GetAudioClip(LaunchSoundName);
            if (clip == null) return;

            // Attached to the kerbal because the seat can separate before the sound has ended
            var go = new GameObject("ROEjectionSeatSound");
            go.transform.SetParent(_eva.transform, false);

            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = GameSettings.SHIP_VOLUME;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = SoundMinDistance;
            source.Play();

            Destroy(go, clip.length);
        }

        private ParticleSystem CreateParticles(string prefabName, Vector3 thrustDirection)
        {
            var prefab = Resources.Load<GameObject>(prefabName);
            if (prefab == null) return null;

            GameObject go = Instantiate(prefab, transform);
            go.transform.position = _eva.transform.TransformPoint(_nozzleOffset);
            go.transform.up = thrustDirection;    // Stock exhaust effects emit towards -Y

            var particles = go.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;    // Otherwise the exhaust restarts when physicalObject toggles the seat off and on
            return particles;
        }

        private static void StopAndDestroy(ParticleSystem particles)
        {
            if (particles == null) return;

            particles.Stop();
            Destroy(particles.gameObject, particles.main.startLifetime.constantMax);
        }

        internal void FixedUpdate()
        {
            // The kerbal leaves this state when the chute opens but also on hitting something or landing
            if (_eva.fsm.CurrentState != _eva.st_idle_fl)
                Detach();
        }

        private void Detach()
        {
            StopExhaust();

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
