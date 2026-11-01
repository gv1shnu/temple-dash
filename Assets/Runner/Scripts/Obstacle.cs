using System;
using UnityEngine;

public enum ObstacleKind { Hurdle, Wall, Bar }

/// <summary>Hurts the runner on contact. Expects a trigger collider on the same object.</summary>
public class Obstacle : MonoBehaviour
{
    public ObstacleKind kind;

    /// <summary>Raised when a shield smashes an obstacle (position, kind) — used for effects.</summary>
    public static event Action<Vector3, ObstacleKind> Smashed;

    void OnTriggerEnter(Collider other)
    {
        var runner = other.GetComponent<PlayerRunner>();
        if (runner != null) runner.Hit(this);
    }

    public void Smash()
    {
        Smashed?.Invoke(transform.position, kind);
        gameObject.SetActive(false);   // TrackManager re-enables it when the slot is reused
    }
}
