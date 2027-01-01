using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Ayağın havuzdaki bir ışığı: geniş spot; parlaklığı ve gölgesi yumuşak geçer.</summary>
    internal sealed class SupportLight
    {
        private readonly UniversalAdditionalLightData data;
        private float shownPower = -1f;

        public Light Light { get; }

        /// <summary>Işığını verdiği lambanın (kapı ışığında kapının) sırası; boşsa -1.</summary>
        public int Key { get; private set; } = -1;
        public bool IsUsed => Key >= 0;
        public bool IsWanted { get; set; }
        public bool WantsShadow { get; set; }
        public float Fade { get; set; }
        public float Shadow { get; private set; }
        public bool HasShadow { get; private set; }
        public float Power { get; private set; }

        /// <summary>Son karede verilen güç (toz ve testler için).</summary>
        public float Shown => IsUsed ? shownPower : 0f;
        public Vector3 Position { get; private set; }
        public float Range { get; private set; }

        public SupportLight(Transform parent, LightType type)
        {
            var host = new GameObject("SupportLight");
            host.transform.SetParent(parent, false);
            Light = host.AddComponent<Light>();
            Light.type = type;
            Light.shadows = LightShadows.None;
            Light.shadowNearPlane = 0.2f;
            Light.useColorTemperature = false;
            Light.enabled = false;
            data = host.AddComponent<UniversalAdditionalLightData>();
        }

        public void Begin(int key, Vector3 position, Vector3 direction, float angle, float range, float power, Color color, uint layer)
        {
            Key = key;
            Position = position;
            Range = range;
            Power = power;
            Fade = 0f;
            Shadow = 0f;
            HasShadow = false;
            shownPower = -1f;
            Light.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > 0.99f ? Vector3.forward : Vector3.up));
            if (Light.type == LightType.Spot)
            {
                Light.spotAngle = angle;
                Light.innerSpotAngle = angle * 0.55f;
            }

            Light.range = range;
            Light.color = color;
            Light.shadows = LightShadows.None;
            data.renderingLayers = layer; // Yalnızca ayak: duvarın arkasındaki galeriye sızmaz.
            Show(0f);
            Light.enabled = true;
        }

        public void Move(Vector3 position)
        {
            Position = position;
            Light.transform.position = position;
        }

        public void End()
        {
            Key = -1;
            HasShadow = false;
            Shadow = 0f;
            IsWanted = WantsShadow = false;
            Light.shadows = LightShadows.None;
            Light.enabled = false;
        }

        public void SetShadow(float value)
        {
            if (value == Shadow && value > 0f == HasShadow) return;

            Shadow = value;
            HasShadow = value > 0f;
            Light.shadows = HasShadow ? LightShadows.Soft : LightShadows.None;
            Light.shadowStrength = value;
        }

        public void Show(float level)
        {
            float power = Power * level;
            if (Mathf.Abs(power - shownPower) < 1e-5f) return;

            shownPower = power;
            Light.intensity = power;
        }
    }
}
