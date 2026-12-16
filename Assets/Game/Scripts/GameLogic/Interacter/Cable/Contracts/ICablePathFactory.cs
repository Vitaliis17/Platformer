using UnityEngine;

public interface ICablePathFactory
{
    ICablePath Create(float maxLength, float radius, float surfaceOffset, LayerMask obstacles);
}
