using UnityEngine;

[CreateAssetMenu(menuName = "Game/Player/Cable Movement")]
public sealed class CableMovementData : ScriptableObject, ICableMovementData
{
    internal const float DefaultMaxSwingSpeed = 12f;
    internal const float DefaultSwingAcceleration = 1.67f;
    internal const float DefaultSwingDamping = 0.76f;
    internal const float DefaultAirControlAcceleration = 8f;

    [Tooltip("Предел скорости для свободного участка до 5 единиц. На длинных участках растёт пропорционально корню длины.")] [SerializeField, Min(0f)] private float _maxSwingSpeed = DefaultMaxSwingSpeed;
    [Tooltip("Ускорение при полном вводе в нижней точке. Больше — быстрее набирается высота.")] [SerializeField, Min(0f)] private float _swingAcceleration = DefaultSwingAcceleration;
    [Tooltip("Замедление без ввода. Больше — быстрее затухает раскачивание.")] [SerializeField, Min(0f)] private float _swingDamping = DefaultSwingDamping;
    [SerializeField, Min(0f)] private float _airControlAcceleration = DefaultAirControlAcceleration;

    public float MaxSwingSpeed => _maxSwingSpeed;
    public float SwingAcceleration => _swingAcceleration;
    public float SwingDamping => _swingDamping;
    public float AirControlAcceleration => _airControlAcceleration;
}
