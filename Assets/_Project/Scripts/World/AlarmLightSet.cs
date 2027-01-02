using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Döner alarmların ışıkları (DESIGN.md bölüm 22): yalnızca elektrik olayında, en yakın 6 alarma iki zıt yönde birer
    /// kırmızı koni; en yakın ikisininki gölgelidir. Açı ve parlaklık LampOutage'dan gelir; kafanın modeli de onu kullanır.
    /// </summary>
    internal sealed class AlarmLightSet
    {
        public const int MaxAlarms = 6, MaxShadowed = 2;

        private const float Angle = 45f, Inner = 22f, Range = 12f, SearchRange = 45f, Power = 26f, DownDegrees = 11f;
        private static readonly Color Red = new Color(1f, 0.05f, 0.03f);

        private readonly KitViewSet kit;
        private readonly CellLayers layers;
        private readonly GameObject root;
        private readonly Light[] lights = new Light[2 * MaxAlarms];
        private readonly UniversalAdditionalLightData[] data = new UniversalAdditionalLightData[2 * MaxAlarms];
        private readonly List<KitAlarm> alarms = new List<KitAlarm>(32);
        private readonly int[] nearest = new int[MaxAlarms];
        private int seenVersion = -1;
        private bool isRunning;

        public AlarmLightSet(Transform parent, KitViewSet kit, CellLayers layers)
        {
            this.kit = kit;
            this.layers = layers;
            root = new GameObject("AlarmLights");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < lights.Length; i++)
            {
                var host = new GameObject("AlarmLight");
                host.transform.SetParent(root.transform, false);
                Light light = lights[i] = host.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = Angle;
                light.innerSpotAngle = Inner;
                light.range = Range;
                light.color = Red;
                light.useColorTemperature = false;
                light.shadows = i < 2 * MaxShadowed ? LightShadows.Soft : LightShadows.None;
                light.shadowNearPlane = 0.15f;
                light.enabled = false;
                data[i] = host.AddComponent<UniversalAdditionalLightData>();
                data[i].additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                data[i].renderingLayers = uint.MaxValue;
            }
        }

        /// <summary>Işığı yanan alarmlar ve atlasta tuttukları birim.</summary>
        public int ActiveCount { get; private set; }
        public int UsedUnits => 2 * Mathf.Min(ActiveCount, MaxShadowed);

        public void Tick(Vector3 target, bool isOn, float time)
        {
            LampOutage outage = kit.Outage;
            if (!isOn || !outage.IsAlarmOn(time))
            {
                if (!isRunning) return;

                isRunning = false;
                ActiveCount = 0;
                foreach (Light light in lights) light.enabled = false;
                return;
            }

            if (!isRunning || seenVersion != kit.LampVersion)
            {
                isRunning = true;
                seenVersion = kit.LampVersion;
                alarms.Clear();
                kit.CollectAlarms(alarms, target, SearchRange);
            }

            Select(target);
            float level = outage.AlarmLevel(time) * Power, degrees = outage.AlarmDegrees(time);
            for (int i = 0; i < MaxAlarms; i++)
            {
                for (int k = 0; k < 2; k++)
                {
                    Light light = lights[2 * i + k];
                    light.enabled = i < ActiveCount;
                    if (i >= ActiveCount) continue;

                    KitAlarm alarm = alarms[nearest[i]];
                    light.transform.SetPositionAndRotation(alarm.Position, Quaternion.Euler(DownDegrees, alarm.Yaw + degrees + 90f + 180f * k, 0f));
                    light.intensity = level;
                    if (i >= MaxShadowed) data[2 * i + k].renderingLayers = layers.Of(alarm.CellId);
                }
            }
        }

        // En yakın MaxAlarms alarm, yakından uzağa (küçük listede araya sokma).
        private void Select(Vector3 target)
        {
            ActiveCount = 0;
            for (int i = 0; i < alarms.Count; i++)
            {
                float d = (alarms[i].Position - target).sqrMagnitude;
                int at = ActiveCount;
                while (at > 0 && (alarms[nearest[at - 1]].Position - target).sqrMagnitude > d) at--;
                if (at >= MaxAlarms) continue;

                ActiveCount = Mathf.Min(MaxAlarms, ActiveCount + 1);
                for (int k = ActiveCount - 1; k > at; k--) nearest[k] = nearest[k - 1];
                nearest[at] = i;
            }
        }

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
