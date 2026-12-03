using UnityEngine;

public class NavigationPoint : MonoBehaviour
{
    [SerializeField] private NavigationPoint[] _neighbors;

    public NavigationPoint[] GetNeighbors()
    {
        if (_neighbors == null || _neighbors.Length == 0)
            return null;

        return (NavigationPoint[])_neighbors.Clone();
    }
}
