using UnityEngine;

/// <summary>Keeps an object level with a target on Z (used for the chasm floor).</summary>
public class FollowZ : MonoBehaviour
{
    public Transform target;
    public float offsetZ;

    void LateUpdate()
    {
        if (target == null) return;
        var p = transform.position;
        p.z = target.position.z + offsetZ;
        transform.position = p;
    }
}
