using System;
using UnityEngine;

public enum PickupKind { Coin, Magnet, Shield, Multiplier }

/// <summary>Coins and power-ups. Spins, bobs, gets pulled in by the magnet, and reports when collected.</summary>
public class Pickup : MonoBehaviour
{
    public PickupKind kind;

    public static Transform Player;          // set by RunnerGame
    public static bool MagnetActive;         // set by RunnerPowerUps
    public static float MagnetRadius = 9f;
    public static event Action<PickupKind, Vector3> Collected;

    const float SpinSpeed = 180f;
    Vector3 homeLocal;
    bool pulled;
    float phase;

    void OnEnable()
    {
        homeLocal = transform.localPosition;
        pulled = false;
        phase = UnityEngine.Random.value * 6.28f;
    }

    void Update()
    {
        transform.Rotate(0f, SpinSpeed * Time.deltaTime, 0f, Space.World);

        if (kind == PickupKind.Coin && Player != null)
        {
            Vector3 target = Player.position + Vector3.up * 0.3f;
            if (!pulled && MagnetActive && (target - transform.position).sqrMagnitude < MagnetRadius * MagnetRadius
                && transform.position.z > Player.position.z - 1f)
                pulled = true;

            if (pulled)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, 40f * Time.deltaTime);
                if ((target - transform.position).sqrMagnitude < 0.5f) Collect();
                return;
            }
        }

        if (kind != PickupKind.Coin)
        {
            phase += Time.deltaTime * 3f;
            transform.localPosition = homeLocal + Vector3.up * (Mathf.Sin(phase) * 0.2f);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<PlayerRunner>() != null) Collect();
    }

    void Collect()
    {
        if (!gameObject.activeSelf) return;
        Collected?.Invoke(kind, transform.position);
        gameObject.SetActive(false);   // TrackManager reuses it later
    }
}
