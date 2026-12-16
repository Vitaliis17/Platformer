using UnityEngine;

[CreateAssetMenu(menuName = "Game/Player/Cable Movement")]
public sealed class CableMovementData : ScriptableObject, ICableMovementData
{
    internal const float DefaultMaxSwingSpeed = 12f;
    internal const float DefaultSwingAcceleration = 18f;
    internal const float DefaultAirControlAcceleration = 8f;

    [SerializeField, Min(0f)] private float _maxSwingSpeed = DefaultMaxSwingSpeed;
    [SerializeField, Min(0f)] private float _swingAcceleration = DefaultSwingAcceleration;
    [SerializeField, Min(0f)] private float _airControlAcceleration = DefaultAirControlAcceleration;

    public float MaxSwingSpeed => _maxSwingSpeed;
    public float SwingAcceleration => _swingAcceleration;
    public float AirControlAcceleration => _airControlAcceleration;
}
