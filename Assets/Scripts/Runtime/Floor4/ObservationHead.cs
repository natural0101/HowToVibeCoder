using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // After NDAWardenDrone updates the actual light, turn the optical
    // assembly along its beam. Never publish a second target or timer.
    [DefaultExecutionOrder(150)]
    internal sealed class ObservationHead : MonoBehaviour
    {
        internal Transform Pan, Tilt;
        internal readonly Transform[] Rotors = new Transform[4];
        internal float Home;
        private float angle, pitch, spin;
        private Light lamp;

        private void OnEnable()
        {
            angle = Home; pitch = 18f;
        }

        private void LateUpdate()
        {
            if (!Pan || !Tilt) return;
            if (!lamp)
            {
                var socket = transform.parent.Find("Volley searchlight");
                if (socket) socket.TryGetComponent(out lamp);
            }
            float dt = Time.deltaTime;
            if (lamp && lamp.enabled)
            {
                var d = transform.InverseTransformDirection(lamp.transform.forward);
                if (d.x * d.x + d.z * d.z > .000001f) angle = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                pitch = -Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg;
            }
            else
            {
                angle = Mathf.MoveTowardsAngle(angle, Home, dt * 146f);
                pitch = Mathf.MoveTowards(pitch, 18f, dt * 96f);
            }
            Pan.localRotation = Quaternion.Euler(0, angle, 0);
            Tilt.localRotation = Quaternion.Euler(pitch, 0, 0);
            spin = Mathf.Repeat(spin + dt * 1045f, 360f);
            for (int i = 0; i < Rotors.Length; ++i)
                Rotors[i].localRotation = Quaternion.Euler(0, (i == 0 || i == 3 ? spin : -spin) + i * 27f, 0);
        }
    }
}
