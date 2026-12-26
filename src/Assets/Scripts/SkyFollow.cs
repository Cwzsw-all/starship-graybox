using UnityEngine;

/// <summary>
/// 让天空球始终跟随相机，避免远距离飞行时飞出球体。
/// </summary>
public class SkyFollow : MonoBehaviour
{
    public Transform target;
    public float smooth = 25f;

    void LateUpdate()
    {
        if (target == null) return;
        transform.position = Vector3.Lerp(transform.position, target.position, 1f - Mathf.Exp(-smooth * Time.deltaTime));
    }
}
