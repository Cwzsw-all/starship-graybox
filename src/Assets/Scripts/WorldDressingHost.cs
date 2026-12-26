using UnityEngine;

/// <summary>常驻小驱动器：恒星方向定期重写全局量，行星夜灯着色器随时可用。</summary>
public class WorldDressingHost : MonoBehaviour
{
    float timer;

    void Update()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;

        timer = 6f;
        PlanetNightLights.PushSunDirection();
    }
}
